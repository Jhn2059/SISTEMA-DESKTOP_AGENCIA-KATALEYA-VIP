using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Kataleya.Cliente;
using Kataleya.Contratos.Bitacora;
using Kataleya.Escritorio.Servicios;

namespace Kataleya.Escritorio.Features.Bitacora;

public partial class BitacoraViewModel : ObservableObject
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-PE");

    private readonly ClienteApi _cliente;
    private readonly INavegacion _navegacion;
    private const int PorPagina = 50;
    private bool _usuariosLeidos;
    private bool _preparado;

    [ObservableProperty]
    private DateTime desde = DateTime.Today;

    [ObservableProperty]
    private DateTime hasta = DateTime.Today;

    [ObservableProperty]
    private OpcionDeTexto usuarioSeleccionado = null!;

    [ObservableProperty]
    private string pasaje = string.Empty;

    [ObservableProperty]
    private bool estaCargando;

    [ObservableProperty]
    private string mensajeDeError = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayAnterior))]
    [NotifyPropertyChangedFor(nameof(HayPaginas))]
    private int pagina = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayPaginas))]
    private bool haySiguiente;

    [ObservableProperty]
    private string textoDePagina = string.Empty;

    public BitacoraViewModel(ClienteApi cliente, INavegacion navegacion)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _navegacion = navegacion ?? throw new ArgumentNullException(nameof(navegacion));
        Usuarios = [new OpcionDeTexto(string.Empty, "Todos")];
        UsuarioSeleccionado = Usuarios[0];
        _preparado = true;
    }

    public ObservableCollection<OpcionDeTexto> Usuarios { get; }

    public ObservableCollection<FilaDeBitacora> Filas { get; } = [];

    public bool EsAdministrador => _cliente.EsAdministrador;

    public bool SinResultados => !EstaCargando && Filas.Count == 0;

    public bool HayAnterior => Pagina > 1;

    public bool HayPaginas => HayAnterior || HaySiguiente;

    /// <summary>En el celular no hay botón «Filtrar»: cada cambio de un filtro vuelve a consultar.</summary>
    public bool FiltraAlCambiar { get; set; }

    [RelayCommand]
    private async Task CargarAsync()
    {
        if (EstaCargando)
        {
            return;
        }

        Pagina = 1;
        await LeerAsync();
    }

    [RelayCommand]
    private async Task AnteriorAsync()
    {
        if (HayAnterior && !EstaCargando)
        {
            Pagina--;
            await LeerAsync();
        }
    }

    [RelayCommand]
    private async Task SiguienteAsync()
    {
        if (HaySiguiente && !EstaCargando)
        {
            Pagina++;
            await LeerAsync();
        }
    }

    // OP-2: la base filtra y entrega 50 registros por vez.
    private async Task LeerAsync()
    {
        MensajeDeError = string.Empty;
        if (Desde.Date > Hasta.Date)
        {
            MensajeDeError = "La fecha inicial no puede ser posterior a la final.";
            return;
        }

        long? idPasaje = null;
        var texto = Pasaje.Trim();
        if (texto.Length > 0)
        {
            var numero = texto.StartsWith("P-", StringComparison.OrdinalIgnoreCase) ? texto[2..] : texto;
            if (!long.TryParse(numero, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
            {
                MensajeDeError = "Escriba el código del pasaje, por ejemplo P-0042.";
                return;
            }

            idPasaje = id;
        }

        EstaCargando = true;

        try
        {
            await LeerUsuariosAsync();
            var resultado = await _cliente.ConsultarBitacoraAsync(
                DateOnly.FromDateTime(Desde),
                DateOnly.FromDateTime(Hasta),
                Pagina,
                int.TryParse(UsuarioSeleccionado?.Valor, out var usuario) ? usuario : null,
                idPasaje);

            if (!resultado.Exito || resultado.Datos is null)
            {
                Filas.Clear();
                HaySiguiente = false;
                TextoDePagina = string.Empty;
                await ManejarErrorAsync(resultado);
                return;
            }

            Filas.Clear();
            var indice = 0;
            foreach (var registro in resultado.Datos)
            {
                Filas.Add(new FilaDeBitacora(registro, indice++));
            }

            HaySiguiente = resultado.Datos.Count == PorPagina;
            var primero = ((Pagina - 1) * PorPagina) + 1;
            TextoDePagina = Filas.Count == 0
                ? string.Empty
                : $"Registros {primero} a {primero + Filas.Count - 1}";
        }
        finally
        {
            EstaCargando = false;
            OnPropertyChanged(nameof(SinResultados));
        }
    }

    // Solo el Administrador ve los registros de las demás cuentas.
    private async Task LeerUsuariosAsync()
    {
        if (_usuariosLeidos || !EsAdministrador)
        {
            return;
        }

        var cuentas = await _cliente.ObtenerCuentasAsync();
        if (!cuentas.Exito || cuentas.Datos is null)
        {
            return;
        }

        foreach (var cuenta in cuentas.Datos.OrderBy(cuenta => cuenta.NombreUsuario, StringComparer.OrdinalIgnoreCase))
        {
            Usuarios.Add(new OpcionDeTexto(cuenta.Id.ToString(CultureInfo.InvariantCulture), cuenta.NombreUsuario));
        }

        _usuariosLeidos = true;
    }

    private void FiltrarAlCambiar()
    {
        if (_preparado && FiltraAlCambiar)
        {
            CargarCommand.Execute(null);
        }
    }

    partial void OnDesdeChanged(DateTime value) => FiltrarAlCambiar();

    partial void OnHastaChanged(DateTime value) => FiltrarAlCambiar();

    private async Task ManejarErrorAsync(ResultadoDeLaApi resultado)
    {
        if (resultado.SesionExpirada)
        {
            _cliente.CerrarSesion();
            await _navegacion.IrAlInicioDeSesionAsync();
            return;
        }

        MensajeDeError = resultado.SinPermiso
            ? "No tiene permiso para consultar la bitácora."
            : resultado.Errores.FirstOrDefault()?.Mensaje ??
              "No se pudo consultar la bitácora.";
    }

    public async Task CerrarSesionAsync()
    {
        _cliente.CerrarSesion();
        await _navegacion.IrAlInicioDeSesionAsync();
    }

    // En Windows, el Picker deja su selección en null mientras carga la lista: se conserva la anterior.
    partial void OnUsuarioSeleccionadoChanged(OpcionDeTexto? oldValue, OpcionDeTexto newValue)
    {
        if (newValue is null && oldValue is not null)
        {
            UsuarioSeleccionado = oldValue;
            return;
        }

        if (oldValue is not null && !ReferenceEquals(oldValue, newValue))
        {
            FiltrarAlCambiar();
        }
    }
}

public sealed class OpcionDeTexto
{
    public OpcionDeTexto(string valor, string nombre)
    {
        Valor = valor;
        Nombre = nombre;
    }

    public string Valor { get; }

    public string Nombre { get; }

    public override string ToString() => Nombre;
}

public sealed class FilaDeBitacora
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-PE");

    public FilaDeBitacora(DatosDeRegistroDeBitacora datos, int indice)
    {
        FechaHora = datos.FechaHora;
        Usuario = datos.Usuario;
        Operacion = DescribirOperacion(datos.Operacion);
        Pasaje = datos.PasajeId is long id ? $"P-{id:D4}" : "—";
        CuentaAfectada = string.IsNullOrWhiteSpace(datos.CuentaAfectada) ? "—" : datos.CuentaAfectada;
        (ValorAnterior, ValorNuevo) = TextoDeBitacora.Leer(datos.ValorAnterior, datos.ValorNuevo);
        EsAlterna = indice % 2 == 1;
    }

    public DateTime FechaHora { get; }

    public string Usuario { get; }

    public string Operacion { get; }

    public string Pasaje { get; }

    public string CuentaAfectada { get; }

    public string ValorAnterior { get; }

    public string ValorNuevo { get; }

    public bool EsAlterna { get; }

    public string TextoFecha => FechaHora.ToString("dd/MM HH:mm", Cultura);

    private static string DescribirOperacion(string operacion) => operacion switch
    {
        "InicioDeSesion" => "Inicio de sesión",
        "CierreDeSesion" => "Cierre de sesión",
        "RegistroDeReserva" => "Registro de reserva",
        "RegistroDeVenta" => "Registro de venta",
        "Modificacion" => "Modificación",
        "Anulacion" => "Anulación",
        "ReimpresionDeBoleto" => "Reimpresión de boleto",
        "FallaDeImpresion" => "Falla de impresión",
        "CorteDeConexion" => "Corte de conexión",
        "EdicionDeCuenta" => "Edición de cuenta",
        "RestablecerContrasena" => "Restablecer contraseña",
        "CreacionDeCuenta" => "Creación de cuenta",
        "DesactivacionDeCuenta" => "Desactivación de cuenta",
        "ReactivacionDeCuenta" => "Reactivación de cuenta",
        "DesbloqueoDeCuenta" => "Desbloqueo de cuenta",
        "CobroDeSaldo" => "Cobro de saldo",
        "RegistroDiferido" => "Registro diferido",
        _ => operacion
    };
}
