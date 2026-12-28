using System.Globalization;
using System.Text.Json;
using Kataleya.Aplicacion.Excepciones;
using Kataleya.Aplicacion.Time;
using Kataleya.Contratos;
using Kataleya.Dominio.DataObjects;
using Kataleya.Dominio.Entities;
using Kataleya.Dominio.Enums;
using Kataleya.Dominio.Interfaces;
using Kataleya.Dominio.ValueObjects;

namespace Kataleya.Aplicacion.Services;

public sealed class ServicioReservasYVentas
{
    private const string OperacionReserva = "Registrar reserva";
    private const string OperacionVenta = "Registrar venta";
    private const string OperacionGrupo = "Registrar grupo";
    private const string OperacionCobrarGrupo = "Cobrar saldo del grupo";
    private const string OperacionDiferido = "Registrar pasaje diferido";

    private readonly IRepositorioPasajes _pasajes;
    private readonly IRepositorioUnidadesSalida _unidades;
    private readonly IRepositorioGrupos _grupos;
    private readonly IRepositorioPagos _pagos;
    private readonly IRepositorioBoletos _boletos;
    private readonly ServicioBoletos _boletosDelGrupo;
    private readonly IRepositorioTarifas _tarifas;
    private readonly IRepositorioParametros _parametros;
    private readonly ServicioParametros _servicioParametros;
    private readonly HidratadorDePasajes _hidratador;
    private readonly ServicioBitacora _bitacora;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IReloj _reloj;
    private readonly ContextoDeOperacion _contexto;
    private readonly ISelloDeDiferidos _sello;

    public ServicioReservasYVentas(
        IRepositorioPasajes pasajes,
        IRepositorioUnidadesSalida unidades,
        IRepositorioGrupos grupos,
        IRepositorioPagos pagos,
        IRepositorioBoletos boletos,
        ServicioBoletos boletosDelGrupo,
        IRepositorioTarifas tarifas,
        IRepositorioParametros parametros,
        ServicioParametros servicioParametros,
        HidratadorDePasajes hidratador,
        ServicioBitacora bitacora,
        IUnidadDeTrabajo unidadDeTrabajo,
        IReloj reloj,
        ContextoDeOperacion contexto,
        ISelloDeDiferidos sello)
    {
        _pasajes = pasajes ?? throw new ArgumentNullException(nameof(pasajes));
        _unidades = unidades ?? throw new ArgumentNullException(nameof(unidades));
        _grupos = grupos ?? throw new ArgumentNullException(nameof(grupos));
        _pagos = pagos ?? throw new ArgumentNullException(nameof(pagos));
        _boletos = boletos ?? throw new ArgumentNullException(nameof(boletos));
        _boletosDelGrupo = boletosDelGrupo ?? throw new ArgumentNullException(nameof(boletosDelGrupo));
        _tarifas = tarifas ?? throw new ArgumentNullException(nameof(tarifas));
        _parametros = parametros ?? throw new ArgumentNullException(nameof(parametros));
        _servicioParametros = servicioParametros ?? throw new ArgumentNullException(nameof(servicioParametros));
        _hidratador = hidratador ?? throw new ArgumentNullException(nameof(hidratador));
        _bitacora = bitacora ?? throw new ArgumentNullException(nameof(bitacora));
        _unidadDeTrabajo = unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
        _sello = sello ?? throw new ArgumentNullException(nameof(sello));
    }

    public Task<Pasaje> RegistrarReservaAsync(SolicitudDePasaje solicitud) =>
        RegistrarAsync(solicitud, esVenta: false);

    public Task<Pasaje> RegistrarVentaAsync(SolicitudDePasaje solicitud) =>
        RegistrarAsync(solicitud, esVenta: true);

    public async Task<Pasaje> RegistrarDiferidoSelladoAsync(DiferidoSellado sellado)
    {
        ArgumentNullException.ThrowIfNull(sellado);

        var solicitud = await _sello.AbrirAsync(sellado.Contenido) with { EscritoSinConexion = true };
        try
        {
            return await RegistrarDiferidoAsync(solicitud);
        }
        catch (AsientoOcupadoException excepcion)
        {
            excepcion.Data["solicitudEscrita"] = solicitud;
            throw;
        }
        catch (ReglaDeNegocioException excepcion)
        {
            excepcion.Data["solicitudEscrita"] = solicitud;
            throw;
        }
    }

