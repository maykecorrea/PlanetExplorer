using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class DamagePopupsAndWeaponSwingTrailTests
    {
        [Test]
        public void DamageColors_MatchExactElementalPalette_PhysicalWhite_IceCyan_LightningViolet_PoisonGreen_AndDistinct()
        {
            Color phys = FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.Physical);
            Color ice = FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.Ice);
            Color lightning = FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.Lightning);
            Color poison = FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.Poison);
            Color fire = FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.Fire);
            Color dark = FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.Dark);
            Color light = FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.Light);
            Color heal = FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.Heal);

            // Físico = branco exclusivo
            Assert.GreaterOrEqual(phys.r, 0.98f);
            Assert.GreaterOrEqual(phys.g, 0.98f);
            Assert.GreaterOrEqual(phys.b, 0.98f);

            // Gelo = ciano do painel
            Assert.Greater(ice.b, 0.90f);
            Assert.Greater(ice.b, ice.r);

            // Raio = violeta do painel (0xA77BFF)
            Assert.Greater(lightning.b, lightning.g);
            Assert.Greater(lightning.r, 0.55f);
            Assert.Greater(lightning.b, 0.90f);

            // Veneno = verde do painel (0x7AE552)
            Assert.Greater(poison.g, 0.78f);
            Assert.Greater(poison.g, poison.r);
            Assert.Greater(poison.g, poison.b);

            // Fogo = laranja, Sombra = roxo, Luz = dourado claro, Cura = menta (distinta do veneno)
            Assert.Greater(fire.r, 0.90f);
            Assert.Less(fire.b, 0.25f);
            Assert.Greater(dark.b, 0.85f);
            Assert.Greater(dark.r, 0.55f);
            Assert.Greater(light.r, 0.95f);
            Assert.Greater(light.g, 0.88f);
            Assert.Greater(heal.g, 0.90f);
            Assert.AreNotEqual(ColorUtility.ToHtmlStringRGB(heal), ColorUtility.ToHtmlStringRGB(poison));

            // Todos os tipos principais possuem cores visualmente distintas entre si
            var kinds = new[]
            {
                DamagePopupKind.Physical, DamagePopupKind.Ice, DamagePopupKind.Lightning,
                DamagePopupKind.Poison, DamagePopupKind.Fire, DamagePopupKind.Water,
                DamagePopupKind.Earth, DamagePopupKind.Wind, DamagePopupKind.Light,
                DamagePopupKind.Dark, DamagePopupKind.Cosmic, DamagePopupKind.Heal, DamagePopupKind.Mana
            };
            var seen = new HashSet<string>();
            foreach (var k in kinds)
            {
                Color c = FloatingDamageNumberSystem.ResolveColor(k);
                string hex = ColorUtility.ToHtmlStringRGB(c);
                Assert.IsTrue(seen.Add(hex), $"Cor duplicada detectada para {k} (#{hex})!");
            }
        }

        [Test]
        public void FloatingDamageNumberSystem_SpawnsOutlinedRisingPopup_FormatsCorrectly_AndSelfDestroys()
        {
            var pPhys = FloatingDamageNumberSystem.Spawn(Vector3.zero, 26, DamagePopupKind.Physical);
            var pCrit = FloatingDamageNumberSystem.Spawn(Vector3.zero, 145, DamagePopupKind.Lightning, isCritical: true);
            var pHeal = FloatingDamageNumberSystem.Spawn(Vector3.zero, 220, DamagePopupKind.Heal);
            var pDodge = FloatingDamageNumberSystem.Spawn(Vector3.zero, 0, DamagePopupKind.Dodge);

            Assert.AreEqual("26", pPhys.DisplayedText);
            Assert.AreEqual("145!", pCrit.DisplayedText);
            Assert.AreEqual("+220", pHeal.DisplayedText);
            Assert.AreEqual("ESQUIVA", pDodge.DisplayedText);

            // 1 texto principal + 8 camadas de contorno preto = 9 TextMesh filhos
            Assert.AreEqual(9, pPhys.GetComponentsInChildren<TextMesh>(true).Length);

            float y0 = pPhys.transform.position.y;
            pPhys.StepSimulation(0.25f);
            float y1 = pPhys.transform.position.y;
            Assert.Greater(y1, y0 + 0.20f, "Número de dano deve subir visivelmente no eixo Y!");

            // Avança até o fim da vida e confirma auto-destruição limpa
            pPhys.StepSimulation(1.5f);
            Assert.IsTrue(pPhys == null, "Popup deve se auto-destruir após concluir o fade-out!");

            Object.DestroyImmediate(pCrit.gameObject);
            Object.DestroyImmediate(pHeal.gameObject);
            Object.DestroyImmediate(pDodge.gameObject);
        }

        [Test]
        public void ArenaAndTacticalEngines_EmitExactColorCodedPopups_ForPhysical_Ice_Lightning_Poison_Fire_Heal_AndDodge()
        {
            // 1) Arena Livre 360° (RealTimeTacticalCombatEngine)
            var arena = new RealTimeTacticalCombatEngine(new System.Random(77));
            var hero = new FFXICombatant
            {
                UnitId = "hero_anu", Name = "Príncipe de ANU", IsPlayerTeam = true,
                PositionX = 0f, PositionZ = 0f, AttackRange = 12f,
                CurrentHp = 2000, MaxHp = 2000, CurrentMp = 500, MaxMp = 500,
                WeaponDamage = 180, WeaponDelay = 120, Int = 120, Str = 120, Attack = 1100
            };
            var mob = new FFXICombatant
            {
                UnitId = "mob_01", Name = "Batedor de Khar-Dûn", IsPlayerTeam = false,
                PositionX = 2f, PositionZ = 0f, AttackRange = 2.8f,
                CurrentHp = 8000, MaxHp = 8000, Defense = 700, Vit = 80, Int = 70
            };
            mob.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Poison, RemainingSeconds = 10f, TickTimer = 1.95f });
            hero.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Regen, RemainingSeconds = 10f, TickTimer = 1.95f });
            hero.CurrentHp = 1500;
            hero.UtsusemiShadows = 2;

            arena.AddCombatant(hero);
            arena.AddCombatant(mob);
            arena.Engage("hero_anu", "mob_01");
            arena.Engage("mob_01", "hero_anu");

            // Dispara magias Gelo, Raio, Fogo + Tick de Veneno/Regen + Auto-Attack Físico + Esquiva Utsusemi
            arena.CastElementalMagic("hero_anu", "mob_01", ElementType.Ice, 200, 10);
            arena.CastElementalMagic("hero_anu", "mob_01", ElementType.Lightning, 200, 10);
            arena.CastElementalMagic("hero_anu", "mob_01", ElementType.Fire, 200, 10);
            for (int i = 0; i < 30; i++) arena.Tick(0.15f);

            var events = arena.PendingDamagePopupEvents;
            Assert.IsTrue(events.Exists(e => e.Element == ElementType.Physical && !e.IsDodge && e.Amount > 0), "Falta popup Físico (branco) na Arena!");
            Assert.IsTrue(events.Exists(e => e.Element == ElementType.Ice && e.Amount > 0), "Falta popup de Gelo (azul) na Arena!");
            Assert.IsTrue(events.Exists(e => e.Element == ElementType.Lightning && e.Amount > 0), "Falta popup de Raio (amarelo escuro) na Arena!");
            Assert.IsTrue(events.Exists(e => e.Element == ElementType.Fire && e.Amount > 0), "Falta popup de Fogo (laranja) na Arena!");
            Assert.IsTrue(events.Exists(e => e.IsPoison && e.Amount > 0), "Falta popup de Veneno (verde) na Arena!");
            Assert.IsTrue(events.Exists(e => e.IsHeal && e.Amount > 0), "Falta popup de Cura (+verde esmeralda) na Arena!");
            Assert.IsTrue(events.Exists(e => e.IsDodge), "Falta popup de Esquiva (Utsusemi) na Arena!");

            // 2) Combate Tático FFT (TacticalCombatEngine)
            var grid = new WorldGrid3D(77, default(PlanetBiome));
            var tactical = new TacticalCombatEngine(grid, new System.Random(77));
            var tHero = new CombatUnitState
            {
                UnitId = "t_hero", Name = "Kael", IsPlayerTeam = true,
                Position = new TileCoord(4, 4), BaseMaxHp = 400, CurrentHp = 400, BaseMaxMp = 200, CurrentMp = 200,
                BaseAtk = 65, BaseMag = 65, BaseDef = 30, ChargeTime = 100f
            };
            var tEnemy = new CombatUnitState
            {
                UnitId = "t_mob", Name = "Sentinela", IsPlayerTeam = false,
                Position = new TileCoord(5, 4), BaseMaxHp = 900, CurrentHp = 900, BaseDef = 20, ChargeTime = 0f
            };
            tEnemy.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Poison, RemainingSeconds = 10f, TickTimer = 1.95f });
            tactical.StartEncounter(new[] { tHero, tEnemy });
            tHero.ChargeTime = 100f;
            tactical.ExecuteSkill(tHero, "skill_basic_strike", tEnemy.Position, out _);
            tactical.Tick(0.2f);

            Assert.IsTrue(tactical.PendingDamagePopupEvents.Exists(e => e.TargetUnitId == "t_mob" && e.Element == ElementType.Physical),
                "Combate Tático deve emitir popup de golpe físico!");
            Assert.IsTrue(tactical.PendingDamagePopupEvents.Exists(e => e.TargetUnitId == "t_mob" && e.IsPoison && e.Amount > 0),
                "Combate Tático deve emitir popup verde de Poison DoT!");
        }

        [Test]
        public void WeaponSwingTrailController_AttachesToWeapons_SweepsRealEchoRibbonDuringNormalHit_AndFadesCleanly()
        {
            var heroPrefab = Resources.Load<GameObject>("Models/Characters/Hero_Male_Base");
            Assert.IsNotNull(heroPrefab, "Hero_Male_Base.fbx precisa existir em Resources/Models/Characters/!");

            var hero = Object.Instantiate(heroPrefab);
            try
            {
                var anim = hero.AddComponent<HeroAnimationController>();
                anim.ApplyProfile("hero_prince_anu", combatStance: true);
                var weaponCtrl = hero.AddComponent<CharacterWeaponAttachmentController>();

                // 1) Testa espada principal + espada 2M + leques duplos (ambas as mãos!)
                weaponCtrl.AttachWeapons("Models/Weapons/wpn_leg_grao_arquiteto");
                Assert.IsNotNull(weaponCtrl.RightHandWeapon, "Arma direita precisa estar equipada!");
                Assert.IsNotNull(weaponCtrl.RightHandTrail, "WeaponSwingTrailController deve ser acoplado automaticamente à arma!");
                Assert.Greater(Vector3.Distance(weaponCtrl.RightHandTrail.LocalBaseOffset, weaponCtrl.RightHandTrail.LocalTipOffset), 0.25f,
                    "Segmento da lâmina (base -> ponta) precisa ser calibrado dinamicamente!");

                // 2) Golpe normal dispara o efeito de eco da lâmina automaticamente
                int step = anim.TriggerWeaponComboAttack(Vector3.forward * 2f);
                Assert.AreEqual(1, step);
                Assert.IsTrue(weaponCtrl.RightHandTrail.IsEmitting, "Golpe normal deve ativar imediatamente o rastro/eco da espada!");

                // Simula o arco de rotação da espada em 10 frames para validar geração real da malha 3D de eco
                for (int i = 0; i < 10; i++)
                {
                    weaponCtrl.RightHandWeapon.transform.Rotate(0f, 0f, 14f, Space.Self);
                    weaponCtrl.RightHandTrail.StepSimulation(0.02f);
                }

                Assert.GreaterOrEqual(weaponCtrl.RightHandTrail.GeneratedVertexCount, 10,
                    "Rastro de eco da espada deve gerar vértices reais ao longo do arco!");
                Assert.GreaterOrEqual(weaponCtrl.RightHandTrail.GeneratedTriangleCount, 12,
                    "Rastro de eco da espada deve gerar triângulos dupla-face reais!");

                // 3) Após encerrar o golpe + persistência do eco, a malha deve desaparecer 100% (zero rastro preso em Idle!)
                for (int i = 0; i < 30; i++)
                    weaponCtrl.RightHandTrail.StepSimulation(0.04f);

                Assert.IsFalse(weaponCtrl.RightHandTrail.IsEmitting, "Rastro deve parar de emitir após o golpe!");
                Assert.AreEqual(0, weaponCtrl.RightHandTrail.GeneratedVertexCount, "Malha do rastro deve limpar ao final do fade-out!");

                // 4) Arma dupla (Leques Eclipse) equipa rastros nas DUAS mãos!
                weaponCtrl.AttachWeapons("Models/Weapons/wpn_ultra_leques_eclipse", "Models/Weapons/wpn_ultra_leques_eclipse", isOffhandShield: false);
                Assert.IsNotNull(weaponCtrl.RightHandTrail);
                Assert.IsNotNull(weaponCtrl.LeftHandTrail);
                anim.TriggerWeaponComboAttack(Vector3.forward * 2f);
                Assert.IsTrue(weaponCtrl.RightHandTrail.IsEmitting && weaponCtrl.LeftHandTrail.IsEmitting,
                    "Armas duplas devem ativar eco de movimento simultaneamente nas duas mãos!");
            }
            finally
            {
                Object.DestroyImmediate(hero);
            }
        }

        [Test]
        public void CombatHudSkillIcons_AllSkills_WeaponSkills_AndActionButtons_LoadReal256x256Icons_ZeroMissing()
        {
            SkillTreeSystem.EnsureInitialized();
            PlanetDiscover.Presentation.UI.CombatSkillIconResolver.ClearCache();

            // 1) Todas as skills da Árvore de Habilidades carregam ícones reais 256×256 (zero nulo!)
            int checkedSkills = 0;
            foreach (var node in SkillTreeSystem.AllNodes)
            {
                var tex = PlanetDiscover.Presentation.UI.CombatSkillIconResolver.Resolve(node.SkillId);
                Assert.IsNotNull(tex, $"Ícone 256×256 ausente para skill {node.SkillId}!");
                checkedSkills++;
            }
            Assert.GreaterOrEqual(checkedSkills, 100);

            // 2) Todas as 10 Weapon Skills FFXI e todas as ações do HUD de Combate / Arena 360° carregam ícones únicos reais!
            string[] combatKeys =
            {
                "ws_savage_blade", "ws_blade_shun", "ws_solar_cleave", "ws_torcleaver", "ws_void_torcleaver",
                "ws_victory_smite", "ws_leaden_salute", "ws_photon_apex", "ws_requiescat", "ws_cataclysm",
                "action_engage", "action_move", "action_pause", "action_wait", "action_switch_unit",
                "action_potion_bag", "action_sneak_trick", "action_utsusemi", "action_high_jump",
                "action_super_jump", "action_rollback", "action_slow_stop", "action_knockback",
                "action_gearswap_tp", "action_gearswap_dt", "action_gearswap_idle", "action_monk_toggle",
                "action_admin_panel", "arc_fire", "arc_bliz", "arc_thun", "arc_pois"
            };
            foreach (var key in combatKeys)
            {
                var tex = PlanetDiscover.Presentation.UI.CombatSkillIconResolver.Resolve(key);
                Assert.IsNotNull(tex, $"Ícone de botão do HUD ausente para {key}!");
                Assert.AreNotEqual("white_mock", tex.name, $"Botão {key} caiu em mock branco!");
            }
        }

        [Test]
        public void IncomingEnemyDamage_NormalAndCritical_AlwaysVividRedAndDistinctFromOutgoingPlayerDamage()
        {
            Assert.AreEqual(DamagePopupKind.IncomingEnemyDamage, FloatingDamageNumberSystem.ResolveIncomingDamageKind(false, false));
            Assert.AreEqual(DamagePopupKind.IncomingEnemyCrit, FloatingDamageNumberSystem.ResolveIncomingDamageKind(true, false));
            Assert.AreEqual(DamagePopupKind.IncomingEnemyCrit, FloatingDamageNumberSystem.ResolveIncomingDamageKind(false, true));

            Color normCol = FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.IncomingEnemyDamage);
            Color critCol = FloatingDamageNumberSystem.ResolveColor(DamagePopupKind.IncomingEnemyCrit);

            Assert.GreaterOrEqual(normCol.r, 0.95f);
            Assert.LessOrEqual(normCol.g, 0.30f);
            Assert.LessOrEqual(normCol.b, 0.30f);
            Assert.GreaterOrEqual(critCol.r, 0.95f);
            Assert.LessOrEqual(critCol.g, 0.15f);
            Assert.LessOrEqual(critCol.b, 0.20f);
            Assert.AreNotEqual(ColorUtility.ToHtmlStringRGB(normCol), ColorUtility.ToHtmlStringRGB(critCol));

            // Deve diferir claramente das cores de dano causado pelo jogador e cura/MP/defesa
            var outgoingAndSupportKinds = new[]
            {
                DamagePopupKind.Physical, DamagePopupKind.TypePhysical, DamagePopupKind.TypeMagical,
                DamagePopupKind.TypeMixed, DamagePopupKind.Fire, DamagePopupKind.Ice,
                DamagePopupKind.Lightning, DamagePopupKind.Poison, DamagePopupKind.Water,
                DamagePopupKind.Earth, DamagePopupKind.Wind, DamagePopupKind.Light,
                DamagePopupKind.Dark, DamagePopupKind.Cosmic, DamagePopupKind.Heal,
                DamagePopupKind.Mana, DamagePopupKind.Dodge, DamagePopupKind.Block
            };
            string normHex = ColorUtility.ToHtmlStringRGB(normCol);
            string critHex = ColorUtility.ToHtmlStringRGB(critCol);
            foreach (var k in outgoingAndSupportKinds)
            {
                Color oc = FloatingDamageNumberSystem.ResolveColor(k);
                Assert.AreNotEqual(normHex, ColorUtility.ToHtmlStringRGB(oc), $"Dano recebido normal colidiu com {k}.");
                Assert.AreNotEqual(critHex, ColorUtility.ToHtmlStringRGB(oc), $"Dano recebido crítico colidiu com {k}.");
            }

            // Crítico recebido não pode clarear para rosa-salmão e deve ter escala maior que o normal
            var normalStyle = DamagePopupStyleCatalog.Resolve(DamagePopupKind.IncomingEnemyDamage, false, false, cheap: false);
            var critStyle = DamagePopupStyleCatalog.Resolve(DamagePopupKind.IncomingEnemyCrit, false, false, cheap: false);
            var critFromFlag = DamagePopupStyleCatalog.Resolve(DamagePopupKind.IncomingEnemyDamage, true, false, cheap: false);
            Assert.AreEqual(DamagePopupCategory.Normal, normalStyle.Category);
            Assert.AreEqual(DamagePopupCategory.Critical, critStyle.Category);
            Assert.AreEqual(DamagePopupCategory.Critical, critFromFlag.Category);
            Assert.AreEqual(0f, critStyle.CritBrighten, 0.0001f);
            Assert.AreEqual(0f, critFromFlag.CritBrighten, 0.0001f);
            Assert.Greater(critStyle.Scale, normalStyle.Scale);

            var pNorm = FloatingDamageNumberSystem.Spawn(Vector3.zero, 42, DamagePopupKind.IncomingEnemyDamage);
            var pCrit = FloatingDamageNumberSystem.Spawn(Vector3.zero, 95, DamagePopupKind.IncomingEnemyDamage, isCritical: true);
            try
            {
                Assert.AreEqual(DamagePopupKind.IncomingEnemyDamage, pNorm.Kind);
                Assert.AreEqual(DamagePopupKind.IncomingEnemyCrit, pCrit.Kind);
                Assert.AreEqual(normCol, pNorm.MainColor);
                Assert.AreEqual(critCol, pCrit.MainColor);
                Assert.AreEqual("42", pNorm.DisplayedText);
                Assert.AreEqual("95!", pCrit.DisplayedText);
            }
            finally
            {
                Object.DestroyImmediate(pNorm.gameObject);
                Object.DestroyImmediate(pCrit.gameObject);
            }
        }

        [Test]
        public void SpawnFromCombatEvent_RoutesAllPlayerTeamDamageToRed_WhilePreservingEnemyColorsAndSupport()
        {
            var elements = new[]
            {
                ElementType.Physical, ElementType.Fire, ElementType.Ice,
                ElementType.Lightning, ElementType.Dark, ElementType.Cosmic
            };
            foreach (var el in elements)
            {
                var incoming = FloatingDamageNumberSystem.SpawnFromCombatEvent(
                    Vector3.zero,
                    new CombatDamagePopupEvent { TargetUnitId = "hero", Amount = 50, Element = el, TargetIsPlayerTeam = true });
                var incomingCrit = FloatingDamageNumberSystem.SpawnFromCombatEvent(
                    Vector3.zero,
                    new CombatDamagePopupEvent { TargetUnitId = "hero", Amount = 88, Element = el, IsCritical = true },
                    targetIsPlayerTeam: true);
                var incomingPoison = FloatingDamageNumberSystem.SpawnFromCombatEvent(
                    Vector3.zero,
                    new CombatDamagePopupEvent { TargetUnitId = "hero", Amount = 12, Element = ElementType.Water, IsPoison = true, TargetIsPlayerTeam = true });
                var outgoing = FloatingDamageNumberSystem.SpawnFromCombatEvent(
                    Vector3.zero,
                    new CombatDamagePopupEvent { TargetUnitId = "mob", Amount = 50, Element = el, TargetIsPlayerTeam = false });
                try
                {
                    Assert.AreEqual(DamagePopupKind.IncomingEnemyDamage, incoming.Kind, $"Elemento {el} recebido deve ser vermelho.");
                    Assert.AreEqual(ElementalColorPalette.IncomingDamage, incoming.MainColor);
                    Assert.AreEqual(DamagePopupKind.IncomingEnemyCrit, incomingCrit.Kind, $"Crítico de {el} recebido deve ser carmesim.");
                    Assert.AreEqual(ElementalColorPalette.IncomingDamageCrit, incomingCrit.MainColor);
                    Assert.AreEqual(DamagePopupKind.IncomingEnemyDamage, incomingPoison.Kind, "DoT de veneno no jogador deve ser vermelho.");
                    Assert.AreNotEqual(DamagePopupKind.IncomingEnemyDamage, outgoing.Kind, $"Dano causado ao inimigo ({el}) não deve virar vermelho.");
                    Assert.AreNotEqual(DamagePopupKind.IncomingEnemyCrit, outgoing.Kind);
                }
                finally
                {
                    Object.DestroyImmediate(incoming.gameObject);
                    Object.DestroyImmediate(incomingCrit.gameObject);
                    Object.DestroyImmediate(incomingPoison.gameObject);
                    Object.DestroyImmediate(outgoing.gameObject);
                }
            }

            // Cura, Esquiva e Bloqueio no time do jogador preservam suas cores próprias
            var heal = FloatingDamageNumberSystem.SpawnFromCombatEvent(
                Vector3.zero, new CombatDamagePopupEvent { TargetUnitId = "hero", Amount = 100, IsHeal = true, TargetIsPlayerTeam = true });
            var dodge = FloatingDamageNumberSystem.SpawnFromCombatEvent(
                Vector3.zero, new CombatDamagePopupEvent { TargetUnitId = "hero", Amount = 0, IsDodge = true, TargetIsPlayerTeam = true });
            var block = FloatingDamageNumberSystem.SpawnFromCombatEvent(
                Vector3.zero, new CombatDamagePopupEvent { TargetUnitId = "hero", Amount = 20, IsBlock = true, TargetIsPlayerTeam = true });
            try
            {
                Assert.AreEqual(DamagePopupKind.Heal, heal.Kind);
                Assert.AreEqual(DamagePopupKind.Dodge, dodge.Kind);
                Assert.AreEqual(DamagePopupKind.Block, block.Kind);
            }
            finally
            {
                Object.DestroyImmediate(heal.gameObject);
                Object.DestroyImmediate(dodge.gameObject);
                Object.DestroyImmediate(block.gameObject);
            }
        }

        [Test]
        public void ArenaAndTacticalEngines_TagTargetIsPlayerTeamAccurately()
        {
            var arena = new RealTimeTacticalCombatEngine(new System.Random(99));
            var hero = new FFXICombatant
            {
                UnitId = "hero_t", Name = "Herói", IsPlayerTeam = true,
                PositionX = 0f, PositionZ = 0f, AttackRange = 10f,
                CurrentHp = 2000, MaxHp = 2000, WeaponDamage = 120, WeaponDelay = 120,
                Str = 80, Attack = 800
            };
            var mob = new FFXICombatant
            {
                UnitId = "mob_t", Name = "Monstro", IsPlayerTeam = false,
                PositionX = 2f, PositionZ = 0f, AttackRange = 5f,
                CurrentHp = 5000, MaxHp = 5000, WeaponDamage = 90, WeaponDelay = 120,
                Str = 70, Attack = 700, Defense = 300
            };
            arena.AddCombatant(hero);
            arena.AddCombatant(mob);
            arena.Engage("hero_t", "mob_t");
            arena.Engage("mob_t", "hero_t");
            for (int i = 0; i < 30; i++) arena.Tick(0.15f);

            Assert.IsTrue(arena.PendingDamagePopupEvents.Exists(e => e.TargetUnitId == "hero_t" && e.TargetIsPlayerTeam && e.Amount > 0),
                "Arena deve marcar TargetIsPlayerTeam=true nos golpes recebidos pelo jogador.");
            Assert.IsTrue(arena.PendingDamagePopupEvents.Exists(e => e.TargetUnitId == "mob_t" && !e.TargetIsPlayerTeam && e.Amount > 0),
                "Arena deve marcar TargetIsPlayerTeam=false nos golpes causados aos inimigos.");

            var grid = new WorldGrid3D(99, default(PlanetBiome));
            var tactical = new TacticalCombatEngine(grid, new System.Random(99));
            var tHero = new CombatUnitState
            {
                UnitId = "th", Name = "Kael", IsPlayerTeam = true,
                Position = new TileCoord(4, 4), BaseMaxHp = 500, CurrentHp = 500,
                BaseAtk = 60, BaseDef = 20, ChargeTime = 100f
            };
            var tEnemy = new CombatUnitState
            {
                UnitId = "tm", Name = "Goblin", IsPlayerTeam = false,
                Position = new TileCoord(5, 4), BaseMaxHp = 500, CurrentHp = 500,
                BaseAtk = 60, BaseDef = 20, ChargeTime = 100f
            };
            tactical.StartEncounter(new[] { tHero, tEnemy });
            tHero.ChargeTime = 100f;
            tactical.ExecuteSkill(tHero, "skill_basic_strike", tEnemy.Position, out _);
            tEnemy.ChargeTime = 100f;
            tactical.ExecuteSkill(tEnemy, "skill_basic_strike", tHero.Position, out _);

            Assert.IsTrue(tactical.PendingDamagePopupEvents.Exists(e => e.TargetUnitId == "th" && e.TargetIsPlayerTeam),
                "Tático deve marcar TargetIsPlayerTeam=true em dano recebido pelo jogador.");
            Assert.IsTrue(tactical.PendingDamagePopupEvents.Exists(e => e.TargetUnitId == "tm" && !e.TargetIsPlayerTeam),
                "Tático deve marcar TargetIsPlayerTeam=false em dano causado ao inimigo.");
        }
    }
}
