; Instalador de Windows (punto 14 de «Cambios para el programador»; ERS IS-B01, IS-B04, IS-04).
; Por usuario y sin permisos de administrador, con accesos directos y desinstalador.
; El AppId NO se cambia nunca: así una versión nueva se instala encima y conserva la
; configuración de la laptop (impresora y ancho de papel) (IS-04).
;
; Antes, publicar la carpeta (lo mismo que hace el workflow «Compilar Kataleya»):
;   dotnet publish Kataleya.Escritorio/Kataleya.Escritorio.csproj -c Release -f net10.0-windows10.0.19041.0 -r win-x64 --self-contained true -p:WindowsPackageType=None -p:WindowsAppSDKSelfContained=true -o publicacion/win-x64
; Luego, desde la carpeta del repositorio:
;   "%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe" instalador\kataleya.iss

; La versión sale del programa publicado (KataleyaVersion en Directory.Build.props): no se escribe aquí.
#define VersionDelExe GetVersionNumbersString(AddBackslash(SourcePath) + "..\publicacion\win-x64\Kataleya.Escritorio.exe")
#define Version Copy(VersionDelExe, 1, RPos(".", VersionDelExe) - 1)

[Setup]
AppId={{2F42CD49-8AD2-4441-92FE-901D0A36FBFE}
AppName=Sistema Desktop de la Agencia Kataleya VIP
AppVersion={#Version}
AppVerName=Kataleya VIP {#Version}
AppPublisher=EMPRESA TURISMO VIP KATALEYA SV E.I.R.L.
DefaultDirName={autopf}\Kataleya
DefaultGroupName=Kataleya
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; Windows 10 versión 1809 o superior (RNF-11).
MinVersion=10.0.17763
OutputDir=salida
OutputBaseFilename=Instalar-Kataleya-{#Version}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
; Ícono del instalador según Penpot («Ícono (instalador)»): la estrella con la flecha azul.
SetupIconFile=kataleya-instalador.ico
UninstallDisplayIcon={app}\Kataleya.Escritorio.exe
UninstallDisplayName=Kataleya VIP
CloseApplications=yes

[Languages]
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "escritorio"; Description: "Crear un acceso directo en el escritorio"; GroupDescription: "Accesos directos:"

[Files]
Source: "..\publicacion\win-x64\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion createallsubdirs

; Los accesos directos se llaman «Kataleya VIP». Se borran los de las versiones anteriores,
; que se llamaban solo «Kataleya», para que no queden dos.
[InstallDelete]
Type: files; Name: "{autoprograms}\Kataleya.lnk"
Type: files; Name: "{autodesktop}\Kataleya.lnk"

[Icons]
Name: "{autoprograms}\Kataleya VIP"; Filename: "{app}\Kataleya.Escritorio.exe"
Name: "{autodesktop}\Kataleya VIP"; Filename: "{app}\Kataleya.Escritorio.exe"; Tasks: escritorio

[Run]
Filename: "{app}\Kataleya.Escritorio.exe"; Description: "Abrir Kataleya VIP"; Flags: nowait postinstall skipifsilent
; Al actualizar desde el propio programa (CDU-24, /SILENT) se vuelve a abrir solo.
Filename: "{app}\Kataleya.Escritorio.exe"; Flags: nowait skipifnotsilent
