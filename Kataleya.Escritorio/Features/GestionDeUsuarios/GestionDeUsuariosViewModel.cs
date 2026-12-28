using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kataleya.Cliente;
using Kataleya.Contratos.Cuentas;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Enums;
using Kataleya.Escritorio.Servicios;

namespace Kataleya.Escritorio.Features.GestionDeUsuarios;

public partial class GestionDeUsuariosViewModel : ObservableObject
{
    private readonly ClienteApi _cliente;
    private readonly IDialogos _dialogos;
    private readonly INavegacion _navegacion;
    private readonly TemaServicio _tema;
    private readonly SemaphoreSlim _turnoDeCarga = new(1, 1);
    private IReadOnlyList<DatosDeRol> _roles = [];
    private IReadOnlyList<DatosDeSede> _sedes = [];

    [ObservableProperty]
    private string mensajeDeError = string.Empty;

    [ObservableProperty]
    private string mensajeDeExito = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeOperar))]
    private bool estaCargando;

    [ObservableProperty]
    private CuentaEnLista? cuentaSeleccionada;

    public GestionDeUsuariosViewModel(
        ClienteApi cliente,
        IDialogos dialogos,
        INavegacion navegacion,
        TemaServicio tema)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _dialogos = dialogos ?? throw new ArgumentNullException(nameof(dialogos));
        _navegacion = navegacion ?? throw new ArgumentNullException(nameof(navegacion));
        _tema = tema ?? throw new ArgumentNullException(nameof(tema));
    }

    public ObservableCollection<CuentaEnLista> Cuentas { get; } = [];

    public bool PuedeOperar => !EstaCargando;

    public bool EsAdministrador => _cliente.EsAdministrador;

    public bool TieneSeleccion => CuentaSeleccionada is not null;

    public bool PuedeReactivarSeleccionada => CuentaSeleccionada?.EsDesactivada == true;

    public bool PuedeDesbloquearSeleccionada => CuentaSeleccionada?.EsBloqueada == true;

    public bool PuedeRestablecerSeleccionada => TieneSeleccion;

    public bool PuedeDesactivarSeleccionada => CuentaSeleccionada?.PuedeDesactivarse == true;

    public bool MostrarNotaAdministradora => CuentaSeleccionada?.EsAdministradora == true;

    public string NotaAdministradora =>
        "La cuenta de la administradora no puede desactivarse.";

    [RelayCommand]
    public async Task CargarAsync()
    {
        await _turnoDeCarga.WaitAsync();

        EstaCargando = true;
        MensajeDeError = string.Empty;

        try
        {
            var resultado = await _cliente.ObtenerCuentasAsync();

            if (!resultado.Exito || resultado.Datos is null)
            {
                await ManejarErrorAsync(resultado);
                return;
            }

            if (_roles.Count == 0 || _sedes.Count == 0)
            {
                var cargados = await CargarCatalogosAsync();
                if (!cargados)
                {
                    return;
                }
            }

            var idSeleccionado = CuentaSeleccionada?.Id;
            Cuentas.Clear();

            var indice = 0;
            foreach (var cuenta in resultado.Datos)
            {
                Cuentas.Add(new CuentaEnLista(cuenta)
                {
                    EsFilaAlterna = indice % 2 == 1
                });

                indice++;
            }

            CuentaSeleccionada =
                Cuentas.FirstOrDefault(cuenta => cuenta.Id == idSeleccionado) ??
                Cuentas.FirstOrDefault(cuenta => !cuenta.EsAdministradora) ??
                Cuentas.FirstOrDefault();
        }
        finally
        {
            EstaCargando = false;
            _turnoDeCarga.Release();
        }
    }

    [RelayCommand]
    private async Task CrearCuentaAsync()
    {
        if (!await AsegurarCatalogosAsync())
        {
            return;
        }

        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;
        IReadOnlyDictionary<string, string>? errores = null;
        SolicitudDeCuenta? anterior = null;

        // Para el rol Conductor: los del padrón que siguen y todavía no tienen cuenta.
        var padron = await _cliente.ObtenerConductoresAsync();
        var conductores = (padron.Datos ?? [])
            .Where(conductor => conductor.UsuarioId is null && conductor.Estado != EstadoConductor.Retirado)
            .OrderBy(conductor => conductor.NombreCompleto)
            .ToList();

        while (true)
        {
            var solicitud = await _dialogos.PedirDatosDeCuentaAsync(_roles, _sedes, errores, anterior, conductores);
            if (solicitud is null)
            {
                return;
            }

            var resultado = await _cliente.CrearCuentaAsync(solicitud);

            if (resultado.Exito && resultado.Datos is not null)
            {
                MensajeDeExito = $"Cuenta {resultado.Datos.NombreUsuario} creada.";
                await CargarAsync();
                return;
            }

            if (PuedeReintentarEnDialogo(resultado))
            {
                anterior = solicitud;
                errores = ConvertirErrores(resultado);
                continue;
            }

            await ManejarErrorAsync(resultado);
            return;
        }
    }

    /// <summary>Roles para «Editar cuenta»; carga los catálogos si todavía no se cargaron.</summary>
    public async Task<IReadOnlyList<DatosDeRol>?> ObtenerRolesParaEditarAsync() =>
        await AsegurarCatalogosAsync() ? _roles : null;

    /// <summary>
    /// IU-P10 editar cuenta. Devuelve null si se guardó (aviso verde «Cuenta ventas01 actualizada.»);
    /// si no, el mensaje que el diálogo muestra sin cerrarse.
    /// </summary>
    public async Task<string?> GuardarCambiosDeCuentaAsync(CuentaEnLista cuenta, string nombre, DatosDeRol rol)
    {
        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;

        var resultado = await _cliente.EditarCuentaAsync(cuenta.Id, nombre.Trim(), rol.Id);

        if (resultado.Exito)
        {
            MensajeDeExito = $"Cuenta {cuenta.NombreUsuario} actualizada.";
            await CargarAsync();
            return null;
        }

        if (PuedeReintentarEnDialogo(resultado))
        {
            return string.Join(Environment.NewLine, ConvertirErrores(resultado).Values);
        }

        await ManejarErrorAsync(resultado);
        return string.Empty;
    }

    [RelayCommand]
    private async Task DesactivarAsync(CuentaEnLista? cuenta)
    {
        if (cuenta is null)
        {
            return;
        }

        var confirmado = await _dialogos.ConfirmarAsync(
            $"¿Desactivar la cuenta {cuenta.NombreUsuario}?",
            "No podrá ingresar hasta que la reactiven.",
            "Sí, desactivar",
            "No, volver");

        if (!confirmado)
        {
            return;
        }

        var resultado = await _cliente.DesactivarAsync(cuenta.Id);

        if (resultado.Exito)
        {
            MensajeDeExito = $"Cuenta {cuenta.NombreUsuario} desactivada.";
            await CargarAsync();
            return;
        }

        await ManejarErrorAsync(resultado);
    }

    [RelayCommand]
    private async Task ReactivarAsync(CuentaEnLista? cuenta)
    {
        if (cuenta is null)
        {
            return;
        }

        var resultado = await _cliente.ReactivarAsync(cuenta.Id);

        if (resultado.Exito)
        {
            MensajeDeExito = $"Cuenta {cuenta.NombreUsuario} reactivada.";
            await CargarAsync();
            return;
        }

        await ManejarErrorAsync(resultado);
    }

    [RelayCommand]
    private async Task DesbloquearAsync(CuentaEnLista? cuenta)
    {
        if (cuenta is null)
        {
            return;
        }

        var resultado = await _cliente.DesbloquearAsync(cuenta.Id);

        if (resultado.Exito)
        {
            MensajeDeExito = $"Cuenta {cuenta.NombreUsuario} desbloqueada.";
            await CargarAsync();
            return;
        }

        await ManejarErrorAsync(resultado);
    }

    [RelayCommand]
    private async Task RestablecerContrasenaAsync(CuentaEnLista? cuenta)
    {
        if (cuenta is null)
        {
            return;
        }

        MensajeDeError = string.Empty;
        MensajeDeExito = string.Empty;
        IReadOnlyDictionary<string, string>? errores = null;

        while (true)
        {
            var contrasena = await _dialogos.PedirContrasenaAsync(cuenta.NombreUsuario, errores);
            if (contrasena is null)
            {
                return;
            }

            var resultado = await _cliente.RestablecerContrasenaAsync(cuenta.Id, contrasena);

            if (resultado.Exito)
            {
                MensajeDeExito = "Contraseña restablecida. Entréguela al usuario.";
                return;
            }

            if (PuedeReintentarEnDialogo(resultado))
            {
                errores = ConvertirErrores(resultado);
                continue;
            }

            await ManejarErrorAsync(resultado);
            return;
        }
    }

    [RelayCommand]
    private void Seleccionar(CuentaEnLista? cuenta) =>
        CuentaSeleccionada = cuenta;

    [RelayCommand]
    private Task VolverAsync() =>
        _navegacion.VolverAsync();

    [RelayCommand]
    private async Task CerrarSesionAsync()
    {
        _cliente.CerrarSesion();
        _tema.Aplicar(null);
        await _navegacion.IrAlInicioDeSesionAsync();
    }

    partial void OnCuentaSeleccionadaChanged(CuentaEnLista? valorAnterior, CuentaEnLista? valorNuevo)
    {
        if (valorAnterior is not null)
        {
            valorAnterior.EsSeleccionada = false;
        }

        if (valorNuevo is not null)
        {
            valorNuevo.EsSeleccionada = true;
        }

        OnPropertyChanged(nameof(TieneSeleccion));
        OnPropertyChanged(nameof(PuedeReactivarSeleccionada));
        OnPropertyChanged(nameof(PuedeDesbloquearSeleccionada));
        OnPropertyChanged(nameof(PuedeRestablecerSeleccionada));
        OnPropertyChanged(nameof(PuedeDesactivarSeleccionada));
        OnPropertyChanged(nameof(MostrarNotaAdministradora));
    }

    private async Task<bool> AsegurarCatalogosAsync()
    {
        if (_roles.Count > 0 && _sedes.Count > 0)
        {
            return true;
        }

        return await CargarCatalogosAsync();
    }

    private async Task<bool> CargarCatalogosAsync()
    {
        var roles = await _cliente.ObtenerRolesAsync();
        var sedes = await _cliente.ObtenerSedesAsync();

        if (!roles.Exito || roles.Datos is null)
        {
            await ManejarErrorAsync(roles);
            return false;
        }

        if (!sedes.Exito || sedes.Datos is null)
        {
            await ManejarErrorAsync(sedes);
            return false;
        }

        _roles = roles.Datos;
        _sedes = sedes.Datos;
        return true;
    }

    private async Task ManejarErrorAsync(ResultadoDeLaApi resultado)
    {
        MensajeDeExito = string.Empty;

        if (resultado.SesionExpirada)
        {
            _cliente.CerrarSesion();
            _tema.Aplicar(null);
            MensajeDeError = "La sesión venció. Inicie sesión de nuevo.";
            await _navegacion.IrAlInicioDeSesionAsync();
            return;
        }

        MensajeDeError = MensajeDe(resultado);
    }

    private static string MensajeDe(ResultadoDeLaApi resultado)
    {
        if (resultado.SinPermiso)
        {
            return "No tiene permiso para usar esta función.";
        }

        if (resultado.CodigoDeError == "CON-01")
        {
            return MensajesComunes.SinInternet;
        }

        if (resultado.CodigoDeError == "CON-02")
        {
            return MensajesComunes.ServidorNoResponde;
        }

        if (resultado.Errores.Count > 0)
        {
            return string.Join(Environment.NewLine, resultado.Errores.Select(error => error.Mensaje));
        }

        return "No se pudo completar la operación. Vuelva a intentarlo.";
    }

    private static bool PuedeReintentarEnDialogo(ResultadoDeLaApi resultado) =>
        !resultado.SesionExpirada &&
        !resultado.SinPermiso &&
        string.IsNullOrWhiteSpace(resultado.CodigoDeError) &&
        resultado.Errores.Count > 0;

    private static IReadOnlyDictionary<string, string> ConvertirErrores(
        ResultadoDeLaApi resultado) =>
        resultado.Errores
            .GroupBy(error => error.Campo)
            .ToDictionary(
                grupo => grupo.Key,
                grupo => string.Join(Environment.NewLine, grupo.Select(error => error.Mensaje)));
}
