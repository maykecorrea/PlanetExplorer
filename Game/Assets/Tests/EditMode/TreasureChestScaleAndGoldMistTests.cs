using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// fix/chest-scale-goldmist: baú fechado com o MESMO tamanho no mundo do aberto (sem pulo na troca),
    /// colisor/ponto de interação no tamanho novo e névoa dourada do baú aberto.
    /// </summary>
    public sealed class TreasureChestScaleAndGoldMistTests
    {
        private const float PosTol = 0.05f;

        private static Bounds WorldBounds(Transform t)
        {
            Assert.IsTrue(TreasureChestModelFit.TryGetMeshBoundsIn(t, null, out var b), $"sem malha em {t.name}");
            return b;
        }

        private static void AssertSameBase(Bounds closed, Bounds open)
        {
            float tol = TreasureChestModelFit.BaseFootprintTolerance;
            Assert.LessOrEqual(Mathf.Abs(closed.size.x - open.size.x) / closed.size.x, tol,
                $"largura da base: fechado {closed.size.x:F3} × aberto {open.size.x:F3}");
            Assert.LessOrEqual(Mathf.Abs(closed.size.z - open.size.z) / closed.size.z, tol,
                $"profundidade da base: fechado {closed.size.z:F3} × aberto {open.size.z:F3}");
            Assert.AreEqual(closed.min.y, open.min.y, 0.03f, "chão do baú (min Y) tem que ser o mesmo");
            Assert.AreEqual(closed.center.x, open.center.x, PosTol, "centro X da base");
            Assert.AreEqual(closed.center.z, open.center.z, PosTol, "centro Z da base");
        }

        [Test]
        public void CommonChest_ClosedAndOpen_HaveSameBaseBoundsAndWorldScale()
        {
            Assert.AreEqual(0.74f, TreasureChestModelFit.CommonWorldScale, 1e-4f, "escala-mundo do baú comum");
            Assert.AreEqual(0.95f, TreasureChestModelFit.SuperWorldScale, 1e-4f, "escala-mundo do Super Baú");
            Assert.AreEqual(1.207f, TreasureChestModelFit.CommonClosedHeightMeters, 1e-4f, "altura do baú comum fechado (1,631 × 0,74)");

            var closedPrefab = TreasureChestWorldController.LoadCustomChestPrefab();
            var openPrefab = TreasureChestWorldController.LoadOpenChestPrefab();
            Assert.IsNotNull(closedPrefab, "modelo do baú fechado");
            Assert.IsNotNull(openPrefab, "modelo do baú aberto");

            var root = new GameObject("ChestScaleRoot");
            try
            {
                root.transform.SetPositionAndRotation(new Vector3(3f, 0.45f, -2f), Quaternion.Euler(0f, 55f, 0f));
                var closed = Object.Instantiate(closedPrefab, root.transform);
                closed.transform.localPosition = Vector3.zero;
                closed.transform.localRotation = Quaternion.identity;
                TreasureChestModelFit.ApplyUniformWorldScale(closed.transform, TreasureChestModelFit.CommonWorldScale);
                var open = TreasureChestWorldController.AttachOpenChestModel(root.transform, closed.transform);
                Assert.IsNotNull(open);

                Assert.AreEqual(closed.transform.lossyScale.x, open.lossyScale.x, 1e-4f);
                Assert.AreEqual(TreasureChestModelFit.CommonWorldScale, open.lossyScale.x, 1e-4f, "aberto mantém o tamanho que já tinha");
                Assert.Less(Vector3.Distance(closed.transform.position, open.position), 1e-4f, "sem pulo de posição");
                Assert.Less(Quaternion.Angle(closed.transform.rotation, open.rotation), 0.01f, "sem pulo de rotação");

                var cb = WorldBounds(closed.transform);
                var ob = WorldBounds(open);
                AssertSameBase(cb, ob);
                Assert.AreEqual(TreasureChestModelFit.CommonClosedHeightMeters, cb.size.y, 0.06f, "altura do fechado no mundo");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void SceneSocket_AdoptsLooseClosedChest_AtOpenScale_AndFitsCollider()
        {
            var closedPrefab = TreasureChestWorldController.LoadCustomChestPrefab();
            Assert.IsNotNull(closedPrefab);
            var dressing = new GameObject("04_Arenas_Test");
            var socketsRoot = new GameObject("06_Sockets_Test");
            try
            {
                var pos = new Vector3(164.8f, 0.45f, 49.6f);
                var closed = Object.Instantiate(closedPrefab, dressing.transform);
                closed.name = "treasure_chest_anu";
                closed.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, 90f, 0f));
                closed.transform.localScale = Vector3.one * 0.67470497f; // escala antiga das cenas (1,1 m)

                var socket = new GameObject("Socket_Chest_T");
                socket.transform.SetParent(socketsRoot.transform, false);
                socket.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, 90f, 0f));
                var col = socket.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 0.6f, 0f);
                col.size = new Vector3(1.6f, 1.3f, 1.4f);
                var inter = socket.AddComponent<TreasureChestInteractable3D>();
                inter.Configure("Socket_Chest_T", TreasureChestKind.Common, "Baú", socket.transform, null, null, null);

                TreasureChestWorldController.TryAttachOpenModel(inter);

                Assert.AreSame(closed.transform, inter.ClosedModelRoot, "socket adota o fechado da cena");
                Assert.AreEqual(socket.transform, closed.transform.parent);
                Assert.IsNotNull(inter.OpenModelRoot);
                Assert.AreEqual(TreasureChestModelFit.CommonWorldScale, closed.transform.lossyScale.x, 1e-3f, "fechado = tamanho do aberto");
                Assert.AreEqual(closed.transform.lossyScale.x, inter.OpenModelRoot.lossyScale.x, 1e-4f);
                Assert.Less(Vector3.Distance(closed.transform.position, inter.OpenModelRoot.position), 1e-3f);
                Assert.Less(Quaternion.Angle(closed.transform.rotation, inter.OpenModelRoot.rotation), 0.01f);
                AssertSameBase(WorldBounds(closed.transform), WorldBounds(inter.OpenModelRoot));

                // Colisor (clique + bloqueio) no tamanho novo.
                Assert.IsTrue(TreasureChestModelFit.TryGetMeshBoundsIn(closed.transform, socket.transform, out var lb));
                Assert.GreaterOrEqual(col.size.x, lb.size.x * 0.98f);
                Assert.GreaterOrEqual(col.size.y, lb.size.y * 0.98f);
                Assert.GreaterOrEqual(col.size.z, lb.size.z * 0.98f);
                Assert.LessOrEqual(col.size.x, lb.size.x + 0.25f, "colisor sob medida, nada extra grande");
                Assert.AreEqual(lb.center.y, col.center.y, 0.1f);

                // Troca: some o fechado, aparece o aberto, sem mexer na escala do pivô, com névoa ligada.
                Vector3 rest = socket.transform.localScale;
                inter.SetOpenedVisual(true);
                Assert.IsFalse(closed.activeSelf, "fechado da cena some (antes ficavam 2 baús)");
                Assert.IsTrue(inter.OpenModelRoot.gameObject.activeSelf);
                Assert.AreEqual(rest, socket.transform.localScale);
                Assert.IsNotNull(inter.GoldMist, "baú aberto solta a névoa dourada");
                Assert.IsTrue(inter.GoldMist.IsOpenLoopActive);
                Assert.IsTrue(inter.GoldMist.InnerLight.enabled);

                inter.SetOpenedVisual(false);
                Assert.IsTrue(closed.activeSelf);
                Assert.IsFalse(inter.GoldMist.IsOpenLoopActive, "fechado não solta névoa");
            }
            finally
            {
                Object.DestroyImmediate(dressing);
                Object.DestroyImmediate(socketsRoot);
            }
        }

        private static Bounds BoundsOf(params Transform[] parts)
        {
            bool any = false; Bounds acc = default;
            foreach (var t in parts)
            {
                if (t == null) continue;
                Assert.IsTrue(TreasureChestModelFit.TryGetMeshBoundsIn(t, null, out var b), t.name);
                if (!any) { acc = b; any = true; } else acc.Encapsulate(b);
            }
            Assert.IsTrue(any);
            return acc;
        }

        [Test]
        public void HingedChest_IsTheClosedChest_SameLookSameBounds_AndLidOpens105()
        {
            var closedPrefab = TreasureChestWorldController.LoadCustomChestPrefab();
            var hingedPrefab = TreasureChestWorldController.LoadHingedChestPrefab();
            Assert.IsNotNull(hingedPrefab, "FBX articulado (fechado com tampa na dobradiça) deve existir");
            var root = new GameObject("HingeRoot");
            try
            {
                root.transform.SetPositionAndRotation(new Vector3(-4f, 0.45f, 7f), Quaternion.Euler(0f, 130f, 0f));
                var closed = Object.Instantiate(closedPrefab, root.transform);
                closed.transform.localPosition = Vector3.zero;
                closed.transform.localRotation = Quaternion.identity;
                TreasureChestModelFit.ApplyUniformWorldScale(closed.transform, TreasureChestModelFit.CommonWorldScale);
                var closedMat = closed.GetComponentInChildren<Renderer>().sharedMaterial;

                var open = TreasureChestWorldController.AttachOpenChestModel(root.transform, closed.transform);
                Assert.IsNotNull(open);
                open.gameObject.SetActive(true);
                var hinge = open.GetComponent<ChestLidHinge>();
                Assert.IsNotNull(hinge, "aberto = baú articulado com dobradiça");
                var baseT = ChestLidHinge.FindDeep(open, ChestLidHinge.BaseName);
                var lid = hinge.Lid;
                Assert.IsNotNull(baseT); Assert.IsNotNull(lid);

                // Mesmo visual: base e tampa com o material do fechado; interior escuro, forro e pilha com materiais próprios.
                foreach (var r in open.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.StartsWith(ChestLidHinge.LootNamePrefix)) Assert.AreNotSame(closedMat, r.sharedMaterial);
                    else if (r.name == ChestLidHinge.LinerName) continue;
                    else if (r.name == ChestLidHinge.InteriorName) Assert.AreNotSame(closedMat, r.sharedMaterial, r.name + " usa material escuro próprio");
                    else Assert.AreSame(closedMat, r.sharedMaterial, r.name + " tem que usar o material do fechado");
                }

                // Lado de dentro da tampa: forro próprio, filho da tampa, escuro, com runa emissiva.
                var linerT = ChestLidHinge.FindDeep(open, ChestLidHinge.LinerName);
                Assert.IsNotNull(linerT, "forro interno da tampa");
                Assert.AreSame(hinge.Lid, linerT.parent, "forro gira junto com a tampa");
                var linerMat = linerT.GetComponent<Renderer>().sharedMaterial;
                Assert.AreSame(TreasureChestWorldController.LoadLidLinerMaterial(), linerMat);
                Assert.IsNotNull(linerMat.GetTexture("_BaseMap"));
                Assert.IsNotNull(linerMat.GetTexture("_EmissionMap"));
                Assert.IsTrue(linerMat.IsKeywordEnabled("_EMISSION"), "runa teal com emissive");
                Assert.IsTrue(TreasureChestModelFit.TryGetMeshBoundsIn(linerT, hinge.Lid, out var lb));
                Assert.IsTrue(TreasureChestModelFit.TryGetMeshBoundsIn(hinge.Lid, hinge.Lid, out var lidB));
                Assert.Greater(lb.size.x, lidB.size.x * 0.9f, "forro cobre a largura da tampa");

                // Tampa a 0°: base + tampa == fechado (troca invisível).
                hinge.SetOpenInstant(false);
                var cb = WorldBounds(closed.transform);
                var hb = BoundsOf(baseT, lid);
                Assert.AreEqual(cb.size.x, hb.size.x, 0.02f);
                Assert.AreEqual(cb.size.y, hb.size.y, 0.02f);
                Assert.AreEqual(cb.size.z, hb.size.z, 0.02f);
                Assert.Less(Vector3.Distance(cb.center, hb.center), 0.02f, "articulado fechado = fechado");

                // Abre 105°: tampa sobe e vai para trás; a base não mexe.
                var baseBefore = WorldBounds(baseT);
                var lidClosed = WorldBounds(lid);
                hinge.SetOpenInstant(true);
                Assert.AreEqual(ChestLidHinge.OpenAngleDegrees, hinge.CurrentAngle, 1e-3f);
                var lidOpen = WorldBounds(lid);
                Assert.Greater(lidOpen.max.y, lidClosed.max.y + 0.4f, "tampa levantou");
                Assert.Less(Vector3.Distance(baseBefore.center, WorldBounds(baseT).center), 1e-4f);
                AssertSameBase(cb, WorldBounds(baseT));

                // Animação 0 → 105° em 0,6 s, ease-out (rápida no começo, assenta no fim).
                Assert.AreEqual(0f, ChestLidHinge.EvaluateAngle(0f), 1e-4f);
                Assert.AreEqual(105f, ChestLidHinge.EvaluateAngle(0.6f), 1e-3f);
                Assert.Greater(ChestLidHinge.EvaluateAngle(0.3f), 105f * 0.5f + 20f, "ease-out");
                float prev = -1f;
                for (float t = 0f; t <= 0.6f; t += 0.05f)
                {
                    float a = ChestLidHinge.EvaluateAngle(t);
                    Assert.GreaterOrEqual(a, prev); prev = a;
                }
                hinge.PlayOpen();
                Assert.IsTrue(hinge.IsAnimating);
                for (int i = 0; i < 30; i++) hinge.Step(1f / 30f);
                Assert.IsFalse(hinge.IsAnimating);
                Assert.AreEqual(105f, hinge.CurrentAngle, 1e-3f);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void KharDunScenes_PlaceClosedChestAtCommonWorldScale()
        {
            // As cenas usam a cópia KharDun do FBX fechado (mesma malha da cópia Props).
            var guids = new System.Collections.Generic.List<string>();
            foreach (var folder in new[] { "Props", "KharDun" })
            {
                string metaPath = Path.Combine(Application.dataPath, "Resources", "Models", folder, "treasure_chest_anu.fbx.meta");
                if (!File.Exists(metaPath)) continue;
                guids.Add(Regex.Match(File.ReadAllText(metaPath), @"guid: ([0-9a-f]{32})").Groups[1].Value);
            }
            Assert.IsNotEmpty(guids);
            int foundInstances = 0;
            int foundScale = 0;
            int foundRotation = 0;
            bool foundSouthChest = false;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var scene in new[] { "Scene_KharDun_CenarioA.unity", "Scene_KharDun_CenarioC.unity" })
            {
                string text = File.ReadAllText(Path.Combine(Application.dataPath, "Scenes", scene));
                var docs = Regex.Split(text, @"^--- !u!", RegexOptions.Multiline);
                bool hasSouthSocket = false;
                Vector3 southSocketPos = Vector3.zero;
                if (scene == "Scene_KharDun_CenarioC.unity")
                    hasSouthSocket = TryFindGameObjectLocalPosition(docs, "Socket_Chest_C_South", out southSocketPos);

                foreach (var d in docs)
                {
                    if (!d.StartsWith("1001 ") || !guids.Exists(g => d.Contains("m_SourcePrefab: {fileID: 100100000, guid: " + g))) continue;
                    foundInstances++;

                    int instScaleCount = 0;
                    foreach (Match m in Regex.Matches(d, @"propertyPath: m_LocalScale\.[xyz]\s+value: ([-0-9.eE]+)"))
                    {
                        float v = float.Parse(m.Groups[1].Value, inv);
                        Assert.AreEqual(0.74f, v, 1e-3f, $"{scene}: baú fechado fora da escala-mundo 0.74");
                        Assert.AreEqual(TreasureChestModelFit.CommonWorldScale, v, 1e-3f, $"{scene}: baú fechado fora da escala do aberto");
                        instScaleCount++;
                        foundScale++;
                    }
                    Assert.AreEqual(3, instScaleCount, $"{scene}: esperado m_LocalScale.x/y/z no prefab de baú");

                    int instRotCount = 0;
                    foreach (Match m in Regex.Matches(d, @"propertyPath: m_LocalRotation\.([xyzw])\s+value: ([-0-9.eE]+)"))
                    {
                        string axis = m.Groups[1].Value;
                        float v = float.Parse(m.Groups[2].Value, inv);
                        float want = axis == "w" ? 1f : 0f;
                        Assert.AreEqual(want, v, 1e-4f, $"{scene}: m_LocalRotation.{axis} deve corresponder a yaw 0 (w=1, y=0)");
                        instRotCount++;
                        foundRotation++;
                    }
                    Assert.AreEqual(4, instRotCount, $"{scene}: esperado m_LocalRotation.x/y/z/w no prefab de baú");

                    if (hasSouthSocket
                        && TryReadOverrideVector3(d, "m_LocalPosition", out var pos)
                        && Mathf.Abs(pos.x - southSocketPos.x) <= 0.5f
                        && Mathf.Abs(pos.z - southSocketPos.z) <= 0.5f)
                    {
                        foundSouthChest = true;
                        Assert.AreEqual(0.454f, pos.y, 0.02f, "Socket_Chest_C_South: baú deve ficar apoiado no piso (~0.454), não flutuando em 0.904");
                        Assert.AreEqual(southSocketPos.y, pos.y, 0.05f, "Socket_Chest_C_South: altura do baú deve bater com o socket");
                    }
                }
                if (scene == "Scene_KharDun_CenarioC.unity")
                    Assert.IsTrue(hasSouthSocket, "Scene_KharDun_CenarioC.unity deve conter Socket_Chest_C_South");
            }
            Assert.GreaterOrEqual(foundInstances, 4, "esperava os 4 baús fechados das cenas A e C");
            Assert.GreaterOrEqual(foundScale, 12, "esperava escala x/y/z dos 4 baús fechados das cenas A e C");
            Assert.GreaterOrEqual(foundRotation, 16, "esperava rotação x/y/z/w dos 4 baús fechados das cenas A e C");
            Assert.IsTrue(foundSouthChest, "esperava encontrar a instância de treasure_chest_anu de Socket_Chest_C_South");
        }

        private static bool TryReadOverrideVector3(string doc, string propertyPrefix, out Vector3 value)
        {
            value = Vector3.zero;
            int found = 0;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            foreach (Match m in Regex.Matches(doc, $@"propertyPath: {Regex.Escape(propertyPrefix)}\.([xyz])\s+value: ([-0-9.eE]+)"))
            {
                float v = float.Parse(m.Groups[2].Value, inv);
                string axis = m.Groups[1].Value;
                if (axis == "x") { value.x = v; found |= 1; }
                else if (axis == "y") { value.y = v; found |= 2; }
                else if (axis == "z") { value.z = v; found |= 4; }
            }
            return found == 7;
        }

        private static bool TryFindGameObjectLocalPosition(string[] docs, string gameObjectName, out Vector3 value)
        {
            value = Vector3.zero;
            var componentIds = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < docs.Length; i++)
            {
                string d = docs[i];
                if (!d.StartsWith("1 ")) continue;
                if (!Regex.IsMatch(d, $@"^\s*m_Name:\s*{Regex.Escape(gameObjectName)}\s*$", RegexOptions.Multiline)) continue;
                foreach (Match cm in Regex.Matches(d, @"component:\s*\{fileID:\s*(\d+)\}"))
                    componentIds.Add(cm.Groups[1].Value);
                if (componentIds.Count > 0) break;
            }
            if (componentIds.Count == 0) return false;

            var inv = System.Globalization.CultureInfo.InvariantCulture;
            for (int i = 0; i < docs.Length; i++)
            {
                string d = docs[i];
                var hm = Regex.Match(d, @"\A4 &(\d+)\r?\n");
                if (!hm.Success) continue;
                string id = hm.Groups[1].Value;
                if (!componentIds.Contains(id)) continue;
                var pm = Regex.Match(d, @"m_LocalPosition:\s*\{x:\s*([-0-9.eE]+),\s*y:\s*([-0-9.eE]+),\s*z:\s*([-0-9.eE]+)\}");
                if (!pm.Success) return false;
                value = new Vector3(
                    float.Parse(pm.Groups[1].Value, inv),
                    float.Parse(pm.Groups[2].Value, inv),
                    float.Parse(pm.Groups[3].Value, inv));
                return true;
            }
            return false;
        }

        [Test]
        public void GoldMist_IsSoftWarmGold_LightAndBudgeted()
        {
            var go = new GameObject("MistHost");
            try
            {
                var vfx = ChestGoldMistVfx.Ensure(go.transform, new Vector3(0f, 0.95f, 0f), new Vector2(1.6f, 1.1f));
                Assert.IsNotNull(vfx);
                Assert.AreSame(vfx, ChestGoldMistVfx.Ensure(go.transform, new Vector3(0f, 0.95f, 0f), new Vector2(1.6f, 1.1f)), "não duplica");
                var anchor = vfx.GetComponent<VfxGroundAnchor>();
                Assert.IsNotNull(anchor, "root da névoa ancorado no chão");
                Assert.AreSame(go.transform, anchor.Target);
                Assert.IsFalse(anchor.AlignToTerrain, "névoa sobe na vertical do mundo");
                // baú inclinado/balançando: a névoa não herda pitch/roll
                go.transform.rotation = Quaternion.Euler(14f, 30f, -18f);
                anchor.Snap();
                Assert.Less(Vector3.Angle(vfx.transform.up, Vector3.up), 0.5f, "névoa não herda a inclinação do baú");

                foreach (var ps in new[] { vfx.MistLoop, vfx.SparkLoop, vfx.MistBurst, vfx.SparkBurst })
                {
                    Assert.IsNotNull(ps);
                    Assert.AreEqual(ParticleSystemSimulationSpace.World, ps.main.simulationSpace, "névoa sobe no mundo");
                    var r = ps.GetComponent<ParticleSystemRenderer>();
                    Assert.IsNotNull(r.sharedMaterial);
                    Assert.AreEqual(ChestGoldMistVfx.ShaderName, r.sharedMaterial.shader.name, "shader procedural (sem textura gerada)");
                    Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode);
                }
                Assert.IsTrue(vfx.MistLoop.main.loop);
                Assert.IsFalse(vfx.MistBurst.main.loop);
                Assert.LessOrEqual(vfx.MistLoop.main.maxParticles + vfx.SparkLoop.main.maxParticles, 64, "leve na performance");
                Assert.Greater(vfx.MistLoop.velocityOverLifetime.y.constantMin, 0f, "sobe devagar");
                Assert.Less(vfx.MistLoop.velocityOverLifetime.y.constantMax, 0.8f, "sobe devagar");

                Color tint = ChestGoldMistVfx.GetMistMaterial().GetColor("_Tint");
                Assert.Greater(tint.r, tint.g);
                Assert.Greater(tint.g, tint.b, "ouro quente");
                Assert.Greater(ChestGoldMistVfx.SparkIntensity, 1f, "fagulha em HDR (bloom)");

                Assert.AreEqual(LightShadows.None, vfx.InnerLight.shadows);
                Assert.Greater(vfx.InnerLight.color.r, vfx.InnerLight.color.b);
                Assert.IsFalse(vfx.InnerLight.enabled, "nasce desligada (baú fechado)");

                vfx.PlayOpenBurst();
                Assert.IsTrue(vfx.IsOpenLoopActive);
                Assert.IsTrue(vfx.InnerLight.enabled);
                Assert.AreEqual(ChestGoldMistVfx.LightFlashIntensity, ChestGoldMistVfx.EvaluateLightIntensity(0f, 0f, 0f), 1e-3f);
                for (float t = 0f; t < 20f; t += 0.37f)
                {
                    float li = ChestGoldMistVfx.EvaluateLightIntensity(t, -1f, 0.4f);
                    Assert.GreaterOrEqual(li, ChestGoldMistVfx.LightBaseIntensity - ChestGoldMistVfx.LightPulseAmplitude - 1e-3f);
                    Assert.LessOrEqual(li, ChestGoldMistVfx.LightBaseIntensity + ChestGoldMistVfx.LightPulseAmplitude + 1e-3f, "pulso leve");
                }

                vfx.SetOpened(false);
                Assert.IsFalse(vfx.IsOpenLoopActive);
                Assert.IsFalse(vfx.InnerLight.enabled);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void OpenSwap_HasNoScalePop_AndPlaysGoldMistBurst_ForEveryChestKind()
        {
            foreach (var kind in new[] { TreasureChestKind.Common, TreasureChestKind.Super })
            {
                var go = new GameObject("Chest_" + kind);
                try
                {
                    var pivot = new GameObject("ChestVisualPivot").transform;
                    pivot.SetParent(go.transform, false);
                    var closed = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                    closed.name = "CommonChestMesh";
                    closed.SetParent(pivot, false);
                    Transform open = null;
                    if (kind == TreasureChestKind.Common)
                    {
                        open = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                        open.name = "CommonChestMeshOpen";
                        TreasureChestModelFit.MatchPose(open, closed);
                    }
                    var inter = go.AddComponent<TreasureChestInteractable3D>();
                    inter.Configure("chest_" + kind, kind, "Baú", pivot, null, null, null);
                    inter.BindModelRoots(closed, open);
                    Vector3 rest = pivot.localScale;

                    inter.IsOpened = true;
                    inter.ApplyOpenedModelSwap(true, playImpactFx: true);
                    Assert.AreEqual(rest, pivot.localScale, "sem pulo de escala na troca");
                    Assert.IsNotNull(inter.GoldMist, $"{kind}: névoa no baú aberto");
                    Assert.IsTrue(inter.GoldMist.IsOpenLoopActive);
                    Assert.IsTrue(inter.GoldMist.InnerLight.enabled);
                }
                finally { Object.DestroyImmediate(go); }
            }
        }
    }
}
