# Guía v4 para el Programador Frontend (Parte 2: puntos 46–57) y Despliegue Manual

Este documento resume los contratos, endpoints y métodos de `Kataleya.Cliente.ClienteApi` ya implementados en el backend (puntos 34–45) para que el programador frontend implemente la Parte 2 (puntos 46–57) en `Kataleya.Escritorio` (y `Kataleya.Movil` cuando esté en el workspace), además de los pasos de despliegue manual en Supabase y Render.

---

## 1. Contratos y `ClienteApi` disponibles para Frontend

### Punto 46 — Sesión en pantallas, cierre sin uso (8h) y mensajes
- `MotivoDeRechazo.DemasiadosIntentos`: retornado por `ClienteApi.IniciarSesionAsync` cuando la Web API responde `429 Too Many Requests` (> 10 intentos/min por IP) -> mostrar **SES-04**.
- `ResultadoDeInicioDeSesion.VencimientoDeLlave` (`DateTime?`): reemplaza a `VenceLlave`. Al vencer las 24 h (401 de la API), volver a inicio de sesión con **SES-06**.
- La llave vive solo en memoria; tras 8 h sin clic/tecla/toque, avisar 30 min antes y, si no pulsa «Seguir conectado», llamar `ClienteApi.CerrarSesion()` y mostrar **SES-05**.

### Punto 47 — Registro diferido sin conexión (solo laptop, rol Administrador)
- `DiferidoSellado(NumeroTalonario, FechaHoraEscritura, Contenido, ClaveDeOperacion, Motivo?)` en `Kataleya.Contratos`.
- `ClienteApi.EnviarDiferidoSelladoAsync(DiferidoSellado)` -> `POST /pasajes-diferidos/sellados` con `Idempotency-Key`.
- Formato de `Contenido` esperado por `SelloDeDiferidos`:
  - `4 bytes` big-endian con la longitud de `claveSellada`
  - `claveSellada` (clave AES-256 cifrada con RSA-OAEP SHA-256 usando la llave pública embebida en la laptop)
  - `12 bytes` nonce + `16 bytes` etiqueta GCM + `cifrado` (JSON UTF-8 de `SolicitudDePasaje` con `JsonSerializerDefaults.Web` + `JsonStringEnumConverter`)
- Si el número ya existe o el asiento está ocupado, la Web API devuelve `400`/`409` con `ProblemDetails` incluyendo `extensions.solicitudEscrita` para que la pantalla «Por resolver» muestre lo escrito.
- `DatosDePasaje.EscritoSinConexion` (`bool`) indica si fue redactado sin conexión.

### Puntos 48–49 — Accesibilidad (WCAG 2.2 AA) e íconos
- Aplicar ACC-01 a ACC-07, `SemanticProperties.Description`, `MinimumWidthRequest="24"`, `MinimumHeightRequest="24"`, navegación por teclado y `SemanticScreenReader.Default.Announce(...)`.
- Configurar `ApplicationIcon` (`kataleya.ico` en escritorio) y `SetupIconFile=instalar-kataleya.ico` en Inno Setup.

### Punto 50 — Aviso de versión nueva (`GET /versiones/{plataforma}/ultima` e `/instalador`)
- `Plataforma` (`Windows`, `Android`) y `VersionDisponible(Numero, Plataforma, HuellaSha256)` en `Kataleya.Contratos.Versiones`.
- `ClienteApi.ObtenerUltimaVersionAsync(Plataforma)` -> retorna `VersionDisponible?` (`null` si no hay conexión o falla GitHub, sin bloquear el ingreso).
- `ClienteApi.DescargarInstaladorAsync(VersionDisponible)` -> descarga a archivo temporal y retorna la ruta local; validar SHA-256 (`"sha256:" + hex`) antes de ejecutar.

