using System.Runtime.InteropServices;
using Gravador.Servicos;
using Microsoft.UI.Xaml.Controls;

namespace Gravador;

// Teclas globais (funcionam com a janela minimizada ou com outro programa em foco): F2 grava/para, F3 pausa.
public sealed unsafe partial class JanelaPrincipal
{
    private const int IdAtalhoGravar = 1;
    private const int IdAtalhoPausar = 2;
    private const nuint IdSubclasse = 1;

    // A callback da subclasse é estática (UnmanagedCallersOnly): ela encontra a janela por aqui.
    private static JanelaPrincipal? _janelaAtalhos;
    private bool _atalhosRegistrados;

    private void RegistrarAtalhos()
    {
        if (_atalhosRegistrados) return;
        _janelaAtalhos = this;
        NativeMethods.SetWindowSubclass(_hwnd, &ProcedimentoSubclasse, IdSubclasse, 0);

        var gravar = NativeMethods.RegisterHotKey(_hwnd, IdAtalhoGravar, NativeMethods.MOD_NOREPEAT, NativeMethods.VK_F2);
        var pausar = NativeMethods.RegisterHotKey(_hwnd, IdAtalhoPausar, NativeMethods.MOD_NOREPEAT, NativeMethods.VK_F3);
        _atalhosRegistrados = true;

        if (!gravar || !pausar)
            MostrarAviso(Textos.Obter("AtalhosTitulo"), Textos.Obter("AtalhosEmUso"), InfoBarSeverity.Warning);
    }

    private void LiberarAtalhos()
    {
        if (!_atalhosRegistrados) return;
        NativeMethods.UnregisterHotKey(_hwnd, IdAtalhoGravar);
        NativeMethods.UnregisterHotKey(_hwnd, IdAtalhoPausar);
        NativeMethods.RemoveWindowSubclass(_hwnd, &ProcedimentoSubclasse, IdSubclasse);
        _janelaAtalhos = null;
        _atalhosRegistrados = false;
    }

    private void AoPressionarAtalho(int id)
    {
        switch (id)
        {
            case IdAtalhoGravar when _estado == EstadoGravacao.Parado:
                IniciarGravacao();
                break;
            case IdAtalhoGravar:
                PararGravacao();
                break;
            case IdAtalhoPausar:
                AlternarPausa();
                break;
        }
    }

    [UnmanagedCallersOnly]
    private static nint ProcedimentoSubclasse(nint hwnd, uint mensagem, nint wParam, nint lParam, nuint id, nuint dado)
    {
        if (mensagem == NativeMethods.WM_HOTKEY && _janelaAtalhos is { } janela)
        {
            // Exceção não pode atravessar uma callback nativa: o processo seria encerrado.
            try
            {
                janela.AoPressionarAtalho((int)wParam);
            }
            catch (Exception ex)
            {
                Log.Gravar(ex);
            }
            return 0;
        }
        return NativeMethods.DefSubclassProc(hwnd, mensagem, wParam, lParam);
    }
}
