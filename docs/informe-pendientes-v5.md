# Kataleya v5: informe de lo que falta

Fecha: 28/12/2026 · Rama: `frontend-v5` (parte del `main` del mismo día)

## 1. Estado

Las pantallas de la v5 para laptop y celular están hechas y conectadas a la API. El actualizador está terminado.

| Comprobación | Resultado |
|---|---|
| Pruebas automáticas (`dotnet test`) | 300 de 300 |
| Flujos completos contra una API y una base locales | 59 de 59 el 27/12. El 28/12, 58 de 59: la propuesta de conductor falló porque unos grupos de prueba anteriores ya habían tomado la cola |
| Cancelación de grupos contra una API y una base locales | Correcta, también en las pantallas |
| Compilación Release de la laptop y de la API | Correcta |
| Pantallas del celular | Vistas en una ventana de Windows, **no en un Android** |
| APK de Android | Compila y se firma en GitHub con una clave de prueba. **Falta probarlo en un celular** |

Las aplicaciones apuntan al servidor de producción (Render).

## 2. Falta para publicar

1. **Generar el instalador y el APK.** Los arma GitHub con el workflow «Publicar versión»; los pasos están en la [guía](configuracion-y-publicacion.md#generar-los-instaladores-con-github). La clave de firma ya está cargada en los Secrets.
   - El APK debe llevar la **misma firma** que el anterior; con otra, Android no lo instala encima. El workflow lo comprueba contra la firma del APK 1.0.3.
   - Esta versión es la **1.3.0, compilación 18**.
2. **Hacer un respaldo de la base** y publicar con la agencia cerrada.
3. **Publicar en este orden:**
   1. Los scripts anteriores que falten en la base. La carpeta `actualizacion-bd-1.1.6` de la rama `version-1.1.5` trae uno de solo lectura que lo comprueba (`1-comprobar.sql`) y otro que agrega los scripts 15 a 19 y 22 (`2-actualizar.sql`). Si se usa, el 22 ya queda hecho.
   2. `sql/22-precio-del-pasaje-y-plin.sql`
   3. `sql/23-ampliacion-v5.sql`
   4. `sql/24-parametros-y-rol-conductor-v5.sql`
   5. La API nueva, apenas termine el 24
   6. Las aplicaciones de laptop y celular
   7. `sql/25-cron-v5.sql`, reemplazando antes `<la-api>` y la clave del programador de tareas
4. **Configurar el actualizador en Render:** `Versiones__Repositorio` y `Versiones__Token`. El `.exe` y el `.apk` se publican en los Releases de **este mismo repositorio** (decidido el 28/12/2026).
   - `Versiones__Repositorio` = `Jhn2059/SISTEMA-DESKTOP_AGENCIA-KATALEYA-VIP`.
   - `Versiones__Token` = una clave de GitHub de solo lectura. Se necesita aunque el repositorio sea público, y va solo en Render, nunca en el código.
   - Cada Release lleva los dos archivos y el número de versión como etiqueta, por ejemplo `v2.0.0`. No debe quedar como borrador ni como «pre-release».
   - Como el repositorio es público, cualquiera puede descargar los instaladores.
5. **Instalar esta versión a mano** en cada equipo. Desde la siguiente ya se actualiza desde el propio sistema.

Los scripts 22 a 25 no borran datos; el 23 cambia el nombre de algunos estados. **No ejecutar** los scripts de limpieza (03 y 21): borran información.

Las variables de Render están en [configuracion-y-publicacion.md](configuracion-y-publicacion.md).

## 3. Falta probar

- [ ] En un Android real: cámara, ubicación, reportes sin conexión e instalación de la actualización.
- [ ] El actualizador con un instalador real. Se probó con un GitHub simulado.
- [ ] La impresión del boleto en la impresora de la agencia.
- [ ] En el celular, la pantalla de modificar un grupo: compila, pero no se revisó a la vista.
- [ ] En la laptop, la pantalla de Seguridad con cuentas bloqueadas y algunos avisos de sesión (SES-04, SES-06 y SES-07).
- [ ] Comparación visual completa con Penpot. Se compararon los textos de los tableros, pero solo una parte de las pantallas a la vista. El documento de interfaces no estaba disponible.

## 4. Falta hacer

- **Avisos al celular (Firebase).** El servidor y la aplicación tienen la base, pero falta crear el proyecto de Firebase, configurarlo y registrar cada celular.

### Requisitos señalados como incompletos

Vienen de la revisión del ERS 0110 (diciembre de 2026) y **no se volvieron a revisar** contra el ERS 0114:

- Avisar cuando la impresora se queda sin papel (IH-T04).
- Impedir en la base que se modifique la bitácora (RNF-05, DT-04).
- Usuario de la base con permisos mínimos (RNF-20).
- Guardar la sede de emisión en cada pasaje (RNF-12, DT-01).
- Controlar que haya un solo reporte por año (DT-11).
- Medir el tiempo de respuesta, de venta y de cambio de usuario (IU-07, RNF-07, RNF-08), la carga diaria (RNF-09) y la facilidad de aprendizaje (RNF-03).
- Probar una venta completa solo con teclado (IU-02).

### Documentos del proyecto

El ERS y el SDD todavía piden un repositorio privado aparte para los instaladores; se decidió usar este mismo. Tampoco recogen la regla decidida el 28/12/2026 para los grupos:

- Un integrante no se quita. Si no viaja, se marca «No se presentó» después de la hora de salida; el precio no cambia.
- Un grupo no se anula: el Administrador lo **cancela** antes de la salida, con un motivo.
- Con 3 horas o más de aviso se devuelve todo. Con menos, el Administrador escribe cuánto se devuelve y la agencia retiene el resto.

## 5. Falta decidir

| Tema | Situación actual |
|---|---|
| Pantallas P1 a P11 del conductor | En Penpot siguen «por aprobar». |
| Imprimir desde el celular | Falta definir si se hará y con qué impresora. |
| Decisiones D-1 a D-12 y punto PA-64 | Siguen abiertas en los documentos del proyecto. |

## 6. Orden sugerido

1. Revisar la rama y resolver el punto 5.
2. Generar el APK y probarlo en un Android real.
3. Unir la rama a `main`, solo cuando se vaya a publicar.
4. Seguir los pasos del punto 2.
