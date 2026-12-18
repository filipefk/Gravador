using Gravador.Servicos;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Windows.ApplicationModel.DataTransfer;

namespace Gravador;

public sealed partial class JanelaPrincipal
{
    private const string UrlCodigoFonte = "https://github.com/filipefk/Gravador";

    private void btnSobre_Click(object sender, RoutedEventArgs e) => Disparar(MostrarSobreAsync());

    private async Task MostrarSobreAsync()
    {
        var assembly = typeof(App).Assembly;
        var produto = Textos.Obter("TituloApp");
        var copyright = assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright;

        var informacoes = new (string Rotulo, string Valor)[]
        {
            (Textos.Obter("SobreVersao"), VersaoAplicativo(assembly)),
            (Textos.Obter("SobreArquitetura"), RuntimeInformation.ProcessArchitecture.ToString()),
            (".NET", RuntimeInformation.FrameworkDescription),
            ("Windows App SDK", VersaoWindowsAppSdk()),
            ("Windows", Environment.OSVersion.Version.ToString()),
            (Textos.Obter("SobreFormatos"), Textos.Obter("SobreFormatosValor")),
            (Textos.Obter("SobreInstaladoEm"), Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)),
            (Textos.Obter("SobreDados"), Log.PastaDados),
            (Textos.Obter("SobreCodigoFonte"), UrlCodigoFonte)
        };

        var conteudo = new StackPanel { Spacing = 16 };

        var cabecalho = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        cabecalho.Children.Add(new Image
        {
            Width = 48,
            Height = 48,
            VerticalAlignment = VerticalAlignment.Center,
            Source = new BitmapImage(new Uri("ms-appx:///Assets/Gravador.ico"))
        });
        cabecalho.Children.Add(new TextBlock
        {
            Text = produto,
            VerticalAlignment = VerticalAlignment.Center,
            Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"]
        });
        conteudo.Children.Add(cabecalho);

        conteudo.Children.Add(new TextBlock
        {
            Text = Textos.Obter("SobreDescricao"),
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true
        });

        var slogan = CriarTextoSecundario();
        slogan.Text = Textos.Obter("SobreSlogan");
        slogan.TextWrapping = TextWrapping.Wrap;
        slogan.FontStyle = Windows.UI.Text.FontStyle.Italic;
        conteudo.Children.Add(slogan);

        var grade = new Grid { ColumnSpacing = 16, RowSpacing = 4 };
        grade.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grade.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var i = 0; i < informacoes.Length; i++)
        {
            grade.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var rotulo = CriarTextoSecundario();
            rotulo.Text = informacoes[i].Rotulo;
            Grid.SetRow(rotulo, i);
            grade.Children.Add(rotulo);

            var valor = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                IsTextSelectionEnabled = true
            };
            if (informacoes[i].Valor == UrlCodigoFonte)
            {
                var link = new Hyperlink { NavigateUri = new Uri(UrlCodigoFonte) };
                link.Inlines.Add(new Run { Text = UrlCodigoFonte });
                valor.Inlines.Add(link);
            }
            else
            {
                valor.Text = informacoes[i].Valor;
            }
            Grid.SetRow(valor, i);
            Grid.SetColumn(valor, 1);
            grade.Children.Add(valor);
        }
        conteudo.Children.Add(grade);

        if (!string.IsNullOrEmpty(copyright))
        {
            var textoCopyright = CriarTextoSecundario();
            textoCopyright.Text = copyright;
            textoCopyright.Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"];
            conteudo.Children.Add(textoCopyright);
        }

        var texto = new StringBuilder();
        texto.AppendLine(produto);
        foreach (var (rotulo, valor) in informacoes)
            texto.AppendLine(CultureInfo.CurrentCulture, $"{rotulo}: {valor}");

        var dialogo = new ContentDialog
        {
            Title = Textos.Obter("Sobre"),
            Content = new ScrollViewer { Content = conteudo },
            PrimaryButtonText = Textos.Obter("SobreCopiarInformacoes"),
            CloseButtonText = Textos.Obter("Ok"),
            DefaultButton = ContentDialogButton.Close
        };
        // Copiar não fecha o diálogo; o próprio botão indica o resultado
        // (outro diálogo aqui travaria, pois a fila de diálogos está ocupada).
        dialogo.PrimaryButtonClick += (s, args) =>
        {
            args.Cancel = true;
            s.PrimaryButtonText = Textos.Obter(CopiarInformacoes(texto.ToString()) ? "SobreCopiado" : "SobreNaoFoiPossivelCopiar");
        };
        await MostrarDialogoAsync(dialogo);
    }

    // Application.Current.Resources[...] devolve o pincel do tema do aplicativo, fixo;
    // o {ThemeResource} é resolvido pelo tema efetivo do elemento (RequestedTheme do diálogo).
    private static TextBlock CriarTextoSecundario() => (TextBlock)XamlReader.Load(
        "<TextBlock xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" "
        + "Foreground=\"{ThemeResource TextFillColorSecondaryBrush}\"/>");

    private static string VersaoAplicativo(Assembly assembly)
    {
        var versao = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString()
            ?? Textos.Obter("SobreDesconhecida");
        // O SDK pode acrescentar "+<hash do commit>" à versão informativa.
        var sufixo = versao.IndexOf('+', StringComparison.Ordinal);
        return sufixo >= 0 ? versao[..sufixo] : versao;
    }

    // Constantes geradas pelo pacote NuGet (WindowsAppSdkIncludeVersionInfo): como o Windows App SDK
    // vai junto do programa (self-contained), é a versão em uso.
    private static string VersaoWindowsAppSdk() =>
        $"{Microsoft.WindowsAppSDK.Release.Major}.{Microsoft.WindowsAppSDK.Release.Minor}.{Microsoft.WindowsAppSDK.Release.Patch}"
        + Microsoft.WindowsAppSDK.Release.FormattedVersionTag;

    private static bool CopiarInformacoes(string texto)
    {
        try
        {
            var pacote = new DataPackage();
            pacote.SetText(texto);
            Clipboard.SetContent(pacote);
            Clipboard.Flush();
            return true;
        }
        catch (Exception ex)
        {
            Log.Gravar(ex);
            return false;
        }
    }
}
