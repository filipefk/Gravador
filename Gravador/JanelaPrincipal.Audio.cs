using Microsoft.UI.Xaml;
using NAudio.CoreAudioApi;

namespace Gravador;

public sealed partial class JanelaPrincipal
{
    private void CarregarConfiguracoesAudio()
    {
        PreencherDispositivos(cbxSaidaAudio, DataFlow.Render, _config.IdSaidaAudio);
        SelecionarPorTag(cbxBitrate, _config.BitrateMp3);
        scdPastaAudios.Description = _config.PastaAudios;
    }

    private void SalvarConfiguracoesAudio()
    {
        _config.IdSaidaAudio = IdSelecionado(cbxSaidaAudio);
        _config.BitrateMp3 = TagSelecionada(cbxBitrate, 192);
    }

    private void IniciarGravacaoAudio()
    {
        _caminhoAtual = NovoNomeArquivo(_config.PastaAudios, ".mp3");
        _gravadorAudio.Iniciar(IdSelecionado(cbxSaidaAudio), TagSelecionada(cbxBitrate, 192), _caminhoAtual);
    }

    private void btnTrocarPastaAudios_Click(object sender, RoutedEventArgs e) =>
        Disparar(TrocarPastaAsync(_config.PastaAudios, pasta =>
        {
            _config.PastaAudios = pasta;
            scdPastaAudios.Description = pasta;
        }));

    private void btnAbrirPastaAudios_Click(object sender, RoutedEventArgs e) => AbrirPasta(_config.PastaAudios);
}
