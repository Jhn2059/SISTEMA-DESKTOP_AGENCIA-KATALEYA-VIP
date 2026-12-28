using Kataleya.Contratos.Cuentas;
using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Features.Comun;
using Kataleya.Escritorio.Features.GestionDeUsuarios;
using Kataleya.Movil.Components;

namespace Kataleya.Movil.Features.Configuracion;

/// <summary>Las pestañas «Cuentas» e «Impresora».</summary>
public sealed partial class ConfiguracionPage
{
    private Grid CrearFilaDeCuenta(CuentaEnLista cuenta)
    {
        var detalle = $"{cuenta.Rol} · {cuenta.Sede}" + (cuenta.TieneDetalleEstado ? $" · {cuenta.DetalleEstado}" : string.Empty);
        var textos = new VerticalStackLayout
        {
            Spacing = 1,
            Children = { PiezasMovil.Texto(cuenta.NombreUsuario, negrita: true), PiezasMovil.Nota(cuenta.Nombre), PiezasMovil.Nota(detalle) }
        };
        var flecha = BarraSuperiorMovil.Icono("IconoChevron", "TextoSuave", 14);
        flecha.Rotation = -90;
        var fila = new Grid
        {
            Padding = new Thickness(0, 12),
            ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto) },
            ColumnSpacing = 10,
            BackgroundColor = Colors.Transparent
        };
        fila.Add(PiezasDeConsulta.Circulo("IconoPersona"), 0);
        fila.Add(textos, 1);
        fila.Add(cuenta.EsActiva ? PiezasDeConsulta.Etiqueta(cuenta.Estado, "IconoCheckCirculo", Tono.Verde)
            : cuenta.EsBloqueada ? PiezasDeConsulta.Etiqueta(cuenta.Estado, "IconoCandado", Tono.Ambar)
            : PiezasDeConsulta.Etiqueta(cuenta.Estado, "IconoProhibido", Tono.Neutro), 2);
        fila.Add(flecha, 3);
        SemanticProperties.SetDescription(fila, $"Cuenta {cuenta.NombreUsuario}");
        PiezasMovil.AlTocar(fila, async () => await ElegirAccionAsync(cuenta));
        return fila;
    }

    private async Task ElegirAccionAsync(CuentaEnLista cuenta)
    {
        var cuentas = _modelo.Cuentas;
        cuentas.SeleccionarCommand.Execute(cuenta);
        var opciones = new List<OpcionDeHoja> { new("editar", "Editar cuenta", "IconoEditar") };
        if (cuenta.MostrarDesbloquear)
        {
            opciones.Add(new("desbloquear", "Desbloquear", "IconoCandadoAbierto"));
        }

        opciones.Add(new("contrasena", "Restablecer contraseña", "IconoLlave"));
        if (cuenta.MostrarReactivar)
        {
            opciones.Add(new("reactivar", "Reactivar", "IconoRefrescar"));
        }

        if (cuenta.PuedeDesactivarse)
        {
            opciones.Add(new("desactivar", "Desactivar", "IconoProhibido", EsPeligro: true));
        }

        var elegida = await HojaInferior.MostrarAsync(
            this,
            cuenta.NombreUsuario,
            opciones,
            ayuda: cuenta.TieneAdvertencia
                ? $"{cuenta.Nombre} · {cuenta.Rol}. {cuentas.NotaAdministradora}"
                : $"{cuenta.Nombre} · {cuenta.Rol} · {cuenta.Sede}");
        await (elegida switch
        {
            "editar" => EditarCuentaAsync(cuenta),
            "desbloquear" => cuentas.DesbloquearCommand.ExecuteAsync(cuenta),
            "contrasena" => cuentas.RestablecerContrasenaCommand.ExecuteAsync(cuenta),
            "reactivar" => cuentas.ReactivarCommand.ExecuteAsync(cuenta),
            "desactivar" => cuentas.DesactivarCommand.ExecuteAsync(cuenta),
            _ => Task.CompletedTask
        });
    }

    private async Task EditarCuentaAsync(CuentaEnLista cuenta)
    {
        if (await _modelo.Cuentas.ObtenerRolesParaEditarAsync() is not { Count: > 0 } roles)
        {
            return;
        }

        var nombre = new Entry { Text = cuenta.Nombre, Placeholder = "Nombre y apellidos", MaxLength = 100, FontSize = 14 };
        var rol = new ListaMovil
        {
            Titulo = "Rol",
            Campo = "Nombre",
            ItemsSource = roles,
            SelectedItem = roles.FirstOrDefault(opcion => opcion.Nombre.Equals(cuenta.Rol, StringComparison.OrdinalIgnoreCase)),
            IsEnabled = !cuenta.EsAdministradora
        };
        var error = new Aviso { Tono = Tono.Rojo };
        await HojaInferior.AbrirAsync(this, $"Editar cuenta {cuenta.NombreUsuario}", $"Sede {cuenta.Sede}", cerrar =>
        {
            var cuerpo = new VerticalStackLayout { Spacing = 10, Children = { error, PiezasDeConsulta.Campo("Nombre completo *", nombre) } };
            cuerpo.Add(PiezasDeConsulta.Campo("Rol *", rol, soloLectura: cuenta.EsAdministradora));
            if (cuenta.EsAdministradora)
            {
                cuerpo.Add(PiezasMovil.Nota("El rol de la administradora no se cambia."));
            }

            cuerpo.Add(PiezasMovil.Boton("Guardar cambios", "IconoCheck", true, async () =>
            {
                if (string.IsNullOrWhiteSpace(nombre.Text) || rol.SelectedItem is not DatosDeRol elegido)
                {
                    error.Texto = "Escriba el nombre completo.";
                    return;
                }

                if (!elegido.Nombre.Equals(cuenta.Rol, StringComparison.OrdinalIgnoreCase) &&
                    !await Dialogo.ConfirmarAccionAsync(
                        $"¿Cambiar el rol de {cuenta.NombreUsuario} a {elegido.Nombre}?",
                        "Cambia lo que esa persona puede ver y hacer en el sistema.",
                        "Sí, cambiar",
                        "No, volver",
                        "IconoPersona"))
                {
                    return;
                }

                // Con texto vacío, el error ya está en la pantalla.
                var mensaje = await _modelo.Cuentas.GuardarCambiosDeCuentaAsync(cuenta, nombre.Text, elegido);
                error.Texto = mensaje;
                if (string.IsNullOrEmpty(mensaje))
                {
                    cerrar();
                }
            }));
            return cuerpo;
        });
    }

    private Border CrearImpresora()
    {
        var listo = new Aviso { Tono = Tono.Verde };
        var falla = new Aviso { Tono = Tono.Rojo };
        _modelo.PropertyChanged += (_, _) =>
        {
            listo.Texto = _modelo.AvisoDeImpresoraLista ? _modelo.MensajeDeLaImpresora : null;
            falla.Texto = _modelo.AvisoDeImpresoraConFalla ? _modelo.MensajeDeLaImpresora : null;
        };
        var sinImpresoras = PiezasMovil.Nota("No hay impresoras Bluetooth emparejadas, o el Bluetooth está apagado. Emparéjela en los ajustes del celular y toque «Actualizar lista».")
            .VisibleSi(nameof(_modelo.SinImpresoras));
        var tarjeta = Tarjeta(
            "Impresora de boletos",
            "Impresora térmica Bluetooth (57 u 80 mm), emparejada antes en los ajustes del celular. Se guarda solo en este celular; sin impresora elegida, no imprime.",
            PiezasDeConsulta.Campo("Impresora *", new ListaMovil { Titulo = "Impresora", ItemsSource = _modelo.Impresoras, SinOpciones = "No hay impresoras emparejadas." }
                .Unir(ListaMovil.SelectedItemProperty, nameof(_modelo.Impresora))),
            sinImpresoras,
            PiezasDeConsulta.Campo("Ancho del papel *", new ListaMovil { Titulo = "Ancho del papel", ItemsSource = _modelo.AnchosDePapel }
                .Unir(ListaMovil.SelectedItemProperty, nameof(_modelo.AnchoDelPapel))),
            listo,
            falla,
            PiezasMovil.Boton("Guardar", "IconoCheck", true, _modelo.GuardarImpresoraCommand),
            PiezasMovil.Boton("Imprimir prueba", "IconoImpresora", false, _modelo.ImprimirPruebaCommand),
            PiezasDeConsulta.DosColumnas(
                PiezasMovil.Boton("Actualizar lista", null, false, ActualizarImpresorasAsync),
                PiezasMovil.Boton("No imprimir", null, false, _modelo.QuitarImpresoraCommand)));
        ((VerticalStackLayout)tarjeta.Content!).Spacing = 10;
        return tarjeta;
    }

    // Android 12+ pide «Dispositivos cercanos» para ver las impresoras emparejadas.
    private async Task ActualizarImpresorasAsync()
    {
#if ANDROID
        if (!await Kataleya.Movil.Impresion.PermisoBluetooth.PedirAsync())
        {
            _modelo.CargarImpresoras();
            _modelo.ImpresoraLista = false;
            _modelo.MensajeDeLaImpresora = "Sin el permiso «Dispositivos cercanos» el celular no puede usar la impresora Bluetooth. Actívelo en los ajustes de la aplicación.";
            return;
        }
#else
        await Task.CompletedTask;
#endif
        _modelo.CargarImpresoras();
    }
}
