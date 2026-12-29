using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Argentina1860
{
    /// <summary>
    /// Por dónde puede caminar la gente. Alrededor de cada grupo de personajes se arma, en segundo plano, un mapa de caminos (NavMesh) con las
    /// paredes, los cercos, los muebles y los troncos que haya en ese momento. No se guarda en la escena: se rearma en cada partida.
    /// </summary>
    public static class Caminos
    {
        class Parche { public Vector3 c; public NavMeshData datos; public NavMeshDataInstance inst; public AsyncOperation op; }
        const float LADO = 170f, ALCANCE = 62f;
        static readonly List<Parche> parches = new List<Parche>();
        static string escena;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Limpiar()
        {
            foreach (var p in parches) p.inst.Remove();
            parches.Clear(); escena = null;
        }

        /// ¿Ya está el mapa de caminos de este lugar? Si nadie lo pidió todavía, lo manda a hacer.
        public static bool Listo(Vector3 casa)
        {
            string e = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            if (e != escena) { Limpiar(); escena = e; }
            foreach (var p in parches)
                if (Mathf.Abs(p.c.x - casa.x) < ALCANCE && Mathf.Abs(p.c.z - casa.z) < ALCANCE) return p.op == null || p.op.isDone;
            foreach (var p in parches) if (p.op != null && !p.op.isDone) return false;   // de a uno, para que no se note
            Armar(casa);
            return false;
        }

        static void Armar(Vector3 c)
        {
            var caja = new Bounds(Vector3.zero, new Vector3(LADO, 60f, LADO));
            var marcas = new List<NavMeshBuildMarkup>();
            foreach (var f in Object.FindObjectsByType<Fauna>())
                foreach (Transform h in f.transform) marcas.Add(new NavMeshBuildMarkup { root = h, ignoreFromBuild = true });   // los animales se mueven: no son pared
            foreach (var pu in Object.FindObjectsByType<PuertaDeNoche>()) marcas.Add(new NavMeshBuildMarkup { root = pu.transform, ignoreFromBuild = true });
            var piezas = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(new Bounds(c, caja.size), ~(1 << 8), NavMeshCollectGeometry.PhysicsColliders, 0, marcas, piezas);
            Arboles(c, piezas);
            var aj = NavMesh.GetSettingsByID(0);
            aj.agentRadius = 0.36f; aj.agentHeight = 1.7f; aj.agentClimb = 0.35f; aj.agentSlope = 42f;
            aj.overrideVoxelSize = true; aj.voxelSize = 0.13f;
            var datos = new NavMeshData(0) { position = c };
            var p = new Parche { c = c, datos = datos, inst = NavMesh.AddNavMeshData(datos) };
            p.op = NavMeshBuilder.UpdateNavMeshDataAsync(datos, aj, piezas, caja);
            parches.Add(p);
        }

        /// Los troncos con colisión del terreno (Unity no los suma solo).
        static void Arboles(Vector3 c, List<NavMeshBuildSource> piezas)
        {
            foreach (var ter in Terrain.activeTerrains)
            {
                var td = ter.terrainData; if (td == null) continue;
                var protos = td.treePrototypes; var radios = new float[protos.Length];
                for (int i = 0; i < protos.Length; i++)
                {
                    var cap = protos[i].prefab != null ? protos[i].prefab.GetComponentInChildren<CapsuleCollider>() : null;
                    radios[i] = cap != null ? cap.radius * cap.transform.lossyScale.x : 0f;
                }
                foreach (var a in td.treeInstances)
                {
                    float r = radios[a.prototypeIndex] * a.widthScale; if (r <= 0f) continue;
                    var w = Vector3.Scale(a.position, td.size) + ter.transform.position;
                    if (Mathf.Abs(w.x - c.x) > LADO / 2 || Mathf.Abs(w.z - c.z) > LADO / 2) continue;
                    piezas.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = new Vector3(r * 2, 4f, r * 2), transform = Matrix4x4.Translate(w + Vector3.up * 1.5f), area = 0 });
                }
            }
        }

        public static bool Pisar(Vector3 p, float r, out Vector3 suelo)
        {
            if (NavMesh.SamplePosition(p, out var h, r, NavMesh.AllAreas)) { suelo = h.position; return true; }
            suelo = p; return false;
        }

        /// Camino entero de a a b sin cruzar agua ni dar una vuelta enorme. false si no se puede llegar.
        public static bool Buscar(Vector3 a, Vector3 b, NavMeshPath camino, float vueltaMax = 60f)
        {
            if (!NavMesh.CalculatePath(a, b, NavMesh.AllAreas, camino) || camino.status != NavMeshPathStatus.PathComplete) return false;
            var es = camino.corners; float largo = 0;
            for (int i = 1; i < es.Length; i++)
            {
                float l = Vector3.Distance(es[i], es[i - 1]); largo += l;
                for (float s = 0; s < l; s += 2f) { var q = Vector3.Lerp(es[i - 1], es[i], s / l); if (ControlJugador.AguaEn(q.x, -q.z)) return false; }
            }
            return es.Length > 1 && largo < Vector3.Distance(a, b) + vueltaMax;
        }
    }
}
