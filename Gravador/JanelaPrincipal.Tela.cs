using Gravador.Servicos;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NAudio.CoreAudioApi;

namespace Gravador;

public sealed partial class JanelaPrincipal
{
    private AreaGravacao? _area;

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

        _area = _config.AreaMonitor is null
            ? null
            : new AreaGravacao(_config.AreaMonitor, _config.AreaX, _config.AreaY, _config.AreaLargura, _config.AreaAltura);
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
        _config.AreaMonitor = _area?.Monitor;
        _config.AreaX = _area?.X ?? 0;
        _config.AreaY = _area?.Y ?? 0;
        _config.AreaLargura = _area?.Largura ?? 0;
        _config.AreaAltura = _area?.Altura ?? 0;
    }

    private void IniciarGravacaoTela()
    {
        // Sem área escolhida (ou se ela não existe mais), grava o monitor principal inteiro.
        var validada = Monitores.Validar(_area)
            ?? throw new InvalidOperationException(Textos.Obter("ErroSemMonitor"));
        _area = validada.Area;
        AtualizarDescricaoArea();

        var opcoes = new OpcoesGravacaoTela(
            validada.Area,
            tgsMicrofone.IsOn,
            IdSelecionado(cbxMicrofone),
            tgsSomComputador.IsOn,
            IdSelecionado(cbxSaidaVideo),
            tgsCursor.IsOn,
            TagSelecionada(cbxFps, 30),
            TagSelecionada(cbxQualidade, 70));

        _caminhoAtual = NovoNomeArquivo(_config.PastaVideos, ".mp4");
        _gravadorTela.Iniciar(opcoes, _caminhoAtual);
    }

    private void btnSelecionarArea_Click(object sender, RoutedEventArgs e) => Disparar(SelecionarAreaAsync());

    private async Task SelecionarAreaAsync()
    {
        var area = await JanelaSelecaoArea.SelecionarAsync();
        Activate();
        if (area is null) return;
        _area = area;
        AtualizarDescricaoArea();
    }

    private void btnTelaInteira_Click(object sender, RoutedEventArgs e)
    {
        if (Monitores.DaJanela(_hwnd) is not { } monitor) return;
        _area = Monitores.TelaInteira(monitor);
        AtualizarDescricaoArea();
    }

    private void AtualizarDescricaoArea()
    {
        var validada = Monitores.Validar(_area);
        if (validada is not { } v)
        {
            scdArea.Description = Textos.Obter("ErroSemMonitor");
            return;
        }

        var nomeMonitor = Textos.Formatar(v.Monitor.Principal ? "MonitorPrincipal" : "MonitorNumero", v.Monitor.Numero);
        var telaInteira = v.Area.X == 0 && v.Area.Y == 0
            && v.Area.Largura == Monitores.Par(v.Monitor.Limites.Width)
            && v.Area.Altura == Monitores.Par(v.Monitor.Limites.Height);
        scdArea.Description = _area is null
            ? Textos.Formatar("AreaPadrao", v.Area.Largura, v.Area.Altura, nomeMonitor)
            : Textos.Formatar(telaInteira ? "AreaTelaInteira" : "AreaDescricao", v.Area.Largura, v.Area.Altura, nomeMonitor);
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
