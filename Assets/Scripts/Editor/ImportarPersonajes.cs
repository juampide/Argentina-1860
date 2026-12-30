using UnityEditor;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Al importar los modelos de personajes deja solo las expresiones de cara que el juego usa. Los de la base traen hasta 180 y se usan
    /// unas 25: el resto ocupaba cerca de 1 GB de memoria. El .fbx no se modifica; si el juego empieza a usar una expresión nueva
    /// (CaraBlender.CC o VestirModelo.GESTOS_BOCA), subir la versión para que se reimporten.
    /// </summary>
    class ImportarPersonajes : AssetPostprocessor
    {
        const string CARPETA = "Assets/Modelos/Personajes/";

        public override uint GetVersion() => 1;

        void OnPostprocessModel(GameObject modelo)
        {
            if (!assetPath.StartsWith(CARPETA)) return;
            foreach (var s in modelo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (s.sharedMesh != null) VestirModelo.SacarFormasSinUso(s.sharedMesh);
        }
    }
}
