using System.Runtime.InteropServices;
using Windows.Graphics;

namespace Gravador.Servicos;

// Limites em pixels físicos (a app é PerMonitorV2). NomeDispositivo é o "\\.\DISPLAYn" usado pela ScreenRecorderLib.
public sealed record InfoMonitor(int Numero, string NomeDispositivo, RectInt32 Limites, bool Principal, nint Handle);

public sealed record AreaGravacao(string Monitor, int X, int Y, int Largura, int Altura);

internal static unsafe class Monitores
{
    public static IReadOnlyList<InfoMonitor> Listar()
    {
        var handles = new List<nint>();
        var gc = GCHandle.Alloc(handles);
        try
        {
            NativeMethods.EnumDisplayMonitors(0, 0, &AoEnumerar, GCHandle.ToIntPtr(gc));
        }
        finally
        {
            gc.Free();
        }

        var lista = new List<InfoMonitor>();
        foreach (var handle in handles)
        {
            var info = new NativeMethods.MONITORINFOEX { cbSize = (uint)sizeof(NativeMethods.MONITORINFOEX) };
            if (!NativeMethods.GetMonitorInfo(handle, ref info)) continue;
            var r = info.rcMonitor;
            lista.Add(new InfoMonitor(lista.Count + 1, new string(info.szDevice),
                new RectInt32(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top),
                (info.dwFlags & NativeMethods.MONITORINFOF_PRIMARY) != 0, handle));
        }
        return lista;
    }

    public static InfoMonitor? DaJanela(nint hwnd)
    {
        var handle = NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
        var lista = Listar();
        return lista.FirstOrDefault(m => m.Handle == handle) ?? lista.FirstOrDefault(m => m.Principal);
    }

    public static AreaGravacao TelaInteira(InfoMonitor monitor) =>
        new(monitor.NomeDispositivo, 0, 0, Par(monitor.Limites.Width), Par(monitor.Limites.Height));

    // Garante que a área ainda cabe no monitor (resolução ou monitores podem ter mudado desde que foi salva).
    public static (AreaGravacao Area, InfoMonitor Monitor)? Validar(AreaGravacao? area)
    {
        var lista = Listar();
        if (lista.Count == 0) return null;
        var monitor = area is null ? null : lista.FirstOrDefault(m => m.NomeDispositivo == area.Monitor);
        if (area is null || monitor is null)
        {
            monitor = lista.FirstOrDefault(m => m.Principal) ?? lista[0];
            return (TelaInteira(monitor), monitor);
        }

        var x = Math.Clamp(area.X, 0, monitor.Limites.Width - 2);
        var y = Math.Clamp(area.Y, 0, monitor.Limites.Height - 2);
        var largura = Par(Math.Min(area.Largura, monitor.Limites.Width - x));
        var altura = Par(Math.Min(area.Altura, monitor.Limites.Height - y));
        return (new AreaGravacao(monitor.NomeDispositivo, x, y, largura, altura), monitor);
    }

    // O codificador H.264 exige largura e altura pares.
    public static int Par(int valor) => Math.Max(2, valor & ~1);

    [UnmanagedCallersOnly]
    private static int AoEnumerar(nint hMonitor, nint hdc, NativeMethods.RECT* rect, nint dado)
    {
        if (GCHandle.FromIntPtr(dado).Target is List<nint> handles) handles.Add(hMonitor);
        return 1;
    }
}
