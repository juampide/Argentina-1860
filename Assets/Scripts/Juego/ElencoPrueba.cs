#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Argentina1860
{
    /// <summary>
    /// Herramienta de desarrollo (solo en el editor): Ctrl+F8 en Play pone en fila, delante de la cámara, a todos los personajes de la fábrica
    /// (los FBX de Assets/Modelos/Personajes), de pie y respirando, para ver el elenco junto. Otro Ctrl+F8 los saca.
    /// </summary>
    public class ElencoPrueba : MonoBehaviour
    {
        GameObject carpeta;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Arrancar()
        {
            if (FindAnyObjectByType<ElencoPrueba>() == null) new GameObject("Elenco de prueba (Ctrl+F8)").AddComponent<ElencoPrueba>();
        }

        void Update()
        {
            if (carpeta != null)
            {
                int k = 0;
                foreach (var mp in carpeta.GetComponentsInChildren<ModeloPersonaje>()) mp.Anim?.Animar(Time.time + (k++) * 1.7f, 0f);      // de pie, respirando
            }
            var kb = Keyboard.current;
            if (kb == null || !kb.leftCtrlKey.isPressed || !kb.f8Key.wasPressedThisFrame) return;
            if (carpeta != null) { Destroy(carpeta); carpeta = null; return; }
            var cam = Camera.main;
            var jugador = FindAnyObjectByType<ControlJugador>();
            Vector3 desde = jugador != null ? jugador.transform.position : (cam != null ? cam.transform.position : Vector3.zero);
            Vector3 mira = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : Vector3.forward;
            if (mira.sqrMagnitude < 0.01f) mira = Vector3.forward;
            var derecha = Vector3.Cross(Vector3.up, mira).normalized;
            carpeta = new GameObject("Elenco");
            var archivos = Directory.GetFiles("Assets/Modelos/Personajes", "*.fbx");
            int n = archivos.Length;
            for (int i = 0; i < n; i++)
            {
                string nombre = Path.GetFileNameWithoutExtension(archivos[i]);
                var ficha = ScriptableObject.CreateInstance<FichaPersonaje>();
                ficha.nombre = nombre; ficha.escalaModelo = 1.10f;
                ficha.modeloBlender = AssetDatabase.LoadAssetAtPath<GameObject>(archivos[i].Replace('\\', '/'));
                var go = new GameObject(nombre);
                go.SetActive(false);
                go.transform.SetParent(carpeta.transform);
                go.transform.position = desde + mira * 6f + derecha * ((i - (n - 1) / 2f) * 1.35f);
                go.transform.rotation = Quaternion.LookRotation(-mira);
                go.AddComponent<ModeloPersonaje>().ficha = ficha;
                go.SetActive(true);
            }
            Debug.Log("[Elenco] " + n + " personajes en fila. Ctrl+F8 los saca.");
        }
    }
}
#endif
