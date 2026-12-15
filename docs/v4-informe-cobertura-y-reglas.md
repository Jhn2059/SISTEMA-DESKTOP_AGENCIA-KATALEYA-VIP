# Informe de Cobertura y Reglas de Negocio — Versión v4 (RNF-28)

**Fecha:** 15/12/2026  
**Conjunto de pruebas:** `Kataleya.Pruebas` (`dotnet test Kataleya.Pruebas`)  
**Resultado:** **176/176** pruebas superadas (0 errores, 0 omitidas).

## 1. Cobertura de `Kataleya.Dominio` (Coverlet)

Comando ejecutado:
```bash
dotnet test Kataleya.Pruebas --collect:"XPlat Code Coverage" -- DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Include="[Kataleya.Dominio]*"
```

| Métrica | Resultado | Meta v4 (RNF-28) | Estado |
| :--- | :--- | :--- | :--- |
| **Cobertura de líneas (`line-rate`)** | **85.83 %** (1297 / 1511 líneas) | ≥ 80 % | Cumplido |
| **Cobertura de ramas (`branch-rate`)** | **62.42 %** (201 / 322 ramas) | Informativo (sin meta) | Informado |

---

## 2. Matriz Regla de Negocio → Prueba Unitaria

| Regla / Requisito | Descripción | Prueba(s) en `Kataleya.Pruebas` |
| :--- | :--- | :--- |
| **Bloqueo al 5.º intento (5 min)** (Pto. 34, RF-23) | Valores límite: 4 intentos no bloquean; 5.º intento bloquea 5 min y registra bitácora sin IP. | `CambiosV4Pruebas.Bloquea_la_cuenta_al_quinto_intento_por_5_minutos`<br>`CambiosV4Pruebas.Sesion_registra_acceso_fallido_y_bloqueo_en_bitacora_sin_ip` |
| **Registro de accesos fallidos** (Pto. 34, DT-14) | Validación de IP, reconstrucción y registro de `AccesoFallido` (usuario existente o nulo). | `CambiosV4Pruebas.AccesoFallido_valida_ip_y_reconstruye`<br>`CambiosV4Pruebas.Sesion_registra_acceso_fallido_y_bloqueo_en_bitacora_sin_ip` |
| **Contraseñas PBKDF2 600 000 iter.** (Pto. 35, RNF-04) | Cuentas nuevas usan 600 000 iteraciones; cuentas previas de 100 000 se actualizan al verificar. | `CambiosV4Pruebas.Contrasena_antigua_de_100k_se_actualiza_a_600k_al_verificar`<br>`ServicioCuentasPruebas.Crear_cuenta_valida_guarda_contrasena_y_bitacora` |
| **Cifrado de copia semanal KTLY2/KTLY1** (Pto. 37, RNF-17) | Cifrado AES-256-GCM con clave directa de 32 bytes (`KTLY2`) y compatibilidad de lectura `KTLY1`. | `CopiaDeDatosPruebas.La_copia_cifrada_KTLY2_se_descifra_con_la_misma_clave`<br>`CopiaDeDatosPruebas.Con_otra_clave_la_copia_KTLY2_no_se_descifra`<br>`CopiaDeDatosPruebas.La_copia_legacy_KTLY1_sigue_siendo_compatible_para_lectura` |
| **Programación de copia semanal** (Pto. 40, CDU-22) | Regla de 7 días / domingo, reintento y registro de fallos. | `CopiaDeDatosPruebas.Sin_copias_anteriores_hace_la_copia_y_la_anota`<br>`CopiaDeDatosPruebas.Si_no_pasaron_7_dias_no_hace_otra_copia`<br>`CopiaDeDatosPruebas.El_domingo_siguiente_hace_la_copia_aunque_falten_minutos_para_los_7_dias`<br>`CopiaDeDatosPruebas.Si_la_subida_falla_anota_el_fallo_y_avisa_al_segundo` |
| **Registro diferido sellado** (Pto. 38, RF-27) | Apertura con llave privada RSA-OAEP + AES-256-GCM, `EscritoSinConexion = true`, devolución de `solicitudEscrita` ante conflicto. | `CambiosV4Pruebas.Diferido_sellado_se_abre_con_llave_privada_y_marca_escrito_sin_conexion`<br>`CambiosV4Pruebas.Diferido_sellado_con_asiento_ocupado_adjunta_solicitud_escrita` |
| **Fecha de salida del registro diferido** (Pto. 44, RF-27) | Rango de salida desde emisión del boleto hasta 7 días después; emisión no futura. | `CambiosV4Pruebas.Diferido_rechaza_salida_fuera_de_los_7_dias_desde_emision`<br>`ServicioPasajesPruebas.Registro_diferido_permite_regular_una_salida_ya_pasada`<br>`ServicioPasajesPruebas.Registro_diferido_rechaza_una_fecha_de_emision_futura` |
| **Versiones disponibles** (Pto. 41, IS-04) | Consulta de última versión por plataforma y descarga de bytes del instalador. | `CambiosV4Pruebas.ServicioVersiones_devuelve_ultima_version_y_descarga_bytes` |
| **Reporte anual PDF y depuración** (Pto. 42, RF-32) | PDF protegido con contraseña; solo depura tras subida exitosa a Google Drive. | `CambiosV3Pruebas.Reporte_anual_sube_pdf_protegido_y_depura_pasajes_e_historia`<br>`CambiosV3Pruebas.Reporte_anual_no_elimina_nada_si_falla_la_subida_a_drive` |
| **Modificar pasaje / grupo y cambiar asiento** (Pto. 43, RF-03) | Asiento obligatorio si cambia fecha/horario (`UnidadDeSalidaId` o `FechaHoraSalida`); grupo rechaza cambio de origen, destino o precio acordado. | `CambiosV4Pruebas.Modificar_pasaje_exige_asiento_si_cambia_salida_y_grupo_rechaza_otro_precio`<br>`ServicioGestionDePasajesPruebas` / `ServicioGruposPruebas` |
| **Rol Soporte y resumen de seguridad** (Pto. 45, RF-28, RNF-29) | Detección de posible ataque por umbral por hora o bloqueos por día, top direcciones, conteo por día/cuenta y estado de copia. | `CambiosV4Pruebas.ServicioSeguridad_detecta_posible_ataque_y_arma_resumen` |
| **Reservas, ventas, boletos y pagos** (RF-01, RF-02, RF-04) | Validación de DNI/celular, asientos ocupados, pagos combinados, idempotencia y correlativos. | `ServicioPasajesPruebas.Venta_emite_boleto_y_siguiente_correlativo`<br>`ServicioPasajesPruebas.No_se_puede_reservar_un_asiento_ocupado`<br>`ServicioPasajesPruebas.Venta_con_efectivo_y_yape_registra_un_pago_por_medio`<br>`ServicioPasajesPruebas.Reserva_idempotente_no_duplica_pasaje_ni_pago` |
| **Tarifas, horarios y parámetros** (RF-11, RF-12) | Tarifas programadas sin traslapes, preferencia sobre tarifa regular, horarios y plazos. | `ServicioConfiguracionPruebas.Guardar_tarifa_programada_cruzada_falla`<br>`ServicioConfiguracionPruebas.Obtener_tarifa_vigente_prefiere_la_programada`<br>`ServicioConfiguracionPruebas.Quitar_el_ultimo_horario_falla` |
| **Cuadre de caja y bitácora** (RF-09, RF-10, RNF-05) | Sumatoria de cobros/devoluciones por zona horaria Lima y trazabilidad por emisor/administrador. | `ServicioCuadrePruebas.Cuadre_suma_cobros_y_resta_devoluciones`<br>`ServicioCuadrePruebas.Cuadre_usa_los_dias_de_lima`<br>`ServicioBitacoraPruebas.Administrador_consulta_toda_la_bitacora_del_rango` |
| **Cliente API** (`Kataleya.Cliente`) | Contratos v4 (`DemasiadosIntentos`, `VencimientoDeLlave`, `DiferidoSellado`, `CambiosDelPasaje`, `VersionDisponible`, `ResumenDeSeguridad`). | `ClienteApiPruebas` / `ClienteApiConfiguracionPruebas` |
