using System.Globalization;
using Kataleya.Contratos;
using Kataleya.Dominio.DataObjects;

namespace Kataleya.Escritorio.Features.RegistroDePasaje;

/// <summary>
/// Modificar un grupo guardado (RF-03 y RF-31): «se modifica con los mismos pasos de su registro»,
/// así que reutiliza esta pantalla. Se corrigen o se agregan integrantes y unidades con las mismas
/// reglas de capacidad; el precio acordado y los cobros no cambian, y no se quitan integrantes.
/// </summary>
public sealed partial class RegistroDeGrupoViewModel
{
    private long? _grupoAModificar;
    private string _codigoAModificar = string.Empty;
    private long? _pasajeDelResponsable;
    private IReadOnlyList<long> _pasajesEnOrden = [];
    private Action<string>? _alGuardarModificacion;
    private bool _grupoCargado;

    public bool EsModificacion => _grupoAModificar is not null;

    public bool NoEsModificacion => !EsModificacion;

    public string TituloDePantalla => EsModificacion
        ? $"Modificar grupo {_codigoAModificar}".TrimEnd()
        : "Registro de pasaje";

    /// <summary>«Guardar reserva» es del registro: al modificar no hay cobro que elegir.</summary>
    public bool MostrarGuardarReserva => EsPaso2 && !EsModificacion;

    /// <summary>La pantalla de detalle la abre así; los datos se cargan al aparecer, con los catálogos.</summary>
    public void PrepararModificacion(long grupoId, Action<string>? alGuardar)
    {
        _grupoAModificar = grupoId;
        _alGuardarModificacion = alGuardar;
        _grupoCargado = false;
        NotificarModo();
    }

    private async Task CargarGrupoAModificarAsync()
    {
        if (_grupoAModificar is not long grupoId)
        {
            return;
        }

        var resultado = await _cliente.ObtenerGrupoAsync(grupoId);
        if (!resultado.Exito || resultado.Datos is null)
        {
            await ManejarErrorAsync(resultado, "No se pudo cargar el grupo para modificarlo.");
            return;
        }

        var grupo = resultado.Datos;
        _codigoAModificar = grupo.Codigo;

        // El servidor empareja los integrantes con sus pasajes en este orden.
        var pasajes = grupo.Pasajes.OrderBy(pasaje => pasaje.Id).ToList();
        var responsable = pasajes.FirstOrDefault(pasaje => pasaje.EsResponsable) ?? pasajes.FirstOrDefault();
        _pasajesEnOrden = pasajes.Select(pasaje => pasaje.Id).ToList();
        _pasajeDelResponsable = responsable?.Id;

        Origen = grupo.Origen;
        Destino = grupo.Destino;
        LugarDeRecojo = grupo.LugarDeRecojo;
        TelefonoContacto = grupo.TelefonoContacto ?? string.Empty;
        FechaSalida = grupo.FechaHoraSalida.Date;
        HoraSalida = grupo.FechaHoraSalida.TimeOfDay;
        PrecioAcordado = grupo.PrecioAcordado.ToString("0.00", CultureInfo.InvariantCulture);
        MontoEfectivo = string.Empty;
        MontoYape = string.Empty;
        MontoPlin = string.Empty;

        if (responsable is not null)
        {
            NombreResponsable = responsable.NombrePasajero;
            TipoDocumentoResponsable = OpcionDeDocumento(responsable);
            DocumentoResponsable = responsable.NumeroDocumento;
        }

        Integrantes.Clear();
        foreach (var pasaje in pasajes.Where(pasaje => pasaje.Id != responsable?.Id))
        {
            Integrantes.Add(new IntegranteAdicional(Integrantes.Count + 2, TiposDeDocumento)
            {
                PasajeId = pasaje.Id,
                Nombre = pasaje.NombrePasajero,
                TipoDocumentoSeleccionado = OpcionDeDocumento(pasaje),
                NumeroDocumento = pasaje.NumeroDocumento
            });
        }

        UnidadesDelGrupo.Clear();
        foreach (var unidad in grupo.Unidades.OrderBy(unidad => unidad.Numero))
        {
            var tipo = TiposDeVehiculo.FirstOrDefault(tipo => tipo.Id == unidad.TipoVehiculoId);
            if (tipo is null)
            {
                continue;
            }

            var visible = new UnidadDelGrupoVisible(UnidadesDelGrupo.Count + 1, tipo, ObtenerOpcionesDeVehiculo());
            PrepararUnidad(visible);
            UnidadesDelGrupo.Add(visible);
        }

        _grupoCargado = true;
        PasoActual = 1;
        NotificarModo();
        ActualizarResumen();
    }

