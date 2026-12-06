using System.Collections;
using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetDiscover.Tests.VaelMora.PlayMode
{
    /// <summary>
    /// Teclado REAL (dispositivo virtual do Input System + eventos de estado enfileirados — o mesmo caminho de um teclado
    /// físico: Keyboard.current → GameInputBindings/DesktopInputRouter). Sem DebugMove.
    /// Cobre: andar (W), combo (Espaço), pesado (G), skill da classe (1), nado (D) com ciclo procedural de braçada,
    /// amuleto equipado (nado/recarga do Anel), arena do Guardião (aproximar, golpes pesados, Anel = Desacelerar com Z).
    /// </summary>
    public sealed class VaelMoraPlayModeKeyboardTests
    {
        private Keyboard _kb;
        private static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        private void Hold(params Key[] keys) => InputSystem.QueueStateEvent(_kb, new KeyboardState(keys));
        private void ReleaseAll() => InputSystem.QueueStateEvent(_kb, new KeyboardState());
        private IEnumerator Tap(Key k) { Hold(k); yield return null; ReleaseAll(); yield return null; }

        [UnityTest, Timeout(300000)]
        public IEnumerator Keyboard_WalkComboHeavySkill_Swim_Amulet_Arena()
        {
            // batchmode/xvfb: a janela não tem foco → o Input System descartaria eventos de teclado por padrão.
            var settings = InputSystem.settings;
            var oldBg = settings.backgroundBehavior;
            var oldEditor = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _kb = InputSystem.AddDevice<Keyboard>("VaelMoraTestKeyboard");
            _kb.MakeCurrent();
            try
            {
                SceneManager.LoadScene("Scene_VaelMora", LoadSceneMode.Single);
                yield return Frames(3);
                var ctrl = Object.FindFirstObjectByType<VaelMoraSceneRuntimeController>();
                for (int i = 0; i < 200 && !ctrl.Initialized; i++) yield return null;
                Assert.IsTrue(ctrl.Initialized);
                ctrl.DebugSkipDialogue();
                ctrl.DebugMove = null;
                Assert.AreEqual(VmMode.Surface, ctrl.Mode);
                Assert.IsNotNull(ctrl.HeroUnit, "herói é um CombatUnitState real");
                Assert.AreEqual(ctrl.HeroUnit.MaxHp, ctrl.HeroMaxHp, 0.01f);

                // 1) W segurado ~1 s
                var p0 = ctrl.Hero.position;
                Hold(Key.W);
                yield return Frames(2);
                Assert.IsTrue(_kb.wKey.isPressed, "evento de teclado chegou ao dispositivo");
                Assert.AreSame(_kb, Keyboard.current, "teclado de teste é o Keyboard.current");
                yield return new WaitForSeconds(1.0f);
                ReleaseAll();
                yield return Frames(5);
                var p1 = ctrl.Hero.position;
                Assert.Greater(Vector3.Distance(new Vector3(p0.x, 0f, p0.z), new Vector3(p1.x, 0f, p1.z)), 1.0f, "W moveu o herói (teclado real)");

                // 2) Espaço = combo da arma (passo 1), G = pesado, 1 = skill 1 da barra da classe
                yield return Tap(Key.Space);
                Assert.AreEqual("basic_1", ctrl.LastCastSkillId, "Espaço inicia o combo real");
                yield return new WaitForSeconds(1.6f);
                yield return Tap(Key.G);
                Assert.AreEqual("heavy", ctrl.LastCastSkillId, "G = golpe pesado");
                yield return new WaitForSeconds(1.6f);
                var slot = ctrl.SkillSlots != null && ctrl.SkillSlots.Count > 0 ? ctrl.SkillSlots[0] : null;
                if (slot != null && slot.HasSkill && slot.IsUnlocked && ctrl.HeroUnit.CurrentMp >= slot.MpCost)
                {
                    yield return Tap(Key.Digit1);
                    Assert.AreEqual(slot.SkillId, ctrl.LastCastSkillId, "1 lança a skill da barra da classe");
                    Assert.Greater(ctrl.SkillCooldownRemaining(0), 0f, "recarga real da skill");
                }
                else Debug.Log("[VaelMora test] skill 1 bloqueada para este herói — conferência de cast pulada");

                // 3) Amuleto: entregue pelo baú → equipado no Colar → nado +15% e recarga do Anel −10%
                Assert.IsTrue(string.IsNullOrEmpty(ctrl.HeroUnit.EquippedNecklaceId));
                ctrl.DebugGrantItem(VaelMoraIds.AmuletoCorrenteAbissalItemId);
                yield return Frames(2);
                Assert.IsTrue(ctrl.AmuletEquipped);
                Assert.AreEqual(1.15f, ctrl._swim.SpeedMultiplier, 1e-4f);
                Assert.AreEqual(TimeShiftManagerLogic.DefaultCooldown * 0.9f, ctrl.Temple.Time.CooldownSeconds, 1e-4f);

                // 4) Mergulho + nado com D: ciclo de braçada procedural move os braços, corpo deitado
                ctrl.Progress.ResolveGuardian(VaelMoraGuardian.SerpenteTresCabecas, GuardianOutcome.ConvencidoEmPaz);
                var d = VaelMoraLayout.AbyssDivePoint;
                ctrl.DebugTeleport(new Vector3(d.X, 2f, d.Z));
                yield return Frames(2);
                ctrl.DebugDive();
                yield return new WaitForSeconds(1.4f);
                ctrl.DebugSkipDialogue();
                Assert.AreEqual(VmMode.Abyss, ctrl.Mode);
                float x0 = ctrl.SwimX;
                Hold(Key.D);
                yield return new WaitForSeconds(0.8f);
                var pose = ctrl.HeroSwimPose;
                Assert.IsNotNull(pose, "camada de nado anexada");
                Assert.AreEqual(1f, pose.Weight, 1e-3f);
                Assert.IsTrue(pose.IsRigValid, "rig humanoide com ossos de braço/perna");
                var a0 = pose.CurrentArmDirection(true);
                yield return new WaitForSeconds(0.35f);
                var a1 = pose.CurrentArmDirection(true);
                float pitch = Vector3.Angle(ctrl.Hero.up, Vector3.up);
                float expectedPitch = SwimStrokeCycle.BodyPitchDegrees(ctrl._swim.VelX, ctrl._swim.VelY, Aquatic2DParams.MaxSpeed);
                float speed01 = ctrl._swim.Speed / Aquatic2DParams.MaxSpeed;
                ReleaseAll();
                Assert.Greater(ctrl.SwimX, x0 + 1f, "D nadou para a direita");
                Assert.Greater(Vector3.Angle(a0, a1), 15f, "o braço direito fez a braçada");
                // inclinação segue o vetor de nado (perto da parede a velocidade cai e o corpo levanta um pouco)
                Assert.That(pitch, Is.EqualTo(expectedPitch).Within(15f), "corpo alinhado ao vetor de nado");
                Assert.Greater(pitch, 20f, "corpo inclinado para a horizontal ao nadar");
                if (speed01 > 0.8f) Assert.Greater(pitch, 50f, "corpo deitado na horizontal em velocidade de cruzeiro");
                Assert.Greater(ctrl.HeroHp, 0f);

                // 5) Arena do Guardião do Cristal: chega pelo portal sul, W até o anel de pilares inicia a luta
                ctrl.DebugGodMode = true; // a luta é real; só evita que um acerto de 300‰ encerre o teste no meio
                ctrl.DebugEnterArena();
                yield return Frames(3);
                Assert.AreEqual(VmMode.Arena, ctrl.Mode);
                Assert.IsNotNull(ctrl.ArenaFight);
                Hold(Key.W);
                var arenaStart = ctrl.Hero.position;
                float tEnd = Time.time + 6f;
                while (Time.time < tEnd && !ctrl.ArenaFight.Started) yield return null;
                ReleaseAll();
                Assert.IsTrue(ctrl.ArenaFight.Started, $"aproximar-se do estrado inicia a luta (de {arenaStart} até {ctrl.Hero.position}, centro {ctrl.World.GuardianArenaCenter}, modo {ctrl.Mode})");
                var c = ctrl.World.GuardianArenaCenter;
                ctrl.DebugTeleport(c + new Vector3(0f, 1f, -5f));
                yield return Frames(3);
                float sh0 = ctrl.ArenaFight.Shield;
                for (int k = 0; k < 3; k++) { yield return Tap(Key.G); yield return new WaitForSeconds(1.5f); }
                Assert.IsTrue(!ctrl.ArenaFight.ShieldUp || ctrl.ArenaFight.Shield < sh0, "golpes pesados atingem o escudo do Guardião");
                yield return Tap(Key.Z);
                Assert.Greater(ctrl.ArenaFight.RingCooldownRemaining, 0f, "Z = Anel desacelera o Guardião");
                Assert.Greater(ctrl.HeroHp, 0f);
            }
            finally
            {
                if (_kb != null) InputSystem.RemoveDevice(_kb);
                settings.backgroundBehavior = oldBg;
                settings.editorInputBehaviorInPlayMode = oldEditor;
            }
        }
    }
}
