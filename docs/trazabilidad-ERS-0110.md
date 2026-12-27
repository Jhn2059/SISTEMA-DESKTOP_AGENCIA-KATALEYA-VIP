# Trazabilidad: ERS 0110 frente al programa

Documento revisado: «ERS Agencia KATALEYA - Versionar.docx», versión 0110 (05/12/2026).
Programa revisado: rama local `kataleya-v3-local`, commit `b20958b` más la corrección de RF-32 (sin commit). Pruebas automatizadas: 184 de 184 correctas.

## Resumen

| Estado | Requisitos |
|---|---|
| Cumple | 88 |
| Parcial | 10 |
| Sin evidencia | 6 |
| Fuera del código | 1 |
| Vacío | 1 |
| No aplica | 1 |

Estados: **Cumple** (implementado), **Parcial** (falta una parte), **Vacío** (no implementado), **Sin evidencia** (no se puede afirmar sin medir o probar), **Fuera del código** (depende de servicios externos).

## Vacíos y defectos para implementar

- **IH-T04 Detectar falta de papel o desconexión** (Vacío): Solo se detecta que el envío falló; no se lee el estado de la impresora (sin papel).
- **RNF-05 Inalterabilidad de la autoría** (Parcial): La base de datos no lo impide (no hay trigger ni permisos que bloqueen UPDATE/DELETE en la bitácora).
- **RNF-06 Protección de datos personales** (Parcial): El cifrado en reposo depende de Supabase; no hay evidencia propia.
- **RNF-12 Sede de emisión** (Parcial): El pasaje no guarda su sede (DT-01); se deduce de la cuenta del emisor, que no cambia de sede.
- **RNF-20 Credenciales de la BD** (Parcial): No hay usuario de permisos mínimos ni seguridad a nivel de fila (RLS) en los scripts SQL.
- **DT-01 Pasaje** (Parcial): Falta la sede (RNF-12).
- **DT-04 Registro de bitácora** (Parcial): «Solo inserción» no se garantiza en la base (ver RNF-05).
- **DT-11 Reporte anual** (Parcial): No hay tabla propia ni control de «un reporte por año».
- **IU-07 Respuesta en 2 s o indicador de espera** (Parcial): Falta medición.
- **IH-T02 Papel de 58 y 80 mm** (Parcial): Ver RE-09.
- **IS-03 Validar datos de la API** (Parcial): Sin prueba de datos inconsistentes.
- **RNF-03 Facilidad de aprendizaje (2 min)** (Sin evidencia): Requiere una prueba con una persona usuaria.
- **RNF-07 Tiempo de registro e impresión (5 s)** (Sin evidencia): Falta medición.
- **RNF-08 Cambio de usuario en 15 s** (Sin evidencia): Falta medición.
- **RNF-09 Volumen de 45 operaciones diarias** (Sin evidencia): Falta prueba de carga.
- **IU-02 Venta completa solo con teclado** (Sin evidencia): No se ha probado una venta completa sin ratón.
- **IU-C05 Solo lectura distinguible** (Sin evidencia): Por revisar en pantalla.

## Lo que el programa tiene y el ERS no recoge

- **Aplicación del celular (Kataleya.Movil):** el ERS (Tabla 12, CF-10) la deja fuera del proyecto, pero existe y usa la misma Web API (viene de «Cambios para el programador v3»).
- **Ancho de papel de 57 mm:** el ERS dice 58 mm (RE-09, IH-06, IH-T02).
- **Diseño del Penpot** (íconos, diálogos y avisos): el ERS solo da bocetos orientativos (Anexo G).
- **Citas en el código:** casi ningún archivo ni prueba cita el código del requisito (RF-xx, RNF-xx…), así que la trazabilidad depende de esta matriz.

## Matriz completa

