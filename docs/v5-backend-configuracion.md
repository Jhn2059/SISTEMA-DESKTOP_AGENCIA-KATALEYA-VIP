# Ampliación del alcance v5 — backend: qué configurar

El código cubre los puntos 58 a 77. Las aplicaciones (puntos 78 a 85) no están incluidas.

## 1. Base de datos (Supabase, SQL Editor)

En orden: `sql/23-ampliacion-v5.sql`, `sql/24-parametros-y-rol-conductor-v5.sql` y, con la Web API nueva ya publicada, `sql/25-cron-v5.sql` (reemplace `<la-api>` y `<clave>`). Los dos primeros se pueden ejecutar más de una vez.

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
| `Copia__ClaveDelProgramador` | Ya existía; ahora protege también `POST /tareas/diarias` | La tarea diaria responde 401 |

Las claves no se guardan en el repositorio.

## 3. Rutas

Las 38 rutas del punto 60 están en `Kataleya.Api/RutasDeSalidas.cs`, salvo `POST /tareas/diarias`, que está en `Program.cs`. Además:

- `GET /salidas/{sentido}/{fecha}/horarios`: horarios del día con asientos libres (punto 76).
- `GET /dni/{numero}`: nombre por DNI (punto 77).
- `GET /pasajes` y `GET /bitacora` aceptan `pagina` (de 50 en 50). Sin ese dato devuelven la lista completa, como esperan las aplicaciones actuales.
- `GET /movimientos` recibe `desde` y `hasta`, o `mes` (`aaaa-MM`), y opcionalmente `ambito`, `tipo` y `pagina`.

## 4. Criterios tomados donde el documento no lo define

- **Pasajeros de un grupo:** no guardan unidad; se reparten en orden, el responsable primero, hasta llenar cada una. Lo cobrado al grupo se divide entre sus unidades según los pasajeros que lleva cada una.
- **Conductor que debe (PA-66):** si la comisión supera lo cobrado, se liquida sin entrega y queda la diferencia negativa; no se registra cómo la paga.
- **Medio de la comisión:** entra en el medio en que quedó retenida (cobrado menos entregado); si por algún medio se entregó más de lo cobrado, entra entera en efectivo.
- **Cochera atrasada (RN-65):** un mes se debe solo si el vehículo trabajó en él y no lo pagó.
- **Multa sin pagar:** queda registrada como no pagada; el documento no trae una ruta para cobrarla después.
