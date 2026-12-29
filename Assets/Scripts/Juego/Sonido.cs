using System.Collections.Generic;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Todo el sonido del juego. Se crea solo al dar Play. Los archivos están en Resources/Sonidos (los hace Arte/sonidos/sintetizar.py):
    /// para cambiar uno alcanza con reemplazar el archivo con el mismo nombre. Las variantes van numeradas (paso1, paso2...).
    /// La cámara está lejos y arriba, así que la distancia se mide desde el jugador y no desde la cámara.
    /// Desde cualquier lado: Sonido.Tocar("golpe", posicion).
    /// </summary>
    [DefaultExecutionOrder(80)]
    public class Sonido : MonoBehaviour
    {
        /// Volúmenes generales, de 0 a 1. Para el futuro menú de opciones.
        public static float Volumen = 1f, VolAmbiente = 1f, VolMusica = 1f, VolEfectos = 1f;
        const float LEJOS = 28f;             // a esta distancia del jugador un efecto deja de oírse
        const int VOCES = 14;

        static Sonido inst;
        readonly Dictionary<string, AudioClip[]> clips = new Dictionary<string, AudioClip[]>();
        readonly Dictionary<string, int> ultima = new Dictionary<string, int>();
        AudioSource[] voces; int sigVoz;
        AudioSource viento, lluvia, grillos, fuego, musica;
        ControlJugador jug; Transform cam;
        Fogon[] fogones; Pulperia[] pulperias; float tBuscar, tPajaro = 3f, tMusica;
        Transform pieIzq, pieDer; float altoIzq, altoDer; bool subioIzq, subioDer; float tPaso, tCasco; int nCasco;
        /// Cuántos efectos sonaron y cuál fue el último (para probar sin parlantes).
        public static int Tocados { get; private set; }
        public static string Ultimo { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reiniciar() { inst = null; Tocados = 0; Ultimo = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Arrancar()
        {
            if (inst != null || FindAnyObjectByType<ControlJugador>() == null) return;
            var go = new GameObject("Sonido"); DontDestroyOnLoad(go); inst = go.AddComponent<Sonido>();
        }

        void Awake()
        {
            foreach (var c in Resources.LoadAll<AudioClip>("Sonidos"))
            {
                var b = c.name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
                clips.TryGetValue(b, out var l); System.Array.Resize(ref l, (l?.Length ?? 0) + 1); l[l.Length - 1] = c; clips[b] = l;
            }
            voces = new AudioSource[VOCES]; for (int i = 0; i < VOCES; i++) voces[i] = Fuente(null);
            viento = Fuente("viento"); lluvia = Fuente("lluvia"); grillos = Fuente("grillos"); fuego = Fuente("fuego"); musica = Fuente(null);
        }

        AudioSource Fuente(string bucle)
        {
            var f = gameObject.AddComponent<AudioSource>(); f.playOnAwake = false; f.spatialBlend = 0; f.volume = 0;
            if (bucle != null && clips.TryGetValue(bucle, out var c)) { f.clip = c[0]; f.loop = true; f.time = Random.value * c[0].length * 0.9f; f.Play(); }
            return f;
        }

        /// Toca un efecto en un lugar del mundo. Elige una variante distinta de la anterior y varía un poco el tono.
        public static void Tocar(string nombre, Vector3 donde, float volumen = 1f, float variacion = 0.06f)
        {
            if (inst != null) inst.Sonar(nombre, donde, volumen, variacion, LEJOS);
        }

        void Sonar(string nombre, Vector3 donde, float volumen, float variacion, float lejos)
        {
            if (!clips.TryGetValue(nombre, out var l)) return;
            float v = volumen * Cerca(donde, lejos, out float lado) * VolEfectos * Volumen;
            if (v < 0.004f) return;
            int i = Random.Range(0, l.Length);
            if (l.Length > 1 && ultima.TryGetValue(nombre, out int u) && u == i) i = (i + 1) % l.Length;
            ultima[nombre] = i;
            var f = voces[sigVoz]; sigVoz = (sigVoz + 1) % VOCES;
            f.Stop(); f.clip = l[i]; f.volume = v; f.pitch = 1f + Random.Range(-variacion, variacion); f.panStereo = lado; f.Play();
            Tocados++; Ultimo = nombre;
        }

        /// 1 al lado del jugador y 0 a la distancia "lejos". lado: para qué parlante va, según se ve en pantalla.
        float Cerca(Vector3 p, float lejos, out float lado)
        {
            lado = 0; if (jug == null) return 0;
            var d = p - jug.transform.position; float k = Mathf.Clamp01(1 - d.magnitude / lejos);
            if (cam != null) lado = Mathf.Clamp(Vector3.Dot(d, cam.right) / lejos, -0.7f, 0.7f);
            return k * k;
        }

        static void Llevar(AudioSource f, float v, float dt) { f.volume = Mathf.MoveTowards(f.volume, v * Volumen, dt * 0.4f); }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            tBuscar -= dt;
            if (jug == null || tBuscar <= 0)
            {
                tBuscar = 3f;
                if (jug == null) { jug = FindAnyObjectByType<ControlJugador>(); pieIzq = pieDer = null; }
                fogones = FindObjectsByType<Fogon>(); pulperias = FindObjectsByType<Pulperia>();
                cam = Camera.main != null ? Camera.main.transform : null;
            }
            if (jug == null) { foreach (var f in new[] { viento, lluvia, grillos, fuego, musica }) Llevar(f, 0, dt); return; }
            Ambientar(dt); Pasos(Time.deltaTime);
        }

        void Ambientar(float dt)
        {
            float sopla = Mathf.Clamp01(Ambiente.Viento.magnitude / 2f), llueve = Ambiente.Lluvia, noche = Ambiente.LucesDeNoche;
            Llevar(viento, (0.10f + 0.28f * sopla) * VolAmbiente, dt);
            viento.pitch = 0.92f + 0.16f * sopla;
            Llevar(lluvia, 0.5f * llueve * VolAmbiente, dt);
            Llevar(grillos, 0.22f * noche * (1 - llueve) * VolAmbiente, dt);

            // el fogón prendido más cercano
            float mejor = 0, lado = 0;
            if (fogones != null) foreach (var f in fogones)
            {
                if (f == null || !f.isActiveAndEnabled) continue;
                float v = Mathf.Max(f.Fuego, f.Brasa * 0.25f) * Cerca(f.transform.position, 14f, out float l);
                if (v > mejor) { mejor = v; lado = l; }
            }
            fuego.panStereo = Mathf.MoveTowards(fuego.panStereo, lado, dt); Llevar(fuego, 0.6f * mejor * VolAmbiente, dt);

            // la guitarra de la pulpería: toca, descansa un rato y vuelve
            float vm = 0;
            if (pulperias != null) foreach (var p in pulperias) if (p != null) vm = Mathf.Max(vm, Cerca(p.transform.position, 32f, out _));
            if (clips.TryGetValue("milonga", out var mil))
            {
                if (musica.isPlaying) tMusica = 14f;
                else if (vm > 0.02f && (tMusica -= dt) <= 0) { musica.clip = mil[0]; musica.Play(); }
            }
            Llevar(musica, 0.5f * vm * VolMusica, dt);

            // pájaros de día, cada tanto y desde lugares distintos; el tero, menos seguido
            if (noche > 0.5f || llueve > 0.4f) return;
            tPajaro -= dt;
            if (tPajaro > 0) return;
            float h = Ambiente.Hora; bool temprano = h < 9f || h > 17.5f;
            tPajaro = Random.Range(temprano ? 2f : 5f, temprano ? 7f : 16f);
            var c = Random.insideUnitCircle.normalized * Random.Range(8f, 24f);
            Sonar(Random.value < 0.2f ? "tero" : "pajaro", jug.transform.position + new Vector3(c.x, 0, c.y), 0.5f * VolAmbiente, 0.1f, 34f);
        }

        // ---------- pasos y cascos ----------
        void Pasos(float dt)
        {
            tPaso -= dt;
            var p = jug.transform.position;
            if (jug.Montura != null)
            {
                float v = jug.VelocidadMontado; if (v < 0.6f) { tCasco = 0; return; }
                tCasco -= dt; if (tCasco > 0) return;
                bool galopa = v > jug.Montura.trote + 1f;
                // galope: tres golpes y un aire; trote: de a dos parejos; al paso, más lento
                float ciclo = galopa ? 0.5f : Mathf.Lerp(0.62f, 0.36f, v / jug.Montura.trote);
                tCasco = galopa ? ciclo * (nCasco % 3 == 2 ? 0.48f : 0.26f) : ciclo * 0.5f;
                nCasco++;
                Tocar("casco", p, galopa ? 0.55f : 0.38f, 0.09f);
                return;
            }
            if (pieIzq == null || pieDer == null)
            {
                foreach (var t in jug.GetComponentsInChildren<Transform>()) { if (t.name == "Foot_L") pieIzq = t; else if (t.name == "Foot_R") pieDer = t; }
                if (pieIzq == null || pieDer == null) return;
            }
            // suena cuando el pie de verdad baja y apoya
            Pie(pieIzq, ref altoIzq, ref subioIzq, p); Pie(pieDer, ref altoDer, ref subioDer, p);
        }

        void Pie(Transform pie, ref float antes, ref bool subio, Vector3 p)
        {
            float a = pie.position.y - p.y;
            if (a > 0.17f) subio = true;
            if (subio && a < 0.135f && a <= antes && tPaso <= 0)
            {
                subio = false; tPaso = 0.14f;
                Tocar("paso", pie.position, jug.Agachado ? 0.12f : jug.Corriendo ? 0.5f : 0.3f, 0.1f);
            }
            antes = a;
        }
    }
}
