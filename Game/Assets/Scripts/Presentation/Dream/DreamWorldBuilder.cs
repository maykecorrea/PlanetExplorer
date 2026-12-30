using System.Collections;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Dream;
using UnityEngine;

namespace PlanetDiscover.Presentation.Dream
{
    /// <summary>
    /// Constrói o Mundo dos Sonhos (~500×500 m) 100% procedural e próprio: 6 regiões flutuantes ligadas por fitas de luz,
    /// escada sem fim, porta solta de 2 faces, labirinto de paredes falsas, vaso falante, mar que cai para cima com colunas
    /// de gravidade, ampulhetas gigantes com areia subindo, biblioteca de livros colossais, casulo gigante, baleia de névoa
    /// no céu e um olho-lua. Nada de arte do jogo é reaproveitado.
    /// </summary>
    public static class DreamWorldBuilder
    {
        // Centros das regiões (Y = topo andável)
        public static readonly Vector3 Hearth = new Vector3(0f, 0f, 0f);
        public static readonly Vector3 Hourglass = new Vector3(0f, 6f, 125f);
        public static readonly Vector3 Library = new Vector3(140f, 12f, 10f);
        public static readonly Vector3 Doors = new Vector3(-140f, 2f, 0f);
        public static readonly Vector3 Sea = new Vector3(0f, -8f, -135f);
        public static readonly Vector3 SkyIsle = new Vector3(0f, 40f, -158f);
        public static readonly Vector3 Cocoon = new Vector3(175f, 20f, 175f);

        private static Material _isle, _isleWarm, _isleSea, _isleCocoon, _porcelain, _gold, _bridge, _wall, _door, _book1, _book2, _book3, _pages, _pearl, _shadowStone;
        private static Material _veilGold, _veilCyan, _veilPink, _veilPortal, _veilWater, _veilFissure, _veilFissureGround, _veilWhale, _veilJelly;
        private static Material _moteGold, _moteCyan, _moteViolet, _moteWater, _moteRed;

        /// <summary>Paleta da montagem atual (lida pelo controlador para céu/luz/pós).</summary>
        public static DreamPalette Palette { get; private set; } = DreamPalette.Errante();

        /// <summary>Montagem síncrona (EditMode, testes, capturas): roda a rotina inteira no mesmo frame.</summary>
        public static DreamWorld Build(Transform parent, DreamTier tier, int crystals, int seed = 7)
        {
            DreamWorld result = null;
            DreamBudget.RunSync(BuildRoutine(parent, tier, crystals, w => result = w));
            return result;
        }

        /// <summary>
        /// Montagem orçada: cada região/peça cede o frame quando o orçamento (~4 ms) estoura — rode com
        /// <see cref="DreamBudget.Run"/> para o vídeo de loading nunca congelar. Shaders e o kit FBX vêm por LoadAsync.
        /// </summary>
        public static IEnumerator BuildRoutine(Transform parent, DreamTier tier, int crystals, System.Action<DreamWorld> done)
        {
            var w = new DreamWorld();
            w.Root = new GameObject("DreamWorld").transform; w.Root.SetParent(parent, false);
            w.StaticRoot = new GameObject("Static").transform; w.StaticRoot.SetParent(w.Root, false);
            w.DynamicRoot = new GameObject("Dynamic").transform; w.DynamicRoot.SetParent(w.Root, false);
            Palette = DreamPalette.For(tier);
            _tier = tier;

            DreamBudget.CurrentStep = "shaders"; yield return DreamMaterials.LoadShaders();
            DreamBudget.CurrentStep = "kit"; yield return DreamKit.Load();
            DreamBudget.CurrentStep = "slots"; yield return DreamAssetSlots.Preload(tier); // arte do Mayke, se existir
            DreamBudget.CurrentStep = "materials"; CreateMaterials(Palette); w.WaterMaterial = _dreamWater;
            if (DreamBudget.Over) yield return null;
            DreamBudget.CurrentStep = "font"; var _ = LabelFont;
            if (DreamBudget.Over) yield return null;
            DreamBudget.CurrentStep = "font.raster";
            if (_ != null)
            {
                // Os glifos já foram aquecidos sob a tela de loading (LoadingWarmup.WarmDreamFont); aqui só confirma —
                // se ainda estiverem no atlas cada pedido é ~0 ms. Lotes pequenos caso a cena tenha sido aberta direto.
                const string glyphs = PlanetDiscover.Presentation.Loading.LoadingWarmup.LabelGlyphs;
                for (int gi = 0; gi < glyphs.Length; gi += 4)
                {
                    _.RequestCharactersInTexture(glyphs.Substring(gi, Mathf.Min(4, glyphs.Length - gi)), PlanetDiscover.Presentation.Loading.LoadingWarmup.LabelFontSize);
                    if (DreamBudget.Over) yield return null;
                }
            }
            if (DreamBudget.Over) yield return null;

            DreamBudget.CurrentStep = "hearth"; yield return BuildHearth(w);
            DreamBudget.CurrentStep = "hourglass"; yield return BuildHourglassGarden(w);
            DreamBudget.CurrentStep = "library"; yield return BuildLibrary(w);
            DreamBudget.CurrentStep = "doors"; yield return BuildHallOfDoors(w);
            DreamBudget.CurrentStep = "sea"; yield return BuildUpwardSea(w);
            DreamBudget.CurrentStep = "cocoon"; yield return BuildCocoonHeart(w);
            DreamBudget.CurrentStep = "bridges"; yield return BuildBridges(w);
            DreamBudget.CurrentStep = "chests50x"; yield return BuildScatteredDreamChests(w);
            DreamBudget.CurrentStep = "portals"; yield return BuildRandomPortals(w);
            DreamBudget.CurrentStep = "sky"; yield return BuildSkyGiants(w);
            DreamBudget.CurrentStep = "fissures"; yield return BuildFissures(w);
            DreamBudget.CurrentStep = "particles"; yield return BuildAmbientParticles(w);
            DreamBudget.CurrentStep = "atmosphere"; yield return BuildAtmosphere(w);
            EndlessHorizonVistaController.AttachAtmosphericVeilsOnly(
                w.DynamicRoot,
                PlanetDiscover.Core.World.EndlessHorizonBiome.DreamWorld_AstralHorizon,
                Hearth);
            DreamBudget.CurrentStep = "prewarm"; yield return PrewarmPending();

            // Pesadelo: pontos de nascimento dos Ecos de Malakor
            w.EchoSpawns.AddRange(new[]
            {
                Hourglass + new Vector3(10, 0.2f, -6), Library + new Vector3(-8, 0.2f, 6), Doors + new Vector3(12, 0.2f, 10),
                Sea + new Vector3(-14, 0.2f, 12), Cocoon + new Vector3(-8, 0.2f, -10), Hearth + new Vector3(12, 0.2f, 12),
            });

            // static batching em lotes (um Combine gigante seria um pico de vários ms)
            DreamBudget.CurrentStep = "batching";
            var kids = new List<GameObject>();
            foreach (Transform c in w.StaticRoot) kids.Add(c.gameObject);
            const int chunk = 24;
            for (int i = 0; i < kids.Count; i += chunk)
            {
                if (DreamBudget.Over) yield return null;
                var batch = kids.GetRange(i, Mathf.Min(chunk, kids.Count - i)).ToArray();
                StaticBatchingUtility.Combine(batch, w.StaticRoot.gameObject);
            }
            w.Log.Add($"[Dream] kit={(DreamKit.Ready ? DreamKit.Count + " malhas" : "AUSENTE (procedural)")} palette={Palette.Name} shadersSync={DreamMaterials.SyncShaderLoads}");
            done?.Invoke(w);
        }

        private static DreamTier _tier;
        private static Font _labelFont;
        /// <summary>Fonte embutida dos rótulos (a mesma da UI — normalmente já residente; buscada uma vez).</summary>
        private static Font LabelFont => _labelFont != null ? _labelFont : (_labelFont = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont);

        // ============================================================ materiais
        private static void CreateMaterials(DreamPalette p)
        {
            DreamMaterials.EdgeColor = p.Edge; DreamMaterials.EdgeGlow = 1f;
            float v = p.VeinAmount, ir = p.Irid;
            _isle = DreamMaterials.Surface("Isle", p.Stone, p.StoneTop, p.StoneVein, v, ir, 0.28f, 0.10f);
            _isleWarm = DreamMaterials.Surface("IsleWarm", p.Warm, p.WarmTop, p.WarmVein, v, ir, 0.28f, 0.10f);
            _isleSea = DreamMaterials.Surface("IsleSea", p.Sea, p.SeaTop, p.SeaVein, v, ir, 0.32f, 0.10f);
            _isleCocoon = DreamMaterials.Surface("IsleCocoon", p.Coc, p.CocTop, p.CocVein, v, ir, 0.3f, 0.10f);
            _porcelain = DreamMaterials.Surface("Porcelain", p.Porcelain, p.Porcelain * 1.08f, p.Edge, 0.12f, ir * 2f, 0.7f, 0.35f);
            _gold = DreamMaterials.Surface("Metal", p.Metal, p.MetalTop, p.Edge, 0.05f, ir * 1.5f, 0.78f, 0.3f);
            _bridge = DreamMaterials.Surface("Bridge", p.Bridge, p.Bridge * 1.1f, p.Edge * 0.7f, 0.12f, ir * 2f, 0.55f, 0.5f);
            _wall = DreamMaterials.Surface("Wall", p.Wall, p.WallTop, p.StoneVein, 0.25f, ir, 0.3f, 0.2f);
            _door = DreamMaterials.Surface("Door", p.Door, p.Door * 1.4f, p.Edge, 0.12f, ir, 0.35f, 0.4f);
            _book1 = DreamMaterials.Surface("Book1", p.Book1, p.Book1 * 1.3f, p.Edge, 0.06f, ir, 0.4f, 0.4f);
            _book2 = DreamMaterials.Surface("Book2", p.Book2, p.Book2 * 1.3f, p.Edge, 0.06f, ir, 0.4f, 0.4f);
            _book3 = DreamMaterials.Surface("Book3", p.Book3, p.Book3 * 1.3f, p.Edge, 0.06f, ir, 0.4f, 0.4f);
            _pages = DreamMaterials.Surface("Pages", p.Pages, p.Pages, p.Edge, 0.03f, 0.1f, 0.15f, 1.5f);
            _pearl = DreamMaterials.Surface("Pearl", p.Pearl, p.Pearl * 1.08f, p.StoneVein, 0.4f, ir * 2.4f, 0.75f, 0.22f);
            _shadowStone = DreamMaterials.Surface("ShadowStone", p.Shadow, p.Shadow * 1.6f, p.ShadowVein, 0.45f, ir * 0.5f, 0.3f, 0.18f);
            _roots = DreamMaterials.Surface("Roots", p.Shadow * 1.6f, p.Stone, p.StoneVein, 0.15f, 0f, 0.15f, 0.3f);
            foreach (var m in new[] { _porcelain, _gold, _pages, _pearl }) { m.SetFloat("_Crack", 0.12f); m.SetFloat("_Strata", 0f); m.SetFloat("_Bump", 0.25f); }
            foreach (var m in new[] { _book1, _book2, _book3, _door }) { m.SetFloat("_Crack", 0.25f); m.SetFloat("_Strata", 0.1f); m.SetFloat("_Bump", 0.4f); }
            foreach (var m in new[] { _isle, _isleWarm, _isleSea, _isleCocoon, _shadowStone, _wall }) { m.SetFloat("_DetailScale", 0.45f); m.SetFloat("_Crack", 0.6f); }
            // Contraste equilibrado do topo das ilhas (evita estouro de bloom/branco em 2.6x)
            foreach (var m in new[] { _isle, _isleWarm, _isleSea, _isleCocoon })
            {
                if (m == null) continue;
                var bc = m.GetColor("_BaseColor"); var tt = m.GetColor("_TopTint");
                m.SetColor("_BaseColor", new Color(bc.r * 1.38f, bc.g * 1.38f, bc.b * 1.38f, bc.a));
                m.SetColor("_TopTint", new Color(tt.r * 1.38f, tt.g * 1.38f, tt.b * 1.38f, tt.a));
            }
            _gold.SetFloat("_EdgeGlow", 1.6f); _gold.SetFloat("_Wrap", 0.1f);

            _veilGold = DreamMaterials.Veil("Accent", p.VeilAccent, p.VeilAccent * 1.5f, 0.3f);
            _veilCyan = DreamMaterials.Veil("Cool", p.VeilCool, p.VeilCool * 1.6f, 0.24f);
            _veilPink = DreamMaterials.Veil("Soft", p.VeilSoft, p.VeilSoft * 1.4f, 0.16f, 0f, 0.15f);
            _veilPortal = DreamMaterials.Veil("Portal", p.VeilPortal, p.VeilPortal * 1.5f, 0.55f, 0.8f, 0.5f);
            _veilWater = DreamMaterials.Veil("Water", p.VeilWater, p.VeilWater * 1.6f, 0.45f, 0f, 0.08f);
            _veilFissure = DreamMaterials.Veil("Fissure", p.VeilFissure, p.VeilFissure * 1.3f, 0.6f, 0f, 0.9f);
            _veilFissureGround = DreamMaterials.Veil("FissureGround", p.VeilFissure * 0.4f, p.VeilFissure * 0.6f, 0.35f, 0f, 0.6f);
            _veilWhale = DreamMaterials.Veil("Whale", p.VeilWhale, p.VeilWhale * 1.8f, 0.2f, 0f, 0.05f);
            _veilJelly = DreamMaterials.Veil("Jelly", p.VeilJelly, p.VeilJelly * 1.6f, 0.36f, 0f, 0.2f);

            _moteGold = DreamMaterials.Mote("Accent", p.MoteAccent);
            _moteCyan = DreamMaterials.Mote("Cool", p.MoteCool);
            _moteViolet = DreamMaterials.Mote("Soft", p.MoteSoft);
            _moteWater = DreamMaterials.Mote("Water", p.MoteWater, 1.4f);
            _moteRed = DreamMaterials.Mote("Ash", p.MoteAsh);

            // arte do Mayke (Resources/DreamAssets/Materials/[Fase/]<Slot>) vence o procedural
            _isle = DreamAssetSlots.Mat("Isle", _isle); _isleWarm = DreamAssetSlots.Mat("IsleWarm", _isleWarm);
            _isleSea = DreamAssetSlots.Mat("IsleSea", _isleSea); _isleCocoon = DreamAssetSlots.Mat("IsleCocoon", _isleCocoon);
            _porcelain = DreamAssetSlots.Mat("Porcelain", _porcelain); _gold = DreamAssetSlots.Mat("Metal", _gold);
            _bridge = DreamAssetSlots.Mat("Bridge", _bridge); _wall = DreamAssetSlots.Mat("Wall", _wall); _door = DreamAssetSlots.Mat("Door", _door);
            _book1 = DreamAssetSlots.Mat("Book1", _book1); _book2 = DreamAssetSlots.Mat("Book2", _book2); _book3 = DreamAssetSlots.Mat("Book3", _book3);
            _pages = DreamAssetSlots.Mat("Pages", _pages); _pearl = DreamAssetSlots.Mat("Pearl", _pearl);
            _shadowStone = DreamAssetSlots.Mat("ShadowStone", _shadowStone); _roots = DreamAssetSlots.Mat("Roots", _roots);
            _veilGold = DreamAssetSlots.Mat("Veil_Accent", _veilGold); _veilCyan = DreamAssetSlots.Mat("Veil_Cool", _veilCyan);
            _veilPink = DreamAssetSlots.Mat("Veil_Soft", _veilPink); _veilPortal = DreamAssetSlots.Mat("Veil_Portal", _veilPortal);
            _veilWater = DreamAssetSlots.Mat("Veil_Water", _veilWater); _veilFissure = DreamAssetSlots.Mat("Veil_Fissure", _veilFissure);
            _veilFissureGround = DreamAssetSlots.Mat("Veil_FissureGround", _veilFissureGround);
            _veilWhale = DreamAssetSlots.Mat("Veil_Whale", _veilWhale); _veilJelly = DreamAssetSlots.Mat("Veil_Jelly", _veilJelly);
            _moteGold = DreamAssetSlots.Mat("Mote_Accent", _moteGold); _moteCyan = DreamAssetSlots.Mat("Mote_Cool", _moteCyan);
            _moteViolet = DreamAssetSlots.Mat("Mote_Soft", _moteViolet); _moteWater = DreamAssetSlots.Mat("Mote_Water", _moteWater);
            _moteRed = DreamAssetSlots.Mat("Mote_Ash", _moteRed);

            // Água física realista padronizada do jogo (mesmas ondas de Gerstner/ótica; muda só a paleta do tier do sonho)
            _dreamWater = RealisticWaterSurfaceLibrary.LoadUnifiedShader() != null
                ? RealisticWaterSurfaceLibrary.CreateWaterMaterial(DreamWaterPresetForTier(_tier), $"Dream_Water_{_tier}", useUvEdgeFallback: true)
                : _veilWater;
            _dreamWater = DreamAssetSlots.Mat("Water_Surface", _dreamWater);
        }

