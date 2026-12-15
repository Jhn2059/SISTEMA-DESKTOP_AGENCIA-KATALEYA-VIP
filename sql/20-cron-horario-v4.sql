-- Migración v4 (punto 40): horario de Supabase Cron en UTC (Perú es UTC-5).
-- De 02:00 a 06:00 hora Perú la Web API se deja apagar en Render.
-- Ejecutar en el SQL Editor de Supabase reemplazando <la-api>, <cabecera> y <clave>.

-- Eliminar programación anterior si existe
SELECT cron.unschedule('despertar-api')
WHERE EXISTS (SELECT 1 FROM cron.job WHERE jobname = 'despertar-api');

SELECT cron.unschedule('copia-semanal')
WHERE EXISTS (SELECT 1 FROM cron.job WHERE jobname = 'copia-semanal');

-- Despertar la API cada 10 minutos de 06:00 a 01:50 hora Perú (11:00-23:50 y 00:00-06:50 UTC)
SELECT cron.schedule(
    'despertar-api',
    '*/10 0-6,11-23 * * *',
    $$
    SELECT net.http_get(url := 'https://<la-api>.onrender.com/')
    $$
);

-- Copia semanal: domingo a la 01:30 hora Perú (06:30 UTC)
SELECT cron.schedule(
    'copia-semanal',
    '30 6 * * 0',
    $$
    SELECT net.http_post(
        url := 'https://<la-api>.onrender.com/copia-de-datos/semanal',
        headers := '{"<cabecera de la clave>": "<clave del programador de tareas>"}'::jsonb
    )
    $$
);
