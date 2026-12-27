# Restaurar una copia semanal (equipo de soporte)

La Web API guarda cada domingo a la 1:30 a. m. (hora del Perú) una copia cifrada de la base en la carpeta de Google Drive de la empresa (RNF-17, CDU-22) y conserva las 8 últimas. Restaurarla lo hace el equipo de soporte, fuera del sistema, en no más de dos días.

## Formato

- **KTLY2 (actual)**: `kataleya-copia-AAAA-MM-DD-HHMM.cifrada` = `KTLY2` + nonce (12 bytes) + etiqueta (16 bytes) + datos cifrados con AES-256-GCM usando la clave directa de 32 bytes en base64 (`Copias:Clave`).
- **KTLY1 (compatibilidad)**: `KTLY1` + sal (16 bytes) + nonce (12) + etiqueta (16) + datos cifrados con AES-256-GCM usando PBKDF2-SHA256 (200 000 iteraciones) a partir de `Copia:ClaveDeCifrado`.

Los datos descifrados son un `.zip` con un CSV por tabla (con encabezado).

## Pasos

1. Descargar la copia de Google Drive y descifrarla:
   `python descifrar-copia.py kataleya-copia-AAAA-MM-DD-HHMM.cifrada "<clave en base64>"`
2. Descomprimir el `.zip`.
3. En una base vacía, ejecutar los scripts de esquema (en orden: `01-esquema.sql`, `04-tarifas-y-parametros.sql`, `06-unidades-salidas-pasajes.sql`, `07-grupos.sql`, `08-gestion-pasajes.sql`, `09-cuadre.sql`, `10-bitacora.sql`, `11-contingencia.sql`, `12-cuentas-y-bitacora-v2.sql`, `13-viajes-grupos-vehiculos-v2.sql`, `14-pagos-v2.sql`, `15-preferencias.sql`, `16-copia-de-respaldo.sql`, `17-concurrencia-e-impresion-v3.sql`, `18-seguridad-y-diferidos-v4.sql`, `19-soporte-v4.sql`, `22-precio-del-pasaje-y-plin.sql`, `23-ampliacion-v5.sql`) sin ejecutar los de datos iniciales ni limpieza.
4. Cargar las tablas en este orden, desde la carpeta de los CSV:

```
psql "cadena de conexión" -v ON_ERROR_STOP=1 -f restaurar-copia.sql
```

5. Revisar que el sistema abra y que el último pasaje sea el esperado.
