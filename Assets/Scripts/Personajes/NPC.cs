using UnityEngine;

namespace Argentina1860
{
    /// Personaje con el que se puede hablar. Lo que hace por su cuenta (rutina, miedo, saludos) está en Conducta.
    [RequireComponent(typeof(ModeloPersonaje))]
    public class NPC : MonoBehaviour
    {
        ModeloPersonaje modelo;
        float fase;

        /// Todos los personajes con nombre que hay en el mundo.
        public static readonly System.Collections.Generic.List<NPC> Todos = new System.Collections.Generic.List<NPC>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Limpiar() { Todos.Clear(); RutinasActivas = true; }
        void OnEnable() { if (Application.isPlaying && !Todos.Contains(this)) Todos.Add(this); }
        void OnDisable() { Todos.Remove(this); }

        /// Con false todos vuelven a quedarse parados en su lugar (para probar o para una escena armada).
        public static bool RutinasActivas = true;
        public Conducta Conducta { get; private set; }
        bool actuo;

        /// Murió (flecha, por ahora): cae, no se mueve ni se puede hablar con él.
        public bool Muerto { get; private set; }

        int golpes, aguante;
        float tHerido, empuje; Vector3 dirEmpuje; string clipHerido;

        /// Un flechazo: aguanta 2 o 3 (según la persona); cada uno lo sacude y lo empuja un poco hacia atrás, y el último lo tira. Devuelve true si murió.
        public bool Herir(Vector3 dir, Vector3 punto)
        {
            if (Muerto) return true;
            if (aguante == 0) aguante = 2 + (Mathf.Abs(name.GetHashCode()) % 2);
            golpes++;
            dir.y = 0; dir = dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward;
            Polvora.Sangre(punto, dir, transform.position + dir * 0.4f);
            if (golpes >= aguante) { Matar(dir); return true; }
            Sucesos.Avisar(TipoSuceso.Herida, transform.position, Presencia.Pos, transform);
            // el golpe lo sacude: se da vuelta hacia donde le pegaron y se tambalea
            transform.rotation = Quaternion.LookRotation(-dir);
            clipHerido = "EsgrimaGolpe" + Random.Range(1, 4);
            tHerido = 0.8f; empuje = 1f; dirEmpuje = dir;
            return false;
        }

        public void Matar(Vector3 dir)
        {
            if (Muerto) return;
            Muerto = true;
            Sucesos.Avisar(TipoSuceso.Muerte, transform.position, Presencia.Pos, transform);
            dir.y = 0; dir = dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward;
            transform.rotation = Quaternion.LookRotation(-dir);   // de espaldas a donde viene el tiro: cae hacia atrás
            if (golpes == 0) Polvora.Sangre(transform.position + Vector3.up * 1.3f, dir, transform.position + dir * 0.4f);
            empuje = 1f; dirEmpuje = dir;
        }

        /// Está adentro de su casa, durmiendo: no se lo ve, no se le habla y no oye. Sale solo a la mañana (Conducta) o cuando otro sistema lo llama.
        public bool Adentro
        {
            get => adentro;
            set
            {
                if (adentro == value) return;
                adentro = value;
                foreach (Transform h in transform) h.gameObject.SetActive(!value);
                var c = GetComponent<Collider>(); if (c != null) c.enabled = !value;
                if (value) dicho = null;
            }
        }
        bool adentro;

        /// Lo manda a un lugar (ver Conducta.Mandar), aunque todavía no haya empezado su rutina.
        public void Mandar(Vector3 a, Vector3 mira, System.Action fin, bool ligero = false)
        {
            if (Conducta == null) Conducta = new Conducta(this);
            Conducta.Mandar(a, mira, fin, ligero);
        }

        public ModeloPersonaje Modelo => modelo != null ? modelo : (modelo = GetComponent<ModeloPersonaje>());
        public FichaPersonaje Ficha => Modelo.ficha;
        public string Nombre => Ficha != null ? Ficha.nombre : name;
        public string[] Lineas => Ficha != null && Ficha.lineas != null && Ficha.lineas.Length > 0 ? Ficha.lineas : new[] { "..." };
        /// Altura de la etiqueta con el nombre, sobre la cabeza.
        public float AltoEtiqueta => 2.3f * Modelo.Escala;

