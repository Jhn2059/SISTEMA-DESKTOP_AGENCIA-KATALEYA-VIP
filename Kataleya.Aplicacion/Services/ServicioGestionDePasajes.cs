using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Aplicacion.Time;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;
using Kataleya.Dominio.ValueObjects;

namespace Kataleya.Aplicacion.Services;

public sealed class ServicioGestionDePasajes
{
    private const string OperacionModificar = "Modificar pasaje";
    private const string OperacionAnular = "Anular pasaje";
    private const string OperacionNoSePresento = "Marcar no se presentó";
    private const string OperacionModificarGrupo = "Modificar grupo";
    private const string OperacionCancelarGrupo = "Cancelar grupo";

    private readonly IRepositorioPasajes _pasajes;
    private readonly IRepositorioPagos _pagos;
    private readonly IRepositorioUnidadesSalida _unidades;
    private readonly IRepositorioGrupos _grupos;
    private readonly IRepositorioParametros _parametros;
    private readonly ServicioParametros _servicioParametros;
    private readonly HidratadorDePasajes _hidratador;
    private readonly ColaDeTurnos _cola;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;

    public ServicioGestionDePasajes(
        IRepositorioPasajes pasajes,
        IRepositorioPagos pagos,
        IRepositorioUnidadesSalida unidades,
        IRepositorioGrupos grupos,
        IRepositorioParametros parametros,
        ServicioParametros servicioParametros,
        HidratadorDePasajes hidratador,
        ColaDeTurnos cola,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        IReloj reloj,
        ContextoDeOperacion contexto)
    {
        _pasajes = pasajes ?? throw new ArgumentNullException(nameof(pasajes));
        _pagos = pagos ?? throw new ArgumentNullException(nameof(pagos));
        _unidades = unidades ?? throw new ArgumentNullException(nameof(unidades));
        _grupos = grupos ?? throw new ArgumentNullException(nameof(grupos));
        _parametros = parametros ?? throw new ArgumentNullException(nameof(parametros));
        _servicioParametros = servicioParametros ?? throw new ArgumentNullException(nameof(servicioParametros));
        _hidratador = hidratador ?? throw new ArgumentNullException(nameof(hidratador));
        _cola = cola ?? throw new ArgumentNullException(nameof(cola));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
    }

