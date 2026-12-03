#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Argentina1860
{
    /// <summary>
    /// Herramienta de desarrollo (solo en el editor): Ctrl+F9 en Play pone dos Obregón frente a frente a 3 m de la cámara, con sable, batiéndose a duelo
    /// (clips de esgrima de Mixamo). Ctrl+F10 alterna práctica (las hojas se paran, chispas) y combate (golpes que entran, sangre, y a los tres cae muerto).
    /// Otro Ctrl+F9 los saca. El segundo lleva el uniforme tintado de rojo para distinguirlo.
    /// </summary>
    public class EsgrimaPrueba : MonoBehaviour
    {
        const string RUTA_FICHA = "Assets/Datos/Personajes/obregon.asset", RUTA_SABLE = "Assets/Modelos/Armas/Sable_corvo.fbx";
        // el sable se agarra en el hueso de la mano (Hand_L es la mano derecha de Mixamo: los lados están espejados). Se orienta solo: la hoja queda
        // en la prolongación del antebrazo, con la empuñadura en la palma.
        const float LARGO_SABLE = 0.95f;

        GameObject a, b, duelo;
        bool combate;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Arrancar()
        {
            if (FindAnyObjectByType<EsgrimaPrueba>() == null) new GameObject("Esgrima de prueba (Ctrl+F9 duelo, Ctrl+F10 práctica o combate)").AddComponent<EsgrimaPrueba>();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.leftCtrlKey.isPressed) return;
            if (kb.f9Key.wasPressedThisFrame) Alternar();
            if (kb.f10Key.wasPressedThisFrame && duelo != null)
            {
                combate = !combate;
                duelo.GetComponent<DueloEsgrima>().combate = combate;
                Debug.Log("[Esgrima] " + (combate ? "COMBATE (golpes que entran, sangre, muerte)" : "práctica (se paran los golpes, chispas)"));
            }
        }

        ModeloPersonaje NuevoDuelista(string nombre, Vector3 pos, string modelo, Color? tinte)
        {
            // ficha provisional con el modelo de la fábrica de personajes (Assets/Modelos/Personajes/<modelo>.fbx)
            var ficha = ScriptableObject.CreateInstance<FichaPersonaje>();
            ficha.nombre = nombre; ficha.escalaModelo = 1.10f;
            ficha.modeloBlender = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Modelos/Personajes/" + modelo + ".fbx");
            if (ficha.modeloBlender == null) ficha = AssetDatabase.LoadAssetAtPath<FichaPersonaje>(RUTA_FICHA);
            var go = new GameObject(nombre);
            go.SetActive(false);
            go.transform.position = pos;
            var mp = go.AddComponent<ModeloPersonaje>();
            mp.ficha = ficha;
            go.SetActive(true);
            StartCoroutine(Equipar(mp, tinte));
            return mp;
        }

        System.Collections.IEnumerator Equipar(ModeloPersonaje mp, Color? tinte)
        {
            while (mp != null && mp.Anim == null) yield return null;      // el esqueleto se arma en el primer cuadro
            if (mp == null) yield break;
            yield return null;
            // el sable, en la mano derecha (el hueso Hand_L, por el espejo de Mixamo)
            var mano = Buscar(mp.transform, "Hand_L");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RUTA_SABLE);
            if (mano != null && prefab != null)
            {
                var sable = Instantiate(prefab, mano);
                sable.name = "sable";
                var rs = sable.GetComponentsInChildren<Renderer>();
                var bnd = rs[0].bounds; foreach (var r in rs) bnd.Encapsulate(r.bounds);
                float largo = Mathf.Max(bnd.size.x, Mathf.Max(bnd.size.y, bnd.size.z));
                sable.transform.localScale = Vector3.one * (LARGO_SABLE / Mathf.Max(0.001f, largo) / Mathf.Max(0.001f, mano.lossyScale.x));
                OrientarSable(sable.transform, mano, Buscar(mp.transform, "LowerArm_L"));
                Paleta.Detalle = true;
                try
                {
                    foreach (var r in rs)
                    {
                        var mats = r.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++)
                        {
                            string n = mats[i] != null ? mats[i].name : "";
                            var m = Paleta.Mat(n.Contains("Atlas") ? "#8a8e94" : "#8a8e94"); if (m != null) mats[i] = m;
                        }
                        r.sharedMaterials = mats;
                    }
                }
                finally { Paleta.Detalle = false; }
            }
            if (tinte.HasValue)
            {
                Paleta.Detalle = true;
                try
                {
                    foreach (var r in mp.GetComponentsInChildren<Renderer>(true))
                    {
                        var mats = r.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++)
                        {
                            if (mats[i] == null) continue;
                            var c = mats[i].color;
                            // el azul del uniforme se vuelve rojo; el resto queda igual
                            if (c.b > c.r * 1.25f && c.b > 0.25f) { var m = Paleta.Mat("#" + ColorUtility.ToHtmlStringRGB(new Color(c.b * 0.95f, c.g * 0.45f, c.r * 0.6f))); if (m != null) mats[i] = m; }
                        }
                        r.sharedMaterials = mats;
                    }
                }
                finally { Paleta.Detalle = false; }
            }
        }

        /// Orienta y coloca el sable: eje largo de la malla, extremo de la empuñadura (el más lejano al centro de masa, porque la hoja pesa más) en la palma,
        /// punta en la dirección del antebrazo.
        static void OrientarSable(Transform sable, Transform mano, Transform antebrazo)
        {
            var mf = sable.GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || antebrazo == null) return;
            var b = mf.sharedMesh.bounds;
            int eje = b.size.x >= b.size.y && b.size.x >= b.size.z ? 0 : (b.size.y >= b.size.z ? 1 : 2);
            Vector3 centroide = b.center; float mn = b.min[eje], mx = b.max[eje];
            if (mf.sharedMesh.isReadable)
            {
                // con los vértices a la vista: el centro de masa cae del lado de la hoja (pesa más), así se sabe cuál es la empuñadura
                var v = mf.sharedMesh.vertices;
                if (v.Length > 0) { centroide = Vector3.zero; foreach (var p in v) centroide += p; centroide /= v.Length; }
            }
            bool empunaduraEsMin = Mathf.Abs(centroide[eje] - mn) > Mathf.Abs(centroide[eje] - mx);
            var u = Vector3.zero; u[eje] = empunaduraEsMin ? 1f : -1f;          // de la empuñadura hacia la punta, en el espacio de la malla
            var empunadura = centroide; empunadura[eje] = empunaduraEsMin ? mn : mx;
            var dir = (mano.position - antebrazo.position).normalized;
            var uMundo = mf.transform.TransformDirection(u).normalized;
            sable.rotation = Quaternion.FromToRotation(uMundo, dir) * sable.rotation;
            // la empuñadura a un par de centímetros hacia adelante de la muñeca
            var asa = mf.transform.TransformPoint(empunadura + u * (mx - mn) * 0.12f);
            sable.position += (mano.position + dir * 0.05f) - asa;
        }

        static Transform Buscar(Transform r, string n) { foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }

        void Alternar()
        {
            if (duelo != null) { Destroy(duelo); Destroy(a); Destroy(b); duelo = null; a = b = null; return; }
            var cam = Camera.main;
            var jugador = FindAnyObjectByType<ControlJugador>();
            Vector3 desde = jugador != null ? jugador.transform.position : (cam != null ? cam.transform.position : Vector3.zero);
            Vector3 mira = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : Vector3.forward;
            if (mira.sqrMagnitude < 0.01f) mira = Vector3.forward;
            var derecha = Vector3.Cross(Vector3.up, mira).normalized;
            var centro = desde + mira * 3.2f;
            var ma = NuevoDuelista("Duelista A", centro - derecha * 0.9f, "SoldadoRaso3", null);
            var mb = NuevoDuelista("Duelista B", centro + derecha * 0.9f, "Sargento", null);
            a = ma.gameObject; b = mb.gameObject;
            duelo = new GameObject("Duelo de esgrima");
            var d = duelo.AddComponent<DueloEsgrima>();
            d.combate = combate;
            d.Iniciar(ma, mb, centro, derecha);
            Debug.Log("[Esgrima] duelo puesto. Ctrl+F10 alterna práctica y combate; Ctrl+F9 lo saca.");
        }
    }
}
#endif
