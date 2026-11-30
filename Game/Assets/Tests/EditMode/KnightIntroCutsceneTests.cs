using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// 1º encontro com Valerius Korr (cavaleiro da espada de lava, 29/11): vídeo em tela cheia 1× por save →
    /// ele já em pé ao lado do herói com a espada → falas. Antes: ajoelhado no monte de pedras com a espada nas mãos.
    /// </summary>
    public class KnightIntroCutsceneTests
    {
        private static Chapter01TrilogyProgressState Fresh() => new Chapter01TrilogyProgressState();

        [Test]
        public void Sequencia_VideoDepoisEmPeDepoisDialogo_NessaOrdem()
        {
            var prog = Fresh();
            var seq = new KnightIntroSequence();
            seq.SyncFromProgress(prog);
            Assert.AreEqual(KnightIntroStage.Kneeling, seq.Stage);
            Assert.IsTrue(KnightIntroSequence.MentorShouldKneel(prog), "antes do vídeo ele fica ajoelhado");

            Assert.IsTrue(seq.TryBeginVideo(prog, withinTrigger: true, interactPressed: false, somethingPlaying: false));
            Assert.IsFalse(seq.NotifyRevealFinished(), "não pula do vídeo direto para as falas");
            Assert.IsTrue(seq.NotifyVideoFinished(prog, StoryCutsceneOutcome.Played));
            Assert.IsFalse(seq.NotifyDialogueFinished(prog), "falas só depois de ele estar em pé ao lado do herói");
            Assert.IsTrue(seq.NotifyRevealFinished());
            Assert.IsTrue(seq.NotifyDialogueFinished(prog));

            CollectionAssert.AreEqual(new[]
            {
                KnightIntroStage.Video, KnightIntroStage.StandingReveal, KnightIntroStage.Dialogue, KnightIntroStage.Done
            }, seq.History);
            Assert.IsTrue(prog.HasWatchedCutscene(MeditatingMentorCutsceneRules.ValeriusIntroCutsceneId));
            Assert.IsTrue(prog.HasWatchedCutscene(ValeriusEncounterDialogue.DialogueSeenId));
        }

        [Test]
        public void Gatilho_RodaUmaVezSo_MesmoVoltandoAoRaio()
        {
            var prog = Fresh();
            var seq = new KnightIntroSequence();
            seq.SyncFromProgress(prog);
            Assert.IsTrue(seq.TryBeginVideo(prog, true, false, false));
            Assert.IsFalse(seq.TryBeginVideo(prog, true, false, false), "vídeo já tocando");
            seq.NotifyVideoFinished(prog, StoryCutsceneOutcome.Skipped); // pular também conta como visto
            seq.NotifyRevealFinished();
            seq.NotifyDialogueFinished(prog);

            // nova sessão (mesmo save): nada dispara de novo, nem por proximidade nem por F
            var again = new KnightIntroSequence();
            again.SyncFromProgress(prog);
            Assert.AreEqual(KnightIntroStage.Done, again.Stage);
            Assert.IsFalse(again.TryBeginVideo(prog, true, false, false));
            Assert.IsFalse(again.TryBeginVideo(prog, false, true, false));
            Assert.IsFalse(KnightIntroSequence.MentorShouldKneel(prog), "depois do vídeo ele não volta a ajoelhar");
        }

        [Test]
        public void EstadoPersistido_SobreviveAoSave_ERetomaEmPe()
        {
            var prog = Fresh();
            var seq = new KnightIntroSequence();
            seq.SyncFromProgress(prog);
            seq.TryBeginVideo(prog, true, false, false);
            seq.NotifyVideoFinished(prog, StoryCutsceneOutcome.Played);
            // saiu do jogo no meio (antes das falas): o JSON do save guarda o vídeo como visto
            var loaded = JsonUtility.FromJson<Chapter01TrilogyProgressState>(JsonUtility.ToJson(prog));
            Assert.IsTrue(loaded.HasWatchedCutscene(MeditatingMentorCutsceneRules.ValeriusIntroCutsceneId));
            Assert.AreEqual(KnightIntroStage.StandingReveal, KnightIntroSequence.StageFromProgress(loaded),
                "retoma direto em pé ao lado do herói (sem repetir o vídeo) e as falas");
            Assert.IsFalse(KnightIntroSequence.MentorShouldKneel(loaded));

            loaded.RecruitValeriusKorrAtEastGate();
            Assert.AreEqual(KnightIntroStage.Done, KnightIntroSequence.StageFromProgress(loaded));
        }

        [Test]
        public void VideoAusenteOuComErro_NaoGravaFlag_MasACenaSegueParaEmPe()
        {
            foreach (var outcome in new[] { StoryCutsceneOutcome.MissingFile, StoryCutsceneOutcome.PlaybackError })
            {
                var prog = Fresh();
                var seq = new KnightIntroSequence();
                seq.SyncFromProgress(prog);
                seq.TryBeginVideo(prog, true, false, false);
                Assert.IsTrue(seq.NotifyVideoFinished(prog, outcome));
                Assert.AreEqual(KnightIntroStage.StandingReveal, seq.Stage);
                Assert.IsFalse(prog.HasWatchedCutscene(MeditatingMentorCutsceneRules.ValeriusIntroCutsceneId));
            }
        }

        [Test]
        public void VideoEstaNoStreamingAssets_ComCaminhoDoJogo()
        {
            string full = Path.Combine(Application.streamingAssetsPath, MeditatingMentorCutsceneRules.ValeriusIntroVideoRelativePath);
            Assert.IsTrue(File.Exists(full), "valerius_korr_intro.mp4 tem de estar em StreamingAssets/Cutscenes (entra no build)");
            Assert.Greater(new FileInfo(full).Length, 1_000_000);
            using (var fs = File.OpenRead(full))
            {
                var head = new byte[12];
                fs.Read(head, 0, 12);
                Assert.AreEqual("ftyp", System.Text.Encoding.ASCII.GetString(head, 4, 4), "MP4 (ISO BMFF) válido");
            }
        }

        [Test]
        public void LavaBlade_MantemOuroECouro_PulsoNuncaApaga()
        {
            Assert.IsTrue(LavaBladeLook.KeepsOriginal("Electrum"));
            Assert.IsTrue(LavaBladeLook.KeepsOriginal("Carbon leather"));
            Assert.IsFalse(LavaBladeLook.KeepsOriginal("Midnight titanium"));
            var go = new GameObject("_lava_probe");
            try
            {
                var look = go.AddComponent<LavaBladeLook>();
                for (float t = 0f; t < 12f; t += 0.13f) Assert.That(look.PulseAt(t), Is.InRange(0.7f, 1.3f));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void CenaA_AjoelhadoComEspada_DepoisDoVideoEmPeAoLadoDoHeroi_ComEspadaNaMao()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Scene_KharDun_CenarioA.unity", OpenSceneMode.Single);
            try
            {
                var ctrl = Object.FindFirstObjectByType<KharDunSceneRuntimeController>();
                Assert.IsNotNull(ctrl);
                var session = new GameSession();
                session.Journey.HeroCreated = true;
                session.Journey.HeroName = "Kael";
                ctrl.InitializeRuntime(session, createHudAndModals: false);

                var hill = ctrl.MeditationHill;
                Assert.IsNotNull(hill?.Mentor, "NPC do Valerius ausente");
                // trava de interagível: o NPC tem visual renderizável perto do socket do prompt
                bool visual = false;
                foreach (var r in hill.Mentor.GetComponentsInChildren<Renderer>())
                    if (r.enabled && r.gameObject.activeInHierarchy && r.sharedMaterial != null) visual = true;
                Assert.IsTrue(visual, "Valerius sem visual 3D");
                var socket = GameObject.Find(ValeriusMeditationHill.SocketName);
                if (socket != null)
                {
                    Vector2 a = new Vector2(socket.transform.position.x, socket.transform.position.z);
                    Vector2 b = new Vector2(hill.Mentor.position.x, hill.Mentor.position.z);
                    Assert.Less(Vector2.Distance(a, b), 1.5f, "o prompt do socket tem de ficar em cima do Valerius");
                }

                // pose de chegada: ajoelhado, espada de lava nas mãos, sobre o monte de pedras
                var kneel = hill.Mentor.GetComponent<KneelingBladePoseDriver>();
                Assert.IsNotNull(kneel);
                Assert.IsTrue(kneel.IsReady, "pose de joelhos não aplicada");
                Assert.IsNotNull(kneel.Blade, "espada nas mãos ausente");
                Assert.IsNotNull(kneel.Blade.GetComponent<LavaBladeLook>());
                Assert.IsNotNull(GameObject.Find(ValeriusMeditationHill.StoneHeapName), "monte de pedras ausente");
                var anim = kneel.TargetAnimator;
                var head = anim.GetBoneTransform(HumanBodyBones.Head);
                var lKnee = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                var rKnee = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                var lFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
                Physics.SyncTransforms();
                // genuflexão: joelho direito NA pedra, joelho esquerdo erguido (pé da frente plantado) — não agachado
                Assert.Less(Mathf.Abs(rKnee.position.y - hill.KneelStoneY), 0.12f, "joelho de apoio na pedra");
                Assert.Greater(lKnee.position.y - rKnee.position.y, 0.2f, "o outro joelho erguido (um joelho no chão)");
                var heapRoot = GameObject.Find(ValeriusMeditationHill.StoneHeapName);
                Assert.IsNotNull(heapRoot, "afloramento ausente");
                var slab = heapRoot.transform.Find(VolcanicOutcrop.SlabName)?.GetComponent<MeshCollider>();
                Assert.IsNotNull(slab, "laje do afloramento com colisor");
                // nada flutua: a malha da laje está logo abaixo do joelho de apoio e do pé da frente
                float SlabY(Vector3 p)
                {
                    foreach (var h in Physics.RaycastAll(p + Vector3.up * 2f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
                        if (h.collider == slab) return h.point.y;
                    return float.NaN;
                }
                float underKnee = SlabY(rKnee.position), underFoot = SlabY(lFoot.position);
                Assert.IsFalse(float.IsNaN(underKnee), "pedra sob o joelho de apoio");
                Assert.IsFalse(float.IsNaN(underFoot), "pedra sob o pé da frente");
                Assert.That(rKnee.position.y - underKnee, Is.InRange(0.0f, 0.12f), "joelho encostado na pedra (sem flutuar)");
                Assert.That(lFoot.position.y - underFoot, Is.InRange(0.0f, 0.16f), "pé da frente apoiado (sem flutuar)");
                // afloramento: peças enterradas (base abaixo do chão), nenhuma acima de 0,42 m
                int rocks = 0;
                foreach (var mf in heapRoot.GetComponentsInChildren<MeshFilter>())
                {
                    if (!mf.name.StartsWith("Outcrop_")) continue;
                    rocks++;
                    Assert.Less(mf.sharedMesh.bounds.min.y, -0.02f, $"{mf.name} com a base enterrada");
                    Assert.LessOrEqual(MeshWorldBounds(mf.gameObject).max.y, ValeriusMeditationHill.PlateauY + ValeriusMeditationHill.StoneHeapMaxHeight + 0.01f, $"{mf.name} ≤ 0,42 m");
                }
                Assert.GreaterOrEqual(rocks, 12, "afloramento coeso (várias rochas encaixadas)");
                // 6 espadas cravadas em volta, visíveis, com inclinações variadas
                var tilts = new List<float>();
                Vector3 seat = hill.MentorSeatPoint;
                foreach (Transform t in heapRoot.GetComponentsInChildren<Transform>())
                {
                    if (!t.name.StartsWith(ValeriusMeditationHill.KneelSwordName + "_")) continue;
                    var rs = t.GetComponentsInChildren<Renderer>();
                    Assert.Greater(rs.Length, 0, $"{t.name} sem visual");
                    Bounds bb = MeshWorldBounds(t.gameObject);
                    float dist = new Vector2(bb.center.x - seat.x, bb.center.z - seat.z).magnitude;
                    Assert.That(dist, Is.InRange(0.6f, 1.9f), $"{t.name} em volta do cavaleiro");
                    Assert.Greater(bb.max.y - ValeriusMeditationHill.PlateauY, 0.6f, $"{t.name} visível acima do chão");
                    Assert.Less(bb.min.y, ValeriusMeditationHill.PlateauY + ValeriusMeditationHill.StoneHeapMaxHeight, $"{t.name} cravada (ponta enterrada)");
                    Assert.Less(bb.size.y, 1.5f, $"{t.name} em escala coerente");
                    tilts.Add(Mathf.Round(Vector3.Angle(t.up, Vector3.down) < 90f ? Vector3.Angle(t.up, Vector3.down) : Vector3.Angle(t.up, Vector3.up)));
                }
                Assert.AreEqual(6, tilts.Count, "6 espadas cravadas");
                Assert.GreaterOrEqual(new HashSet<float>(tilts).Count, 4, "inclinações variadas");
                Assert.Less(head.position.y - hill.KneelStoneY, kneel.StandingHeightMeters * 0.85f, "ajoelhado (mais baixo que em pé)");
                Assert.Greater(head.position.y - hill.KneelStoneY, kneel.StandingHeightMeters * 0.55f, "tronco ereto, não sentado");
                var lh = anim.GetBoneTransform(HumanBodyBones.LeftHand).position;
                var rh = anim.GetBoneTransform(HumanBodyBones.RightHand).position;
                Assert.Less(Mathf.Abs(lh.y - rh.y), 0.15f, "espada na horizontal (mãos na mesma altura)");
                Assert.That((lh.y + rh.y) * 0.5f - hips.position.y, Is.InRange(0.22f, 0.6f), "espada à altura do peito");

                var dir = ctrl.KnightIntro;
                Assert.IsNotNull(dir);
                Assert.AreEqual(KnightIntroStage.Kneeling, dir.Sequence.Stage);

                // fim do vídeo (tocado até o fim)
                dir.NotifyVideoStarted();
                typeof(KharDunSceneRuntimeController).GetMethod("OnValeriusIntroCompleted", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(ctrl, new object[] { StoryCutsceneOutcome.Played });

                Assert.IsTrue(session.Chapter01Trilogy.HasWatchedCutscene(MeditatingMentorCutsceneRules.ValeriusIntroCutsceneId));
                Assert.IsFalse(kneel.IsReady, "levantou");
                Assert.IsNull(hill.Mentor.Find(KneelingBladePoseDriver.BladeObjectName), "a espada da pose saiu das mãos");
                var weapons = hill.Mentor.GetComponent<CharacterWeaponAttachmentController>();
                Assert.IsNotNull(weapons?.RightHandWeapon, "espada na mão direita em pé");
                Assert.IsNotNull(weapons.RightHandWeapon.GetComponent<LavaBladeLook>(), "é a espada de lava");
                var hero = ctrl.HeroTransform;
                Vector3 d = hill.Mentor.position - hero.position; d.y = 0f;
                Assert.That(d.magnitude, Is.InRange(1.0f, 2.6f), "em pé ao lado do herói");
                Assert.Greater(Vector3.Dot(hill.Mentor.forward, -d.normalized), 0.9f, "virado para o herói");
                Assert.Greater(Vector3.Dot(hero.forward, d.normalized), 0.9f, "herói virado para ele");
                Assert.IsTrue(dir.TwoShotActive, "câmera de diálogo enquadrando os dois");
                CollectionAssert.AreEqual(new[] { KnightIntroStage.Video, KnightIntroStage.StandingReveal, KnightIntroStage.Dialogue },
                    new List<KnightIntroStage>(dir.Sequence.History));
                Assert.IsTrue(ctrl.BalloonDialogue != null && ctrl.BalloonDialogue.IsActive, "as falas entram (sem party na cena: balões)");
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        [Test]
        public void Dialogo_CadaFalaMostraORetratoDeQuemFala_SemMoldura()
        {
            var go = new GameObject("DialogueTest");
            var texV = new Texture2D(4, 4) { name = "retrato_valerius" };
            var texH = new Texture2D(4, 4) { name = "retrato_heroi" };
            try
            {
                var panel = go.AddComponent<PlanetDiscover.Presentation.Party.PartyDialogueBoxPanel>();
                panel.Build(go.transform);
                panel.SetPortraits(texV, texH, "Kael");
                var lines = Chapter01KharDunState.BuildValeriusEncounterDialogue("Kael");
                int v = 0, h = 0;
                for (int i = 0; i < lines.Count; i++)
                {
                    var line = lines[i];
                    panel.ShowLine(line, i, lines.Count);
                    if (line.Speaker == "Crônicas de ANU")
                    {
                        Assert.IsFalse(panel.LeftPortrait.gameObject.activeSelf || panel.RightPortrait.gameObject.activeSelf, "narrador sem retrato");
                        continue;
                    }
                    if (line.Speaker.StartsWith("Valerius"))
                    {
                        v++;
                        Assert.IsTrue(panel.LeftPortrait.gameObject.activeSelf, $"fala {i}: retrato do Valerius visível");
                        Assert.IsFalse(panel.RightPortrait.gameObject.activeSelf, $"fala {i}: sem o retrato do herói");
                        Assert.AreSame(texV, panel.LeftPortraitImage.texture, $"fala {i}: é o retrato do Valerius");
                    }
                    else
                    {
                        h++;
                        Assert.IsTrue(panel.RightPortrait.gameObject.activeSelf, $"fala {i}: retrato do herói visível");
                        Assert.IsFalse(panel.LeftPortrait.gameObject.activeSelf, $"fala {i}: sem o retrato do Valerius");
                        Assert.AreSame(texH, panel.RightPortraitImage.texture, $"fala {i}: é o retrato do herói");
                    }
                }
                Assert.GreaterOrEqual(v, 3); Assert.GreaterOrEqual(h, 2);
                // sem moldura: nenhuma Image (quadro/slot) no retrato, só o render recortado
                foreach (var p in new[] { panel.LeftPortrait, panel.RightPortrait })
                {
                    Assert.AreEqual(0, p.GetComponentsInChildren<UnityEngine.UI.Image>(true).Length, $"{p.name} sem moldura");
                    Assert.IsNull(p.Find("SlotFrame"), $"{p.name} sem SlotFrame");
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(texV);
                Object.DestroyImmediate(texH);
            }
        }

        [Test]
        public void RetratoDoValerius_EhRenderDaMalhaDele_ComFundoTransparente()
        {
            var rig = PlanetDiscover.Presentation.Party.PartnerPortraitRig.Create(null, "ValeriusPortraitTest",
                PlanetDiscover.Presentation.Party.PartnerPortraitRig.ValeriusModelPath, PartyCompanionIds.ValeriusLegendaryId, 128, transparentBackground: true);
            try
            {
                Assert.IsTrue(rig.HasModel, "malha do Valerius carregada");
                StringAssert.Contains("ValeriusKorr", rig.Model.name);
                Assert.AreEqual(0f, rig.PortraitCamera.backgroundColor.a, 1e-4f, "fundo transparente (sem quadro)");
                rig.RenderNow(0.2f);
                var prev = RenderTexture.active;
                RenderTexture.active = rig.Texture;
                var read = new Texture2D(rig.Texture.width, rig.Texture.height, TextureFormat.RGBA32, false);
                read.ReadPixels(new Rect(0, 0, rig.Texture.width, rig.Texture.height), 0, 0);
                read.Apply();
                RenderTexture.active = prev;
                var px = read.GetPixels();
                int solid = 0;
                foreach (var c in px) if (c.a > 0.5f) solid++;
                float corner = read.GetPixel(1, rig.Texture.height - 2).a;
                Object.DestroyImmediate(read);
                Assert.Greater(solid, px.Length * 0.08f, "o busto aparece no retrato");
                Assert.Less(corner, 0.1f, "canto transparente: sem moldura/fundo");
            }
            finally
            {
                Object.DestroyImmediate(rig.gameObject);
            }
        }

        [Test]
        public void RetratoDoValerius_UsaAMesmaMalhaEMateriaisDaCena_CorMediaBate()
        {
            // "Valerius da cena": prefab com os materiais que a cena aplica (armadura escura). O retrato tem de herdar
            // exatamente esses materiais — nada do prefab cru dourado/prateado nem da arte 2D.
            var prefab = Resources.Load<GameObject>(PlanetDiscover.Presentation.Party.PartnerPortraitRig.ValeriusModelPath);
            Assert.IsNotNull(prefab);
            var scene = Object.Instantiate(prefab);
            scene.name = "NPC_ValeriusKorr_Leste";
            var dark = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "SceneDarkLavaArmour" };
            dark.SetColor("_BaseColor", new Color(0.09f, 0.075f, 0.07f));
            if (dark.HasProperty("_BaseMap")) dark.SetTexture("_BaseMap", null);
            dark.SetFloat("_Metallic", 0.2f); dark.SetFloat("_Smoothness", 0.3f);
            var sceneMeshes = new HashSet<Mesh>();
            foreach (var r in scene.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = dark;
                r.sharedMaterials = mats;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null) sceneMeshes.Add(smr.sharedMesh);
                if (r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null) sceneMeshes.Add(mf.sharedMesh);
            }
            var rig = PlanetDiscover.Presentation.Party.PartnerPortraitRig.CreateFromSceneInstance(null, "ValeriusScenePortraitTest", scene,
                PartyCompanionIds.ValeriusLegendaryId, 128);
            var raw = PlanetDiscover.Presentation.Party.PartnerPortraitRig.Create(null, "ValeriusRawPortraitTest",
                PlanetDiscover.Presentation.Party.PartnerPortraitRig.ValeriusModelPath, PartyCompanionIds.ValeriusLegendaryId, 128, transparentBackground: true);
            try
            {
                Assert.IsTrue(rig.HasModel);
                Assert.AreSame(scene, rig.SceneSource);
                Assert.IsTrue(rig.LavaLight, "luz quente de lava");
                Assert.AreEqual(0f, rig.PortraitCamera.backgroundColor.a, 1e-4f, "fundo transparente");
                int rends = 0;
                foreach (var r in rig.Model.GetComponentsInChildren<Renderer>(true))
                {
                    rends++;
                    foreach (var m in r.sharedMaterials) Assert.AreSame(dark, m, "retrato usa o MESMO material da cena: " + r.name);
                    if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null) Assert.IsTrue(sceneMeshes.Contains(smr.sharedMesh), "mesma malha");
                }
                Assert.Greater(rends, 0);
                Assert.AreEqual(0, rig.Model.GetComponentsInChildren<Collider>(true).Length, "cópia sem colisão");

                Color avgScene = AvgSolid(rig, out int solidScene);
                Color avgRaw = AvgSolid(raw, out _);
                Assert.Greater(solidScene, 128 * 128 * 0.08f, "busto aparece");
                float lumScene = avgScene.r * 0.3f + avgScene.g * 0.59f + avgScene.b * 0.11f;
                float lumRaw = avgRaw.r * 0.3f + avgRaw.g * 0.59f + avgRaw.b * 0.11f;
                Assert.Less(lumScene, lumRaw, "armadura escura da cena, não o prefab claro/dourado");
                Assert.GreaterOrEqual(avgScene.r + 0.02f, avgScene.b, "luz quente (lava) domina sobre o frio");
            }
            finally
            {
                Object.DestroyImmediate(rig.gameObject);
                Object.DestroyImmediate(raw.gameObject);
                Object.DestroyImmediate(scene);
                Object.DestroyImmediate(dark);
            }
        }

        private static Color AvgSolid(PlanetDiscover.Presentation.Party.PartnerPortraitRig rig, out int solid)
        {
            rig.RenderNow(0.2f);
            var prev = RenderTexture.active;
            RenderTexture.active = rig.Texture;
            var read = new Texture2D(rig.Texture.width, rig.Texture.height, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, rig.Texture.width, rig.Texture.height), 0, 0);
            read.Apply();
            RenderTexture.active = prev;
            Color sum = Color.clear; solid = 0;
            foreach (var c in read.GetPixels()) if (c.a > 0.5f) { sum += c; solid++; }
            Object.DestroyImmediate(read);
            return solid > 0 ? sum / solid : Color.clear;
        }

        [Test]
        public void ChaoDoPlato_ShadersDoTerreno_TemPassesProprios_SemUsePassDoLit()
        {
            // causa do chão roxo: UsePass do URP/Lit (CBUFFER de outro layout) nos shaders do terreno
            foreach (var name in new[] { "PlanetDiscover/KharDun/GroundBiomeBlend", "PlanetDiscover/KharDun/DryEarth" })
            {
                var sh = Shader.Find(name);
                Assert.IsNotNull(sh, name);
                Assert.IsTrue(sh.isSupported, name + " suportado");
                Assert.AreEqual(0, UnityEditor.ShaderUtil.GetShaderMessageCount(sh), name + " sem erros/avisos de compilação");
                var m = new Material(sh);
                try
                {
                    foreach (var pass in new[] { "ForwardLit", "ShadowCaster", "DepthOnly", "DepthNormals" })
                        Assert.GreaterOrEqual(m.FindPass(pass), 0, name + " tem o pass " + pass);
                }
                finally { Object.DestroyImmediate(m); }
                string path = UnityEditor.AssetDatabase.GetAssetPath(sh);
                string src = File.ReadAllText(path);
                Assert.IsFalse(src.Contains("UsePass \"Universal Render Pipeline/Lit"), name + ": nada de UsePass do Lit (CBUFFER diferente)");
            }
        }

        /// <summary>Bounds mundial pelas malhas (o bounds do Renderer pode estar desatualizado em edit mode).</summary>
        private static Bounds MeshWorldBounds(GameObject go)
        {
            bool any = false; Bounds b = default;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds; var m = mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!any) { b = smr.bounds; any = true; } else b.Encapsulate(smr.bounds);
            }
            return any ? b : new Bounds(go.transform.position, Vector3.zero);
        }
    }
}