    public async Task<ResultadoDeModificacionDePasaje> ModificarAsync(
        long pasajeId,
        SolicitudDeModificacionDePasaje solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var actor = Actor;
        var pasaje = await ObtenerHidratadoAsync(pasajeId);
        var requiereReimpresion = pasaje.Boleto is not null;

        if (await YaSeRegistroAsync())
        {
            return new ResultadoDeModificacionDePasaje(pasaje, requiereReimpresion);
        }

        if (pasaje.GrupoId is not null || pasaje.EsDeGrupo)
        {
            throw new ReglaDeNegocioException(
                "Los pasajes de un grupo se administran junto con el grupo.",
                "pasajeId");
        }

        if (pasaje.Estado == EstadoPasaje.Anulado)
        {
            throw new ReglaDeNegocioException(
                "Un pasaje anulado no se puede modificar.",
                "estado");
        }

        if (pasaje.Estado == EstadoPasaje.NoSePresento)
        {
            throw new ReglaDeNegocioException(
                "Un pasaje marcado como No se presentó no se puede modificar.",
                "estado");
        }

        var ahora = _reloj.Ahora;
        if (pasaje.FechaHoraSalida <= ahora)
        {
            throw new ReglaDeNegocioException(
                "El pasaje ya salió y no se puede modificar.",
                "fechaHoraSalida");
        }

        var unidad = await ObtenerUnidadAsync(pasaje, solicitud.UnidadDeSalidaId);
        var plazo = await _servicioParametros.ObtenerPlazoDeReservaAsync();

        if (unidad.FechaHoraSalida <= ahora ||
            unidad.FechaHoraSalida > ahora.AddDays(plazo))
        {
            throw new ReglaDeNegocioException(
                $"La salida debe ser desde ahora hasta dentro de {plazo} días.",
                "fechaHoraSalida");
        }

        var fechaSolicitadaUtc = solicitud.FechaHoraSalida is { } fechaNueva
            ? (fechaNueva.Kind == DateTimeKind.Utc ? fechaNueva : ZonaHorariaLima.ALocalAUtc(fechaNueva))
            : (DateTime?)null;
        var cambioDeFechaUHorario = unidad.FechaHoraSalida != pasaje.FechaHoraSalida ||
            (fechaSolicitadaUtc is { } solicitada && solicitada != pasaje.FechaHoraSalida);
        if (cambioDeFechaUHorario &&
            (solicitud.UnidadDeSalidaId is null || solicitud.NumeroAsiento is null))
        {
            throw new ReglaDeNegocioException(
                "Elija un asiento.",
                "numeroAsiento");
        }

        var nuevoAsiento = solicitud.NumeroAsiento ?? pasaje.NumeroAsiento ?? 0;
        var nuevoNombre = solicitud.NombrePasajero ?? pasaje.NombrePasajero;
        var nuevoTipoDocumento = solicitud.TipoDocumento ?? pasaje.TipoDocumento;
        var nuevoNumeroDocumento = solicitud.NumeroDocumento ?? pasaje.NumeroDocumento;
        var nuevoCelular = solicitud.Celular ?? pasaje.Celular;
        var nuevoEsMenor = solicitud.EsMenor ?? pasaje.EsMenor;
        var nuevoPadreMadre = solicitud.NombrePadreMadre ?? pasaje.NombrePadreMadre;
        var nuevoMotivoMenor = solicitud.MotivoMenor ?? pasaje.MotivoMenor;

        if (!nuevoEsMenor)
        {
            nuevoPadreMadre = null;
            nuevoMotivoMenor = null;
        }

        var avisoPrevio = await _servicioParametros.ObtenerAvisoPrevioAsync();
        var pagosAdicionales = ValidarPagosAdicionales(solicitud.PagosAdicionales);
        var montoAdicional = pagosAdicionales.Sum(pago => pago.Importe);

        if (montoAdicional > 0 && !cambioDeFechaUHorario)
        {
            throw new ReglaDeNegocioException(
                "El cobro adicional solo corresponde cuando cambia la fecha o el horario.",
                "pagosAdicionales");
        }

        if (montoAdicional > 0 &&
            pasaje.FechaHoraSalida >= ahora.Add(avisoPrevio))
        {
            throw new ReglaDeNegocioException(
                "El cambio de fecha u horario no tiene cobro adicional con el aviso previo requerido.",
                "pagosAdicionales");
        }

        var nuevoImporte = pasaje.Importe + montoAdicional;
        var candidato = Pasaje.Reconstruir(new PasajeGuardado(
            pasaje.Id,
            unidad.Id,
            pasaje.GrupoId,
            nuevoAsiento,
            nuevoNombre,
            nuevoTipoDocumento,
            nuevoNumeroDocumento,
            nuevoCelular,
            pasaje.Origen,
            pasaje.Destino,
            unidad.FechaHoraSalida,
            pasaje.FechaVenta,
            nuevoImporte,
            pasaje.Estado,
            pasaje.TipoRegistro,
            pasaje.EmisorId,
            pasaje.Emisor,
            nuevoEsMenor,
            nuevoPadreMadre,
            nuevoMotivoMenor,
            pasaje.EsResponsable,
            pasaje.CodigoDeGrupo,
            pasaje.MotivoDeAnulacion,
            pasaje.FechaDeAnulacion,
            pasaje.EsDiferido,
            TarifaOriginal: pasaje.TarifaOriginal));

        foreach (var pago in pasaje.Pagos.Where(pago => !pago.EsDevolucion))
        {
            candidato.AgregarPago(pago);
        }

        var pagosNuevos = new List<Pago>();
        if (montoAdicional > 0)
        {
            foreach (var pagoSolicitado in pagosAdicionales)
            {
                var pagoAdicional = new Pago(
                    pasaje.Id,
                    null,
                    pagoSolicitado.Importe,
                    pagoSolicitado.Medio,
                    TipoDeMovimiento.Pago,
                    ahora,
                    actor);

                ValidarPago(pagoAdicional);
                pagosNuevos.Add(pagoAdicional);
                candidato.AgregarPago(pagoAdicional);
            }
        }

        var tipo = await _parametros.BuscarTipoDeVehiculoAsync(unidad.TipoVehiculoId)
            ?? throw new ReglaDeNegocioException(
                "No se encontró el tipo de vehículo de la unidad.",
                "unidadDeSalidaId");

        var errores = new List<ErrorDeCampo>();
        errores.AddRange(candidato.ValidarDatosDelPasajero());
        errores.AddRange(candidato.ValidarContacto());
        errores.AddRange(candidato.ValidarRuta());
        errores.AddRange(candidato.ValidarMenor());
        errores.AddRange(candidato.ValidarAsientoYVenta());

        if (nuevoAsiento < 1 || nuevoAsiento > tipo.CantidadDeAsientos)
        {
            errores.Add(new ErrorDeCampo("numeroAsiento", $"Elija un asiento entre 1 y {tipo.CantidadDeAsientos}."));
        }

        if (!DatosDelViaje.TryDeterminarSentido(
                candidato.Origen,
                candidato.Destino,
                out var sentido))
        {
            errores.Add(new ErrorDeCampo("destino", "El origen y el destino deben corresponder a Huancayo e Ica."));
        }
        else if (unidad.Sentido is null || sentido != unidad.Sentido)
        {
            errores.Add(new ErrorDeCampo("destino", "El origen y el destino no corresponden al sentido de la salida."));
        }

        var primerError = errores.FirstOrDefault();
        if (primerError is not null)
        {
            throw new ReglaDeNegocioException(primerError.Mensaje, primerError.Campo);
        }

        if (await _pasajes.AsientoEstaOcupadoAsync(
                unidad.Id,
                nuevoAsiento,
                pasaje.Id))
        {
            throw new ReglaDeNegocioException(
                "Ese asiento ya está ocupado para esta salida. Actualice el mapa de asientos.",
                "numeroAsiento",
                "VAL-02");
        }

        var anterior = CrearGuardado(pasaje);
        var nuevo = CrearGuardado(candidato);

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _pasajes.ActualizarAsync(candidato);

            foreach (var pagoAdicional in pagosNuevos)
            {
                await _pagos.RegistrarAsync(pagoAdicional);
            }

            await RegistrarBitacoraAsync(
                pasaje.Id,
                OperacionModificar,
                JsonSerializer.Serialize(anterior),
                JsonSerializer.Serialize(new
                {
                    pasaje = nuevo,
                    pagosAdicionales,
                    efectivo = pagosAdicionales
                        .Where(pago => pago.Medio == MedioPago.Efectivo)
                        .Sum(pago => pago.Importe),
                    yape = pagosAdicionales
                        .Where(pago => pago.Medio == MedioPago.Yape)
                        .Sum(pago => pago.Importe),
                    plin = pagosAdicionales
                        .Where(pago => pago.Medio == MedioPago.Plin)
                        .Sum(pago => pago.Importe),
                    RequiereReimpresion = requiereReimpresion
                }));
        });

        var actualizado = await _pasajes.BuscarAsync(pasaje.Id) ?? candidato;
        actualizado = await _hidratador.HidratarAsync(actualizado);

        return new ResultadoDeModificacionDePasaje(actualizado, requiereReimpresion);
    }

    public async Task<Pasaje> AnularAsync(
        long pasajeId,
        SolicitudDeAnulacionDePasaje solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var actor = Actor;
        var pasaje = await ObtenerHidratadoAsync(pasajeId);

        if (await YaSeRegistroAsync())
        {
            return pasaje;
        }

        if (pasaje.GrupoId is not null || pasaje.EsDeGrupo)
        {
            throw new ReglaDeNegocioException(
                "Los pasajes de un grupo se administran junto con el grupo.",
                "pasajeId");
        }

        if (pasaje.Estado == EstadoPasaje.Anulado)
        {
            throw new ReglaDeNegocioException(
                "El pasaje ya está anulado.",
                "estado");
        }

        if (pasaje.Estado == EstadoPasaje.NoSePresento)
        {
            throw new ReglaDeNegocioException(
                "El pasaje fue marcado como No se presentó y no se puede anular.",
                "estado");
        }

        var ahora = _reloj.Ahora;
        if (ahora >= pasaje.FechaHoraSalida)
        {
            throw new ReglaDeNegocioException(
                "Después de la salida solo puede marcar que el pasajero no se presentó.",
                "fechaHoraSalida");
        }

        var motivo = solicitud.Motivo?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(motivo))
        {
            throw new ReglaDeNegocioException(
                "Escriba el motivo de la anulación.",
                "motivo");
        }

        if (motivo.Length > Pasaje.LongitudMaximaMotivoDeAnulacion)
        {
            throw new ReglaDeNegocioException(
                $"El motivo no puede superar los {Pasaje.LongitudMaximaMotivoDeAnulacion} caracteres.",
                "motivo");
        }

        var avisoPrevio = await _servicioParametros.ObtenerAvisoPrevioAsync();
        var correspondeDevolucion = pasaje.FechaHoraSalida >= ahora.Add(avisoPrevio);
        var totalPagado = pasaje.Pagos
            .Where(pago => !pago.EsDevolucion)
            .Sum(pago => pago.Monto);
        var devolver = totalPagado > 0 &&
            (correspondeDevolucion ||
             solicitud.EsCancelacionDeLaAgencia ||
             solicitud.DevolverComoExcepcion);

        var candidato = Pasaje.Reconstruir(new PasajeGuardado(
            pasaje.Id,
            pasaje.UnidadDeSalidaId,
            pasaje.GrupoId,
            pasaje.NumeroAsiento,
            pasaje.NombrePasajero,
            pasaje.TipoDocumento,
            pasaje.NumeroDocumento,
            pasaje.Celular,
            pasaje.Origen,
            pasaje.Destino,
            pasaje.FechaHoraSalida,
            pasaje.FechaVenta,
            pasaje.Importe,
            EstadoPasaje.Anulado,
            pasaje.TipoRegistro,
            pasaje.EmisorId,
            pasaje.Emisor,
            pasaje.EsMenor,
            pasaje.NombrePadreMadre,
            pasaje.MotivoMenor,
            pasaje.EsResponsable,
            pasaje.CodigoDeGrupo,
            motivo,
            ahora,
            pasaje.EsDiferido,
            TarifaOriginal: pasaje.TarifaOriginal));

        var devoluciones = new List<Pago>();
        if (devolver)
        {
            var devolucion = new Pago(
                pasaje.Id,
                null,
                totalPagado,
                MedioPago.Yape,
                TipoDeMovimiento.Devolucion,
                ahora,
                actor);

            ValidarPago(devolucion);
            devoluciones.Add(devolucion);
        }

        var anterior = CrearGuardado(pasaje);
        var nuevo = CrearGuardado(candidato);

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _pasajes.ActualizarAsync(candidato);

            foreach (var devolucion in devoluciones)
            {
                await _pagos.RegistrarAsync(devolucion);
            }

            await RegistrarBitacoraAsync(
                pasaje.Id,
                OperacionAnular,
                JsonSerializer.Serialize(anterior),
                JsonSerializer.Serialize(new
                {
                    pasaje = nuevo,
                    DevolucionTotal = devoluciones.Sum(pago => pago.Monto),
                    solicitud.DevolverComoExcepcion,
                    solicitud.EsCancelacionDeLaAgencia
                }));
        });

        var actualizado = await _pasajes.BuscarAsync(pasaje.Id) ?? candidato;
        return await _hidratador.HidratarAsync(actualizado);
    }

    public async Task<Pasaje> MarcarNoSePresentoAsync(long pasajeId)
    {
        var pasaje = await ObtenerHidratadoAsync(pasajeId);

        if (await YaSeRegistroAsync())
        {
            return pasaje;
        }

        if (pasaje.Estado == EstadoPasaje.Anulado)
        {
            throw new ReglaDeNegocioException(
                "Un pasaje anulado no puede marcarse como No se presentó.",
                "estado");
        }

        if (pasaje.Estado == EstadoPasaje.NoSePresento)
        {
            throw new ReglaDeNegocioException(
                "El pasaje ya está marcado como No se presentó.",
                "estado");
        }

        if (_reloj.Ahora <= pasaje.FechaHoraSalida)
        {
            throw new ReglaDeNegocioException(
                "Solo puede marcar No se presentó después de la hora de salida.",
                "fechaHoraSalida");
        }

        var candidato = Pasaje.Reconstruir(new PasajeGuardado(
            pasaje.Id,
            pasaje.UnidadDeSalidaId,
            pasaje.GrupoId,
            pasaje.NumeroAsiento,
            pasaje.NombrePasajero,
            pasaje.TipoDocumento,
            pasaje.NumeroDocumento,
            pasaje.Celular,
            pasaje.Origen,
            pasaje.Destino,
            pasaje.FechaHoraSalida,
            pasaje.FechaVenta,
            pasaje.Importe,
            EstadoPasaje.NoSePresento,
            pasaje.TipoRegistro,
            pasaje.EmisorId,
            pasaje.Emisor,
            pasaje.EsMenor,
            pasaje.NombrePadreMadre,
            pasaje.MotivoMenor,
            pasaje.EsResponsable,
            pasaje.CodigoDeGrupo,
            pasaje.MotivoDeAnulacion,
            pasaje.FechaDeAnulacion,
            pasaje.EsDiferido,
            TarifaOriginal: pasaje.TarifaOriginal));

        var anterior = CrearGuardado(pasaje);
        var nuevo = CrearGuardado(candidato);

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _pasajes.ActualizarAsync(candidato);
            await RegistrarBitacoraAsync(
                pasaje.Id,
                OperacionNoSePresento,
                JsonSerializer.Serialize(anterior),
                JsonSerializer.Serialize(nuevo));
        });

        var actualizado = await _pasajes.BuscarAsync(pasaje.Id) ?? candidato;
        return await _hidratador.HidratarAsync(actualizado);
    }

    public async Task<Grupo?> ObtenerGrupoAsync(long grupoId)
    {
        var grupo = await _grupos.BuscarAsync(grupoId);
        if (grupo is null)
        {
            return null;
        }

        foreach (var unidad in await _unidades.ListarPorGrupoAsync(grupoId))
        {
            grupo.AgregarUnidad(unidad);
        }

        foreach (var pasaje in await _pasajes.ListarPorGrupoAsync(grupoId))
        {
            await _hidratador.HidratarAsync(pasaje);
            grupo.AgregarPasaje(pasaje);
        }

        foreach (var pago in await _pagos.ListarPorGrupoAsync(grupoId))
        {
            grupo.AgregarPago(pago);
        }

        return grupo;
    }

    public async Task<Grupo> ModificarGrupoAsync(
        long grupoId,
        SolicitudDeGrupo solicitud)
    {
        var grupo = await ObtenerGrupoAsync(grupoId)
            ?? throw new ReglaDeNegocioException(
                "No se encontró el grupo.",
                "id");

        return await ModificarGrupoAsync(grupo, solicitud);
    }

    public async Task<Grupo> ModificarGrupoAsync(
        Grupo grupo,
        SolicitudDeGrupo solicitud)
    {
        ArgumentNullException.ThrowIfNull(grupo);
        ArgumentNullException.ThrowIfNull(solicitud);

        var actor = Actor;
        var ahora = _reloj.Ahora;

        if (await YaSeRegistroAsync())
        {
            return await ObtenerGrupoAsync(grupo.Id) ?? grupo;
        }

        if (grupo.EstaCancelado)
        {
            throw new ReglaDeNegocioException(
                "Un grupo cancelado no se puede modificar.",
                "estado");
        }

        if (grupo.Pasajes.Count == 0)
        {
            throw new ReglaDeNegocioException(
                "El grupo no tiene integrantes registrados.",
                "integrantes");
        }

        var fechaHoraSalida = solicitud.FechaHoraSalida.Kind == DateTimeKind.Utc
            ? solicitud.FechaHoraSalida
            : ZonaHorariaLima.ALocalAUtc(solicitud.FechaHoraSalida);
        var plazo = await _servicioParametros.ObtenerPlazoDeReservaAsync();

        if (fechaHoraSalida <= ahora || fechaHoraSalida > ahora.AddDays(plazo))
        {
            throw new ReglaDeNegocioException(
                $"La salida debe ser desde ahora hasta dentro de {plazo} días.",
                "fechaHoraSalida");
        }

        var viaje = new DatosDelViaje(
            solicitud.Origen,
            solicitud.Destino,
            fechaHoraSalida).Normalizar();

        if (!string.Equals(viaje.Origen, grupo.Viaje.Origen, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(viaje.Destino, grupo.Viaje.Destino, StringComparison.OrdinalIgnoreCase) ||
            solicitud.PrecioAcordado != grupo.PrecioAcordado)
        {
            throw new ReglaDeNegocioException(
                "El origen, el destino y el precio del grupo no se modifican.",
                null);
        }

        var integrantes = solicitud.Integrantes as IReadOnlyList<IntegranteDeGrupo>
            ?? solicitud.Integrantes?.ToList()
            ?? [];
        var tipos = solicitud.TiposDeVehiculo as IReadOnlyList<short>
            ?? solicitud.TiposDeVehiculo?.ToList()
            ?? [];
        var pasajesActuales = grupo.Pasajes.OrderBy(pasaje => pasaje.Id).ToList();

        if (integrantes.Count < pasajesActuales.Count)
        {
            throw new ReglaDeNegocioException(
                "Los integrantes de un grupo no se quitan. Si alguno no viaja, márquelo «No se presentó» después de la hora de salida.",
                "integrantes");
        }

        if (tipos.Count == 0)
        {
            throw new ReglaDeNegocioException(
                "Elija al menos una unidad para el grupo.",
                "tiposDeVehiculo");
        }

        var tiposValidos = new List<TipoDeVehiculo>();
        var capacidadTotal = 0;
        foreach (var tipoId in tipos)
        {
            var tipo = await _parametros.BuscarTipoDeVehiculoAsync(tipoId)
                ?? throw new ReglaDeNegocioException(
                    "Elija un tipo de vehículo válido.",
                    "tiposDeVehiculo");

            tiposValidos.Add(tipo);
            capacidadTotal += tipo.CantidadDeAsientos;
        }

        if (integrantes.Count > capacidadTotal)
        {
            throw new ReglaDeNegocioException(
                $"Hay {integrantes.Count} integrantes y {capacidadTotal} asientos. " +
                "Agregue otra unidad o elija un vehículo más grande.",
                "tiposDeVehiculo",
                "VAL-04");
        }

        var unidadesActuales = grupo.Unidades.OrderBy(unidad => unidad.Numero).ToList();
        if (unidadesActuales.Count == 0)
        {
            throw new ReglaDeNegocioException(
                "El grupo no tiene unidades registradas.",
                "tiposDeVehiculo");
        }

        if (unidadesActuales.Any(unidad => !unidad.AdmitePasajes))
        {
            throw new ReglaDeNegocioException(
                "Una unidad del grupo ya fue autorizada o salió; el grupo no se puede modificar.",
                "tiposDeVehiculo");
        }

        // Si cambia la fecha o se quita la unidad, su conductor queda libre y vuelve a la cola.
        var cambiaLaSalida = fechaHoraSalida != grupo.Viaje.FechaHoraSalida;
        var conductoresLibres = unidadesActuales
            .Where((unidad, indice) => cambiaLaSalida || indice >= tiposValidos.Count)
            .Where(unidad => unidad.ConductorId is not null)
            .Select(unidad => (ConductorId: unidad.ConductorId!.Value, unidad.FechaHoraSalida))
            .ToList();

        var pasajesFinales = new List<Pasaje>();
        var errores = new List<ErrorDeCampo>();

        for (var indice = 0; indice < integrantes.Count; indice++)
        {
            var integrante = integrantes[indice]
                ?? throw new ReglaDeNegocioException(
                    "Complete los datos de todos los integrantes.",
                    $"integrantes[{indice}]");

            Pasaje pasaje;
            if (indice < pasajesActuales.Count)
            {
                var actual = pasajesActuales[indice];
                pasaje = Pasaje.Reconstruir(new PasajeGuardado(
                    actual.Id,
                    null,
                    grupo.Id,
                    null,
                    integrante.Nombre,
                    integrante.TipoDocumento,
                    integrante.NumeroDocumento,
                    null,
                    viaje.Origen,
                    viaje.Destino,
                    viaje.FechaHoraSalida,
                    actual.FechaVenta,
                    grupo.PrecioAcordado,
                    actual.Estado,
                    TipoDeRegistroDePasaje.Grupo,
                    actual.EmisorId,
                    actual.Emisor,
                    false,
                    null,
                    null,
                    integrante.EsResponsable,
                    grupo.Codigo,
                    actual.MotivoDeAnulacion,
                    actual.FechaDeAnulacion,
                    actual.EsDiferido));
            }
            else
            {
                pasaje = new Pasaje(
                    grupo.Id,
                    grupo.Codigo,
                    integrante,
                    viaje,
                    grupo.PrecioAcordado,
                    grupo.Estado,
                    actor,
                    ahora);
            }

            foreach (var error in pasaje.ValidarDatosDelPasajero())
            {
                errores.Add(new ErrorDeCampo(
                    $"integrantes[{indice}].{error.Campo}",
                    error.Mensaje));
            }

            pasajesFinales.Add(pasaje);
        }

        var actualizado = new Grupo(
            grupo.Codigo,
            solicitud.TelefonoContacto,
            grupo.PrecioAcordado,
            viaje,
            solicitud.LugarDeRecojo,
            actor,
            grupo.FechaRegistro,
            grupo.ClaveDeOperacion);
        actualizado.AsignarId(grupo.Id);

        var unidadesFinales = new List<UnidadDeSalida>();
        for (var indice = 0; indice < tiposValidos.Count; indice++)
        {
            UnidadDeSalida unidad;
            if (indice < unidadesActuales.Count)
            {
                var actual = unidadesActuales[indice];
                unidad = UnidadDeSalida.Reconstruir(new UnidadDeSalidaGuardada(
                    actual.Id,
                    actual.Numero,
                    grupo.Id,
                    null,
                    tiposValidos[indice].Id,
                    fechaHoraSalida,
                    actual.Estado,
                    actual.AbiertaPorId,
                    actual.AbiertaPor,
                    actual.ConductorId,
                    actual.VehiculoId));
                if (cambiaLaSalida)
                {
                    unidad.QuitarConductor();
                }
            }
            else
            {
                var numero = unidadesActuales.Max(item => item.Numero) +
                    (indice - unidadesActuales.Count + 1);

                unidad = new UnidadDeSalida(
                    numero,
                    grupo.Id,
                    tiposValidos[indice].Id,
                    fechaHoraSalida,
                    actor);
            }

            actualizado.AgregarUnidad(unidad);
            unidadesFinales.Add(unidad);
        }

        foreach (var pasaje in pasajesFinales)
        {
            actualizado.AgregarPasaje(pasaje);
        }

        errores.AddRange(actualizado.Validar());

        var primerError = errores.FirstOrDefault();
        if (primerError is not null)
        {
            throw new ReglaDeNegocioException(primerError.Mensaje, primerError.Campo);
        }

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await _grupos.ActualizarAsync(actualizado);

            DatosDelViaje.TryDeterminarSentido(viaje.Origen, viaje.Destino, out var sentido);
            foreach (var (conductorId, salida) in conductoresLibres)
            {
                await _cola.DevolverAsync(conductorId, sentido, salida);
            }

            for (var indice = tiposValidos.Count; indice < unidadesActuales.Count; indice++)
            {
                await _unidades.EliminarAsync(unidadesActuales[indice].Id);
            }

            foreach (var unidad in unidadesFinales)
            {
                if (unidad.Id == 0)
                {
                    var id = await _unidades.RegistrarAsync(unidad);
                    unidad.AsignarId(id);
                }
                else
                {
                    await _unidades.ActualizarAsync(unidad);
                }
            }

            for (var indice = 0; indice < pasajesFinales.Count; indice++)
            {
                if (indice < pasajesActuales.Count)
                {
                    await _pasajes.ActualizarAsync(pasajesFinales[indice]);
                }
                else
                {
                    var id = await _pasajes.RegistrarAsync(pasajesFinales[indice]);
                    pasajesFinales[indice].AsignarId(id);
                }
            }

            await RegistrarBitacoraDeGrupoModificadoAsync(grupo, actualizado);
        });

        return await ObtenerGrupoAsync(grupo.Id) ?? actualizado;
    }

    /// <summary>
    /// Cancela un grupo completo antes de su salida. Con el aviso previo (3 horas) se devuelve todo
    /// lo pagado; con menos, la agencia indica cuánto devuelve y retiene el resto.
    /// </summary>
    public async Task<Grupo> CancelarGrupoAsync(
        long grupoId,
        SolicitudDeCancelacionDeGrupo solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var actor = Actor;
        var grupo = await ObtenerGrupoAsync(grupoId)
            ?? throw new ReglaDeNegocioException("No se encontró el grupo.", "id");

        if (await YaSeRegistroAsync())
        {
            return grupo;
        }

        if (grupo.EstaCancelado)
        {
            throw new ReglaDeNegocioException("El grupo ya está cancelado.", "estado");
        }

        var ahora = _reloj.Ahora;
        if (ahora >= grupo.FechaHoraSalida)
        {
            throw new ReglaDeNegocioException(
                "Después de la salida solo puede marcar a los integrantes que no se presentaron.",
                "fechaHoraSalida");
        }

        if (grupo.Unidades.Any(unidad => !unidad.AdmitePasajes))
        {
            throw new ReglaDeNegocioException(
                "Una unidad del grupo ya fue autorizada o salió; el grupo no se puede cancelar.",
                "estado");
        }

        var motivo = solicitud.Motivo?.Trim() ?? string.Empty;
        if (motivo.Length == 0)
        {
            throw new ReglaDeNegocioException("Escriba el motivo de la cancelación.", "motivo");
        }

        if (motivo.Length > Pasaje.LongitudMaximaMotivoDeAnulacion)
        {
            throw new ReglaDeNegocioException(
                $"El motivo no puede superar los {Pasaje.LongitudMaximaMotivoDeAnulacion} caracteres.",
                "motivo");
        }

        var avisoPrevio = await _servicioParametros.ObtenerAvisoPrevioAsync();
        var pagado = grupo.Pagado;
        var devolver = MontoADevolver(
            solicitud.MontoADevolver,
            pagado,
            conAvisoPrevio: grupo.FechaHoraSalida >= ahora.Add(avisoPrevio));

        Pago? devolucion = null;
        if (devolver > 0)
        {
            devolucion = new Pago(
                null,
                grupo.Id,
                devolver,
                MedioPago.Yape,
                TipoDeMovimiento.Devolucion,
                ahora,
                actor);
            ValidarPago(devolucion);
        }

        DatosDelViaje.TryDeterminarSentido(grupo.Origen, grupo.Destino, out var sentido);
        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            foreach (var pasaje in grupo.Pasajes)
            {
                await _pasajes.ActualizarAsync(Pasaje.Reconstruir(CrearGuardado(pasaje) with
                {
                    Estado = EstadoPasaje.Anulado,
                    MotivoDeAnulacion = motivo,
                    FechaDeAnulacion = ahora
                }));
            }

            // Las unidades eran solo de este grupo: se quitan y su conductor vuelve a la cola.
            foreach (var unidad in grupo.Unidades)
            {
                if (unidad.ConductorId is int conductorId)
                {
                    await _cola.DevolverAsync(conductorId, sentido, unidad.FechaHoraSalida);
                }

                await _unidades.EliminarAsync(unidad.Id);
            }

            if (devolucion is not null)
            {
                await _pagos.RegistrarAsync(devolucion);
            }

            await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
                OperacionCancelarGrupo,
                grupo.Pasajes.FirstOrDefault(pasaje => pasaje.EsResponsable)?.Id,
                null,
                JsonSerializer.Serialize(CrearGuardadoDeGrupo(grupo)),
                JsonSerializer.Serialize(new
                {
                    grupo = grupo.Codigo,
                    motivo,
                    pagado,
                    devuelto = devolver,
                    retenido = pagado - devolver
                })));
        });

        return await ObtenerGrupoAsync(grupo.Id) ?? grupo;
    }

    private static decimal MontoADevolver(decimal? indicado, decimal pagado, bool conAvisoPrevio)
    {
        if (conAvisoPrevio)
        {
            return indicado is null || indicado == pagado
                ? pagado
                : throw new ReglaDeNegocioException(
                    "Todavía hay aviso suficiente: se devuelve todo lo pagado.",
                    "montoADevolver");
        }

        if (indicado is not decimal monto)
        {
            // No se retiene dinero sin que la agencia lo haya decidido.
            return pagado <= 0
                ? 0
                : throw new ReglaDeNegocioException(
                    "Ya no hay aviso suficiente: indique cuánto se devuelve.",
                    "montoADevolver");
        }

        if (monto < 0 || monto > pagado || decimal.Round(monto, 2) != monto)
        {
            throw new ReglaDeNegocioException(
                "La devolución va de cero a lo pagado, con dos decimales como máximo.",
                "montoADevolver");
        }

        return monto;
    }

    private async Task<Pasaje> ObtenerHidratadoAsync(long pasajeId)
    {
        var pasaje = await _pasajes.BuscarAsync(pasajeId)
            ?? throw new ReglaDeNegocioException(
                "No se encontró el pasaje.",
                "id");

        return await _hidratador.HidratarAsync(pasaje);
    }

    private async Task<UnidadDeSalida> ObtenerUnidadAsync(
        Pasaje pasaje,
        long? unidadDeSalidaId)
    {
        var id = unidadDeSalidaId ?? pasaje.UnidadDeSalidaId
            ?? throw new ReglaDeNegocioException(
                "El pasaje no tiene una unidad de salida.",
                "unidadDeSalidaId");

        var unidad = await _unidades.BuscarAsync(id)
            ?? throw new ReglaDeNegocioException(
                "No se encontró la unidad de salida.",
                "unidadDeSalidaId");

        if (unidad.EsDeGrupo)
        {
            throw new ReglaDeNegocioException(
                "La unidad pertenece a un grupo y no admite pasajes individuales.",
                "unidadDeSalidaId");
        }

        if (!unidad.AdmitePasajes)
        {
            throw new ReglaDeNegocioException(
                "La unidad de salida ya fue autorizada o salió.",
                "unidadDeSalidaId");
        }

        return unidad;
    }

    private static IReadOnlyList<PagoSolicitado> PagosDe(
        IReadOnlyList<PagoSolicitado>? pagos) =>
        pagos as IReadOnlyList<PagoSolicitado> ?? pagos?.ToList() ?? [];

    private static List<PagoSolicitado> ValidarPagosAdicionales(
        IReadOnlyList<PagoSolicitado>? pagosSolicitados)
    {
        var pagos = PagosDe(pagosSolicitados).ToList();
        var medios = new HashSet<MedioPago>();

        // Efectivo, Yape o Plin, o dos de ellos (corrección de la llamada del 25/12/2026).
        if (pagos.Count > 2)
        {
            throw new ReglaDeNegocioException(
                "Use uno o dos medios de pago: Efectivo, Yape o Plin.",
                "pagosAdicionales");
        }

        foreach (var pago in pagos)
        {
            if (pago is null)
            {
                throw new ReglaDeNegocioException(
                    "Complete los datos del pago.",
                    "pagosAdicionales");
            }

            if (!medios.Add(pago.Medio))
            {
                throw new ReglaDeNegocioException(
                    "Cada medio de pago se registra una sola vez.",
                    "pagosAdicionales");
            }

            if (pago.Medio is not (MedioPago.Efectivo or MedioPago.Yape or MedioPago.Plin))
            {
                throw new ReglaDeNegocioException(
                    "Elija Efectivo, Yape o Plin.",
                    "pagosAdicionales");
            }

            if (pago.Importe <= 0)
            {
                throw new ReglaDeNegocioException(
                    "Escriba un monto mayor que cero.",
                    "pagosAdicionales");
            }

            if (decimal.Round(pago.Importe, 2) != pago.Importe)
            {
                throw new ReglaDeNegocioException(
                    "El importe solo puede tener dos decimales.",
                    "pagosAdicionales");
            }
        }

        return pagos;
    }

    private static void ValidarPago(Pago pago)
    {
        var error = pago.Validar().FirstOrDefault();
        if (error is not null)
        {
            throw new ReglaDeNegocioException(error.Mensaje, error.Campo);
        }
    }

    private Usuario Actor =>
        _contexto.Usuario
        ?? throw new InvalidOperationException("No se encontró el usuario de la sesión.");

    private Task<bool> YaSeRegistroAsync() =>
        _contexto.ClaveDeOperacion is Guid clave
            ? _bitacora.ExisteAsync(clave)
            : Task.FromResult(false);

    private async Task RegistrarBitacoraAsync(
        long pasajeId,
        string operacion,
        string valorAnterior,
        string valorNuevo)
    {
        await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
            operacion,
            pasajeId,
            null,
            valorAnterior,
            valorNuevo));
    }

    private async Task RegistrarBitacoraDeGrupoModificadoAsync(
        Grupo anterior,
        Grupo actualizado)
    {
        await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
            OperacionModificarGrupo,
            null,
            null,
            JsonSerializer.Serialize(CrearGuardadoDeGrupo(anterior)),
            JsonSerializer.Serialize(CrearGuardadoDeGrupo(actualizado))));
    }

    private static GrupoGuardado CrearGuardadoDeGrupo(Grupo grupo) =>
        new(
            grupo.Id,
            grupo.Codigo,
            grupo.TelefonoContacto,
            grupo.PrecioAcordado,
            grupo.Origen,
            grupo.Destino,
            grupo.LugarDeRecojo,
            grupo.FechaHoraSalida,
            grupo.FechaRegistro,
            grupo.CreadoPorId,
            grupo.CreadoPor,
            grupo.ClaveDeOperacion);

    private static PasajeGuardado CrearGuardado(Pasaje pasaje) =>
        new(
            pasaje.Id,
            pasaje.UnidadDeSalidaId,
            pasaje.GrupoId,
            pasaje.NumeroAsiento,
            pasaje.NombrePasajero,
            pasaje.TipoDocumento,
            pasaje.NumeroDocumento,
            pasaje.Celular,
            pasaje.Origen,
            pasaje.Destino,
            pasaje.FechaHoraSalida,
            pasaje.FechaVenta,
            pasaje.Importe,
            pasaje.Estado,
            pasaje.TipoRegistro,
            pasaje.EmisorId,
            pasaje.Emisor,
            pasaje.EsMenor,
            pasaje.NombrePadreMadre,
            pasaje.MotivoMenor,
            pasaje.EsResponsable,
            pasaje.CodigoDeGrupo,
            pasaje.MotivoDeAnulacion,
            pasaje.FechaDeAnulacion,
            pasaje.EsDiferido,
            TarifaOriginal: pasaje.TarifaOriginal);
}
