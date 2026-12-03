using System.Collections.Generic;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Duelo de esgrima entre dos personajes con esqueleto de Blender (clips "Esgrima*" de Resources/Animaciones, de Mixamo).
    /// Dos modos: práctica (todos los golpes se paran; salta una chispa donde se cruzan las hojas) y combate (algunos golpes entran: sangre, y a los tres cae muerto).
    ///
    /// Es un intercambio de verdad, no dos animaciones sueltas:
    ///  - Al empezar se mide, en cada clip de ataque, el instante y el lugar donde la hoja llega a su máximo (el golpe).
    ///  - El defensor se acomoda a la distancia justa para que ese golpe llegue a su pecho, y en el momento justo su brazo del sable se lleva la hoja
    ///    al encuentro de la del atacante (cinemática inversa del brazo): las dos hojas se cruzan en el aire y ahí salta la chispa.
    ///  - Si el golpe entra (solo en combate), el defensor no para: recibe el golpe con su reacción y sangra.
    /// El brazo del sable es Hand_L (los lados de Mixamo están espejados).
    /// </summary>
    public class DueloEsgrima : MonoBehaviour
    {
        public bool combate;
        public float distancia = 1.75f;

        static readonly string[] ATAQUES = { "EsgrimaAtaque1", "EsgrimaAtaque2", "EsgrimaAtaque3", "EsgrimaAtaque4", "EsgrimaTajo1", "EsgrimaTajo2", "EsgrimaTajo3", "EsgrimaTajo4", "EsgrimaTajo5" };
        static readonly string[] GOLPES = { "EsgrimaGolpe1", "EsgrimaGolpe2", "EsgrimaGolpe3" };
        static readonly string[] REPOSOS = { "EsgrimaReposo1", "EsgrimaReposo2", "EsgrimaReposo3" };
        const float LARGO_HOJA = 0.95f, MEDIA_HOJA = 0.5f;

        enum Fase { Preparando, Guardia, Intercambio, Muerto }

        class Luchador
        {
            public ModeloPersonaje mp;
            public Transform modelo, superior, antebrazo, mano;     // el brazo del sable
            public string clip, reposo;
            public Vector3 posBase, ejeAdelante;                    // lugar de guardia y hacia dónde mira
            public float paso;                                      // avance (+) o retroceso (-) en metros respecto de su lugar
            public int heridas;
            public float ik;                                        // cuánto se lleva el brazo hacia la hoja del otro (0 a 1)
            public Vector3 ultima;                                  // posición del cuadro anterior, para saber cuánto y hacia dónde se movió (y dar los pasos)
            public string pasos = "";                               // clip de pasos en uso (con histéresis para que no parpadee)
            public float tPasos;
        }

        class Contacto { public float t; public Vector3 punto; }    // instante del golpe y su lugar, en el espacio del atacante

        readonly Luchador[] l = new Luchador[2];
        readonly Dictionary<string, Contacto> contactos = new Dictionary<string, Contacto>();
        Fase fase = Fase.Preparando;
        float tFase, durFase, tContacto, durAtaque, durRespuesta;
        int atacante;
        bool respondio, chispeo;
        bool respuestaEsGolpe;
        string clipAtaque;
        Vector3 destinoDefensor;
        readonly System.Random rnd = new System.Random();

        /// Pone a los dos frente a frente alrededor de 'centro', sobre el eje 'eje' (de a hacia b).
        public void Iniciar(ModeloPersonaje a, ModeloPersonaje b, Vector3 centro, Vector3 eje)
        {
            eje.y = 0; eje.Normalize();
            l[0] = new Luchador { mp = a, posBase = centro - eje * distancia * 0.5f, ejeAdelante = eje };
            l[1] = new Luchador { mp = b, posBase = centro + eje * distancia * 0.5f, ejeAdelante = -eje };
            foreach (var x in l)
            {
                x.reposo = REPOSOS[rnd.Next(REPOSOS.Length)];
                x.clip = x.reposo;
                x.mp.transform.SetPositionAndRotation(x.posBase, Quaternion.LookRotation(x.ejeAdelante));
            }
        }

        static Transform Buscar(Transform r, string n) { foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }

        // ---------------- preparación: medir los golpes ----------------

        bool Listo()
        {
            foreach (var x in l)
            {
                if (x == null || x.mp == null || x.mp.Anim == null) return false;
                if (x.modelo == null)
                {
                    x.modelo = Buscar(x.mp.transform, "modelo_blender");      // cuelga de la carpeta "_generado", no directo del personaje
                    if (x.modelo == null) return false;
                    x.superior = Buscar(x.modelo, "UpperArm_L"); x.antebrazo = Buscar(x.modelo, "LowerArm_L"); x.mano = Buscar(x.modelo, "Hand_L");
                    if (x.superior == null || x.antebrazo == null || x.mano == null) return false;
                }
            }
            return l[0].mp.Anim.HayClip(ATAQUES[0]);
        }

        /// Recorre cada clip de ataque y busca el cuadro en que la mano va más rápido (el golpe): dónde está la hoja entonces, en el espacio del atacante.
        void Medir()
        {
            var x = l[0];
            var raiz = x.mp.transform;
            foreach (var nombre in ATAQUES)
            {
                var clip = Resources.Load<AnimationClip>("Animaciones/" + nombre);
                if (clip == null) continue;
                int n = Mathf.Max(4, Mathf.RoundToInt(clip.length * 30f));
                var pos = new Vector3[n + 1]; var dir = new Vector3[n + 1];
                for (int i = 0; i <= n; i++)
                {
                    clip.SampleAnimation(x.modelo.gameObject, clip.length * i / n);
                    pos[i] = raiz.InverseTransformPoint(x.mano.position);
                    dir[i] = raiz.InverseTransformDirection((x.mano.position - x.antebrazo.position).normalized);
                }
                int mejor = 1; float vMax = 0;
                for (int i = Mathf.Max(1, n / 5); i < n * 4 / 5; i++)
                {
                    float v = (pos[i + 1] - pos[i - 1]).magnitude;
                    if (v > vMax) { vMax = v; mejor = i; }
                }
                contactos[nombre] = new Contacto { t = clip.length * mejor / n, punto = pos[mejor] + dir[mejor] * MEDIA_HOJA };
            }
            Debug.Log("[Esgrima] medí " + contactos.Count + " ataques");
        }

        // ---------------- el intercambio ----------------

        void EmpezarGuardia()
        {
            fase = Fase.Guardia; tFase = 0; durFase = 0.8f + (float)rnd.NextDouble() * 1.1f;
            foreach (var x in l) x.clip = x.reposo;
            // vuelven a la distancia de guardia
            var atk = l[atacante]; var def = l[1 - atacante];
            destinoDefensor = atk.posBase + atk.ejeAdelante * distancia;
        }

        void EmpezarIntercambio()
        {
            fase = Fase.Intercambio; tFase = 0; respondio = false; chispeo = false;
            atacante = rnd.NextDouble() < 0.7 ? 1 - atacante : atacante;
            do clipAtaque = ATAQUES[rnd.Next(ATAQUES.Length)]; while (!contactos.ContainsKey(clipAtaque));
            var atk = l[atacante]; var def = l[1 - atacante];
            var c = contactos[clipAtaque];
            durAtaque = Mathf.Max(0.5f, atk.mp.Anim.DuracionClip(clipAtaque));
            tContacto = c.t;
            atk.clip = clipAtaque;
            // el defensor se acomoda para que el golpe le llegue al pecho: el punto del golpe, 30 cm antes de su centro
            var mundo = atk.posBase + Quaternion.LookRotation(atk.ejeAdelante) * new Vector3(c.punto.x, 0, c.punto.z);
            destinoDefensor = mundo + atk.ejeAdelante * 0.30f;
            // en la práctica siempre se para; en el combate se para algo más de la mitad de las veces
            respuestaEsGolpe = combate && rnd.NextDouble() > 0.55;
            durRespuesta = 0.8f;
            if (respuestaEsGolpe) def.clip = null;     // se decide al llegar el golpe
        }

        void AlLlegarElGolpe()
        {
            respondio = true;
            var def = l[1 - atacante]; var atk = l[atacante];
            var punto = atk.mano.position + (atk.mano.position - atk.antebrazo.position).normalized * MEDIA_HOJA;
            if (respuestaEsGolpe)
            {
                def.clip = GOLPES[rnd.Next(GOLPES.Length)];
                durRespuesta = Mathf.Max(0.5f, def.mp.Anim.DuracionClip(def.clip));
                var dir = atk.ejeAdelante;
                Polvora.Sangre(def.mp.transform.position + Vector3.up * 1.3f, dir, def.mp.transform.position + dir * 0.5f);
                def.heridas++;
            }
            else Polvora.Chispa(punto);       // las hojas se cruzan
            chispeo = true;
        }

        void Update()
        {
            if (l[0] == null || l[0].mp == null || l[1] == null || l[1].mp == null) return;
            float dt = Time.deltaTime;
            if (fase == Fase.Preparando)
            {
                foreach (var x in l) if (x != null && x.mp != null && x.mp.Anim != null) x.mp.Anim.Reproducir(x.reposo);    // mientras tanto, en guardia
                if (!Listo()) return;
                Medir();
                EmpezarGuardia();
                return;
            }
            tFase += dt;
            switch (fase)
            {
                case Fase.Guardia:
                    if (tFase >= durFase) EmpezarIntercambio();
                    break;
                case Fase.Intercambio:
                    if (!respondio && tFase >= tContacto) AlLlegarElGolpe();
                    float fin = respuestaEsGolpe ? Mathf.Max(durAtaque, tContacto + durRespuesta) : durAtaque + 0.1f;
                    if (tFase >= fin * 0.97f)
                    {
                        var d = l[1 - atacante];
                        if (combate && d.heridas >= 3) { fase = Fase.Muerto; d.clip = rnd.Next(2) == 0 ? "EsgrimaMuerte1" : "EsgrimaMuerte2"; l[atacante].clip = l[atacante].reposo; }
                        else EmpezarGuardia();
                    }
                    break;
            }

            // dónde está cada uno: el defensor se acomoda a la distancia del golpe; el que ataca da un paso y vuelve; el que para da medio paso atrás
            for (int i = 0; i < 2; i++)
            {
                var x = l[i];
                bool esDef = i != atacante && fase != Fase.Preparando;
                if (esDef && (fase == Fase.Intercambio || fase == Fase.Guardia)) x.posBase = Vector3.MoveTowards(x.posBase, destinoDefensor, 1.3f * dt);
                float objetivo = 0f;
                if (fase == Fase.Intercambio)
                {
                    if (i == atacante) objetivo = tFase < tContacto ? 0.35f : 0f;
                    else if (respondio) objetivo = respuestaEsGolpe ? -0.35f : -0.15f;
                }
                if (fase == Fase.Muerto && i != atacante) objetivo = -0.4f;
                x.paso = Mathf.MoveTowards(x.paso, objetivo, dt * 1.2f);
                var nueva = x.posBase + x.ejeAdelante * x.paso;
                var vel = dt > 0f ? (nueva - x.ultima) / dt : Vector3.zero;
                if (x.ultima == Vector3.zero) vel = Vector3.zero;
                x.ultima = nueva;
                x.mp.transform.position = nueva;
                var anim = x.mp.Anim;
                if (anim == null) continue;
                string clipFinal = x.clip ?? x.reposo; float rapidez = 1f;
                // si no está en pleno golpe, los pies acompañan el desplazamiento: camina hacia adelante o atrás, o pasos laterales, al ritmo de lo que avanza
                if (clipFinal == x.reposo) { clipFinal = Pasos(x, vel, dt, out rapidez); }
                anim.Reproducir(clipFinal, rapidez);
            }

            // peso del brazo que para: sube un poco antes del golpe, se sostiene y baja
            for (int i = 0; i < 2; i++)
            {
                float w = 0f;
                if (fase == Fase.Intercambio && i != atacante && !respuestaEsGolpe)
                {
                    float a = tContacto;
                    w = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a - 0.32f, a - 0.1f, tFase)) * (1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a + 0.12f, a + 0.4f, tFase)));
                }
                l[i].ik = Mathf.MoveTowards(l[i].ik, w, 8f * dt);
            }
        }

        /// Elige el clip de pasos según hacia dónde y a qué velocidad se mueve (en metros por segundo); si casi no se mueve, la guardia.
        /// Velocidades de los clips (medidas): caminar adelante 0,63; caminar atrás 1,03; lateral derecho 1,18; lateral izquierdo 1,06.
        string Pasos(Luchador x, Vector3 vel, float dt, out float rapidez)
        {
            rapidez = 1f;
            vel.y = 0;
            var f = x.ejeAdelante; var der = Vector3.Cross(Vector3.up, f);
            float adelante = Vector3.Dot(vel, f), lado = Vector3.Dot(vel, der);
            string elegido;
            if (vel.magnitude < 0.12f) elegido = x.reposo;
            else if (Mathf.Abs(adelante) >= Mathf.Abs(lado)) elegido = adelante > 0 ? "EsgrimaCamina1" : "EsgrimaCamina2";
            else elegido = lado > 0 ? "EsgrimaLateral1" : "EsgrimaLateral2";
            // histéresis: un clip de pasos se mantiene al menos 0,3 s
            if (elegido != x.pasos && Time.time - x.tPasos < 0.3f && x.pasos != "") elegido = x.pasos;
            else if (elegido != x.pasos) { x.pasos = elegido; x.tPasos = Time.time; }
            switch (elegido)
            {
                case "EsgrimaCamina1": rapidez = Mathf.Clamp(Mathf.Abs(adelante) / 0.63f, 0.7f, 2.4f); break;
                case "EsgrimaCamina2": rapidez = Mathf.Clamp(Mathf.Abs(adelante) / 1.03f, 0.7f, 2.4f); break;
                case "EsgrimaLateral1": case "EsgrimaLateral2": rapidez = Mathf.Clamp(Mathf.Abs(lado) / 1.1f, 0.7f, 2.2f); break;
            }
            return elegido;
        }

        // ---------------- la parada: el brazo del sable va al encuentro de la hoja ----------------

        void LateUpdate()
        {
            if (fase != Fase.Intercambio) return;
            var def = l[1 - atacante]; var atk = l[atacante];
            if (def.ik < 0.01f || def.superior == null || atk.mano == null) return;

            // hoja del que ataca, en vivo: de su mano hacia adelante
            var atkDir = (atk.mano.position - atk.antebrazo.position).normalized;
            var punto = atk.mano.position + atkDir * MEDIA_HOJA;
            // la parada: hoja en diagonal hacia arriba, cruzando el golpe; la mano queda abajo y a la derecha del punto
            var f = def.ejeAdelante; var der = Vector3.Cross(Vector3.up, f);
            var dirParada = (Vector3.up * 0.8f - der * 0.45f + f * 0.2f).normalized;
            var muneca = punto - dirParada * MEDIA_HOJA * 0.8f;
            var polo = (Vector3.down * 0.7f + der * 0.7f).normalized;
            DosHuesos(def.superior, def.antebrazo, def.mano, muneca, polo, def.ik);
        }

        /// Lleva la muneca (mano) a 'objetivo' doblando el brazo (hombro, codo, muneca) con la ley de los cosenos; 'polo' dice hacia dónde apunta el codo.
        static void DosHuesos(Transform superior, Transform antebrazo, Transform mano, Vector3 objetivo, Vector3 polo, float peso)
        {
            var S = superior.position; var E = antebrazo.position; var W = mano.position;
            float a = (E - S).magnitude, b = (W - E).magnitude;
            var haciaObjetivo = objetivo - S;
            float d = Mathf.Clamp(haciaObjetivo.magnitude, 0.05f, (a + b) * 0.999f);
            var dir = haciaObjetivo.normalized;
            float along = (a * a - b * b + d * d) / (2f * d);
            float h = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            var perp = (polo - dir * Vector3.Dot(polo, dir)).normalized;
            var codoNuevo = S + dir * along + perp * h;
            var q1 = Quaternion.FromToRotation(E - S, codoNuevo - S);
            superior.rotation = Quaternion.Slerp(Quaternion.identity, q1, peso) * superior.rotation;
            var E2 = antebrazo.position; var W2 = mano.position;
            var meta = S + dir * d;
            var q2 = Quaternion.FromToRotation(W2 - E2, meta - E2);
            antebrazo.rotation = Quaternion.Slerp(Quaternion.identity, q2, peso) * antebrazo.rotation;
        }
    }
}
