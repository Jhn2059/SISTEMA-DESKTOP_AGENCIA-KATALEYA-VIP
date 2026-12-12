FROM mcr.microsoft.com/dotnet/sdk:10.0 AS compilacion
WORKDIR /origen

COPY Directory.Build.props ./
COPY Kataleya.Api/Kataleya.Api.csproj Kataleya.Api/
COPY Kataleya.Aplicacion/Kataleya.Aplicacion.csproj Kataleya.Aplicacion/
COPY Kataleya.Contratos/Kataleya.Contratos.csproj Kataleya.Contratos/
COPY Kataleya.Datos/Kataleya.Datos.csproj Kataleya.Datos/
COPY Kataleya.Dominio/Kataleya.Dominio.csproj Kataleya.Dominio/

RUN dotnet restore Kataleya.Api/Kataleya.Api.csproj

COPY . .
RUN dotnet publish Kataleya.Api/Kataleya.Api.csproj \
    -c Release \
    -o /app \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=compilacion /app .

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_URLS=http://0.0.0.0:10000
EXPOSE 10000

ENTRYPOINT ["dotnet", "Kataleya.Api.dll"]
