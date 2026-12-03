using UnityEditor;
using UnityEngine;

namespace Argentina1860.Editor
{
    /// Deja legibles las mallas de los modelos de Assets/Modelos/Armas (hace falta para medir el eje de un sable y saber dónde está la empuñadura).
    public static class PrepararArmas
    {
        [InitializeOnLoadMethod]
        static void Auto() { EditorApplication.delayCall += Preparar; }

        static void Preparar()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Modelos/Armas")) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Modelos/Armas" }))
            {
                var imp = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as ModelImporter;
                if (imp != null && !imp.isReadable) { imp.isReadable = true; imp.SaveAndReimport(); }
            }
        }
    }
}
