# Gravador

Gravador de tela e de áudio para Windows 10/11, feito em WinUI 3 (.NET 10).

## Funções
- **Tela** — grava em MP4 (H.264) uma área escolhida com o mouse ou um monitor inteiro. Opções: microfone (sim/não), som do computador (sim/não), cursor, quadros por segundo, qualidade e minimizar ao gravar.
- **Áudio do computador** — grava em MP3 (128/192/320 kbps) tudo o que toca no alto-falante ou fone escolhido.
- Pausar e continuar; teclas globais **F2** (gravar/parar) e **F3** (pausar/continuar), que funcionam mesmo com a janela minimizada.
- A janela do Gravador nunca aparece nas gravações.

## Selecionar a área
Clique em **Selecionar área**: a tela congela e escurece. Arraste um retângulo e solte. **Enter** ou duplo clique escolhe o monitor inteiro; **Esc** ou clique direito cancela.

## Requisitos
- Windows 10 2004 (19041) ou mais novo, x64.
- .NET 10 Runtime.
- [Visual C++ Redistributable x64](https://aka.ms/vs/17/release/vc_redist.x64.exe) (exigido pela ScreenRecorderLib).
- Media Foundation (já vem no Windows; nas edições N/KN instale o "Media Feature Pack").

## Compilar e publicar
Abra `Gravador.slnx` no Visual Studio (plataforma x64). Para publicar:

```powershell
dotnet publish Gravador\Gravador.csproj -c Release -r win-x64 --self-contained false -p:Platform=x64 -o Gravador\bin\Publicar
```

Configurações e log de erros ficam em `%LocalAppData%\Gravador`. Vídeos vão para `Vídeos\Gravador` e áudios para `Música\Gravador` (dá para trocar na tela).

## Bibliotecas
- [ScreenRecorderLib](https://github.com/sskodje/ScreenRecorderLib) (MIT) — captura e codificação de vídeo via Media Foundation.
- [NAudio](https://github.com/naudio/NAudio) (MIT) — captura do áudio do sistema (WASAPI loopback).
- [NAudio.Lame](https://github.com/Corey-M/NAudio.Lame) (MIT) + LAME (LGPL) — codificação MP3.
- Windows App SDK / WinUI 3 e CommunityToolkit.WinUI (MIT).
