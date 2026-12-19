using Gravador.Servicos;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Windows.Graphics;

namespace Gravador;

internal enum EstadoGravacao { Parado, Gravando, Pausado, Finalizando }

[SuppressMessage("Design", "CA1001", Justification = "Window não é IDisposable: os gravadores são liberados no Closed.")]
public sealed partial class JanelaPrincipal : Window
{
    private static readonly TimeSpan LimiteFinalizacao = TimeSpan.FromSeconds(20);

    private readonly DispatcherQueue _filaInterface;
    private readonly DispatcherQueueTimer _timerStatus;
    private readonly Configuracoes _config;
    private readonly GravadorTela _gravadorTela = new();
    private readonly GravadorAudioSistema _gravadorAudio = new();
    private readonly Stopwatch _cronometro = new();
    private readonly Stopwatch _semProgresso = new(); // tempo desde a última mudança no tamanho do arquivo
    private readonly nint _hwnd;

    private EstadoGravacao _estado = EstadoGravacao.Parado;
    private bool _gravandoTela;
    private string? _caminhoAtual;
    private long _tamanhoAtual;
    private string? _ultimoArquivo;
    private bool _fecharAoConcluir;
    private bool _fechamentoConfirmado;
    private bool _minimizadaPelaGravacao;

    public JanelaPrincipal()
    {
        InitializeComponent();
        _filaInterface = DispatcherQueue; // só pode ser lido na thread de UI: guardar aqui
        _hwnd = Win32Interop.GetWindowFromWindowId(AppWindow.Id);

        Title = Textos.Obter("TituloApp");
        tlbTitulo.Title = Title;
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(tlbTitulo);
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "Gravador.ico"));
        AppWindow.Closing += AppWindow_Closing;
        AppWindow.Changed += AppWindow_Changed;
        Closed += JanelaPrincipal_Closed;
        grdRaiz.Loaded += grdRaiz_Loaded;

        _timerStatus = _filaInterface.CreateTimer();
        _timerStatus.Interval = TimeSpan.FromMilliseconds(100);
        _timerStatus.Tick += (_, _) => AtualizarStatus();

        _gravadorTela.Concluido += caminho => _filaInterface.TryEnqueue(() => AoConcluirGravacao(caminho));
        _gravadorTela.Falhou += erro => _filaInterface.TryEnqueue(() => AoFalharGravacao(erro));
        _gravadorAudio.Concluido += caminho => _filaInterface.TryEnqueue(() => AoConcluirGravacao(caminho));
        _gravadorAudio.Falhou += erro => _filaInterface.TryEnqueue(() => AoFalharGravacao(erro));

        ToolTipService.SetToolTip(btnGravar, Textos.Obter("DicaGravar"));
        ToolTipService.SetToolTip(btnPausar, Textos.Obter("DicaPausar"));
        ToolTipService.SetToolTip(btnParar, Textos.Obter("DicaParar"));

        _config = Configuracoes.Carregar();
        CarregarConfiguracoesTela();
        CarregarConfiguracoesAudio();
        sbrModo.SelectedItem = _config.AbaAtiva == 1 ? sbiAudio : sbiTela;
        AtualizarEstado();
    }

    private bool ModoAudio => sbrModo.SelectedItem == sbiAudio;

    private void grdRaiz_Loaded(object sender, RoutedEventArgs e)
    {
        var escala = grdRaiz.XamlRoot.RasterizationScale;
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)(620 * escala);
            presenter.PreferredMinimumHeight = (int)(520 * escala);
        }
        AppWindow.Resize(new SizeInt32((int)(760 * escala), (int)(820 * escala)));
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        AppWindow.Move(new PointInt32(area.X + (area.Width - AppWindow.Size.Width) / 2,
                                      area.Y + Math.Max(0, (area.Height - AppWindow.Size.Height) / 2)));

        RegistrarAtalhos();
        CriarMoldura();
    }

    private void sbrModo_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        stkTela.Visibility = ModoAudio ? Visibility.Collapsed : Visibility.Visible;
        stkAudio.Visibility = ModoAudio ? Visibility.Visible : Visibility.Collapsed;
        AtualizarMoldura();
    }

    private void btnGravar_Click(object sender, RoutedEventArgs e) => IniciarGravacao();

    private void btnPausar_Click(object sender, RoutedEventArgs e) => AlternarPausa();

    private void btnParar_Click(object sender, RoutedEventArgs e) => PararGravacao();

    private void IniciarGravacao()
    {
        if (_estado != EstadoGravacao.Parado) return;
        ifbAviso.IsOpen = false;
        try
        {
            if (ModoAudio) IniciarGravacaoAudio();
            else IniciarGravacaoTela();
        }
        catch (Exception ex)
        {
            Log.Gravar(ex);
            _moldura?.DefinirGravando(false);
            ExcluirDaCaptura(false);
            MostrarErro(Textos.Formatar("ErroIniciar", ex.Message));
            return;
        }

        _gravandoTela = !ModoAudio;
        _estado = EstadoGravacao.Gravando;
        _cronometro.Restart();
        _timerStatus.Start();
        AtualizarEstado();

        if (_gravandoTela && tgsMinimizar.IsOn && AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.Minimize();
            _minimizadaPelaGravacao = true;
        }
    }

    private void AlternarPausa()
    {
        if (_estado == EstadoGravacao.Gravando)
        {
            if (_gravandoTela) _gravadorTela.Pausar(); else _gravadorAudio.Pausar();
            _cronometro.Stop();
            _estado = EstadoGravacao.Pausado;
        }
        else if (_estado == EstadoGravacao.Pausado)
        {
            if (_gravandoTela) _gravadorTela.Retomar(); else _gravadorAudio.Retomar();
            _cronometro.Start();
            _estado = EstadoGravacao.Gravando;
        }
        AtualizarEstado();
    }

    private void PararGravacao()
    {
        if (_estado is not (EstadoGravacao.Gravando or EstadoGravacao.Pausado)) return;
        _estado = EstadoGravacao.Finalizando;
        _cronometro.Stop();
        _semProgresso.Restart();
        AtualizarEstado();
        if (_gravandoTela) _gravadorTela.Parar(); else _gravadorAudio.Parar();
    }

    private void AoConcluirGravacao(string caminho)
    {
        EncerrarGravacao();
        _ultimoArquivo = caminho;
        MostrarAviso(Textos.Obter("GravacaoSalvaTitulo"), caminho, InfoBarSeverity.Success, mostrarAcoes: true);
        if (_fecharAoConcluir) Close();
    }

    private void AoFalharGravacao(string erro)
    {
        EncerrarGravacao();
        MostrarErro(Textos.Formatar("ErroGravacao", erro));
        if (_fecharAoConcluir) Close();
    }

    private void EncerrarGravacao()
    {
        if (_gravandoTela)
        {
            _gravadorTela.Liberar();
            _moldura?.DefinirGravando(false);
            ExcluirDaCaptura(false);
        }
        _estado = EstadoGravacao.Parado;
        _caminhoAtual = null;
        _timerStatus.Stop();
        pgbNivel.Value = 0;
        AtualizarEstado();
        if (_minimizadaPelaGravacao && AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.Restore();
            Activate();
        }
        _minimizadaPelaGravacao = false;
        AtualizarMoldura(); // se a janela continuou minimizada, a moldura verde não volta
    }

    private void AtualizarEstado()
    {
        var parado = _estado == EstadoGravacao.Parado;
        var ativo = _estado is EstadoGravacao.Gravando or EstadoGravacao.Pausado;

        ctlConfiguracoes.IsEnabled = parado;
        sbrModo.IsEnabled = parado;
        btnGravar.IsEnabled = parado;
        btnPausar.IsEnabled = ativo;
        btnParar.IsEnabled = ativo;

        var pausado = _estado == EstadoGravacao.Pausado;
        fntPausar.Glyph = pausado ? Glifos.Continuar : Glifos.Pausar;
        txbPausar.Text = Textos.Obter(pausado ? "Continuar" : "Pausar");

        fntIndicador.Visibility = _estado == EstadoGravacao.Gravando ? Visibility.Visible : Visibility.Collapsed;
        pgbNivel.Visibility = ativo && !_gravandoTela ? Visibility.Visible : Visibility.Collapsed;
        txbEstado.Text = _estado switch
        {
            EstadoGravacao.Gravando => Textos.Obter("EstadoGravando"),
            EstadoGravacao.Pausado => Textos.Obter("EstadoPausado"),
            EstadoGravacao.Finalizando => Textos.Obter("EstadoFinalizando"),
            _ => string.Empty,
        };
        if (parado) txbTamanho.Text = string.Empty;
        AtualizarStatus();
    }

    private void AtualizarStatus()
    {
        txbTempo.Text = _cronometro.Elapsed.ToString(@"hh\:mm\:ss", System.Globalization.CultureInfo.InvariantCulture);
        if (_estado == EstadoGravacao.Parado) return;

        if (!_gravandoTela)
            pgbNivel.Value = Math.Sqrt(_gravadorAudio.LerPicoEZerar()) * 100; // raiz: o medidor fica mais legível em volume baixo

        if (_caminhoAtual is not null)
        {
            try
            {
                var info = new FileInfo(_caminhoAtual);
                if (info.Exists)
                {
                    txbTamanho.Text = FormatarTamanho(info.Length);
                    if (info.Length != _tamanhoAtual) _semProgresso.Restart();
                    _tamanhoAtual = info.Length;
                }
            }
            catch (IOException)
            {
            }
        }

        // A biblioteca espera o codificador sem limite de tempo: sem isto o app ficaria preso em "Salvando…" e sem poder fechar.
        if (_gravandoTela && _estado == EstadoGravacao.Finalizando && _semProgresso.Elapsed > LimiteFinalizacao)
        {
            Log.Gravar(new TimeoutException($"A ScreenRecorderLib não finalizou {_caminhoAtual} ({_tamanhoAtual} bytes)."));
            _gravadorTela.Abandonar();
            AoFalharGravacao(Textos.Obter("ErroFinalizacaoTravada"));
        }
    }

    private static string FormatarTamanho(long bytes) => bytes switch
    {
        >= 1L << 30 => $"{bytes / (double)(1L << 30):N2} GB",
        >= 1L << 20 => $"{bytes / (double)(1L << 20):N1} MB",
        _ => $"{bytes / 1024.0:N0} KB",
    };

    private static string NovoNomeArquivo(string pasta, string extensao) =>
        Path.Combine(pasta, Textos.Formatar("NomeArquivo", DateTime.Now) + extensao);

    private void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_fechamentoConfirmado || _estado == EstadoGravacao.Parado) return;
        args.Cancel = true;
        if (_estado == EstadoGravacao.Finalizando)
        {
            _fecharAoConcluir = true;
            return;
        }
        Disparar(ConfirmarFechamentoAsync());
    }

    private async Task ConfirmarFechamentoAsync()
    {
        if (!await PerguntarSimNaoAsync(Textos.Obter("FecharGravandoTitulo"), Textos.Obter("FecharGravandoMensagem")))
            return;
        _fechamentoConfirmado = true;
        _fecharAoConcluir = true;
        PararGravacao();
    }

    private void JanelaPrincipal_Closed(object sender, WindowEventArgs args)
    {
        _timerStatus.Stop();
        LiberarAtalhos();
        SalvarConfiguracoesTela();
        SalvarConfiguracoesAudio();
        _config.AbaAtiva = ModoAudio ? 1 : 0;
        _config.Salvar();
        _moldura?.Fechar();
        _gravadorTela.Dispose();
        _gravadorAudio.Dispose();
    }

    // Ponto único de "dispara e esquece". A exceção é tratada aqui: relançada pelo async void, ela volta
    // pela DispatcherQueue sem passar pelo Application.UnhandledException e o WinUI encerra o processo.
    private async void Disparar(Task tarefa)
    {
        try
        {
            await tarefa;
        }
        catch (Exception ex)
        {
            Log.Gravar(ex);
            MostrarErro(ex.Message);
        }
    }
}
