using System.Collections;
using System.Collections.Generic;
using PlanetDiscover.Core.Dream;
using UnityEngine;

namespace PlanetDiscover.Presentation.Dream
{
    /// <summary>
    /// Slots de arte do Mundo dos Sonhos (lista completa em Game/Docs/DREAM_WORLD_ASSETS_NEEDED.md).
    /// Mesma lógica dos vídeos do loading: se o arquivo do Mayke existe, ele é usado; senão, o placeholder atual.
    /// Coloque os arquivos em <c>Assets/Resources/DreamAssets/</c>:
    /// <list type="bullet">
    /// <item><c>Models/[Errante|Lucido|Pesadelo/]&lt;Slot&gt;</c> — prefab/FBX que substitui a peça do kit (mesmo pivô/unidades).</item>
    /// <item><c>Materials/[Fase/]&lt;Slot&gt;</c> — Material que substitui o material procedural do slot.</item>
    /// <item><c>Sky/&lt;Fase&gt;</c> ou <c>Sky/Default</c> — Material de skybox.</item>
    /// <item><c>VFX/[Fase/]&lt;Slot&gt;</c> — prefab de efeito (partículas) que substitui o efeito procedural.</item>
    /// </list>
    /// Além dos overrides opcionais por fase abaixo, os 20 FBXs AAA ativos ficam diretamente na raiz
    /// <c>Assets/Resources/DreamAssets/dream_*.fbx</c> (ver <see cref="FlatFbxAssetPaths"/>) e são carregados
    /// por <c>DreamWorldBuilder.LoadDreamAssetPrefab</c> (incluindo <c>dream_aura_orb.fbx</c> e
    /// <c>dream_nightmare_boss.fbx</c>).
    /// A variante por fase vence a genérica. Tudo é carregado com <c>Resources.LoadAsync</c> no passo "slots" da
    /// montagem fatiada (síncrono só em EditMode/capturas/testes) — ausência de arquivo custa só uma requisição vazia.
    /// </summary>
    public static class DreamAssetSlots
    {
        public const string Root = "DreamAssets";

        /// <summary>
        /// Os 20 FBXs AAA ativos diretamente em <c>Game/Assets/Resources/DreamAssets/dream_*.fbx</c>
        /// (carregados via <c>DreamWorldBuilder.LoadDreamAssetPrefab</c> sem interferir nos overrides por fase).
        /// </summary>
        public static readonly string[] FlatFbxAssetPaths =
        {
            "DreamAssets/dream_abyss_pillar.fbx",
            "DreamAssets/dream_astral_avatar_fallback.fbx",
            "DreamAssets/dream_astral_portal.fbx",
            "DreamAssets/dream_aura_orb.fbx",
            "DreamAssets/dream_chest.fbx",
            "DreamAssets/dream_crystal_beam.fbx",
            "DreamAssets/dream_door_leaf.fbx",
            "DreamAssets/dream_escher_stairway.fbx",
            "DreamAssets/dream_ethereal_jellyfish.fbx",
            "DreamAssets/dream_floating_tome.fbx",
            "DreamAssets/dream_giant_astral_key.fbx",
            "DreamAssets/dream_hall_platform.fbx",
            "DreamAssets/dream_hourglass_frame.fbx",
            "DreamAssets/dream_labyrinth_wall.fbx",
            "DreamAssets/dream_lucid_archway_door.fbx",
            "DreamAssets/dream_nightmare_boss.fbx",
            "DreamAssets/dream_sky_monolith.fbx",
            "DreamAssets/dream_stair_step.fbx",
            "DreamAssets/dream_tome_closed.fbx",
            "DreamAssets/dream_veil_membrane.fbx",
        };

        /// <summary>Peças do kit (placeholder: Resources/Models/Dream/DreamKit.fbx, objetos &lt;Slot&gt;_LOD0/_LOD1).</summary>
        public static readonly string[] ModelSlots =
        {
            "IslandA", "IslandB", "IslandC", "IslandA_Roots", "IslandB_Roots", "IslandC_Roots",
            "DoorFrame", "DoorLeaf", "WallPanel", "StairStep", "HourglassFrame", "Cocoon",
            "BookCover", "BookPages", "ChestBody", "ChestLid", "Key", "Beam", "AbyssPillar",
        };

