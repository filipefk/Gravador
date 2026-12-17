using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Controls;

namespace Gravador.Controles;

// O ProtectedCursor só pode ser definido numa subclasse: é assim que a mira em cruz aparece sobre a área.
public sealed partial class PainelSelecao : Grid
{
    public PainelSelecao()
    {
        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.Cross);
    }
}
