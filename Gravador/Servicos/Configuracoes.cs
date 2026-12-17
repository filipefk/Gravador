using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gravador.Servicos;

public sealed class Configuracoes
{
    public static readonly int[] FpsPermitidos = [15, 24, 30, 60];
    public static readonly int[] QualidadesPermitidas = [50, 70, 90];
    public static readonly int[] BitratesPermitidos = [128, 192, 320];

    public string PastaVideos { get; set; } = PastaPadrao(Environment.SpecialFolder.MyVideos);
    public string PastaAudios { get; set; } = PastaPadrao(Environment.SpecialFolder.MyMusic);

    // Área de gravação: em pixels físicos da área de trabalho virtual (pode cruzar monitores).
    public bool AreaDefinida { get; set; }
    public int AreaX { get; set; }
    public int AreaY { get; set; }
    public int AreaLargura { get; set; }
    public int AreaAltura { get; set; }

    // Formato antigo: área relativa ao canto deste monitor. Só lido, para migrar; nunca gravado.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AreaMonitor { get; set; }

    public bool Microfone { get; set; }
    public string? IdMicrofone { get; set; }
    public bool SomComputador { get; set; } = true;
    public string? IdSaidaVideo { get; set; }
    public bool MostrarCursor { get; set; } = true;
    public int Fps { get; set; } = 30;
    public int Qualidade { get; set; } = 70;
    public bool MinimizarAoGravar { get; set; } = true;

    public string? IdSaidaAudio { get; set; }
    public int BitrateMp3 { get; set; } = 192;

    public int AbaAtiva { get; set; }

    private static string CaminhoArquivo => Path.Combine(Log.PastaDados, "configuracoes.json");

    private static string PastaPadrao(Environment.SpecialFolder pasta) =>
        Path.Combine(Environment.GetFolderPath(pasta), "Gravador");

    public static Configuracoes Carregar()
    {
        Configuracoes config;
        try
        {
            config = File.Exists(CaminhoArquivo)
                ? JsonSerializer.Deserialize(File.ReadAllText(CaminhoArquivo), ContextoJson.Default.Configuracoes) ?? new()
                : new();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            Log.Gravar(ex);
            config = new();
        }
        config.Normalizar();
        return config;
    }

    public void Salvar()
    {
        try
        {
            Directory.CreateDirectory(Log.PastaDados);
            File.WriteAllText(CaminhoArquivo, JsonSerializer.Serialize(this, ContextoJson.Default.Configuracoes));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Gravar(ex);
        }
    }

    private void Normalizar()
    {
        if (string.IsNullOrWhiteSpace(PastaVideos)) PastaVideos = PastaPadrao(Environment.SpecialFolder.MyVideos);
        if (string.IsNullOrWhiteSpace(PastaAudios)) PastaAudios = PastaPadrao(Environment.SpecialFolder.MyMusic);
        if (!FpsPermitidos.Contains(Fps)) Fps = 30;
        if (!QualidadesPermitidas.Contains(Qualidade)) Qualidade = 70;
        if (!BitratesPermitidos.Contains(BitrateMp3)) BitrateMp3 = 192;
        AbaAtiva = Math.Clamp(AbaAtiva, 0, 1);
        MigrarAreaAntiga();
        if (AreaLargura < 2 || AreaAltura < 2) AreaDefinida = false;
    }

    private void MigrarAreaAntiga()
    {
        if (AreaMonitor is null) return;
        var monitor = Monitores.Listar().FirstOrDefault(m => m.NomeDispositivo == AreaMonitor);
        AreaDefinida = monitor is not null;
        if (monitor is not null)
        {
            AreaX += monitor.Limites.X;
            AreaY += monitor.Limites.Y;
        }
        AreaMonitor = null;
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(Configuracoes))]
internal sealed partial class ContextoJson : JsonSerializerContext;