        /// <summary>Materiais procedurais substituíveis (nomes = slots em DreamWorldBuilder.CreateMaterials).</summary>
        public static readonly string[] MaterialSlots =
        {
            "Isle", "IsleWarm", "IsleSea", "IsleCocoon", "Porcelain", "Metal", "Bridge", "Wall", "Door",
            "Book1", "Book2", "Book3", "Pages", "Pearl", "ShadowStone", "Roots",
            "Veil_Accent", "Veil_Cool", "Veil_Soft", "Veil_Portal", "Veil_Water", "Veil_Fissure", "Veil_FissureGround", "Veil_Whale", "Veil_Jelly",
            "Mote_Accent", "Mote_Cool", "Mote_Soft", "Mote_Water", "Mote_Ash",
        };

        /// <summary>Props procedurais (nome do objeto sem o sufixo _N). Com arte do Mayke em Models/[Fase/]Prop_&lt;Nome&gt;,
        /// o renderer do placeholder é desligado (colisor/gameplay ficam) e o modelo entra como filho, nas mesmas unidades locais.</summary>
        public static readonly string[] PropSlots =
        {
            "BellFlower", "BellBud", "FlameCrystal", "OrbitStone", "SkyCrystal", "GiantTeacup", "TeacupHandle", "TeacupLake",
            "TalkingVase", "VaseEye", "ButterflyWing", "LiftRing", "MirrorLake", "Glass", "SandTop", "HangingStem", "ArchTop",
        };
        private static readonly HashSet<string> PropSet = new HashSet<string>(PropSlots);

        /// <summary>Efeitos substituíveis por prefab.</summary>
        public static readonly string[] VfxSlots = { "DreamDust", "DreamDustFar", "HearthFire" };

        private static readonly Dictionary<string, Object> Found = new Dictionary<string, Object>();
        private static DreamTier _tier;
        private static bool _loaded;
        public static int FilledCount => Found.Count;

        public static string TierFolder(DreamTier t) => t == DreamTier.Pesadelo ? "Pesadelo" : t == DreamTier.Lucido ? "Lucido" : "Errante";

        /// <summary>Caminhos candidatos (Resources, sem extensão) em ordem de prioridade.</summary>
        public static IEnumerable<string> Candidates(string kind, string slot, DreamTier tier)
        {
            yield return $"{Root}/{kind}/{TierFolder(tier)}/{slot}";
            yield return $"{Root}/{kind}/{slot}";
            if (kind == "Models" || kind == "Materials" || kind == "VFX")
                yield return $"{Root}/{slot}";
        }

#if UNITY_EDITOR
        private static HashSet<string> BuildExistingEditorResourcePaths()
        {
            var set = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            string rootDir = System.IO.Path.Combine(Application.dataPath, "Resources", Root);
            if (!System.IO.Directory.Exists(rootDir))
                return set;
            string resourcesPrefix = System.IO.Path.Combine(Application.dataPath, "Resources");
            int prefixLen = resourcesPrefix.Length + 1;
            foreach (string file in System.IO.Directory.GetFiles(rootDir, "*", System.IO.SearchOption.AllDirectories))
            {
                if (file.EndsWith(".meta", System.StringComparison.OrdinalIgnoreCase)) continue;
                string rel = file.Substring(prefixLen).Replace('\\', '/');
                int dot = rel.LastIndexOf('.');
                if (dot > rel.LastIndexOf('/'))
                    rel = rel.Substring(0, dot);
                set.Add(rel);
            }
            return set;
        }
#endif

        public static void Reset() { Found.Clear(); _loaded = false; }

