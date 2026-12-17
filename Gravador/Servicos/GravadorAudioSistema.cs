using NAudio.CoreAudioApi;
using NAudio.Lame;
using NAudio.Wave;

namespace Gravador.Servicos;

// Grava o que sai no alto-falante (loopback WASAPI) direto em MP3.
// Os eventos chegam na thread de captura do NAudio: quem assina repassa para a UI.
internal sealed class GravadorAudioSistema : IDisposable
{
    private readonly Lock _trava = new();
    private WasapiLoopbackCapture? _captura;
    private WasapiOut? _silencio;
    private LameMP3FileWriter? _escritor;
    private MMDevice? _dispositivoCaptura;
    private MMDevice? _dispositivoSilencio;
    private string _caminho = string.Empty;
    private int _canaisOrigem;
    private int _canaisDestino;
    private bool _ehFloat;
    private byte[] _bufferConvertido = [];
    private volatile bool _pausado;
    private float _pico;

    public event Action<string>? Concluido;
    public event Action<string>? Falhou;

    public bool Ativo => _captura is not null;

    public void Iniciar(string? idDispositivo, int bitrateKbps, string caminho)
    {
        Liberar();
        _caminho = caminho;
        _pausado = false;
        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);

        try
        {
            using var enumerador = new MMDeviceEnumerator();
            _dispositivoCaptura = ObterDispositivo(enumerador, idDispositivo);
            _dispositivoSilencio = ObterDispositivo(enumerador, idDispositivo);

            _captura = new WasapiLoopbackCapture(_dispositivoCaptura);
            var formato = _captura.WaveFormat;
            _canaisOrigem = formato.Channels;
            // O LAME só codifica mono ou estéreo: em 5.1/7.1 ficam os dois canais frontais.
            _canaisDestino = Math.Min(formato.Channels, 2);
            _ehFloat = formato.Encoding == WaveFormatEncoding.IeeeFloat
                || (formato.Encoding == WaveFormatEncoding.Extensible && formato.BitsPerSample == 32);
            if (!_ehFloat && formato.BitsPerSample != 16)
                throw new NotSupportedException(Textos.Formatar("ErroFormatoAudio", formato.ToString()));

            _escritor = new LameMP3FileWriter(caminho, new WaveFormat(formato.SampleRate, 16, _canaisDestino), bitrateKbps);

            // O loopback WASAPI não entrega dados enquanto nada toca: os trechos em silêncio sumiriam e o MP3
            // ficaria mais curto que o tempo real. Tocar silêncio no mesmo dispositivo mantém o fluxo contínuo.
            _silencio = new WasapiOut(_dispositivoSilencio, AudioClientShareMode.Shared, true, 100);
            _silencio.Init(new SilenceProvider(_dispositivoSilencio.AudioClient.MixFormat));
            _silencio.Play();

            _captura.DataAvailable += Captura_DataAvailable;
            _captura.RecordingStopped += Captura_RecordingStopped;
            _captura.StartRecording();
        }
        catch
        {
            Liberar();
            throw;
        }
    }

    public void Pausar() => _pausado = true;

    public void Retomar() => _pausado = false;

    public void Parar() => _captura?.StopRecording();

    public float LerPicoEZerar()
    {
        lock (_trava)
        {
            var pico = _pico;
            _pico = 0;
            return pico;
        }
    }

    private static MMDevice ObterDispositivo(MMDeviceEnumerator enumerador, string? id) =>
        string.IsNullOrEmpty(id)
            ? enumerador.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)
            : enumerador.GetDevice(id);

    private void Captura_DataAvailable(object? sender, WaveInEventArgs e)
    {
        var bytesPorAmostra = _ehFloat ? 4 : 2;
        var quadros = e.BytesRecorded / (bytesPorAmostra * _canaisOrigem);
        var tamanho = quadros * _canaisDestino * 2;
        if (_bufferConvertido.Length < tamanho) _bufferConvertido = new byte[tamanho];

        var origem = e.Buffer.AsSpan(0, e.BytesRecorded);
        var destino = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, short>(_bufferConvertido.AsSpan(0, tamanho));
        float pico = 0;
        for (var q = 0; q < quadros; q++)
        {
            for (var c = 0; c < _canaisDestino; c++)
            {
                var indice = q * _canaisOrigem + c;
                float valor = _ehFloat
                    ? BitConverter.ToSingle(origem.Slice(indice * 4, 4))
                    : BitConverter.ToInt16(origem.Slice(indice * 2, 2)) / 32768f;
                valor = Math.Clamp(valor, -1f, 1f);
                pico = Math.Max(pico, Math.Abs(valor));
                destino[q * _canaisDestino + c] = (short)(valor * short.MaxValue);
            }
        }

        lock (_trava) _pico = Math.Max(_pico, pico);

        // Na pausa a captura continua (retomar é instantâneo), mas as amostras são descartadas.
        if (_pausado) return;
        _escritor?.Write(_bufferConvertido, 0, tamanho);
    }

    private void Captura_RecordingStopped(object? sender, StoppedEventArgs e)
    {
        var caminho = _caminho;
        string? erro = e.Exception?.Message;
        try
        {
            Liberar();
        }
        catch (Exception ex) when (ex is IOException or System.Runtime.InteropServices.COMException)
        {
            Log.Gravar(ex);
            erro ??= ex.Message;
        }

        if (erro is null) Concluido?.Invoke(caminho);
        else Falhou?.Invoke(erro);
    }

    private void Liberar()
    {
        if (_captura is not null)
        {
            _captura.DataAvailable -= Captura_DataAvailable;
            _captura.RecordingStopped -= Captura_RecordingStopped;
            _captura.Dispose();
            _captura = null;
        }
        _silencio?.Stop();
        _silencio?.Dispose();
        _silencio = null;
        // Fechar o escritor grava o fim do MP3 (último quadro e tag).
        _escritor?.Dispose();
        _escritor = null;
        _dispositivoCaptura?.Dispose();
        _dispositivoCaptura = null;
        _dispositivoSilencio?.Dispose();
        _dispositivoSilencio = null;
    }

    public void Dispose()
    {
        if (_captura is not null) _captura.StopRecording();
        Liberar();
    }
}
