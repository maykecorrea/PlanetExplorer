using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests
{
    public class CharacterMovementMasteryTests
    {
        [Test]
        public void AllClipReferences_Profiles_Skills_And8WeaponStyles_ExistOnDisk_ZeroMissing()
        {
            var missing = new List<string>();

            void Check(string source, string clipName)
            {
                if (string.IsNullOrWhiteSpace(clipName)) return;
                if (HeroAnimationController.LoadClipByResourceName(clipName) == null)
                    missing.Add($"{source} -> '{clipName}'");
            }

            foreach (var kv in HeroAnimationController.ClipResourceNames)
                Check($"ClipResourceNames[{kv.Key}]", kv.Value);

            foreach (var kv in CharacterActionProfileCatalog.AllProfiles)
            {
                var p = kv.Value;
                Check($"Profile[{p.ProfileId}].Idle", p.IdleClip);
                Check($"Profile[{p.ProfileId}].CombatIdle", p.CombatIdleClip);
                Check($"Profile[{p.ProfileId}].Walk", p.WalkClip);
                Check($"Profile[{p.ProfileId}].Run", p.RunClip);
                Check($"Profile[{p.ProfileId}].RunStop", p.RunStopClip);
                Check($"Profile[{p.ProfileId}].Strafe", p.StrafeClip);
                Check($"Profile[{p.ProfileId}].Atk1", p.Attack1Clip);
                Check($"Profile[{p.ProfileId}].Atk2", p.Attack2Clip);
                Check($"Profile[{p.ProfileId}].Atk3", p.Attack3Clip);
                Check($"Profile[{p.ProfileId}].Dodge", p.DodgeClip);
                Check($"Profile[{p.ProfileId}].Block", p.BlockClip);
                Check($"Profile[{p.ProfileId}].Cast", p.CastDefaultClip);
                Check($"Profile[{p.ProfileId}].Victory", p.VictoryClip);
                Check($"Profile[{p.ProfileId}].Afk", p.AfkClip);
                Check($"Profile[{p.ProfileId}].Hit", p.HitClip);
                Check($"Profile[{p.ProfileId}].Death", p.DeathClip);
            }

            foreach (var kv in CharacterActionProfileCatalog.AllSkillChoreographies)
            {
                Check($"Skill[{kv.Key}].Primary", kv.Value.AnimationClip);
                Check($"Skill[{kv.Key}].Secondary", kv.Value.SecondaryClip);
            }

            foreach (var kv in WeaponMotionStyleCatalog.AllPresets)
            {
                var w = kv.Value;
                string tag = $"WeaponStyle[{w.Style}]";
                Check(tag + ".RelaxedIdle", w.RelaxedIdleClip);
                Check(tag + ".CombatIdle", w.CombatIdleClip);
                Check(tag + ".WalkF", w.WalkForwardClip);
                Check(tag + ".WalkB", w.WalkBackClip);
                Check(tag + ".WalkL", w.WalkLeftClip);
                Check(tag + ".WalkR", w.WalkRightClip);
                Check(tag + ".RunF", w.RunForwardClip);
                Check(tag + ".RunB", w.RunBackClip);
                Check(tag + ".RunL", w.RunLeftClip);
                Check(tag + ".RunR", w.RunRightClip);
                Check(tag + ".RunStop", w.RunStopClip);
                Check(tag + ".TurnL", w.TurnLeftClip);
                Check(tag + ".TurnR", w.TurnRightClip);
                Check(tag + ".Turn180", w.Turn180Clip);
                Check(tag + ".Jump", w.JumpClip);
                Check(tag + ".RunJump", w.RunningJumpClip);
                Check(tag + ".CrouchIdle", w.CrouchIdleClip);
                Check(tag + ".CrouchWalk", w.CrouchWalkClip);
                Check(tag + ".CrouchBlock", w.CrouchBlockClip);
                Check(tag + ".Equip", w.EquipClip);
                Check(tag + ".Sheath", w.SheathClip);
                Check(tag + ".Hit1", w.ComboHit1Clip);
                Check(tag + ".Hit2", w.ComboHit2Clip);
                Check(tag + ".Hit3", w.ComboHit3Clip);
                Check(tag + ".Finisher", w.KickOrFinisherClip);
                Check(tag + ".Dodge", w.DodgeClip);
                Check(tag + ".BlockIdle", w.BlockIdleClip);
                Check(tag + ".BlockReact", w.BlockReactClip);
                Check(tag + ".HitL", w.HitLeftClip);
                Check(tag + ".HitR", w.HitRightClip);
                Check(tag + ".HitGut", w.HitGutClip);
                Check(tag + ".Death", w.DeathClip);
                Check(tag + ".Victory", w.VictoryClip);
            }

            Assert.IsEmpty(missing, "Clipes quebrados ou ausentes:\n" + string.Join("\n", missing));
        }

        [Test]
        public void All34Characters_Have100PercentUniqueCombatCombos_ZeroCopyPaste_AndPreserveSignatureOverWeapons()
        {
            var profiles = CharacterActionProfileCatalog.AllProfiles;
            Assert.AreEqual(34, profiles.Count, "Devem existir exatamente 34 perfis (2 Protagonistas + 10 Lendários + 22 Arcanos)!");

            var seenCombos = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);
            var duplicates = new List<string>();
            foreach (var kv in profiles)
            {
                var p = kv.Value;
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.PhilosophySignature), $"Perfil {p.ProfileId} precisa de PhilosophySignature!");
                string comboKey = $"{p.Attack1Clip} | {p.Attack2Clip} | {p.Attack3Clip}";
                if (seenCombos.TryGetValue(comboKey, out var existingId))
                    duplicates.Add($"{p.ProfileId} copiou {existingId}: [{comboKey}]");
                else
                    seenCombos[comboKey] = p.ProfileId;
            }
            Assert.IsEmpty(duplicates, "Combos duplicados detectados (proibido copiar e colar!):\n" + string.Join("\n", duplicates));

            // Garante que equipar uma arma NÃO sobrescreve a assinatura única de golpe do Lendário/Arcano!
            var goKorr = new GameObject("TestValeriusSignature");
            var goAngelica = new GameObject("TestAngelicaSignature");
            try
            {
                var animKorr = goKorr.AddComponent<HeroAnimationController>();
                animKorr.LoadAllClipsFromResources();
                animKorr.ApplyProfile("grao_arquiteto_lamina", combatStance: true);
                animKorr.ApplyWeaponMotionStyle(WeaponMotionStyle.TwoHandHeavy);

                var animAngelica = goAngelica.AddComponent<HeroAnimationController>();
                animAngelica.LoadAllClipsFromResources();
                animAngelica.ApplyProfile("paladina_solar", combatStance: true);
                animAngelica.ApplyWeaponMotionStyle(WeaponMotionStyle.TwoHandHeavy); // Mesmo usando arma 2M, mantém sua assinatura própria!

                animKorr.TriggerWeaponComboAttack();
                animAngelica.TriggerWeaponComboAttack();
                Assert.AreNotEqual(animKorr.CurrentClipName, animAngelica.CurrentClipName,
                    "Valerius Korr e Angelica Solis devem bater de formas distintas mesmo equipando a mesma categoria de arma!");
            }
            finally
            {
                Object.DestroyImmediate(goKorr);
                Object.DestroyImmediate(goAngelica);
            }
        }

        [Test]
        public void All23Weapons_AttachToHeroHand_AndAutoSyncWeaponMotionStyleAnd3HitCombo()
        {
            var heroPrefab = Resources.Load<GameObject>("Models/Characters/Hero_Male_Base");
            Assert.IsNotNull(heroPrefab, "Hero_Male_Base.fbx deve existir em Resources/Models/Characters/");

            var hero = Object.Instantiate(heroPrefab);
            try
            {
                var anim = hero.AddComponent<HeroAnimationController>();
                anim.LoadAllClipsFromResources();
                anim.ApplyProfile("hero_prince_anu", combatStance: true);

                var wpnCtrl = hero.AddComponent<CharacterWeaponAttachmentController>();

                foreach (var wpnPath in CharacterWeaponAttachmentController.All23CalibratedWeaponResourcePaths)
                {
                    Assert.IsNotNull(Resources.Load<GameObject>(wpnPath), $"Arma 3D ausente: {wpnPath}");
                    bool isShield = wpnPath.Contains("escudo");
                    if (isShield)
                        wpnCtrl.AttachWeapons("Models/Weapons/wpn_t4_espada_1m", wpnPath, isOffhandShield: true);
                    else
                        wpnCtrl.AttachWeapons(wpnPath, null, isOffhandShield: false);

                    var expectedStyle = WeaponMotionStyleCatalog.ResolveStyleForWeapon(
                        isShield ? "Models/Weapons/wpn_t4_espada_1m" : wpnPath,
                        isShield);
                    Assert.AreEqual(expectedStyle, anim.ActiveWeaponStyle, $"Estilo de movimento deve sincronizar para {wpnPath}");
                }

                // Testa encadeamento de Combo 4-Hits (1 -> 2 -> 3 -> 4 -> 1)
                Assert.AreEqual(1, anim.TriggerWeaponComboAttack());
                Assert.AreEqual(2, anim.TriggerWeaponComboAttack());
                Assert.AreEqual(3, anim.TriggerWeaponComboAttack());
                Assert.AreEqual(4, anim.TriggerWeaponComboAttack());
                Assert.AreEqual(1, anim.TriggerWeaponComboAttack());
            }
            finally
            {
                Object.DestroyImmediate(hero);
            }
        }

        [Test]
        public void LocomotionStates_StrideSync_JumpCrouchDodgeStance_AndArena8DirMotionEvents()
        {
            var go = new GameObject("TestMovementMasteryHero");
            try
            {
                var anim = go.AddComponent<HeroAnimationController>();
                anim.LoadAllClipsFromResources();
                anim.ApplyWeaponMotionStyle(WeaponMotionStyle.SwordAndShield);

                // Walk -> Run -> Sprint (velocidade da passada acompanha o ritmo!)
                anim.UpdateLocomotion(0f, 1f, 0f, 0.05f, isWalkMode: true);
                Assert.AreEqual(HeroMotionState.HeroWalk1, anim.CurrentState);

                anim.UpdateLocomotion(0f, 1f, 0f, 0.20f, isWalkMode: false, isSprintMode: false);
                Assert.AreEqual(HeroMotionState.RunForward, anim.CurrentState);
                float runSpeed = anim.CurrentPlaybackSpeed;

                anim.UpdateLocomotion(0f, 1f, 0f, 0.20f, isWalkMode: false, isSprintMode: true);
                Assert.AreEqual(HeroMotionState.SprintForward, anim.CurrentState);
                Assert.Greater(anim.CurrentPlaybackSpeed, runSpeed, "Sprint deve acelerar a passada para evitar foot-sliding!");

                // Parada após corrida aciona RunStopTransition
                anim.UpdateLocomotion(0f, 0f, 0f, 0.05f);
                Assert.AreEqual(HeroMotionState.RunStopTransition, anim.CurrentState);

                // Crouch Idle & Crouch Walk
                anim.UpdateLocomotion(0f, 0f, 0f, 1.2f, isCrouching: true);
                Assert.AreEqual(HeroMotionState.CrouchIdle, anim.CurrentState);
                anim.UpdateLocomotion(0f, 1f, 0f, 0.1f, isCrouching: true);
                Assert.AreEqual(HeroMotionState.CrouchWalk, anim.CurrentState);

                // Jump, Dodge, Combat Stance (Equip/Sheath), Directional Hit e Death/Reset
                anim.TriggerJump(isRunning: true);
                Assert.AreEqual(HeroMotionState.RunningJump, anim.CurrentState);

                anim.TriggerDodge();
                Assert.AreEqual(HeroMotionState.ArcherSpecialDodge, anim.CurrentState);

                anim.SetCombatStance(true, playTransitionAnim: true);
                Assert.AreEqual(HeroMotionState.EquipWeapon, anim.CurrentState);

                anim.TriggerDirectionalHit(go.transform.position - go.transform.right * 2f);
                Assert.AreEqual(HeroMotionState.HitReactLeft, anim.CurrentState);

                anim.TriggerDirectionalHit(go.transform.position + go.transform.right * 2f);
                Assert.AreEqual(HeroMotionState.HitReactRight, anim.CurrentState);

                anim.TriggerDeath();
                Assert.IsTrue(anim.IsDead);
                Assert.AreEqual(HeroMotionState.Dying, anim.CurrentState);
                anim.ResetAlive();
                Assert.IsFalse(anim.IsDead);

                // Arena 360° — Locomoção Direcional 8-Vias (Frente, Trás, Strafe Esq/Dir)
                anim.UpdateArenaCombatLocomotion(new Vector3(0f, 0f, 3.5f), 0f, 0f, 0.1f);
                // frente = família de corrida para frente; com quadril padrão (1 m, sem rig) 3,5 m/s fica abaixo do piso
                // de playback do Running (patinaria), então a marcha casada é o trote (Jog) — também "frente".
                Assert.That(anim.CurrentState, Is.EqualTo(HeroMotionState.RunForward).Or.EqualTo(HeroMotionState.Jog));
                anim.UpdateArenaCombatLocomotion(new Vector3(0f, 0f, -3.5f), 0f, 0f, 0.1f);
                Assert.AreEqual(HeroMotionState.RunBackward, anim.CurrentState);
                anim.UpdateArenaCombatLocomotion(new Vector3(-3.5f, 0f, 0f), 0f, 0f, 0.1f);
                Assert.AreEqual(HeroMotionState.StrafeLeft, anim.CurrentState);
                anim.UpdateArenaCombatLocomotion(new Vector3(3.5f, 0f, 0f), 0f, 0f, 0.1f);
                Assert.AreEqual(HeroMotionState.StrafeRight, anim.CurrentState);

                // Verifica emissão real de PendingCharacterMotionEvents no Motor da Arena 360°
                var engine = new RealTimeTacticalCombatEngine(new System.Random(99));
                var heroC = new FFXICombatant
                {
                    UnitId = "hero_test", Name = "Kael", IsPlayerTeam = true,
                    Role = TrustAiRole.PlayerControlled, PositionX = 0f, PositionZ = 0f,
                    AttackRange = 3.0f, Tp = 1500, CurrentMp = 200, MaxMp = 200, MaxHp = 2000, CurrentHp = 2000
                };
                var mobC = new FFXICombatant
                {
                    UnitId = "mob_test", Name = "Batedor", IsPlayerTeam = false,
                    Role = TrustAiRole.MonsterEnemy, PositionX = 0f, PositionZ = 2.0f,
                    AttackRange = 3.0f, MaxHp = 5000, CurrentHp = 5000
                };
                engine.AddCombatant(heroC);
                engine.AddCombatant(mobC);
                engine.Engage("hero_test", "mob_test");
                engine.ExecuteWeaponSkill("hero_test", "mob_test", "ws_savage_blade");
                engine.CastElementalMagic("hero_test", "mob_test", ElementType.Fire, 220, 20);

                Assert.IsTrue(engine.PendingCharacterMotionEvents.Exists(e => e.UnitId == "hero_test" && e.Kind == CharacterMotionEventKind.WeaponSkill));
                Assert.IsTrue(engine.PendingCharacterMotionEvents.Exists(e => e.UnitId == "hero_test" && e.Kind == CharacterMotionEventKind.MagicCast));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void HeroPrincessAnu_UsesAuthoredValkyrieDodgeClip_WithSyncedTiming()
        {
            var profile = CharacterActionProfileCatalog.GetProfile("hero_princess_anu");
            Assert.IsNotNull(profile);
            Assert.AreEqual("Dodge_Authored_hero_princess_anu", profile.DodgeClip,
                "Protagonista feminina deve usar a nova esquiva Valquíria autorada no Blender.");

            var clip = HeroAnimationController.LoadClipByResourceName(profile.DodgeClip);
            Assert.IsNotNull(clip, "Dodge_Authored_hero_princess_anu.fbx deve carregar via Resources/Animations/Hero/.");
            Assert.IsTrue(ClipMotionTable.TryGet(profile.DodgeClip, out var motion),
                "Dodge_Authored_hero_princess_anu deve estar registrado em ClipMotionTable.");
            Assert.Greater(motion.LengthSeconds, 0.5f);
            Assert.Less(motion.LengthSeconds, 1.2f);

            var timed = HeroAnimationController.ComputeTimedAction(
                profile.DodgeClip, clip, DodgeRollState.MoveSeconds, 0.8f, 2.4f, 0.72f);
            Assert.IsTrue(timed.Valid);
            Assert.AreEqual(0f, timed.StartNormalized, 0.02f, "Esquiva autorada deve iniciar limpa no quadro 1 (sem corte da saída).");
            Assert.That(timed.ImpactSeconds, Is.InRange(0.24f, 0.36f), "Pico do dash deve sincronizar com o deslocamento de 0,30 s.");
            Assert.That(timed.DurationSeconds, Is.InRange(0.50f, 0.72f));
        }
    }
}
