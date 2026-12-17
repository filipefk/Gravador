using System.Runtime.InteropServices;
using Windows.Graphics;

namespace Gravador.Servicos;

// Limites em pixels físicos (a app é PerMonitorV2). NomeDispositivo é o "\\.\DISPLAYn" usado pela ScreenRecorderLib.
public sealed record InfoMonitor(int Numero, string NomeDispositivo, RectInt32 Limites, bool Principal, nint Handle);

// Em pixels físicos da área de trabalho virtual (todos os monitores): pode cruzar mais de um monitor.
public sealed record AreaGravacao(int X, int Y, int Largura, int Altura)
{
    public RectInt32 Retangulo => new(X, Y, Largura, Altura);
}

// Pedaço de um monitor dentro da área: Recorte é relativo ao canto do monitor, Posicao é relativa ao canto da área.
public sealed record RecorteMonitor(InfoMonitor Monitor, RectInt32 Recorte, PointInt32 Posicao);

internal static unsafe class Monitores
{
    public const int TamanhoMinimo = 64;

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

    // O monitor que contém a maior parte da área (nulo se ela não toca nenhum).
    public static InfoMonitor? DaArea(AreaGravacao area) =>
        Listar()
            .Select(m => (Monitor: m, Intersecao: Intersecao(m.Limites, area.Retangulo)))
            .Where(x => x.Intersecao is not null)
            .OrderByDescending(x => (long)x.Intersecao!.Value.Width * x.Intersecao.Value.Height)
            .Select(x => x.Monitor)
            .FirstOrDefault();

    public static AreaGravacao TelaInteira(InfoMonitor monitor) =>
        new(monitor.Limites.X, monitor.Limites.Y, Par(monitor.Limites.Width), Par(monitor.Limites.Height));

    public static AreaGravacao? TodasAsTelas()
    {
        var lista = Listar();
        if (lista.Count == 0) return null;
        var uniao = Uniao(lista);
        return new AreaGravacao(uniao.X, uniao.Y, Par(uniao.Width), Par(uniao.Height));
    }

    // Garante que a área ainda toca algum monitor e cabe na área de trabalho virtual
    // (resolução ou monitores podem ter mudado desde que foi salva). Sem área, usa o centro do monitor principal.
    public static AreaGravacao? Validar(AreaGravacao? area)
    {
        var lista = Listar();
        if (lista.Count == 0) return null;
        if (area is null || !lista.Any(m => Intersecao(m.Limites, area.Retangulo) is not null))
            return AreaPadrao(lista.FirstOrDefault(m => m.Principal) ?? lista[0]);

        var uniao = Uniao(lista);
        var largura = Math.Clamp(area.Largura, TamanhoMinimo, uniao.Width);
        var altura = Math.Clamp(area.Altura, TamanhoMinimo, uniao.Height);
        var x = Math.Clamp(area.X, uniao.X, uniao.X + uniao.Width - largura);
        var y = Math.Clamp(area.Y, uniao.Y, uniao.Y + uniao.Height - altura);
        return new AreaGravacao(x, y, Par(largura), Par(altura));
    }

    public static IReadOnlyList<RecorteMonitor> Recortes(AreaGravacao area)
    {
        var recortes = new List<RecorteMonitor>();
        foreach (var monitor in Listar())
        {
            if (Intersecao(monitor.Limites, area.Retangulo) is not { } i) continue;
            recortes.Add(new RecorteMonitor(monitor,
                new RectInt32(i.X - monitor.Limites.X, i.Y - monitor.Limites.Y, i.Width, i.Height),
                new PointInt32(i.X - area.X, i.Y - area.Y)));
        }
        return recortes;
    }

    // O codificador H.264 exige largura e altura pares.
    public static int Par(int valor) => Math.Max(2, valor & ~1);

    private static AreaGravacao AreaPadrao(InfoMonitor monitor)
    {
        var l = monitor.Limites;
        return new AreaGravacao(l.X + l.Width / 4, l.Y + l.Height / 4, Par(l.Width / 2), Par(l.Height / 2));
    }

    private static RectInt32 Uniao(IReadOnlyList<InfoMonitor> lista)
    {
        var esquerda = lista.Min(m => m.Limites.X);
        var topo = lista.Min(m => m.Limites.Y);
        var direita = lista.Max(m => m.Limites.X + m.Limites.Width);
        var baixo = lista.Max(m => m.Limites.Y + m.Limites.Height);
        return new RectInt32(esquerda, topo, direita - esquerda, baixo - topo);
    }

    private static RectInt32? Intersecao(RectInt32 a, RectInt32 b)
    {
        var esquerda = Math.Max(a.X, b.X);
        var topo = Math.Max(a.Y, b.Y);
        var direita = Math.Min(a.X + a.Width, b.X + b.Width);
        var baixo = Math.Min(a.Y + a.Height, b.Y + b.Height);
        return direita > esquerda && baixo > topo ? new RectInt32(esquerda, topo, direita - esquerda, baixo - topo) : null;
    }

    [UnmanagedCallersOnly]
    private static int AoEnumerar(nint hMonitor, nint hdc, NativeMethods.RECT* rect, nint dado)
    {
        if (GCHandle.FromIntPtr(dado).Target is List<nint> handles) handles.Add(hMonitor);
        return 1;
    }
}
