using UnityEngine;

namespace Argentina1860
{
    public partial class Fauna
    {
        /// ¿Hay un animal muerto (sin faenar) a menos de <paramref name="r"/> metros? Devuelve su especie. Con <paramref name="faenar"/> lo saca del mundo (queda faenado para siempre).
        public Vector3 UltimoCadaver;

        /// Vida de cada especie: un golpe de puño no mata a una vaca, el cuchillo tarda, el sable y el arco pegan fuerte.
        static float VidaMaxima(string esp)
        {
            switch (esp)
            {
                case "vaca": return 70f; case "venado": return 40f; case "puma": return 45f; case "nandu": return 28f;
                case "oveja": case "perro": return 25f; case "carpincho": return 30f;
                case "zorro": case "peludo": return 14f; case "coipo": return 12f; case "vizcacha": return 10f;
                default: return 6f;
            }
        }

        /// Cuando matan a un animal, los de su manada (o de su especie, cerca) se ponen furiosos y embisten a quien fue. Las aves que vuelan no.
        static readonly string[] BRAVOS = { "vaca", "puma", "carpincho", "nandu" };
        void EnfurecerManada(Animal muerto)
        {
            // solo pelean los que en la vida real se plantan (y no más de tres); venados, ovejas y bichos chicos disparan
            var c = new Vector2(muerto.x, muerto.z); int van = 0;
            Sucesos.Avisar(TipoSuceso.Animal, muerto.G.position, Presencia.Pos, muerto.G);
            foreach (var o in animales)
            {
                if (o == muerto || o.muerto || o.escondido || o.vuelo > 0 || o.G == null) continue;
                if (System.Array.IndexOf(BRAVOS, o.esp) < 0 || van >= 3) continue;
                bool mismaManada = muerto.manada != null && o.manada == muerto.manada;
                bool cerca = o.esp == muerto.esp && Vector2.Distance(new Vector2(o.x, o.z), c) < 32f;
                if (mismaManada || cerca) { o.furia = 30f; van++; }
            }
        }
        public bool CadaverCerca(Vector3 p, float r, out string especie, bool faenar = false)
        {
            especie = null; Animal mejor = null; float md = r;
            foreach (var an in animales)
            {
                if (!an.muerto || an.faenado || an.G == null) continue;
                var c = an.G.position;
                float d = new Vector2(c.x - p.x, c.z - p.z).magnitude;
                if (d < md) { md = d; mejor = an; }
            }
            if (mejor == null) return false;
            especie = mejor.esp; UltimoCadaver = mejor.G.position;
            if (faenar)
            {
                mejor.faenado = true; mejor.escondido = true;
                osamentas.Remove(mejor);
                mejor.G.gameObject.SetActive(false);
            }
            return true;
        }

        /// Puntos al pecho de los animales vivos (para la ayuda de puntería del arco).
        public System.Collections.Generic.IEnumerable<Vector3> BlancosVivos()
        {
            foreach (var an in animales)
                if (!an.muerto && !an.escondido && an.vuelo <= 0 && an.G != null) yield return an.G.position + Vector3.up * 0.9f;
        }

        /// Una flecha que pasa de <paramref name="a"/> a <paramref name="b"/> (mundo Unity): si toca a un animal vivo, lo mata (cae de costado, sangra y
        /// la manada entra en pánico). Devuelve el animal alcanzado (su transform) o null.
        public Transform Flechazo(Vector3 a, Vector3 b, Vector3 dir, out Vector3 punto, float dano = 25f)
        {
            punto = b;
            foreach (var an in animales)
            {
                if (an.muerto || an.escondido || an.vuelo > 0 || an.G == null) continue;
                float r = (RCOL.TryGetValue(an.esp, out var rc) ? rc : 0.45f) + 0.2f;
                var c = an.G.position;
                for (int i = 0; i <= 4; i++)
                {
                    var p = Vector3.Lerp(a, b, i / 4f);
                    var d = new Vector2(p.x - c.x, p.z - c.z);
                    if (d.magnitude > r || p.y < c.y - 0.2f || p.y > c.y + 1.7f) continue;
                    if (an.vida < 0) an.vida = VidaMaxima(an.esp);
                    an.vida -= dano;
                    if (an.vida > 0)
                    {
                        // herido pero vivo: sangra, la manada se alborota y él mismo embiste (si no vuela)
                        Polvora.Sangre(p, dir, new Vector3(p.x, Terreno.Altura(p) + 0.05f, p.z));
                        Espantar(an.manada, an.P, new Vector2(a.x, -a.z), 3f);
                        EnfurecerManada(an); an.m.Golpeado();
                        if (System.Array.IndexOf(BRAVOS, an.esp) >= 0) an.furia = 30f;
                        else { an.susto = 6f; an.sustoEspera = 0f; an.huidaDe = new Vector2(a.x, -a.z); an.confianza = 0f; }
                        punto = p;
                        return an.G;
                    }
                    an.muerto = true; an.muertoT = 0; an.estado = "muerto";
                    Espantar(an.manada, an.P, new Vector2(a.x, -a.z), 4f);
                    osamentas.Add(an);
                    EnfurecerManada(an);   // la manada defiende al que cayó
                    Polvora.Sangre(p, dir, new Vector3(p.x, Terreno.Altura(p) + 0.05f, p.z));
                    punto = p;
                    return an.G;
                }
            }
            return null;
        }
    }
}
