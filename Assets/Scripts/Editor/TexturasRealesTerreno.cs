using System.IO;
using UnityEditor;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Cambia SOLO las texturas de las capas del suelo (pasto verde, pasto seco, tierra) por materiales PBR reales de ambientCG (CC0, ya en
    /// Assets/Texturas/Terceros/ambientCG): color + relieve. No regenera el terreno, ni toca árboles, relieve o pintura del suelo.
    /// Para volver a como estaba: git checkout -- Assets/Mundo/Pago/Capas
    /// </summary>
    static class TexturasRealesTerreno
    {
        const string CAPAS = "Assets/Mundo/Pago/Capas";
        const string AMB = "Assets/Texturas/Terceros/ambientCG";

        static Texture2D Tex(string material, string mapa)
        {
            var ruta = $"{AMB}/{material}/{material}_2K-JPG_{mapa}.jpg";
            if (!File.Exists(ruta)) return null;
            if (AssetImporter.GetAtPath(ruta) is TextureImporter ti)
            {
                bool normal = mapa.StartsWith("Normal");
                if (ti.textureType != (normal ? TextureImporterType.NormalMap : TextureImporterType.Default) || ti.sRGBTexture == normal)
                {
                    ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    ti.sRGBTexture = !normal;
                    ti.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
        }

        static bool Capa(string nombre, string material, float tam, float normalScale, Vector4? remapMax = null)
        {
            var capa = AssetDatabase.LoadAssetAtPath<TerrainLayer>($"{CAPAS}/{nombre}.terrainlayer");
            var color = Tex(material, "Color");
            if (capa == null || color == null) { Debug.LogWarning($"[Terreno] Falta la capa '{nombre}' o el material {material}."); return false; }
            capa.diffuseTexture = color;
            capa.normalMapTexture = Tex(material, "NormalGL");
            capa.normalScale = normalScale;
            capa.tileSize = new Vector2(tam, tam);
            capa.smoothness = 0.1f;
            if (remapMax.HasValue) capa.diffuseRemapMax = remapMax.Value;
            EditorUtility.SetDirty(capa);
            return true;
        }

        [MenuItem("Argentina 1860/Terreno: texturas reales en las capas del suelo (no regenera nada)")]
        static void Aplicar()
        {
            int n = 0;
            if (Capa("Pasto verde", "Grass004", 7f, 1f)) n++;
            // el pasto seco mantiene el tono pajizo de la pampa (se atenúa el azul del material)
            if (Capa("Pasto seco", "Grass005", 7f, 1f, new Vector4(1.3f, 1.12f, 0.55f, 1f))) n++;
            if (Capa("Tierra", "Ground109", 6f, 1f)) n++;
            AssetDatabase.SaveAssets();
            Debug.Log($"[Terreno] {n} capas con textura real de ambientCG. Para volver: git checkout -- Assets/Mundo/Pago/Capas");
        }
    }
}
