using System.Globalization;
using Microsoft.Windows.ApplicationModel.Resources;

namespace Gravador;

internal static class Textos
{
    private static readonly ResourceLoader Carregador = new();

    public static string Obter(string chave) => Carregador.GetString(chave);

    public static string Formatar(string chave, params object[] argumentos) =>
        string.Format(CultureInfo.CurrentCulture, Obter(chave), argumentos);
}
