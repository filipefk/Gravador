using Gravador.Servicos;
using Microsoft.UI.Xaml;
using Microsoft.Windows.Globalization;

namespace Gravador;

public partial class App : Application
{
    private JanelaPrincipal? _janela;

    public App()
    {
        // Antes do InitializeComponent: vale também para os textos internos dos controles do WinUI.
        ApplicationLanguages.PrimaryLanguageOverride = "pt-BR";
        UnhandledException += App_UnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Gravar(e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Gravar(e.Exception);
            e.SetObserved();
        };
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _janela = new JanelaPrincipal();
        _janela.Activate();
    }

    private static void App_UnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        Log.Gravar(e.Exception);
        e.Handled = true;
    }
}
