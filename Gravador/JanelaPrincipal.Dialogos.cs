using System.Diagnostics;
using Gravador.Servicos;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace Gravador;

public sealed partial class JanelaPrincipal
{
    private readonly SemaphoreSlim _filaDialogos = new(1, 1);

    private async Task<ContentDialogResult> MostrarDialogoAsync(ContentDialog dialogo)
    {
        await _filaDialogos.WaitAsync();
        try
        {
            dialogo.XamlRoot = grdRaiz.XamlRoot;
            dialogo.Style ??= (Style)Application.Current.Resources["DefaultContentDialogStyle"];
            dialogo.RequestedTheme = grdRaiz.ActualTheme;
            return await dialogo.ShowAsync();
        }
        finally
        {
            _filaDialogos.Release();
        }
    }

    private async Task<bool> PerguntarSimNaoAsync(string titulo, string mensagem) =>
        await MostrarDialogoAsync(new ContentDialog
        {
            Title = titulo,
            Content = new TextBlock { Text = mensagem, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = Textos.Obter("Sim"),
            CloseButtonText = Textos.Obter("Nao"),
            DefaultButton = ContentDialogButton.Close,
        }) == ContentDialogResult.Primary;

    private void MostrarAviso(string titulo, string mensagem, InfoBarSeverity severidade, bool mostrarAcoes = false)
    {
        // Fechar antes de reabrir: senão a InfoBar não reaparece se a mensagem anterior ainda estiver visível.
        ifbAviso.IsOpen = false;
        ifbAviso.Title = titulo;
        ifbAviso.Message = mensagem;
        ifbAviso.Severity = severidade;
        btnAbrirPastaResultado.Visibility = mostrarAcoes ? Visibility.Visible : Visibility.Collapsed;
        hlbAbrirArquivo.Visibility = mostrarAcoes ? Visibility.Visible : Visibility.Collapsed;
        ifbAviso.IsOpen = true;
    }

    private void MostrarErro(string mensagem) =>
        MostrarAviso(Textos.Obter("ErroTitulo"), mensagem, InfoBarSeverity.Error);

    private async Task TrocarPastaAsync(string pastaAtual, Action<string> aoEscolher)
    {
        var seletor = new FolderPicker(AppWindow.Id);
        if (Directory.Exists(pastaAtual)) seletor.SuggestedFolder = pastaAtual;
        var resultado = await seletor.PickSingleFolderAsync();
        if (resultado is not null) aoEscolher(resultado.Path);
    }

    private void AbrirPasta(string pasta)
    {
        try
        {
            Directory.CreateDirectory(pasta);
            Process.Start(new ProcessStartInfo(pasta) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Log.Gravar(ex);
            MostrarErro(ex.Message);
        }
    }

    private void btnAbrirPastaResultado_Click(object sender, RoutedEventArgs e)
    {
        if (_ultimoArquivo is null) return;
        if (!File.Exists(_ultimoArquivo))
        {
            AbrirPasta(Path.GetDirectoryName(_ultimoArquivo)!);
            return;
        }
        // Abre o Explorer já com o arquivo selecionado.
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{_ultimoArquivo}\"") { UseShellExecute = true });
    }

    private void hlbAbrirArquivo_Click(object sender, RoutedEventArgs e)
    {
        if (_ultimoArquivo is null || !File.Exists(_ultimoArquivo)) return;
        try
        {
            Process.Start(new ProcessStartInfo(_ultimoArquivo) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            Log.Gravar(ex);
            MostrarErro(ex.Message);
        }
    }
}
