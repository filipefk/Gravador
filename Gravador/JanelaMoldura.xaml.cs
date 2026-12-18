using Gravador.Controles;
using Gravador.Servicos;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace Gravador;

// Moldura flutuante que marca a área de gravação: verde e arrastável com a gravação parada, vermelha e fixa
// durante a gravação. A janela tem exatamente o tamanho da área; o miolo é recortado pela região (SetWindowRgn),
// então ali o clique chega ao programa de trás. Durante a gravação, WDA_EXCLUDEFROMCAPTURE a deixa fora do vídeo.
public sealed partial class JanelaMoldura : Window
{
    // Em DIP, iguais aos tamanhos do XAML.
    private const double Borda = 4;
    private const double Alca = 10;
    private const double LarguraCentro = 110;
    private const double AlturaCentro = 66;

    private readonly nint _hwnd;
    private readonly SolidColorBrush _verde = new(ColorHelper.FromArgb(255, 0x8B, 0xD4, 0x5A));
    private readonly SolidColorBrush _vermelho = new(ColorHelper.FromArgb(255, 0xE8, 0x11, 0x23));
    private readonly AlcaMoldura[] _alcas;

    private RectInt32 _retangulo;
    private bool _gravando;
    private bool _exibida;
    private bool _fechando;
    private BordasMoldura _arrasto;
    private NativeMethods.POINT _inicioCursor;
    private RectInt32 _inicioRetangulo;

    public event Action<AreaGravacao>? AreaAlterada;

    public JanelaMoldura(AreaGravacao area)
    {
        InitializeComponent();
        _hwnd = Win32Interop.GetWindowFromWindowId(AppWindow.Id);

        AppWindow.IsShownInSwitchers = false;
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(false, false);
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.IsAlwaysOnTop = true;
        }
        // Alt+F4 com a moldura em foco não a fecha: ela vive e morre com a janela principal.
        AppWindow.Closing += (_, e) => e.Cancel = !_fechando;

        alcMoldura.Bordas = BordasMoldura.Mover;
        pnlCentro.Bordas = BordasMoldura.Mover;
        alcEsquerdaCima.Bordas = BordasMoldura.Esquerda | BordasMoldura.Cima;
        alcCima.Bordas = BordasMoldura.Cima;
        alcDireitaCima.Bordas = BordasMoldura.Direita | BordasMoldura.Cima;
        alcEsquerda.Bordas = BordasMoldura.Esquerda;
        alcDireita.Bordas = BordasMoldura.Direita;
        alcEsquerdaBaixo.Bordas = BordasMoldura.Esquerda | BordasMoldura.Baixo;
        alcBaixo.Bordas = BordasMoldura.Baixo;
        alcDireitaBaixo.Bordas = BordasMoldura.Direita | BordasMoldura.Baixo;
        _alcas = [alcEsquerdaCima, alcCima, alcDireitaCima, alcEsquerda, alcDireita, alcEsquerdaBaixo, alcBaixo, alcDireitaBaixo];
        fntMover.Foreground = _verde;

        grdRaiz.Loaded += (_, _) =>
        {
            // A escala só é conhecida com o conteúdo carregado, e muda se a janela passar para um monitor com outro DPI
            // (o WinUI ainda redimensiona a janela nessa troca: o retângulo é reaplicado).
            grdRaiz.XamlRoot.Changed += (_, _) => Aplicar(forcarRegiao: true);
            Aplicar(forcarRegiao: true);
        };

