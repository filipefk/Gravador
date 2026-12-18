# Gravador

Gravador de tela e de áudio para Windows 10/11, feito em WinUI 3 (.NET 10).

![Aba Tela, com a moldura verde marcando a área de gravação](docs/tela.png)

## Funções
- **Tela** — grava em MP4 (H.264) a área marcada pela moldura, um monitor inteiro ou todas as telas num só vídeo. Opções: microfone (sim/não), som do computador (sim/não), cursor, quadros por segundo, qualidade e minimizar ao gravar.
- **Áudio do computador** — grava em MP3 (128/192/320 kbps) tudo o que toca no alto-falante ou fone escolhido.
- Pausar e continuar; teclas globais **F2** (gravar/parar) e **F3** (pausar/continuar), que funcionam mesmo com a janela minimizada.
- A janela do Gravador nunca aparece nas gravações.

## Escolher a área
Na aba **Tela** aparece uma moldura verde flutuante: arraste pela borda ou pelo ícone do meio para mover e pelas alças para redimensionar (ela pode cruzar monitores). **Tela inteira** encaixa a moldura no monitor em que ela está; **Todas as telas** a estica sobre todos os monitores. Ao gravar, a moldura fica vermelha e fixa; ela nunca aparece no vídeo. Partes da área fora de qualquer monitor saem pretas.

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

## Instalador
Instalador para Windows gerado com [Inno Setup](https://jrsoftware.org/isinfo.php). Instala em `C:\Program Files\Gravador` e cria atalho no menu Iniciar (e, opcionalmente, na área de trabalho). Se o **.NET 10 Runtime** ou o **Visual C++ Redistributable x64** não forem encontrados, ele avisa e oferece abrir a página de download, sem interromper a instalação. A desinstalação mantém as configurações e as gravações.

Para gerar (requer o `iscc` do Inno Setup no PATH):

1. Atualize a versão em `Gravador\Instalador\Instalador.iss` (`AppVersion` e `OutputBaseFilename`), em `Gravador\Gravador.csproj` (`Version`) e em `Gravador\app.manifest` (`assemblyIdentity version`).
2. Execute `Release.cmd` na raiz: publica em Release (x64) em `Gravador\bin\Publicar`, apaga o instalador anterior e gera `Gravador\Instalador\Gravador-X.Y.Z.exe`.

Configurações e log de erros ficam em `%LocalAppData%\Gravador`. Vídeos vão para `Vídeos\Gravador` e áudios para `Música\Gravador` (dá para trocar na tela).

## Bibliotecas
- [ScreenRecorderLib](https://github.com/sskodje/ScreenRecorderLib) (MIT) — captura e codificação de vídeo via Media Foundation.
- [NAudio](https://github.com/naudio/NAudio) (MIT) — captura do áudio do sistema (WASAPI loopback).
- [NAudio.Lame](https://github.com/Corey-M/NAudio.Lame) (MIT) + LAME (LGPL) — codificação MP3.
- Windows App SDK / WinUI 3 e CommunityToolkit.WinUI (MIT).
