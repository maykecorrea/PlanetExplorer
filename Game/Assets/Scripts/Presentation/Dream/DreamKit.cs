using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.Dream
{
    /// <summary>
    /// Kit de peças do sonho modelado por script no Blender (Game/Docs/DreamArt/dream_world_assets.py →
    /// Resources/Models/Dream/DreamKit.fbx): portas, painéis, degrau, ampulheta, casulo, ilhas + raízes, livro, baú, chave…
    /// Cada peça tem _LOD0/_LOD1; cor de vértice = cavidade (rgb) e máscara de aresta (alfa) lidas pelo shader Iridescent.
    /// Carregamento assíncrono (Resources.LoadAsync) no build do mundo; síncrono só em EditMode/capturas.
    /// </summary>
    public static class DreamKit
    {
        public const string ResourcePath = "Models/Dream/DreamKit";
        private static Dictionary<string, Mesh> _meshes;
        public static bool Ready => _meshes != null && _meshes.Count > 0;
        public static int Count => _meshes?.Count ?? 0;

        public static IEnumerator Load()
        {
            if (_meshes != null) yield break;
            if (DreamBudget.Synchronous) { Index(Resources.Load<GameObject>(ResourcePath)); yield break; }
            var rq = Resources.LoadAsync<GameObject>(ResourcePath);
            while (!rq.isDone) yield return null;
            Index(rq.asset as GameObject);
        }

        private static void Index(GameObject go)
        {
            _meshes = new Dictionary<string, Mesh>();
            if (go == null) { Debug.LogWarning("[Dream] DreamKit.fbx ausente — usando geometria procedural de reserva."); return; }
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null) _meshes[mf.gameObject.name] = mf.sharedMesh;
        }

        public static Mesh Get(string name) => _meshes != null && _meshes.TryGetValue(name, out var m) ? m : null;
        public static bool Has(string piece) => Get(piece + "_LOD0") != null;

        /// <summary>Limites da sonda de eixos (Blender +X=1, +Y=2, +Z=3) — confirma a conversão de eixos no import.</summary>
        public static string DescribeAxes()
        {
            var m = Get("AxisProbe_LOD0");
            if (m == null) return "AxisProbe ausente";
            var b = m.bounds;
            return $"AxisProbe min={b.min} max={b.max} (esperado: Blender Z→Unity Y≈3)";
        }
    }
}
