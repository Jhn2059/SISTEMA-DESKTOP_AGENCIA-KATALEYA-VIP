-- Ampliación del alcance v5 (punto 70): horario de Supabase Cron en UTC (Perú es UTC-5).
-- La Web API se deja apagar de 02:00 a 05:00 hora Perú (07:00 a 10:00 UTC):
-- se la despierta cada 10 minutos fuera de ese horario: */10 0-6,10-23 * * *.
-- La copia semanal sigue el domingo a la 01:30 hora Perú (06:30 UTC).
-- La tarea diaria se pide a las 09:00 hora Perú (14:00 UTC): borra las fotos vencidas y
-- avisa las licencias por vencer.
-- Ejecutar en el SQL Editor de Supabase reemplazando <la-api> y <clave>.
-- No depende de la versión de la Web API, pero la tarea diaria necesita la Web API nueva.

-- Eliminar la programación anterior si existe.
SELECT cron.unschedule('despertar-api')
WHERE EXISTS (SELECT 1 FROM cron.job WHERE jobname = 'despertar-api');

SELECT cron.unschedule('copia-semanal')
WHERE EXISTS (SELECT 1 FROM cron.job WHERE jobname = 'copia-semanal');

SELECT cron.unschedule('tarea-diaria')
WHERE EXISTS (SELECT 1 FROM cron.job WHERE jobname = 'tarea-diaria');

-- Despertar la API cada 10 minutos de 05:00 a 02:00 hora Perú (10:00-23:50 y 00:00-06:50 UTC).
SELECT cron.schedule(
    'despertar-api',
    '*/10 0-6,10-23 * * *',
    $$
    SELECT net.http_get(url := 'https://<la-api>.onrender.com/')
    $$
);

-- Copia semanal: domingo a la 01:30 hora Perú (06:30 UTC), como estaba.
SELECT cron.schedule(
    'copia-semanal',
    '30 6 * * 0',
    $$
    SELECT net.http_post(
        url := 'https://<la-api>.onrender.com/copia-de-datos/semanal',
        headers := '{"X-Clave-Programador": "<clave del programador de tareas>"}'::jsonb
    )
    $$
);

-- Tarea diaria: todos los días a las 09:00 hora Perú (14:00 UTC).
SELECT cron.schedule(
    'tarea-diaria',
    '0 14 * * *',
    $$
    SELECT net.http_post(
        url := 'https://<la-api>.onrender.com/tareas/diarias',
        headers := '{"X-Clave-Programador": "<clave del programador de tareas>"}'::jsonb
    )
    $$
);

-- Comprobación (solo lectura): los trabajos programados.
SELECT jobid, jobname, schedule, active
FROM cron.job
ORDER BY jobname;
