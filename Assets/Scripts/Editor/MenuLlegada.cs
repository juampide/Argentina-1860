using UnityEditor;

namespace Argentina1860
{
    /// <summary>Tilde para arrancar directo en el pago, sin la carreta. Vale solo en esta computadora.</summary>
    static class MenuLlegada
    {
        const string MENU = "Argentina 1860/Empezar sin la llegada (explorar)";
        [MenuItem(MENU)] static void Cambiar() => EditorPrefs.SetBool(LlegadaP1.CLAVE_SIN_INTRO, !EditorPrefs.GetBool(LlegadaP1.CLAVE_SIN_INTRO, false));
        [MenuItem(MENU, true)] static bool Tilde() { Menu.SetChecked(MENU, EditorPrefs.GetBool(LlegadaP1.CLAVE_SIN_INTRO, false)); return true; }
    }
}
