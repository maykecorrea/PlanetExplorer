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
        private static Material _veilGold, _veilCyan, _veilPink, _veilPortal, _veilWater, _veilFissure, _veilWhale, _veilJelly;
        private static Material _moteGold, _moteCyan, _moteViolet, _moteWater, _moteRed;

        public static DreamWorld Build(Transform parent, DreamTier tier, int crystals, int seed = 7)
        {
            var w = new DreamWorld();
            w.Root = new GameObject("DreamWorld").transform; w.Root.SetParent(parent, false);
            w.StaticRoot = new GameObject("Static").transform; w.StaticRoot.SetParent(w.Root, false);
            w.DynamicRoot = new GameObject("Dynamic").transform; w.DynamicRoot.SetParent(w.Root, false);
            CreateMaterials();

            BuildHearth(w);
            BuildHourglassGarden(w);
            BuildLibrary(w);
            BuildHallOfDoors(w);
            BuildUpwardSea(w);
            BuildCocoonHeart(w);
            BuildBridges(w);
            BuildRandomPortals(w);
            BuildSkyGiants(w);
            BuildFissures(w);
            BuildAmbientParticles(w);

            // Pesadelo: pontos de nascimento dos Ecos de Malakor
            w.EchoSpawns.AddRange(new[]
            {
                Hourglass + new Vector3(10, 0.2f, -6), Library + new Vector3(-8, 0.2f, 6), Doors + new Vector3(12, 0.2f, 10),
                Sea + new Vector3(-14, 0.2f, 12), Cocoon + new Vector3(-8, 0.2f, -10), Hearth + new Vector3(12, 0.2f, 12),
            });

            StaticBatchingUtility.Combine(w.StaticRoot.gameObject);
            return w;
        }

        // ============================================================ materiais
        private static void CreateMaterials()
        {
            _isle = DreamMaterials.Surface("Isle", new Color(0.76f, 0.72f, 0.92f), new Color(0.60f, 0.95f, 0.84f), new Color(0.5f, 1.4f, 2.4f), 0.28f);
            _isleWarm = DreamMaterials.Surface("IsleWarm", new Color(0.98f, 0.76f, 0.70f), new Color(1.0f, 0.92f, 0.66f), new Color(2.4f, 1.6f, 0.5f), 0.30f);
            _isleSea = DreamMaterials.Surface("IsleSea", new Color(0.42f, 0.66f, 0.86f), new Color(0.72f, 0.98f, 1.0f), new Color(0.3f, 2.0f, 2.2f), 0.30f);
            _isleCocoon = DreamMaterials.Surface("IsleCocoon", new Color(0.62f, 0.52f, 0.86f), new Color(0.95f, 0.72f, 1.0f), new Color(1.8f, 0.6f, 2.6f), 0.35f);
            _porcelain = DreamMaterials.Surface("Porcelain", new Color(0.96f, 0.95f, 1.0f), new Color(1.0f, 0.86f, 0.92f), new Color(2.2f, 1.7f, 0.6f), 0.18f, 1.1f, 0.85f, 0.35f);
            _gold = DreamMaterials.Surface("Gold", new Color(1.0f, 0.78f, 0.38f), new Color(1.0f, 0.9f, 0.6f), new Color(2.6f, 1.8f, 0.6f), 0.08f, 1.3f, 0.9f);
            _bridge = DreamMaterials.Surface("Bridge", new Color(1.0f, 0.93f, 0.78f), new Color(1.0f, 0.97f, 0.88f), new Color(2.8f, 2.2f, 1.0f), 0.55f, 1.4f, 0.7f, 0.5f);
            _wall = DreamMaterials.Surface("Wall", new Color(0.98f, 0.70f, 0.86f), new Color(1.0f, 0.85f, 0.95f), new Color(2.4f, 0.9f, 2.0f), 0.38f, 1.0f, 0.55f, 0.25f);
            _door = DreamMaterials.Surface("Door", new Color(0.62f, 0.38f, 0.30f), new Color(0.85f, 0.55f, 0.40f), new Color(2.2f, 1.4f, 0.5f), 0.20f, 0.9f, 0.6f);
            _book1 = DreamMaterials.Surface("Book1", new Color(0.55f, 0.12f, 0.20f), new Color(0.75f, 0.22f, 0.28f), new Color(2.4f, 1.7f, 0.6f), 0.10f, 0.8f, 0.6f, 0.4f);
            _book2 = DreamMaterials.Surface("Book2", new Color(0.12f, 0.22f, 0.55f), new Color(0.22f, 0.38f, 0.78f), new Color(1.2f, 1.8f, 2.6f), 0.10f, 0.8f, 0.6f, 0.4f);
            _book3 = DreamMaterials.Surface("Book3", new Color(0.12f, 0.45f, 0.30f), new Color(0.25f, 0.65f, 0.45f), new Color(1.0f, 2.4f, 1.2f), 0.10f, 0.8f, 0.6f, 0.4f);
            _pages = DreamMaterials.Surface("Pages", new Color(0.98f, 0.95f, 0.86f), new Color(1.0f, 0.98f, 0.92f), new Color(1.2f, 1.0f, 0.6f), 0.05f, 0.3f, 0.2f, 1.5f);
            _pearl = DreamMaterials.Surface("Pearl", new Color(0.92f, 0.90f, 1.0f), new Color(1.0f, 0.95f, 1.0f), new Color(0.8f, 2.2f, 2.8f), 0.6f, 1.8f, 0.9f, 0.22f);
            _shadowStone = DreamMaterials.Surface("ShadowStone", new Color(0.16f, 0.10f, 0.18f), new Color(0.26f, 0.12f, 0.22f), new Color(2.6f, 0.2f, 0.5f), 0.45f, 0.6f, 0.4f, 0.18f);

            _veilGold = DreamMaterials.Veil("Gold", new Color(1.6f, 1.2f, 0.5f, 1f), new Color(2.4f, 1.9f, 0.9f, 1f), 0.35f);
            _veilCyan = DreamMaterials.Veil("Cyan", new Color(0.4f, 1.3f, 1.6f, 1f), new Color(1.0f, 2.0f, 2.4f, 1f), 0.28f);
            _veilPink = DreamMaterials.Veil("Pink", new Color(1.5f, 0.6f, 1.2f, 1f), new Color(2.2f, 1.2f, 2.0f, 1f), 0.18f, 0f, 0.15f);
            _veilPortal = DreamMaterials.Veil("Portal", new Color(1.0f, 0.6f, 2.0f, 1f), new Color(2.0f, 1.6f, 2.8f, 1f), 0.6f, 0.8f, 0.5f);
            _veilWater = DreamMaterials.Veil("Water", new Color(0.3f, 0.9f, 1.3f, 1f), new Color(0.9f, 1.8f, 2.2f, 1f), 0.5f, 0f, 0.08f);
            _veilFissure = DreamMaterials.Veil("Fissure", new Color(1.6f, 0.5f, 2.8f, 1f), new Color(2.8f, 1.2f, 3.2f, 1f), 0.75f, 0f, 0.9f);
            _veilWhale = DreamMaterials.Veil("Whale", new Color(0.5f, 0.8f, 1.4f, 1f), new Color(1.3f, 1.8f, 2.6f, 1f), 0.22f, 0f, 0.05f);
            _veilJelly = DreamMaterials.Veil("Jelly", new Color(1.2f, 0.7f, 1.6f, 1f), new Color(2.0f, 1.5f, 2.6f, 1f), 0.4f, 0f, 0.2f);

            _moteGold = DreamMaterials.Mote("Gold", new Color(2.2f, 1.6f, 0.7f, 1f));
            _moteCyan = DreamMaterials.Mote("Cyan", new Color(0.6f, 1.8f, 2.4f, 1f));
            _moteViolet = DreamMaterials.Mote("Violet", new Color(1.8f, 0.7f, 2.6f, 1f));
            _moteWater = DreamMaterials.Mote("Water", new Color(0.7f, 1.6f, 2.2f, 0.8f), 1.4f);
            _moteRed = DreamMaterials.Mote("Red", new Color(2.6f, 0.3f, 0.4f, 1f));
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
            return go;
        }

        private static GameObject Prim(PrimitiveType type, string name, Transform parent, Material mat, Vector3 pos, Quaternion rot, Vector3 scale, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localRotation = rot; go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!keepCollider) Kill(go.GetComponent<Collider>());
            return go;
        }

        private static GameObject Island(DreamWorld w, string name, Vector3 topCenter, float radius, float depth, int seed, Material mat)
        {
            var mesh = DreamMeshes.FloatingIsland(radius, depth, seed, 0.3f, 12, 56);
            return Obj(name, w.StaticRoot, mesh, mat, topCenter, Quaternion.Euler(0f, seed * 37f % 360f, 0f), Vector3.one, true);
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
            main.prewarm = true;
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

        private static void Spin(DreamWorld w, Transform t, Vector3 axis, float degPerSec) { w.Spinners.Add(t); w.SpinnerAxes.Add(axis); w.SpinnerSpeeds.Add(degPerSec); }
        private static void Bob(DreamWorld w, Transform t) { w.Bobbers.Add(t); w.BobberBase.Add(t.position); }

        private static List<Vector2> P(params float[] xy)
        {
            var l = new List<Vector2>(xy.Length / 2);
            for (int i = 0; i + 1 < xy.Length; i += 2) l.Add(new Vector2(xy[i], xy[i + 1]));
            return l;
        }

        private static DreamInteractable Chest(DreamWorld w, string name, Vector3 pos, float yaw, bool rare)
        {
            var root = new GameObject("DreamChest_" + name).transform; root.SetParent(w.DynamicRoot, false);
            root.position = pos; root.rotation = Quaternion.Euler(0, yaw, 0);
            var body = rare ? _shadowStone : _pearl;
            Prim(PrimitiveType.Cube, "Body", root, body, new Vector3(0, 0.42f, 0), Quaternion.identity, new Vector3(1.3f, 0.8f, 0.85f), true);
            var lid = new GameObject("LidPivot").transform; lid.SetParent(root, false); lid.localPosition = new Vector3(0, 0.82f, -0.42f);
            Prim(PrimitiveType.Cube, "Lid", lid, _gold, new Vector3(0, 0.12f, 0.42f), Quaternion.identity, new Vector3(1.36f, 0.24f, 0.9f), false);
            var glow = Prim(PrimitiveType.Sphere, "Glow", root, rare ? _veilFissure : _veilGold, new Vector3(0, 0.9f, 0), Quaternion.identity, Vector3.one * 1.6f, false);
            Particles(name + "_motes", root, pos + Vector3.up * 0.9f, rare ? _moteRed : _moteGold, 10f, 2.4f, 0.12f, new Vector3(0, 0.5f, 0),
                ParticleSystemShapeType.Sphere, Vector3.one * 0.8f, Color.white, new Color(1, 1, 1, 0.6f), 40, 0.3f);
            var it = new DreamInteractable { T = root, Radius = 2.4f, PromptPt = rare ? DreamLines.ChestRare.Pt : DreamLines.PromptChest.Pt, PromptEn = rare ? DreamLines.ChestRare.En : DreamLines.PromptChest.En };
            it.OnUse = () =>
            {
                lid.localRotation = Quaternion.Euler(-105f, 0, 0);
                if (glow != null) glow.SetActive(false);
            };
            w.Interactables.Add(it);
            return it;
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
        private static void BuildHearth(DreamWorld w)
        {
            Island(w, "Isle_Hearth", Hearth, 21f, 26f, 11, _isle);
            w.RegionAnchors.Add(Anchor(w, "Hearth", Hearth + new Vector3(0, 0, -6), 0f));
            w.HeroSpawn = Hearth + new Vector3(0f, 0.1f, -6f); w.HeroSpawnYaw = 0f;
            w.PartnerSpawn = Hearth + new Vector3(2.4f, 0.1f, -8f);

            // fogueira que não queima: chamas violetas em cristais flutuando sobre um anel de pedras que orbitam
            var fire = new GameObject("DreamHearth").transform; fire.SetParent(w.DynamicRoot, false); fire.position = Hearth + new Vector3(0, 0.2f, 2f);
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f;
                var stone = Obj("OrbitStone_" + i, fire, DreamMeshes.Crystal(0.6f, 0.45f, 6, i + 3, "Stone", Color.white), _pearl,
                    new Vector3(Mathf.Cos(a) * 1.8f, 0.3f + 0.25f * Mathf.Sin(i), Mathf.Sin(a) * 1.8f), Quaternion.Euler(i * 23f, i * 47f, 0), Vector3.one);
                stone.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Spin(w, fire, Vector3.up, 9f);
            var flame = Obj("FlameCrystal", fire, DreamMeshes.Crystal(2.2f, 0.55f, 7, 5, "Flame", Color.white), _veilPortal, new Vector3(0, 0.9f, 0), Quaternion.identity, Vector3.one);
            Spin(w, flame.transform, Vector3.up, -30f);
            Particles("HearthFlames", fire, fire.position + Vector3.up * 0.8f, _moteViolet, 45f, 1.8f, 0.55f, new Vector3(0, 1.4f, 0),
                ParticleSystemShapeType.Circle, new Vector3(0.7f, 0.7f, 0.7f), new Color(1, 0.8f, 1, 1), new Color(0.6f, 0.4f, 1, 0.7f), 160, 0.6f);
            PointLight(w, "Hearth", fire.position + Vector3.up * 2f, new Color(0.85f, 0.55f, 1.0f), 3.2f, 22f);

            // flores-sino de luz (somem no pesadelo)
            for (int i = 0; i < 14; i++)
            {
                float a = i * 2.39996f; float r = 6f + (i % 5) * 2.6f;
                var p = Hearth + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                var stem = Obj("BellFlower_" + i, w.StaticRoot,
                    DreamMeshes.Lathe(P(0.05f, 0f, 0.04f, 1.1f, 0.06f, 1.4f, 0.45f, 1.55f, 0.5f, 1.85f, 0.05f, 2.05f), 10, "Bell", new Color(0.5f, 0.9f, 0.7f), new Color(1f, 0.8f, 1f)),
                    _isleCocoon, p, Quaternion.Euler(Mathf.Sin(i) * 12f, i * 40f, Mathf.Cos(i) * 12f), Vector3.one * (0.8f + (i % 3) * 0.35f));
                w.CalmOnly.Add(stem);
            }
            // fissuras no chão (6º cristal)
            for (int i = 0; i < 5; i++)
            {
                var crack = Obj("GroundFissure_" + i, w.DynamicRoot,
                    DreamMeshes.Ribbon(Vector3.zero, new Vector3(Mathf.Cos(i * 1.3f) * 9f, 0f, Mathf.Sin(i * 1.3f) * 9f), 0.35f, 0f, 12, 0.02f, "Crack", 25f),
                    _veilFissure, Hearth + new Vector3(Mathf.Cos(i * 2.1f) * 4f, 0.06f, Mathf.Sin(i * 2.1f) * 4f), Quaternion.identity, Vector3.one);
                w.FissureObjects.Add(crack);
            }
        }

        private static void BuildHourglassGarden(DreamWorld w)
        {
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
                var basePos = Hourglass + spots[i];
                var root = new GameObject("GiantHourglass_" + i).transform; root.SetParent(w.StaticRoot, false); root.position = basePos;
                root.rotation = Quaternion.Euler(i == 1 ? 8f : 0f, i * 50f, i == 2 ? -12f : 0f); root.localScale = Vector3.one * scales[i];
                Obj("Glass", root, glass, _veilCyan, Vector3.zero, Quaternion.identity, Vector3.one);
                var collider = Prim(PrimitiveType.Cylinder, "Blocker", root, _gold, new Vector3(0, 7.5f, 0), Quaternion.identity, new Vector3(6.2f, 7.5f, 6.2f), true);
                collider.GetComponent<MeshRenderer>().enabled = false;
                Prim(PrimitiveType.Cylinder, "CapBottom", root, _gold, new Vector3(0, 0.2f, 0), Quaternion.identity, new Vector3(8f, 0.2f, 8f), false);
                Prim(PrimitiveType.Cylinder, "CapTop", root, _gold, new Vector3(0, 14.8f, 0), Quaternion.identity, new Vector3(8f, 0.2f, 8f), false);
                for (int k = 0; k < 4; k++)
                {
                    float a = k * Mathf.PI * 0.5f + 0.4f;
                    Prim(PrimitiveType.Cylinder, "Post_" + k, root, _gold, new Vector3(Mathf.Cos(a) * 3.7f, 7.5f, Mathf.Sin(a) * 3.7f), Quaternion.identity, new Vector3(0.35f, 7.5f, 0.35f), false);
                }
                // areia: monte embaixo, cone no topo (invertido: a de cima está cheia)
                Obj("SandTop", root, DreamMeshes.Lathe(P(0.1f, 9f, 2.4f, 10.2f, 3.0f, 12.5f, 0.1f, 13.6f), 24, "Sand", Color.white, Color.white), _isleWarm, Vector3.zero, Quaternion.identity, Vector3.one);
                Particles("SandUp_" + i, root, root.position + Vector3.up * 3f * scales[i], _moteGold, 60f, 2.2f, 0.18f, new Vector3(0, 3.2f * scales[i], 0),
                    ParticleSystemShapeType.Circle, Vector3.one * 0.25f, new Color(1, 0.85f, 0.5f, 1), new Color(1, 0.7f, 0.3f, 0.8f), 200, 0.08f);
            }
            // xícara gigante com um lago (ninguém sabe de quem é)
            var cup = Obj("GiantTeacup", w.StaticRoot,
                DreamMeshes.Lathe(P(0.1f, 0f, 3.5f, 0.1f, 4.2f, 0.6f, 6.5f, 3.2f, 7.2f, 6.2f, 7.0f, 6.4f, 6.4f, 6.0f, 5.8f, 3.0f, 3.8f, 0.9f, 0.1f, 0.8f), 48, "Teacup", new Color(0.95f, 0.9f, 1f), Color.white),
                _porcelain, Hourglass + new Vector3(-30f, -0.3f, -10f), Quaternion.Euler(9f, 0f, -14f), Vector3.one, true);
            Obj("TeacupLake", cup.transform, DreamMeshes.Disc(6.1f, 40, "Lake"), _veilWater, new Vector3(0, 4.6f, 0), Quaternion.Euler(90, 0, 0), Vector3.one);
            Obj("TeacupHandle", cup.transform, DreamMeshes.Torus(2.2f, 0.5f, 28, 12, "Handle", Color.white), _porcelain, new Vector3(7.4f, 3.4f, 0), Quaternion.Euler(0, 0, 10), Vector3.one);
            PointLight(w, "Hourglass", Hourglass + new Vector3(0, 8, 4), new Color(1.0f, 0.78f, 0.45f), 2.6f, 40f);
            Chest(w, "Hourglass", Hourglass + new Vector3(22f, 0.05f, 4f), -60f, false);
            Chest(w, "HourglassSat", Hourglass + new Vector3(-44f, 9.05f, 18f), 30f, false);
            // ponte curta até o satélite alto
            var b = DreamMeshes.Ribbon(Hourglass + new Vector3(-28f, 0.05f, 10f), Hourglass + new Vector3(-37f, 9.05f, 16f), 2.6f, 1.2f, 18, 0.35f, "SatBridge");
            Obj("Bridge_Sat1", w.StaticRoot, b, _bridge, Vector3.zero, Quaternion.identity, Vector3.one, true);
        }

        private static void BuildLibrary(DreamWorld w)
        {
            Island(w, "Isle_Library", Library, 27f, 30f, 31, _isle);
            w.RegionAnchors.Add(Anchor(w, "Library", Library + new Vector3(-18, 0, 0), 90f));
            var books = new[] { _book1, _book2, _book3 };
            // livros colossais em pé, deitados, abertos, flutuando
            for (int i = 0; i < 12; i++)
            {
                float a = i * 0.9f; float r = 12f + (i % 4) * 3.5f;
                var p = Library + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                bool floating = i % 3 == 0;
                var root = new GameObject("GiantBook_" + i).transform; root.SetParent(floating ? w.DynamicRoot : w.StaticRoot, false);
                root.position = p + (floating ? Vector3.up * (7f + i) : Vector3.up * 2.6f);
                root.rotation = Quaternion.Euler(floating ? 70f + i * 9f : 0f, i * 33f, floating ? i * 11f : (i % 2 == 0 ? 0f : 90f));
                Prim(PrimitiveType.Cube, "Cover", root, books[i % 3], Vector3.zero, Quaternion.identity, new Vector3(4.2f, 5.2f, 1.1f), !floating);
                Prim(PrimitiveType.Cube, "Pages", root, _pages, new Vector3(0.12f, 0, 0), Quaternion.identity, new Vector3(4.0f, 4.95f, 1.15f), false);
                if (floating) { Bob(w, root); Spin(w, root, new Vector3(0.2f, 1f, 0.1f), 4f + i); }
            }
            // ESCADA SEM FIM: espiral em volta de uma coluna de livros; no topo, o arco te devolve ao primeiro degrau
            var col = Library + new Vector3(6f, 0f, 4f);
            for (int i = 0; i < 18; i++)
                Prim(PrimitiveType.Cube, "BookPillar_" + i, w.StaticRoot, books[i % 3], col + new Vector3(0, 0.75f + i * 1.55f, 0), Quaternion.Euler(0, i * 23f, 0), new Vector3(5.2f, 1.5f, 5.2f), true);
            int steps = 58; float rise = 0.42f, radius = 5.4f;
            for (int i = 0; i < steps; i++)
            {
                float a = i * 0.21f;
                var p = col + new Vector3(Mathf.Cos(a) * radius, 0.21f + i * rise, Mathf.Sin(a) * radius);
                Prim(PrimitiveType.Cube, "Step_" + i, w.StaticRoot, i % 2 == 0 ? _pages : _gold, p, Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0), new Vector3(2.6f, 0.36f, 1.25f), true);
            }
            var topA = (steps - 1) * 0.21f;
            var topPos = col + new Vector3(Mathf.Cos(topA + 0.5f) * (radius + 1.2f), steps * rise, Mathf.Sin(topA + 0.5f) * (radius + 1.2f));
            var landing = Prim(PrimitiveType.Cylinder, "StairLanding", w.StaticRoot, _porcelain, topPos, Quaternion.identity, new Vector3(6f, 0.2f, 6f), true);
            Chest(w, "StairTop", topPos + new Vector3(0, 0.25f, 0), 0f, false);
            var bottom = Anchor(w, "StairBottom", col + new Vector3(Mathf.Cos(-0.35f) * (radius + 0.4f), 0.05f, Mathf.Sin(-0.35f) * (radius + 0.4f)), 0f);
            var archPos = topPos + new Vector3(Mathf.Cos(topA + 1.3f) * 2.6f, 0.2f, Mathf.Sin(topA + 1.3f) * 2.6f);
            float archYaw = -(topA + 1.3f) * Mathf.Rad2Deg + 90f;
            BuildArch(w, "EndlessArch", archPos, archYaw, _gold, _veilGold);
            Teleporter(w, "EndlessStair", archPos, archYaw, SurrealTeleporter.TriggerMode.OnWalkThrough, SurrealTeleporter.CrossingRule.AnyEntry,
                bottom, new Vector3(1.2f, 1.6f, 0.45f), new Color(1f, 0.95f, 0.8f));
            // escultura de Escher flutuando (decor): cubo de arestas com escadas em faces de gravidade diferente
            var escher = new GameObject("EscherCube").transform; escher.SetParent(w.DynamicRoot, false); escher.position = Library + new Vector3(-6f, 34f, -10f);
            for (int e = 0; e < 12; e++)
            {
                Vector3 c = new Vector3((e & 1) == 0 ? -5 : 5, (e & 2) == 0 ? -5 : 5, 0);
                Quaternion r = e < 4 ? Quaternion.identity : (e < 8 ? Quaternion.Euler(0, 90, 0) : Quaternion.Euler(90, 0, 0));
                var bar = Prim(PrimitiveType.Cube, "Edge_" + e, escher, _gold, r * c, r, new Vector3(0.5f, 0.5f, 10.5f), false);
                bar.transform.localRotation = r;
            }
            for (int f = 0; f < 3; f++)
                for (int s = 0; s < 8; s++)
                {
                    var q = Quaternion.Euler(f * 90f, f * 90f, 0);
                    Prim(PrimitiveType.Cube, "EscherStep", escher, _pages, q * new Vector3(-4 + s, -4 + s * 0.9f, -4.5f), q, new Vector3(1f, 0.25f, 2f), false);
                }
            Spin(w, escher, new Vector3(0.3f, 1f, 0.2f), 3f);
            PointLight(w, "Library", Library + new Vector3(0, 9, 0), new Color(1.0f, 0.86f, 0.6f), 2.4f, 38f);
            Particles("Pages", w.DynamicRoot, Library + Vector3.up * 10f, _moteGold, 8f, 8f, 0.45f, new Vector3(0.2f, 0.25f, 0f),
                ParticleSystemShapeType.Box, new Vector3(40, 16, 40), new Color(1, 0.97f, 0.88f, 0.9f), new Color(1, 0.9f, 0.7f, 0.6f), 90, 0.8f);
        }

        private static void BuildArch(DreamWorld w, string name, Vector3 pos, float yaw, Material frame, Material membrane)
        {
            var root = new GameObject(name).transform; root.SetParent(w.DynamicRoot, false); root.position = pos; root.rotation = Quaternion.Euler(0, yaw, 0);
            Prim(PrimitiveType.Cube, "PostL", root, frame, new Vector3(-1.35f, 1.7f, 0), Quaternion.identity, new Vector3(0.3f, 3.4f, 0.4f), false);
            Prim(PrimitiveType.Cube, "PostR", root, frame, new Vector3(1.35f, 1.7f, 0), Quaternion.identity, new Vector3(0.3f, 3.4f, 0.4f), false);
            Obj("ArchTop", root, DreamMeshes.Torus(1.35f, 0.16f, 24, 8, "Arch", Color.white), frame, new Vector3(0, 3.4f, 0), Quaternion.identity, new Vector3(1, 0.7f, 1));
            Prim(PrimitiveType.Quad, "Membrane", root, membrane, new Vector3(0, 1.85f, 0), Quaternion.identity, new Vector3(2.5f, 3.7f, 1f), false);
        }

        private static void BuildHallOfDoors(DreamWorld w)
        {
            Island(w, "Isle_DoorsRim", Doors + new Vector3(0, -0.6f, 0), 36f, 32f, 41, _isleCocoon);
            w.RegionAnchors.Add(Anchor(w, "Doors", Doors + new Vector3(24, 0, 0), -90f));
            // piso claro do salão (no Pesadelo some e vira abismo — só sobram os pilares)
            var floor = Prim(PrimitiveType.Cylinder, "BrightHallFloor", w.DynamicRoot, _porcelain, Doors + new Vector3(0, -0.05f, 0), Quaternion.identity, new Vector3(44f, 0.1f, 44f), true);
            w.BrightHallFloors.Add(floor);
            // labirinto de paredes cor-de-rosa; algumas são falsas (atravessáveis → te levam a outro lugar)
            int wallIdx = 0;
            for (int gx = -2; gx <= 2; gx++)
                for (int gz = -2; gz <= 2; gz++)
                {
                    if (gx == 0 && gz == 0) continue; // centro: a porta solta
                    if (((gx * 7 + gz * 13) & 3) == 0) continue;
                    bool horizontal = ((gx + gz) & 1) == 0;
                    var p = Doors + new Vector3(gx * 7.5f, 0f, gz * 7.5f);
                    float yaw = horizontal ? 0f : 90f;
                    bool fake = (wallIdx % 4) == 1;
                    var wall = Prim(PrimitiveType.Cube, (fake ? "FakeWall_" : "Wall_") + wallIdx, w.DynamicRoot, _wall, p + Vector3.up * 2.4f, Quaternion.Euler(0, yaw, 0), new Vector3(6.5f, 4.8f, 0.6f), !fake);
                    var shimmer = Prim(PrimitiveType.Quad, "Shimmer", wall.transform, _veilPink, new Vector3(0, 0, -0.52f), Quaternion.identity, Vector3.one * 1.01f, false);
                    w.BrightHallFloors.Add(wall);
                    if (!fake) shimmer.SetActive(false);
                    else
                    {
                        int dest = (wallIdx / 4) % 5; // anel de destinos (Ampulhetas, Biblioteca, Mar, Casulo, Céu)
                        Teleporter(w, "FakeWall_" + wallIdx, p, yaw, SurrealTeleporter.TriggerMode.OnWalkThrough, SurrealTeleporter.CrossingRule.AnyEntry,
                            null, new Vector3(3.25f, 2.4f, 0.5f), new Color(1f, 0.7f, 0.95f)).name = "FakeWallTp_" + dest;
                    }
                    wallIdx++;
                }
            // PORTA SOLTA no meio do nada: face da frente → Biblioteca, face de trás → Coração do Casulo
            var door = new GameObject("LooseDoor").transform; door.SetParent(w.DynamicRoot, false); door.position = Doors; door.rotation = Quaternion.Euler(0, 20f, 0);
            Prim(PrimitiveType.Cube, "FrameL", door, _door, new Vector3(-1.05f, 1.6f, 0), Quaternion.identity, new Vector3(0.22f, 3.2f, 0.3f), true);
            Prim(PrimitiveType.Cube, "FrameR", door, _door, new Vector3(1.05f, 1.6f, 0), Quaternion.identity, new Vector3(0.22f, 3.2f, 0.3f), true);
            Prim(PrimitiveType.Cube, "FrameTop", door, _door, new Vector3(0, 3.25f, 0), Quaternion.identity, new Vector3(2.32f, 0.22f, 0.3f), false);
            var leaf = new GameObject("LeafPivot").transform; leaf.SetParent(door, false); leaf.localPosition = new Vector3(-0.95f, 0, 0.05f); leaf.localRotation = Quaternion.Euler(0, -112f, 0);
            Prim(PrimitiveType.Cube, "Leaf", leaf, _door, new Vector3(0.95f, 1.55f, 0), Quaternion.identity, new Vector3(1.9f, 3.05f, 0.1f), false);
            Prim(PrimitiveType.Sphere, "Knob", leaf, _gold, new Vector3(1.65f, 1.5f, 0.1f), Quaternion.identity, Vector3.one * 0.16f, false);
            Prim(PrimitiveType.Quad, "FrontFace", door, _veilGold, new Vector3(0, 1.55f, 0.02f), Quaternion.identity, new Vector3(1.9f, 3.05f, 1), false);
            Prim(PrimitiveType.Quad, "BackFace", door, _veilCyan, new Vector3(0, 1.55f, -0.02f), Quaternion.Euler(0, 180, 0), new Vector3(1.9f, 3.05f, 1), false);
            Particles("DoorDust", door, Doors + Vector3.up * 1.5f, _moteGold, 14f, 2.5f, 0.12f, new Vector3(0, 0.2f, 0), ParticleSystemShapeType.Box, new Vector3(2, 3, 0.4f), Color.white, new Color(1, 1, 1, 0.5f), 60);
            Teleporter(w, "DoorFront", Doors, 20f, SurrealTeleporter.TriggerMode.OnWalkThrough, SurrealTeleporter.CrossingRule.FrontToBack, null, new Vector3(0.9f, 1.55f, 0.6f), new Color(1f, 0.9f, 0.6f)).name = "DoorFrontTp";
            Teleporter(w, "DoorBack", Doors, 20f, SurrealTeleporter.TriggerMode.OnWalkThrough, SurrealTeleporter.CrossingRule.BackToFront, null, new Vector3(0.9f, 1.55f, 0.6f), new Color(0.6f, 0.95f, 1f)).name = "DoorBackTp";
            // VASO que fala: 1 fala absurda (1.5 s) → flash branco/roxo → te leva ao satélite das ampulhetas
            var vasePos = Doors + new Vector3(-6f, 0f, 3.5f);
            var vase = Obj("TalkingVase", w.DynamicRoot,
                DreamMeshes.Lathe(P(0.1f, 0f, 0.7f, 0.05f, 1.1f, 0.6f, 1.25f, 1.3f, 0.9f, 2.0f, 0.45f, 2.4f, 0.55f, 2.7f, 0.1f, 2.65f), 32, "Vase", new Color(0.3f, 0.5f, 1f), new Color(1f, 0.8f, 1f), 0.03f, 4),
                _porcelain, vasePos, Quaternion.identity, Vector3.one * 1.1f);
            Obj("VaseEye", vase.transform, DreamMeshes.Disc(0.22f, 20, "Eye"), _veilGold, new Vector3(0, 1.55f, -1.27f), Quaternion.identity, Vector3.one);
            w.CalmOnly.Add(vase);
            var vtp = Teleporter(w, "Vase", vasePos, 0f, SurrealTeleporter.TriggerMode.OnInteractTalk, SurrealTeleporter.CrossingRule.AnyEntry, null, Vector3.one, new Color(0.8f, 0.55f, 1f));
            vtp.name = "VaseTp"; vtp.PromptPt = DreamLines.PromptVase.Pt; vtp.PromptEn = DreamLines.PromptVase.En;
            PointLight(w, "Doors", Doors + new Vector3(0, 6, 0), new Color(1.0f, 0.62f, 0.9f), 2.8f, 36f);
            // Pesadelo: pilares sobre o abismo com baús raros
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + 0.6f;
                var pp = Doors + new Vector3(Mathf.Cos(a) * 13f, 0f, Mathf.Sin(a) * 13f);
                var pillar = Prim(PrimitiveType.Cylinder, "AbyssPillar_" + i, w.DynamicRoot, _shadowStone, pp + new Vector3(0, -6f, 0), Quaternion.identity, new Vector3(3.2f, 6f, 3.2f), true);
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
                float a = i * Mathf.PI * 0.5f + 0.6f;
                var from = Doors + new Vector3(Mathf.Cos(a) * 30f, -0.55f, Mathf.Sin(a) * 30f);
                var to = Doors + new Vector3(Mathf.Cos(a) * 14.4f, 0.02f, Mathf.Sin(a) * 14.4f);
                var plank = Obj("AbyssWalk_" + i, w.DynamicRoot, DreamMeshes.Ribbon(from, to, 1.4f, -0.8f, 16, 0.2f, "Plank", 8f), _shadowStone, Vector3.zero, Quaternion.identity, Vector3.one, true);
                w.AbyssOnly.Add(plank);
            }
        }

        private static void BuildUpwardSea(DreamWorld w)
        {
            Island(w, "Isle_SeaShore", Sea, 34f, 22f, 51, _isleSea);
            w.RegionAnchors.Add(Anchor(w, "Sea", Sea + new Vector3(0, 0, 22), 180f));
            // lago-espelho e cachoeiras que caem para CIMA
            Obj("MirrorLake", w.DynamicRoot, DreamMeshes.Disc(16f, 56, "SeaLake"), _veilWater, Sea + new Vector3(0, 0.15f, -6f), Quaternion.Euler(90, 0, 0), Vector3.one);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 1.57f + 0.3f;
                var p = Sea + new Vector3(Mathf.Cos(a) * 11f, 0.2f, -6f + Mathf.Sin(a) * 11f);
                Particles("UpFall_" + i, w.DynamicRoot, p, _moteWater, 140f, 3.4f, 0.55f, new Vector3(0, 13f, 0), ParticleSystemShapeType.Box, new Vector3(3f, 0.2f, 0.6f),
                    new Color(0.7f, 1f, 1f, 0.9f), new Color(0.4f, 0.8f, 1f, 0.6f), 600, 0.25f);
                Prim(PrimitiveType.Quad, "UpFallSheet_" + i, w.DynamicRoot, _veilWater, p + Vector3.up * 7f, Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90f, 0), new Vector3(3f, 14f, 1f), false);
            }
            // ilhas de cabeça para baixo no alto, com árvores-água-viva penduradas
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.25f;
                var p = Sea + new Vector3(Mathf.Cos(a) * 26f, 30f + i * 3f, -10f + Mathf.Sin(a) * 20f);
                var isle = Obj("UpsideDownIsle_" + i, w.StaticRoot, DreamMeshes.FloatingIsland(8f + i, 10f, 60 + i), _isleSea, p, Quaternion.Euler(180f, i * 40f, 0f), Vector3.one);
                for (int j = 0; j < 3; j++)
                {
                    var tp = p + new Vector3(Mathf.Cos(j * 2.1f) * 3f, -0.4f, Mathf.Sin(j * 2.1f) * 3f);
                    Obj("HangingStem", w.StaticRoot, DreamMeshes.Lathe(P(0.25f, 0f, 0.18f, -3f, 0.12f, -5f), 8, "Stem", Color.white, Color.white), _isleSea, tp, Quaternion.identity, Vector3.one);
                    var bell = Prim(PrimitiveType.Sphere, "JellyBell", w.DynamicRoot, _veilJelly, tp + Vector3.down * 6f, Quaternion.identity, new Vector3(2.6f, 1.6f, 2.6f), false);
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

        private static void BuildCocoonHeart(DreamWorld w)
        {
            Island(w, "Isle_Cocoon", Cocoon, 24f, 30f, 71, _isleCocoon);
            w.RegionAnchors.Add(Anchor(w, "Cocoon", Cocoon + new Vector3(-14, 0, -10), 45f));
            var cocoon = Obj("GiantCocoon", w.DynamicRoot,
                DreamMeshes.Lathe(P(0.1f, 0f, 2.5f, 0.6f, 4.6f, 3f, 5.4f, 6.5f, 5.0f, 10f, 3.6f, 13f, 1.6f, 15.5f, 0.15f, 16.5f), 44, "Cocoon", new Color(0.7f, 0.6f, 1f), Color.white, 0.06f, 9),
                _pearl, Cocoon + new Vector3(0, 0.5f, 4f), Quaternion.Euler(6f, 0, -4f), Vector3.one, true);
            Spin(w, cocoon.transform, Vector3.up, 2f);
            // asas de borboleta de véu ao redor (Espiral da Borboleta)
            for (int i = 0; i < 6; i++)
            {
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

        private static void BuildBridges(DreamWorld w)
        {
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

        private static void BuildRandomPortals(DreamWorld w)
        {
            // 3 portais que saltam entre âncoras (instáveis). O Anel Lúcido os estabiliza.
            Vector3[][] anchors =
            {
                new[] { Hearth + new Vector3(10f, 0f, -12f), Hearth + new Vector3(-12f, 0f, 10f), Hearth + new Vector3(12f, 0f, 9f) },
                new[] { Hourglass + new Vector3(-14f, 0f, -18f), Hourglass + new Vector3(16f, 0f, -8f), Hourglass + new Vector3(-4f, 0f, 20f) },
                new[] { Sea + new Vector3(18f, 0f, 10f), Sea + new Vector3(-20f, 0f, 4f), Sea + new Vector3(10f, 0f, 20f) },
            };
            for (int i = 0; i < anchors.Length; i++)
            {
                var vis = new GameObject("RandomPortal_" + i).transform; vis.SetParent(w.DynamicRoot, false); vis.position = anchors[i][0];
                var ring = Obj("Ring", vis, DreamMeshes.Torus(1.6f, 0.14f, 40, 10, "PortalRing", Color.white), _gold, new Vector3(0, 2f, 0), Quaternion.identity, Vector3.one);
                Obj("Membrane", vis, DreamMeshes.Disc(1.55f, 40, "PortalDisc"), _veilPortal, new Vector3(0, 2f, 0), Quaternion.identity, Vector3.one);
                Spin(w, ring.transform, Vector3.forward, 25f);
                Particles("PortalMotes_" + i, vis, vis.position + Vector3.up * 2f, _moteViolet, 25f, 1.6f, 0.15f, Vector3.zero, ParticleSystemShapeType.Circle, Vector3.one * 1.5f,
                    Color.white, new Color(0.8f, 0.6f, 1, 0.6f), 80, 0.8f, false);
                var labelGo = new GameObject("Label"); labelGo.transform.SetParent(vis, false); labelGo.transform.localPosition = new Vector3(0, 4.2f, 0);
                var tm = labelGo.AddComponent<TextMesh>(); tm.anchor = TextAnchor.MiddleCenter; tm.characterSize = 0.18f; tm.fontSize = 48; tm.color = new Color(1f, 0.92f, 0.7f);
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (font != null) { tm.font = font; labelGo.GetComponent<MeshRenderer>().sharedMaterial = font.material; }
                labelGo.SetActive(false);
                var tp = vis.gameObject.AddComponent<SurrealTeleporter>();
                tp.Mode = SurrealTeleporter.TriggerMode.OnWalkThrough; tp.Crossing = SurrealTeleporter.CrossingRule.AnyEntry; tp.HalfExtents = new Vector3(1.4f, 1.7f, 0.5f);
                tp.FlashColor = new Color(0.85f, 0.6f, 1f);
                w.Teleporters.Add(tp);
                var rp = new DreamRandomPortal { Teleporter = tp, Visual = vis, Label = tm, HopTimer = 4f + i * 1.7f };
                rp.Anchors.AddRange(anchors[i]);
                w.RandomPortals.Add(rp);
            }
        }

        private static void BuildSkyGiants(DreamWorld w)
        {
            // baleia de névoa nadando no céu (gigante, fora de escala)
            var whale = new GameObject("SkyWhale").transform; whale.SetParent(w.DynamicRoot, false); whale.position = new Vector3(0, 95f, 220f);
            Obj("Body", whale, DreamMeshes.Lathe(P(0.1f, -18f, 4f, -15f, 7.5f, -8f, 8.5f, 0f, 7f, 8f, 3.5f, 15f, 1.2f, 19f, 0.1f, 20f), 32, "WhaleBody", Color.white, Color.white),
                _veilWhale, Vector3.zero, Quaternion.Euler(90, 0, 0), Vector3.one);
            Obj("FinL", whale, DreamMeshes.Disc(6f, 20, "Fin"), _veilWhale, new Vector3(-8f, -2f, 2f), Quaternion.Euler(70, -40, 0), new Vector3(1.6f, 0.6f, 1));
            Obj("FinR", whale, DreamMeshes.Disc(6f, 20, "Fin"), _veilWhale, new Vector3(8f, -2f, 2f), Quaternion.Euler(70, 40, 0), new Vector3(1.6f, 0.6f, 1));
            Obj("Tail", whale, DreamMeshes.Disc(7f, 20, "Tail"), _veilWhale, new Vector3(0, 0, -20f), Quaternion.Euler(90, 0, 0), new Vector3(1.8f, 0.5f, 1));
            Particles("WhaleTrail", whale, whale.position, _moteCyan, 30f, 6f, 0.9f, Vector3.zero, ParticleSystemShapeType.Sphere, Vector3.one * 8f, Color.white, new Color(0.6f, 0.9f, 1f, 0.5f), 200, 1f);
            w.Whale = whale;
            // chave gigante flutuando sobre a Fogueira (ninguém sabe o que ela abre)
            var key = new GameObject("GiantKey").transform; key.SetParent(w.DynamicRoot, false); key.position = Hearth + new Vector3(-6f, 34f, 18f);
            key.rotation = Quaternion.Euler(20, 30, 60);
            Obj("Bow", key, DreamMeshes.Torus(3f, 0.7f, 32, 12, "KeyBow", Color.white), _gold, Vector3.zero, Quaternion.identity, Vector3.one);
            Prim(PrimitiveType.Cylinder, "Shaft", key, _gold, new Vector3(0, -10f, 0), Quaternion.identity, new Vector3(0.9f, 7f, 0.9f), false);
            Prim(PrimitiveType.Cube, "Bit1", key, _gold, new Vector3(1.2f, -15.5f, 0), Quaternion.identity, new Vector3(2.4f, 1f, 0.6f), false);
            Prim(PrimitiveType.Cube, "Bit2", key, _gold, new Vector3(0.9f, -13.8f, 0), Quaternion.identity, new Vector3(1.8f, 0.8f, 0.6f), false);
            Spin(w, key, new Vector3(0.2f, 1f, 0.3f), 5f); Bob(w, key);
            // rochas orbitando (gravidade estranha), cristais gigantes de cabeça pra baixo
            for (int i = 0; i < 26; i++)
            {
                float a = i * 0.7f; float r = 60f + (i % 7) * 25f;
                var p = new Vector3(Mathf.Cos(a) * r, 18f + (i % 5) * 14f, Mathf.Sin(a) * r);
                var rock = Obj("OrbitRock_" + i, w.DynamicRoot, DreamMeshes.FloatingIsland(2f + (i % 4), 3f + (i % 3), 100 + i, 0.3f, 4, 14), i % 3 == 0 ? _isleCocoon : _isle,
                    p, Quaternion.Euler(i * 13f, i * 41f, i * 7f), Vector3.one);
                rock.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Spin(w, rock.transform, new Vector3(0.3f, 1f, 0.1f), 6f + i % 5); Bob(w, rock.transform);
            }
            for (int i = 0; i < 8; i++)
            {
                float a = i * 0.8f + 0.4f;
                var p = new Vector3(Mathf.Cos(a) * 230f, 60f + i * 6f, Mathf.Sin(a) * 230f);
                Obj("SkyCrystal_" + i, w.DynamicRoot, DreamMeshes.Crystal(26f, 6f, 6, 200 + i, "SkyCrystal", Color.white), i % 2 == 0 ? _veilCyan : _veilPortal,
                    p, Quaternion.Euler(180f + i * 9f, i * 30f, 0), Vector3.one);
            }
        }

        private static void BuildFissures(DreamWorld w)
        {
            // fissuras violetas verticais no ar (aviso do pesadelo com 6 cristais)
            for (int i = 0; i < 7; i++)
            {
                float a = i * 0.9f + 0.2f;
                var p = new Vector3(Mathf.Cos(a) * (80f + i * 18f), 10f + i * 4f, Mathf.Sin(a) * (80f + i * 18f));
                var shard = Obj("AirFissure_" + i, w.DynamicRoot, DreamMeshes.Crystal(18f, 0.8f, 4, 300 + i, "Fissure", Color.white), _veilFissure, p, Quaternion.Euler(i * 17f, i * 50f, 8f), new Vector3(0.35f, 1f, 0.35f));
                w.FissureObjects.Add(shard);
                var ps = Particles("FissureSparks_" + i, w.DynamicRoot, p + Vector3.up * 8f, _moteViolet, 22f, 2.4f, 0.22f, new Vector3(0, -1.5f, 0), ParticleSystemShapeType.Box, new Vector3(1.5f, 16f, 1.5f),
                    Color.white, new Color(0.7f, 0.4f, 1f, 0.6f), 90, 0.6f);
                w.FissureObjects.Add(ps.gameObject);
            }
        }

        private static void BuildAmbientParticles(DreamWorld w)
        {
            // vaga-lumes de sonho por todo o mapa (simulação em mundo, emissores nas regiões)
            Vector3[] centers = { Hearth, Hourglass, Library, Doors, Sea, Cocoon };
            for (int i = 0; i < centers.Length; i++)
                Particles("Fireflies_" + i, w.DynamicRoot, centers[i] + Vector3.up * 4f, i % 2 == 0 ? _moteGold : _moteCyan, 14f, 7f, 0.18f, new Vector3(0, 0.15f, 0),
                    ParticleSystemShapeType.Box, new Vector3(50, 8, 50), Color.white, new Color(1, 1, 1, 0.5f), 120, 0.9f);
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
