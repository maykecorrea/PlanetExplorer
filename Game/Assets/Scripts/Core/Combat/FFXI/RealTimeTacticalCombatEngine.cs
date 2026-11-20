using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat.FFXI
{
    public enum TrustAiRole
    {
        PlayerControlled = 0,
        Tank = 1,
        Healer = 2,
        Support = 3,
        DamageDealer = 4,
        MagicBurster = 5,
        MonsterEnemy = 6
    }

    public sealed class FFXICombatant
    {
        public string UnitId;
        public string Name;
        public bool IsPlayerTeam;
        public TrustAiRole Role = TrustAiRole.PlayerControlled;
        public int Level = 99;
        public int ItemLevel = 119;
        public int MaxHp = 2200;
        public int CurrentHp = 2200;
        public int MaxMp = 600;
        public int CurrentMp = 600;
        public int Str = 110;
        public int Dex = 100;
        public int Vit = 100;
        public int Agi = 95;
        public int Int = 95;
        public int Mnd = 95;
        public int Attack = 1150;
        public int Defense = 980;
        public int MagicAttackBonus = 180;
        public int MagicDefenseBonus = 120;
        public int WeaponDamage = 180;
        public int WeaponDelay = 240;
        public bool IsDualWielding;
        public bool IsTwoHanded;
        public bool HasAeonicAftermath;

        public int Tp; // 0..3000
        public bool IsEngaged;
        public string EngagedTargetId;
        public float AutoAttackTimer;
        public float AiActionCooldown;

        public HasteProfile Haste;
        public GearSwapLoadout GearSwap = new GearSwapLoadout();
        public EnmityTable Enmity = new EnmityTable(); // Usado por monstros para rastrear aggro dos jogadores/Trusts
        public ActiveSkillchainState SkillchainState = new ActiveSkillchainState();
        public FFXIProgressionState Progression = new FFXIProgressionState();

        public string PreferredWeaponSkillId = "ws_savage_blade";
        public bool IsAlive => CurrentHp > 0;
    }

    /// <summary>
    /// Motor de Combate Híbrido Tático em Tempo Real (estilo FFXI) + IA de Trusts (até 5 aliados) e Monstros.
    /// </summary>
    public sealed class RealTimeTacticalCombatEngine
    {
        public readonly List<FFXICombatant> Combatants = new List<FFXICombatant>();
        public readonly List<string> CombatLog = new List<string>();
        private readonly Random _rng;

        public RealTimeTacticalCombatEngine(Random rng = null)
        {
            _rng = rng ?? new Random(119);
        }

        public void AddCombatant(FFXICombatant c)
        {
            if (c != null) Combatants.Add(c);
        }

        public FFXICombatant Get(string unitId) => Combatants.Find(c => c.UnitId == unitId);

        public void Engage(string attackerId, string targetId)
        {
            var a = Get(attackerId);
            var t = Get(targetId);
            if (a == null || t == null || !a.IsAlive || !t.IsAlive) return;
            a.IsEngaged = true;
            a.EngagedTargetId = targetId;
            a.AutoAttackTimer = 0.25f;
            a.GearSwap.SwapTo(EquipsetContext.TpEngaged, null, ref a.Tp);
            Log($"{a.Name} engajou {t.Name}!");
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;

            foreach (var c in Combatants)
            {
                if (!c.IsAlive) continue;
                c.Enmity.Tick(dt);
                c.SkillchainState.Tick(dt);
                if (c.AiActionCooldown > 0f)
                    c.AiActionCooldown = Math.Max(0f, c.AiActionCooldown - dt);

                // Monstros escolhem alvo pelo topo da EnmityTable
                if (!c.IsPlayerTeam)
                {
                    string topHate = c.Enmity.GetTopHateUnitId(id => { var u = Get(id); return u != null && u.IsAlive; });
                    if (!string.IsNullOrEmpty(topHate))
                    {
                        c.EngagedTargetId = topHate;
                        c.IsEngaged = true;
                    }
                }
                else if (c.Role != TrustAiRole.PlayerControlled)
                {
                    RunTrustAiStep(c);
                }

                if (c.IsEngaged && !string.IsNullOrEmpty(c.EngagedTargetId))
                {
                    var target = Get(c.EngagedTargetId);
                    if (target == null || !target.IsAlive)
                    {
                        c.IsEngaged = false;
                        c.GearSwap.SwapTo(EquipsetContext.Idle, null, ref c.Tp);
                        continue;
                    }

                    c.AutoAttackTimer -= dt;
                    if (c.AutoAttackTimer <= 0f)
                    {
                        ExecuteAutoAttack(c, target);
                        var delayRes = DelayAndHasteCalculator.Compute(c.WeaponDelay, c.Haste, c.IsDualWielding);
                        c.AutoAttackTimer = Math.Max(0.25f, delayRes.FinalDelaySeconds);
                    }
                }
            }
        }

        private void ExecuteAutoAttack(FFXICombatant attacker, FFXICombatant target)
        {
            var delayRes = DelayAndHasteCalculator.Compute(attacker.WeaponDelay, attacker.Haste, attacker.IsDualWielding);
            int dmg = FFXIDamageFormula.ComputePhysicalDamage(new PhysicalAttackParams
            {
                WeaponDamage = attacker.WeaponDamage,
                AttackerStr = attacker.Str,
                DefenderVit = target.Vit,
                AttackerAttack = attacker.Attack,
                DefenderDefense = target.Defense,
                AttackerLevel = attacker.Level,
                DefenderLevel = target.Level,
                FtpMultiplier = 1f,
                IsTwoHanded = attacker.IsTwoHanded
            }, _rng);

            ApplyDamage(attacker, target, dmg, isPhysical: true);
            attacker.Tp = Math.Min(DelayAndHasteCalculator.MaxTp, attacker.Tp + delayRes.FinalTpPerHit);
            target.Tp = Math.Min(DelayAndHasteCalculator.MaxTp, target.Tp + Math.Max(10, delayRes.FinalTpPerHit / 3));
        }

        public SkillchainResolution ExecuteWeaponSkill(string attackerId, string targetId, string wsId)
        {
            var attacker = Get(attackerId);
            var target = Get(targetId);
            var ws = WeaponSkillCatalog.Get(wsId);
            if (attacker == null || target == null || ws == null || !attacker.IsAlive || !target.IsAlive)
                return default;
            if (attacker.Tp < DelayAndHasteCalculator.MinWsTp)
                return default;

            // GearSwap automático para WS Set
            var wsSet = attacker.GearSwap.GetSet(EquipsetContext.WeaponSkill);
            int effectiveTp = Math.Min(DelayAndHasteCalculator.MaxTp, attacker.Tp + wsSet.TpBonus);
            float ftp = ws.EvaluateFtp(effectiveTp);
            int wsc = ws.ComputeWsc(attacker.Str, attacker.Dex, attacker.Vit, attacker.Agi, attacker.Int, attacker.Mnd);

            int totalDmg = 0;
            for (int hit = 0; hit < Math.Max(1, ws.HitCount); hit++)
            {
                float hitFtp = (hit == 0 || ws.ReplicateFtpOnAllHits) ? ftp : 1.0f;
                int hitDmg = FFXIDamageFormula.ComputePhysicalDamage(new PhysicalAttackParams
                {
                    WeaponDamage = attacker.WeaponDamage,
                    AttackerStr = attacker.Str,
                    DefenderVit = target.Vit,
                    AttackerAttack = attacker.Attack,
                    DefenderDefense = target.Defense,
                    AttackerLevel = attacker.Level,
                    DefenderLevel = target.Level,
                    WscBonus = hit == 0 ? wsc : 0,
                    FtpMultiplier = hitFtp,
                    WeaponSkillDamageBonusPercent = wsSet.WeaponSkillDamageBonus,
                    IsTwoHanded = attacker.IsTwoHanded
                }, _rng);
                totalDmg += hitDmg;
            }

            attacker.Tp = 0;
            ApplyDamage(attacker, target, totalDmg, isPhysical: ws.DamageType != WeaponSkillDamageType.Magical);
            Log($"{attacker.Name} usou {ws.Name} em {target.Name} ({totalDmg} dano)!");

            var scRes = SkillchainAndBurstEngine.ApplyWeaponSkillHit(
                target.SkillchainState, ws, totalDmg, attacker.HasAeonicAftermath);

            if (scRes.Formed)
            {
                ApplyDamage(attacker, target, scRes.BonusDamage, isPhysical: false);
                Log($"SKILLCHAIN [{scRes.ResultingSkillchain} Lv.{scRes.Level}]! +{scRes.BonusDamage} dano ({scRes.ChosenElement}) — Janela Magic Burst 10s aberta!");
            }

            // Retorna ao TP Set após WS
            attacker.GearSwap.SwapTo(EquipsetContext.TpEngaged, null, ref attacker.Tp);
            return scRes;
        }

        public int CastElementalMagic(string casterId, string targetId, ElementType element, int baseSpellDmg, int mpCost)
        {
            var caster = Get(casterId);
            var target = Get(targetId);
            if (caster == null || target == null || !caster.IsAlive || !target.IsAlive || caster.CurrentMp < mpCost)
                return 0;

            caster.CurrentMp -= mpCost;
            var midSet = caster.GearSwap.GetSet(EquipsetContext.Midcast);
            bool isMb = SkillchainAndBurstEngine.CanMagicBurstWithElement(target.SkillchainState, element);

            int dmg = FFXIDamageFormula.ComputeMagicalDamage(new MagicalAttackParams
            {
                BaseSpellDamage = baseSpellDmg,
                AttackerIntOrMnd = caster.Int,
                DefenderIntOrMnd = target.Int,
                IntMultiplier = 1.5f,
                MagicAttackBonus = caster.MagicAttackBonus,
                MagicDefenseBonus = target.MagicDefenseBonus,
                ElementalAffinity = 1.0f,
                IsMagicBurst = isMb,
                SkillchainStepCount = target.SkillchainState.StepCount,
                MagicBurstBonus1 = midSet.MagicBurstBonus1,
                MagicBurstBonus2 = midSet.MagicBurstBonus2
            });

            ApplyDamage(caster, target, dmg, isPhysical: false);
            Log(isMb
                ? $"MAGIC BURST! {caster.Name} lançou {element} em {target.Name} ({dmg} dano)!"
                : $"{caster.Name} lançou magia {element} em {target.Name} ({dmg} dano).");
            return dmg;
        }

        private void ApplyDamage(FFXICombatant attacker, FFXICombatant target, int dmg, bool isPhysical)
        {
            if (dmg < 0)
            {
                // Absorção elemental cura o alvo
                target.CurrentHp = Math.Min(target.MaxHp, target.CurrentHp + (-dmg));
                return;
            }
            target.CurrentHp = Math.Max(0, target.CurrentHp - dmg);
            if (!target.IsPlayerTeam && attacker.IsPlayerTeam)
            {
                target.Enmity.AddEnmity(attacker.UnitId, dmg * 0.45f, dmg * 1.10f);
            }
            else if (target.IsPlayerTeam && !attacker.IsPlayerTeam)
            {
                attacker.Enmity.ApplyDamageTakenPenalty(target.UnitId, dmg, target.MaxHp);
            }
        }

        private void RunTrustAiStep(FFXICombatant trust)
        {
            var enemy = Combatants.Find(c => !c.IsPlayerTeam && c.IsAlive);
            if (enemy == null) return;

            if (!trust.IsEngaged)
                Engage(trust.UnitId, enemy.UnitId);

            if (trust.AiActionCooldown > 0f) return;

            switch (trust.Role)
            {
                case TrustAiRole.Tank:
                    // Mantém aggro no topo com Provoke periódico
                    if (enemy.Enmity.GetTopHateUnitId() != trust.UnitId)
                    {
                        enemy.Enmity.ApplyProvoke(trust.UnitId, 50f);
                        trust.AiActionCooldown = 6f;
                        Log($"[Trust Tank] {trust.Name} usou Provoke em {enemy.Name}!");
                    }
                    break;

                case TrustAiRole.Healer:
                    var injured = Combatants.Find(c => c.IsPlayerTeam && c.IsAlive && c.CurrentHp < c.MaxHp * 0.65f);
                    if (injured != null && trust.CurrentMp >= 30)
                    {
                        trust.CurrentMp -= 30;
                        int heal = Math.Max(150, trust.Mnd * 4);
                        injured.CurrentHp = Math.Min(injured.MaxHp, injured.CurrentHp + heal);
                        enemy.Enmity.AddEnmity(trust.UnitId, heal * 0.25f, heal * 0.50f);
                        trust.AiActionCooldown = 4f;
                        Log($"[Trust Healer] {trust.Name} curou {injured.Name} (+{heal} HP).");
                    }
                    break;

                case TrustAiRole.Support:
                    // Aplica Haste II (+30% Magic Haste) no jogador principal
                    var leader = Combatants.Find(c => c.IsPlayerTeam && c.Role == TrustAiRole.PlayerControlled && c.IsAlive);
                    if (leader != null && leader.Haste.MagicHaste < 0.30f)
                    {
                        leader.Haste.MagicHaste = 0.30f;
                        trust.AiActionCooldown = 10f;
                        Log($"[Trust Support] {trust.Name} lançou Haste II (+30% Magic Haste) em {leader.Name}!");
                    }
                    break;

                case TrustAiRole.DamageDealer:
                    if (trust.Tp >= DelayAndHasteCalculator.MinWsTp)
                    {
                        ExecuteWeaponSkill(trust.UnitId, enemy.UnitId, trust.PreferredWeaponSkillId);
                        trust.AiActionCooldown = 2f;
                    }
                    break;

                case TrustAiRole.MagicBurster:
                    if (enemy.SkillchainState.IsMagicBurstOpen && trust.CurrentMp >= 40)
                    {
                        var elems = SkillchainAndBurstEngine.GetElementsForSkillchain(enemy.SkillchainState.LastFormedSkillchain);
                        if (elems.Length > 0)
                        {
                            CastElementalMagic(trust.UnitId, enemy.UnitId, elems[0], 420, 40);
                            trust.AiActionCooldown = 3.5f;
                        }
                    }
                    break;
            }
        }

        private void Log(string msg)
        {
            CombatLog.Add(msg);
            if (CombatLog.Count > 60) CombatLog.RemoveAt(0);
        }
    }
}
