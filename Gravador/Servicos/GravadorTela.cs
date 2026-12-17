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
    private Recorder? _gravador;

    public event Action<string>? Concluido;
    public event Action<string>? Falhou;

    public bool Ativo => _gravador is { Status: RecorderStatus.Recording or RecorderStatus.Paused or RecorderStatus.Finishing };

    public void Iniciar(OpcoesGravacaoTela opcoes, string caminho)
    {
        Liberar();

        var area = opcoes.Area;
        var fonte = new DisplayRecordingSource(area.Monitor)
        {
            // SourceRect da fonte recorta o próprio monitor: coordenadas relativas ao canto dele.
            SourceRect = new ScreenRect(area.X, area.Y, area.Largura, area.Altura),
            IsCursorCaptureEnabled = opcoes.MostrarCursor,
        };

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
            SourceOptions = new SourceOptions { RecordingSources = [fonte] },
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
                IsFixedFramerate = true,
                IsHardwareEncodingEnabled = true,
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
        _gravador = Recorder.CreateRecorder(configuracao);
        _gravador.OnRecordingComplete += (_, e) => Concluido?.Invoke(e.FilePath);
        _gravador.OnRecordingFailed += (_, e) => Falhou?.Invoke(e.Error);
        _gravador.Record(caminho);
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

    public void Dispose() => Liberar();
}
