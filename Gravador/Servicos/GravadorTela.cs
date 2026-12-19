using ScreenRecorderLib;

namespace Gravador.Servicos;

public sealed record OpcoesGravacaoTela(
    AreaGravacao Area,
    bool Microfone,
    string? IdMicrofone,
    bool SomComputador,
    string? IdSaida,
    bool MostrarCursor,
    int Fps,
    int Qualidade);

// Envolve a ScreenRecorderLib. Os eventos chegam numa thread da biblioteca: quem assina repassa para a UI.
internal sealed class GravadorTela : IDisposable
{
    // Gravadores que travaram. Ficam referenciados para o finalizador não rodar: ele espera a tarefa nativa para sempre.
    private static readonly List<Recorder> Abandonados = [];

    private Recorder? _gravador;

    public event Action<string>? Concluido;
    public event Action<string>? Falhou;

    public bool Ativo => _gravador is { Status: RecorderStatus.Recording or RecorderStatus.Paused or RecorderStatus.Finishing };

    public void Iniciar(OpcoesGravacaoTela opcoes, string caminho)
    {
        Liberar();

        var area = opcoes.Area;
        // Uma fonte por monitor que a área toca: SourceRect recorta o monitor (coordenadas relativas ao canto dele)
        // e Position coloca o pedaço no lugar certo do quadro final. O que não cai em nenhum monitor sai preto.
        var fontes = Monitores.Recortes(area)
            .Select(r => (RecordingSourceBase)new DisplayRecordingSource(r.Monitor.NomeDispositivo)
            {
                SourceRect = new ScreenRect(r.Recorte.X, r.Recorte.Y, r.Recorte.Width, r.Recorte.Height),
                Position = new ScreenPoint(r.Posicao.X, r.Posicao.Y),
                IsCursorCaptureEnabled = opcoes.MostrarCursor,
                IsBorderRequired = false,
            })
            .ToList();
        if (fontes.Count == 0) throw new InvalidOperationException(Textos.Obter("ErroSemMonitor"));

        var fontesAudio = new List<AudioSourceBase>();
        if (opcoes.Microfone)
            fontesAudio.Add(string.IsNullOrEmpty(opcoes.IdMicrofone)
                ? CaptureAudioSource.Default
                : new CaptureAudioSource(opcoes.IdMicrofone));
        if (opcoes.SomComputador)
            fontesAudio.Add(string.IsNullOrEmpty(opcoes.IdSaida)
                ? LoopbackAudioSource.Default
                : new LoopbackAudioSource(opcoes.IdSaida));

        var configuracao = new RecorderOptions
        {
            SourceOptions = new SourceOptions { RecordingSources = fontes },
            OutputOptions = new OutputOptions
            {
                RecorderMode = RecorderMode.Video,
                OutputFrameSize = new ScreenSize(area.Largura, area.Altura),
                Stretch = StretchMode.Uniform,
            },
            AudioOptions = new AudioOptions
            {
                IsAudioEnabled = fontesAudio.Count > 0,
                AudioSources = fontesAudio,
                Bitrate = AudioBitrate.bitrate_192kbps,
                Channels = AudioChannels.Stereo,
            },
            VideoEncoderOptions = new VideoEncoderOptions
            {
                Framerate = opcoes.Fps,
                Quality = opcoes.Qualidade,
                // Com taxa fixa a biblioteca não informa o fps ao codificador, e pela CPU a gravação congela de 1 a 2 s várias vezes.
                IsFixedFramerate = false,
                // Pela CPU: o codificador da GPU pode parar de aceitar quadros no meio da gravação, e aí a biblioteca espera
                // para sempre e o MP4 fica sem índice (ScreenRecorderLib, issue 374).
                IsHardwareEncodingEnabled = false,
                IsMp4FastStartEnabled = true,
                Encoder = new H264VideoEncoder
                {
                    BitrateMode = H264BitrateControlMode.Quality,
                    EncoderProfile = H264Profile.High,
                },
            },
            MouseOptions = new MouseOptions { IsMousePointerEnabled = opcoes.MostrarCursor },
        };

        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
        var gravador = Recorder.CreateRecorder(configuracao);
        _gravador = gravador;
        // Um gravador abandonado ainda pode concluir depois: o evento dele não pode encerrar a gravação seguinte.
        gravador.OnRecordingComplete += (_, e) => { if (ReferenceEquals(_gravador, gravador)) Concluido?.Invoke(e.FilePath); };
        gravador.OnRecordingFailed += (_, e) => { if (ReferenceEquals(_gravador, gravador)) Falhou?.Invoke(e.Error); };
        gravador.Record(caminho);
    }

    public void Pausar() => _gravador?.Pause();

    public void Retomar() => _gravador?.Resume();

    public void Parar() => _gravador?.Stop();

    // Chamado na thread de UI depois de Concluido/Falhou: liberar dentro do próprio evento da biblioteca pode travar.
    public void Liberar()
    {
        if (_gravador is null) return;
        _gravador.Dispose();
        _gravador = null;
    }

    // Para quando o Stop não conclui: o Dispose esperaria a tarefa travada e congelaria a thread de UI.
    public void Abandonar()
    {
        if (_gravador is null) return;
        Abandonados.Add(_gravador);
        _gravador = null;
    }

    public void Dispose() => Liberar();
}
