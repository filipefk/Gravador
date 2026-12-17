using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Controls;

namespace Gravador.Controles;

[Flags]
public enum BordasMoldura
{
    Nenhuma = 0,
    Esquerda = 1,
    Cima = 2,
    Direita = 4,
    Baixo = 8,
    Mover = Esquerda | Cima | Direita | Baixo,
}

// Ponto de arrasto da moldura. O ProtectedCursor só pode ser definido numa subclasse: é assim que cada alça
// mostra a seta de redimensionar certa.
public sealed partial class AlcaMoldura : Grid
{
    private BordasMoldura _bordas;

    public BordasMoldura Bordas
    {
        get => _bordas;
        set
        {
            _bordas = value;
            ProtectedCursor = InputSystemCursor.Create(value switch
            {
                BordasMoldura.Mover => InputSystemCursorShape.SizeAll,
                BordasMoldura.Esquerda | BordasMoldura.Cima or BordasMoldura.Direita | BordasMoldura.Baixo => InputSystemCursorShape.SizeNorthwestSoutheast,
                BordasMoldura.Direita | BordasMoldura.Cima or BordasMoldura.Esquerda | BordasMoldura.Baixo => InputSystemCursorShape.SizeNortheastSouthwest,
                BordasMoldura.Esquerda or BordasMoldura.Direita => InputSystemCursorShape.SizeWestEast,
                _ => InputSystemCursorShape.SizeNorthSouth,
            });
        }
    }
}
