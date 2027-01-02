using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Catálogo e binder de colliders para props e estruturas sólidas do cenário.
    /// Os FBX de Khar-Dûn (e Stage 01) importam com <c>addColliders: 0</c> e o dresser
    /// instancia o modelo sem collider: o herói entra no meio das colunas de basalto.
    /// Em conjuntos sólidos fechados (ex.: <c>prop_basalt_columns</c>), usa MeshCollider CONVEXO com a malha <c>_col</c>
    /// (casco sólido para que <c>OverlapCapsuleNonAlloc</c> bloqueie também por dentro).
    /// Non-convex fica restrito a peças abertas caminháveis (arcos, passagens, escadas e entrada da caverna).
    /// Decoração rasteira (flora, cogumelos, decalques, pedrinhas) fica de fora.
    /// Idempotente: se o objeto já tem collider, não duplica.
    /// </summary>
    public static class SolidWorldPropColliders
    {
        public const string ObstacleLayerName = "WorldObstacle";

        public enum ColliderStyle
        {
            Box,
            Capsule,
            MeshAccurate,
            CompoundPrimitives,
            /// <summary>Pedra/aglomerado: MeshCollider CONVEXO (casco) da malha _col, barato, sem non-convex em massa.</summary>
            ConvexColMesh
        }

        private static readonly string[] SolidNames =
        {
            "prop_basalt_columns",
            "prop_rock_cluster",
            "prop_cliff_ledge_block",
            "prop_fissured_cliff_block",
            "prop_stalagmite_a",
            "prop_stalagmite_b",
            "prop_crystal_cluster",
            "prop_crystal_lantern",
            "prop_crystal_pedestal",
            "prop_stone_stairs",
            "prop_sword_rock_a",
            "prop_sword_rock_b",
            "prop_water_basin",
            "prop_mine_support_arch",
            "prop_basalt_boulder",
            "prop_cyberpunk_platform",
            "prop_tree_ancient_dead",
            "prop_tree_lush_01",
            "prop_tree_lush_02",
            "prop_orange_crystal_01",
            "prop_orange_crystal_02",
            "prop_orange_crystal_03",
            "prop_orange_crystal_04",
            "prop_orange_crystal_05",
            "prop_orange_crystal_06",
            "cave_wall_corner_01",
            "cave_wall_passage_01",
            "cave_wall_straight_01",
            "cave_entrance_arch_khardun",
            "camp_shelter_khardun",
            "camp_supplies_khardun",
            "wreckage_debris_03",
            "wreckage_debris_04",
            "wreckage_debris",
            "crashed_ship_anu",
            "cavern_light_pillar_4sides",
            "cristal_destino_01",
            "cristal_destino_02",
            "tree"
        };

        private static readonly string[] SolidPrefixes =
        {
            "prop_basalt_",
            "prop_cliff_",
            "prop_stalagmite",
            "prop_sword_rock",
            "prop_rock_",
            "prop_tree_",
            "prop_orange_crystal",
            "cave_wall_",
            "cave_entrance_",
            "camp_shelter",
            "camp_supplies",
            "wreckage_debris",
            "TerrainA_",
            "TerrainB_",
            "TerrainC_"
        };

        private static readonly string[] DecorationTokens =
        {
            "flora",
            "flower",
            "mushroom",
            "grass",
            "decal",
            "inscription",
            "tablet",
            "moss",
            "pebble",
            "pedrinha"
        };

        private static readonly string[] SkipNameTokens =
        {
            "BridgeWalkableDeckCollider",
            "cavern_crystal_bridge",
            "checkpoint",
            "treasure_chest",
            "super_treasure_chest",
            "DirectionalLight",
            "PostProcess",
            "TacticalCamera",
            "CavernVisualOnly",
            "KharDun_Phase1_BiomeEnvironments",
            "FrontierCol_",
            "ShrineCol_",
            "Biome_PhysicalColliders"
        };

        // ================================================================ CATEGORIAS (regra do Mayke)
        // "Plantinha não tem colisão, é só gráfico. Pesado (pedra, árvore, coisas que iremos usar) tem colisão."
        public enum PropCollisionCategory
        {
            Other,            // não é prop de cenário (FX, luz, UI, bloco técnico): não mexe
            Ground,           // chão/terreno/montanha: mantém o collider de piso que já tem
            PlantVisualOnly,  // capim, arbusto, flor, cogumelo, musgo: NUNCA collider
            SmallClutter,     // pedrinha, graveto, ossinho, cristal pequeno: NUNCA collider (passa por cima)
            SolidRock,        // pedra, rochedo, coluna, penhasco, estalagmite
            SolidTree,        // árvore (tronco)
            SolidCrystal,     // aglomerado grande de cristal
            SolidStructure    // nave, destroços, acampamento, arco, parede, escada, pilar, baú, caixote
        }

        private static readonly string[] PlantTokens =
        {
            "flora", "flower", "flor_", "plant", "grass", "capim", "shrub", "arbusto", "bush", "fern",
            "samambaia", "weed", "mushroom", "cogumelo", "moss", "musgo", "vine", "cipo", "leaf", "folha", "foliage",
            "reed", "veg_", "vegetacao"
        };

        private static readonly string[] ClutterTokens =
        {
            "pebble", "pedrinha", "twig", "graveto", "decal", "inscription", "tablet", "gravel", "cascalho"
        };

        private static readonly string[] GroundTokens = { "floor", "ground" };
        /// <summary>Sempre chão/borda de terreno, mesmo com "rock" no nome (ex.: AbyssBedrock_Skirt).</summary>
        private static readonly string[] StrongGroundTokens =
        {
            "chao", "terrain_", "zonea_terrain", "_chunkedterrain", "montanha", "mountain", "skirt", "bedrock", "horizon", "sculptedsoil"
        };
        /// <summary>Props sólidos que carregam "mountain"/"skirt" no nome mas não são piso caminhável.</summary>
        private static readonly string[] SolidOverrideGroundTokens =
        {
            "mountainside", "cave_entrance", "rubble_skirt", "cavein_skirt"
        };

        private static readonly string[] VfxTokens =
        {
            "fogo", "fogueira", "fire", "flame", "faisca", "spark", "smoke", "fumaca", "ember", "brasa"
        };
        /// <summary>Estruturas sólidas que carregam "fire" no nome; chamas/brasas/fumaça continuam VFX.</summary>
        private static readonly string[] SolidFirePropTokens = { "fire_pit", "firepit", "brazier" };
        private static readonly string[] PureVfxTokens =
        {
            "fogo", "fogueira", "flame", "faisca", "spark", "smoke", "fumaca", "ember", "brasa", "vfx", "particle"
        };
        /// <summary>Corpos sólidos onde "moss" no nome indica apenas musgo sobre pedra, não vegetação rasteira.</summary>
        private static readonly string[] SolidBeatMossTokens = { "boulder", "rock", "cliff", "monolith" };

        private static readonly string[] TreeTokens = { "tree", "arvore", "trunk", "tronco" };
        private static readonly string[] CrystalTokens = { "crystal", "cristal" };
        private static readonly string[] RockTokens =
        {
            "rock", "rocha", "pedra", "boulder", "basalt", "cliff", "penhasco", "stalagmite", "estalagmite", "column", "coluna", "cavein_skirt"
        };
        private static readonly string[] StructureTokens =
        {
            "crashed_ship", "nave", "ship", "wreckage", "destroco", "camp_shelter", "camp_supplies", "shelter", "tent",
            "arch", "arco", "cave_wall", "cave_entrance", "wall", "parede", "stairs", "escada", "pillar", "pilar",
            "chest", "bau", "crate", "caixa", "barrel", "barril", "platform", "plataforma", "basin", "statue", "estatua",
            "pedestal", "lantern", "totem", "skeleton", "tora_",
            "mine_brace", "mine_cart", "shrine", "_pod", "waystone", "signpost", "obelisk",
            "altar", "dais", "brazier", "amphora", "fire_pit", "firepit", "rubble_skirt"
        };

        /// <summary>Nome normalizado: minúsculo, sem (Clone) e sem prefixos de zona/gerador (ZA_, EnvF_ ...).</summary>
        public static string NormalizePropName(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            string n = name.ToLowerInvariant();
            int clone = n.IndexOf("(clone)", StringComparison.Ordinal);
            if (clone >= 0) n = n.Substring(0, clone);
            n = n.Trim();
            string[] prefixes = { "za_", "zb_", "zc_", "envf_", "env_" };
            bool again = true;
            while (again)
            {
                again = false;
                for (int i = 0; i < prefixes.Length; i++)
                {
                    if (n.StartsWith(prefixes[i], StringComparison.Ordinal) && n.Length > prefixes[i].Length)
                    {
                        n = n.Substring(prefixes[i].Length);
                        again = true;
                    }
                }
            }
            return n;
        }

        private static bool HasAny(string n, string[] tokens)
        {
            for (int i = 0; i < tokens.Length; i++)
                if (n.IndexOf(tokens[i], StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        /// <summary>Subárvore explicitamente fora da geração de colliders de prop (bordas Edge_*, blockout *_Lv, skip tokens).</summary>
        public static bool IsExcludedSubtreeName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = NormalizePropName(name);
            return HasLevelSuffixToken(n)
                || n.StartsWith("edge_", StringComparison.Ordinal)
                || ContainsSkipToken(name);
        }

        private static bool HasLevelSuffixToken(string n)
        {
            int idx = 0;
            while ((idx = n.IndexOf("_lv", idx, StringComparison.Ordinal)) >= 0)
            {
                int after = idx + 3;
                if (after >= n.Length) return true;
                char ch = n[after];
                if (char.IsDigit(ch) || ch == '_' || ch == '-' || ch == ' ')
                    return true;
                idx = after;
            }
            return false;
        }

        private static bool IsVfxNameNormalized(string n)
        {
            if (HasAny(n, PureVfxTokens)
                || n.StartsWith("fx_", StringComparison.Ordinal)
                || n.EndsWith("_fx", StringComparison.Ordinal)
                || n.IndexOf("_fx_", StringComparison.Ordinal) >= 0)
                return true;
            if (HasAny(n, SolidFirePropTokens))
                return false;
            return HasAny(n, VfxTokens);
        }

        private static bool IsVfxContainerName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return IsVfxNameNormalized(NormalizePropName(name));
        }

        private static bool HasPlantToken(string n, bool solidBeatsMoss)
        {
            for (int i = 0; i < PlantTokens.Length; i++)
            {
                string tok = PlantTokens[i];
                if (solidBeatsMoss && (tok == "moss" || tok == "musgo")) continue;
                if (n.IndexOf(tok, StringComparison.Ordinal) >= 0) return true;
            }
            return false;
        }

        /// <summary>
        /// Categoria pelo nome + tamanho visível no mundo (metros, bounds dos renderers). Função pura (EditMode).
        /// </summary>
        public static PropCollisionCategory CategoryFor(string name, Vector3 worldSize)
        {
            string n = NormalizePropName(name);
            if (n.Length == 0) return PropCollisionCategory.Other;
            float h = Mathf.Abs(worldSize.y);
            float foot = Mathf.Max(Mathf.Abs(worldSize.x), Mathf.Abs(worldSize.z));

            // Geometria de nível (blockout *_Lv, com collider autoral), bordas fora do grid (Edge_*, o grid já bloqueia
            // e o collider delas é só do fader da câmera), fogueiras/FX (ZA_Fogo_Nave_*) e objetos com lógica própria: não mexe.
            if (IsExcludedSubtreeName(name) || IsVfxNameNormalized(n))
                return PropCollisionCategory.Other;
            bool solidGroundOverride = HasAny(n, SolidOverrideGroundTokens);
            if (!solidGroundOverride && HasAny(n, StrongGroundTokens)) return PropCollisionCategory.Ground;
            bool tree = HasAny(n, TreeTokens);
            bool solidBeatsMoss = HasAny(n, SolidBeatMossTokens);
            if (HasPlantToken(n, solidBeatsMoss) && !tree) return PropCollisionCategory.PlantVisualOnly;
            if (HasAny(n, ClutterTokens)) return PropCollisionCategory.SmallClutter;
            bool rock = HasAny(n, RockTokens);
            if (!solidGroundOverride && HasAny(n, GroundTokens) && !rock) return PropCollisionCategory.Ground;

            bool crystal = HasAny(n, CrystalTokens);
            bool structure = HasAny(n, StructureTokens) || IsCompoundHullProp(n);
            if (!(tree || crystal || rock || structure)) return PropCollisionCategory.Other;

            if (!structure)
            {
                if (h < SmallClutterMaxHeight && foot < SmallClutterMaxFootprint) return PropCollisionCategory.SmallClutter;
                if (crystal && h < SmallCrystalMaxHeight && foot < SmallCrystalMaxFootprint) return PropCollisionCategory.SmallClutter;
            }
            if (tree) return PropCollisionCategory.SolidTree;
            if (structure && !rock) return PropCollisionCategory.SolidStructure;
            if (crystal && !rock) return PropCollisionCategory.SolidCrystal;
            return PropCollisionCategory.SolidRock;
        }

        public static PropCollisionCategory CategoryFor(GameObject go)
        {
            if (go == null) return PropCollisionCategory.Other;
            return CategoryFor(go.name, VisibleWorldSize(go));
        }

        public static bool IsSolidCategory(PropCollisionCategory c) =>
            c == PropCollisionCategory.SolidRock || c == PropCollisionCategory.SolidTree ||
            c == PropCollisionCategory.SolidCrystal || c == PropCollisionCategory.SolidStructure;

        public static bool IsVisualOnlyCategory(PropCollisionCategory c) =>
            c == PropCollisionCategory.PlantVisualOnly || c == PropCollisionCategory.SmallClutter;

        public const float SmallClutterMaxHeight = 0.45f;
        public const float SmallClutterMaxFootprint = 0.9f;
        public const float SmallCrystalMaxHeight = 0.8f;
        public const float SmallCrystalMaxFootprint = 0.7f;
        public const float SolidObstacleMinEffectiveHeightMeters = 1.45f;
        public const float AnisotropicCapsuleAspectThreshold = 1.35f;
        public const float AnisotropicBoxInset = 0.90f;

        /// <summary>Bounds dos MeshRenderers (não skinned) em metros de mundo.</summary>
        public static Vector3 VisibleWorldSize(GameObject go)
        {
            if (go == null) return Vector3.zero;
            bool any = false;
            Bounds b = default;
            var rs = go.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] == null) continue;
                var mf = rs[i].GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds wb = WorldBoundsOf(mf);
                if (!any) { b = wb; any = true; } else b.Encapsulate(wb);
            }
            return any ? b.size : Vector3.zero;
        }

        public const float MaxStaticBatchPropExtentMeters = 40f;

        /// <summary>
        /// True se o MeshFilter teve sua malha substituída pelo Static Batching do Player Build
        /// ("Combined Mesh (root: scene) ..."): o <c>sharedMesh.bounds</c> nesse caso cobre o mapa inteiro
        /// e NUNCA pode ser usado para dimensionar um BoxCollider individual.
        /// </summary>
        public static bool IsStaticBatchedMesh(MeshFilter mf, MeshRenderer mr = null)
        {
            if (mf == null) return false;
            if (mr == null) mr = mf.GetComponent<MeshRenderer>();
            if (mr != null && mr.isPartOfStaticBatch) return true;
            Mesh m = mf.sharedMesh;
            return m != null && !string.IsNullOrEmpty(m.name)
                && m.name.StartsWith("Combined Mesh", StringComparison.Ordinal);
        }

        private static bool IsValidStaticBatchRendererBounds(Bounds wb)
        {
            if (!IsFinite(wb.center) || !IsFinite(wb.size)) return false;
            if (wb.size.sqrMagnitude <= 1e-6f) return false;
            return wb.size.x <= MaxStaticBatchPropExtentMeters
                && wb.size.y <= MaxStaticBatchPropExtentMeters
                && wb.size.z <= MaxStaticBatchPropExtentMeters;
        }

        private static bool HasStaticBatchedWithoutValidBounds(MeshFilter[] filters)
        {
            if (filters == null) return false;
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (IsStaticBatchedMesh(mf, mr) && (mr == null || !IsValidStaticBatchRendererBounds(mr.bounds)))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Obtém os bounds locais seguros de um MeshFilter. Se a malha sofreu Static Batching, usa o AABB real
        /// do MeshRenderer (em espaço de mundo) convertido para o espaço local do transform; se o bounds for
        /// inválido ou gigante (malha combinada da cena), devolve false em vez de criar uma caixa cobrindo o mapa.
        /// </summary>
        public static bool TryGetLocalMeshBounds(MeshFilter mf, out Bounds localBounds)
        {
            localBounds = default;
            if (mf == null || mf.sharedMesh == null) return false;
            var mr = mf.GetComponent<MeshRenderer>();
            if (!IsStaticBatchedMesh(mf, mr))
            {
                localBounds = mf.sharedMesh.bounds;
                return localBounds.size.sqrMagnitude > 1e-8f;
            }
            if (mr == null || !IsValidStaticBatchRendererBounds(mr.bounds))
                return false;

            Bounds wb = mr.bounds;
            Transform tr = mf.transform;
            Vector3 min = wb.min;
            Vector3 max = wb.max;
            Vector3 p0 = tr.InverseTransformPoint(new Vector3(min.x, min.y, min.z));
            Bounds lb = new Bounds(p0, Vector3.zero);
            lb.Encapsulate(tr.InverseTransformPoint(new Vector3(max.x, min.y, min.z)));
            lb.Encapsulate(tr.InverseTransformPoint(new Vector3(min.x, max.y, min.z)));
            lb.Encapsulate(tr.InverseTransformPoint(new Vector3(max.x, max.y, min.z)));
            lb.Encapsulate(tr.InverseTransformPoint(new Vector3(min.x, min.y, max.z)));
            lb.Encapsulate(tr.InverseTransformPoint(new Vector3(max.x, min.y, max.z)));
            lb.Encapsulate(tr.InverseTransformPoint(new Vector3(min.x, max.y, max.z)));
            lb.Encapsulate(tr.InverseTransformPoint(new Vector3(max.x, max.y, max.z)));
            localBounds = lb;
            return lb.size.sqrMagnitude > 1e-8f;
        }

        /// <summary>Bounds de mundo pela malha (funciona sem render/física, ex.: EditMode; respeita Static Batching no Player).</summary>
        public static Bounds WorldBoundsOf(MeshFilter mf)
        {
            var mr = mf.GetComponent<MeshRenderer>();
            if (IsStaticBatchedMesh(mf, mr))
            {
                if (mr != null && IsValidStaticBatchRendererBounds(mr.bounds))
                    return mr.bounds;
                // Nunca cai para mf.sharedMesh.bounds ("Combined Mesh") quando o renderer não tem bounds individuais válidos.
                return new Bounds(mf.transform.position, Vector3.zero);
            }
            Bounds lb = mf.sharedMesh.bounds;
            Matrix4x4 m = mf.transform.localToWorldMatrix;
            Vector3 c = m.MultiplyPoint3x4(lb.center);
            Vector3 e = lb.extents;
            Vector3 ax = m.MultiplyVector(new Vector3(e.x, 0f, 0f));
            Vector3 ay = m.MultiplyVector(new Vector3(0f, e.y, 0f));
            Vector3 az = m.MultiplyVector(new Vector3(0f, 0f, e.z));
            Vector3 ext = new Vector3(
                Mathf.Abs(ax.x) + Mathf.Abs(ay.x) + Mathf.Abs(az.x),
                Mathf.Abs(ax.y) + Mathf.Abs(ay.y) + Mathf.Abs(az.y),
                Mathf.Abs(ax.z) + Mathf.Abs(ay.z) + Mathf.Abs(az.z));
            return new Bounds(c, ext * 2f);
        }

        /// <summary>Nomes canônicos dos props sólidos (para testes e auditoria).</summary>
        public static string[] CatalogSolidNames => SolidNames;

        public static bool IsDecorationName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToLowerInvariant();
            bool solidBeatsMoss = HasAny(n, SolidBeatMossTokens);
            for (int i = 0; i < DecorationTokens.Length; i++)
            {
                string tok = DecorationTokens[i];
                if (solidBeatsMoss && tok == "moss") continue;
                if (n.IndexOf(tok, StringComparison.Ordinal) >= 0)
                    return true;
            }
            return false;
        }

        public static bool IsSolidPropName(string name)
        {
            if (string.IsNullOrEmpty(name) || IsDecorationName(name)) return false;
            if (ContainsSkipToken(name)) return false;
            // ZA_prop_rock_cluster (cópias do gerador da zona A) = prop_rock_cluster: antes o prefixo escondia do catálogo.
            string n = NormalizePropName(name);
            for (int i = 0; i < SolidNames.Length; i++)
            {
                if (n == SolidNames[i] || n.StartsWith(SolidNames[i], StringComparison.Ordinal))
                    return true;
            }
            for (int i = 0; i < SolidPrefixes.Length; i++)
            {
                if (n.StartsWith(SolidPrefixes[i].ToLowerInvariant(), StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        public static bool IsCompoundHullProp(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToLowerInvariant();
            return n.Contains("wreckage") || n.Contains("crashed_ship");
        }

        public static ColliderStyle StyleFor(string name)
        {
            if (string.IsNullOrEmpty(name)) return ColliderStyle.Box;
            if (IsCompoundHullProp(name)) return ColliderStyle.CompoundPrimitives;
            string n = NormalizePropName(name);
            // Non-convex (_col) só onde a forma é aberta e caminhável: passa por baixo/entre (arco, passagem, entrada, escada).
            if (n.Contains("arch") || n.Contains("passage") || n.Contains("stairs") || n.Contains("entrance"))
                return ColliderStyle.MeshAccurate;
            // Pedra maciça e aglomerado fechado (ex.: prop_basalt_columns): casco convexo da _col (sólido também por dentro).
            if (n.Contains("column") || n.Contains("cluster") || n.Contains("sword_rock") || n.Contains("fissured"))
                return ColliderStyle.ConvexColMesh;
            if (n.Contains("stalagmite") || n.Contains("lantern") || n.Contains("pedestal") ||
                n.Contains("tree") || n.Contains("pillar") || n.Contains("crystal_0"))
                return ColliderStyle.Capsule;
            return ColliderStyle.Box;
        }

        /// <summary>Props que usam MeshCollider não-convexo com a malha decimada <c>_col</c> (nunca a malha visual).</summary>
        public static bool UsesNonConvexMeshCollider(string name) =>
            IsSolidPropName(name) && StyleFor(name) == ColliderStyle.MeshAccurate;

        /// <summary>Usa a malha decimada _col (convexa ou não).</summary>
        public static bool UsesColMesh(string name)
        {
            if (!IsSolidPropName(name)) return false;
            var st = StyleFor(name);
            return st == ColliderStyle.MeshAccurate || st == ColliderStyle.ConvexColMesh;
        }

        public static string[] CatalogMeshColliderModelNames
        {
            get
            {
                var list = new System.Collections.Generic.List<string>(16);
                for (int i = 0; i < SolidNames.Length; i++)
                {
                    if (UsesColMesh(SolidNames[i]))
                        list.Add(SolidNames[i]);
                }
                return list.ToArray();
            }
        }

        public const string KharDunFbxMetaFolder = "Assets/Resources/Models/KharDun";
        public const string CollisionResourceFolder = "Models/KharDun/Collision";
        public const string CollisionAssetFolder = "Assets/Resources/Models/KharDun/Collision";

        /// <summary>Nome canônico do catálogo (sem sufixo <c>(Clone)</c> ou numeração extra).</summary>
        public static bool TryGetCatalogModelName(string objectName, out string modelName)
        {
            modelName = null;
            if (string.IsNullOrEmpty(objectName)) return false;
            string n = NormalizePropName(objectName);
            string best = null;
            for (int i = 0; i < SolidNames.Length; i++)
            {
                string s = SolidNames[i];
                if (n == s || n.StartsWith(s, StringComparison.Ordinal))
                {
                    if (best == null || s.Length > best.Length)
                        best = s;
                }
            }
            if (best == null) return false;
            modelName = best;
            return true;
        }

        /// <summary>Carrega a malha decimada <c>{prop}_col</c>. Nunca devolve a malha visual.</summary>
        public static bool TryLoadCollisionMesh(string propName, out Mesh mesh)
        {
            mesh = null;
            if (string.IsNullOrEmpty(propName)) return false;
            if (TryGetCatalogModelName(propName, out string catalog))
                propName = catalog;
            string path = CollisionResourceFolder + "/" + propName + "_col";
            var loaded = Resources.LoadAll<Mesh>(path);
            if (loaded != null)
            {
                for (int i = 0; i < loaded.Length; i++)
                {
                    if (loaded[i] != null)
                    {
                        mesh = loaded[i];
                        return true;
                    }
                }
            }
            var go = Resources.Load<GameObject>(path);
            if (go == null) return false;
            var filters = go.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                if (filters[i] != null && filters[i].sharedMesh != null)
                {
                    mesh = filters[i].sharedMesh;
                    return true;
                }
            }
            return false;
        }


        public static int ObstacleLayerIndex
        {
            get
            {
                int layer = LayerMask.NameToLayer(ObstacleLayerName);
                return layer >= 0 ? layer : 0;
            }
        }

        /// <summary>
        /// Clique no chão / pick de tile: ignora <see cref="ObstacleLayerName"/> (bit da layer 6)
        /// para o raio não bater no prop e sim no piso ou no <c>TileColliderTag</c>.
        /// </summary>
        public static int GroundPickLayerMask
        {
            get
            {
                int mask = Physics.DefaultRaycastLayers;
                int world = ObstacleLayerIndex;
                if (world > 0) mask &= ~(1 << world);
                return mask;
            }
        }

        public static int EnsureOnActiveScene()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return 0;
            return EnsureOnScene(scene);
        }

        public static int EnsureOnScene(Scene scene)
        {
            if (!scene.IsValid()) return 0;
            var roots = scene.GetRootGameObjects();
            int total = 0;
            for (int i = 0; i < roots.Length; i++)
                total += EnsureOn(roots[i]);
            Physics.SyncTransforms();
            return total;
        }

        /// <summary>
        /// Aplica a regra do Mayke em toda a hierarquia: cada malha é atribuída à sua UNIDADE (o ancestral mais
        /// externo que é prop do catálogo; senão o ancestral mais próximo com categoria pelo nome).
        /// - Plantinha/rasteiro (<see cref="IsVisualOnlyCategory"/>): remove qualquer collider ("mato é mato").
        /// - Catálogo: <see cref="EnsureOnProp"/> (estilo por modelo).
        /// - Pedra/árvore/cristal/estrutura fora do catálogo: primitivas no tamanho da massa visível.
        /// - Chão e o resto: não mexe. Idempotente. Retorna quantos colliders foram ADICIONADOS.
        /// </summary>
        public static int EnsureOn(GameObject root)
        {
            if (root == null) return 0;
            LastStrippedCount = 0;
            var catalogUnits = new System.Collections.Generic.List<Transform>();
            var catUnits = new System.Collections.Generic.Dictionary<Transform, PropCollisionCategory>();
            var filters = root.GetComponentsInChildren<MeshFilter>(true);
            Transform stop = root.transform.parent;
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                if (HasExcludedDescendantBetween(mf.transform, stop)) continue;
                Transform catalog = null;
                for (Transform t = mf.transform; t != null && t != stop; t = t.parent)
                    if (IsSolidPropName(t.name)) catalog = t; // o mais externo
                if (catalog != null)
                {
                    if (!catalogUnits.Contains(catalog)) catalogUnits.Add(catalog);
                    continue;
                }
                Transform unit = null;
                for (Transform t = mf.transform; t != null && t != stop; t = t.parent)
                {
                    if (CategoryFor(t.name, LargeSize) != PropCollisionCategory.Other) { unit = t; break; }
                }
                if (unit == null || catUnits.ContainsKey(unit)) continue;
                catUnits[unit] = CategoryFor(unit.gameObject);
            }

            int added = 0;
            for (int i = 0; i < catalogUnits.Count; i++)
                added += EnsureOnProp(catalogUnits[i].gameObject);
            foreach (var kv in catUnits)
            {
                var cat = kv.Value;
                if (IsVisualOnlyCategory(cat)) LastStrippedCount += StripColliders(kv.Key.gameObject);
                else if (IsSolidCategory(cat)) added += EnsureOnCategory(kv.Key.gameObject, cat);
            }
            return added;
        }

        private static readonly Vector3 LargeSize = new Vector3(100f, 100f, 100f);

        /// <summary>Colliders removidos de plantinha/rasteiro na última chamada de <see cref="EnsureOn"/>.</summary>
        public static int LastStrippedCount { get; private set; }

        /// <summary>Remove (editor) ou desliga (Play) todo collider sólido da unidade. Triggers de interação ficam.</summary>
        public static int StripColliders(GameObject go)
        {
            if (go == null) return 0;
            int n = 0;
            var cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                var c = cols[i];
                if (c == null || c.isTrigger || ContainsSkipToken(c.gameObject.name)) continue;
                n++;
                if (Application.isPlaying) c.enabled = false;
                else UnityEngine.Object.DestroyImmediate(c);
            }
            return n;
        }

        private static bool HasExcludedDescendantBetween(Transform leaf, Transform stopExclusive)
        {
            for (Transform t = leaf; t != null && t != stopExclusive; t = t.parent)
            {
                if (IsExcludedSubtreeName(t.name) || IsVfxContainerName(t.name))
                    return true;
            }
            return false;
        }

        /// <summary>Unidade sólida fora do catálogo: primitivas simples, no tamanho da massa visível.</summary>
        public static int EnsureOnCategory(GameObject unit, PropCollisionCategory cat)
        {
            if (unit == null || !IsSolidCategory(cat)) return 0;
            if (IsUnderCenarioCExpansion(unit.transform) || HasManagedChildCollider(unit.transform)) return 0;
            var existing = unit.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < existing.Length; i++)
                if (existing[i] != null && !existing[i].isTrigger) return 0; // já tem: idempotente / respeita o autor
            if (cat == PropCollisionCategory.SolidTree) return AddTreeTrunkCapsule(unit) ? 1 : 0;

            float shrink = cat == PropCollisionCategory.SolidStructure ? 1f : (cat == PropCollisionCategory.SolidCrystal ? 0.75f : 0.85f);
            int added = 0;
            var filters = unit.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                if (mf.GetComponent<SkinnedMeshRenderer>() != null) continue;
                if (mf.GetComponent<Collider>() != null) continue;
                if (HasExcludedDescendantBetween(mf.transform, unit.transform)) continue;
                if (IsDecorationName(mf.name)) continue;
                if (IsLowGroundDecoration(mf)) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (IsStaticBatchedMesh(mf, mr))
                {
                    if (TryAddStaticBatchedWorldCollider(mf, mr, ColliderStyle.Box, shrink)) added++;
                    continue;
                }
                if (!TryGetLocalMeshBounds(mf, out Bounds lb)) continue;
                Vector3 ls = mf.transform.lossyScale;
                if (!IsFinite(ls)) continue;
                float sY = Mathf.Max(1e-4f, Mathf.Abs(ls.y));
                float wy = Mathf.Abs(lb.size.y) * sY;
                float localH = wy > SmallClutterMaxHeight
                    ? Mathf.Max(lb.size.y, SolidObstacleMinEffectiveHeightMeters / sY)
                    : lb.size.y;
                float centerY = ls.y < 0f ? lb.max.y - localH * 0.5f : lb.min.y + localH * 0.5f;
                var box = mf.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(lb.center.x, centerY, lb.center.z);
                box.size = new Vector3(lb.size.x * shrink, localH, lb.size.z * shrink);
                ApplyObstacleLayer(mf.gameObject);
                added++;
            }
            return added;
        }

        private static bool IsFinite(Vector3 v) =>
            !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) &&
            !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);

        /// <summary>
        /// Árvore: UMA cápsula vertical no tronco (não na copa). Raio ~12% da largura visível (0,18–0,7 m),
        /// da base até 60% da altura. Criada num filho "PD_TrunkCollider" sem escala própria.
        /// </summary>
        public static bool AddTreeTrunkCapsule(GameObject tree)
        {
            if (tree == null) return false;
            Vector3 size = VisibleWorldSize(tree);
            if (!IsFinite(size) || size.y < 0.05f) return false;
            Bounds wb = default; bool any = false;
            foreach (var mf in tree.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                var b = WorldBoundsOf(mf);
                if (!any) { wb = b; any = true; } else wb.Encapsulate(b);
            }
            if (!any || !IsFinite(wb.center) || !IsFinite(wb.size) || !IsFinite(wb.min)) return false;
            float foot = Mathf.Max(size.x, size.z);
            float radius = Mathf.Clamp(foot * 0.12f, 0.18f, 0.7f);
            float height = Mathf.Max(size.y * 0.6f, radius * 2f + 0.1f);
            var child = new GameObject("PD_TrunkCollider");
            child.transform.SetParent(tree.transform, false);
            child.transform.position = new Vector3(wb.center.x, wb.min.y, wb.center.z);
            child.transform.rotation = Quaternion.identity;
            Vector3 ls = child.transform.lossyScale;
            if (!IsFinite(ls))
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(child);
                else UnityEngine.Object.DestroyImmediate(child);
                return false;
            }
            float sXZ = Mathf.Clamp(Mathf.Max(Mathf.Abs(ls.x), Mathf.Abs(ls.z)), 0.01f, 500f);
            float sY = Mathf.Clamp(Mathf.Abs(ls.y), 0.01f, 500f);
            var cap = child.AddComponent<CapsuleCollider>();
            cap.direction = 1;
            cap.radius = radius / sXZ;
            cap.height = height / sY;
            cap.center = new Vector3(0f, height * 0.5f / sY, 0f);
            ApplyObstacleLayer(child);
            return true;
        }

        /// <summary>
        /// Obstáculos explícitos (corrimãos, batentes, troncos) que nunca viram piso pisável
        /// por herança de um ancestral de terreno/horizonte (ex.: <c>ZA_HorizonteAAA</c>).
        /// </summary>
        private static readonly string[] NonWalkableBarrierTokens =
        {
            "railing", "corrimao", "handrail", "guardrail",
            "pd_archsidejambs", "pd_trunkcollider"
        };

        internal static bool HasNonWalkableBarrierToken(string name) =>
            !string.IsNullOrEmpty(name) && HasAny(NormalizePropName(name), NonWalkableBarrierTokens);

        /// <summary>
        /// Chão/terreno pisável nunca é obstáculo da cápsula (o grid + SampleGroundY cuidam do piso). Sem isso o
        /// MeshCollider do terreno da zona A (bounds altos por causa das dunas) bloqueava subidas suaves: parede invisível.
        /// Cacheado por collider.
        /// </summary>
        public static bool IsWalkableGroundCollider(Collider col)
        {
            if (col == null) return false;
            if (col is TerrainCollider) return true;
            string selfName = col.gameObject.name;
            if (HasNonWalkableBarrierToken(selfName)) return false;
            if (IsWalkableBridgeDeckName(selfName)) return true;
            int id = Unity67IdCompat.LegacyInstanceId(col);
            if (GroundCache.TryGetValue(id, out bool g)) return g;
            g = false;
            for (Transform t = col.transform; t != null; t = t.parent)
            {
                if (HasNonWalkableBarrierToken(t.name)) break;
                if (IsWalkableBridgeDeckName(t.name)) { g = true; break; }
                if (IsSolidPropName(t.name)) break;
                var c = CategoryFor(t.name, LargeSize);
                if (c != PropCollisionCategory.Other) { g = c == PropCollisionCategory.Ground; break; }
            }
            if (GroundCache.Count > 4096) GroundCache.Clear();
            GroundCache[id] = g;
            return g;
        }

        private static bool IsWalkableBridgeDeckName(string name) =>
            !string.IsNullOrEmpty(name)
            && (string.Equals(name, "PD_WalkableBridgeDeck", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "WalkableBridgeDeck", StringComparison.OrdinalIgnoreCase)
                || name.IndexOf("WalkableBridgeDeck", StringComparison.OrdinalIgnoreCase) >= 0);

        private static readonly System.Collections.Generic.Dictionary<int, bool> GroundCache = new System.Collections.Generic.Dictionary<int, bool>();

        public const string StaticBatchColliderChildName = "PD_StaticBatchCol";

        private const string CenarioCExpansionRootName = "KharDun_CenarioC_5xExpansion";
        private static readonly string[] ManagedChildColliderNames =
        {
            "PD_SolidPropCol", "PD_ArchSideJambs", "PD_WalkableBridgeDeck", StaticBatchColliderChildName
        };

        private static bool IsUnderCenarioCExpansion(Transform tr)
        {
            for (Transform t = tr; t != null; t = t.parent)
            {
                if (string.Equals(t.name, CenarioCExpansionRootName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static bool HasManagedChildCollider(Transform root)
        {
            if (root == null) return false;
            var cols = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                var c = cols[i];
                if (c == null || c.isTrigger) continue;
                string cn = c.gameObject.name;
                for (int j = 0; j < ManagedChildColliderNames.Length; j++)
                {
                    if (string.Equals(cn, ManagedChildColliderNames[j], StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            return false;
        }

        /// <summary>Garante colliders no prop (e em cada malha filha). Não usa um Box único no bounds conjunto.</summary>
        public static int EnsureOnProp(GameObject prop)
        {
            if (prop == null) return 0;
            if (!IsSolidPropName(prop.name)) return 0;
            if (IsUnderCenarioCExpansion(prop.transform) || HasManagedChildCollider(prop.transform)) return 0;

            var style = StyleFor(prop.name);
            var filters = prop.GetComponentsInChildren<MeshFilter>(true);

            // Cópia pequena demais (pedrinha/cristalzinho escalado pelo gerador) = rasteiro: sem collider.
            // Se o prop sofreu Static Batching sem bounds válidos no renderer, não rebaixa para SmallClutter.
            var cat = HasStaticBatchedWithoutValidBounds(filters)
                ? CategoryFor(prop.name, LargeSize)
                : CategoryFor(prop);
            if (IsVisualOnlyCategory(cat))
            {
                LastStrippedCount += StripColliders(prop);
                return 0;
            }
            if (cat == PropCollisionCategory.SolidTree)
            {
                var have = prop.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < have.Length; i++)
                    if (have[i] != null && !have[i].isTrigger) return 0;
                return AddTreeTrunkCapsule(prop) ? 1 : 0;
            }

            if (style == ColliderStyle.MeshAccurate || style == ColliderStyle.ConvexColMesh)
            {
                bool convex = style == ColliderStyle.ConvexColMesh
                    || NormalizePropName(prop.name).Contains("column");
                if (TryLoadCollisionMesh(prop.name, out Mesh colMesh))
                {
                    Transform host = null;
                    for (int i = 0; i < filters.Length; i++)
                    {
                        if (filters[i] != null && filters[i].sharedMesh != null &&
                            filters[i].GetComponent<SkinnedMeshRenderer>() == null)
                        {
                            host = filters[i].transform;
                            break;
                        }
                    }
                    if (host == null) host = prop.transform;
                    var existing = host.GetComponent<MeshCollider>();
                    if (existing != null)
                    {
                        existing.sharedMesh = colMesh;
                        existing.convex = convex;
                        ApplyObstacleLayer(host.gameObject);
                        return 0;
                    }
                    var meshCol = host.gameObject.AddComponent<MeshCollider>();
                    meshCol.sharedMesh = colMesh;
                    meshCol.convex = convex;
                    ApplyObstacleLayer(host.gameObject);
                    return 1;
                }
                // Sem _col: Box/cápsula por submalha, nunca a malha visual cheia.
                style = ColliderStyle.CompoundPrimitives;
            }

            int added = 0;
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                if (mf.GetComponent<SkinnedMeshRenderer>() != null) continue;
                if (mf.GetComponent<Collider>() != null) continue;
                if (IsLowGroundDecoration(mf)) continue;
                if (TryAddCollider(mf, style)) added++;
            }
            return added;
        }

        private static bool ContainsSkipToken(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            for (int i = 0; i < SkipNameTokens.Length; i++)
            {
                if (name.IndexOf(SkipNameTokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static bool IsLowGroundDecoration(MeshFilter mf)
        {
            if (!TryGetLocalMeshBounds(mf, out Bounds b)) return false;
            Vector3 lossy = mf.transform.lossyScale;
            float hy = Mathf.Abs(b.size.y * lossy.y);
            float hx = Mathf.Abs(b.size.x * lossy.x);
            float hz = Mathf.Abs(b.size.z * lossy.z);
            if (hy < 0.35f && Mathf.Max(hx, hz) > Mathf.Max(0.2f, hy * 2f))
                return true;
            if (hy < 0.28f && hx * hy * hz < 0.05f)
                return true;
            return false;
        }

        private static bool TryAddStaticBatchedWorldCollider(MeshFilter mf, MeshRenderer mr, ColliderStyle style, float boxShrink = 1f)
        {
            if (mf == null || mf.sharedMesh == null) return false;
            if (mf.transform.Find(StaticBatchColliderChildName) != null) return false;

            if (mr == null || !IsValidStaticBatchRendererBounds(mr.bounds))
            {
                Debug.LogWarning(
                    $"[SolidWorldPropColliders] Malha com Static Batching '{mf.sharedMesh.name}' em '{mf.name}' " +
                    $"sem bounds válidos por renderer (<= {MaxStaticBatchPropExtentMeters:0}m); collider de Combined Mesh ignorado.");
                return false;
            }

            Bounds wb = mr.bounds;
            var child = new GameObject(StaticBatchColliderChildName);
            child.transform.SetParent(mf.transform, false);
            child.transform.rotation = Quaternion.identity;
            Vector3 ls = child.transform.lossyScale;
            if (!IsFinite(ls))
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(child);
                else UnityEngine.Object.DestroyImmediate(child);
                return false;
            }
            float sX = Mathf.Clamp(Mathf.Abs(ls.x), 0.01f, 500f);
            float sY = Mathf.Clamp(Mathf.Abs(ls.y), 0.01f, 500f);
            float sZ = Mathf.Clamp(Mathf.Abs(ls.z), 0.01f, 500f);
            float worldH = wb.size.y > SmallClutterMaxHeight
                ? Mathf.Max(wb.size.y, SolidObstacleMinEffectiveHeightMeters)
                : wb.size.y;

            if (style == ColliderStyle.Capsule)
            {
                float minXZ = Mathf.Min(wb.size.x, wb.size.z);
                float maxXZ = Mathf.Max(wb.size.x, wb.size.z);
                if (maxXZ > minXZ * AnisotropicCapsuleAspectThreshold)
                {
                    child.transform.position = new Vector3(wb.center.x, wb.min.y + worldH * 0.5f, wb.center.z);
                    var anisoBox = child.AddComponent<BoxCollider>();
                    anisoBox.center = Vector3.zero;
                    anisoBox.size = new Vector3(
                        Mathf.Max(1e-5f, wb.size.x * AnisotropicBoxInset) / sX,
                        worldH / sY,
                        Mathf.Max(1e-5f, wb.size.z * AnisotropicBoxInset) / sZ);
                }
                else
                {
                    float sXZ = Mathf.Max(sX, sZ);
                    float avgFoot = (minXZ + maxXZ) * 0.5f;
                    float radius = Mathf.Max(0.05f, avgFoot * 0.34f);
                    float height = Mathf.Max(worldH, radius * 2f);
                    child.transform.position = new Vector3(wb.center.x, wb.min.y, wb.center.z);
                    var cap = child.AddComponent<CapsuleCollider>();
                    cap.direction = 1;
                    cap.radius = radius / sXZ;
                    cap.height = height / sY;
                    cap.center = new Vector3(0f, height * 0.5f / sY, 0f);
                }
            }
            else
            {
                child.transform.position = new Vector3(wb.center.x, wb.min.y + worldH * 0.5f, wb.center.z);
                var box = child.AddComponent<BoxCollider>();
                box.center = Vector3.zero;
                box.size = new Vector3(wb.size.x * boxShrink / sX, worldH / sY, wb.size.z * boxShrink / sZ);
            }

            ApplyObstacleLayer(child);
            return true;
        }

        private static bool TryAddCollider(MeshFilter mf, ColliderStyle style)
        {
            var go = mf.gameObject;
            if (style == ColliderStyle.MeshAccurate || style == ColliderStyle.ConvexColMesh)
            {
                // A malha visual nunca entra no collider; sem _col o chamador cai em CompoundPrimitives.
                style = ColliderStyle.CompoundPrimitives;
            }

            var mr = mf.GetComponent<MeshRenderer>();
            if (IsStaticBatchedMesh(mf, mr))
                return TryAddStaticBatchedWorldCollider(mf, mr, style);

            if (!TryGetLocalMeshBounds(mf, out Bounds lb))
                return false;

            Vector3 ls = mf.transform.lossyScale;
            if (!IsFinite(ls))
                return false;
            float sX = Mathf.Max(1e-4f, Mathf.Abs(ls.x));
            float sY = Mathf.Max(1e-4f, Mathf.Abs(ls.y));
            float sZ = Mathf.Max(1e-4f, Mathf.Abs(ls.z));
            float wx = Mathf.Abs(lb.size.x) * sX;
            float wy = Mathf.Abs(lb.size.y) * sY;
            float wz = Mathf.Abs(lb.size.z) * sZ;
            float localH = wy > SmallClutterMaxHeight
                ? Mathf.Max(lb.size.y, SolidObstacleMinEffectiveHeightMeters / sY)
                : lb.size.y;
            float centerY = ls.y < 0f ? lb.max.y - localH * 0.5f : lb.min.y + localH * 0.5f;

            if (style == ColliderStyle.Capsule)
            {
                float minXZ = Mathf.Min(wx, wz);
                float maxXZ = Mathf.Max(wx, wz);
                if (maxXZ > minXZ * AnisotropicCapsuleAspectThreshold)
                {
                    var anisoBox = go.AddComponent<BoxCollider>();
                    anisoBox.center = new Vector3(lb.center.x, centerY, lb.center.z);
                    anisoBox.size = new Vector3(
                        Mathf.Max(1e-5f, lb.size.x * AnisotropicBoxInset),
                        localH,
                        Mathf.Max(1e-5f, lb.size.z * AnisotropicBoxInset));
                    ApplyObstacleLayer(go);
                    return true;
                }

                float radius = Mathf.Max(0.05f, Mathf.Max(lb.size.x, lb.size.z) * 0.34f);
                float worldDiameter = radius * Mathf.Max(sX, sZ) * 2f;
                float capHeight = Mathf.Max(localH, worldDiameter / sY);
                float capCenterY = ls.y < 0f ? lb.max.y - capHeight * 0.5f : lb.min.y + capHeight * 0.5f;
                var cap = go.AddComponent<CapsuleCollider>();
                cap.direction = 1;
                cap.center = new Vector3(lb.center.x, capCenterY, lb.center.z);
                cap.height = capHeight;
                cap.radius = radius;
                ApplyObstacleLayer(go);
                return true;
            }

            // Box e CompoundPrimitives (nave/destroços): um Box por submalha, nunca MeshCollider não-convexo.
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(lb.center.x, centerY, lb.center.z);
            box.size = new Vector3(lb.size.x, localH, lb.size.z);
            ApplyObstacleLayer(go);
            return true;
        }

        private static void ApplyObstacleLayer(GameObject go)
        {
            int layer = ObstacleLayerIndex;
            if (layer > 0) go.layer = layer;
        }
    }
}
