using Gravador.Servicos;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NAudio.CoreAudioApi;

namespace Gravador;

public sealed partial class JanelaPrincipal
{
    private AreaGravacao? _area;
    private JanelaMoldura? _moldura;
    private bool _minimizada;

    private void CarregarConfiguracoesTela()
    {
        PreencherDispositivos(cbxMicrofone, DataFlow.Capture, _config.IdMicrofone);
        PreencherDispositivos(cbxSaidaVideo, DataFlow.Render, _config.IdSaidaVideo);
        tgsMicrofone.IsOn = _config.Microfone;
        tgsSomComputador.IsOn = _config.SomComputador;
        tgsCursor.IsOn = _config.MostrarCursor;
        tgsMinimizar.IsOn = _config.MinimizarAoGravar;
        SelecionarPorTag(cbxFps, _config.Fps);
        SelecionarPorTag(cbxQualidade, _config.Qualidade);
        cbxMicrofone.IsEnabled = tgsMicrofone.IsOn;
        cbxSaidaVideo.IsEnabled = tgsSomComputador.IsOn;

        _area = Monitores.Validar(_config.AreaDefinida
            ? new AreaGravacao(_config.AreaX, _config.AreaY, _config.AreaLargura, _config.AreaAltura)
            : null);
        AtualizarDescricaoArea();
        scdPastaVideos.Description = _config.PastaVideos;
    }

    private void SalvarConfiguracoesTela()
    {
        _config.Microfone = tgsMicrofone.IsOn;
        _config.IdMicrofone = IdSelecionado(cbxMicrofone);
        _config.SomComputador = tgsSomComputador.IsOn;
        _config.IdSaidaVideo = IdSelecionado(cbxSaidaVideo);
        _config.MostrarCursor = tgsCursor.IsOn;
        _config.MinimizarAoGravar = tgsMinimizar.IsOn;
        _config.Fps = TagSelecionada(cbxFps, 30);
        _config.Qualidade = TagSelecionada(cbxQualidade, 70);
        _config.AreaDefinida = _area is not null;
        _config.AreaX = _area?.X ?? 0;
        _config.AreaY = _area?.Y ?? 0;
        _config.AreaLargura = _area?.Largura ?? 0;
        _config.AreaAltura = _area?.Altura ?? 0;
    }

    // A moldura aparece só na aba Tela, e só depois que a janela principal carregou (ela precisa da área validada).
    private void CriarMoldura()
    {
        if (_area is null) return;
        _moldura = new JanelaMoldura(_area);
        _moldura.AreaAlterada += area =>
        {
            _area = area;
            AtualizarDescricaoArea();
        };
        AtualizarMoldura();
    }

    private void AtualizarMoldura()
    {
        if (_moldura is null) return;
        // Com a janela minimizada a moldura some, exceto gravando: aí ela é o aviso (vermelho) do que está sendo gravado.
        if (ModoAudio || (_minimizada && _estado == EstadoGravacao.Parado))
        {
            _moldura.Esconder();
            return;
        }
        if (_moldura.Mostrar()) Activate(); // a primeira exibição ativa a moldura: o foco volta para a janela principal
    }