        /// <summary>Procura todos os slots (assíncrono em play; síncrono quando <see cref="DreamBudget.Synchronous"/>).</summary>
        public static IEnumerator Preload(DreamTier tier)
        {
            if (_loaded && _tier == tier) yield break;
            Found.Clear(); _tier = tier;
            var jobs = new List<(string key, string path, System.Type type)>();
#if UNITY_EDITOR
            var existingPaths = BuildExistingEditorResourcePaths();
            bool HasCandidate(string candidatePath) => existingPaths.Contains(candidatePath);
#else
            bool HasCandidate(string candidatePath) => true;
#endif
            void Queue(string key, string kind, string slot, System.Type type)
            {
                foreach (var p in Candidates(kind, slot, tier))
                {
                    if (HasCandidate(p))
                        jobs.Add((key, p, type));
                }
            }
            foreach (var s in ModelSlots) Queue("Models/" + s, "Models", s, typeof(GameObject));
            foreach (var s in MaterialSlots) Queue("Materials/" + s, "Materials", s, typeof(Material));
            foreach (var s in PropSlots) Queue("Models/Prop_" + s, "Models", "Prop_" + s, typeof(GameObject));
            foreach (var s in VfxSlots) Queue("VFX/" + s, "VFX", s, typeof(GameObject));
            string skyTier = $"{Root}/Sky/{TierFolder(tier)}";
            string skyDefault = $"{Root}/Sky/Default";
            string skyRoot = $"{Root}/Sky_{TierFolder(tier)}";
            if (HasCandidate(skyTier)) jobs.Add(("Sky", skyTier, typeof(Material)));
            if (HasCandidate(skyDefault)) jobs.Add(("Sky", skyDefault, typeof(Material)));
            if (HasCandidate(skyRoot)) jobs.Add(("Sky", skyRoot, typeof(Material)));

            if (jobs.Count == 0)
            {
                _loaded = true;
                yield break;
            }

            if (DreamBudget.Synchronous || !Application.isPlaying) // fora do Play os LoadAsync não avançam sem player loop
            {
                foreach (var j in jobs)
                    if (!Found.ContainsKey(j.key)) { var o = Resources.Load(j.path, j.type); if (o != null) Found[j.key] = o; }
            }
            else
            {
                var reqs = new List<(string key, ResourceRequest rq)>(jobs.Count);
                foreach (var j in jobs) reqs.Add((j.key, Resources.LoadAsync(j.path, j.type)));
                foreach (var r in reqs)
                {
                    while (!r.rq.isDone) yield return null;
                    if (r.rq.asset != null && !Found.ContainsKey(r.key)) Found[r.key] = r.rq.asset; // ordem da lista = prioridade
                }
            }
            _loaded = true;
            if (Found.Count > 0) Debug.Log("[DreamAssets] " + Report());
        }

        public static GameObject Model(string slot) => Found.TryGetValue("Models/" + slot, out var o) ? o as GameObject : null;
        /// <summary>Modelo do Mayke para um prop procedural pelo nome do objeto ("OrbitStone_3" → Prop_OrbitStone).</summary>
        public static GameObject Prop(string objectName)
        {
            if (Found.Count == 0 || string.IsNullOrEmpty(objectName)) return null;
            string b = objectName; int us = b.LastIndexOf('_');
            if (us > 0 && int.TryParse(b.Substring(us + 1), out _)) b = b.Substring(0, us);
            return PropSet.Contains(b) ? Model("Prop_" + b) : null;
        }
        public static GameObject Vfx(string slot) => Found.TryGetValue("VFX/" + slot, out var o) ? o as GameObject : null;
        public static Material Sky() => Found.TryGetValue("Sky", out var o) ? o as Material : null;
        /// <summary>Material do Mayke para o slot, ou o procedural (placeholder).</summary>
        public static Material Mat(string slot, Material placeholder) => Found.TryGetValue("Materials/" + slot, out var o) && o is Material m ? m : placeholder;

        public static string Report()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append($"fase={TierFolder(_tier)} preenchidos={Found.Count}/{ModelSlots.Length + PropSlots.Length + MaterialSlots.Length + VfxSlots.Length + 1}:");
            foreach (var kv in Found) sb.Append(' ').Append(kv.Key);
            return sb.ToString();
        }
    }
}
