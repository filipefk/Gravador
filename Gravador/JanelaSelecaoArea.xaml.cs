using System.Runtime.InteropServices.WindowsRuntime;
using Gravador.Servicos;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;
using Windows.Graphics;

namespace Gravador;

// Uma janela em tela cheia por monitor, com a foto congelada da tela; o usuário arrasta um retângulo.
public sealed partial class JanelaSelecaoArea : Window
{
    private const int TamanhoMinimo = 8;

    private readonly InfoMonitor _monitor;
    private readonly Action<AreaGravacao?> _aoConcluir;
    private Point? _inicio;
    private bool _fechada;

    private JanelaSelecaoArea(InfoMonitor monitor, FotoTela foto, Action<AreaGravacao?> aoConcluir)
    {
        _monitor = monitor;
        _aoConcluir = aoConcluir;
        InitializeComponent();

        AppWindow.IsShownInSwitchers = false;
        // Posiciona no monitor antes de entrar em tela cheia: o FullScreenPresenter ocupa o monitor onde a janela está.
        AppWindow.Move(new PointInt32(monitor.Limites.X + 40, monitor.Limites.Y + 40));
        AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);

        var imagem = new WriteableBitmap(foto.Largura, foto.Altura);
        using (var fluxo = imagem.PixelBuffer.AsStream())
            fluxo.Write(foto.Pixels);
        imagem.Invalidate();
        imgFundo.Source = imagem;

        pnlRaiz.SizeChanged += (_, e) => rgeTotal.Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height);
        Closed += (_, _) =>
        {
            _fechada = true;
            _aoConcluir(null);
        };
    }

    public static Task<AreaGravacao?> SelecionarAsync()
    {
        var monitores = Monitores.Listar();
        var conclusao = new TaskCompletionSource<AreaGravacao?>();
        if (monitores.Count == 0)
        {
            conclusao.SetResult(null);
            return conclusao.Task;
        }

        // Todas as fotos antes de abrir qualquer janela, senão uma sobreposição sairia na foto de outro monitor.
        var fotos = monitores.Select(m => CapturaTela.Capturar(m.Limites)).ToList();
        var janelas = new List<JanelaSelecaoArea>();

        void Concluir(AreaGravacao? area)
        {
            if (!conclusao.TrySetResult(area)) return;
            foreach (var janela in janelas) janela.Fechar();
        }

        for (var i = 0; i < monitores.Count; i++)
        {
            var janela = new JanelaSelecaoArea(monitores[i], fotos[i], Concluir);
            janelas.Add(janela);
            janela.Activate();
        }
        return conclusao.Task;
    }

    private void Fechar()
    {
        if (_fechada) return;
        _fechada = true;
        Close();
    }

    private void pnlRaiz_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var ponto = e.GetCurrentPoint(pnlRaiz);
        if (!ponto.Properties.IsLeftButtonPressed) return;
        _inicio = ponto.Position;
        pnlRaiz.CapturePointer(e.Pointer);
        brdDica.Visibility = Visibility.Collapsed;
        AtualizarSelecao(new Rect(ponto.Position, ponto.Position));
    }

    private void pnlRaiz_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_inicio is not { } inicio) return;
        AtualizarSelecao(new Rect(inicio, e.GetCurrentPoint(pnlRaiz).Position));
    }

    private void pnlRaiz_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_inicio is not { } inicio) return;
        _inicio = null;
        pnlRaiz.ReleasePointerCapture(e.Pointer);

        var area = ParaPixelsFisicos(new Rect(inicio, e.GetCurrentPoint(pnlRaiz).Position));
        if (area.Largura < TamanhoMinimo || area.Altura < TamanhoMinimo)
        {
            // Clique simples (ou primeiro clique de um duplo clique): não é uma seleção.
            AtualizarSelecao(Rect.Empty);
            brdDica.Visibility = Visibility.Visible;
            return;
        }
        _aoConcluir(area);
    }

    private void pnlRaiz_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        if (_inicio is null) return;
        _inicio = null;
        AtualizarSelecao(Rect.Empty);
        brdDica.Visibility = Visibility.Visible;
    }

    private void pnlRaiz_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) =>
        _aoConcluir(Monitores.TelaInteira(_monitor));

    private void pnlRaiz_RightTapped(object sender, RightTappedRoutedEventArgs e) => _aoConcluir(null);

    private void Cancelar_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        _aoConcluir(null);
    }

    private void TelaInteira_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        _aoConcluir(Monitores.TelaInteira(_monitor));
    }

    private void AtualizarSelecao(Rect selecao)
    {
        rgeSelecao.Rect = selecao.IsEmpty ? default : selecao;
        if (selecao.IsEmpty)
        {
            retSelecao.Visibility = Visibility.Collapsed;
            brdTamanho.Visibility = Visibility.Collapsed;
            return;
        }

        retSelecao.Visibility = Visibility.Visible;
        Canvas.SetLeft(retSelecao, selecao.X);
        Canvas.SetTop(retSelecao, selecao.Y);
        retSelecao.Width = selecao.Width;
        retSelecao.Height = selecao.Height;

        var fisica = ParaPixelsFisicos(selecao);
        txbTamanho.Text = Textos.Formatar("TamanhoSelecao", fisica.Largura, fisica.Altura);
        brdTamanho.Visibility = Visibility.Visible;
        // Rótulo abaixo da seleção; se não couber, dentro dela, no canto inferior.
        var topo = selecao.Bottom + 6;
        if (topo + 28 > pnlRaiz.ActualHeight) topo = selecao.Bottom - 30;
        Canvas.SetLeft(brdTamanho, selecao.X);
        Canvas.SetTop(brdTamanho, Math.Max(0, topo));
    }

    // Posição lógica (DIP) × escala do monitor = pixels físicos relativos ao canto do monitor.
    private AreaGravacao ParaPixelsFisicos(Rect selecao)
    {
        var escala = pnlRaiz.XamlRoot?.RasterizationScale ?? 1.0;
        var largMonitor = _monitor.Limites.Width;
        var altMonitor = _monitor.Limites.Height;
        var x = Math.Clamp((int)Math.Round(selecao.X * escala), 0, largMonitor - 2);
        var y = Math.Clamp((int)Math.Round(selecao.Y * escala), 0, altMonitor - 2);
        var largura = Math.Min((int)Math.Round(selecao.Width * escala), largMonitor - x);
        var altura = Math.Min((int)Math.Round(selecao.Height * escala), altMonitor - y);
        return new AreaGravacao(_monitor.NomeDispositivo, x, y, Monitores.Par(largura), Monitores.Par(altura));
    }
}