    public async Task<Pasaje> RegistrarDiferidoAsync(SolicitudDePasaje solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var actor = Actor;
        var ahora = _reloj.Ahora;
        var talonario = solicitud.Talonario
            ?? throw new ReglaDeNegocioException(
                "Escriba el número de boleto del talonario.",
                "numeroBoleto");
        var emision = solicitud.FechaHoraEmisionTalonario
            ?? throw new ReglaDeNegocioException(
                "Escriba la fecha y hora de emisión del talonario.",
                "fechaHoraEmisionTalonario");

        if (await YaSeRegistroAsync())
        {
            var registrado = await _boletos.BuscarPorNumeroAsync(
                talonario.Serie,
                talonario.Correlativo);

            if (registrado is not null)
            {
                var pasajeRegistrado = await _pasajes.BuscarAsync(registrado.PasajeId);
                if (pasajeRegistrado is not null)
                {
                    return await _hidratador.HidratarAsync(pasajeRegistrado);
                }
            }
        }

        var fechaEmision = emision.Kind == DateTimeKind.Utc
            ? emision
            : ZonaHorariaLima.ALocalAUtc(emision);

        if (fechaEmision > ahora)
        {
            throw new ReglaDeNegocioException(
                "La fecha de emisión no puede ser posterior a este momento.",
                "fechaHoraEmisionTalonario");
        }

        if (await _boletos.BuscarPorNumeroAsync(
                talonario.Serie,
                talonario.Correlativo) is not null)
        {
            throw new ReglaDeNegocioException(
                "Ese número de boleto ya está registrado.",
                "numeroBoleto");
        }

        if (solicitud.UnidadDeSalidaId is not long unidadDeSalidaId)
        {
            throw new ReglaDeNegocioException(
                "Elija la unidad de salida.",
                "unidadDeSalidaId");
        }

        var unidad = await _unidades.BuscarAsync(unidadDeSalidaId)
            ?? throw new ReglaDeNegocioException(
                "No se encontró la unidad de salida.",
                "unidadDeSalidaId");

        if (unidad.EsDeGrupo)
        {
            throw new ReglaDeNegocioException(
                "La unidad pertenece a un grupo y no admite pasajes individuales.",
                "unidadDeSalidaId");
        }

        if (unidad.FechaHoraSalida < fechaEmision || unidad.FechaHoraSalida > fechaEmision.AddDays(7))
        {
            throw new ReglaDeNegocioException(
                "La salida debe ser desde la emisión del boleto hasta 7 días después.",
                "fechaSalida");
        }

        var tipo = await _parametros.BuscarTipoDeVehiculoAsync(unidad.TipoVehiculoId)
            ?? throw new ReglaDeNegocioException(
                "No se encontró el tipo de vehículo de la unidad.",
                "unidadDeSalidaId");

        var viaje = new DatosDelViaje(
            solicitud.Origen,
            solicitud.Destino,
            unidad.FechaHoraSalida).Normalizar();

        await ValidarDestinosDelPasajeAsync(viaje);

        var (importe, tarifaOriginal) = await ResolverPrecioAsync(unidad, solicitud.ImporteAcordado);
        var pagos = PagosDe(solicitud.Pagos);

        var pasaje = new Pasaje(
            unidad,
            solicitud,
            viaje,
            importe,
            EstadoPasaje.Pagado,
            actor,
            ahora,
            esDiferido: true,
            tarifaOriginal: tarifaOriginal);

        var errores = pasaje.ValidarDatosDelPasajero();
        errores.AddRange(pasaje.ValidarContacto());
        errores.AddRange(pasaje.ValidarRuta());
        errores.AddRange(pasaje.ValidarMenor());
        errores.AddRange(pasaje.ValidarAsientoYVenta());

        if (pasaje.NumeroAsiento is null or < 1 || pasaje.NumeroAsiento > tipo.CantidadDeAsientos)
        {
            errores.Add(new ErrorDeCampo("numeroAsiento", $"Elija un asiento entre 1 y {tipo.CantidadDeAsientos}."));
        }

        if (!DatosDelViaje.TryDeterminarSentido(viaje.Origen, viaje.Destino, out var sentido))
        {
            errores.Add(new ErrorDeCampo("destino", "El origen y el destino deben corresponder a Huancayo e Ica."));
        }
        else if (sentido != unidad.Sentido)
        {
            errores.Add(new ErrorDeCampo("destino", "El origen y el destino no corresponden al sentido de la salida."));
        }

        var primerError = errores.FirstOrDefault();
        if (primerError is not null)
        {
            var codigo = primerError.Campo == "importe" ? "VAL-01" : null;
            throw new ReglaDeNegocioException(primerError.Mensaje, primerError.Campo, codigo);
        }

        ValidarPagosDelDiferido(pagos, importe);

        var ocupante = await _pasajes.BuscarPorAsientoAsync(
            unidad.Id,
            solicitud.NumeroAsiento);
        if (ocupante is not null)
        {
            var codigoOcupante = $"P-{ocupante.Id:D4}";
            throw new AsientoOcupadoException(
                "El asiento ya está ocupado por otro pasaje de esa salida. Elija otro asiento; el número del talonario se conserva.",
                new AsientoOcupado(
                    solicitud.NumeroAsiento,
                    codigoOcupante,
                    ZonaHorariaLima.AHoraLocal(ocupante.FechaVenta)));
        }

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            var id = await _pasajes.RegistrarAsync(pasaje);
            pasaje.AsignarId(id);

            foreach (var pagoSolicitado in pagos)
            {
                var pago = new Pago(
                    id,
                    null,
                    pagoSolicitado.Importe,
                    pagoSolicitado.Medio,
                    TipoDeMovimiento.Pago,
                    ahora,
                    actor);

                await _pagos.RegistrarAsync(pago);
                pasaje.AgregarPago(pago);
            }

            var boleto = await _boletos.RegistrarAsync(
                id,
                talonario.Serie,
                talonario.Correlativo,
                fechaEmision,
                actor.Id,
                actor.NombrePersona);

            pasaje.FijarBoleto(boleto);
            await RegistrarBitacoraDiferidaAsync(pasaje, pagos);
        });

        return pasaje;
    }

    private async Task<Pasaje> RegistrarAsync(SolicitudDePasaje solicitud, bool esVenta)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var actor = Actor;
        var operacion = esVenta ? OperacionVenta : OperacionReserva;
        var ahora = _reloj.Ahora;

        var (unidad, crearUnidad) = await ResolverUnidadAsync(solicitud);

        if (await YaSeRegistroAsync() && unidad.Id > 0)
        {
            var registrado = await _pasajes.BuscarPorAsientoAsync(
                unidad.Id,
                solicitud.NumeroAsiento);

            if (registrado is not null)
            {
                return await _hidratador.HidratarAsync(registrado);
            }
        }

        if (unidad.EsDeGrupo)
        {
            throw new ReglaDeNegocioException(
                "La unidad pertenece a un grupo y no admite pasajes individuales.",
                "unidadDeSalidaId");
        }

        if (!unidad.AdmitePasajes)
        {
            throw UnidadQueNoAdmitePasajes(unidad.Estado);
        }

        var plazo = await _servicioParametros.ObtenerPlazoDeReservaAsync();

        // RP-5: una unidad de hoy que se atrasó y todavía no marcó su salida sigue vendiendo.
        var atrasadaDeHoy = !crearUnidad &&
            ZonaHorariaLima.FechaLocal(unidad.FechaHoraSalida) == ZonaHorariaLima.FechaLocal(ahora);

        if ((unidad.FechaHoraSalida <= ahora && !atrasadaDeHoy) ||
            unidad.FechaHoraSalida > ahora.AddDays(plazo))
        {
            throw new ReglaDeNegocioException(
                $"La salida debe ser desde ahora hasta dentro de {plazo} días.",
                "fechaHoraSalida");
        }

        var tipo = await _parametros.BuscarTipoDeVehiculoAsync(unidad.TipoVehiculoId)
            ?? throw new ReglaDeNegocioException(
                "No se encontró el tipo de vehículo de la unidad.",
                "unidadDeSalidaId");

        var viaje = new DatosDelViaje(
            solicitud.Origen,
            solicitud.Destino,
            unidad.FechaHoraSalida).Normalizar();

        await ValidarDestinosDelPasajeAsync(viaje);

        var (importe, tarifaOriginal) = await ResolverPrecioAsync(unidad, solicitud.ImporteAcordado);
        var pasaje = new Pasaje(
            unidad,
            solicitud,
            viaje,
            importe,
            EstadoPasaje.Reservado,
            actor,
            ahora,
            tarifaOriginal: tarifaOriginal);

        var errores = pasaje.ValidarDatosDelPasajero();
        errores.AddRange(pasaje.ValidarContacto());
        errores.AddRange(pasaje.ValidarRuta());
        errores.AddRange(pasaje.ValidarMenor());
        errores.AddRange(pasaje.ValidarAsientoYVenta());

        if (pasaje.NumeroAsiento is null or < 1 || pasaje.NumeroAsiento > tipo.CantidadDeAsientos)
        {
            errores.Add(new ErrorDeCampo("numeroAsiento", $"Elija un asiento entre 1 y {tipo.CantidadDeAsientos}."));
        }

        if (!DatosDelViaje.TryDeterminarSentido(viaje.Origen, viaje.Destino, out var sentido))
        {
            errores.Add(new ErrorDeCampo("destino", "El origen y el destino deben corresponder a Huancayo e Ica."));
        }
        else if (sentido != unidad.Sentido)
        {
            errores.Add(new ErrorDeCampo("destino", "El origen y el destino no corresponden al sentido de la salida."));
        }

        var primerError = errores.FirstOrDefault();
        if (primerError is not null)
        {
            var codigo = primerError.Campo == "importe" ? "VAL-01" : null;
            throw new ReglaDeNegocioException(primerError.Mensaje, primerError.Campo, codigo);
        }

        if (!crearUnidad &&
            await _pasajes.AsientoEstaOcupadoAsync(
                unidad.Id,
                solicitud.NumeroAsiento))
        {
            throw new ReglaDeNegocioException(
                "Ese asiento ya está ocupado para esta salida. Actualice el mapa de asientos.",
                "numeroAsiento");
        }

        var pagos = PrepararPagos(solicitud.Pagos, pasaje, actor, esVenta, ahora);

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            if (crearUnidad)
            {
                var unidadId = await _unidades.RegistrarAsync(unidad);
                unidad.AsignarId(unidadId);
                pasaje = new Pasaje(
                    unidad,
                    solicitud,
                    viaje,
                    importe,
                    EstadoPasaje.Reservado,
                    actor,
                    ahora,
                    tarifaOriginal: tarifaOriginal);
            }

            var id = await _pasajes.RegistrarAsync(pasaje);
            pasaje.AsignarId(id);

            foreach (var pagoSolicitado in pagos)
            {
                var pagoDelPasaje = new Pago(
                    id,
                    null,
                    pagoSolicitado.Importe,
                    pagoSolicitado.Medio,
                    TipoDeMovimiento.Pago,
                    ahora,
                    actor);

                await _pagos.RegistrarAsync(pagoDelPasaje);
                pasaje.AgregarPago(pagoDelPasaje);
            }

            if (pasaje.Estado != EstadoPasaje.Reservado)
            {
                await _pasajes.ActualizarEstadoAsync(id, pasaje.Estado);
            }

            if (pasaje.Estado == EstadoPasaje.Pagado && pasaje.Boleto is null)
            {
                var boleto = await _boletos.EmitirAsync(
                    id,
                    NumeroDeBoleto.SeriePredeterminada,
                    ahora,
                    actor.Id,
                    actor.NombrePersona);

                pasaje.FijarBoleto(boleto);
            }

            await RegistrarBitacoraAsync(operacion, pasaje, pagos);
        });

        return pasaje;
    }

    private async Task<(UnidadDeSalida Unidad, bool Crear)> ResolverUnidadAsync(
        SolicitudDePasaje solicitud)
    {
        if (solicitud.UnidadDeSalidaId is long unidadId && unidadId > 0)
        {
            var existente = await _unidades.BuscarAsync(unidadId)
                ?? throw new ReglaDeNegocioException(
                    "No se encontró la unidad de salida.",
                    "unidadDeSalidaId");

            return (existente, false);
        }

        if (solicitud.FechaHoraSalida is null)
        {
            throw new ReglaDeNegocioException(
                "Elija la fecha y hora de salida.",
                "fechaHoraSalida");
        }

        var fechaHoraSalida = solicitud.FechaHoraSalida.Value.Kind == DateTimeKind.Utc
            ? solicitud.FechaHoraSalida.Value
            : ZonaHorariaLima.ALocalAUtc(solicitud.FechaHoraSalida.Value);

        if (!DatosDelViaje.TryDeterminarSentido(
                solicitud.Origen,
                solicitud.Destino,
                out var sentido))
        {
            throw new ReglaDeNegocioException(
                "El origen y el destino deben corresponder a Huancayo e Ica.",
                "destino");
        }

        var unidades = await _unidades.ListarPorSalidaAsync(sentido, fechaHoraSalida);
        var abiertas = unidades
            .Where(unidad => unidad.Estado
                is EstadoUnidadDeSalida.Abierta or EstadoUnidadDeSalida.ConConductor)
            .ToList();

        if (unidades.Count > 0 && abiertas.Count == 0)
        {
            throw UnidadQueNoAdmitePasajes(
                unidades.Any(unidad => unidad.Estado == EstadoUnidadDeSalida.Autorizada)
                    ? EstadoUnidadDeSalida.Autorizada
                    : EstadoUnidadDeSalida.EnViaje);
        }

        var disponible = abiertas
            .Where(unidad => unidad.AsientosOcupados.Count < unidad.CantidadAsientos)
            .OrderBy(unidad => unidad.Numero)
            .FirstOrDefault();

        if (disponible is not null)
        {
            var existente = await _unidades.BuscarAsync(disponible.Id)
                ?? throw new ReglaDeNegocioException(
                    "No se encontró la unidad de salida.",
                    "unidadDeSalidaId");

            return (existente, false);
        }

        if (unidades.Count > 0)
        {
            throw new ReglaDeNegocioException(
                "Las unidades de esa salida están llenas. Abra otra unidad para continuar.",
                "unidadDeSalidaId");
        }

        var tipoPorDefecto = await _servicioParametros.ObtenerTipoDeVehiculoPorDefectoAsync();
        return (
            new UnidadDeSalida(1, sentido, tipoPorDefecto.Id, fechaHoraSalida, Actor),
            true);
    }

    private static ReglaDeNegocioException UnidadQueNoAdmitePasajes(EstadoUnidadDeSalida estado) =>
        estado == EstadoUnidadDeSalida.Autorizada
            ? new("Esa salida ya fue autorizada. Elija otra unidad.", "unidadDeSalidaId")
            : new("Ese horario ya salió. Elija otro.", "fechaHoraSalida", "RP-6");

    private async Task ValidarDestinosDelPasajeAsync(DatosDelViaje viaje)
    {
        var destinos = await _servicioParametros.ObtenerDestinosAsync();

        if (!destinos.Any(destino =>
                DatosDelViaje.SonElMismoLugar(destino.Nombre, viaje.Origen)))
        {
            throw new ReglaDeNegocioException(
                "Elija el origen de la lista de destinos.",
                "origen");
        }

        if (!destinos.Any(destino =>
                DatosDelViaje.SonElMismoLugar(destino.Nombre, viaje.Destino)))
        {
            throw new ReglaDeNegocioException(
                "Elija el destino de la lista de destinos.",
                "destino");
        }
    }


    public async Task<Grupo> RegistrarGrupoAsync(SolicitudDeGrupo solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        var actor = Actor;
        var ahora = _reloj.Ahora;

        if (_contexto.ClaveDeOperacion is Guid clave)
        {
            var registrado = await _grupos.BuscarPorClaveDeOperacionAsync(clave);
            if (registrado is not null)
            {
                return await HidratarGrupoAsync(registrado);
            }
        }

        var integrantes = solicitud.Integrantes as IReadOnlyList<IntegranteDeGrupo>
            ?? solicitud.Integrantes?.ToList()
            ?? [];
        var tipos = solicitud.TiposDeVehiculo as IReadOnlyList<short>
            ?? solicitud.TiposDeVehiculo?.ToList()
            ?? [];

        if (tipos.Count == 0)
        {
            var tipoPorDefecto = await _servicioParametros.ObtenerTipoDeVehiculoPorDefectoAsync();
            tipos = [tipoPorDefecto.Id];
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

        var grupo = new Grupo(
            "G0000",
            solicitud.TelefonoContacto,
            solicitud.PrecioAcordado,
            viaje,
            solicitud.LugarDeRecojo,
            actor,
            ahora,
            _contexto.ClaveDeOperacion);

        var errores = new List<ErrorDeCampo>();
        for (var indice = 0; indice < integrantes.Count; indice++)
        {
            var integrante = integrantes[indice]
                ?? throw new ReglaDeNegocioException(
                    "Complete los datos de todos los integrantes.",
                    $"integrantes[{indice}]");

            var pasaje = new Pasaje(
                0,
                grupo.Codigo,
                integrante,
                viaje,
                grupo.PrecioAcordado,
                EstadoPasaje.Reservado,
                actor,
                ahora);

            foreach (var error in pasaje.ValidarDatosDelPasajero())
            {
                errores.Add(new ErrorDeCampo($"integrantes[{indice}].{error.Campo}", error.Mensaje));
            }

            grupo.AgregarPasaje(pasaje);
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
            grupo.AgregarUnidad(new UnidadDeSalida(
                tiposValidos.Count,
                0L,
                tipo.Id,
                fechaHoraSalida,
                actor));
        }

        if (integrantes.Count > capacidadTotal)
        {
            throw new ReglaDeNegocioException(
                $"Hay {integrantes.Count} integrantes y {capacidadTotal} asientos. " +
                "Agregue otra unidad o elija un vehículo más grande.",
                "tiposDeVehiculo",
                "VAL-04");
        }

        errores.AddRange(grupo.Validar());

        var primerError = errores.FirstOrDefault();
        if (primerError is not null)
        {
            throw new ReglaDeNegocioException(
                primerError.Mensaje,
                primerError.Campo);
        }

        var pagos = ValidarPagosDeGrupo(solicitud.Pagos, grupo.PrecioAcordado);
        var codigo = await _grupos.SiguienteCodigoAsync();
        grupo = new Grupo(
            codigo,
            grupo.TelefonoContacto,
            grupo.PrecioAcordado,
            grupo.Viaje,
            grupo.LugarDeRecojo,
            actor,
            grupo.FechaRegistro,
            grupo.ClaveDeOperacion);

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            var id = await _grupos.RegistrarAsync(grupo);
            grupo.AsignarId(id);

            for (var indice = 0; indice < tiposValidos.Count; indice++)
            {
                var unidad = new UnidadDeSalida(
                    indice + 1,
                    grupo.Id,
                    tiposValidos[indice].Id,
                    fechaHoraSalida,
                    actor);

                var unidadId = await _unidades.RegistrarAsync(unidad);
                unidad.AsignarId(unidadId);
                grupo.AgregarUnidad(unidad);
            }

            foreach (var integrante in integrantes)
            {
                var pasaje = new Pasaje(
                    grupo.Id,
                    grupo.Codigo,
                    integrante,
                    grupo.Viaje,
                    grupo.PrecioAcordado,
                    pagos.Count == 0 ? EstadoPasaje.Reservado : EstadoPasaje.Pagado,
                    actor,
                    ahora);

                var pasajeId = await _pasajes.RegistrarAsync(pasaje);
                pasaje.AsignarId(pasajeId);
                grupo.AgregarPasaje(pasaje);
            }

            var erroresDelGrupo = grupo.Validar();
            if (erroresDelGrupo.Count > 0)
            {
                var error = erroresDelGrupo[0];
                throw new ReglaDeNegocioException(error.Mensaje, error.Campo);
            }

            if (pagos.Count > 0)
            {
                await GuardarPagosDelGrupoAsync(grupo, pagos, actor, ahora);

                foreach (var pasaje in grupo.Pasajes)
                {
                    if (pasaje.Estado != EstadoPasaje.Pagado)
                    {
                        await _pasajes.ActualizarEstadoAsync(pasaje.Id, pasaje.Estado);
                    }
                }

                await EmitirBoletoDelGrupoAsync(grupo);
            }

            await RegistrarBitacoraDeGrupoAsync(grupo, solicitud);
        });

        return grupo;
    }

    /// <summary>
    /// RF-25 y RF-31: cobra un grupo que quedó reservado, una sola vez y por el monto total. Los
    /// pasajes quedan pagados y se emite el boleto del grupo. Nulo si el grupo no existe.
    /// </summary>
    public async Task<Grupo?> CobrarGrupoAsync(long grupoId, IReadOnlyList<PagoSolicitado>? pagosSolicitados)
    {
        var actor = Actor;
        if (await _grupos.BuscarAsync(grupoId) is not Grupo guardado)
        {
            return null;
        }

        var grupo = await HidratarGrupoAsync(guardado);
        if (await YaSeRegistroAsync())
        {
            return grupo;
        }

        if (grupo.Saldo <= 0)
        {
            throw new ReglaDeNegocioException("El grupo ya está pagado.", "estado");
        }

        if (grupo.Pasajes.All(pasaje => pasaje.Estado is EstadoPasaje.Anulado or EstadoPasaje.NoSePresento))
        {
            throw new ReglaDeNegocioException("El grupo no admite cobros en su estado actual.", "estado");
        }

        var pagos = ValidarPagosDeGrupo(pagosSolicitados, grupo.Saldo);
        if (pagos.Count == 0)
        {
            throw new ReglaDeNegocioException("Escriba un monto mayor que cero.", "pagos");
        }

        await _unidadDeTrabajo.EjecutarEnTransaccionAsync(async () =>
        {
            await GuardarPagosDelGrupoAsync(grupo, pagos, actor, _reloj.Ahora);
            foreach (var pasaje in grupo.Pasajes.Where(pasaje => pasaje.Estado == EstadoPasaje.Pagado))
            {
                await _pasajes.ActualizarEstadoAsync(pasaje.Id, pasaje.Estado);
            }

            await EmitirBoletoDelGrupoAsync(grupo);
            await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
                OperacionCobrarGrupo,
                grupo.Pasajes.First(pasaje => pasaje.EsResponsable).Id,
                null,
                null,
                JsonSerializer.Serialize(new
                {
                    grupo = grupo.Codigo,
                    pagado = grupo.Pagado,
                    efectivo = pagos.Where(pago => pago.Medio == MedioPago.Efectivo).Sum(pago => pago.Importe),
                    yape = pagos.Where(pago => pago.Medio == MedioPago.Yape).Sum(pago => pago.Importe),
                    plin = pagos.Where(pago => pago.Medio == MedioPago.Plin).Sum(pago => pago.Importe)
                })));
        });

        return grupo;
    }

    private async Task GuardarPagosDelGrupoAsync(
        Grupo grupo,
        IEnumerable<PagoSolicitado> pagos,
        Usuario actor,
        DateTime ahora)
    {
        foreach (var pagoSolicitado in pagos)
        {
            var pagoDelGrupo = new Pago(
                null,
                grupo.Id,
                pagoSolicitado.Importe,
                pagoSolicitado.Medio,
                TipoDeMovimiento.Pago,
                ahora,
                actor);

            await _pagos.RegistrarAsync(pagoDelGrupo);
            grupo.AgregarPago(pagoDelGrupo);
        }
    }

    private async Task EmitirBoletoDelGrupoAsync(Grupo grupo)
    {
        var boleto = await _boletosDelGrupo.EmitirDelGrupoAsync(grupo);
        grupo.Pasajes.First(pasaje => pasaje.EsResponsable).FijarBoleto(boleto);
    }

    private static IReadOnlyList<PagoSolicitado> PagosDe(
        IReadOnlyList<PagoSolicitado>? pagos) =>
        pagos as IReadOnlyList<PagoSolicitado> ?? pagos?.ToList() ?? [];

    private static void ValidarPagosSolicitados(IReadOnlyList<PagoSolicitado> pagos)
    {
        var medios = new HashSet<MedioPago>();

        // Efectivo, Yape o Plin, o dos de ellos (corrección de la llamada del 25/12/2026).
        if (pagos.Count > MaximoDeMediosDePago)
        {
            throw new ReglaDeNegocioException(
                MensajeMaximoDeMedios,
                "pagos");
        }

        foreach (var pago in pagos)
        {
            if (pago is null)
            {
                throw new ReglaDeNegocioException(
                    "Complete los datos del pago.",
                    "pagos");
            }

            if (!medios.Add(pago.Medio))
            {
                throw new ReglaDeNegocioException(
                    "Cada medio de pago se registra una sola vez.",
                    "pagos");
            }

            if (!EsMedioAdmitido(pago.Medio))
            {
                throw new ReglaDeNegocioException(
                    MensajeMedioNoAdmitido,
                    "pagos");
            }

            if (pago.Importe <= 0)
            {
                throw new ReglaDeNegocioException(
                    "Escriba un monto mayor que cero.",
                    "pagos");
            }

            if (decimal.Round(pago.Importe, 2) != pago.Importe)
            {
                throw new ReglaDeNegocioException(
                    "El importe solo puede tener dos decimales.",
                    "pagos");
            }
        }
    }

    private static List<PagoSolicitado> PrepararPagos(
        IReadOnlyList<PagoSolicitado>? pagosSolicitados,
        Pasaje pasaje,
        Usuario actor,
        bool esVenta,
        DateTime ahora)
    {
        var pagos = PagosDe(pagosSolicitados).ToList();

        // «Paga ahora» se compara con el precio de ESTE pasaje (Importe), no con la tarifa:
        // igual al precio, venta pagada; menor, reserva con adelanto; mayor, no se guarda.
        if (pagos.Count == 0)
        {
            if (esVenta)
            {
                throw new ReglaDeNegocioException(
                    $"Falta {Soles(pasaje.Importe)} para completar el precio del pasaje. " +
                    "Regístrelo como reserva o complete el pago.",
                    "pagos",
                    "PAG-02");
            }

            return pagos;
        }

        ValidarPagosSolicitados(pagos);
        var total = pagos.Sum(pago => pago.Importe);

        if (total > pasaje.Importe)
        {
            throw new ReglaDeNegocioException(
                $"Lo que paga ahora ({Soles(total)}) es mayor que el precio " +
                $"({Soles(pasaje.Importe)}). Corríjalo.",
                "pagos",
                "PAG-01");
        }

        if (esVenta && total < pasaje.Importe)
        {
            throw new ReglaDeNegocioException(
                $"Falta {Soles(pasaje.Importe - total)} para completar el precio del pasaje. " +
                "Regístrelo como reserva o complete el pago.",
                "pagos",
                "PAG-02");
        }

        if (!esVenta && total == pasaje.Importe)
        {
            throw new ReglaDeNegocioException(
                $"Paga ahora cubre todo el precio del pasaje ({Soles(pasaje.Importe)}). " +
                "Regístrelo como venta para emitir el boleto.",
                "pagos");
        }

        return pagos;
    }

    private static List<PagoSolicitado> ValidarPagosDeGrupo(
        IReadOnlyList<PagoSolicitado>? pagosSolicitados,
        decimal precioAcordado)
    {
        var pagos = PagosDe(pagosSolicitados).ToList();

        if (pagos.Count == 0)
        {
            return pagos;
        }

        ValidarPagosSolicitados(pagos);
        var total = pagos.Sum(pago => pago.Importe);

        // Un grupo se paga completo, en una sola vez (RF-31): al registrarlo o después, con
        // POST /grupos/{id}/cobros si quedó reservado.
        if (total > precioAcordado)
        {
            throw new ReglaDeNegocioException(
                $"Lo que paga ahora ({Soles(total)}) es mayor que el precio " +
                $"({Soles(precioAcordado)}). Corríjalo.",
                "pagos",
                "PAG-01");
        }

        if (total < precioAcordado)
        {
            throw new ReglaDeNegocioException(
                $"Falta {Soles(precioAcordado - total)} para completar el precio del grupo. " +
                "Complete el pago.",
                "pagos",
                "PAG-02");
        }

        return pagos;
    }

    private static void ValidarPagosDelDiferido(
        IReadOnlyList<PagoSolicitado> pagos,
        decimal importe)
    {
        if (pagos.Count == 0)
        {
            throw new ReglaDeNegocioException(
                "Registre el pago del pasaje.",
                "pagos");
        }

        ValidarPagosSolicitados(pagos);
        var total = pagos.Sum(pago => pago.Importe);

        if (total != importe)
        {
            throw new ReglaDeNegocioException(
                $"Deben sumar S/ {importe:0.00} y suman S/ {total:0.00}.",
                "pagos");
        }
    }

    private async Task<Grupo> HidratarGrupoAsync(Grupo grupo)
    {
        foreach (var unidad in await _unidades.ListarPorGrupoAsync(grupo.Id))
        {
            grupo.AgregarUnidad(unidad);
        }

        foreach (var pasaje in await _pasajes.ListarPorGrupoAsync(grupo.Id))
        {
            await _hidratador.HidratarAsync(pasaje);
            grupo.AgregarPasaje(pasaje);
        }

        foreach (var pago in await _pagos.ListarPorGrupoAsync(grupo.Id))
        {
            grupo.AgregarPago(pago);
        }

        return grupo;
    }

    private async Task RegistrarBitacoraDeGrupoAsync(
        Grupo grupo,
        SolicitudDeGrupo solicitud)
    {
        var pagos = PagosDe(solicitud.Pagos);
        var guardado = new GrupoGuardado(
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

        await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
            OperacionGrupo,
            null,
            null,
            null,
            JsonSerializer.Serialize(new
            {
                grupo = guardado,
                solicitud.TiposDeVehiculo,
                solicitud.Integrantes,
                pagos,
                efectivo = pagos
                    .Where(pago => pago.Medio == MedioPago.Efectivo)
                    .Sum(pago => pago.Importe),
                yape = pagos
                    .Where(pago => pago.Medio == MedioPago.Yape)
                    .Sum(pago => pago.Importe),
                plin = pagos
                    .Where(pago => pago.Medio == MedioPago.Plin)
                    .Sum(pago => pago.Importe)
            })));
    }

    // Corrección de la llamada del 25/12/2026: el precio del pasaje empieza con la tarifa vigente
    // y se puede cambiar al registrar, en cualquier rol. La tarifa sigue siendo obligatoria
    // (VAL-01). Si el precio escrito es distinto, se guarda también la tarifa original.
    private async Task<(decimal Precio, decimal? TarifaOriginal)> ResolverPrecioAsync(
        UnidadDeSalida unidad,
        decimal? precioEscrito)
    {
        var tarifa = await ObtenerTarifaAsync(unidad);

        if (precioEscrito is not decimal precio)
        {
            return (tarifa, null);
        }

        if (!Pasaje.EsPrecioValido(precio))
        {
            throw new ReglaDeNegocioException(
                Pasaje.MensajePrecioNoValido,
                "importe");
        }

        return precio == tarifa
            ? (tarifa, null)
            : (precio, tarifa);
    }

    private const int MaximoDeMediosDePago = 2;

    private const string MensajeMaximoDeMedios =
        "Use uno o dos medios de pago: Efectivo, Yape o Plin.";

    private const string MensajeMedioNoAdmitido = "Elija Efectivo, Yape o Plin.";

    private static bool EsMedioAdmitido(MedioPago medio) =>
        medio is MedioPago.Efectivo or MedioPago.Yape or MedioPago.Plin;

    private static string Soles(decimal valor) =>
        $"S/ {valor.ToString("0.00", CultureInfo.InvariantCulture)}";

    private async Task<decimal> ObtenerTarifaAsync(UnidadDeSalida unidad)
    {
        var fecha = ZonaHorariaLima.FechaLocal(unidad.FechaHoraSalida);
        var sentido = unidad.Sentido
            ?? throw new InvalidOperationException(
                "Solo las unidades individuales tienen una tarifa por sentido.");
        var tarifa = await _tarifas.BuscarVigenteAsync(fecha, sentido)
            ?? throw new ReglaDeNegocioException(
                "No hay una tarifa vigente para ese sentido y fecha.",
                "tarifa",
                "VAL-01");

        return tarifa.Importe;
    }


    private Usuario Actor =>
        _contexto.Usuario
        ?? throw new InvalidOperationException("No se encontró el usuario de la sesión.");

    private Task<bool> YaSeRegistroAsync() =>
        _contexto.ClaveDeOperacion is Guid clave
            ? _bitacora.ExisteAsync(clave)
            : Task.FromResult(false);

    private async Task RegistrarBitacoraAsync(
        string operacion,
        Pasaje pasaje,
        IReadOnlyList<PagoSolicitado> pagos)
    {
        var guardado = new PasajeGuardado(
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

        await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
            operacion,
            pasaje.Id,
            null,
            null,
            JsonSerializer.Serialize(new
            {
                pasaje = guardado,
                pagos,
                efectivo = pagos
                    .Where(pago => pago.Medio == MedioPago.Efectivo)
                    .Sum(pago => pago.Importe),
                yape = pagos
                    .Where(pago => pago.Medio == MedioPago.Yape)
                    .Sum(pago => pago.Importe),
                plin = pagos
                    .Where(pago => pago.Medio == MedioPago.Plin)
                    .Sum(pago => pago.Importe),
                precio = PrecioParaBitacora(pasaje)
            })));
    }

    private async Task RegistrarBitacoraDiferidaAsync(
        Pasaje pasaje,
        IReadOnlyList<PagoSolicitado> pagos)
    {
        var boleto = pasaje.Boleto
            ?? throw new InvalidOperationException("El pasaje diferido no tiene boleto.");

        var guardado = new PasajeGuardado(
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

        await _bitacora.RegistrarAsync(new MovimientoDeBitacora(
            OperacionDiferido,
            pasaje.Id,
            null,
            null,
            JsonSerializer.Serialize(new
            {
                pasaje = guardado,
                pagos,
                efectivo = pagos
                    .Where(pago => pago.Medio == MedioPago.Efectivo)
                    .Sum(pago => pago.Importe),
                yape = pagos
                    .Where(pago => pago.Medio == MedioPago.Yape)
                    .Sum(pago => pago.Importe),
                plin = pagos
                    .Where(pago => pago.Medio == MedioPago.Plin)
                    .Sum(pago => pago.Importe),
                precio = PrecioParaBitacora(pasaje),
                boleto = new BoletoGuardado(
                    boleto.Id,
                    boleto.PasajeId,
                    boleto.Numero.Serie,
                    boleto.Numero.Correlativo,
                    boleto.FechaEmision,
                    boleto.EmitidoPorId,
                    boleto.EmitidoPor),
                fechaHoraRegistro = pasaje.FechaVenta,
                fechaHoraEmision = boleto.FechaEmision
            })));
    }

    // Cambio de precio en la bitácora (R5): el precio del pasaje, la tarifa vigente si el
    // precio se cambió y una marca para buscarlo, como «Precio cambiado (tarifa S/ 120.00)».
    private static object PrecioParaBitacora(Pasaje pasaje) => new
    {
        precioDelPasaje = pasaje.Importe,
        tarifaOriginal = pasaje.TarifaOriginal,
        precioCambiado = pasaje.PrecioCambiado,
        nota = pasaje.PrecioCambiado && pasaje.TarifaOriginal is decimal tarifa
            ? $"Precio cambiado (tarifa {Soles(tarifa)})"
            : null
    };
}