        void Start()
        {
            fase = Random.value * 10;
            Pisadas.Registrar(transform, 0.4f);
        }

        // lo que dice por su cuenta un personaje que maneja otro sistema (los de la mesa de truco); los demás hablan desde Conducta
        string dicho; float tDicho, durDicho;
        public void Decir(string s) { dicho = s; tDicho = durDicho = 2f + (s != null ? s.Length : 0) * 0.05f; }
        /// La frase que se ve sobre él, y cuánto se ve (0 a 1).
        public string Frase => dicho ?? Conducta?.Frase;
        public float FraseVisible => dicho != null ? Mathf.Clamp01(Mathf.Min((durDicho - tDicho) / 0.25f, tDicho / 0.5f)) : Conducta != null ? Conducta.FraseVisible : 0f;

        /// Lo mueve otro sistema (por ejemplo Pascual, que camina junto a su carreta): no gira hacia el jugador.
        public bool ControladoAfuera { get; set; }

        /// conRutina: hace su vida (por ahora solo en el pago; en Buenos Aires siguen en su lugar). leHablan: hay un diálogo o una charla abierta con él.
        public void Actualizar(float dt, Vector3 jugador, bool conRutina = false, bool leHablan = false)
        {
            actuo = false;
            if (dicho != null && (tDicho -= dt) <= 0f) dicho = null;
            if (empuje > 0f)
            {
                // el golpe lo echa unos pasos hacia atrás, rápido y frenando
                transform.position += dirEmpuje * (empuje * (Muerto ? 2.2f : 1.4f) * dt);
                empuje = Mathf.Max(0f, empuje - dt * 2.2f);
            }
            if (Muerto)
            {
                var am = Modelo.Anim;
                // cae enseguida: el clip de muerte va más rápido que el normal
                if (am != null && am.HayClip("EsgrimaMuerte1")) am.Reproducir("EsgrimaMuerte1", 1.8f);
                else transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.AngleAxis(-88f, transform.right) * Quaternion.LookRotation(transform.forward), Mathf.Min(1, dt * 8));
                return;
            }
            if (tHerido > 0f)
            {
                tHerido -= dt;
                var ah = Modelo.Anim;
                if (ah != null && ah.HayClip(clipHerido)) { ah.Reproducir(clipHerido, 1.5f); return; }
            }
            if (Adentro && (ControladoAfuera || !conRutina || !RutinasActivas || LlegadaP1.EnCurso)) Adentro = false;   // lo necesita otro sistema
            if (Adentro && !(Conducta != null && Conducta.Despertar())) return;
            if (ControladoAfuera) { Conducta?.Soltar(); return; }
            leHablan |= CamaraDialogo.Interlocutor == transform;
            if (conRutina && RutinasActivas && !LlegadaP1.EnCurso && !Faena.Ocupado)
            {
                if (Conducta == null) Conducta = new Conducta(this);
                if (Conducta.Actualizar(dt, leHablan)) { actuo = !Adentro; return; }
            }
            else Conducta?.Soltar();
            var d = jugador - transform.position;
            d.y = 0;
            // solo se da vuelta hacia el jugador cuando conversa con él (antes todos lo seguían con la vista apenas se acercaba)
            if (CamaraDialogo.Interlocutor == transform && d.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 240f * dt);
            fase += dt * 1.2f;
            var anim = Modelo.Anim;
            if (anim != null && CamaraDialogo.Interlocutor == transform) anim.Conversar(Time.time, CamaraDialogo.HablaElOtro);   // gesticula y se acomoda
            else anim?.Animar(fase, 0);
        }

        void LateUpdate() { if (actuo && !Muerto && tHerido <= 0f) Conducta.Cabeza(Time.deltaTime); }
    }
}
