using System.Collections.Generic;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// Piezas de construcción con forma de hechas a mano, para casas, cercos y torres: muros de adobe con panza y bordes gastados,
    /// quincho de paja grueso y desflecado, tejas curvas, palos torcidos y tablas desparejas. Todo en el espacio del prototipo (el frente es +z)
    /// y con UV en metros. El mismo número de semilla da siempre la misma forma.
    /// </summary>
    public static class Obra
    {
        static Vector3 v(float x, float y, float z) => new Vector3(x, y, z);
        public static float R(double i) => MapaPago.Hs(i * 1.913 + 5.7);

        /// Ruido suave de -1 a 1 en el espacio.
        public static float Ruido(Vector3 p, float f)
        {
            p *= f;
            float a = Mathf.PerlinNoise(p.x + 31.7f + p.z * 0.71f, p.y + 11.3f), b = Mathf.PerlinNoise(p.z + 57.1f - p.y * 0.53f, p.x * 0.6f + 83.9f);
            return Mathf.Clamp(a + b - 1f, -1f, 1f);
        }

        /// Marcas de una grilla: repartidas cada "paso", más los bordes de los vanos.
        static float[] Marcas(float a, float b, float paso, IEnumerable<float> fijas)
        {
            var l = new List<float> { a, b };
            foreach (var f in fijas) if (f > a + 0.02f && f < b - 0.02f) l.Add(f);
            l.Sort();
            var r = new List<float>();
            for (int i = 0; i + 1 < l.Count; i++)
            {
                if (l[i + 1] - l[i] < 0.004f) continue;
                int n = Mathf.Max(1, Mathf.RoundToInt((l[i + 1] - l[i]) / paso));
                for (int k = 0; k < n; k++) r.Add(Mathf.Lerp(l[i], l[i + 1], (float)k / n));
            }
            r.Add(b);
            return r.ToArray();
        }

        /// <summary>Muro de barro a lo largo de x (centrado), de alto h y espesor e. Los vanos (x, y, ancho, alto; x del borde izquierdo) quedan abiertos con su mocheta.
        /// "gasto" es cuánto se desgasta la forma; "corona" cuánto se despareja el borde de arriba (0 si lleva techo).</summary>
        public static Geo Muro(float w, float h, float e, int semilla, Rect[] vanos = null, float gasto = 0.035f, float corona = 0, float esc = 2.4f, float paso = 0.38f)
        {
            var g = new Geo().Suave();
            vanos ??= new Rect[0];
            var fx = new List<float>(); var fy = new List<float>();
            foreach (var q in vanos) { fx.Add(q.xMin); fx.Add(q.xMax); fy.Add(q.yMin); fy.Add(q.yMax); }
            var xs = Marcas(-w / 2, w / 2, paso, fx); var ys = Marcas(0, h, paso, fy);
            bool Hueco(float x, float y) { foreach (var q in vanos) if (x > q.xMin && x < q.xMax && y > q.yMin && y < q.yMax) return true; return false; }
            var des = v(semilla * 3.17f, semilla * 1.31f, semilla * 2.03f);
            Vector3 P(float x, float y, float z)
            {
                var p = v(x, y, z);
                float s = Mathf.Sign(z), borde = 1;
                foreach (var q in vanos) if (x > q.xMin - 0.05f && x < q.xMax + 0.05f && y > q.yMin - 0.05f && y < q.yMax + 0.05f) borde = 0.35f;
                float panza = 0.05f * Mathf.Pow(1 - y / h, 2);                                        // más ancho al pie
                p.z += s * (panza + gasto * borde * (Ruido(p + des, 0.9f) + 0.5f * Ruido(p + des, 2.6f)));
                if (corona > 0) p.y += corona * (y / h) * (Ruido(v(x, 0, 0) + des, 0.55f) - 0.35f + 0.6f * Mathf.Min(0, Ruido(v(x, 3, 0) + des, 1.9f)));
                if (Mathf.Abs(x) > w / 2 - 0.01f) p.x += Mathf.Sign(x) * (panza * 0.6f + gasto * 0.4f * Ruido(v(0, y, 9) + des, 1.7f));
                return p;
            }
            float k0 = 1 / esc, du = R(semilla) * 3, dv = R(semilla + 0.5) * 3;
            void Cara(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                var o = new Vector2(du, dv); g.QuadUV(a, b, c, d, ua * k0 + o, ub * k0 + o, uc * k0 + o, ud * k0 + o);
            }
            float m = e / 2;
            for (int i = 0; i + 1 < xs.Length; i++)
                for (int j = 0; j + 1 < ys.Length; j++)
                {
                    float x0 = xs[i], x1 = xs[i + 1], y0 = ys[j], y1 = ys[j + 1];
                    if (Hueco((x0 + x1) / 2, (y0 + y1) / 2)) continue;
                    Cara(P(x0, y0, m), P(x1, y0, m), P(x1, y1, m), P(x0, y1, m), new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1));
                    Cara(P(x1, y0, -m), P(x0, y0, -m), P(x0, y1, -m), P(x1, y1, -m), new Vector2(-x1, y0), new Vector2(-x0, y0), new Vector2(-x0, y1), new Vector2(-x1, y1));
                    // cantos: donde el muro se corta (puntas, corona y bordes de los vanos)
                    bool izq = i == 0 || Hueco((xs[i - 1] + x0) / 2, (y0 + y1) / 2), der = i + 2 == xs.Length || Hueco((x1 + xs[i + 2]) / 2, (y0 + y1) / 2);
                    bool arr = j + 2 == ys.Length || Hueco((x0 + x1) / 2, (y1 + ys[j + 2]) / 2), aba = j > 0 && Hueco((x0 + x1) / 2, (ys[j - 1] + y0) / 2);
                    if (izq) Cara(P(x0, y0, -m), P(x0, y0, m), P(x0, y1, m), P(x0, y1, -m), new Vector2(0, y0), new Vector2(e, y0), new Vector2(e, y1), new Vector2(0, y1));
                    if (der) Cara(P(x1, y0, m), P(x1, y0, -m), P(x1, y1, -m), P(x1, y1, m), new Vector2(0, y0), new Vector2(e, y0), new Vector2(e, y1), new Vector2(0, y1));
                    if (arr) Cara(P(x0, y1, m), P(x1, y1, m), P(x1, y1, -m), P(x0, y1, -m), new Vector2(x0, 0), new Vector2(x1, 0), new Vector2(x1, e), new Vector2(x0, e));
                    if (aba) Cara(P(x0, y0, -m), P(x1, y0, -m), P(x1, y0, m), P(x0, y0, m), new Vector2(x0, 0), new Vector2(x1, 0), new Vector2(x1, e), new Vector2(x0, e));
                }
            return g;
        }

        /// Punta de muro (mojinete): triángulo grueso de base w y alto h, apoyado en y = 0, a lo largo de x.
        public static Geo Mojinete(float w, float h, float e, float esc = 2.4f)
        {
            var g = new Geo(); float m = e / 2, k = 1 / esc; Vector3 a = v(-w / 2, 0, m), b = v(w / 2, 0, m), c = v(0, h, m); var z = v(0, 0, e);
            g.TriUV(a, b, c, new Vector2(a.x, 0) * k, new Vector2(b.x, 0) * k, new Vector2(0, h) * k);
            g.TriUV(b - z, a - z, c - z, new Vector2(a.x, 0) * k, new Vector2(b.x, 0) * k, new Vector2(0, h) * k);
            return g;
        }

        /// Palo torcido de a hasta b (radio r0 abajo y r1 arriba), con nudos y las puntas cortadas. La veta corre a lo largo.
        public static Geo Palo(Vector3 a, Vector3 b, float r0, float r1, int semilla, int lados = 8, float torcido = 1)
        {
            var g = new Geo { suave = true, uvFija = true };
            var d = b - a; float L = d.magnitude; if (L < 0.01f) return g;
            var q = Quaternion.FromToRotation(Vector3.up, d / L);
            int n = Mathf.Clamp(Mathf.CeilToInt(L / 0.45f), 1, 14);
            float rm = (r0 + r1) / 2, comba = Mathf.Min(rm * 0.9f, L * 0.02f) * torcido, giro = R(semilla) * 6.28f;
            Vector3 P(int i, int s)
            {
                float t = (float)i / n, ang = (float)(s % lados) / lados * Mathf.PI * 2 + giro;
                float r = Mathf.Lerp(r0, r1, t) * (1 + 0.16f * (R(semilla * 7 + i * 3.1 + s % lados) - 0.5f) + 0.1f * Mathf.Sin(ang * 2 + semilla + t * 2));
                var c = v(Mathf.Sin(t * Mathf.PI) * comba * Mathf.Cos(giro) + Mathf.Sin(t * 7 + semilla) * comba * 0.25f, L * t, Mathf.Sin(t * Mathf.PI) * comba * Mathf.Sin(giro) + Mathf.Cos(t * 6 + semilla) * comba * 0.25f);
                return a + q * (c + v(Mathf.Sin(ang) * r, 0, Mathf.Cos(ang) * r));
            }
            float vuelta = Mathf.Max(0.12f, Mathf.PI * 2 * rm) / 1.1f, u0 = R(semilla + 0.3) * 2, v0 = R(semilla + 0.7) * 2;
            for (int i = 0; i < n; i++)
                for (int s = 0; s < lados; s++)
                {
                    float ua = u0 + vuelta * s / lados, ub = u0 + vuelta * (s + 1) / lados, va = v0 + L * i / n / 1.1f, vb = v0 + L * (i + 1) / n / 1.1f;
                    g.QuadUV(P(i, s), P(i, s + 1), P(i + 1, s + 1), P(i + 1, s), new Vector2(ua, va), new Vector2(ub, va), new Vector2(ub, vb), new Vector2(ua, vb));
                }
            var ca = a; var cb = b;
            for (int s = 0; s < lados; s++)
            {
                Vector2 U(int x) { float ang = (float)x / lados * 6.283f; return new Vector2(u0 + Mathf.Sin(ang) * rm, v0 + Mathf.Cos(ang) * rm); }
                g.TriUV(P(0, s + 1), P(0, s), ca, U(s + 1), U(s), new Vector2(u0, v0));
                g.TriUV(P(n, s), P(n, s + 1), cb, U(s), U(s + 1), new Vector2(u0, v0));
            }
            return g;
        }

        /// Tabla o viga hachada: caja con los cantos matados y un poco despareja, centrada en el origen.
        public static Geo Tabla(float w, float h, float l, int semilla, float despareja = 0.012f)
        {
            var g = new Geo(); float c = Mathf.Min(0.018f, Mathf.Min(w, Mathf.Min(h, l)) * 0.22f);
            var s = v(w, h, l) / 2;
            Vector3 J(int x, int y, int z) { int k = semilla * 11 + (x + 1) * 9 + (y + 1) * 3 + z; float a = Mathf.Min(despareja, 0.12f * Mathf.Min(w, Mathf.Min(h, l))); return v(R(k) - 0.5f, R(k + 0.3) - 0.5f, R(k + 0.6) - 0.5f) * 2 * a; }
            // cada esquina tiene tres vértices, uno por cara
            Vector3 E(int x, int y, int z, int eje)
            {
                var p = v(x * s.x, y * s.y, z * s.z) + J(x, y, z);
                if (eje != 0) p.x -= x * c; if (eje != 1) p.y -= y * c; if (eje != 2) p.z -= z * c; return p;
            }
            void C(Vector3 a, Vector3 b, Vector3 d, Vector3 f) { g.Tri(a, b, d); g.Tri(a, d, f); }
            foreach (int i in new[] { -1, 1 })
            {
                if (i > 0)
                {
                    C(E(1, -1, 1, 0), E(1, -1, -1, 0), E(1, 1, -1, 0), E(1, 1, 1, 0)); C(E(-1, 1, 1, 1), E(1, 1, 1, 1), E(1, 1, -1, 1), E(-1, 1, -1, 1)); C(E(-1, -1, 1, 2), E(1, -1, 1, 2), E(1, 1, 1, 2), E(-1, 1, 1, 2));
                }
                else
                {
                    C(E(-1, -1, -1, 0), E(-1, -1, 1, 0), E(-1, 1, 1, 0), E(-1, 1, -1, 0)); C(E(-1, -1, -1, 1), E(1, -1, -1, 1), E(1, -1, 1, 1), E(-1, -1, 1, 1)); C(E(1, -1, -1, 2), E(-1, -1, -1, 2), E(-1, 1, -1, 2), E(1, 1, -1, 2));
                }
                foreach (int j in new[] { -1, 1 })
                {   // chaflanes a lo largo de z, x, y
                    Cant(E(i, j, 1, 0), E(i, j, -1, 0), E(i, j, -1, 1), E(i, j, 1, 1), i * j > 0);
                    Cant(E(-1, i, j, 1), E(1, i, j, 1), E(1, i, j, 2), E(-1, i, j, 2), i * j < 0);
                    Cant(E(i, -1, j, 2), E(i, 1, j, 2), E(i, 1, j, 0), E(i, -1, j, 0), i * j < 0);
                }
            }
            void Cant(Vector3 a, Vector3 b, Vector3 d, Vector3 f, bool vuelta) { if (vuelta) C(a, b, d, f); else C(f, d, b, a); }
            return g;
        }

        /// <summary>Quincho de paja a dos aguas sobre una casa de ancho a (x) y largo l (z): capas de paja en escalones, aleros gruesos y desflecados,
        /// cumbrera vencida con su caballete atado con varas cruzadas y las puntas de los tirantes a la vista. y = 0 es el borde de arriba del muro.</summary>
        public static void TechoPaja(Nodo n, float a, float l, float alto, int semilla, float vuelo = 0.6f, string paja = "paja", string palo = "madera")
        {
            float hw = a / 2 + vuelo, hl = l / 2 + vuelo * 0.75f, caidaVuelo = alto * vuelo / (a / 2), grueso = 0.24f;
            var des = v(semilla * 1.7f, 0, semilla * 2.9f);
            float Comba(float z) => -0.16f * Mathf.Clamp01(l / 9) * (1 - Mathf.Pow(z / hl, 2)) + 0.05f * Ruido(v(0, 0, z) + des, 0.35f);
            // t: 0 en la cumbrera, 1 en la punta del alero
            float Y(float t, float z) => Mathf.Lerp(alto, -caidaVuelo, t) + Comba(z) * (1 - t * 0.6f) + 0.07f * Mathf.Sin(t * Mathf.PI);
            const int FILAS = 5; int nz = Mathf.Max(6, Mathf.RoundToInt(2 * hl / 0.34f));
            float sl = Mathf.Sqrt(hw * hw + (alto + caidaVuelo) * (alto + caidaVuelo)); const float ESC = 1.9f;
            var g = new Geo().Suave(); var fl = new Geo(); var abajo = new Geo();
            foreach (var s in new[] { -1f, 1f })
            {
                Vector3 P(float t, float z, float alza) { float b = 0.045f * Ruido(v(s * t * 4, 0, z) + des, 1.6f); return v(s * hw * t, Y(t, z) + grueso + alza + b, z); }
                Vector2 U(float t, float z) => new Vector2((z + hl) / ESC + s * 0.37f, (1 - t) * sl / ESC);
                void Q(Geo q, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3) { if (s > 0) q.QuadUV(p0, p1, p2, p3, u0, u1, u2, u3); else q.QuadUV(p3, p2, p1, p0, u3, u2, u1, u0); }
                for (int j = 0; j < nz; j++)
                {
                    float z0 = Mathf.Lerp(-hl, hl, (float)j / nz), z1 = Mathf.Lerp(-hl, hl, (float)(j + 1) / nz);
                    for (int f = 0; f < FILAS; f++)
                    {
                        // cada capa pisa a la de abajo: arranca metida y termina levantada, con el borde desparejo
                        float t0 = (float)f / FILAS, t1a = (f + 1f) / FILAS, t1b = t1a;
                        t1a += 0.05f * (R(semilla + f * 57 + j * 1.3) - 0.3f); t1b += 0.05f * (R(semilla + f * 57 + (j + 1) * 1.3) - 0.3f);
                        float h1 = 0.075f; float tm0 = (t0 + t1a) / 2, tm1 = (t0 + t1b) / 2;
                        Q(g, P(t0, z1, 0), P(t0, z0, 0), P(tm0, z0, h1 * .6f), P(tm1, z1, h1 * .6f), U(t0, z1), U(t0, z0), U(tm0, z0), U(tm1, z1));
                        Q(g, P(tm1, z1, h1 * .6f), P(tm0, z0, h1 * .6f), P(t1a, z0, h1), P(t1b, z1, h1), U(tm1, z1), U(tm0, z0), U(t1a, z0), U(t1b, z1));
                        // canto de la capa
                        float ba = f == FILAS - 1 ? -grueso : -0.03f;
                        Q(fl, P(t1b, z1, h1), P(t1a, z0, h1), P(t1a, z0, ba) - v(s * 0.05f, 0, 0), P(t1b, z1, ba) - v(s * 0.05f, 0, 0), U(t1b, z1), U(t1a, z0), U(t1a, z0) - new Vector2(0, .16f), U(t1b, z1) - new Vector2(0, .16f));
                    }
                    // cara de abajo del quincho
                    Q(abajo, v(s * hw * .97f, Y(.97f, z1), z1), v(s * hw * .97f, Y(.97f, z0), z0), v(0, Y(0, z0), z0), v(0, Y(0, z1), z1), U(1, z1), U(1, z0), U(0, z0), U(0, z1));
                    // flecos del alero
                    for (int k = 0; k < 4; k++)
                    {
                        float z = Mathf.Lerp(z0, z1, (k + R(j * 9 + k + s)) / 4), an = 0.05f + 0.06f * R(j * 5 + k * 3 + s), la = 0.09f + 0.2f * R(j * 7 + k * 11 + s * 2);
                        var p = v(s * hw * (0.985f + 0.03f * R(j + k * 5)), Y(1, z) + 0.06f, z); var pu = p + v(s * (0.02f + 0.05f * R(k * 13 + j)), -la, (R(j * 3 + k) - .5f) * .1f);
                        fl.TriUV(p + v(0, 0, an), p - v(0, 0, an), pu, new Vector2(z, .3f), new Vector2(z + .1f, .3f), new Vector2(z + .05f, 0));
                    }
                }
                // cantos de los dos frentes, gruesos y peinados hacia abajo
                foreach (var e in new[] { -1f, 1f })
                    for (int f = 0; f < 8; f++)
                    {
                        float t0 = f / 8f, t1 = (f + 1) / 8f, z = e * hl;
                        Vector3 A = P(t0, z, .04f), B = P(t1, z, .04f), C = v(s * hw * t1, Y(t1, z) - .05f - .08f * R(f + e * 3 + s), z - e * .05f), D = v(s * hw * t0, Y(t0, z) - .05f - .08f * R(f - 1 + e * 3 + s), z - e * .05f);
                        var ua = U(t0, 0); var ub = U(t1, 0); var uc = ub + new Vector2(.15f, 0); var ud = ua + new Vector2(.15f, 0);
                        if (s * e > 0) fl.QuadUV(D, C, B, A, ud, uc, ub, ua); else fl.QuadUV(A, B, C, D, ua, ub, uc, ud);
                    }
                // tirantes que asoman bajo el alero
                int nt = Mathf.Max(2, Mathf.RoundToInt(l / 0.95f));
                for (int i = 0; i <= nt; i++)
                {
                    float z = Mathf.Lerp(-l / 2 + .12f, l / 2 - .12f, (float)i / nt) + .1f * (R(i * 3 + s) - .5f), t = .955f, t1 = .35f;
                    n.Pieza(Palo(v(s * hw * t1, Y(t1, z) - .05f, z), v(s * hw * t, Y(t, z) - .04f, z), .045f, .04f, semilla + i * 7 + (int)s, 6), palo, Vector3.zero);
                }
            }
            n.Pieza(g, paja, Vector3.zero); n.Pieza(fl, paja, Vector3.zero); n.Pieza(abajo, paja, Vector3.zero);
            // caballete: rollo de paja a caballo de la cumbrera, con pares de varas cruzadas que lo aprietan
            var cab = new Geo().Suave(); int nc = nz;
            Vector3 K(int i, int s) { float z = Mathf.Lerp(-hl - .05f, hl + .05f, (float)i / nc), an = Mathf.Lerp(-1.95f, 1.95f, s / 6f), r = .25f + .035f * Ruido(v(s, 0, z) + des, 2f); return v(Mathf.Sin(an) * r * 1.25f, Y(0, z) + grueso - .1f + Mathf.Cos(an) * r, z); }
            for (int i = 0; i < nc; i++) for (int s = 0; s < 6; s++)
                    cab.QuadUV(K(i, s), K(i + 1, s), K(i + 1, s + 1), K(i, s + 1), new Vector2(s / 6f * .5f, i * .18f), new Vector2(s / 6f * .5f, i * .18f + .18f), new Vector2((s + 1) / 6f * .5f, i * .18f + .18f), new Vector2((s + 1) / 6f * .5f, i * .18f));
            n.Pieza(cab.DobleCara(), paja, Vector3.zero);
            int np = Mathf.Max(3, Mathf.RoundToInt(2 * hl / 1.15f));
            for (int i = 0; i < np; i++)
            {
                float z = Mathf.Lerp(-hl + .35f, hl - .35f, (float)i / (np - 1)), y = Y(0, z) + grueso + .27f, dy = alto / (a / 2) * .62f;
                n.Pieza(Palo(v(-.62f, y - dy - .02f, z - .06f), v(.17f, y + .2f, z + .02f), .028f, .022f, semilla + 90 + i, 5), palo, Vector3.zero);
                n.Pieza(Palo(v(.62f, y - dy - .02f, z + .1f), v(-.17f, y + .2f, z + .04f), .028f, .022f, semilla + 190 + i, 5), palo, Vector3.zero);
            }
            n.Pieza(Palo(v(0, Y(0, -hl) - .08f, -hl - .28f), v(0, Y(0, hl) - .08f, hl + .3f), .085f, .07f, semilla + 3), palo, Vector3.zero);
        }

        /// Techo a dos aguas de tejas curvas asentadas en barro, con su cumbrera. y = 0 es el borde de arriba del muro.
        public static void TechoTeja(Nodo n, float a, float l, float alto, int semilla, float vuelo = 0.5f, string teja = "teja", string mojinete = "blanco")
        {
            float hw = a / 2 + vuelo, hl = l / 2 + vuelo * 0.5f, cae = alto * vuelo / (a / 2);
            foreach (var s in new[] { -1f, 1f })
                Faldon(n, v(0, alto, 0), v(s * hw, -cae, 0), 2 * hl, semilla + (int)s, teja, s < 0);
            var g = new Geo().Suave(); int nc = Mathf.RoundToInt(2 * hl / .42f);
            for (int i = 0; i < nc; i++)
            {
                float z0 = -hl + i * .42f, z1 = z0 + .47f, r0 = .13f, r1 = .16f, y = alto + .02f + .015f * (R(i + semilla) - .5f);
                for (int s = 0; s < 6; s++)
                {
                    float a0 = Mathf.Lerp(-1.6f, 1.6f, s / 6f), a1 = Mathf.Lerp(-1.6f, 1.6f, (s + 1) / 6f);
                    Vector3 C(float an, float r, float z) => v(Mathf.Sin(an) * r, y + Mathf.Cos(an) * r, z);
                    float u = Mathf.Floor(R(i * 3) * 10) * .1f; Vector2 q0 = new Vector2(u + s / 60f, .1f), q1 = new Vector2(u + (s + 1) / 60f, .1f), al = new Vector2(0, .12f);
                    g.QuadUV(C(a0, r0, z0), C(a0, r1, z1), C(a1, r1, z1), C(a1, r0, z0), q0, q0 + al, q1 + al, q1);
                }
            }
            n.Pieza(g.DobleCara(), teja, Vector3.zero);
            foreach (var z in new[] { l / 2 - .16f, -l / 2 + .16f }) n.Pieza(Mojinete(a, alto - .02f, .32f), mojinete, v(0, 0, z));
        }

        /// Un faldón de tejas, de la línea de arriba a la de abajo (a lo largo de z, centrado, de ancho "largo").
        public static void Faldon(Nodo n, Vector3 arriba, Vector3 abajo, float largo, int semilla, string teja, bool dadoVuelta)
        {
            var g = new Geo().Suave(); var d = abajo - arriba; float sl = d.magnitude; d /= sl;
            var nor = v(-d.y, d.x, 0); if (nor.y < 0) nor = -nor;
            const float COL = .24f, FILA = .40f, TX = 20f, TY = 17f;   // tejas de la textura: 20 columnas por 17 filas
            int nx = Mathf.Max(1, Mathf.RoundToInt(largo / COL)), ny = Mathf.Max(1, Mathf.RoundToInt(sl / FILA));
            float cw = largo / nx; float[] px = { 0, .22f, .5f, .78f, 1 }, py = { 0, .055f, .078f, .055f, 0 };
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                {
                    int k = i * 131 + j * 17 + semilla; float t0 = sl * j / ny, t1 = sl * (j + 1) / ny + .035f, le = .012f * (R(k) - .3f), co = .012f * (R(k + .4) - .5f), u = (int)(R(k + .8) * 20) / TX, w = (int)(R(k + .1) * 17) / TY;
                    Vector3 P(int c, float t, float al) => arriba + d * t + nor * (py[c] + al) + v(0, 0, -largo / 2 + (i + px[c]) * cw + co);
                    for (int c = 0; c < 4; c++)
                    {
                        Vector3 A = P(c, t0, .012f), B = P(c + 1, t0, .012f), C = P(c + 1, t1, .05f + le), D = P(c, t1, .05f + le);
                        Vector2 ua = new Vector2(u + px[c] / TX, w + 1 / TY), ub = new Vector2(u + px[c + 1] / TX, w + 1 / TY), uc = new Vector2(u + px[c + 1] / TX, w), ud = new Vector2(u + px[c] / TX, w);
                        if (dadoVuelta) g.QuadUV(A, B, C, D, ua, ub, uc, ud); else g.QuadUV(D, C, B, A, ud, uc, ub, ua);
                    }
                }
            n.Pieza(g, teja, Vector3.zero);
            // tablazón de abajo
            float hz = largo / 2; Vector3 a0 = arriba - nor * .03f, b0 = abajo - nor * .03f;
            var t = new Geo(); t.QuadUV(a0 - v(0, 0, hz), a0 + v(0, 0, hz), b0 + v(0, 0, hz), b0 - v(0, 0, hz), new Vector2(0, 0), new Vector2(largo, 0), new Vector2(largo, sl), new Vector2(0, sl)); n.Pieza(t.DobleCara(), "tabla", Vector3.zero);
        }

        /// Puerta de tablas con travesaños y herrajes, centrada en x, apoyada en y = 0; la cara mira a +z.
        public static void Puerta(Nodo n, float w, float h, Vector3 p, int semilla, string mat = "tabla", bool marco = true)
        {
            int nt = Mathf.Max(2, Mathf.RoundToInt(w / .2f)); float aw = w / nt;
            for (int i = 0; i < nt; i++) n.Pieza(Tabla(aw - .008f, h - .03f - .02f * R(semilla + i), .035f, semilla + i), mat, p + v(-w / 2 + (i + .5f) * aw, h / 2, 0));
            foreach (var y in new[] { .16f, .5f, .84f }) n.Pieza(Tabla(w - .06f, .11f, .03f, semilla + 20 + (int)(y * 10)), mat, p + v(0, h * y, .032f));
            foreach (var y in new[] { .2f, .8f }) n.Pieza(Geo.Caja(w * .55f, .035f, .012f, 1), "hierro", p + v(-w * .2f, h * y, .056f));
            n.Pieza(Geo.Toro(.045f, .009f, 5, 10), "hierro", p + v(w * .36f, h * .5f, .06f));
            if (marco) Marco(n, w, h, p, semilla + 40);
        }

        /// Marco de vigas hachadas (dos jambas y dintel que se mete en el muro).
        public static void Marco(Nodo n, float w, float h, Vector3 p, int semilla, bool umbral = false, string mat = "madera")
        {
            foreach (var s in new[] { -1f, 1f }) n.Pieza(Tabla(.12f, h, .2f, semilla + (int)s), mat, p + v(s * (w / 2 + .04f), h / 2, .03f));
            n.Pieza(Tabla(w + .5f, .16f, .24f, semilla + 3), mat, p + v(0, h + .06f, .03f));
            if (umbral) n.Pieza(Tabla(w + .3f, .09f, .26f, semilla + 4), mat, p + v(0, -.03f, .05f));
        }

        /// Ventanita con marco, barrotes de palo y postigo de tablas abierto contra el muro. p es el centro de abajo del vano.
        public static void Ventana(Nodo n, float w, float h, Vector3 p, int semilla, bool postigo = true)
        {
            n.Pieza(Geo.Caja(w, h, .03f, 1.5f), Casa.Ventana(), p + v(0, h / 2, -.12f));
            Marco(n, w, h, p, semilla, true);
            int nb = Mathf.Max(2, Mathf.RoundToInt(w / .19f));
            for (int i = 1; i < nb; i++) n.Pieza(Palo(p + v(-w / 2 + i * w / nb, 0, .02f), p + v(-w / 2 + i * w / nb, h, .02f), .018f, .016f, semilla + i, 6), "madera", Vector3.zero);
            if (!postigo) return;
            var q = n.Hijo("postigo", p + v(w / 2 + .1f, 0, .13f)); q.rot = v(0, -.12f - .2f * R(semilla), 0);
            for (int i = 0; i < 3; i++) q.Pieza(Tabla(w / 3 - .006f, h, .03f, semilla + 50 + i), "tabla", v((i + .5f) * w / 3, h / 2, 0));
            foreach (var y in new[] { .2f, .8f }) q.Pieza(Tabla(w - .05f, .08f, .025f, semilla + 60), "tabla", v(w / 2, h * y, .028f));
        }

        /// Piedra suelta o terrón: esfera deformada.
        public static Geo Canto(float r, int semilla, float chata = .7f)
        {
            var b = Geo.Ico(r, 1); var g = new Geo().Suave();
            Vector3 D(Vector3 p) { float k = 1 + .32f * Ruido(p / r * .9f + v(semilla * 3.1f, semilla * 1.7f, 0), 1.1f); return v(p.x * k, p.y * k * chata, p.z * k * (.8f + .3f * R(semilla))); }
            for (int i = 0; i < b.v.Count; i += 3) g.Tri(D(b.v[i]), D(b.v[i + 1]), D(b.v[i + 2]));
            return g;
        }
    }
}