    private async Task GuardarModificacionAsync()
    {
        if (_grupoAModificar is not long grupoId || !_grupoCargado)
        {
            return;
        }

        var integrantes = new List<IntegranteDeGrupo>();
        foreach (var pasajeId in _pasajesEnOrden)
        {
            if (pasajeId == _pasajeDelResponsable)
            {
                integrantes.Add(new IntegranteDeGrupo(
                    NombreResponsable.Trim(),
                    TipoDocumentoResponsable.Valor,
                    DocumentoResponsable.Trim(),
                    true));
                continue;
            }

            var integrante = Integrantes.FirstOrDefault(item => item.PasajeId == pasajeId);
            if (integrante is null)
            {
                MensajeDeError = "No se pueden quitar integrantes de un grupo. Corrija los datos o agregue integrantes.";
                return;
            }

            integrantes.Add(CrearIntegrante(integrante));
        }

        integrantes.AddRange(Integrantes.Where(item => item.PasajeId is null).Select(CrearIntegrante));

        EstaCargando = true;

        try
        {
            var solicitud = new SolicitudDeGrupo(
                Origen.Trim(),
                Destino.Trim(),
                LugarDeRecojo.Trim(),
                ObtenerFechaHoraSalida(),
                Precio,
                string.IsNullOrWhiteSpace(TelefonoContacto) ? null : TelefonoContacto.Trim(),
                UnidadesDelGrupo.Select(unidad => unidad.TipoVehiculoId).ToList(),
                integrantes,
                null);

            var resultado = await _cliente.ModificarGrupoAsync(grupoId, solicitud);

            if (!resultado.Exito || resultado.Datos is null)
            {
                await ManejarErrorDeRegistroAsync(resultado);
                return;
            }

            var grupo = resultado.Datos;
            var boleto = grupo.Boleto
                ?? grupo.Pasajes.FirstOrDefault(pasaje => pasaje.EsResponsable)?.Boleto;

            // RF-03: si el boleto ya se imprimió, la modificación obliga a reimprimirlo.
            var mensaje = boleto?.FechaHoraImpresion is not null
                ? $"Grupo {grupo.Codigo} modificado. Reimprima el boleto para entregarlo con los datos nuevos."
                : $"Grupo {grupo.Codigo} modificado.";

            _alGuardarModificacion?.Invoke(mensaje);
            await _navegacion.VolverAsync();
        }
        finally
        {
            EstaCargando = false;
        }
    }

    private static IntegranteDeGrupo CrearIntegrante(IntegranteAdicional integrante) =>
        new(
            integrante.Nombre.Trim(),
            integrante.TipoDocumentoSeleccionado.Valor,
            integrante.NumeroDocumento.Trim(),
            false);

    private OpcionDeTipoDocumento OpcionDeDocumento(DatosDePasaje pasaje) =>
        TiposDeDocumento.FirstOrDefault(opcion => opcion.Valor == pasaje.TipoDocumento)
            ?? TiposDeDocumento[0];

    private void NotificarModo()
    {
        OnPropertyChanged(nameof(EsModificacion));
        OnPropertyChanged(nameof(NoEsModificacion));
        OnPropertyChanged(nameof(TituloDePantalla));
        OnPropertyChanged(nameof(MostrarGuardarReserva));
        OnPropertyChanged(nameof(TextoBotonRegistrar));
    }
}
