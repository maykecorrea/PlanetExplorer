using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Catálogo e binder de colliders para props e estruturas sólidas do cenário.
    /// Os FBX de Khar-Dûn (e Stage 01) importam com <c>addColliders: 0</c> e o dresser
    /// instancia o modelo sem collider: o herói entra no meio das colunas de basalto.
    /// Em um conjunto (ex.: <c>prop_basalt_columns</c>, uma malha só com várias colunas),
    /// usa MeshCollider não-convexo — um Box no bounds conjunto fecharia os vãos.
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
            CompoundPrimitives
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
            "TacticalCamera"
        };

        /// <summary>Nomes canônicos dos props sólidos (para testes e auditoria).</summary>
        public static string[] CatalogSolidNames => SolidNames;

        public static bool IsDecorationName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToLowerInvariant();
            for (int i = 0; i < DecorationTokens.Length; i++)
            {
                if (n.IndexOf(DecorationTokens[i], StringComparison.Ordinal) >= 0)
                    return true;
            }
            return false;
        }

        public static bool IsSolidPropName(string name)
        {
            if (string.IsNullOrEmpty(name) || IsDecorationName(name)) return false;
            if (ContainsSkipToken(name)) return false;
            string n = name.ToLowerInvariant();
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
            string n = name.ToLowerInvariant();
            if (n.Contains("column") || n.Contains("cluster") || n.Contains("arch") ||
                n.Contains("passage") || n.Contains("stairs") || n.Contains("sword_rock") ||
                n.Contains("fissured") || n.Contains("rock_cluster") || n.Contains("entrance"))
                return ColliderStyle.MeshAccurate;
            if (n.Contains("stalagmite") || n.Contains("lantern") || n.Contains("pedestal") ||
                n.Contains("tree") || n.Contains("pillar") || n.Contains("crystal_0"))
                return ColliderStyle.Capsule;
            return ColliderStyle.Box;
        }

        /// <summary>Props que usam MeshCollider não-convexo com a malha decimada <c>_col</c> (nunca a malha visual).</summary>
        public static bool UsesNonConvexMeshCollider(string name) =>
            IsSolidPropName(name) && StyleFor(name) == ColliderStyle.MeshAccurate;

        public static string[] CatalogMeshColliderModelNames
        {
            get
            {
                var list = new System.Collections.Generic.List<string>(16);
                for (int i = 0; i < SolidNames.Length; i++)
                {
                    if (UsesNonConvexMeshCollider(SolidNames[i]))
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
            string n = objectName.ToLowerInvariant();
            int clone = n.IndexOf("(clone)", StringComparison.Ordinal);
            if (clone >= 0) n = n.Substring(0, clone);
            n = n.Trim();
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

        public static int EnsureOn(GameObject root)
        {
            if (root == null) return 0;
            if (IsSolidPropName(root.name))
                return EnsureOnProp(root);

            int total = 0;
            Transform tr = root.transform;
            for (int i = 0; i < tr.childCount; i++)
                total += EnsureOn(tr.GetChild(i).gameObject);
            return total;
        }

        /// <summary>Garante colliders no prop (e em cada malha filha). Não usa um Box único no bounds conjunto.</summary>
        public static int EnsureOnProp(GameObject prop)
        {
            if (prop == null) return 0;
            if (!IsSolidPropName(prop.name)) return 0;

            var style = StyleFor(prop.name);
            var filters = prop.GetComponentsInChildren<MeshFilter>(true);

            if (style == ColliderStyle.MeshAccurate)
            {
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
                        existing.convex = false;
                        ApplyObstacleLayer(host.gameObject);
                        return 0;
                    }
                    var meshCol = host.gameObject.AddComponent<MeshCollider>();
                    meshCol.sharedMesh = colMesh;
                    meshCol.convex = false;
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
            Mesh mesh = mf.sharedMesh;
            Bounds b = mesh.bounds;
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

        private static bool TryAddCollider(MeshFilter mf, ColliderStyle style)
        {
            var go = mf.gameObject;
            if (style == ColliderStyle.MeshAccurate)
            {
                // A malha visual nunca entra no collider; sem _col o chamador cai em CompoundPrimitives.
                style = ColliderStyle.CompoundPrimitives;
            }

            Bounds lb = mf.sharedMesh.bounds;
            if (style == ColliderStyle.Capsule)
            {
                float radius = 0.5f * Mathf.Max(lb.size.x, lb.size.z) * 0.5f;
                if (radius < 0.05f) radius = 0.05f;
                var cap = go.AddComponent<CapsuleCollider>();
                cap.direction = 1;
                cap.center = lb.center;
                cap.height = Mathf.Max(lb.size.y, radius * 2f);
                cap.radius = radius;
                ApplyObstacleLayer(go);
                return true;
            }

            // Box e CompoundPrimitives (nave/destroços): um Box por submalha, nunca MeshCollider não-convexo.
            var box = go.AddComponent<BoxCollider>();
            box.center = lb.center;
            box.size = lb.size;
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
