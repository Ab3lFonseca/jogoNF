; Instalador Windows (Inno Setup 6). Normalmente chamado por Scripts\Build-Windows.ps1 -Installer,
; que passa as definições abaixo. Para compilar à mão:
;   ISCC.exe /DAppVersion=0.1.0 /DBuildId=dev /DSourceDir=..\Build\Windows /DOutputDir=Output /DExeName=FiscalTycoon setup.iss

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef BuildId
  #define BuildId "local"
#endif
#ifndef SourceDir
  #define SourceDir "..\Build\Windows"
#endif
#ifndef OutputDir
  #define OutputDir "Output"
#endif
#ifndef ExeName
  #define ExeName "FiscalTycoon"
#endif

; Título provisório: trocar junto com o nome do jogo.
#define AppName "Fiscal Tycoon"
#define AppPublisher "Fiscal Tycoon (provisório)"

#if !FileExists(AddBackslash(SourceDir) + ExeName + ".exe")
  #error "Executável não encontrado em SourceDir. Gere a build antes do instalador."
#endif

[Setup]
; AppId identifica o jogo para atualização e desinstalação: NUNCA mudar depois do primeiro lançamento.
AppId={{6F3C2B8E-4D1A-4C7B-9E2F-8A5D3B1C7E40}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
VersionInfoVersion={#AppVersion}
VersionInfoDescription={#AppName} ({#BuildId})
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
; Permite instalar sem admin (pasta do usuário) ou para todos (Program Files).
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir={#OutputDir}
OutputBaseFilename={#ExeName}-Setup-{#AppVersion}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#ExeName}.exe
UninstallDisplayName={#AppName}
CloseApplications=yes

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
; A pasta inteira da build: .exe, <Nome>_Data, UnityPlayer.dll, runtime etc.
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#ExeName}.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#ExeName}.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\{#ExeName}.exe"; Description: "{cm:LaunchProgram,{#StringChange(AppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

; Saves ficam em %USERPROFILE%\AppData\LocalLow\<empresa>\<produto> (Application.persistentDataPath)
; e são preservados na desinstalação de propósito: o jogador não perde campanhas ao reinstalar.