### Puntos 51–53 — Controles propios, Modificar / Cambiar asiento y Camioneta sólida
- Controles propios `ListaDesplegable` (LD-1/LD-3/LD-4) y `CampoDeFecha` (CAL-1/CAL-3/CAL-4).
- `ClienteApi.ModificarPasajeAsync(long idPasaje, CambiosDelPasaje cambios)` -> `PUT /pasajes/{id}`.
  - `CambiosDelPasaje` incluye `IdUnidadDeSalida`, `NumeroAsiento`, `FechaHoraSalida`, `NombrePasajero`, `TipoDocumento`, `NumeroDocumento`, `Telefono`, `EsMenorSinPadres`, `NombrePadre`, `NombreMadre`, `MotivoViajeMenor`, `PagosAdicionales`.
  - Si el asiento se ocupó mientras tanto, la API responde `VAL-02`. Desde la hora de salida rechaza la modificación.
  - En `ModificarGrupoAsync`, origen, destino y precio acordado son de solo lectura.
- Camioneta del fondo con `Opacity="1"` en todas las pantallas de escritorio.

### Puntos 54–57 — Rol Soporte (`GET /seguridad`), confirmaciones, tarjeta Viaje y menú contraído
- `ClienteApi.ObtenerSeguridadAsync(PeriodoDeSeguridad periodo = Ultimos7Dias)` -> `GET /seguridad?periodo=...`.
- Retorna `ResumenDeSeguridad`: `TotalAccesosFallidos`, `PorDia`, `PorCuenta`, `DireccionesConMasIntentos` (top 10), `CuentasBloqueadas`, `IntentosFrenadosPorLimite`, `PosibleAtaque`, `MotivoDelAviso`, `CopiaSemanal`.
- En móvil, si `CuentaActual.Rol == "Soporte"`, llamar `CerrarSesion()` y mostrar **SES-07**.
- Confirmaciones en cambio de rol (EC-1/EC-2) y cierre de sesión (CS-1), tarjeta «Viaje» en verde (V-1 a V-3) y menú lateral contraído de 72 px (M-1).

---

## 2. Despliegue Manual (Supabase y Render)

> **Nota:** No se han ejecutado migraciones ni limpiezas en Supabase desde este entorno.

### A. Scripts SQL en Supabase (en orden)
1. `sql/18-seguridad-y-diferidos-v4.sql` (crea `acceso_fallido` y `pasaje.escrito_sin_conexion`; revisar `REVOKE UPDATE, DELETE ON acceso_fallido` si aplica un rol dedicado).
2. `sql/19-soporte-v4.sql` (inserta el rol `Soporte` y agrega `acceso_fallido.frenado_por_limite`).
3. `sql/20-cron-horario-v4.sql` (reemplazar `<la-api>`, `<cabecera de la clave>` y `<clave del programador de tareas>`; programa `despertar-api` en `*/10 0-6,11-23 * * *` UTC y `copia-semanal` en `30 6 * * 0` UTC).
4. `sql/21-limpieza-datos-prueba-v4.sql` (**solo antes de pasar a producción**, revisando los conteos de verificación antes y después; **no ejecutar en desarrollo si se desean conservar datos de prueba**).

### B. Variables de entorno en Render (`Kataleya.Api`)
Configurar en el panel de Render (plan **Starter** recomendado para evitar cold start en el primer pedido):
- `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`
- `Copias__Clave` = clave AES-256 de 32 bytes en Base64 (ej. `openssl rand -base64 32`; guardar copia impresa segura).
- `Sesion__HorasDeValidez=24`
- `Versiones__Repositorio` = `<owner>/<repo-instaladores-privado>`
- `Versiones__Token` = Fine-grained PAT de GitHub con `Contents: Read-only` sobre ese repositorio.
- `Sello__ClavePrivada` = llave privada RSA (PKCS#8 PEM o Base64) cuya llave pública se embebe en el cliente de escritorio.
- `Empresa__RazonSocial` = razón social para el encabezado del PDF anual.
- `Empresa__Ruc` = RUC de la empresa para el encabezado del PDF anual.
- *(Opcionales)* `Seguridad__LimiteAccesosPorHora=20`, `Seguridad__LimiteBloqueosPorDia=3`.