        private static Material _dreamWater;

        public static RealisticWaterPreset DreamWaterPresetForTier(DreamTier tier)
        {
            switch (tier)
            {
                case DreamTier.Lucido: return RealisticWaterPreset.DreamLucidCyan;
                case DreamTier.Pesadelo: return RealisticWaterPreset.DreamNightmareCrimson;
                default: return RealisticWaterPreset.DreamAstralBlue;
            }
        }

        // ============================================================ helpers
        public static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }

        private static GameObject Obj(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 scale, bool meshCollider = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localRotation = rot; go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            if (meshCollider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            var art = DreamAssetSlots.Prop(name);
            if (art != null)
            {
                mr.enabled = false; // placeholder invisível; colisor e lógica continuam iguais
                var inst = Object.Instantiate(art, go.transform, false); inst.name = art.name;
            }
            return go;
        }

        public static readonly string[] RequiredDreamAssetNames =
        {
            "dream_nightmare_boss",
            "dream_chest",
            "dream_floating_tome",
            "dream_escher_stairway",
            "dream_lucid_archway_door",
            "dream_astral_portal",
            "dream_abyss_pillar",
            "dream_giant_astral_key",
            "dream_ethereal_jellyfish",
            "dream_aura_orb",
            "dream_veil_membrane",
            "dream_door_leaf",
            "dream_labyrinth_wall",
            "dream_hall_platform",
            "dream_tome_closed",
            "dream_stair_step",
            "dream_crystal_beam",
            "dream_hourglass_frame",
            "dream_sky_monolith",
            "dream_astral_avatar_fallback"
        };

        private static readonly Dictionary<string, GameObject> DreamAssetCache =
            new Dictionary<string, GameObject>(System.StringComparer.OrdinalIgnoreCase);

        public static GameObject LoadDreamAssetPrefab(string assetName)
        {
            if (string.IsNullOrEmpty(assetName)) return null;
            if (DreamAssetCache.TryGetValue(assetName, out var cached) && cached != null) return cached;
            var loaded = Resources.Load<GameObject>("DreamAssets/" + assetName);
            DreamAssetCache[assetName] = loaded;
            return loaded;
        }

        private static Transform FindChildRecursive(Transform root, string exactName)
        {
            if (root == null || string.IsNullOrEmpty(exactName)) return null;
            if (string.Equals(root.name, exactName, System.StringComparison.OrdinalIgnoreCase)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChildRecursive(root.GetChild(i), exactName);
                if (found != null) return found;
            }
            return null;
        }

        private static void EnsureDreamAssetMaterials(
            GameObject inst,
            Material veilOverride = null,
            Material opaqueOverride = null,
            bool replaceAllWithVeil = false,
            bool shadows = true)
        {
            if (inst == null) return;
            Material safeFallback = opaqueOverride ?? _gold ?? _porcelain;
            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            for (int ri = 0; ri < renderers.Length; ri++)
            {
                var r = renderers[ri];
                if (r == null) continue;
                if (!shadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                if (replaceAllWithVeil && veilOverride != null)
                {
                    var mats = r.sharedMaterials;
                    int count = mats != null && mats.Length > 0 ? mats.Length : 1;
                    var arr = new Material[count];
                    for (int i = 0; i < count; i++) arr[i] = veilOverride;
                    r.sharedMaterials = arr;
                    continue;
                }

                var shared = r.sharedMaterials;
                if (shared == null || shared.Length == 0)
                {
                    if (safeFallback != null) r.sharedMaterial = safeFallback;
                    continue;
                }

                bool changed = false;
                for (int mi = 0; mi < shared.Length; mi++)
                {
                    var m = shared[mi];
                    string mname = m != null && m.name != null ? m.name : "";
                    bool isVeilSlot = mname.IndexOf("Veil", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || mname.IndexOf("Vortex", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || mname.IndexOf("Membrane", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || mname.IndexOf("BellVeil", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || mname.IndexOf("TentacleVeil", System.StringComparison.OrdinalIgnoreCase) >= 0;

                    if (veilOverride != null && isVeilSlot)
                    {
                        shared[mi] = veilOverride;
                        changed = true;
                    }
                    else if (opaqueOverride != null && !isVeilSlot)
                    {
                        shared[mi] = opaqueOverride;
                        changed = true;
                    }
                    else if (m == null || InteractableVisualGuard.IsErrorShader(m.shader))
                    {
                        shared[mi] = isVeilSlot && veilOverride != null ? veilOverride : safeFallback;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = shared;
            }
        }

        private static GameObject SpawnDreamAsset(
            string assetName,
            string instanceName,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            Material veilOverride = null,
            Material opaqueOverride = null,
            bool replaceAllWithVeil = false,
            bool shadows = true)
        {
            var prefab = LoadDreamAssetPrefab(assetName);
            GameObject go;
            if (prefab != null)
            {
                go = Object.Instantiate(prefab, parent, false);
                go.name = instanceName;
                go.transform.localPosition = localPos;
                go.transform.localRotation = localRot;
                go.transform.localScale = localScale;
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) Kill(c);
                EnsureDreamAssetMaterials(go, veilOverride, opaqueOverride, replaceAllWithVeil, shadows);
            }
            else
            {
                // Fallback procedural zero-primitivo caso o prefab esteja ausente em teste isolado.
                go = new GameObject(instanceName);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = localPos;
                go.transform.localRotation = localRot;
                go.transform.localScale = localScale;
                go.AddComponent<MeshFilter>().sharedMesh = DreamMeshes.Crystal(1.0f, 0.5f, 6, 7, instanceName + "_Fallback", Color.white);
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = veilOverride ?? opaqueOverride ?? _gold;
                if (!shadows) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go;
        }

        private static void AttachMeshColliderFromVisual(GameObject go)
        {
            if (go == null) return;
            var mf = go.GetComponentInChildren<MeshFilter>(true);
            if (mf != null && mf.sharedMesh != null && mf.gameObject.GetComponent<Collider>() == null)
                mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        }

        private static DreamInteractableStation AttachInteractableStation(
            GameObject go,
            string id,
            DreamInteractableKind kind,
            float searchRadius)
        {
            if (go == null) return null;
            var st = go.GetComponent<DreamInteractableStation>() ?? go.AddComponent<DreamInteractableStation>();
            st.StationId = id ?? go.name;
            st.Kind = kind;
            st.SearchRadiusMeters = searchRadius;
            return st;
        }

        public enum KitCollider { None, Mesh, Box }

        /// <summary>
        /// Instancia uma peça do kit do Blender (LOD0 + LOD1 com LODGroup). Colisor: malha LOD1 (leve) ou caixa dos limites.
        /// Devolve null se o kit não carregou — o chamador usa a geometria procedural de reserva.
        /// </summary>
        private static GameObject Kit(string piece, string name, Transform parent, Material mat, Vector3 pos, Quaternion rot, Vector3 scale,
            KitCollider col = KitCollider.None, bool shadows = true)
        {
            var ovr = DreamAssetSlots.Model(piece);
            if (ovr != null) return KitOverride(ovr, name, parent, pos, rot, scale, col, shadows);
            var m0 = DreamKit.Get(piece + "_LOD0");
            if (m0 == null) return null;
            var m1 = DreamKit.Get(piece + "_LOD1") ?? m0;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localRotation = rot; go.transform.localScale = scale;
            Renderer MakeLod(string n, Mesh mesh)
            {
                var c = new GameObject(n); c.transform.SetParent(go.transform, false);
                c.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = c.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
                if (!shadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return r;
            }
            var r0 = MakeLod("LOD0", m0);
            if (m1 != m0)
            {
                var r1 = MakeLod("LOD1", m1);
                r1.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var lg = go.AddComponent<LODGroup>();
                lg.SetLODs(new[] { new LOD(0.12f, new[] { r0 }), new LOD(0.0015f, new[] { r1 }) });
                lg.RecalculateBounds();
            }
            if (col == KitCollider.Mesh) go.AddComponent<MeshCollider>().sharedMesh = m1;
            else if (col == KitCollider.Box) { var bc = go.AddComponent<BoxCollider>(); bc.center = m0.bounds.center; bc.size = m0.bounds.size; }
            return go;
        }

        /// <summary>Modelo do Mayke no lugar da peça do kit: mesmo pivô/unidades do placeholder, materiais próprios do modelo,
        /// colisor gerado se o modelo não trouxer um (Mesh = MeshCollider por malha; Box = caixa dos limites).</summary>
        private static GameObject KitOverride(GameObject prefab, string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, KitCollider col, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localRotation = rot; go.transform.localScale = scale;
            var inst = Object.Instantiate(prefab, go.transform, false);
            inst.name = prefab.name;
            if (!shadows) foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (col != KitCollider.None && inst.GetComponentInChildren<Collider>(true) == null)
            {
                if (col == KitCollider.Mesh)
                    foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mf.sharedMesh == null) continue;
                        if (mf.GetComponentInParent<LODGroup>() is LODGroup lg && lg.GetLODs().Length > 1 && System.Array.IndexOf(lg.GetLODs()[0].renderers, mf.GetComponent<Renderer>()) < 0) continue; // só LOD0
                        mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                    }
                else
                {
                    var b = new Bounds(); bool has = false;
                    foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mf.sharedMesh == null) continue;
                        var mb = mf.sharedMesh.bounds;
                        var c = go.transform.InverseTransformPoint(mf.transform.TransformPoint(mb.center));
                        var e = Vector3.Scale(mb.size, Abs(mf.transform.lossyScale)); e = new Vector3(e.x / Mathf.Max(1e-4f, Mathf.Abs(go.transform.lossyScale.x)), e.y / Mathf.Max(1e-4f, Mathf.Abs(go.transform.lossyScale.y)), e.z / Mathf.Max(1e-4f, Mathf.Abs(go.transform.lossyScale.z)));
                        var nb = new Bounds(c, e);
                        if (!has) { b = nb; has = true; } else b.Encapsulate(nb);
                    }
                    if (has) { var bc = go.AddComponent<BoxCollider>(); bc.center = b.center; bc.size = b.size; }
                }
            }
            return go;
        }

        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        private static readonly string[] IslandPieces = { "IslandA", "IslandB", "IslandC" };

        private static GameObject Island(DreamWorld w, string name, Vector3 topCenter, float radius, float depth, int seed, Material mat)
        {
            var rot = Quaternion.Euler(0f, seed * 37f % 360f, 0f);
            string piece = IslandPieces[Mathf.Abs(seed) % 3];
            // rocha do kit (bordas erodidas, estratos, estalactites) + raízes penduradas; topo em y=0, raio 1, profundidade ~1.08
            var go = Kit(piece, name, w.StaticRoot, mat, topCenter, rot, new Vector3(radius, depth * 0.9f, radius), KitCollider.Mesh);
            if (go == null)
                return Obj(name, w.StaticRoot, DreamMeshes.FloatingIsland(radius, depth, seed, 0.3f, 12, 56), mat, topCenter, rot, Vector3.one, true);
            // ilha do Mayke sem slot de raízes próprio = as raízes já vêm no modelo dele (não mistura com o placeholder)
            if (DreamAssetSlots.Model(piece) == null || DreamAssetSlots.Model(piece + "_Roots") != null)
            Kit(piece + "_Roots", name + "_Roots", w.StaticRoot, _roots ?? mat, topCenter, rot, new Vector3(radius, depth * 0.9f, radius), KitCollider.None, false);
            return go;
        }

        private static Material _roots;

        private static GameObject Rock(string name, Transform parent, Material mat, Vector3 pos, Quaternion rot, float size, int seed)
        {
            var go = Kit(IslandPieces[Mathf.Abs(seed) % 3], name, parent, mat, pos, rot, new Vector3(size, size * 1.2f, size), KitCollider.None, false);
            return go ?? Obj(name, parent, DreamMeshes.FloatingIsland(size, size * 1.2f, seed, 0.3f, 4, 14), mat, pos, rot, Vector3.one);
        }

        private static Transform Anchor(DreamWorld w, string name, Vector3 pos, float yaw)
        {
            var t = new GameObject("Anchor_" + name).transform;
            t.SetParent(w.Root, false); t.position = pos + Vector3.up * 0.1f; t.rotation = Quaternion.Euler(0, yaw, 0);
            return t;
        }

        private static Light PointLight(DreamWorld w, string name, Vector3 pos, Color c, float intensity, float range)
        {
            var go = new GameObject("Light_" + name); go.transform.SetParent(w.DynamicRoot, false); go.transform.position = pos;
            var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
            w.Lights.Add(l);
            return l;
        }

        /// <summary>Prefab de VFX do Mayke (Resources/DreamAssets/VFX/[Fase/]&lt;Slot&gt;) na posição de mundo dada; null = usar o procedural.</summary>
        private static ParticleSystem VfxOverride(string slot, Transform parent, Vector3 worldPos)
        {
            var prefab = DreamAssetSlots.Vfx(slot);
            if (prefab == null) return null;
            var inst = Object.Instantiate(prefab, parent, false);
            inst.name = slot; inst.transform.position = worldPos;
            var ps = inst.GetComponentInChildren<ParticleSystem>(true);
            if (ps == null) { Debug.LogWarning($"[DreamAssets] VFX/{slot} sem ParticleSystem — usando o procedural."); Kill(inst); }
            return ps;
        }

        private static ParticleSystem Particles(string name, Transform parent, Vector3 pos, Material mat, float rate, float life, float size, Vector3 velocity,
            ParticleSystemShapeType shape, Vector3 shapeScale, Color colA, Color colB, int max = 400, float noise = 0.4f, bool world = true)
        {
            var go = new GameObject("FX_" + name); go.transform.SetParent(parent, false); go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.duration = 5f; main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startColor = new ParticleSystem.MinMaxGradient(colA, colB);
            main.maxParticles = max; main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.prewarm = DreamBudget.Synchronous; // build orçado: pré-aquecimento espalhado no fim (PrewarmPending)
            if (!DreamBudget.Synchronous) PendingPrewarm.Add(ps);
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = shape; sh.scale = shapeScale;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(velocity.x); vel.y = new ParticleSystem.MinMaxCurve(velocity.y); vel.z = new ParticleSystem.MinMaxCurve(velocity.z);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            if (noise > 0f) { var nz = ps.noise; nz.enabled = true; nz.strength = noise; nz.frequency = 0.35f; nz.scrollSpeed = 0.2f; }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        private static readonly List<ParticleSystem> PendingPrewarm = new List<ParticleSystem>();

        private static IEnumerator PrewarmPending()
        {
            foreach (var ps in PendingPrewarm)
            {
                if (ps == null) continue;
                if (DreamBudget.Over) yield return null;
                ps.Simulate(Mathf.Min(ps.main.startLifetime.constantMax, 6f), true, true);
                ps.Play(true);
            }
            PendingPrewarm.Clear();
        }

        private static void Spin(DreamWorld w, Transform t, Vector3 axis, float degPerSec) { w.Spinners.Add(t); w.SpinnerAxes.Add(axis); w.SpinnerSpeeds.Add(degPerSec); }
        private static void Bob(DreamWorld w, Transform t) { w.Bobbers.Add(t); w.BobberBase.Add(t.position); }

        private static List<Vector2> P(params float[] xy)
        {
            var l = new List<Vector2>(xy.Length / 2);
            for (int i = 0; i + 1 < xy.Length; i += 2) l.Add(new Vector2(xy[i], xy[i + 1]));
            return l;
        }

        private sealed class DreamCacheProximityReveal : MonoBehaviour
        {
            private const float RevealDistSq = 15f * 15f;
            private const float HideDistSq = 18.5f * 18.5f;
            private Renderer[] _renderers;
            private bool _shown = true;

            private void Start()
            {
                if (!Application.isPlaying) return;
                _renderers = GetComponentsInChildren<Renderer>(true);
                SetVisible(false);
            }

            private void Update()
            {
                if (!Application.isPlaying || _renderers == null || _renderers.Length == 0) return;
                var cam = Camera.main;
                if (cam == null) return;
                Vector3 d = transform.position - cam.transform.position;
                float sq = d.x * d.x + d.y * d.y + d.z * d.z;
                if (!_shown && sq <= RevealDistSq) SetVisible(true);
                else if (_shown && sq >= HideDistSq) SetVisible(false);
            }

            private void SetVisible(bool visible)
            {
                _shown = visible;
                if (_renderers == null) return;
                for (int i = 0; i < _renderers.Length; i++)
                {
                    if (_renderers[i] != null) _renderers[i].enabled = visible;
                }
            }
        }

        private static DreamInteractable Chest(DreamWorld w, string name, Vector3 pos, float yaw, bool rare, bool withParticles = true, bool showGlowOrb = true, bool proximityReveal = false)
        {
            var root = new GameObject("DreamChest_" + name).transform; root.SetParent(w.DynamicRoot, false);
            root.position = pos; root.rotation = Quaternion.Euler(0, yaw, 0);

            var chestGo = SpawnDreamAsset("dream_chest", "ChestVisual", root, Vector3.zero, Quaternion.identity, Vector3.one);
            if (rare && chestGo != null)
            {
                var renderers = chestGo.GetComponentsInChildren<Renderer>(true);
                for (int ri = 0; ri < renderers.Length; ri++)
                {
                    var r = renderers[ri];
                    if (r == null) continue;
                    var mats = r.sharedMaterials;
                    if (mats == null || mats.Length == 0) continue;
                    bool changed = false;
                    for (int mi = 0; mi < mats.Length; mi++)
                    {
                        var m = mats[mi];
                        string mn = m != null && m.name != null ? m.name : "";
                        if (mn.IndexOf("Body", System.StringComparison.OrdinalIgnoreCase) >= 0 && _shadowStone != null)
                        {
                            mats[mi] = _shadowStone;
                            changed = true;
                        }
                        else if (mn.IndexOf("RuneGem", System.StringComparison.OrdinalIgnoreCase) >= 0 && _veilFissure != null)
                        {
                            mats[mi] = _veilFissure;
                            changed = true;
                        }
                    }
                    if (changed) r.sharedMaterials = mats;
                }
            }

            var lid = FindChildRecursive(chestGo.transform, "DreamChest_Lid") ?? chestGo.transform;
            var bc = root.gameObject.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.52f, 0f);
            bc.size = new Vector3(1.42f, 1.04f, 1.00f);

            GameObject glow = null;
            if (showGlowOrb)
            {
                glow = SpawnDreamAsset(
                    "dream_aura_orb",
                    "Glow",
                    root,
                    new Vector3(0f, 0.96f, 0f),
                    Quaternion.identity,
                    Vector3.one * 0.95f,
                    veilOverride: rare ? _veilFissure : _veilGold,
                    replaceAllWithVeil: true,
                    shadows: false);
            }

            ParticleSystem motes = null;
            if (withParticles)
            {
                motes = Particles(name + "_motes", root, pos + Vector3.up * 0.9f, rare ? _moteRed : _moteGold, 10f, 2.4f, 0.14f, new Vector3(0, 0.5f, 0),
                    ParticleSystemShapeType.Sphere, Vector3.one * 0.8f, Color.white, new Color(1, 1, 1, 0.6f), 40, 0.3f);
            }
            if (proximityReveal)
            {
                root.gameObject.AddComponent<DreamCacheProximityReveal>();
            }
            AttachInteractableStation(root.gameObject, root.name, rare ? DreamInteractableKind.AbyssChest : DreamInteractableKind.Chest, 2.4f);

            var it = new DreamInteractable { T = root, Radius = 2.4f, PromptPt = rare ? DreamLines.ChestRare.Pt : DreamLines.PromptChest.Pt, PromptEn = rare ? DreamLines.ChestRare.En : DreamLines.PromptChest.En };
            it.OnUse = () =>
            {
                if (lid != null) lid.localRotation = Quaternion.Euler(-105f, 0f, 0f);
                if (glow != null) glow.SetActive(false);
                if (motes != null) motes.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            };
            w.Interactables.Add(it);
            return it;
        }

        /// <summary>
        /// Curadoria visual de 48 baús cênicos principais (com aura/partículas, espaçamento generoso) + caches
        /// secundários distribuídos no perímetro com revelação por proximidade em PlayMode (preservando >= 300
        /// estações exigidas pelos testes EditMode).
        /// </summary>
        private static IEnumerator BuildScatteredDreamChests(DreamWorld w)
        {
            Physics.SyncTransforms();

            int seed = unchecked(0x51A7F3 ^ (DreamWorldDirector.DreamVisitCount * 7919) ^ (Application.isPlaying ? System.Environment.TickCount : 1337));
            var rng = new System.Random(seed);

            var existingPoints = new List<Vector3>(384);
            for (int i = 0; i < w.Interactables.Count; i++)
                if (w.Interactables[i]?.T != null) existingPoints.Add(w.Interactables[i].T.position);

            var avoidPoints = new List<Vector3>(16) { w.HeroSpawn, w.PartnerSpawn };
            for (int i = 0; i < w.RegionAnchors.Count; i++)
                if (w.RegionAnchors[i] != null) avoidPoints.Add(w.RegionAnchors[i].position);

            // 48 baús cênicos visíveis imediatamente + caches ocultos por proximidade (~312+ totais >= 300)
            var regions = new (string tag, Vector3 center, float radius, int heroCount, int totalCount)[]
            {
                ("Hearth",        Hearth,                                   18.5f, 5, 38),
                ("Hourglass",     Hourglass,                                29.0f, 9, 60),
                ("HourglassSat1", Hourglass + new Vector3(-44f, 9f, 18f),    7.6f, 2, 10),
                ("HourglassSat2", Hourglass + new Vector3(40f, -4f, 26f),    5.8f, 2,  8),
                ("Library",       Library,                                  24.5f, 8, 50),
                ("Doors",         Doors + new Vector3(0f, -0.6f, 0f),       32.0f, 8, 58),
                ("Sea",           Sea,                                      30.0f, 8, 52),
                ("SkyIsle",       SkyIsle,                                  11.0f, 2, 14),
                ("Cocoon",        Cocoon,                                   21.0f, 4, 24),
            };

            int totalPlaced = 0;
            int heroPlaced = 0;
            for (int r = 0; r < regions.Length; r++)
            {
                var reg = regions[r];
                int placedHere = 0;
                int maxAttempts = reg.totalCount * 16;

                for (int attempt = 0; attempt < maxAttempts && placedHere < reg.totalCount; attempt++)
                {
                    bool isHeroScenic = placedHere < reg.heroCount;
                    float minSpacing = isHeroScenic ? 5.2f : (attempt < reg.totalCount * 9 ? 2.25f : 1.45f);
                    float minSpacingSq = minSpacing * minSpacing;
                    float u = (float)rng.NextDouble();
                    float dist = isHeroScenic
                        ? Mathf.Lerp(reg.radius * 0.25f, reg.radius * 0.78f, Mathf.Sqrt(u))
                        : Mathf.Lerp(reg.radius * 0.35f, reg.radius, Mathf.Sqrt(u));
                    float angle = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                    float wx = reg.center.x + Mathf.Cos(angle) * dist;
                    float wz = reg.center.z + Mathf.Sin(angle) * dist;

                    bool tooCloseToAvoid = false;
                    for (int a = 0; a < avoidPoints.Count; a++)
                    {
                        float dx = wx - avoidPoints[a].x;
                        float dz = wz - avoidPoints[a].z;
                        if (dx * dx + dz * dz < 3.6f * 3.6f) { tooCloseToAvoid = true; break; }
                    }
                    if (tooCloseToAvoid) continue;

                    bool tooCloseToChest = false;
                    for (int e = 0; e < existingPoints.Count; e++)
                    {
                        float dx = wx - existingPoints[e].x;
                        float dz = wz - existingPoints[e].z;
                        if (dx * dx + dz * dz < minSpacingSq) { tooCloseToChest = true; break; }
                    }
                    if (tooCloseToChest) continue;

                    // Amostra o piso sólido da ilha; evita topo de ampulhetas, livros gigantes e pilares
                    float wy = reg.center.y + 0.04f;
                    bool hasFloor = false;
                    if (Physics.Raycast(new Vector3(wx, reg.center.y + 14f, wz), Vector3.down, out var hit, 20f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (hit.normal.y >= 0.65f && Mathf.Abs(hit.point.y - reg.center.y) <= 2.6f)
                        {
                            wy = hit.point.y + 0.03f;
                            hasFloor = true;
                        }
                        else
                        {
                            continue; // obstruído por prop alto (ampulheta / estante / coluna)
                        }
                    }
                    else if (attempt < reg.totalCount * 12)
                    {
                        continue;
                    }

                    if (!hasFloor && dist > reg.radius * 0.80f) continue;

                    Vector3 pos = new Vector3(wx, wy, wz);
                    float yaw = (float)(rng.NextDouble() * 360.0);
                    bool rare = _tier == DreamTier.Pesadelo ? rng.NextDouble() < 0.14 : rng.NextDouble() < 0.06;
                    bool withParticles = isHeroScenic && (heroPlaced % 4) == 0;

                    Chest(w, $"Scatter_{reg.tag}_{placedHere:00}", pos, yaw, rare, withParticles, showGlowOrb: isHeroScenic, proximityReveal: !isHeroScenic);
                    existingPoints.Add(pos);
                    placedHere++;
                    totalPlaced++;
                    if (isHeroScenic) heroPlaced++;

                    if ((totalPlaced & 7) == 0 && DreamBudget.Over) yield return null;
                }
                if (DreamBudget.Over) yield return null;
            }
            w.Log.Add($"[DreamChests] scenic={heroPlaced} scattered={totalPlaced} total={w.Interactables.FindAll(i => i?.T != null && i.T.name.StartsWith("DreamChest_")).Count} visit={DreamWorldDirector.DreamVisitCount}");
        }

        /// <summary>Livro do kit (capa com cantoneiras/fecho + miolo de páginas) com reserva AAA dream_tome_closed.</summary>
        private static GameObject Book(Transform parent, Material cover, Vector3 pos, Quaternion rot, Vector3 size, bool collider)
        {
            var root = new GameObject("Book"); root.transform.SetParent(parent, false); root.transform.localPosition = pos; root.transform.localRotation = rot;
            var c = Kit("BookCover", "Cover", root.transform, cover, Vector3.zero, Quaternion.identity, size, collider ? KitCollider.Box : KitCollider.None);
            if (c == null)
            {
                var tome = SpawnDreamAsset("dream_tome_closed", "TomeClosed", root.transform, Vector3.zero, Quaternion.identity, size);
                if (collider && tome != null)
                {
                    var bc = root.AddComponent<BoxCollider>();
                    bc.size = size;
                }
                return root;
            }
            Kit("BookPages", "Pages", root.transform, _pages, Vector3.zero, Quaternion.identity, size);
            return root;
        }

        private static SurrealTeleporter Teleporter(DreamWorld w, string name, Vector3 pos, float yaw, SurrealTeleporter.TriggerMode mode,
            SurrealTeleporter.CrossingRule crossing, Transform dest, Vector3 halfExtents, Color flash)
        {
            var go = new GameObject("Teleporter_" + name); go.transform.SetParent(w.DynamicRoot, false);
            go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var tp = go.AddComponent<SurrealTeleporter>();
            tp.Mode = mode; tp.Crossing = crossing; tp.Destination = dest; tp.HalfExtents = halfExtents; tp.FlashColor = flash;
            w.Teleporters.Add(tp);
            return tp;
        }

        // ============================================================ regiões
        private static IEnumerator BuildHearth(DreamWorld w)
        {
            if (DreamBudget.Over) yield return null;
            Island(w, "Isle_Hearth", Hearth, 21f, 26f, 11, _isle);
            w.RegionAnchors.Add(Anchor(w, "Hearth", Hearth + new Vector3(0, 0, -6), 0f));
            w.HeroSpawn = Hearth + new Vector3(0f, 0.1f, -6f); w.HeroSpawnYaw = 0f;
            w.PartnerSpawn = Hearth + new Vector3(2.4f, 0.1f, -8f);

            // fogueira que não queima: chamas violetas em cristais flutuando sobre um anel de pedras que orbitam
            var fire = new GameObject("DreamHearth").transform; fire.SetParent(w.DynamicRoot, false); fire.position = Hearth + new Vector3(0, 0.2f, 2f);
            for (int i = 0; i < 9; i++)
            {
                if (DreamBudget.Over) yield return null;
                float a = i / 9f * Mathf.PI * 2f;
                var stone = Obj("OrbitStone_" + i, fire, DreamMeshes.Crystal(0.6f, 0.45f, 6, i + 3, "Stone", Color.white), _pearl,
                    new Vector3(Mathf.Cos(a) * 1.8f, 0.3f + 0.25f * Mathf.Sin(i), Mathf.Sin(a) * 1.8f), Quaternion.Euler(i * 23f, i * 47f, 0), Vector3.one);
                stone.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Spin(w, fire, Vector3.up, 9f);
            var flame = SpawnDreamAsset("dream_sky_monolith", "FlameCrystal", fire, new Vector3(0f, 1.15f, 0f), Quaternion.identity, Vector3.one * 0.28f, veilOverride: _veilPortal, replaceAllWithVeil: true, shadows: false);
            Spin(w, flame.transform, Vector3.up, -30f);
            if (VfxOverride("HearthFire", fire, fire.position + Vector3.up * 0.8f) == null)
            Particles("HearthFlames", fire, fire.position + Vector3.up * 0.8f, _moteViolet, 45f, 1.8f, 0.55f, new Vector3(0, 1.4f, 0),
                ParticleSystemShapeType.Circle, new Vector3(0.7f, 0.7f, 0.7f), new Color(1, 0.8f, 1, 1), new Color(0.6f, 0.4f, 1, 0.7f), 160, 0.6f);
            PointLight(w, "Hearth", fire.position + Vector3.up * 2f, new Color(0.85f, 0.55f, 1.0f), 3.2f, 22f);

            // flores-sino de luz (somem no pesadelo)
            for (int i = 0; i < 14; i++)
            {
                if (DreamBudget.Over) yield return null;
                float a = i * 2.39996f; float r = 6f + (i % 5) * 2.6f;
                var p = Hearth + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                var stem = Obj("BellFlower_" + i, w.StaticRoot,
                    DreamMeshes.Lathe(P(0.07f, 0f, 0.05f, 0.6f, 0.04f, 1.3f, 0.06f, 1.75f, 0.2f, 1.97f, 0.42f, 1.92f, 0.56f, 1.72f, 0.63f, 1.45f, 0.52f, 1.5f), 24, "Bell", new Color(0.5f, 0.9f, 0.7f), new Color(1f, 0.8f, 1f)),
                    _isleCocoon, p, Quaternion.Euler(Mathf.Sin(i) * 12f, i * 40f, Mathf.Cos(i) * 12f), Vector3.one * (0.8f + (i % 3) * 0.35f));
                w.CalmOnly.Add(stem);
                // botão de luz pendurado dentro do sino (lê como flor-lanterna, não poste preto)
                var bud = Obj("BellBud", stem.transform, DreamMeshes.Crystal(0.32f, 0.16f, 6, 40 + i, "Bud", Color.white), i % 3 == 0 ? _veilCyan : _veilGold,
                    new Vector3(0f, 1.38f, 0f), Quaternion.identity, Vector3.one, false);
                bud.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // fissuras no chão (6º cristal)
            for (int i = 0; i < 5; i++)
            {
                if (DreamBudget.Over) yield return null;
                var crack = Obj("GroundFissure_" + i, w.DynamicRoot,
                    DreamMeshes.Ribbon(Vector3.zero, new Vector3(Mathf.Cos(i * 1.3f) * 9f, 0f, Mathf.Sin(i * 1.3f) * 9f), 0.13f, 0f, 16, 0.02f, "Crack", 40f),
                    _veilFissureGround, Hearth + new Vector3(Mathf.Cos(i * 2.1f) * 4f, 0.06f, Mathf.Sin(i * 2.1f) * 4f), Quaternion.identity, Vector3.one);
                w.FissureObjects.Add(crack);
            }
        }

        private static IEnumerator BuildHourglassGarden(DreamWorld w)
        {
            if (DreamBudget.Over) yield return null;
            Island(w, "Isle_Hourglass", Hourglass, 32f, 34f, 23, _isleWarm);
            Island(w, "Isle_Hourglass_Sat1", Hourglass + new Vector3(-44f, 9f, 18f), 9f, 14f, 24, _isleWarm);
            Island(w, "Isle_Hourglass_Sat2", Hourglass + new Vector3(40f, -4f, 26f), 7f, 11f, 25, _isleWarm);
            w.RegionAnchors.Add(Anchor(w, "Hourglass", Hourglass + new Vector3(0, 0, -20), 0f));

            // 3 ampulhetas gigantes (14–20 m) — vidro de véu, moldura de ouro, areia escorrendo PARA CIMA
            var hg = P(0.2f, 0f, 3.2f, 0.4f, 3.6f, 2f, 2.6f, 5f, 0.6f, 7f, 0.35f, 7.5f, 0.6f, 8f, 2.6f, 10f, 3.6f, 13f, 3.2f, 14.6f, 0.2f, 15f);
            var glass = DreamMeshes.Lathe(hg, 36, "HourglassGlass", Color.white, Color.white);
            Vector3[] spots = { new Vector3(-14, 0, 6), new Vector3(12, 0, 12), new Vector3(2, 0, -6) };
            float[] scales = { 1.25f, 0.95f, 0.75f };
            for (int i = 0; i < spots.Length; i++)
            {
                if (DreamBudget.Over) yield return null;
                var basePos = Hourglass + spots[i];
                var root = new GameObject("GiantHourglass_" + i).transform; root.SetParent(w.StaticRoot, false); root.position = basePos;
                root.rotation = Quaternion.Euler(i == 1 ? 8f : 0f, i * 50f, i == 2 ? -12f : 0f); root.localScale = Vector3.one * scales[i];
                Obj("Glass", root, glass, _veilCyan, Vector3.zero, Quaternion.identity, Vector3.one);
                var blockerGo = new GameObject("Blocker");
                blockerGo.transform.SetParent(root, false);
                var blockerCol = blockerGo.AddComponent<CapsuleCollider>();
                blockerCol.center = new Vector3(0f, 7.5f, 0f);
                blockerCol.radius = 3.1f;
                blockerCol.height = 15.0f;
                // moldura do kit ou monumento astronômico AAA dream_hourglass_frame (zero primitivos)
                if (Kit("HourglassFrame", "Frame", root, _gold, Vector3.zero, Quaternion.identity, Vector3.one) == null)
                    SpawnDreamAsset("dream_hourglass_frame", "Frame", root, Vector3.zero, Quaternion.identity, Vector3.one);
                // areia: monte embaixo, cone no topo (invertido: a de cima está cheia)
                Obj("SandTop", root, DreamMeshes.Lathe(P(0.1f, 9f, 2.4f, 10.2f, 3.0f, 12.5f, 0.1f, 13.6f), 24, "Sand", Color.white, Color.white), _isleWarm, Vector3.zero, Quaternion.identity, Vector3.one);
                Particles("SandUp_" + i, root, root.position + Vector3.up * 3f * scales[i], _moteGold, 60f, 2.2f, 0.18f, new Vector3(0, 3.2f * scales[i], 0),
                    ParticleSystemShapeType.Circle, Vector3.one * 0.25f, new Color(1, 0.85f, 0.5f, 1), new Color(1, 0.7f, 0.3f, 0.8f), 200, 0.08f);
            }
            // xícara gigante com um lago (ninguém sabe de quem é)
            var cup = Obj("GiantTeacup", w.StaticRoot,
                DreamMeshes.Lathe(P(0.1f, 0f, 3.5f, 0.1f, 4.2f, 0.6f, 6.5f, 3.2f, 7.2f, 6.2f, 7.0f, 6.4f, 6.4f, 6.0f, 5.8f, 3.0f, 3.8f, 0.9f, 0.1f, 0.8f), 48, "Teacup", new Color(0.95f, 0.9f, 1f), Color.white),
                _porcelain, Hourglass + new Vector3(-30f, -0.3f, -10f), Quaternion.Euler(9f, 0f, -14f), Vector3.one, true);
            var teacupLake = Obj("TeacupLake", cup.transform,
                RealisticWaterSurfaceLibrary.CreateSubdividedDiscMesh("Dream_TeacupLakeMesh", 6.1f, 10, 40),
                _dreamWater ?? _veilWater,
                new Vector3(0, 4.6f, 0), Quaternion.identity, Vector3.one);
            teacupLake.layer = 4;
            var teacupMr = teacupLake.GetComponent<MeshRenderer>();
            if (teacupMr != null) teacupMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Obj("TeacupHandle", cup.transform, DreamMeshes.Torus(2.2f, 0.5f, 28, 12, "Handle", Color.white), _porcelain, new Vector3(7.4f, 3.4f, 0), Quaternion.Euler(0, 0, 10), Vector3.one);
            PointLight(w, "Hourglass", Hourglass + new Vector3(0, 8, 4), new Color(1.0f, 0.78f, 0.45f), 2.6f, 40f);
            Chest(w, "Hourglass", Hourglass + new Vector3(22f, 0.05f, 4f), -60f, false);
            Chest(w, "HourglassSat", Hourglass + new Vector3(-44f, 9.05f, 18f), 30f, false);
            // ponte curta até o satélite alto
            var b = DreamMeshes.Ribbon(Hourglass + new Vector3(-28f, 0.05f, 10f), Hourglass + new Vector3(-37f, 9.05f, 16f), 2.6f, 1.2f, 18, 0.35f, "SatBridge");
            Obj("Bridge_Sat1", w.StaticRoot, b, _bridge, Vector3.zero, Quaternion.identity, Vector3.one, true);
        }

        private static IEnumerator BuildLibrary(DreamWorld w)
        {
            if (DreamBudget.Over) yield return null;
            Island(w, "Isle_Library", Library, 27f, 30f, 31, _isle);
            w.RegionAnchors.Add(Anchor(w, "Library", Library + new Vector3(-18, 0, 0), 90f));
            var books = new[] { _book1, _book2, _book3 };
            // livros colossais em pé, deitados, abertos flutuando (dream_floating_tome AAA)
            for (int i = 0; i < 12; i++)
            {
                if (DreamBudget.Over) yield return null;
                float a = i * 0.9f; float r = 12f + (i % 4) * 3.5f;
                var p = Library + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                bool floating = i % 3 == 0;
                var root = new GameObject("GiantBook_" + i).transform; root.SetParent(floating ? w.DynamicRoot : w.StaticRoot, false);
                root.position = p + (floating ? Vector3.up * (7f + i) : Vector3.up * 2.6f);
                root.rotation = Quaternion.Euler(floating ? 18f + (i % 3) * 8f : 0f, i * 33f, floating ? (i % 2 == 0 ? 10f : -10f) : (i % 2 == 0 ? 0f : 90f));
                if (floating)
                {
                    SpawnDreamAsset("dream_floating_tome", "FloatingTome", root, Vector3.zero, Quaternion.identity, Vector3.one * 3.0f);
                    Bob(w, root); Spin(w, root, new Vector3(0.2f, 1f, 0.1f), 4f + i);
                }
                else
                {
                    Book(root, books[i % 3], Vector3.zero, Quaternion.identity, new Vector3(4.2f, 5.2f, 1.1f), true);
                }
            }
            // ESCADA SEM FIM: espiral em volta de uma coluna de livros; no topo, o arco te devolve ao primeiro degrau
            var col = Library + new Vector3(6f, 0f, 4f);
            // coluna de livros deitados (kit: capa com cantoneiras + miolo de páginas), cada um girado e de tamanho próprio
            for (int i = 0; i < 18; i++)
            {
                if (DreamBudget.Over) yield return null;
                float sz = 5.2f - (i % 3) * 0.25f;
                Book(w.StaticRoot, books[i % 3], col + new Vector3(0, 0.75f + i * 1.55f, 0), Quaternion.Euler(0, i * 23f, 0) * Quaternion.Euler(-90f, 0, 0), new Vector3(sz, sz, 1.5f), true);
            }
            int steps = 58; float rise = 0.42f, radius = 5.4f;
            for (int i = 0; i < steps; i++)
            {
                if (DreamBudget.Over) yield return null;
                float a = i * 0.21f;
                var p = col + new Vector3(Mathf.Cos(a) * radius, 0.21f + i * rise, Mathf.Sin(a) * radius);
                var stepRot = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
                // degrau do kit (preserva LODGroups > 50) com reserva esculpida AAA dream_stair_step
                var step = Kit("StairStep", "Step_" + i, w.StaticRoot, i % 2 == 0 ? _porcelain : _gold, p, stepRot, Vector3.one)
                           ?? SpawnDreamAsset("dream_stair_step", "Step_" + i, w.StaticRoot, p, stepRot, Vector3.one);
                if (step != null) { var bc = step.AddComponent<BoxCollider>(); bc.size = new Vector3(2.6f, 0.36f, 1.25f); }
            }
            var topA = (steps - 1) * 0.21f;
            var topPos = col + new Vector3(Mathf.Cos(topA + 0.5f) * (radius + 1.2f), steps * rise, Mathf.Sin(topA + 0.5f) * (radius + 1.2f));
            var landing = Kit("AbyssPillar", "StairLanding", w.StaticRoot, _porcelain, topPos + Vector3.down * 0.18f, Quaternion.identity, new Vector3(2.7f, 0.2f, 2.7f), KitCollider.Mesh);
            if (landing == null)
            {
                landing = SpawnDreamAsset("dream_abyss_pillar", "StairLanding", w.StaticRoot, topPos + Vector3.down * 0.18f, Quaternion.identity, new Vector3(2.7f, 0.2f, 2.7f), opaqueOverride: _porcelain);
                AttachMeshColliderFromVisual(landing);
            }
            Chest(w, "StairTop", topPos + new Vector3(0, 0.25f, 0), 0f, false);
            var bottom = Anchor(w, "StairBottom", col + new Vector3(Mathf.Cos(-0.35f) * (radius + 0.4f), 0.05f, Mathf.Sin(-0.35f) * (radius + 0.4f)), 0f);
            var archPos = topPos + new Vector3(Mathf.Cos(topA + 1.3f) * 2.6f, 0.2f, Mathf.Sin(topA + 1.3f) * 2.6f);
            float archYaw = -(topA + 1.3f) * Mathf.Rad2Deg + 90f;
            BuildArch(w, "EndlessArch", archPos, archYaw, _gold, _veilGold);
            Teleporter(w, "EndlessStair", archPos, archYaw, SurrealTeleporter.TriggerMode.OnWalkThrough, SurrealTeleporter.CrossingRule.AnyEntry,
                bottom, new Vector3(1.2f, 1.6f, 0.45f), new Color(1f, 0.95f, 0.8f));
            // escultura de Escher flutuando (decor AAA): vigas cristalinas + 3 conjuntos esculpidos dream_escher_stairway
            var escher = new GameObject("EscherCube").transform; escher.SetParent(w.DynamicRoot, false); escher.position = Library + new Vector3(-6f, 34f, -10f);
            for (int e = 0; e < 12; e++)
            {
                if (DreamBudget.Over) yield return null;
                Vector3 c = new Vector3((e & 1) == 0 ? -5 : 5, (e & 2) == 0 ? -5 : 5, 0);
                Quaternion r = e < 4 ? Quaternion.identity : (e < 8 ? Quaternion.Euler(0, 90, 0) : Quaternion.Euler(90, 0, 0));
                var bar = Kit("Beam", "Edge_" + e, escher, _gold, r * c, r, new Vector3(0.5f, 0.5f, 10.5f))
                          ?? SpawnDreamAsset("dream_crystal_beam", "Edge_" + e, escher, r * c, r, new Vector3(0.5f, 0.5f, 10.5f));
                bar.transform.localRotation = r;
            }
            for (int f = 0; f < 3; f++)
            {
                if (DreamBudget.Over) yield return null;
                var q = Quaternion.Euler(f * 90f, f * 90f, 0f);
                SpawnDreamAsset("dream_escher_stairway", "EscherFlight_" + f, escher, q * new Vector3(0f, 0f, -1.6f), q, Vector3.one * 1.45f, shadows: false);
            }
            Spin(w, escher, new Vector3(0.3f, 1f, 0.2f), 3f);
            PointLight(w, "Library", Library + new Vector3(0, 9, 0), new Color(1.0f, 0.86f, 0.6f), 2.4f, 38f);
            Particles("Pages", w.DynamicRoot, Library + Vector3.up * 10f, _moteGold, 8f, 8f, 0.45f, new Vector3(0.2f, 0.25f, 0f),
                ParticleSystemShapeType.Box, new Vector3(40, 16, 40), new Color(1, 0.97f, 0.88f, 0.9f), new Color(1, 0.9f, 0.7f, 0.6f), 90, 0.8f);
        }

        private static void BuildArch(DreamWorld w, string name, Vector3 pos, float yaw, Material frame, Material membrane)
        {
            var root = new GameObject(name).transform; root.SetParent(w.DynamicRoot, false); root.position = pos; root.rotation = Quaternion.Euler(0, yaw, 0);
            SpawnDreamAsset("dream_lucid_archway_door", "ArchFrame", root, Vector3.zero, Quaternion.identity, new Vector3(1.28f, 1.08f, 1.28f));
            SpawnDreamAsset("dream_veil_membrane", "Membrane", root, new Vector3(0f, 1.85f, 0f), Quaternion.identity, new Vector3(2.5f, 3.7f, 1f), veilOverride: membrane, replaceAllWithVeil: true, shadows: false);
            AttachInteractableStation(root.gameObject, name, DreamInteractableKind.EndlessArch, 3.0f);
        }

        private static IEnumerator BuildHallOfDoors(DreamWorld w)
        {
            if (DreamBudget.Over) yield return null;
            Island(w, "Isle_DoorsRim", Doors + new Vector3(0, -0.6f, 0), 36f, 32f, 41, _isleCocoon);
            w.RegionAnchors.Add(Anchor(w, "Doors", Doors + new Vector3(24, 0, 0), -90f));
            // piso claro ornamentado AAA do salão (no Pesadelo some e vira abismo — só sobram os pilares)
            var floor = SpawnDreamAsset("dream_hall_platform", "BrightHallFloor", w.DynamicRoot, Doors + new Vector3(0f, -0.02f, 0f), Quaternion.identity, new Vector3(2.2f, 1f, 2.2f));
            AttachMeshColliderFromVisual(floor);
            w.BrightHallFloors.Add(floor);
            // labirinto de paredes ornamentadas; algumas são falsas (atravessáveis → te levam a outro lugar)
            int wallIdx = 0;
            for (int gx = -2; gx <= 2; gx++)
                for (int gz = -2; gz <= 2; gz++)
                {
                    if (DreamBudget.Over) yield return null;
                    if (gx == 0 && gz == 0) continue; // centro: a porta solta
                    if (((gx * 7 + gz * 13) & 3) == 0) continue;
                    bool horizontal = ((gx + gz) & 1) == 0;
                    var p = Doors + new Vector3(gx * 7.5f, 0f, gz * 7.5f);
                    float yaw = horizontal ? 0f : 90f;
                    bool fake = (wallIdx % 4) == 1;
                    string wallName = (fake ? "FakeWall_" : "Wall_") + wallIdx;
                    var wall = Kit("WallPanel", wallName, w.DynamicRoot, _wall, p + Vector3.up * 2.4f, Quaternion.Euler(0, yaw, 0), Vector3.one)
                               ?? SpawnDreamAsset("dream_labyrinth_wall", wallName, w.DynamicRoot, p + Vector3.up * 2.4f, Quaternion.Euler(0, yaw, 0), Vector3.one);
                    if (!fake && wall != null) { var bc = wall.AddComponent<BoxCollider>(); bc.size = new Vector3(6.5f, 4.8f, 0.6f); }
                    var shimmer = SpawnDreamAsset("dream_veil_membrane", "Shimmer", wall.transform, new Vector3(0f, 0f, -0.50f), Quaternion.identity, new Vector3(6.2f, 4.2f, 1f), veilOverride: _veilPink, replaceAllWithVeil: true, shadows: false);
                    w.BrightHallFloors.Add(wall);
                    if (!fake) shimmer.SetActive(false);
                    else
                    {
                        // Marcador IWorldInteractable no FakeWall visual (desativado junto no Pesadelo — nunca em FakeWallTp_!)
                        AttachInteractableStation(wall, wallName, DreamInteractableKind.FakeWall, 3.5f);
                        int dest = (wallIdx / 4) % 5; // anel de destinos (Ampulhetas, Biblioteca, Mar, Casulo, Céu)
                        Teleporter(w, "FakeWall_" + wallIdx, p, yaw, SurrealTeleporter.TriggerMode.OnWalkThrough, SurrealTeleporter.CrossingRule.AnyEntry,
                            null, new Vector3(3.25f, 2.4f, 0.5f), new Color(1f, 0.7f, 0.95f)).name = "FakeWallTp_" + dest;
                    }
                    wallIdx++;
                }
            // PORTA SOLTA no meio do nada: face da frente → Biblioteca, face de trás → Coração do Casulo
            var door = new GameObject("LooseDoor").transform; door.SetParent(w.DynamicRoot, false); door.position = Doors; door.rotation = Quaternion.Euler(0, 20f, 0);
            var frameGo = SpawnDreamAsset("dream_lucid_archway_door", "Frame", door, Vector3.zero, Quaternion.identity, Vector3.one);
            foreach (float x in new[] { -1.08f, 1.08f }) { var bc = frameGo.AddComponent<BoxCollider>(); bc.center = new Vector3(x, 1.7f, 0f); bc.size = new Vector3(0.4f, 3.4f, 0.45f); }
            var leaf = new GameObject("LeafPivot").transform; leaf.SetParent(door, false); leaf.localPosition = new Vector3(-0.95f, 0, 0.05f); leaf.localRotation = Quaternion.Euler(0, -112f, 0);
            SpawnDreamAsset("dream_door_leaf", "Leaf", leaf, new Vector3(0.95f, 1.55f, 0f), Quaternion.identity, Vector3.one);
            // mais portas soltas espalhadas pelo salão (decoração — só a do centro teleporta)
            for (int k = 0; k < 4; k++)
            {
                float a = k * 1.7f + 0.9f; var dp = Doors + new Vector3(Mathf.Cos(a) * 19f, 0f, Mathf.Sin(a) * 19f);
                float sc = 0.9f + 0.12f * k;
                var d2 = new GameObject("StrayDoor_" + k).transform; d2.SetParent(w.DynamicRoot, false); d2.position = dp; d2.rotation = Quaternion.Euler(k == 2 ? 9f : 0f, a * 57f + 40f, k == 1 ? -7f : 0f);
                SpawnDreamAsset("dream_lucid_archway_door", "Frame", d2, Vector3.zero, Quaternion.identity, Vector3.one * sc);
                var l2 = new GameObject("LeafPivot").transform; l2.SetParent(d2, false); l2.localPosition = new Vector3(-0.95f, 0, 0.05f) * sc; l2.localRotation = Quaternion.Euler(0, -30f - k * 25f, 0);
                SpawnDreamAsset("dream_door_leaf", "Leaf", l2, new Vector3(0.95f, 1.55f, 0f) * sc, Quaternion.identity, Vector3.one * sc);
                SpawnDreamAsset("dream_veil_membrane", "Glow", d2, new Vector3(0f, 1.55f, 0f) * sc, Quaternion.identity, new Vector3(1.9f, 3.05f, 1f) * sc, veilOverride: k % 2 == 0 ? _veilGold : _veilCyan, replaceAllWithVeil: true, shadows: false);
                w.BrightHallFloors.Add(d2.gameObject);
            }
            SpawnDreamAsset("dream_veil_membrane", "FrontFace", door, new Vector3(0f, 1.55f, 0.03f), Quaternion.identity, new Vector3(1.9f, 3.05f, 1f), veilOverride: _veilGold, replaceAllWithVeil: true, shadows: false);
            SpawnDreamAsset("dream_veil_membrane", "BackFace", door, new Vector3(0f, 1.55f, -0.03f), Quaternion.Euler(0f, 180f, 0f), new Vector3(1.9f, 3.05f, 1f), veilOverride: _veilCyan, replaceAllWithVeil: true, shadows: false);
            AttachInteractableStation(door.gameObject, "LooseDoor", DreamInteractableKind.LooseDoor, 3.0f);
            Particles("DoorDust", door, Doors + Vector3.up * 1.5f, _moteGold, 14f, 2.5f, 0.12f, new Vector3(0, 0.2f, 0), ParticleSystemShapeType.Box, new Vector3(2, 3, 0.4f), Color.white, new Color(1, 1, 1, 0.5f), 60);
            Teleporter(w, "DoorFront", Doors, 20f, SurrealTeleporter.TriggerMode.OnWalkThrough, SurrealTeleporter.CrossingRule.FrontToBack, null, new Vector3(0.9f, 1.55f, 0.6f), new Color(1f, 0.9f, 0.6f)).name = "DoorFrontTp";
            Teleporter(w, "DoorBack", Doors, 20f, SurrealTeleporter.TriggerMode.OnWalkThrough, SurrealTeleporter.CrossingRule.BackToFront, null, new Vector3(0.9f, 1.55f, 0.6f), new Color(0.6f, 0.95f, 1f)).name = "DoorBackTp";
            // VASO que fala: 1 fala absurda (1.5 s) → flash branco/roxo → te leva ao satélite das ampulhetas
            var vasePos = Doors + new Vector3(-6f, 0f, 3.5f);
            var vase = Obj("TalkingVase", w.DynamicRoot,
                DreamMeshes.Lathe(P(0.1f, 0f, 0.7f, 0.05f, 1.1f, 0.6f, 1.25f, 1.3f, 0.9f, 2.0f, 0.45f, 2.4f, 0.55f, 2.7f, 0.1f, 2.65f), 32, "Vase", new Color(0.3f, 0.5f, 1f), new Color(1f, 0.8f, 1f), 0.03f, 4),
                _porcelain, vasePos, Quaternion.identity, Vector3.one * 1.1f);
            Obj("VaseEye", vase.transform, DreamMeshes.Disc(0.22f, 20, "Eye"), _veilGold, new Vector3(0, 1.55f, -1.27f), Quaternion.identity, Vector3.one);
            // Marcador IWorldInteractable em TalkingVase (em w.CalmOnly, desativado no Pesadelo — nunca em VaseTp!)
            AttachInteractableStation(vase, "TalkingVase", DreamInteractableKind.TalkingVase, 2.6f);
            w.CalmOnly.Add(vase);
            var vtp = Teleporter(w, "Vase", vasePos, 0f, SurrealTeleporter.TriggerMode.OnInteractTalk, SurrealTeleporter.CrossingRule.AnyEntry, null, Vector3.one, new Color(0.8f, 0.55f, 1f));
            vtp.name = "VaseTp"; vtp.PromptPt = DreamLines.PromptVase.Pt; vtp.PromptEn = DreamLines.PromptVase.En;
            PointLight(w, "Doors", Doors + new Vector3(0, 6, 0), new Color(1.0f, 0.62f, 0.9f), 2.8f, 36f);
            // Pesadelo: pilares esculpidos AAA sobre o abismo com baús raros
            for (int i = 0; i < 4; i++)
            {
                if (DreamBudget.Over) yield return null;
                float a = i * Mathf.PI * 0.5f + 0.6f;
                var pp = Doors + new Vector3(Mathf.Cos(a) * 13f, 0f, Mathf.Sin(a) * 13f);
                var pillar = SpawnDreamAsset("dream_abyss_pillar", "AbyssPillar_" + i, w.DynamicRoot, pp + new Vector3(0f, -6f, 0f), Quaternion.Euler(0f, i * 40f, 0f), new Vector3(1.6f, 6f, 1.6f));
                AttachMeshColliderFromVisual(pillar);
                w.AbyssOnly.Add(pillar);
                if (i % 2 == 0)
                {
                    var c = Chest(w, "Abyss_" + i, pp + new Vector3(0, 0.02f, 0), a * Mathf.Rad2Deg, true);
                    w.AbyssOnly.Add(c.T.gameObject);
                }
            }
            // passarelas estreitas no pesadelo (do aro até os pilares)
            for (int i = 0; i < 4; i++)
            {
                if (DreamBudget.Over) yield return null;
                float a = i * Mathf.PI * 0.5f + 0.6f;
                var from = Doors + new Vector3(Mathf.Cos(a) * 30f, -0.55f, Mathf.Sin(a) * 30f);
                var to = Doors + new Vector3(Mathf.Cos(a) * 14.4f, 0.02f, Mathf.Sin(a) * 14.4f);
                var plank = Obj("AbyssWalk_" + i, w.DynamicRoot, DreamMeshes.Ribbon(from, to, 1.4f, -0.8f, 16, 0.2f, "Plank", 8f), _shadowStone, Vector3.zero, Quaternion.identity, Vector3.one, true);
                w.AbyssOnly.Add(plank);
            }
        }

        private static IEnumerator BuildUpwardSea(DreamWorld w)
        {
            if (DreamBudget.Over) yield return null;
            Island(w, "Isle_SeaShore", Sea, 34f, 22f, 51, _isleSea);
            w.RegionAnchors.Add(Anchor(w, "Sea", Sea + new Vector3(0, 0, 22), 180f));
            // lago-espelho (água física realista padronizada) e cachoeiras que caem para CIMA
            Vector3 mirrorCenter = Sea + new Vector3(0, 0.15f, -6f);
            var mirrorLake = Obj("MirrorLake", w.DynamicRoot,
                RealisticWaterSurfaceLibrary.CreateSubdividedDiscMesh("Dream_MirrorLakeMesh", 16f, 16, 56),
                _dreamWater ?? _veilWater,
                mirrorCenter, Quaternion.identity, Vector3.one);
            mirrorLake.layer = 4;
            var mirrorMr = mirrorLake.GetComponent<MeshRenderer>();
            if (mirrorMr != null) mirrorMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            w.MirrorLakeCenter = mirrorCenter;
            w.MirrorLakeRadius = 16f;
            for (int i = 0; i < 4; i++)
            {
                if (DreamBudget.Over) yield return null;
                float a = i * 1.57f + 0.3f;
                var p = Sea + new Vector3(Mathf.Cos(a) * 11f, 0.2f, -6f + Mathf.Sin(a) * 11f);
                Particles("UpFall_" + i, w.DynamicRoot, p, _moteWater, 140f, 3.4f, 0.55f, new Vector3(0, 13f, 0), ParticleSystemShapeType.Box, new Vector3(3f, 0.2f, 0.6f),
                    new Color(0.7f, 1f, 1f, 0.9f), new Color(0.4f, 0.8f, 1f, 0.6f), 600, 0.25f);
                SpawnDreamAsset("dream_veil_membrane", "UpFallSheet_" + i, w.DynamicRoot, p + Vector3.up * 7f, Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f), new Vector3(3f, 14f, 1f), veilOverride: _veilWater, replaceAllWithVeil: true, shadows: false);
            }
            // ilhas de cabeça para baixo no alto, com águas-vivas etéreas esculpidas AAA penduradas
            for (int i = 0; i < 5; i++)
            {
                if (DreamBudget.Over) yield return null;
                float a = i * 1.25f;
                var p = Sea + new Vector3(Mathf.Cos(a) * 26f, 30f + i * 3f, -10f + Mathf.Sin(a) * 20f);
                var isle = Rock("UpsideDownIsle_" + i, w.StaticRoot, _isleSea, p, Quaternion.Euler(180f, i * 40f, 0f), 8f + i, 60 + i);
                for (int j = 0; j < 3; j++)
                {
                    var tp = p + new Vector3(Mathf.Cos(j * 2.1f) * 3f, -0.4f, Mathf.Sin(j * 2.1f) * 3f);
                    Obj("HangingStem", w.StaticRoot, DreamMeshes.Lathe(P(0.25f, 0f, 0.18f, -3f, 0.12f, -5f), 8, "Stem", Color.white, Color.white), _isleSea, tp, Quaternion.identity, Vector3.one);
                    var bell = SpawnDreamAsset("dream_ethereal_jellyfish", "JellyBell", w.DynamicRoot, tp + Vector3.down * 5.0f, Quaternion.Euler(0f, (i * 53f + j * 119f) % 360f, 0f), Vector3.one, veilOverride: _veilJelly, shadows: false);
                    Bob(w, bell.transform);
                }
            }
            // colunas de gravidade: entre no círculo e flutue até a Ilha do Céu (lá em cima, um baú)
            Island(w, "Isle_Sky", SkyIsle, 13f, 12f, 57, _isleSea);
            w.RegionAnchors.Add(Anchor(w, "SkyIsle", SkyIsle + new Vector3(0, 0, 6), 180f));
            Chest(w, "SkyIsle", SkyIsle + new Vector3(-3f, 0.05f, -2f), 160f, false);
            var liftBase = new Vector3(SkyIsle.x + 6f, Sea.y, Sea.z - 22f);
            w.GravityZones.Add(new DreamGravityZone { Center = liftBase, Radius = 2.4f, Height = SkyIsle.y - Sea.y + 2.5f, Lift = true });
            Obj("LiftRing", w.DynamicRoot, DreamMeshes.Torus(2.4f, 0.12f, 36, 8, "LiftRing", Color.white), _veilCyan, liftBase + Vector3.up * 0.15f, Quaternion.Euler(90, 0, 0), Vector3.one);
            Particles("LiftColumn", w.DynamicRoot, liftBase, _moteCyan, 70f, 4f, 0.25f, new Vector3(0, 12f, 0), ParticleSystemShapeType.Circle, Vector3.one * 2.2f,
                new Color(0.7f, 1f, 1f, 1f), new Color(0.4f, 0.9f, 1f, 0.6f), 400, 0.1f);
            // campo de queda lenta embaixo da Ilha do Céu (pular de lá é seguro e lindo)
            w.GravityZones.Add(new DreamGravityZone { Center = new Vector3(SkyIsle.x, Sea.y - 5f, SkyIsle.z + 6f), Radius = 34f, Height = 60f, Lift = false });
            PointLight(w, "Sea", Sea + new Vector3(0, 5, -6), new Color(0.45f, 0.95f, 1.0f), 2.8f, 40f);
            PointLight(w, "SkyIsle", SkyIsle + new Vector3(0, 4, 0), new Color(0.6f, 0.9f, 1.0f), 2.0f, 20f);
        }

        private static IEnumerator BuildCocoonHeart(DreamWorld w)
        {
            if (DreamBudget.Over) yield return null;
            Island(w, "Isle_Cocoon", Cocoon, 24f, 30f, 71, _isleCocoon);
            w.RegionAnchors.Add(Anchor(w, "Cocoon", Cocoon + new Vector3(-14, 0, -10), 45f));
            // casulo orgânico do kit: lóbulos, fios de seda em espiral e raízes que o prendem ao chão
            var cocoon = Kit("Cocoon", "GiantCocoon", w.DynamicRoot, _pearl, Cocoon + new Vector3(0, 0.3f, 4f), Quaternion.Euler(6f, 0, -4f), Vector3.one, KitCollider.Mesh)
                ?? Obj("GiantCocoon", w.DynamicRoot,
                DreamMeshes.Lathe(P(0.1f, 0f, 2.5f, 0.6f, 4.6f, 3f, 5.4f, 6.5f, 5.0f, 10f, 3.6f, 13f, 1.6f, 15.5f, 0.15f, 16.5f), 44, "Cocoon", new Color(0.7f, 0.6f, 1f), Color.white, 0.06f, 9),
                _pearl, Cocoon + new Vector3(0, 0.5f, 4f), Quaternion.Euler(6f, 0, -4f), Vector3.one, true);
            AttachInteractableStation(cocoon, "GiantCocoon", DreamInteractableKind.Cocoon, 4.0f);
            Spin(w, cocoon.transform, Vector3.up, 2f);
            // asas de borboleta de véu ao redor (Espiral da Borboleta)
            for (int i = 0; i < 6; i++)
            {
                if (DreamBudget.Over) yield return null;
                var wing = Obj("ButterflyWing_" + i, w.DynamicRoot, DreamMeshes.Disc(5f, 24, "Wing"), i % 2 == 0 ? _veilPortal : _veilCyan,
                    Cocoon + new Vector3(0, 8f, 4f), Quaternion.Euler(10f, i * 60f, 35f), new Vector3(0.6f, 1.4f, 1f));
                wing.transform.position += wing.transform.right * 7f;
                Spin(w, wing.transform, Vector3.up, 6f + i);
            }
            Particles("CocoonSpiral", w.DynamicRoot, Cocoon + new Vector3(0, 2, 4), _moteViolet, 40f, 6f, 0.3f, new Vector3(0, 2.5f, 0), ParticleSystemShapeType.Circle, Vector3.one * 7f,
                new Color(1, 0.8f, 1, 1), new Color(0.5f, 0.8f, 1, 0.7f), 300, 1.2f);
            PointLight(w, "Cocoon", Cocoon + new Vector3(0, 9, 4), new Color(0.75f, 0.6f, 1.0f), 4f, 45f);
            var touch = new DreamInteractable { T = cocoon.transform, Radius = 7.5f, PromptPt = DreamLines.PromptCocoon.Pt, PromptEn = DreamLines.PromptCocoon.En };
            w.Interactables.Add(touch);
            Chest(w, "Cocoon", Cocoon + new Vector3(10f, 0.05f, -6f), -40f, false);
            var rare = Chest(w, "CocoonAbyss", Cocoon + new Vector3(-9f, 0.05f, 9f), 120f, true);
            w.AbyssOnly.Add(rare.T.gameObject);
        }

        private static IEnumerator BuildBridges(DreamWorld w)
        {
            if (DreamBudget.Over) yield return null;
            void Bridge(string n, Vector3 a, Vector3 b, float arc, float twist = 0f)
            {
                var m = DreamMeshes.Ribbon(a, b, 3.2f, arc, 48, 0.45f, n, twist);
                Obj(n, w.StaticRoot, m, _bridge, Vector3.zero, Quaternion.identity, Vector3.one, true);
                // pétalas de luz ao longo
                Particles(n + "_glow", w.DynamicRoot, (a + b) * 0.5f + Vector3.up * (arc + 1f), _moteGold, 18f, 3.5f, 0.2f, new Vector3(0, 0.4f, 0),
                    ParticleSystemShapeType.Box, new Vector3(Mathf.Abs(b.x - a.x) + 4f, 2f, Mathf.Abs(b.z - a.z) + 4f), Color.white, new Color(1, 0.9f, 0.6f, 0.5f), 120);
            }
            Bridge("Bridge_Hearth_Hourglass", Hearth + new Vector3(0, 0.02f, 16f), Hourglass + new Vector3(0, 0.02f, -26f), 6f, 6f);
            Bridge("Bridge_Hearth_Library", Hearth + new Vector3(16f, 0.02f, 2f), Library + new Vector3(-22f, 0.02f, 0f), 8f, -8f);
            Bridge("Bridge_Hearth_Doors", Hearth + new Vector3(-16f, 0.02f, 0f), Doors + new Vector3(30f, -0.58f, 0f), 5f, 10f);
            Bridge("Bridge_Hearth_Sea", Hearth + new Vector3(0, 0.02f, -16f), Sea + new Vector3(0, 0.02f, 28f), 3f, -5f);

            // pontes invisíveis: só o Anel Dimensional (Lúcido) revela; no Pesadelo estão sempre lá (escuras)
            void Hidden(string n, Vector3 a, Vector3 b, float arc)
            {
                var m = DreamMeshes.Ribbon(a, b, 3f, arc, 48, 0.3f, n, 4f);
                var go = Obj(n, w.DynamicRoot, m, DreamMaterials.Veil(n, new Color(1.6f, 1.2f, 0.5f, 1f), new Color(2.6f, 2.0f, 0.9f, 1f), 0.55f), Vector3.zero, Quaternion.identity, Vector3.one, true);
                w.HiddenBridges.Add(go);
            }
            Hidden("HiddenBridge_Library_Cocoon", Library + new Vector3(12f, 0.02f, 22f), Cocoon + new Vector3(-12f, 0.02f, -18f), 10f);
            Hidden("HiddenBridge_Hourglass_Cocoon", Hourglass + new Vector3(28f, 0.02f, 12f), Cocoon + new Vector3(-20f, 0.02f, -2f), 14f);
        }

        private static IEnumerator BuildRandomPortals(DreamWorld w)
        {
            if (DreamBudget.Over) yield return null;
            // 3 portais que saltam entre âncoras (instáveis). O Anel Lúcido os estabiliza.
            Vector3[][] anchors =
            {
                new[] { Hearth + new Vector3(10f, 0f, -12f), Hearth + new Vector3(-12f, 0f, 10f), Hearth + new Vector3(12f, 0f, 9f) },
                new[] { Hourglass + new Vector3(-14f, 0f, -18f), Hourglass + new Vector3(16f, 0f, -8f), Hourglass + new Vector3(-4f, 0f, 20f) },
                new[] { Sea + new Vector3(18f, 0f, 10f), Sea + new Vector3(-20f, 0f, 4f), Sea + new Vector3(10f, 0f, 20f) },
            };
            for (int i = 0; i < anchors.Length; i++)
            {
                if (DreamBudget.Over) yield return null;
                var vis = new GameObject("RandomPortal_" + i).transform; vis.SetParent(w.DynamicRoot, false); vis.position = anchors[i][0];
                var portalVisual = SpawnDreamAsset("dream_astral_portal", "PortalVisual", vis, Vector3.zero, Quaternion.identity, Vector3.one, veilOverride: _veilPortal);
                var ring = FindChildRecursive(portalVisual.transform, "AstralPortal_Ring");
                if (ring != null) Spin(w, ring, Vector3.forward, 25f);
                var mem = FindChildRecursive(portalVisual.transform, "AstralPortal_Membrane");
                if (mem != null && _veilPortal != null)
                {
                    var mr = mem.GetComponent<Renderer>();
                    if (mr != null) mr.sharedMaterial = _veilPortal;
                }
                // Marcador IWorldInteractable no irmão PortalVisual (NUNCA pai de Label TextMesh -> 0 falsos positivos ao pressionar [U]!)
                AttachInteractableStation(portalVisual, "RandomPortal_" + i, DreamInteractableKind.RandomPortal, 3.0f);
                if (portalVisual != null)
                    PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(
                        portalVisual, PlanetDiscover.Core.World.EtherealMistTheme.CosmicPortal, 1.05f, 0.90f);

                DreamBudget.CurrentStep = "portals.mesh"; if (DreamBudget.Over) yield return null;
                Particles("PortalMotes_" + i, vis, vis.position + Vector3.up * 2f, _moteViolet, 25f, 1.6f, 0.15f, Vector3.zero, ParticleSystemShapeType.Circle, Vector3.one * 1.5f,
                    Color.white, new Color(0.8f, 0.6f, 1, 0.6f), 80, 0.8f, false);
                DreamBudget.CurrentStep = "portals.particles"; if (DreamBudget.Over) yield return null;
                var labelGo = new GameObject("Label"); labelGo.transform.SetParent(vis, false); labelGo.transform.localPosition = new Vector3(0, 4.45f, 0);
                var tm = labelGo.AddComponent<TextMesh>(); tm.anchor = TextAnchor.MiddleCenter; tm.characterSize = 0.18f; tm.fontSize = 48; tm.color = new Color(1f, 0.92f, 0.7f);
                var font = LabelFont;
                if (font != null) { tm.font = font; labelGo.GetComponent<MeshRenderer>().sharedMaterial = font.material; }
                labelGo.SetActive(false);
                DreamBudget.CurrentStep = "portals.label"; if (DreamBudget.Over) yield return null;
                var tp = vis.gameObject.AddComponent<SurrealTeleporter>();
                tp.Mode = SurrealTeleporter.TriggerMode.OnWalkThrough; tp.Crossing = SurrealTeleporter.CrossingRule.AnyEntry; tp.HalfExtents = new Vector3(1.4f, 1.7f, 0.5f);
                tp.FlashColor = new Color(0.85f, 0.6f, 1f);
                w.Teleporters.Add(tp);
                var rp = new DreamRandomPortal { Teleporter = tp, Visual = vis, Label = tm, HopTimer = 4f + i * 1.7f };
                rp.Anchors.AddRange(anchors[i]);
                w.RandomPortals.Add(rp);
                DreamBudget.CurrentStep = "portals.teleporter";
            }
        }

        private static IEnumerator BuildSkyGiants(DreamWorld w)
        {
            if (DreamBudget.Over) yield return null;
            // baleia de névoa nadando no céu (gigante, fora de escala)
            var whale = new GameObject("SkyWhale").transform; whale.SetParent(w.DynamicRoot, false); whale.position = new Vector3(0, 95f, 220f);
            Obj("Body", whale, DreamMeshes.Lathe(P(0.1f, -18f, 4f, -15f, 7.5f, -8f, 8.5f, 0f, 7f, 8f, 3.5f, 15f, 1.2f, 19f, 0.1f, 20f), 32, "WhaleBody", Color.white, Color.white),
                _veilWhale, Vector3.zero, Quaternion.Euler(90, 0, 0), Vector3.one);
            Obj("FinL", whale, DreamMeshes.Disc(6f, 20, "Fin"), _veilWhale, new Vector3(-8f, -2f, 2f), Quaternion.Euler(70, -40, 0), new Vector3(1.6f, 0.6f, 1));
            Obj("FinR", whale, DreamMeshes.Disc(6f, 20, "Fin"), _veilWhale, new Vector3(8f, -2f, 2f), Quaternion.Euler(70, 40, 0), new Vector3(1.6f, 0.6f, 1));
            Obj("Tail", whale, DreamMeshes.Disc(7f, 20, "Tail"), _veilWhale, new Vector3(0, 0, -20f), Quaternion.Euler(90, 0, 0), new Vector3(1.8f, 0.5f, 1));
            Particles("WhaleTrail", whale, whale.position, _moteCyan, 30f, 6f, 0.9f, Vector3.zero, ParticleSystemShapeType.Sphere, Vector3.one * 8f, Color.white, new Color(0.6f, 0.9f, 1f, 0.5f), 200, 1f);
            w.Whale = whale;
            // chave gigante esculpida AAA flutuando sobre a Fogueira (dream_giant_astral_key, <24m)
            var key = new GameObject("GiantKey").transform; key.SetParent(w.DynamicRoot, false); key.position = Hearth + new Vector3(-6f, 34f, 18f);
            key.rotation = Quaternion.Euler(20, 30, 60);
            SpawnDreamAsset("dream_giant_astral_key", "KeyMesh", key, Vector3.zero, Quaternion.identity, Vector3.one);
            Spin(w, key, new Vector3(0.2f, 1f, 0.3f), 5f); Bob(w, key);
            // rochas orbitando (gravidade estranha), monólitos cristalinos gigantes de cabeça pra baixo
            for (int i = 0; i < 26; i++)
            {
                if (DreamBudget.Over) yield return null;
                float a = i * 0.7f; float r = 60f + (i % 7) * 25f;
                var p = new Vector3(Mathf.Cos(a) * r, 18f + (i % 5) * 14f, Mathf.Sin(a) * r);
                var rock = Rock("OrbitRock_" + i, w.DynamicRoot, i % 3 == 0 ? _isleCocoon : _isle, p, Quaternion.Euler(i * 13f, i * 41f, i * 7f), 2f + (i % 4), 100 + i);
                foreach (var rr in rock.GetComponentsInChildren<MeshRenderer>()) rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Spin(w, rock.transform, new Vector3(0.3f, 1f, 0.1f), 6f + i % 5); Bob(w, rock.transform);
            }
            for (int i = 0; i < 8; i++)
            {
                if (DreamBudget.Over) yield return null;
                float a = i * 0.8f + 0.4f;
                var p = new Vector3(Mathf.Cos(a) * 230f, 60f + i * 6f, Mathf.Sin(a) * 230f);
                SpawnDreamAsset("dream_sky_monolith", "SkyCrystal_" + i, w.DynamicRoot, p, Quaternion.Euler(180f + i * 9f, i * 30f, 0f), Vector3.one * 2.5f, veilOverride: i % 2 == 0 ? _veilCyan : _veilPortal, replaceAllWithVeil: true, shadows: false);
            }
        }

        private static IEnumerator BuildFissures(DreamWorld w)
        {
            if (DreamBudget.Over) yield return null;
            // fissuras violetas verticais no ar (aviso do pesadelo com 6 cristais)
            for (int i = 0; i < 7; i++)
            {
                if (DreamBudget.Over) yield return null;
                float a = i * 0.9f + 0.2f;
                var p = new Vector3(Mathf.Cos(a) * (80f + i * 18f), 10f + i * 4f, Mathf.Sin(a) * (80f + i * 18f));
                var shard = SpawnDreamAsset("dream_sky_monolith", "AirFissure_" + i, w.DynamicRoot, p, Quaternion.Euler(i * 17f, i * 50f, 8f), new Vector3(0.28f, 2.2f, 0.28f), veilOverride: _veilFissure, replaceAllWithVeil: true, shadows: false);
                w.FissureObjects.Add(shard);
                var ps = Particles("FissureSparks_" + i, w.DynamicRoot, p + Vector3.up * 8f, _moteViolet, 22f, 2.4f, 0.22f, new Vector3(0, -1.5f, 0), ParticleSystemShapeType.Box, new Vector3(1.5f, 16f, 1.5f),
                    Color.white, new Color(0.7f, 0.4f, 1f, 0.6f), 90, 0.6f);
                w.FissureObjects.Add(ps.gameObject);
            }
        }

        private static IEnumerator BuildAmbientParticles(DreamWorld w)
        {
            if (DreamBudget.Over) yield return null;
            // vaga-lumes de sonho por todo o mapa (simulação em mundo, emissores nas regiões)
            Vector3[] centers = { Hearth, Hourglass, Library, Doors, Sea, Cocoon };
            for (int i = 0; i < centers.Length; i++)
                Particles("Fireflies_" + i, w.DynamicRoot, centers[i] + Vector3.up * 4f, i % 2 == 0 ? _moteGold : _moteCyan, 14f, 7f, 0.18f, new Vector3(0, 0.15f, 0),
                    ParticleSystemShapeType.Box, new Vector3(50, 8, 50), Color.white, new Color(1, 1, 1, 0.5f), 120, 0.9f);
        }

        /// <summary>Direção da lua (igual ao padrão do céu) — god rays e luz principal seguem ela.</summary>
        public static readonly Vector3 MoonDir = new Vector3(0.35f, 0.42f, 0.84f).normalized;

        /// <summary>Atmosfera: névoa em 3 camadas, god rays suaves da lua sobre as regiões e poeira de sonho que segue a câmera.</summary>
        private static IEnumerator BuildAtmosphere(DreamWorld w)
        {
            var p = Palette;
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            // névoa em camadas: mar de nuvens denso lá embaixo, véu médio entre ilhas, fiapos altos
            (float y, Color c, float dens, float scale)[] layers =
            {
                (-36f, p.FogLow, 0.7f, 0.010f), (-14f, p.FogMid, 0.28f, 0.014f), (31f, p.FogHigh, 0.09f, 0.008f),
            };
            for (int i = 0; i < layers.Length; i++)
            {
                if (DreamBudget.Over) yield return null;
                var m = DreamMaterials.FogLayer("L" + i, layers[i].c, layers[i].dens, layers[i].scale, new Vector2(0.6f - i * 0.4f, 0.2f + i * 0.3f), 420f);
                var go = Obj("FogLayer_" + i, w.DynamicRoot, quad, m, new Vector3(0, layers[i].y, 0), Quaternion.Euler(90f, i * 31f, 0), new Vector3(840f, 840f, 1f));
                var r = go.GetComponent<MeshRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                w.FogLayers.Add(r);
            }
            // god rays: pares de quads cruzados alinhados à lua, caindo sobre as regiões (aditivos, somem de lado)
            var shaft = DreamMaterials.LightShaft("Moon", p.Shaft, p.ShaftIntensity);
            Vector3 side = Vector3.Cross(MoonDir, Vector3.up).normalized;
            Vector3 side2 = Vector3.Cross(MoonDir, side).normalized;
            Vector3[] targets = { Hearth, Hourglass, Library, Doors, Sea, SkyIsle, Cocoon };
            var rnd = new System.Random(5);
            for (int t = 0; t < targets.Length; t++)
                for (int k = 0; k < 3; k++)
                {
                    if (DreamBudget.Over) yield return null;
                    var off = new Vector3((float)rnd.NextDouble() * 30f - 15f, 0f, (float)rnd.NextDouble() * 30f - 15f);
                    float len = 60f + (float)rnd.NextDouble() * 40f, wid = 5f + (float)rnd.NextDouble() * 8f;
                    var basePos = targets[t] + off + Vector3.up * 1.5f;
                    var root = new GameObject("GodRay_" + t + "_" + k).transform; root.SetParent(w.DynamicRoot, false);
                    root.position = basePos + MoonDir * (len * 0.5f);
                    foreach (var f in new[] { side, side2 })
                    {
                        var go = Obj("Shaft", root, quad, shaft, Vector3.zero, Quaternion.identity, new Vector3(wid, len, 1f));
                        go.transform.rotation = Quaternion.LookRotation(f, MoonDir);
                        var r = go.GetComponent<MeshRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                    }
                    w.GodRays.Add(root.gameObject);
                }
            // poeira de sonho em volta da câmera (o controlador move o emissor com a câmera)
            var dustCol = new Color(p.MoteAccent.r, p.MoteAccent.g, p.MoteAccent.b, 0.62f);
            w.Dust = VfxOverride("DreamDust", w.DynamicRoot, w.HeroSpawn + Vector3.up * 3f) ?? Particles("DreamDust", w.DynamicRoot, w.HeroSpawn + Vector3.up * 3f, _moteGold, 46f, 9f, 0.24f, new Vector3(0.05f, 0.08f, 0.02f),
                ParticleSystemShapeType.Box, new Vector3(48f, 18f, 48f), dustCol, new Color(1f, 1f, 1f, 0.42f), 520, 0.5f);
            if (w.Dust != null)
            {
                var dMain = w.Dust.main;
                dMain.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
            }
            w.Dust2 = VfxOverride("DreamDustFar", w.DynamicRoot, w.HeroSpawn + Vector3.up * 3f) ?? Particles("DreamDustCool", w.DynamicRoot, w.HeroSpawn + Vector3.up * 3f, _moteCyan, 18f, 10f, 0.20f, new Vector3(-0.04f, 0.05f, 0.03f),
                ParticleSystemShapeType.Box, new Vector3(40f, 14f, 40f), new Color(1f, 1f, 1f, 0.46f), new Color(1f, 1f, 1f, 0.24f), 220, 0.6f);
            if (w.Dust2 != null)
            {
                var d2Main = w.Dust2.main;
                d2Main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.20f);
            }
            // rochas soltas flutuando em volta da Fogueira (silhueta no primeiro plano)
            for (int i = 0; i < 5; i++)
            {
                if (DreamBudget.Over) yield return null;
                float a = i * 1.3f + 0.4f;
                var rp = Hearth + new Vector3(Mathf.Cos(a) * (28f + i * 3f), 5f + i * 2.5f, Mathf.Sin(a) * (28f + i * 3f));
                var rock = Rock("HearthRock_" + i, w.DynamicRoot, i % 2 == 0 ? _isle : _isleCocoon, rp, Quaternion.Euler(i * 7f, i * 61f, i * 5f), 2.2f + i * 0.6f, 200 + i);
                Bob(w, rock.transform);
            }
        }

        /// <summary>Resolve destinos dos teleportes depois que as âncoras existem (nomes codificados no build).</summary>
        public static void WireDestinations(DreamWorld w)
        {
            Transform Find(string n) { foreach (var a in w.RegionAnchors) if (a != null && a.name == "Anchor_" + n) return a; return null; }
            var hearth = Find("Hearth"); var hourglass = Find("Hourglass"); var library = Find("Library");
            var doors = Find("Doors"); var sea = Find("Sea"); var sky = Find("SkyIsle"); var cocoon = Find("Cocoon");
            Transform[] ring = { hourglass, library, sea, cocoon, sky };
            foreach (var tp in w.Teleporters)
            {
                if (tp == null || tp.Destination != null) continue;
                string n = tp.name;
                if (n == "DoorFrontTp") tp.Destination = library;
                else if (n == "DoorBackTp") tp.Destination = cocoon;
                else if (n == "VaseTp") tp.Destination = hourglass;
                else if (n.StartsWith("FakeWallTp_", System.StringComparison.Ordinal))
                {
                    int.TryParse(n.Substring("FakeWallTp_".Length), out int k);
                    tp.Destination = ring[Mathf.Abs(k) % ring.Length];
                }
            }
            Transform[] portalDests = { library, sea, cocoon, hourglass, sky, hearth, doors };
            for (int i = 0; i < w.RandomPortals.Count; i++)
            {
                var rp = w.RandomPortals[i];
                rp.Destinations.Clear();
                for (int k = 0; k < 3; k++) rp.Destinations.Add(portalDests[(i * 2 + k) % portalDests.Length]);
                rp.Teleporter.Destination = rp.Destinations[0];
            }
        }
    }
}
