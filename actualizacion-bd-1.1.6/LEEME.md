# Actualización de la base de datos — versión 1.1.6

Es para la rama `version-1.1.5` (programa 1.1.6, compilación 16), mientras entra la v5. Se ejecuta en Supabase **antes** de publicar en Render la Web API de esta rama. Si la Web API se publica antes, falla en todo lo que lee o guarda pasajes, porque en la base falta la columna `pasaje.tarifa_original`.

## Qué hay en la carpeta

| Archivo | Qué hace |
|---|---|
| `1-comprobar.sql` | Solo lectura, no cambia nada. Muestra qué partes ya están en la base («Ya está» o «FALTA») y cuántas cuentas, pasajes, pagos, boletos y grupos hay. |
| `2-actualizar.sql` | Agrega lo que falta: los scripts 15, 16, 17, 18, 19 y 22 de `sql/`, copiados tal cual, en una sola transacción. |

## Pasos

1. Antes, tener una copia de la base (por ejemplo, con `pg_dump`, o la copia semanal del sistema).
2. En Supabase, abrir **SQL Editor**, pegar `1-comprobar.sql` y ejecutarlo (**Run**). Anotar los conteos de la última tabla.
3. Pegar `2-actualizar.sql` y ejecutarlo. Al final muestra la misma tabla de la comprobación: todo debe decir «Ya está».
4. Ejecutar otra vez `1-comprobar.sql`: los conteos deben ser los mismos del paso 2.
5. Recién entonces, publicar en Render la Web API de esta rama y, después, instalar la 1.1.6 en la laptop y el celular.

## Qué conviene saber

- **Se puede ejecutar más de una vez:** lo que ya está en la base no se vuelve a crear.
- **No borra ni cambia datos:** solo agrega tablas, columnas, índices, el rol Soporte y la restricción de los medios de pago con Plin. Los pasajes ya registrados conservan su precio (`importe`); en ellos, `tarifa_original` queda vacía.
- **Si falla, no se aplica nada.** Si a la base le falta alguno de los scripts 01 a 14, se detiene con un mensaje que dice cuál, y no cambia nada. Con cualquier otro error, la transacción se deshace entera: avisar al programador con el mensaje.
- **No incluye:**
  - `sql/20-cron-horario-v4.sql`, el horario de Supabase Cron: lleva la dirección de la Web API y una clave que se escriben a mano, y no hace falta para que el sistema funcione.
  - `sql/21-limpieza-datos-prueba-v4.sql`: **borra todos los pasajes, pagos, boletos, grupos y las cuentas que no son la de admin.** No se ejecuta en la base de la agencia.
- **Cuando entre la v5:** su script 22 es el mismo que este, así que después solo se ejecutan los suyos, del 23 en adelante. Si se vuelve a ejecutar el 22, no cambia nada.
- **Cómo se probó (28/12/2026):** en PostgreSQL 18, en una máquina local, sobre bases con los scripts hasta el 11, el 14, el 19 y el 22. En todas, la base quedó con las mismas tablas y columnas que con los 22 scripts, y la segunda ejecución no cambió nada. Con una base vacía o sin el script 12, se detuvo sin cambiar nada. **No se probó en Supabase.**