| Código | Requisito | Estado | Dónde está | Prueba automatizada | Observación |
|---|---|---|---|---|---|
| RF-01 | Registrar una reserva | Cumple | Pasaje.cs (validaciones), ServicioReservasYVentas, RegistroDePasajePage | ServicioPasajesPruebas: Reserva_* | Padre y madre del menor van en un solo campo (NombrePadreMadre). |
| RF-02 | Registrar una venta presencial | Cumple | ServicioReservasYVentas, ServicioCobros | Venta_emite_boleto…, Venta_con_pago_insuficiente_falla, Venta_con_efectivo_y_yape… |  |
| RF-03 | Modificar un pasaje | Cumple | ServicioGestionDePasajes, DetalleDePasajePage | ServicioGestionDePasajesPruebas: Modificar_* |  |
| RF-04 | Anular un pasaje y «No se presentó» | Cumple | ServicioGestionDePasajes (devolución por Yape) | Anular_*, No_se_presento_* |  |
| RF-05 | Emitir el boleto de viaje | Cumple | ServicioBoletos, BoletoEscPos | Venta_emite_boleto…, Reimprimir_*, Falla_de_impresion…, Grupo_pagado_emite_un_solo_boleto… |  |
| RF-06 | Identificar al emisor | Cumple | Emisor tomado de la sesión (MiddlewareDeSesion) | Registrar_movimiento_toma_el_usuario_y_la_clave_de_la_sesion |  |
| RF-07 | Consultar pasajes | Cumple | ListaDePasajesViewModel (fecha, horario, estado, tipo, pasajero, emisor) | Listado_filtra_por_fecha_y_documento | Solo se prueban los filtros de fecha y documento. |
| RF-23 | Controlar el acceso por rol | Cumple | FiltroDeAdministrador/Ventas/Cuadre/Bitacora, ServicioSesion | Login_*, Encargado_solo_consulta_sus_propios_registros | La API deja al Encargado leer su propia bitácora; IU-P09 dice «solo Administrador». |
| RF-24 | Registrar la bitácora de auditoría | Cumple | ServicioBitacora | ServicioBitacoraPruebas |  |
| RF-25 | Registrar el cobro o adelanto | Cumple | ServicioCobros | Cobro_*, Venta_rechaza_* |  |
| RF-26 | Cuadre de ventas por emisor | Cumple | ServicioCuadre, CuadreDeVentasPage | ServicioCuadrePruebas | La «sede» del cuadre es la de quien lo genera, no la de cada pasaje (ver RNF-12). |
| RF-27 | Registro diferido (contingencia) | Cumple | ServicioReservasYVentas, RegistroDiferidoPage | Registro_diferido_* |  |
| RF-28 | Gestionar cuentas de usuario | Cumple | ServicioCuentas, Configuración › Cuentas | ServicioCuentasPruebas |  |
| RF-29 | Fijar la tarifa vigente | Cumple | ServicioTarifas | ServicioConfiguracionPruebas: *tarifa* |  |
| RF-30 | Asignar el asiento | Cumple | ServicioAsientos, dibujo de la unidad | Asientos_*, Abrir_unidad_*, No_se_puede_reservar_un_asiento_ocupado |  |
| RF-31 | Registrar un grupo | Cumple | Grupo.cs, ServicioReservasYVentas | ServicioGruposPruebas |  |
| RF-32 | Reporte anual y depuración | Cumple | ServicioReporteAnual (año antepasado; GET /reportes-anuales/pendiente), PanelPrincipalViewModel | Reporte_anual_* (incluye Reporte_anual_queda_pendiente_desde_enero_del_anio_subsiguiente_hasta_generarse) | Corregido: la app pedía el año anterior; ahora el servidor decide el año pendiente según los pasajes guardados. |
| RNF-01 | Disponibilidad | Fuera del código | Depende de Render y Supabase | — | Se cubre con RNF-16 y RNF-17. |
| RNF-03 | Facilidad de aprendizaje (2 min) | Sin evidencia | — | — | Requiere una prueba con una persona usuaria. |
| RNF-04 | Contraseñas con resumen y sal | Cumple | HuellaDeContrasena | Restablecer_contrasena_permite_ingresar_con_la_nueva |  |
| RNF-05 | Inalterabilidad de la autoría | Parcial | Sin endpoints para editar o borrar la bitácora | Consulta_expone_pasaje_y_valores_guardados_sin_alterarlos | La base de datos no lo impide (no hay trigger ni permisos que bloqueen UPDATE/DELETE en la bitácora). |
| RNF-06 | Protección de datos personales | Parcial | TLS obligatorio, acceso por rol, copia cifrada | Rechaza_http_sin_tls_fuera_de_localhost, La_copia_cifrada_* | El cifrado en reposo depende de Supabase; no hay evidencia propia. |
| RNF-07 | Tiempo de registro e impresión (5 s) | Sin evidencia | — | — | Falta medición. |
| RNF-08 | Cambio de usuario en 15 s | Sin evidencia | — | — | Falta medición. |
| RNF-09 | Volumen de 45 operaciones diarias | Sin evidencia | — | — | Falta prueba de carga. |
| RNF-11 | Windows 10 1809, 64 bits | Cumple | kataleya.iss (MinVersion 10.0.17763, x64) | — |  |
| RNF-12 | Sede de emisión | Parcial | La sede está en la cuenta del emisor | — | El pasaje no guarda su sede (DT-01); se deduce de la cuenta del emisor, que no cambia de sede. |
| RNF-16 | Contingencia sin internet | Cumple | BarraSinConexion, copia local en ClienteApi | — | Sin prueba automatizada. |
| RNF-17 | Respaldo semanal | Cumple | ServicioCopiaDeDatos, AlmacenEnGoogleDrive | CopiaDeDatosPruebas |  |
| RNF-18 | Lista y registro en una sola pantalla | Cumple | ListaDePasajesPage, RegistroDePasajePage | — | Verificado en pantalla. |
| RNF-19 | Integridad de la venta | Cumple | UnidadDeTrabajo (transacción) | Reserva_idempotente_* |  |
| RNF-20 | Credenciales de la BD | Parcial | appsettings sin secretos; credenciales por variables de entorno | — | No hay usuario de permisos mínimos ni seguridad a nivel de fila (RLS) en los scripts SQL. |
| RNF-21 | Parámetros configurables | Cumple | ServicioParametros, Configuración | Guardar_plazo_*, *_horario_* |  |
| RNF-22 | Clientes adicionales | Cumple | Kataleya.Cliente compartido; app del celular | ClienteApiPruebas |  |
| RE-06 | Plataforma tecnológica | Cumple | .NET 10, MAUI, ASP.NET Core, PostgreSQL | — |  |
| RE-08 | BD en la nube, API en Render | Cumple | Configuracion.cs (Render por HTTPS) | — |  |
| RE-09 | Impresora de etiquetas | Cumple | ServicioDeImpresion (impresoras de Windows) | — | El ERS dice 58 mm; el programa ofrece 57 mm (punto 32 de «Cambios para el programador»). |
| RE-10 | Credenciales fuera del código | Cumple | appsettings.json vacío | — |  |
| RE-11 | Numeración del boleto | Cumple | Correlativo en el servidor | El_correlativo_del_boleto_no_se_limita_a_tres_digitos |  |
| RI-01 | Integración con la impresora | Cumple | BoletoEscPos | ImpresionDeBoletosPruebas |  |
| RI-02 | Yape sin integración | Cumple | Medio de pago a mano | — |  |
| RI-03 | SUNAT sin integración | Cumple | — | — |  |
| DT-01 | Pasaje | Parcial | Tabla pasaje | — | Falta la sede (RNF-12). |
| DT-02 | Pago | Cumple | Tabla pago (pago/devolución) | Cuadre_* |  |
| DT-03 | Usuario | Cumple | Tabla usuario, preferencias | ServicioCuentasPruebas |  |
| DT-04 | Registro de bitácora | Parcial | Tabla registro_bitacora | — | «Solo inserción» no se garantiza en la base (ver RNF-05). |
| DT-05 | Correlativo de boletos | Cumple | Tabla boleto_correlativo | — |  |
| DT-06 | Tarifa | Cumple | Tabla tarifa | ServicioConfiguracionPruebas |  |
| DT-07 | Parámetro del negocio | Cumple | Tabla parametro_negocio | Guardar_parametro_valido_* |  |
| DT-08 | Unidad de salida | Cumple | Tabla unidad_salida | Abrir_unidad_* |  |
| DT-09 | Tipo de vehículo | Cumple | Tabla tipo_vehiculo | Obtener_tipos_de_vehiculo_* |  |
| DT-10 | Grupo | Cumple | Tabla grupo | ServicioGruposPruebas |  |
| DT-11 | Reporte anual | Parcial | Solo queda como entrada de la bitácora | — | No hay tabla propia ni control de «un reporte por año». |
| DT-12 | Copia de respaldo | Cumple | Tabla copia_respaldo | CopiaDeDatosPruebas |  |
| DT-13 | Destino | Cumple | Tabla destino | Reserva_rechaza_origen_que_no_esta_en_la_lista_de_destinos |  |
| IU-01 | Español, soles, dd/mm/aaaa | Cumple | Cultura es-PE | — |  |
| IU-02 | Venta completa solo con teclado | Sin evidencia | Asientos con flechas y Enter | — | No se ha probado una venta completa sin ratón. |
| IU-03 | Usuario, rol y sede visibles | Cumple | BarraSuperior | — |  |
| IU-04 | 1024 × 768 | Cumple | LienzoEscalado | — |  |
| IU-05 | Confirmación de acciones irreversibles | Cumple | Dialogo.ConfirmarAsync | — | Verificado en pantalla. |
| IU-06 | Mensajes de error claros | Cumple | Mensajes con código y acción | — |  |
| IU-07 | Respuesta en 2 s o indicador de espera | Parcial | Indicadores de carga en las pantallas | — | Falta medición. |
| IU-08 | Copiar datos de un pasaje | Cumple | «Copiar datos para otro pasajero» en la lista | — |  |
| IU-09 | Dibujo de la unidad y asientos | Cumple | RegistroDePasajePage | — |  |
| IU-10 | Tema claro u oscuro por cuenta | Cumple | BarraSuperior («Cambiando el tema…») | El_tema_es_de_cada_cuenta_y_vuelve_al_iniciar_sesion |  |
| IU-C01 | Confirmación con foco en «No» | Cumple | Dialogo.cs (foco en el botón secundario) | — |  |
| IU-C02 | Errores con código [VAL-03] | Cumple | Códigos VAL, SES, CON, IMP, PAG, RES y GEN | — |  |
| IU-C03 | Éxito visible 3 s | Cumple | AppShell (3 s) | — |  |
| IU-C04 | Campos obligatorios marcados | Cumple | Etiquetas con «*» | — | Revisado contra el Penpot. |
| IU-C05 | Solo lectura distinguible | Sin evidencia | — | — | Por revisar en pantalla. |
| IU-C06 | Volver a la primera pantalla del rol | Cumple | Menú lateral y logo | — |  |
| IU-C08 | No solo color | Cumple | Estados con texto e ícono | — |  |
| IU-C09 | Tipos de mensaje | Cumple | Avisos de campo, operación, advertencia y sin conexión | — |  |
| IU-P01 | Inicio de sesión | Cumple | InicioDeSesionPage (Bloq Mayús) | Login_* |  |
| IU-P02 | Panel principal | Cumple | PanelPrincipalPage | — | |
| IU-P03 | Registro de pasaje | Cumple | RegistroDePasajePage, RegistroDeGrupoPage | — |  |
| IU-P04 | Lista de pasajes | Cumple | ListaDePasajesPage | — |  |
| IU-P05 | Detalle del pasaje | Cumple | DetalleDePasajePage | — |  |
| IU-P06 | Cuadre de ventas | Cumple | CuadreDeVentasPage | — |  |
| IU-P07 | Registro diferido | Cumple | RegistroDiferidoPage (solo Administrador) | — |  |
| IU-P09 | Bitácora | Cumple | BitacoraPage (usuario, fechas, pasaje) | — | Ver la observación de RF-23. |
| IU-P10 | Configuración | Cumple | ConfiguracionPage (3 pestañas) | — |  |
| IH-01 | Detectar la impresora al iniciar | Cumple | Aviso [IMP-03] en el panel | — |  |
| IH-02 | Usar la laptop de la agencia | Cumple | — | — |  |
| IH-03 | Registrar errores de impresora | Cumple | POST /boletos/{n}/fallas, registro técnico | Falla_de_impresion_* |  |
| IH-04 | Seguir vendiendo sin impresora | Cumple | «La venta quedó registrada, pero la impresora no responde…» | — |  |
| IH-05 | Mensaje del dispositivo que falló | Cumple | Mensajes IMP | — |  |
| IH-06 | Elegir impresora, papel y etiqueta de prueba | Cumple | Configuración › Equipo | — |  |
| IH-T01 | ESC/POS | Cumple | BoletoEscPos | — |  |
| IH-T02 | Papel de 58 y 80 mm | Parcial | 57 mm y 80 mm | — | Ver RE-09. |
| IH-T03 | Contenido del boleto (3.1.1.4) | Cumple | BoletoEscPos (RUC, leyendas, importe en letras) | Importe_en_letras |  |
| IH-T04 | Detectar falta de papel o desconexión | Vacío | — | — | Solo se detecta que el envío falló; no se lee el estado de la impresora (sin papel). |
| IH-T05 | Reimprimir sin consumir número | Cumple | ServicioBoletos | Reimprimir_* |  |
| IH-T06 | Bitácora de cada impresión | Cumple | ServicioBoletos | Registrar_impresion_anota_solo_la_primera_fecha_y_registra_bitacora |  |
| IH-T07 | Código de barras | No aplica | — | — | Opcional en el ERS; se quitó del boleto a pedido de la agencia (14/12/2026). |
| IS-01 | Acerca del sistema y licencias | Cumple | MenuDeCuenta, AcercaDelSistema | — |  |
| IS-02 | Cortes en registro técnico y bitácora | Cumple | ClienteApi, POST /cortes-de-conexion | Corte_de_conexion_queda_en_la_bitacora_* |  |
| IS-03 | Validar datos de la API | Parcial | Deserialización tipada | — | Sin prueba de datos inconsistentes. |
| IS-04 | Actualizar sin perder configuración | Cumple | AppId fijo en el instalador | — | Verificado al reinstalar 1.0.2. |
| IC-01 | Comunicación cifrada | Cumple | HTTPS obligatorio | Rechaza_http_sin_tls_fuera_de_localhost |  |
| IC-02 | Registro técnico de errores | Cumple | ClienteApi | — |  |
| IC-03 | Hasta 3 reintentos | Cumple | ClienteApi (KATALEYA_REINTENTOS) | Agota_los_tres_reintentos_* |  |
| IC-04 | Distinguir corte de internet y servidor | Cumple | NetworkInterface, CON-01 | — |  |
| IC-05 | Sin duplicados por reintento | Cumple | Clave de idempotencia | *_idempotente_* |  |
| IC-06 | Llave de sesión y 10 s | Cumple | MiddlewareDeSesion, Timeout 10 s | Respuesta_401_marca_la_sesion_como_expirada |  |
| IC-F-01 | UTF-8 | Cumple | JSON de ASP.NET Core | — |  |
| IC-F-02 | Fecha y hora ISO 8601 con zona | Cumple | UTC en la API, hora de Lima en la app | HoraDeLimaPruebas |  |
