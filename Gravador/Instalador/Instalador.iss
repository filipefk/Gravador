[Languages]
Name: "brazilian"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Setup]
; Identificador fixo da instalação, para upgrades e desinstalação estáveis
AppId=Gravador
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
AppName=Gravador
AppVersion=1.0.0
AppPublisher=Filipe Kanitz
DefaultDirName={commonpf}\Gravador
DefaultGroupName=Gravador
OutputDir=.
SetupIconFile="..\Assets\Gravador.ico"
UninstallDisplayIcon={app}\Gravador.exe
OutputBaseFilename=Gravador-1.0.0
Compression=lzma
SolidCompression=yes
DisableProgramGroupPage=yes
; Windows 10 2004 (19041), o mesmo mínimo do Gravador.csproj
MinVersion=10.0.19041

[Files]
; Copia todo o resultado do dotnet publish (inclui Assets, o Gravador.pri e o Windows App SDK self-contained)
Source: "..\bin\Publicar\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Gravador"; Filename: "{app}\Gravador.exe"
Name: "{commondesktop}\Gravador"; Filename: "{app}\Gravador.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Criar atalho na área de trabalho"; GroupDescription: "Opções adicionais:"

[Run]
; Executa o programa após a instalação
Filename: "{app}\Gravador.exe"; Description: "Executar o Gravador"; Flags: nowait postinstall skipifsilent

[Code]
const
  UrlDotNet = 'https://dotnet.microsoft.com/download/dotnet/10.0';
  UrlVCRedist = 'https://aka.ms/vs/17/release/vc_redist.x64.exe';
  ChaveVCRedist = 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64';

// O WinUI 3 usa só o runtime base do .NET (não o Desktop Runtime do WinForms/WPF).
function DotNetInstalado: Boolean;
var
  Busca: TFindRec;
begin
  Result := FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.NETCore.App\10.*'), Busca);
  if Result then
    FindClose(Busca);
end;

// A ScreenRecorderLib é nativa (C++) e exige o Visual C++ Redistributable x64 (2015-2022).
// O instalador grava a chave nas duas visões do Registro; basta encontrar em uma.
function VCRedistInstalado: Boolean;
var
  Instalado: Cardinal;
begin
  Result :=
    (RegQueryDWordValue(HKLM64, ChaveVCRedist, 'Installed', Instalado) and (Instalado = 1)) or
    (RegQueryDWordValue(HKLM32, ChaveVCRedist, 'Installed', Instalado) and (Instalado = 1));
end;

procedure OferecerDownload(Mensagem, Url: String);
var
  CodigoErro: Integer;
begin
  if SuppressibleMsgBox(Mensagem + #13#10#13#10 + 'Deseja abrir a página de download agora? A instalação continuará normalmente.',
    mbConfirmation, MB_YESNO, IDNO) = IDYES then
    ShellExec('open', Url, '', '', SW_SHOWNORMAL, ewNoWait, CodigoErro);
end;

function InitializeSetup: Boolean;
begin
  Result := True;

  if not DotNetInstalado then
    OferecerDownload('O Gravador precisa do .NET 10 Runtime (x64), que não foi encontrado neste computador.', UrlDotNet);

  if not VCRedistInstalado then
    OferecerDownload('A gravação de tela precisa do Microsoft Visual C++ Redistributable (x64), que não foi encontrado neste computador.', UrlVCRedist);
end;