    private void AppWindow_Changed(AppWindow sender, AppWindowChangedEventArgs args)
    {
        var minimizada = sender.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized };
        if (minimizada == _minimizada) return; // o Changed também dispara ao mover e redimensionar
        _minimizada = minimizada;
        AtualizarMoldura();
    }

    private void IniciarGravacaoTela()
    {
        var area = Monitores.Validar(_area)
            ?? throw new InvalidOperationException(Textos.Obter("ErroSemMonitor"));
        DefinirArea(area);

        var opcoes = new OpcoesGravacaoTela(
            area,
            tgsMicrofone.IsOn,
            IdSelecionado(cbxMicrofone),
            tgsSomComputador.IsOn,
            IdSelecionado(cbxSaidaVideo),
            tgsCursor.IsOn,
            TagSelecionada(cbxFps, 30),
            TagSelecionada(cbxQualidade, 70));

        _caminhoAtual = NovoNomeArquivo(_config.PastaVideos, ".mp4");
        ExcluirDaCaptura(true);
        _gravadorTela.Iniciar(opcoes, _caminhoAtual);
        _moldura?.DefinirGravando(true);
    }

    // A janela e a moldura ficam fora só da gravação de tela: parado, um print (Win+Shift+S etc.) as mostra.
    private void ExcluirDaCaptura(bool excluir)
    {
        NativeMethods.SetWindowDisplayAffinity(_hwnd, excluir ? NativeMethods.WDA_EXCLUDEFROMCAPTURE : NativeMethods.WDA_NONE);
        _moldura?.ExcluirDaCaptura(excluir);
    }

    private void btnTelaInteira_Click(object sender, RoutedEventArgs e)
    {
        var monitor = (_area is null ? null : Monitores.DaArea(_area)) ?? Monitores.DaJanela(_hwnd);
        if (monitor is not null) DefinirArea(Monitores.TelaInteira(monitor));
    }

    private void btnTodasTelas_Click(object sender, RoutedEventArgs e)
    {
        if (Monitores.TodasAsTelas() is { } area) DefinirArea(area);
    }

    private void DefinirArea(AreaGravacao area)
    {
        _area = area;
        _moldura?.Posicionar(area);
        AtualizarDescricaoArea();
    }

    private void AtualizarDescricaoArea()
    {
        if (Monitores.Validar(_area) is not { } area)
        {
            scdArea.Description = Textos.Obter("ErroSemMonitor");
            return;
        }

        var monitores = Monitores.Listar();
        var inteira = monitores.FirstOrDefault(m => Monitores.TelaInteira(m) == area);
        if (inteira is not null)
        {
            var nome = Textos.Formatar(inteira.Principal ? "MonitorPrincipal" : "MonitorNumero", inteira.Numero);
            scdArea.Description = Textos.Formatar("AreaTelaInteira", area.Largura, area.Altura, nome);
        }
        else if (monitores.Count > 1 && Monitores.TodasAsTelas() == area)
            scdArea.Description = Textos.Formatar("AreaTodasTelas", area.Largura, area.Altura, monitores.Count);
        else
            scdArea.Description = Textos.Formatar("AreaDescricao", area.Largura, area.Altura);
    }

    private void tgsMicrofone_Toggled(object sender, RoutedEventArgs e) => cbxMicrofone.IsEnabled = tgsMicrofone.IsOn;

    private void tgsSomComputador_Toggled(object sender, RoutedEventArgs e) => cbxSaidaVideo.IsEnabled = tgsSomComputador.IsOn;

    private void btnTrocarPastaVideos_Click(object sender, RoutedEventArgs e) =>
        Disparar(TrocarPastaAsync(_config.PastaVideos, pasta =>
        {
            _config.PastaVideos = pasta;
            scdPastaVideos.Description = pasta;
        }));

    private void btnAbrirPastaVideos_Click(object sender, RoutedEventArgs e) => AbrirPasta(_config.PastaVideos);

    private static void PreencherDispositivos(ComboBox combo, DataFlow fluxo, string? idSalvo)
    {
        var lista = DispositivosAudio.Listar(fluxo, Textos.Obter("DispositivoPadrao"));
        combo.ItemsSource = lista;
        combo.SelectedItem = lista.FirstOrDefault(d => d.Id == (idSalvo ?? string.Empty)) ?? lista[0];
    }

    private static string? IdSelecionado(ComboBox combo) =>
        combo.SelectedItem is DispositivoAudio { Id.Length: > 0 } dispositivo ? dispositivo.Id : null;

    private static void SelecionarPorTag(ComboBox combo, int valor) =>
        combo.SelectedItem = combo.Items.OfType<ComboBoxItem>().FirstOrDefault(i => i.Tag as string == valor.ToString(System.Globalization.CultureInfo.InvariantCulture))
            ?? combo.Items.OfType<ComboBoxItem>().FirstOrDefault();

    private static int TagSelecionada(ComboBox combo, int padrao) =>
        combo.SelectedItem is ComboBoxItem { Tag: string tag } && int.TryParse(tag, System.Globalization.CultureInfo.InvariantCulture, out var valor)
            ? valor
            : padrao;
}
