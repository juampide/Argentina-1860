using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Casa de campo armada por código (casa() de campo.js): muro de adobe o encalado, techo de paja o teja a dos aguas,
    /// puerta, ventanas con postigos, galería opcional y estado de ruina. Se cambian los valores y se rearma sola.
    /// El frente (puerta) mira hacia -Z local.
    /// </summary>
    public class Casa : ProceduralBase
    {
        public enum Pared { Adobe, Blanco }
        public enum TipoTecho { Paja, Teja }

        [Header("Medidas (metros)")]
        [Min(1)] public float ancho = 7;
        [Min(1)] public float largo = 5;
        [Min(1)] public float alto = 2.6f;
        [Tooltip("Altura de la cumbrera sobre el muro. Con paja se fuerza a 2,2 m si es menor a 2.")]
        [Min(0.3f)] public float caida = 1.6f;

        [Header("Materiales y forma")]
        public Pared pared = Pared.Adobe;
        public TipoTecho techo = TipoTecho.Paja;
        public bool puerta = true;
        public bool galeria;
        public bool ruina;

        static Vector3 v(float x, float y, float z) => new Vector3(x, y, z);

        /// Material de las ventanas: se encienden de noche (si no existe en MaterialesMundo, se usa el oscuro).
        public static string Ventana() => MaterialesMundo.Instancia != null && MaterialesMundo.Instancia.Buscar("ventana") != null ? "ventana" : "oscuro";

        protected override void Construir(Transform raiz)
        {
            float w = ancho, l = largo, h = alto, rise = caida;
            string mPared = pared == Pared.Adobe ? "adobe" : "blanco";
            string mTecho = techo == TipoTecho.Paja ? "paja" : "teja";
            if (ruina) { Ruina(raiz, w, l, h, Mathf.Max(rise, 1.6f), mPared, mTecho); return; }
            var n = new Nodo("casa");

            int sem = Semilla; const float e = 0.42f, PW = 1.05f, PH = 1.95f, VW = 0.72f, VH = 0.8f, VY = 1.12f;
            bool vent = w > 5; float vx = w * 0.3f;
            var vanos = new System.Collections.Generic.List<Rect>();
            if (puerta) vanos.Add(new Rect(-PW / 2, 0, PW, PH));
            if (vent) foreach (var sx in new[] { -1f, 1f }) vanos.Add(new Rect(sx * vx - VW / 2, VY, VW, VH));
            float gasto = pared == Pared.Adobe ? 0.035f : 0.018f;
            // cuatro muros de verdad, con sus vanos; los costados se meten entre el frente y el fondo
            n.Pieza(Obra.Muro(w, h, e, sem, vanos.ToArray(), gasto), mPared, v(0, 0, l / 2 - e / 2));
            n.Pieza(Obra.Muro(w, h, e, sem + 1, null, gasto), mPared, v(0, 0, -l / 2 + e / 2), v(0, Mathf.PI, 0));
            foreach (var sx in new[] { -1f, 1f }) n.Pieza(Obra.Muro(l - e, h, e, sem + 2 + (int)sx, null, gasto), mPared, v(sx * (w / 2 - e / 2), 0, 0), v(0, sx * Mathf.PI / 2, 0));
            n.Pieza(Geo.Caja(w - e * 2 - 0.05f, h - 0.05f, l - e * 2 - 0.05f), "#1b140e", v(0, h / 2, 0));   // penumbra de adentro
            if (pared == Pared.Adobe) Horcones(n, w, h, l, sem);

            if (techo == TipoTecho.Paja && rise < 2) rise = 2.2f;
            float lg = Mathf.Max(w, l), an = Mathf.Min(w, l);
            var tm = n.Hijo("techo", v(0, h, 0));
            if (w > l) tm.rot = v(0, Mathf.PI / 2, 0);
            if (techo == TipoTecho.Paja)
            {
                Obra.TechoPaja(tm, an, lg, rise, sem);
                foreach (var sz in new[] { -1f, 1f }) tm.Pieza(Obra.Mojinete(an - 0.1f, rise + 0.1f, 0.3f), mPared, v(0, -0.02f, sz * (lg / 2 - 0.22f)));
            }
            else Obra.TechoTeja(tm, an, lg, rise, sem, 0.5f, mTecho, mPared);

            float zf = l / 2 - 0.12f;
            if (puerta) { Obra.Puerta(n, PW, PH, v(0, 0, zf - 0.06f), sem + 5); n.Pieza(Obra.Tabla(PW + 0.5f, 0.12f, 0.6f, sem + 9), "piedra", v(0, 0.03f, l / 2 + 0.2f)); }
            if (vent) foreach (var sx in new[] { -1f, 1f }) Obra.Ventana(n, VW, VH, v(sx * vx, VY, l / 2 - 0.02f), sem + 60 + (int)sx * 7);

            if (galeria)
            {
                float gz = l / 2 + 1.9f;
                int nP = Mathf.Max(1, Conv.RoundJS(w / 2.6f)); if (puerta && nP % 2 == 0) nP--;   // vanos impares: ningún poste delante de la puerta
                for (int k = 0; k <= nP; k++)
                {
                    float px = -w / 2 + k * (w / nP);
                    n.Pieza(Obra.Palo(v(px, -0.2f, gz), v(px, h + 0.02f, gz), 0.12f, 0.095f, sem + 300 + k), "madera", Vector3.zero);
                }
                n.Pieza(Obra.Palo(v(-w / 2 - 0.35f, h + 0.08f, gz), v(w / 2 + 0.35f, h + 0.08f, gz), 0.1f, 0.09f, sem + 340), "madera", Vector3.zero);
                int nc = Mathf.RoundToInt(w / 0.7f);
                for (int k = 0; k <= nc; k++) { float px = -w / 2 + k * w / nc; n.Pieza(Obra.Palo(v(px, h + 0.42f, l / 2 - 0.3f), v(px, h + 0.12f, gz + 0.35f), 0.05f, 0.045f, sem + 350 + k, 6), "madera", Vector3.zero); }
                n.Pieza(Obra.Muro(w + 0.8f, 2.75f, 0.2f, sem + 8, null, 0.05f, 0, 1.9f), mTecho == "teja" ? "paja" : mTecho, v(0, h + 0.15f, gz + 0.42f), v(-Mathf.PI / 2 + 0.115f, 0, 0));
            }

            n.Instanciar(raiz, Registrar);
            Colision(raiz, new Vector3(0, h / 2, 0), new Vector3(w + 0.4f, h, l + 0.4f));
        }

        /// Rancho abandonado: muros desmoronados (el del fondo casi en el suelo), el techo caído con la cumbrera
        /// quebrada y algunos tirantes a la vista, un pedazo de quincho todavía colgando y adobes tirados alrededor.
        void Ruina(Transform raiz, float w, float l, float h, float rise, string mPared, string mTecho)
        {
            var n = new Nodo("ruina");
            float R(double i) => MapaPago.Hs(i * 3.7 + w * 13 + l * 7);
            const float e = 0.42f;   // espesor del muro de adobe
            string crudo = mPared == "adobe" ? "adobe_crudo" : mPared;   // sin revoque: se ven los ladrillos de barro
            // cada muro en tramos de 0,8 m con la parte de arriba despareja
            void Muro(float x0, float z0, float x1, float z1, float alto, int sem, float hueco = -1)
            {
                float largoM = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));
                int tramos = Mathf.Max(1, Mathf.RoundToInt(largoM / 0.8f));
                float ang = Mathf.Atan2(z1 - z0, x1 - x0);
                for (int i = 0; i < tramos; i++)
                {
                    float t = (i + 0.5f) / tramos;
                    if (hueco >= 0 && Mathf.Abs(t - hueco) < 0.12f) continue;   // la puerta (o el boquete)
                    float hh = alto * (0.55f + 0.45f * R(sem * 31 + i)) * (1 - 0.35f * Mathf.Abs(t - 0.5f) * R(sem + 99));
                    if (R(sem * 17 + i * 3) < 0.12f) hh *= 0.35f;   // un boquete
                    var c = v(Mathf.Lerp(x0, x1, t), hh / 2, Mathf.Lerp(z0, z1, t));
                    n.Pieza(Obra.Muro(largoM / tramos + 0.06f, hh, e, sem * 40 + i, null, 0.06f, 0.35f, 2.2f, 0.25f), crudo, c - v(0, hh / 2, 0), v(0, -ang, 0));
                }
            }
            float hw = w / 2, hl = l / 2;
            Muro(-hw, hl, hw, hl, h, 1, 0.5f);           // frente, con la puerta
            Muro(-hw, -hl, hw, -hl, h * 0.35f, 2);       // fondo: casi en el suelo
            Muro(-hw, -hl, -hw, hl, h * 0.9f, 3);
            Muro(hw, -hl, hw, hl, h * 0.7f, 4);
            // cumbrera quebrada: una punta sobre el muro de un costado y la otra clavada adentro
            float cima = h + rise * 0.6f;
            Tirante(n, v(-hw + 0.2f, cima, 0), v(hw * 0.35f, 0.6f, -hl * 0.2f), 0.14f);
            for (int i = 0; i < 4; i++)
            {
                float x = -hw + 0.6f + i * (w - 1.2f) / 3;
                if (R(i + 40) < 0.3f) continue;
                float caidaT = R(i + 50) * 1.6f;
                Tirante(n, v(x, h * 0.85f, hl), v(x + (R(i + 60) - 0.5f) * 0.8f, Mathf.Max(0.4f, cima - caidaT - x * 0.15f), 0), 0.08f);
            }
            // el pedazo de quincho que queda, colgando torcido sobre el frente
            var q = n.Hijo("quincho", v(-hw * 0.35f, h * 0.9f, hl * 0.45f));
            q.rot = v(0.55f, 0.15f, 0.12f);
            q.Pieza(Obra.Muro(w * 0.55f, l * 0.55f, 0.2f, 77, null, 0.07f, 0.3f, 1.9f, 0.25f), mTecho, v(0, 0, l * 0.27f), v(-Mathf.PI / 2, 0, 0));
            // adobes y terrones tirados
            for (int i = 0; i < 14; i++)
            {
                float ang = R(i + 70) * Mathf.PI * 2, r = Mathf.Max(hw, hl) * (0.6f + R(i + 80) * 0.7f);
                float s = 0.3f + R(i + 90) * 0.35f;
                n.Pieza(Obra.Canto(s * 0.62f, i + 5), crudo, v(Mathf.Cos(ang) * r, s * 0.25f, Mathf.Sin(ang) * r), v(R(i + 100) * 0.5f, ang, R(i + 110) * 0.5f));
            }
            n.Instanciar(raiz, Registrar);
            Colision(raiz, new Vector3(0, h * 0.4f, 0), new Vector3(w + 0.2f, h * 0.8f, l + 0.2f));
        }

        static void Tirante(Nodo n, Vector3 a, Vector3 b, float grueso)
        {
            n.Pieza(Obra.Palo(a, b, grueso * 0.6f, grueso * 0.5f, (int)(a.x * 31 + b.z * 17) & 255), "madera", Vector3.zero);
        }

        /// Número propio de cada casa según dónde está: dos ranchos iguales no salen calcados.
        int Semilla => Mathf.Abs(Mathf.RoundToInt(transform.position.x * 3 + transform.position.z * 7)) % 997;

        /// Horcones (postes de palo) en las esquinas y una vara atada a media altura, como en los ranchos de la campaña.
        static void Horcones(Nodo n, float w, float h, float l, int sem)
        {
            foreach (var sx in new[] { -1f, 1f })
                foreach (var sz in new[] { -1f, 1f })
                    n.Pieza(Obra.Palo(v(sx * (w / 2 + 0.03f), -0.2f, sz * (l / 2 + 0.03f)), v(sx * (w / 2 - 0.02f), h + 0.12f, sz * (l / 2 - 0.02f)), 0.11f, 0.085f, sem + 200 + (int)(sx * 2 + sz)), "madera", Vector3.zero);
            foreach (var sz in new[] { -1f, 1f }) n.Pieza(Obra.Palo(v(-w / 2 - 0.4f, h - 0.03f, sz * (l / 2 - 0.02f)), v(w / 2 + 0.4f, h - 0.03f, sz * (l / 2 - 0.02f)), 0.085f, 0.075f, sem + 210 + (int)sz), "madera", Vector3.zero);
        }
    }
}
