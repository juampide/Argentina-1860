using System.IO;
using UnityEditor;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Cambia las texturas de los materiales de las construcciones (adobe, revoque, paja, madera, cercos) por materiales PBR reales de ambientCG
    /// (licencia CC0, en Assets/Texturas/Terceros/ambientCG): color + relieve. Conserva el shader del juego (suciedad, grietas, lluvia).
    /// Antes de cambiar guarda la textura anterior en el propio .mat de respaldo (carpeta Assets/Arte/Materiales/_respaldo) para poder volver.
    /// </summary>
    static class TexturasReales
    {
        const string MAT = "Assets/Arte/Materiales";
        const string AMB = "Assets/Texturas/Terceros/ambientCG";

        // material del juego -> (material de ambientCG, repeticiones por unidad de UV)
        static readonly (string mat, string amb, float tiling)[] MAPA =
        {
            ("Adobe", "Clay006", 1f),
            ("Encalado", "Plaster007", 1f),
            ("Paja", "ThatchedRoof001A", 1f),
            ("Madera", "Planks037A", 1f),
            ("Cerco", "WoodSiding005", 1f),
            ("Postigo", "WoodSiding005", 1f),
        };

        static Texture2D Tex(string amb, string mapa)
        {
            var ruta = $"{AMB}/{amb}/{amb}_2K-JPG_{mapa}.jpg";
            if (!File.Exists(ruta)) return null;
            if (AssetImporter.GetAtPath(ruta) is TextureImporter ti)
            {
                bool normal = mapa.StartsWith("Normal"), lineal = normal || mapa == "Roughness";
                if (ti.textureType != (normal ? TextureImporterType.NormalMap : TextureImporterType.Default) || ti.sRGBTexture == lineal)
                {
                    ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    ti.sRGBTexture = !lineal;
                    ti.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
        }

        [MenuItem("Argentina 1860/Pago/Texturas reales (ambientCG) en las construcciones")]
        static void Aplicar()
        {
            Directory.CreateDirectory(MAT + "/_respaldo");
            int n = 0;
            foreach (var (nombre, amb, tiling) in MAPA)
            {
                var ruta = $"{MAT}/{nombre}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
                var color = Tex(amb, "Color");
                if (m == null || color == null) { Debug.LogWarning($"[Texturas] Falta {nombre} o {amb}."); continue; }
                var copia = $"{MAT}/_respaldo/{nombre}.mat";
                if (!File.Exists(copia)) AssetDatabase.CopyAsset(ruta, copia);   // solo la primera vez: así el respaldo es el original
                m.SetTexture("_BaseMap", color);
                m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
                var normal = Tex(amb, "NormalGL");
                m.SetTexture("_BumpMap", normal);
                m.SetTextureScale("_BumpMap", new Vector2(tiling, tiling));
                if (normal != null) m.EnableKeyword("_NORMALMAP");
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_BumpScale", 1f);
                EditorUtility.SetDirty(m);
                n++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Texturas] {n} materiales con textura real de ambientCG. Para volver: copiar los de Assets/Arte/Materiales/_respaldo sobre los originales.");
        }
    }
}
