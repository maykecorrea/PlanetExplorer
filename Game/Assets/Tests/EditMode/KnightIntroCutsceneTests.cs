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
                Assert.Less(Mathf.Abs(lKnee.position.y - hill.KneelStoneY), 0.25f, "joelho esquerdo na pedra");
                Assert.Less(Mathf.Abs(rKnee.position.y - hill.KneelStoneY), 0.25f, "joelho direito na pedra");
                // pedra visível sob cada joelho (não só o colisor)
                var heap = GameObject.Find(ValeriusMeditationHill.StoneHeapName).transform;
                foreach (var knee in new[] { lKnee, rKnee })
                {
                    bool under = false;
                    foreach (var mf in heap.GetComponentsInChildren<MeshFilter>())
                    {
                        if (mf.sharedMesh == null || mf.GetComponentInParent<Transform>() == null) continue;
                        Transform t = mf.transform; bool core = false;
                        while (t != null && t != heap) { if (t.name == "KneelCoreStone") { core = true; break; } t = t.parent; }
                        if (!core) continue;
                        Vector3 c = mf.transform.localToWorldMatrix.MultiplyPoint3x4(mf.sharedMesh.bounds.center);
                        if (new Vector2(c.x - knee.position.x, c.z - knee.position.z).magnitude < 0.45f) { under = true; break; }
                    }
                    Assert.IsTrue(under, $"pedra visível sob o joelho {knee.name}");
                }
                Assert.Less(head.position.y - hill.KneelStoneY, kneel.StandingHeightMeters * 0.85f, "ajoelhado (mais baixo que em pé)");
                Assert.Greater(head.position.y - hill.KneelStoneY, kneel.StandingHeightMeters * 0.55f, "tronco ereto, não sentado");
                var lh = anim.GetBoneTransform(HumanBodyBones.LeftHand).position;
                var rh = anim.GetBoneTransform(HumanBodyBones.RightHand).position;
                Assert.Less(Mathf.Abs(lh.y - rh.y), 0.15f, "espada na horizontal (mãos na mesma altura)");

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
    }
}
