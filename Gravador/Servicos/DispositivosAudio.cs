using NAudio.CoreAudioApi;

namespace Gravador.Servicos;

// Id vazio = dispositivo padrão do Windows. O Id é o do endpoint (o mesmo usado pela ScreenRecorderLib).
public sealed record DispositivoAudio(string Id, string Nome);

internal static class DispositivosAudio
{
    public static List<DispositivoAudio> Listar(DataFlow fluxo, string nomePadrao)
    {
        var lista = new List<DispositivoAudio> { new(string.Empty, nomePadrao) };
        try
        {
            using var enumerador = new MMDeviceEnumerator();
            foreach (var dispositivo in enumerador.EnumerateAudioEndPoints(fluxo, DeviceState.Active))
            {
                using (dispositivo)
                    lista.Add(new DispositivoAudio(dispositivo.ID, dispositivo.FriendlyName));
            }
        }
        catch (System.Runtime.InteropServices.COMException ex)
        {
            Log.Gravar(ex);
        }
        return lista;
    }
}
