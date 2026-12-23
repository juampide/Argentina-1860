using UnityEngine;
using UnityEngine.SceneManagement;

namespace Argentina1860
{
    /// <summary>
    /// Piezas grandes de arte que se suman solas al jugar, sin estar puestas en la escena: los árboles y pastos nuevos, y la pulpería vestida.
    /// Vive en Resources/ReferenciasMundo.asset (lo arma el menú Muestras → Aplicar el arte nuevo).
    /// </summary>
    public class ReferenciasMundo : ScriptableObject
    {
        public BosqueDatos arboles;
        public GameObject pulperia;

        static ReferenciasMundo una;
        public static ReferenciasMundo Una => una != null ? una : una = Resources.Load<ReferenciasMundo>("ReferenciasMundo");

        /// Árboles y pastos que tiene que usar el mundo.
        public static BosqueDatos Bosque => BosqueViento.DatosMuestra != null ? BosqueViento.DatosMuestra : Una != null && Una.arboles != null ? Una.arboles : Resources.Load<BosqueDatos>("BosqueDatos");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Iniciar() { SceneManager.sceneLoaded -= AlCargar; SceneManager.sceneLoaded += AlCargar; Vestir(); }
        static void AlCargar(Scene e, LoadSceneMode m) => Vestir();

        static void Vestir()
        {
            if (Una == null || Una.pulperia == null || FindAnyObjectByType<RinconPulperia>() != null) return;
            var pu = FindAnyObjectByType<Pulperia>();
            if (pu == null) return;
            var go = Instantiate(Una.pulperia, pu.transform.position, pu.transform.rotation);
            go.name = "Pulpería vestida (se arma sola)";
            go.GetComponent<RinconPulperia>().pulperia = pu;
        }
    }
}
