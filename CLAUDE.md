# CLAUDE.md — Gravador

App WinUI 3 (Windows App SDK 2, .NET 10, x64, não empacotado) que grava a tela (área selecionada, com microfone e/ou som do computador opcionais) em MP4 e o áudio do computador em MP3. Segue a skill `winui3-app`.

## Estrutura
- `Gravador/JanelaPrincipal.xaml(.cs)` — janela única (Mica + TitleBar), estado da gravação, timer de status, `Disparar(Task)`.
  - `.Tela.cs` gravação de tela · `.Audio.cs` gravação de áudio · `.Atalhos.cs` F2/F3 globais (RegisterHotKey + SetWindowSubclass) · `.Dialogos.cs` ContentDialog, InfoBar, pickers · `.Sobre.cs` diálogo "Sobre" (botão ao lado das abas, F1), no mesmo modelo do `D:\Fontes\MusicPlayer`.
- `Gravador/JanelaMoldura.xaml(.cs)` — moldura flutuante (sempre no topo, sem borda) que marca a área na aba Tela: verde e arrastável parada, vermelha e fixa gravando. O miolo é recortado por `SetWindowRgn` (o clique atravessa); arrasto feito à mão com `GetCursorPos` + `AppWindow.MoveAndResize`; alças são `Controles/AlcaMoldura` (ProtectedCursor). Dispara `AreaAlterada` ao soltar.
- `AreaGravacao` — pixels físicos da área de trabalho virtual (pode cruzar monitores), largura/altura pares; `Monitores.Validar` encaixa na união dos monitores.
- `Gravador/Servicos/` — sem UI: `GravadorTela` (ScreenRecorderLib 7), `GravadorAudioSistema` (NAudio loopback + NAudio.Lame), `Monitores`, `DispositivosAudio`, `Configuracoes` (JSON em `%LocalAppData%\Gravador`), `Log`.
- `Gravador/Strings/pt-BR/Resources.resw` — todos os textos (x:Uid no XAML, `Textos.Obter/Formatar` no código).

## Convenções e decisões
- Code-behind em partials (`DependentUpon`), nomes em português, prefixos de `x:Name` da skill (`cbx` ComboBox, `scd` SettingsCard, `sbr`/`sbi` SelectorBar, `pgb` ProgressBar, `ctl` ContentControl, `pnl` painel, `ret` Rectangle, `rge` RectangleGeometry).
- Sem `<summary>`; comentar os contornos (por quê).
- **NAudio fica na 2.x** (`NAudio.Core`/`NAudio.Wasapi` 2.2.1): o NAudio.Lame 2.1 é compilado contra o NAudio.Core 2.x.
- **ScreenRecorderLib 7**: áudio por `AudioOptions.AudioSources` (`CaptureAudioSource` = microfone, `LoopbackAudioSource` = som do computador); uma `DisplayRecordingSource` por monitor que a área toca (`Monitores.Recortes`), com `SourceRect` relativo ao monitor e `Position` relativa ao canto da área; `DeviceName` é o `\\.\DISPLAYn` vindo de `GetMonitorInfo`. Liberar o `Recorder` na thread de UI, depois do evento de conclusão. Codificação por CPU (`IsHardwareEncodingEnabled = false`): a da GPU pode travar no meio (issue 374 da biblioteca). `IsFixedFramerate = false`: com taxa fixa, a codificação por CPU congela o vídeo de 1 a 2 s várias vezes. Se o `Stop` não concluir em 20 s sem o arquivo crescer, o gravador é abandonado (`Abandonar`), nunca com `Dispose`, que congelaria a UI.
- O loopback WASAPI não entrega dados em silêncio: `GravadorAudioSistema` toca silêncio no mesmo dispositivo (`WasapiOut` + `SilenceProvider`) para o MP3 manter a duração real.
- A janela principal e a moldura usam `WDA_EXCLUDEFROMCAPTURE` só durante a gravação de tela (`ExcluirDaCaptura`): não aparecem no vídeo, mas parado dá para tirar print delas.
- **Instalador** (Inno Setup, baseado no do `D:\Fontes\MarkdownEditor`): `Gravador\Instalador\Instalador.iss` (UTF-8 com BOM, senão o `iscc` estraga os acentos) + `Release.cmd` na raiz (`dotnet publish` para `Gravador\bin\Publicar` → apaga `Gravador-*.exe` → `iscc`). `AppId=Gravador` fixo (não alterar). `InitializeSetup` só avisa (com link de download) se faltar o .NET 10 Runtime ou o VC++ Redistributable x64 (`VC\Runtimes\x64`, `Installed=1`). Versão em três lugares: `.iss` (`AppVersion`, `OutputBaseFilename`), `Gravador.csproj` (`Version`) e `app.manifest`.
- Não fazer build automaticamente: o usuário compila no Visual Studio.
