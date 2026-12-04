using UnityEditor;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Asigna los modelos de la fábrica de personajes (Assets/Modelos/Personajes, caras de Humans) a las fichas de los hombres del mundo.
    /// Las mujeres siguen con el modelo armado por código hasta que haya cuerpo femenino. Corre solo si a la ficha todavía le falta el modelo;
    /// también está en el menú para forzarlo.
    /// </summary>
    static class AsignarModelosMundo
    {
        // ficha -> modelo (FBX sin extensión)
        static readonly (string ficha, string modelo)[] MAPA =
        {
            ("anacleto", "Domador"),       // Don Roque Quiñones, domador y payador, viejo y barbudo
            ("celestino", "Estanciero"),   // Don Vicente Larralde, dueño de La Soledad
            ("cipriano", "Paisana3"),      // Doña Petrona Silva
            ("carmen", "Carmen"),          // Carmen Larralde, señora con miriñaque
            ("mercedes", "Mercedes"),      // Doña Matilde Garmendia, señora con miriñaque
            ("casiana", "Paisana1"),       // Jacinta Molina
            ("juana", "Paisana2"),         // Juana Benítez
            ("fermin", "Capataz"),         // Anselmo Lucero, capataz
            ("isidro", "Pulpero"),         // Don Ramón Peralta, pulpero
            ("lorenzo", "Peon2"),
            ("nicasio", "Peon3"),          // Santos Sosa
            ("pascual", "Carretero"),      // Juan Maidana
            ("remigio", "Viajero"),        // Don Rufino Aramburu, de paso
            ("wenceslao", "Baqueano"),     // Hilario Acosta
        };

        // modelos para la gente sin nombre: gauchos y soldados
        static readonly string[] ELENCO_ANONIMOS =
        {
            "Peon1", "PeonPoncho", "Peon2", "Peon3", "Capataz", "Carretero", "Baqueano", "Domador",
            "SoldadoRaso1", "SoldadoRaso2", "SoldadoRaso3", "SoldadoRaso4", "SoldadoVeterano", "Cabo",
            "Paisana1", "Paisana2", "Paisana3", "Paisana4", "Carmen", "Mercedes",
        };

        // las mujeres son algo más bajas que los hombres
        static bool EsMujer(string modelo) => modelo.StartsWith("Paisana") || modelo == "Carmen" || modelo == "Mercedes";

        [InitializeOnLoadMethod]
        static void Automatico() => EditorApplication.delayCall += () => { if (!Application.isPlaying) Asignar(false); };

        [MenuItem("Argentina 1860/Personajes/Asignar modelos de Blender a los hombres del mundo")]
        static void Menu() => Asignar(true);

        static void Asignar(bool forzar)
        {
            int n = 0;
            foreach (var (f, m) in MAPA)
            {
                if (m == null) continue;
                var ficha = AssetDatabase.LoadAssetAtPath<FichaPersonaje>($"Assets/Datos/Personajes/{f}.asset");
                var modelo = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Modelos/Personajes/{m}.fbx");
                if (ficha == null || modelo == null) { if (forzar) Debug.LogWarning($"[Mundo] Falta la ficha {f} o el modelo {m}."); continue; }
                if (ficha.modeloBlender == modelo) continue;
                if (ficha.modeloBlender != null && !forzar) continue;
                var so = new SerializedObject(ficha);
                so.FindProperty("modeloBlender").objectReferenceValue = modelo;
                so.FindProperty("escalaModelo").floatValue = EsMujer(m) ? 1.02f : 1.10f;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(ficha);
                n++;
            }
            // el protagonista: ficha en Resources/Fichas/gallego, que ControlJugador carga al arrancar
            const string FG = "Assets/Resources/Fichas/gallego.asset";
            var gal = AssetDatabase.LoadAssetAtPath<FichaPersonaje>(FG);
            var mg = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Modelos/Personajes/Gallego.fbx");
            if (mg != null && (gal == null || gal.modeloBlender != mg))
            {
                if (gal == null)
                {
                    System.IO.Directory.CreateDirectory("Assets/Resources/Fichas");
                    gal = ScriptableObject.CreateInstance<FichaPersonaje>();
                    gal.id = "gallego"; gal.nombre = "El Gallego"; gal.lugar = "El pago";
                    AssetDatabase.CreateAsset(gal, FG);
                }
                gal.modeloBlender = mg; gal.escalaModelo = 1.10f;
                EditorUtility.SetDirty(gal);
                n++;
            }
            // fichas de la gente sin nombre (fogón, toldería, calle): una por modelo, en Resources para que el juego las cargue
            foreach (var nombre in ELENCO_ANONIMOS)
            {
                string ruta = $"Assets/Resources/Fichas/Elenco/{nombre}.asset";
                var mod = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Modelos/Personajes/{nombre}.fbx");
                if (mod == null) continue;
                var fa = AssetDatabase.LoadAssetAtPath<FichaPersonaje>(ruta);
                if (fa != null && fa.modeloBlender == mod) continue;
                if (fa == null)
                {
                    System.IO.Directory.CreateDirectory("Assets/Resources/Fichas/Elenco");
                    fa = ScriptableObject.CreateInstance<FichaPersonaje>();
                    fa.id = nombre.ToLower(); fa.nombre = nombre; fa.lugar = "";
                    AssetDatabase.CreateAsset(fa, ruta);
                }
                fa.modeloBlender = mod; fa.escalaModelo = EsMujer(nombre) ? 1.02f : 1.10f;
                EditorUtility.SetDirty(fa);
                n++;
            }
            if (n > 0) { AssetDatabase.SaveAssets(); Debug.Log($"[Mundo] {n} fichas con modelo de Blender (incluye al Gallego)."); }
        }
    }
}
