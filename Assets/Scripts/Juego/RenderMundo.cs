using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Argentina1860
{
    /// <summary>
    /// Luz y aire del mundo. Se arma solo al jugar, no toca la escena ni la configuración del proyecto:
    ///  · La luz de relleno sale del cielo (color del cénit, del horizonte, resplandor del sol y rebote del suelo), y los reflejos también.
    ///  · Sombras de contacto y neblina baja con haces de sol (shader Hidden/Argentina/AireLuz).
    ///  · Suelo propio para el terreno (Argentina/Suelo).
    ///  · Suavizado de bordes temporal.
    /// Para apagar todo: Activo = false antes de jugar. Para comparar: Contacto, Aire y Temporal.
    /// </summary>
    public class RenderMundo : MonoBehaviour
    {
        public static bool Activo = true;
        public static bool ConContacto = true, ConAire = true, Temporal = true;
        /// Con cuánta fuerza llena las sombras la luz del cielo.
        public static float LuzDelCielo = 1f;
        public static RenderMundo Instancia { get; private set; }

        Material mat, matSuelo;
        Pase contacto, aire;
        float proximoReflejo;
        float sueloY;
        Transform jugador;

        static readonly int idAire = Shader.PropertyToID("_Aire"), idColor = Shader.PropertyToID("_AireColor"), idContacto = Shader.PropertyToID("_Contacto");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Armar()
        {
            if (!Activo || Instancia != null) return;
            var go = new GameObject("Render del mundo (se arma solo)");
            DontDestroyOnLoad(go);
            go.AddComponent<RenderMundo>();
        }

        void Awake()
        {
            Instancia = this;
            var sh = Resources.Load<Shader>("Shaders/AireLuz");
            if (sh != null)
            {
                mat = CoreUtils.CreateEngineMaterial(sh);
                contacto = new Pase(mat, 0) { renderPassEvent = RenderPassEvent.AfterRenderingSkybox };
                aire = new Pase(mat, 1) { renderPassEvent = RenderPassEvent.AfterRenderingTransparents };
            }
            RenderPipelineManager.beginCameraRendering += AntesDeCamara;
            for (int i = 0; i < MUESTRAS; i++)   // direcciones repartidas parejo en la esfera
            {
                float y = 1 - (i + 0.5f) * 2 / MUESTRAS, r = Mathf.Sqrt(1 - y * y), a = i * 2.399963f;
                dirs[i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }
            var uno = new SphericalHarmonicsL2();
            foreach (var d in dirs) uno.AddDirectionalLight(d, Color.white, 1);
            uno.Evaluate(new[] { Vector3.up }, sal); medida = 1 / Mathf.Max(sal[0].r, 1e-4f);
        }

        void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= AntesDeCamara;
            CoreUtils.Destroy(mat); CoreUtils.Destroy(matSuelo);
            if (Instancia == this) Instancia = null;
        }

        void Update()
        {
            var t = Terrain.activeTerrain;
            if (t != null && t.materialTemplate != null && t.materialTemplate != matSuelo)
            {
                var sh = Resources.Load<Shader>("Shaders/Suelo");
                if (sh != null)
                {
                    CoreUtils.Destroy(matSuelo);
                    matSuelo = new Material(t.materialTemplate) { shader = sh, name = "Suelo", hideFlags = HideFlags.DontSave };
                    matSuelo.EnableKeyword("_TERRAIN_INSTANCED_PERPIXEL_NORMAL");
                    t.materialTemplate = matSuelo;
                }
            }
            if (jugador == null) { var j = FindAnyObjectByType<ControlJugador>(); if (j != null) jugador = j.transform; }
            if (jugador != null) sueloY = Mathf.Lerp(sueloY, jugador.position.y, 1 - Mathf.Exp(-Time.deltaTime * 2));
        }

        // ---------- luz del cielo ----------
        const int MUESTRAS = 64;
        readonly Vector3[] dirs = new Vector3[MUESTRAS];
        readonly Color[] sal = new Color[1];
        float medida = 1;

        /// Lo llama Ambiente todos los cuadros: calcula la luz que llega de cada parte del cielo y la deja como luz de relleno.
        public void LuzAmbiente(Color cenit, Color horizonte, Color sol, Vector3 haciaSol, float dia, float cubierto, float refuerzo)
        {
            Color c = cenit.linear, h = horizonte.linear, s = sol.linear;
            // el suelo devuelve luz tibia de tierra y pasto: ilumina por abajo aleros, caras y panzas
            var suelo = Color.Lerp(h, new Color(s.r * h.g, s.g * h.g, s.b * h.g), 0.5f) * new Color(0.36f, 0.31f, 0.2f) * (0.7f + 0.6f * dia);
            var sh = new SphericalHarmonicsL2();
            for (int i = 0; i < MUESTRAS; i++)
            {
                var d = dirs[i];
                Color k = d.y >= 0 ? Color.Lerp(h, c, Mathf.Sqrt(d.y)) : Color.Lerp(h, suelo, Mathf.Clamp01(-d.y * 6));
                if (d.y > -0.05f) k += s * (Mathf.Pow(Mathf.Clamp01(Vector3.Dot(d, haciaSol)), 5) * 0.35f * dia * (1 - 0.7f * cubierto));
                sh.AddDirectionalLight(d, k, medida * LuzDelCielo * refuerzo);
            }
            RenderSettings.ambientMode = AmbientMode.Custom;
            RenderSettings.ambientProbe = sh;
            // los reflejos (agua, metal, barro mojado) copian el cielo cada tanto: es lo único caro
            if (Time.unscaledTime > proximoReflejo && RenderSettings.skybox != null)
            {
                proximoReflejo = Time.unscaledTime + 20;
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
                DynamicGI.UpdateEnvironment();
            }
        }

        // ---------- cámara ----------
        void AntesDeCamara(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam.cameraType != CameraType.Game || cam.targetTexture != null) return;
            var d = cam.GetUniversalAdditionalCameraData();
            if (d == null || d.renderType != CameraRenderType.Base) return;
            var modo = Temporal ? AntialiasingMode.TemporalAntiAliasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            if (d.antialiasing != modo)
            {
                d.antialiasing = modo; d.antialiasingQuality = AntialiasingQuality.High;
                ref var taa = ref d.taaSettings;
                taa.quality = TemporalAAQuality.High; taa.contrastAdaptiveSharpening = 0.35f; taa.baseBlendFactor = 0.85f; taa.varianceClampScale = 0.8f;
            }
            if (mat == null) return;
            var r = d.scriptableRenderer; if (r == null) return;
            float dia = 1 - Ambiente.LucesDeNoche, mad = Ambiente.Madrugada, nub = Ambiente.TiempoNubes;
            mat.SetFloat("_Cuadro", Temporal ? Time.frameCount % 32 : 0);
            mat.SetFloat(idContacto, 0.55f * (1 - 0.6f * nub));
            float densidad = 0.0011f + 0.006f * mad + 0.002f * Ambiente.Humedad;
            mat.SetVector(idAire, new Vector4(densidad, 5 + 4 * mad, 220, sueloY));
            var luz = RenderSettings.sun;
            var col = luz != null ? luz.color.linear * luz.intensity * 0.42f : Color.black;
            mat.SetVector(idColor, Color.Lerp(col, RenderSettings.fogColor.linear, 0.35f));
            if (ConContacto && luz != null) r.EnqueuePass(contacto);
            if (ConAire && dia + mad > 0.02f) r.EnqueuePass(aire);
        }

        class Pase : ScriptableRenderPass
        {
            readonly Material mat; readonly int cual;
            class Datos { public Material mat; public int cual; }

            public Pase(Material m, int c) { mat = m; cual = c; ConfigureInput(ScriptableRenderPassInput.Depth); }

            public override void RecordRenderGraph(RenderGraph grafo, ContextContainer cuadro)
            {
                var rec = cuadro.Get<UniversalResourceData>();
                if (mat == null || !rec.cameraDepthTexture.IsValid()) return;
                using (var b = grafo.AddRasterRenderPass<Datos>(cual == 0 ? "Sombras de contacto" : "Luz en el aire", out var datos))
                {
                    datos.mat = mat; datos.cual = cual;
                    b.UseTexture(rec.cameraDepthTexture);
                    if (rec.mainShadowsTexture.IsValid()) b.UseTexture(rec.mainShadowsTexture);
                    b.UseAllGlobalTextures(true);
                    b.SetRenderAttachment(rec.activeColorTexture, 0, AccessFlags.ReadWrite);
                    b.SetRenderFunc((Datos x, RasterGraphContext c) => Blitter.BlitTexture(c.cmd, new Vector4(1, 1, 0, 0), x.mat, x.cual));
                }
            }
        }
    }
}
