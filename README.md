# Sistema de la Agencia Kataleya VIP

Venta de pasajes, salidas, conductores y dinero de la agencia. Tiene un programa para la laptop (Windows), una aplicación para el celular (Android) y una Web API con base de datos PostgreSQL.

## Proyectos

| Carpeta | Qué es |
|---|---|
| `Kataleya.Dominio` | Reglas del negocio |
| `Kataleya.Aplicacion` | Servicios (casos de uso) |
| `Kataleya.Datos` | Acceso a la base y a los servicios externos |
| `Kataleya.Contratos` | Datos que comparten la API y las aplicaciones |
| `Kataleya.Api` | Web API (se publica en Render con el `Dockerfile`) |
| `Kataleya.Cliente` | Cliente de la API que usan las dos aplicaciones |
| `Kataleya.Escritorio` | Aplicación de la laptop (.NET MAUI, Windows) |
| `Kataleya.Movil` | Aplicación del celular (.NET MAUI, Android) |
| `Kataleya.Pruebas` | Pruebas automáticas |
| `sql` | Scripts de la base, numerados en orden |
| `instalador` | Instalador de Windows (Inno Setup) |
| `docs` | Documentos del proyecto |

## Requisitos

- SDK de .NET 10
- Para las aplicaciones: `dotnet workload install maui`
- Inno Setup 6, solo para armar el instalador

## Comandos

```bash
# Pruebas
dotnet test Kataleya.Pruebas/Kataleya.Pruebas.csproj

# Web API
dotnet run --project Kataleya.Api

# Laptop
dotnet build Kataleya.Escritorio/Kataleya.Escritorio.csproj -c Release -r win-x64

# Celular
dotnet build Kataleya.Movil/Kataleya.Movil.csproj -c Release -f net10.0-android
```

En Release, las dos aplicaciones usan la API de producción. En Debug, la laptop usa `http://localhost:5080/`; para esa dirección hace falta `KATALEYA_PERMITIR_HTTP=true`, y con `KATALEYA_API` se indica otra. El celular usa siempre producción, salvo que se compile con `-p:KataleyaApiLocal=true`.

La versión se cambia solo en `Directory.Build.props`.

## Documentos

- [Configuración y publicación](docs/configuracion-y-publicacion.md)
- [Informe de lo que falta](docs/informe-pendientes-v5.md)

Las claves no se guardan en el repositorio: van en las variables de entorno de Render.