        _retangulo = area.Retangulo;
        DefinirGravando(false);
        Aplicar(forcarRegiao: false); // posiciona antes de aparecer
    }

    private double Escala => grdRaiz.XamlRoot?.RasterizationScale ?? 1.0;

    public void Posicionar(AreaGravacao area)
    {
        _retangulo = area.Retangulo;
        Aplicar(forcarRegiao: false);
    }

    // Devolve true na primeira exibição: o Activate do WinUI tira o foco de quem estava ativo.
    public bool Mostrar()
    {
        if (_exibida)
        {
            AppWindow.Show(false); // sem tirar o foco da janela principal
            return false;
        }
        Activate();
        _exibida = true;
        Aplicar(forcarRegiao: true);
        return true;
    }

    public void Esconder() => AppWindow.Hide();

    public void ExcluirDaCaptura(bool excluir) =>
        NativeMethods.SetWindowDisplayAffinity(_hwnd, excluir ? NativeMethods.WDA_EXCLUDEFROMCAPTURE : NativeMethods.WDA_NONE);

    public void Fechar()
    {
        _fechando = true;
        Close();
    }

    public void DefinirGravando(bool gravando)
    {
        _gravando = gravando;
        if (gravando) _arrasto = BordasMoldura.Nenhuma;
        brdMoldura.BorderBrush = gravando ? _vermelho : _verde;
        var alcas = gravando ? Visibility.Collapsed : Visibility.Visible;
        foreach (var alca in _alcas) alca.Visibility = alcas;
        AplicarRegiao();
    }

    private void Aplicar(bool forcarRegiao)
    {
        var tamanhoMudou = AppWindow.Size.Width != _retangulo.Width || AppWindow.Size.Height != _retangulo.Height;
        if (tamanhoMudou || AppWindow.Position.X != _retangulo.X || AppWindow.Position.Y != _retangulo.Y)
            AppWindow.MoveAndResize(_retangulo);
        txbTamanho.Text = Textos.Formatar("TamanhoSelecao", _retangulo.Width, _retangulo.Height);
        if (tamanhoMudou || forcarRegiao) AplicarRegiao();
    }

    // Região em pixels físicos: a borda, mais (parado) as alças e o bloco central. O resto da janela não existe.
    private void AplicarRegiao()
    {
        var escala = Escala;
        var largura = _retangulo.Width;
        var altura = _retangulo.Height;
        var borda = Math.Max(1, (int)Math.Round(Borda * escala));

        var regiao = NativeMethods.CreateRectRgn(0, 0, largura, altura);
        Combinar(regiao, borda, borda, largura - borda, altura - borda, NativeMethods.RGN_DIFF);

        var centroCabe = largura >= (LarguraCentro + 2 * Alca) * escala && altura >= (AlturaCentro + 2 * Alca) * escala;
        pnlCentro.Visibility = !_gravando && centroCabe ? Visibility.Visible : Visibility.Collapsed;
        if (!_gravando)
        {
            var alca = (int)Math.Round(Alca * escala);
            int[] xs = [0, (largura - alca) / 2, largura - alca];
            int[] ys = [0, (altura - alca) / 2, altura - alca];
            for (var i = 0; i < 3; i++)
                for (var j = 0; j < 3; j++)
                    if (i != 1 || j != 1)
                        Combinar(regiao, xs[i], ys[j], xs[i] + alca, ys[j] + alca, NativeMethods.RGN_OR);

            if (centroCabe)
            {
                var lc = (int)Math.Round(LarguraCentro * escala);
                var ac = (int)Math.Round(AlturaCentro * escala);
                var x = (largura - lc) / 2;
                var y = (altura - ac) / 2;
                Combinar(regiao, x, y, x + lc, y + ac, NativeMethods.RGN_OR);
            }
        }

        // Aceita, a região passa a ser do sistema; recusada, ainda é nossa.
        if (NativeMethods.SetWindowRgn(_hwnd, regiao, true) == 0) NativeMethods.DeleteObject(regiao);
    }

    private static void Combinar(nint regiao, int esquerda, int topo, int direita, int baixo, int modo)
    {
        var parte = NativeMethods.CreateRectRgn(esquerda, topo, direita, baixo);
        NativeMethods.CombineRgn(regiao, regiao, parte, modo);
        NativeMethods.DeleteObject(parte);
    }

    // O arrasto é feito à mão (posição do cursor na tela, em pixels físicos) em vez do laço nativo de mover/redimensionar:
    // a janela não tem borda redimensionável e o hit test nativo seria do filho do XAML, não desta janela.
    private void Alca_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (_gravando || sender is not AlcaMoldura alca) return;
        if (!e.GetCurrentPoint(alca).Properties.IsLeftButtonPressed) return;
        NativeMethods.GetCursorPos(out _inicioCursor);
        _inicioRetangulo = _retangulo;
        _arrasto = alca.Bordas;
        alca.CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void Alca_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_arrasto == BordasMoldura.Nenhuma) return;
        NativeMethods.GetCursorPos(out var cursor);
        _retangulo = Arrastar(_inicioRetangulo, _arrasto, cursor.X - _inicioCursor.X, cursor.Y - _inicioCursor.Y);
        Aplicar(forcarRegiao: false);
        e.Handled = true;
    }

    private void Alca_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_arrasto == BordasMoldura.Nenhuma || sender is not AlcaMoldura alca) return;
        ConcluirArrasto();
        alca.ReleasePointerCapture(e.Pointer);
        e.Handled = true;
    }

    private void Alca_PointerCaptureLost(object sender, PointerRoutedEventArgs e) => ConcluirArrasto();

    private void ConcluirArrasto()
    {
        if (_arrasto == BordasMoldura.Nenhuma) return;
        _arrasto = BordasMoldura.Nenhuma;
        // Larguras pares e área dentro dos monitores: a moldura "encaixa" no que de fato será gravado.
        if (Monitores.Validar(new AreaGravacao(_retangulo.X, _retangulo.Y, _retangulo.Width, _retangulo.Height)) is not { } area)
            return;
        Posicionar(area);
        AreaAlterada?.Invoke(area);
    }

    private static RectInt32 Arrastar(RectInt32 inicio, BordasMoldura bordas, int dx, int dy)
    {
        if (bordas == BordasMoldura.Mover)
            return new RectInt32(inicio.X + dx, inicio.Y + dy, inicio.Width, inicio.Height);

        var minimo = Monitores.TamanhoMinimo;
        var esquerda = inicio.X;
        var topo = inicio.Y;
        var direita = inicio.X + inicio.Width;
        var baixo = inicio.Y + inicio.Height;
        if (bordas.HasFlag(BordasMoldura.Esquerda)) esquerda = Math.Min(esquerda + dx, direita - minimo);
        if (bordas.HasFlag(BordasMoldura.Direita)) direita = Math.Max(direita + dx, esquerda + minimo);
        if (bordas.HasFlag(BordasMoldura.Cima)) topo = Math.Min(topo + dy, baixo - minimo);
        if (bordas.HasFlag(BordasMoldura.Baixo)) baixo = Math.Max(baixo + dy, topo + minimo);
        return new RectInt32(esquerda, topo, direita - esquerda, baixo - topo);
    }
}
