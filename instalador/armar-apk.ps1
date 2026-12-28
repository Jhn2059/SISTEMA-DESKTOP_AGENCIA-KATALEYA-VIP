# Arma el APK firmado. Lo usan los workflows y sirve igual en cualquier PC con .NET 10, MAUI y el SDK de Android:
#   .\instalador\armar-apk.ps1 -ArchivoDeClave C:\ruta\debug.keystore
# La contraseña se lee de la variable KATALEYA_CLAVE; sin ella se usa la estándar de las claves «debug» de Android.
# El archivo de la clave NO se sube nunca al repositorio.
param(
    [Parameter(Mandatory)] [string]$ArchivoDeClave,
    [string]$Alias = 'androiddebugkey',
    # Huella pública (SHA-256) de la firma con que se instalaron las versiones anteriores.
    # Android solo instala encima un APK con esta misma firma: si no coincide, no se arma nada.
    [string]$Huella = 'EAB381396F4F537A1B82A7DBA92ED7CA6C5FBD3B668F2F36E404923C0BD1F7ED',
    [string]$Salida = 'publicacion/android'
)

$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $PSScriptRoot
$clave = (Resolve-Path $ArchivoDeClave).Path
if (-not $env:KATALEYA_CLAVE) { $env:KATALEYA_CLAVE = 'android' }
if (-not [IO.Path]::IsPathRooted($Salida)) { $Salida = Join-Path $raiz $Salida }

function Assert-Huella([string[]]$Texto, [string]$Patron, [string]$Origen) {
    $encontradas = @($Texto | Select-String $Patron | ForEach-Object { $_.Matches[0].Groups[1].Value.Replace(':', '').ToUpper() } | Select-Object -Unique)
    if ($encontradas.Count -ne 1) { throw "No se pudo leer la firma de $Origen. Revise el archivo, el alias y la contraseña." }
    if ($encontradas[0] -ne $Huella) {
        throw "La firma de $Origen no es la de las versiones instaladas: Android no actualizaría.`nEsperada:   $Huella`nEncontrada: $($encontradas[0])"
    }
}

# Se revisa la clave antes de compilar, para no esperar en vano.
$keytool = Get-Command keytool -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -First 1
if (-not $keytool -and $env:JAVA_HOME) { $keytool = Join-Path $env:JAVA_HOME 'bin/keytool' }
if ($keytool) {
    Assert-Huella (& $keytool -list -v -keystore $clave -alias $Alias '-storepass:env' KATALEYA_CLAVE) 'SHA256:\s*([0-9A-Fa-f:]{95})' 'la clave'
}

[xml]$props = Get-Content (Join-Path $raiz 'Directory.Build.props')
$version = "$($props.Project.PropertyGroup.KataleyaVersion)".Trim()
if (Test-Path $Salida) { Remove-Item $Salida -Recurse -Force }

dotnet publish (Join-Path $raiz 'Kataleya.Movil/Kataleya.Movil.csproj') -c Release -f net10.0-android -o $Salida `
    -p:AndroidPackageFormat=apk -p:AndroidKeyStore=true "-p:AndroidSigningKeyStore=$clave" "-p:AndroidSigningKeyAlias=$Alias" `
    -p:AndroidSigningStorePass=env:KATALEYA_CLAVE -p:AndroidSigningKeyPass=env:KATALEYA_CLAVE
if ($LASTEXITCODE) { throw 'El APK no compila.' }

$firmado = Get-ChildItem $Salida -Filter '*-Signed.apk' | Select-Object -First 1
if (-not $firmado) { throw 'No se generó el APK firmado.' }

$sdk = @($env:ANDROID_HOME, $env:ANDROID_SDK_ROOT, "$env:LOCALAPPDATA\Android\Sdk", "${env:ProgramFiles(x86)}\Android\android-sdk") |
    Where-Object { $_ -and (Test-Path (Join-Path $_ 'build-tools')) } | Select-Object -First 1
if (-not $sdk) { throw 'No se encontró el SDK de Android para comprobar la firma. Indique su carpeta en ANDROID_HOME.' }
$apksigner = Get-ChildItem (Join-Path $sdk 'build-tools') -Recurse -Include 'apksigner.bat', 'apksigner' -File |
    Sort-Object FullName | Select-Object -Last 1
$firma = & $apksigner.FullName verify --print-certs $firmado.FullName
if ($LASTEXITCODE) { throw 'La firma del APK no es válida.' }
Assert-Huella $firma 'certificate SHA-256 digest:\s*([0-9a-fA-F]{64})' 'el APK'

$destino = Join-Path $Salida "Kataleya-$version.apk"
Move-Item $firmado.FullName $destino -Force
Get-ChildItem $Salida | Where-Object FullName -ne (Get-Item $destino).FullName | Remove-Item -Recurse -Force
"Listo: $destino"
