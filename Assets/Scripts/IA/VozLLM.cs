using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using LLMUnity;
using UnityEngine;

namespace Argentina1860
{
    /// <summary>
    /// La voz de los personajes con un modelo de lenguaje que corre en la máquina del jugador, sin internet (paquete LLMUnity).
    /// Usa el primer .gguf que encuentre en la carpeta Modelos del proyecto o en StreamingAssets/Modelos. No va al repo: pesa
    /// casi 3 GB. Si no está, no pasa nada: los personajes dicen las respuestas escritas. Ver Docs/guion/charla-ia.md.
    /// Este ensamblado solo compila si el paquete está instalado.
    /// </summary>
    public class VozLLM : IVozPersonaje
    {
        enum Estado { SinCargar, Cargando, Lista, Fallo }

        Estado estado;
        LLMAgent agente;
        bool ocupada;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Anotarse() => Voz.Motor = new VozLLM();

        public bool Lista => estado == Estado.Lista && agente != null;

        static string BuscarModelo()
        {
            foreach (var carpeta in new[] { Path.Combine(Application.dataPath, "../Modelos"), Path.Combine(Application.streamingAssetsPath, "Modelos") })
                if (Directory.Exists(carpeta))
                {
                    var m = Directory.GetFiles(carpeta, "*.gguf").OrderBy(x => x).FirstOrDefault();
                    if (m != null) return Path.GetFullPath(m).Replace('\\', '/');
                }
            return null;
        }

        public async void Preparar()
        {
            if (estado != Estado.SinCargar) return;
            estado = Estado.Fallo;   // hasta que se demuestre lo contrario: así no se reintenta en cada cuadro
            var modelo = BuscarModelo();
            if (modelo == null) { Debug.Log("Voz con IA: no hay modelo en la carpeta Modelos. Los personajes usan las respuestas escritas."); return; }
            estado = Estado.Cargando;
            try
            {
                // Las librerías pesan cientos de MB y el paquete las carga en el hilo del juego, que se traba varios segundos.
                // Cargándolas antes en otro hilo, cuando el paquete las pide ya están en memoria.
                await Task.Run(() => { try { precarga = new UndreamAI.LlamaLib.LlamaLib(true); } catch (System.Exception) { } });
                if (!Application.isPlaying) { SoltarPrecarga(); return; }
                var go = new GameObject("Voz con IA (se arma sola)");
                go.SetActive(false);   // apagado mientras se configura: el paquete carga el modelo al despertar
                var llm = go.AddComponent<LLM>();
                llm.numGPULayers = 99;
                llm.parallelPrompts = 1;
                llm.contextSize = 4096;
                // se escribe directo: llm.model abre y lee todo el archivo en el hilo del juego (unos 5 s trabado)
                JsonUtility.FromJsonOverwrite("{\"_model\":" + JsonString(modelo) + "}", llm);
                agente = go.AddComponent<LLMAgent>();
                agente.llm = llm;
                agente.temperature = 0.3f;
                agente.topP = 0.9f;
                agente.minP = 0.1f;
                agente.repeatPenalty = 1;
                agente.numPredict = 90;
                go.SetActive(true);
                await llm.WaitUntilReady();
                SoltarPrecarga();
                if (llm == null) return;   // se salió de Play mientras cargaba
                llm.SetReasoning(false);
                // el agente termina de armarse en su Start, un cuadro después
                for (int i = 0; i < 600 && agente != null && agente.llmAgent == null; i++) await Task.Yield();
                if (agente != null && agente.llmAgent != null) estado = Estado.Lista;
                else estado = Estado.Fallo;
            }
            catch (System.Exception e)
            {
                SoltarPrecarga();
                estado = Estado.Fallo;
                Debug.LogWarning("Voz con IA: no se pudo cargar el modelo. Los personajes usan las respuestas escritas. " + e.Message);
            }
        }

        static string JsonString(string t) => "\"" + t.Replace("\\", "/").Replace("\"", "\\\"") + "\"";

        UndreamAI.LlamaLib.LlamaLib precarga;
        void SoltarPrecarga() { if (precarga == null) return; precarga.Dispose(); System.GC.SuppressFinalize(precarga); precarga = null; }

        public async Task<string> Decir(string sistema, IReadOnlyList<(string pedido, string respuesta)> ejemplos, string pedido)
        {
            if (!Lista || ocupada) return null;
            ocupada = true;
            try
            {
                agente.systemPrompt = sistema;
                agente.seed = Random.Range(1, int.MaxValue);
                var historia = new List<ChatMessage>();
                foreach (var e in ejemplos) { historia.Add(new ChatMessage("user", e.pedido)); historia.Add(new ChatMessage("assistant", e.respuesta)); }
                agente.chat = historia;
                return await agente.Chat(pedido, null, null, false);
            }
            finally { ocupada = false; }
        }
    }
}
