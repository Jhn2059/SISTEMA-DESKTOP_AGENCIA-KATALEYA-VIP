# Configuración y publicación

## 1. Base de datos (Supabase, SQL Editor)

Haga antes un respaldo y publique con la agencia cerrada. En orden: `sql/22-precio-del-pasaje-y-plin.sql`, `sql/23-ampliacion-v5.sql`, `sql/24-parametros-y-rol-conductor-v5.sql` y, con la Web API nueva ya publicada, `sql/25-cron-v5.sql` (reemplace `<la-api>` y `<clave>`). El 23 y el 24 se pueden ejecutar más de una vez.

**No ejecute** `sql/03-limpiar-datos-de-prueba.sql` ni `sql/21-limpieza-datos-prueba-v4.sql` en una base con datos reales: borran información.

RN-75 (la liquidación no cambia) se protege quitando permisos en la base. Esa protección solo actúa si la Web API se conecta con un usuario que no sea el dueño de las tablas; el código de todos modos no la modifica.

## 2. Variables de entorno (Render)

| Variable | Para qué | Si falta |
|---|---|---|
| `SupabaseStorage__Url` | Dirección del proyecto, `https://xxxx.supabase.co` | No se puede marcar turno, salida ni llegada (503): la foto es obligatoria |
| `SupabaseStorage__ClaveDeServicio` | Clave de servicio de Supabase | Igual |
| `SupabaseStorage__Bucket` | Bucket **privado**; por defecto `fotos`, hay que crearlo | Igual |
| `Firebase__ProyectoId` | Proyecto de Firebase | Los avisos se guardan, pero no llegan al celular |
| `Firebase__CuentaDeServicio` | `client_email` de la cuenta de servicio | Igual |
| `Firebase__ClavePrivada` | `private_key` de la cuenta de servicio | Igual |
| `ConsultaDeDni__Apis__0__Token` | apiperu.dev | El nombre se busca solo en los pasajes guardados |
| `ConsultaDeDni__Apis__1__Token` | Factiliza, si la primera no responde | Igual |
| `Copia__ClaveDelProgramador` | Protege la copia semanal y `POST /tareas/diarias` | Esas tareas responden 401 |

Variables de las versiones anteriores, que siguen en uso:

| Variable | Para qué |
|---|---|
| `ConnectionStrings__Kataleya` | Conexión a la base |
| `Sesion__ClaveSecreta`, `Sesion__HorasDeValidez` | Llave de sesión y su duración (24 horas) |
| `Copias__Clave` | Cifra la copia semanal: 32 bytes en Base64. Guarde una copia impresa en un lugar seguro |
| `GoogleDrive__ClienteId`, `__ClienteSecreto`, `__TokenDeActualizacion`, `__CarpetaId` | Dónde se guardan las copias y el reporte anual |
| `Sello__ClavePrivada` | Abre los registros diferidos escritos sin conexión |
| `Versiones__Repositorio`, `Versiones__Token` | Repositorio de los instaladores, que es este mismo (`Jhn2059/SISTEMA-DESKTOP_AGENCIA-KATALEYA-VIP`), y una llave de GitHub de solo lectura. Los usa el actualizador |
| `Empresa__RazonSocial`, `Empresa__Ruc` | Encabezado del reporte anual |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true`, para conocer la dirección real de quien ingresa |
| `Seguridad__LimiteAccesosPorHora`, `Seguridad__LimiteBloqueosPorDia` | Opcionales: cuándo avisar de un posible ataque (20 y 3) |

Las claves no se guardan en el repositorio. Los valores de `appsettings.Development.json` son solo para probar en local: no los use en producción.

## 3. Rutas

Las rutas de salidas, conductores y dinero están en `Kataleya.Api/RutasDeSalidas.cs`, salvo `POST /tareas/diarias`, que está en `Program.cs`. Además:

- `GET /salidas/{sentido}/{fecha}/horarios`: horarios del día con asientos libres.
- `GET /dni/{numero}`: nombre por DNI.
- `POST /grupos/{id}/cancelacion` (solo Administrador) cancela un grupo antes de su salida. No necesita cambios en la base.
- `GET /pasajes` y `GET /bitacora` aceptan `pagina` (de 50 en 50). Sin ese dato devuelven la lista completa, como esperan las versiones anteriores de las aplicaciones.
- `GET /movimientos` recibe `desde` y `hasta`, o `mes` (`aaaa-MM`), y opcionalmente `ambito`, `tipo` y `pagina`.

## 4. Criterios tomados donde el documento no lo define

- **Pasajeros de un grupo:** no guardan unidad; se reparten en orden, el responsable primero, hasta llenar cada una. Lo cobrado al grupo se divide entre sus unidades según los pasajeros que lleva cada una.
- **Conductor que debe (PA-66):** si la comisión supera lo cobrado, se liquida sin entrega y queda la diferencia negativa; no se registra cómo la paga.
- **Medio de la comisión:** entra en el medio en que quedó retenida (cobrado menos entregado); si por algún medio se entregó más de lo cobrado, entra entera en efectivo.
- **Cochera atrasada (RN-65):** un mes se debe solo si el vehículo trabajó en él y no lo pagó.
- **Multa sin pagar:** queda registrada como no pagada; el documento no trae una ruta para cobrarla después.

## Generar los instaladores con GitHub

El workflow «Publicar versión» arma el instalador de Windows y el APK firmado, y los deja en un Release en **borrador**. Lo puede iniciar cualquiera con permiso de escritura en el repositorio.

### Una sola vez: cargar la clave de firma

En los Secrets de Actions del repositorio:

| Secret | Valor |
|---|---|
| `KATALEYA_KEYSTORE` | El archivo de la clave, en Base64. **Obligatorio** |
| `KATALEYA_CLAVE` | Su contraseña. Solo si no es la estándar de las claves «debug» de Android |
| `KATALEYA_ALIAS` | Su alias. Solo si no es `androiddebugkey` |

El APK 1.0.3 se firmó con una clave «debug» de Android (`CN=Android Debug`). El guion `instalador/armar-apk.ps1` tiene su huella pública y se detiene si la clave cargada es otra, porque Android no actualizaría la aplicación instalada.

El archivo de la clave no va nunca al repositorio. Guarde una copia fuera de GitHub: un Secret no se puede volver a descargar.

### En cada versión

1. En `Directory.Build.props`, subir `KataleyaVersion` y `KataleyaCompilacion` (esta, siempre mayor que la anterior), y subir el cambio.
2. Iniciar el workflow de una de estas formas:
   - Con una etiqueta igual a la versión: `git tag v1.3.0` y `git push origin v1.3.0`.
   - Con **Actions → Publicar versión → Run workflow**. GitHub muestra este botón solo cuando el workflow ya está en `main`.
3. En **Releases**, revisar el borrador, probar los dos archivos y pulsar **Publish release**. Desde ese momento los equipos reciben el aviso de actualización.
