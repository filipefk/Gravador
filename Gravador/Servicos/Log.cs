namespace Gravador.Servicos;

internal static class Log
{
    private static readonly Lock Trava = new();

    public static string PastaDados { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Gravador");

    public static void Gravar(Exception? ex)
    {
        if (ex is null) return;
        try
        {
            lock (Trava)
            {
                Directory.CreateDirectory(PastaDados);
                File.AppendAllText(Path.Combine(PastaDados, "erros.log"),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}{Environment.NewLine}{Environment.NewLine}");
            }
        }
        catch (IOException)
        {
            // O log nunca pode derrubar a app.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
