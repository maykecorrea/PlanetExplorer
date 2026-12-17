using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Cosmos
{
    public enum ShipUniqueSkillEffectKind
    {
        SolarTwinBurst = 0,
        PhaseBlinkDash = 1,
        SolarAfterburnerOverdrive = 2,
        PrismBeamVolley = 3,
        ArmillaryFleetShield = 4,
        FleetNaniteRepairWave = 5,
        StasisGravityLens = 6,
        HyperRailgunPierce = 7,
        RailRingOvercharge = 8,
        QuantumArmorPierce = 9,
        TacticalWarpRecoil = 10,
        ApocalypticMissileBarrage = 11,
        ArmorBreakerSalvo = 12,
        PointDefenseScreen = 13,
        OrbitalMineCluster = 14,
        ZigguratCoreSpear = 15,
        GoldenGravityRing = 16,
        ZigguratFortressShield = 17,
        SolarTorpedoVolley = 18,
        AssaultWarpImpact = 19,
        PrimordialSolarCannon = 20,
        DeployAlliedFighterWing = 21,
        PlanetaryGenesisDome = 22,
        SovereignFleetResonance = 23,
        ArmadaQuantumSurge = 24,
        VoidScytheSlash = 25,
        AbyssalRiftBlink = 26,
        ArchonChainLightning = 27,
        EmpProngDisruptor = 28,
        StaticCathedralVeil = 29,
        TwinCathedralArtillery = 30,
        DevourerJawBeam = 31,
        GothicBastionArmor = 32,
        SingularityBlackHoleVortex = 33,
        GravityShieldSiphon = 34,
        EntropicShockwave = 35,
        FiveAbyssalSpears = 36,
        PlanetaryTectonicRupture = 37,
        CrushingGravityRings = 38,
        SummonVoidScytheSwarm = 39,
        AntimatterCoreShield = 40,
        OmegaStellarCollapse = 41
    }

    /// <summary>Arquétipo visual exclusivo da camada AAA de UI-UX (Painter2D + USS) exibida ao acionar a habilidade.</summary>
    public enum ShipSkillUxArchetype
    {
        SolarInterceptorPrism = 0,
        ArmillaryShieldHalo = 1,
        RailgunChargeConduit = 2,
        MissileSalvoRadar = 3,
        ZigguratCoreRing = 4,
        PlanetaryArkCommand = 5,
        VoidScytheSlashArc = 6,
        ArchonTeslaConduit = 7,
        CathedralArtilleryLock = 8,
        SingularityEventHorizon = 9,
        WorldEaterCataclysm = 10,
        NaniteRepairMatrix = 11,
        PhaseBlinkTachyon = 12,
        GravityCrushRings = 13,
        FleetResonanceBeacon = 14
    }

    public sealed class ShipUniqueSkillDefinition
    {
        public string SkillId;
        public string ShipId;
        public int KeySlot; // 1..6
        public string NamePt;
        public string NameEn;
        public string ShortTagPt;
        public string ShortTagEn;
        public string DescriptionPt;
        public string DescriptionEn;
        public ShipUniqueSkillEffectKind EffectKind;
        public ShipSkillUxArchetype UxArchetype;
        public string IconResourcePath;
        public string AccentHex;
        public string SecondaryHex;

        // Parâmetros táticos de combate 3D
        public float EnergyCost;
        public float CooldownSeconds;
        public float DurationSeconds;
        public float DamageMultiplier;
        public float RangeMeters;
        public int ProjectileCount;
        public float RadiusMeters;
        public float ShieldOrHealPercent;
        public float FleetBuffMultiplier;
        public int SpawnEscortCount;
        public bool IgnoresShield;
        public bool AffectsAlliedFleet;

        // 4 fases cinematográficas exibidas no HUD UI-UX da habilidade
        public string[] PhaseNamesPt;
        public string[] PhaseNamesEn;

        public string GetName(bool en) => en ? NameEn : NamePt;
        public string GetShortTag(bool en) => en ? ShortTagEn : ShortTagPt;
        public string GetDescription(bool en) => en ? DescriptionEn : DescriptionPt;
        public string[] GetPhaseNames(bool en) => en ? PhaseNamesEn : PhaseNamesPt;
    }

    public struct ShipUniqueSkillTriggerResult
    {
        public bool Ok;
        public ShipUniqueSkillDefinition Skill;
        public string Reason;
    }

    /// <summary>
    /// Estado de combate em tempo real das 2 a 6 habilidades exclusivas da nave atualmente pilotada pelo jogador.
    /// 100% C# puro (Zero UnityEngine).
    /// </summary>
    public sealed class ShipUniqueSkillCombatState
    {
        public const int MaxUniqueSkillSlots = 6;

        public string BoundShipId { get; private set; } = "";
        private IReadOnlyList<ShipUniqueSkillDefinition> _skills = Array.Empty<ShipUniqueSkillDefinition>();
        private readonly float[] _cooldowns = new float[MaxUniqueSkillSlots];
        private readonly float[] _activeTimers = new float[MaxUniqueSkillSlots];
        private readonly float[] _activeDurations = new float[MaxUniqueSkillSlots];

        // Buffs temporários ativos provenientes das skills exclusivas da nave
        public float BonusAttackMult { get; private set; } = 1f;
        public float BonusSpeedMult { get; private set; } = 1f;
        public float DamageReductionFraction { get; private set; }
        public float FleetDamageBuffMult { get; private set; } = 1f;
        public float BonusCritChance { get; private set; }
        public bool NextShotShieldPierceCrit { get; private set; }
        public bool PhaseInvulnerableActive { get; private set; }
        public bool ThornsShieldActive { get; private set; }

        // Última skill acionada (para disparar a assinatura visual AAA no SpaceShipSkillUxOverlay)
        public ShipUniqueSkillDefinition LastTriggeredSkill { get; private set; }
        public float LastTriggeredElapsed { get; private set; } = 99f;
        public float LastTriggeredDisplayDuration { get; private set; } = 2.6f;

        public IReadOnlyList<ShipUniqueSkillDefinition> ActiveSkills => _skills;
        public int SkillCount => _skills != null ? _skills.Count : 0;

        public void BindShip(string shipId)
        {
            string resolved = string.IsNullOrWhiteSpace(shipId) ? PlayableShipCatalog.DefaultShipId : shipId.Trim();
            BoundShipId = resolved;
            _skills = ShipUniqueSkillCatalog.GetSkillsForShip(resolved);
            ResetRuntimeTimers();
        }

        public void ResetRuntimeTimers()
        {
            for (int i = 0; i < MaxUniqueSkillSlots; i++)
            {
                _cooldowns[i] = 0f;
                _activeTimers[i] = 0f;
                _activeDurations[i] = 0f;
            }
            BonusAttackMult = 1f;
            BonusSpeedMult = 1f;
            DamageReductionFraction = 0f;
            FleetDamageBuffMult = 1f;
            BonusCritChance = 0f;
            NextShotShieldPierceCrit = false;
            PhaseInvulnerableActive = false;
            ThornsShieldActive = false;
            LastTriggeredSkill = null;
            LastTriggeredElapsed = 99f;
        }

        public float GetCooldownRemaining(int slotIndex0Based)
        {
            if (slotIndex0Based < 0 || slotIndex0Based >= MaxUniqueSkillSlots) return 0f;
            return _cooldowns[slotIndex0Based];
        }

        public float GetCooldownForSlot1Based(int slot1To6) => GetCooldownRemaining(slot1To6 - 1);

        public float GetActiveBuffNormalized(int slotIndex0Based)
        {
            if (slotIndex0Based < 0 || slotIndex0Based >= MaxUniqueSkillSlots) return 0f;
            float dur = _activeDurations[slotIndex0Based];
            if (dur <= 0.01f || _activeTimers[slotIndex0Based] <= 0f) return 0f;
            return Math.Max(0f, Math.Min(1f, _activeTimers[slotIndex0Based] / dur));
        }

        public float GetBuffNormalizedForSlot1Based(int slot1To6) => GetActiveBuffNormalized(slot1To6 - 1);

        public bool ConsumeShieldPierceCrit()
        {
            if (!NextShotShieldPierceCrit) return false;
            NextShotShieldPierceCrit = false;
            return true;
        }

        public ShipUniqueSkillTriggerResult TryActivateSlot(int slotNumber1Based, MothershipCombatState combatState, MothershipComputedStats stats)
        {
            int idx = slotNumber1Based - 1;
            if (_skills == null || idx < 0 || idx >= _skills.Count)
            {
                return new ShipUniqueSkillTriggerResult { Ok = false, Reason = "Slot de habilidade indisponível nesta nave." };
            }

            var skill = _skills[idx];
            if (_cooldowns[idx] > 0.02f)
            {
                return new ShipUniqueSkillTriggerResult
                {
                    Ok = false,
                    Skill = skill,
                    Reason = $"{skill.NamePt} em recarga ({_cooldowns[idx]:0.0}s)."
                };
            }

            if (combatState != null && skill.EnergyCost > 0.1f && combatState.CurrentAttackEnergy < skill.EnergyCost)
            {
                return new ShipUniqueSkillTriggerResult
                {
                    Ok = false,
                    Skill = skill,
                    Reason = $"Energia insuficiente ({Math.Floor(combatState.CurrentAttackEnergy)}/{Math.Ceiling(skill.EnergyCost)} EN)."
                };
            }

            if (combatState != null && skill.EnergyCost > 0.1f)
                combatState.CurrentAttackEnergy = Math.Max(0f, combatState.CurrentAttackEnergy - skill.EnergyCost);

            _cooldowns[idx] = Math.Max(0.25f, skill.CooldownSeconds);
            float dur = Math.Max(0f, skill.DurationSeconds);
            if (dur > 0.05f)
            {
                _activeTimers[idx] = dur;
                _activeDurations[idx] = dur;
            }

            // Aplica efeitos imediatos de escudo/cura/energia na Nave do jogador
            if (combatState != null && stats.MaxHullHp > 0f)
            {
                if (skill.ShieldOrHealPercent > 0f)
                {
                    switch (skill.EffectKind)
                    {
                        case ShipUniqueSkillEffectKind.ArmillaryFleetShield:
                        case ShipUniqueSkillEffectKind.ZigguratFortressShield:
                        case ShipUniqueSkillEffectKind.StaticCathedralVeil:
                        case ShipUniqueSkillEffectKind.PointDefenseScreen:
                            combatState.CurrentShieldHp = Math.Min(stats.MaxShieldHp, combatState.CurrentShieldHp + stats.MaxShieldHp * skill.ShieldOrHealPercent);
                            break;
                        case ShipUniqueSkillEffectKind.FleetNaniteRepairWave:
                        case ShipUniqueSkillEffectKind.GothicBastionArmor:
                            combatState.CurrentHullHp = Math.Min(stats.MaxHullHp, combatState.CurrentHullHp + stats.MaxHullHp * skill.ShieldOrHealPercent);
                            break;
                        case ShipUniqueSkillEffectKind.PlanetaryGenesisDome:
                        case ShipUniqueSkillEffectKind.AntimatterCoreShield:
                            combatState.CurrentShieldHp = stats.MaxShieldHp;
                            combatState.CurrentHullHp = Math.Min(stats.MaxHullHp, combatState.CurrentHullHp + stats.MaxHullHp * skill.ShieldOrHealPercent);
                            combatState.CurrentAttackEnergy = Math.Min(stats.MaxAttackEnergy, combatState.CurrentAttackEnergy + stats.MaxAttackEnergy * 0.45f);
                            break;
                        case ShipUniqueSkillEffectKind.GravityShieldSiphon:
                            combatState.CurrentShieldHp = Math.Min(stats.MaxShieldHp, combatState.CurrentShieldHp + stats.MaxShieldHp * skill.ShieldOrHealPercent);
                            combatState.CurrentHullHp = Math.Min(stats.MaxHullHp, combatState.CurrentHullHp + stats.MaxHullHp * (skill.ShieldOrHealPercent * 0.45f));
                            break;
                        case ShipUniqueSkillEffectKind.ArmadaQuantumSurge:
                            combatState.CurrentAttackEnergy = stats.MaxAttackEnergy;
                            combatState.CurrentShieldHp = Math.Min(stats.MaxShieldHp, combatState.CurrentShieldHp + stats.MaxShieldHp * 0.30f);
                            break;
                    }
                }
            }

            if (skill.EffectKind == ShipUniqueSkillEffectKind.QuantumArmorPierce)
                NextShotShieldPierceCrit = true;

            LastTriggeredSkill = skill;
            LastTriggeredElapsed = 0f;
            LastTriggeredDisplayDuration = Math.Max(2.2f, Math.Min(4.5f, skill.DurationSeconds > 0.5f ? skill.DurationSeconds : 2.6f));
            RecomputeActiveBuffs();

            return new ShipUniqueSkillTriggerResult { Ok = true, Skill = skill, Reason = skill.NamePt };
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            LastTriggeredElapsed += dt;
            for (int i = 0; i < MaxUniqueSkillSlots; i++)
            {
                if (_cooldowns[i] > 0f) _cooldowns[i] = Math.Max(0f, _cooldowns[i] - dt);
                if (_activeTimers[i] > 0f) _activeTimers[i] = Math.Max(0f, _activeTimers[i] - dt);
            }
            RecomputeActiveBuffs();
        }

        private void RecomputeActiveBuffs()
        {
            float atk = 1f;
            float spd = 1f;
            float dr = 0f;
            float fleetBuff = 1f;
            float crit = 0f;
            bool invuln = false;
            bool thorns = false;

            if (_skills != null)
            {
                for (int i = 0; i < _skills.Count && i < MaxUniqueSkillSlots; i++)
                {
                    if (_activeTimers[i] <= 0f) continue;
                    var s = _skills[i];
                    switch (s.EffectKind)
                    {
                        case ShipUniqueSkillEffectKind.SolarAfterburnerOverdrive:
                            spd = Math.Max(spd, 1.45f);
                            atk = Math.Max(atk, 1.32f);
                            break;
                        case ShipUniqueSkillEffectKind.PhaseBlinkDash:
                        case ShipUniqueSkillEffectKind.AbyssalRiftBlink:
                            invuln = true;
                            spd = Math.Max(spd, 1.35f);
                            crit = Math.Max(crit, 0.25f);
                            break;
                        case ShipUniqueSkillEffectKind.ArmillaryFleetShield:
                            dr = Math.Max(dr, 0.45f);
                            fleetBuff = Math.Max(fleetBuff, 1.25f);
                            break;
                        case ShipUniqueSkillEffectKind.RailRingOvercharge:
                            atk = Math.Max(atk, 1.55f);
                            crit = Math.Max(crit, 0.35f);
                            break;
                        case ShipUniqueSkillEffectKind.PointDefenseScreen:
                            dr = Math.Max(dr, 0.60f);
                            break;
                        case ShipUniqueSkillEffectKind.ZigguratFortressShield:
                            dr = Math.Max(dr, 0.55f);
                            break;
                        case ShipUniqueSkillEffectKind.PlanetaryGenesisDome:
                            dr = Math.Max(dr, 0.72f);
                            invuln = _activeTimers[i] > (_activeDurations[i] - 1.6f);
                            break;
                        case ShipUniqueSkillEffectKind.SovereignFleetResonance:
                            atk = Math.Max(atk, 1.30f);
                            spd = Math.Max(spd, 1.25f);
                            fleetBuff = Math.Max(fleetBuff, s.FleetBuffMultiplier > 1f ? s.FleetBuffMultiplier : 1.50f);
                            break;
                        case ShipUniqueSkillEffectKind.ArmadaQuantumSurge:
                            spd = Math.Max(spd, 1.50f);
                            fleetBuff = Math.Max(fleetBuff, 1.28f);
                            break;
                        case ShipUniqueSkillEffectKind.StaticCathedralVeil:
                            dr = Math.Max(dr, 0.42f);
                            thorns = true;
                            break;
                        case ShipUniqueSkillEffectKind.GothicBastionArmor:
                            dr = Math.Max(dr, 0.52f);
                            break;
                        case ShipUniqueSkillEffectKind.AntimatterCoreShield:
                            dr = Math.Max(dr, 0.65f);
                            atk = Math.Max(atk, 1.25f);
                            break;
                    }
                }
            }

            BonusAttackMult = atk;
            BonusSpeedMult = spd;
            DamageReductionFraction = dr;
            FleetDamageBuffMult = fleetBuff;
            BonusCritChance = crit;
            PhaseInvulnerableActive = invuln;
            ThornsShieldActive = thorns;
        }
    }

    /// <summary>
    /// Catálogo oficial de Habilidades Únicas por Nave (100% das 19 naves com 2 a 6 habilidades exclusivas,
    /// mecânica de combate própria e assinatura de UI-UX + ícone AAA dedicado por skill).
    /// </summary>
    public static class ShipUniqueSkillCatalog
    {
        public const int MinSkillsPerShip = 2;
        public const int MaxSkillsPerShip = 6;

        private const string IconBase = "Textures/UI/SpaceCombat/Skills/";
        private const string LegacyIconBase = "Textures/UI/SpaceCombat/";

        private static readonly Dictionary<string, List<ShipUniqueSkillDefinition>> ByShipId = BuildAll();

        public static IReadOnlyList<ShipUniqueSkillDefinition> GetSkillsForShip(string shipId)
        {
            if (!string.IsNullOrWhiteSpace(shipId) && ByShipId.TryGetValue(shipId.Trim(), out var list))
                return list;
            return ByShipId[PlayableShipCatalog.DefaultShipId];
        }

        public static IReadOnlyDictionary<string, List<ShipUniqueSkillDefinition>> GetAllShipSkillSets() => ByShipId;

        public static ShipUniqueSkillDefinition GetSignatureFleetAiSkill(string shipId)
        {
            var list = GetSkillsForShip(shipId);
            if (list == null || list.Count == 0) return null;
            // Prefere skills de suporte/buff/ataque icônico quando a nave luta como aliada/inimiga na frota
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].AffectsAlliedFleet || list[i].SpawnEscortCount > 0 || list[i].DamageMultiplier >= 2.2f)
                    return list[i];
            }
            return list[0];
        }

        private static Dictionary<string, List<ShipUniqueSkillDefinition>> BuildAll()
        {
            var map = new Dictionary<string, List<ShipUniqueSkillDefinition>>(StringComparer.OrdinalIgnoreCase);

            // =========================================================================
            // 6 NOVAS NAVES — ALIANÇA ANU (Google Drive NAVES Pack)
            // =========================================================================

            // 1. Águia Solar ANU (8.zip / 3.jpeg) — 3 skills
            AddShip(map, "ship_anu_solar_interceptor",
                Mk("anu_si_burst", 1, "Rajada Solar Gêmea", "Solar Twin Burst", "RAJADA", "BURST",
                    "Dispara 4 rajadas ultrarrápidas de plasma solar pelos canhões de ponta de asa com alto crítico.",
                    "Fires 4 rapid wing-tip solar plasma volleys with elevated critical chance.",
                    ShipUniqueSkillEffectKind.SolarTwinBurst, ShipSkillUxArchetype.SolarInterceptorPrism,
                    IconBase + "skill_armada_solar_interceptor", "#38E4FF", "#FFD86B",
                    energy: 14f, cd: 2.0f, dur: 0f, dmg: 1.85f, range: 620f, proj: 4, rad: 16f,
                    pPt: new[] { "Carga das Asas", "Alinhamento Solar", "Rajada Quádrupla", "Resfriamento" },
                    pEn: new[] { "Wing Charge", "Solar Lock", "Quad Volley", "Coolant Vent" }),
                Mk("anu_si_blink", 2, "Esquiva Fásica", "Phase Blink", "ESQUIVA", "BLINK",
                    "Salto fásico instantâneo para frente/evasão, concedendo invulnerabilidade breve e +25% crítico.",
                    "Instant forward/evasive phase dash granting brief invulnerability and +25% crit.",
                    ShipUniqueSkillEffectKind.PhaseBlinkDash, ShipSkillUxArchetype.PhaseBlinkTachyon,
                    IconBase + "skill_armada_phase_blink", "#6EE8FF", "#B47CFF",
                    energy: 18f, cd: 5.5f, dur: 1.6f, dmg: 0.9f, range: 160f, proj: 0, rad: 45f,
                    pPt: new[] { "Dobra Táquion", "Desmaterialização", "Salto Fásico", "Reentrada" },
                    pEn: new[] { "Tachyon Fold", "Dematerialize", "Phase Jump", "Re-Entry" }),
                Mk("anu_si_overdrive", 3, "Pós-Queima Solar", "Solar Afterburner", "TURBO+", "OVERDRIVE",
                    "Sobrecarrega as 3 turbinas solares: +45% velocidade e +32% dano de armas por 4,5s.",
                    "Overcharges triple solar thrusters: +45% speed and +32% weapon damage for 4.5s.",
                    ShipUniqueSkillEffectKind.SolarAfterburnerOverdrive, ShipSkillUxArchetype.SolarInterceptorPrism,
                    LegacyIconBase + "skill_space_warp_surge", "#FFD65A", "#38E4FF",
                    energy: 22f, cd: 9.0f, dur: 4.5f, dmg: 0f, range: 0f, proj: 0, rad: 0f,
                    pPt: new[] { "Ignição Tripla", "Chama Solar", "Impulso Máximo", "Estabilização" },
                    pEn: new[] { "Triple Ignition", "Solar Flame", "Peak Thrust", "Stabilize" })
            );

            // 2. Astrolábio Aegis (9.zip / 2.jpeg) — 4 skills
            AddShip(map, "ship_anu_astrolabe_frigate",
                Mk("anu_af_prism", 1, "Raios Prismáticos", "Prismatic Rays", "PRISMA", "PRISM",
                    "Feixes ciano focalizados pelo cristal armilar que causam +40% dano extra contra escudos inimigos.",
                    "Armillary crystal focused cyan beams dealing +40% bonus damage to enemy shields.",
                    ShipUniqueSkillEffectKind.PrismBeamVolley, ShipSkillUxArchetype.ArmillaryShieldHalo,
                    LegacyIconBase + "skill_space_laser_twin", "#44F0FF", "#F5D06A",
                    energy: 14f, cd: 2.2f, dur: 0f, dmg: 1.75f, range: 740f, proj: 2, rad: 22f,
                    pPt: new[] { "Foco Cristalino", "Refração Armilar", "Feixe Prismático", "Eco de Luz" },
                    pEn: new[] { "Crystal Focus", "Armillary Refract", "Prismatic Beam", "Light Echo" }),
                Mk("anu_af_aegis", 2, "Esfera Armilar Aegis", "Armillary Aegis Sphere", "AEGIS", "AEGIS",
                    "Projeta cúpula dourada-ciano que restaura 50% de escudo, reduz 45% do dano e blinda TODA a frota aliada!",
                    "Projects a gold-cyan dome restoring 50% shields, 45% DR, and shielding the ENTIRE allied fleet!",
                    ShipUniqueSkillEffectKind.ArmillaryFleetShield, ShipSkillUxArchetype.ArmillaryShieldHalo,
                    IconBase + "skill_armada_armillary_aegis", "#4CF2FF", "#FFD768",
                    energy: 26f, cd: 10.5f, dur: 6.0f, dmg: 0f, range: 450f, proj: 0, rad: 450f, shieldHeal: 0.50f, fleetBuff: 1.25f, affectsFleet: true,
                    pPt: new[] { "Giro Armilar", "Malha Hexagonal", "Cúpula da Frota", "Harmonia Aegis" },
                    pEn: new[] { "Armillary Spin", "Hex Mesh", "Fleet Dome", "Aegis Harmony" }),
                Mk("anu_af_nanite", 3, "Pulso Nanite de Frota", "Fleet Nanite Pulse", "CURA", "REPAIR",
                    "Libera onda esmeralda-ouro de nanites reparadores: cura 28% do casco próprio e 35% de todas as naves aliadas!",
                    "Releases an emerald-gold nanite wave repairing 28% self hull and 35% of all allied fleet ships!",
                    ShipUniqueSkillEffectKind.FleetNaniteRepairWave, ShipSkillUxArchetype.NaniteRepairMatrix,
                    IconBase + "skill_armada_nanite_repair", "#4EFFB2", "#FFD96A",
                    energy: 24f, cd: 13.0f, dur: 4.5f, dmg: 0f, range: 520f, proj: 0, rad: 520f, shieldHeal: 0.28f, affectsFleet: true,
                    pPt: new[] { "Enxame Nanite", "Malha de Cura", "Reparo em Frota", "Casco Selado" },
                    pEn: new[] { "Nanite Swarm", "Repair Mesh", "Fleet Restoration", "Hull Sealed" }),
                Mk("anu_af_stasis", 4, "Lente de Estase", "Stasis Lens", "ESTASE", "STASIS",
                    "Abre lente gravitacional de 150m que reduz velocidade hostil e causa dano prismático contínuo.",
                    "Opens a 150m gravity lens slowing hostiles and inflicting sustained prismatic damage.",
                    ShipUniqueSkillEffectKind.StasisGravityLens, ShipSkillUxArchetype.GravityCrushRings,
                    IconBase + "skill_armada_gravity_crush", "#70D8FF", "#D596FF",
                    energy: 28f, cd: 11.0f, dur: 5.0f, dmg: 2.15f, range: 680f, proj: 1, rad: 150f,
                    pPt: new[] { "Foco Orbital", "Dobra Temporal", "Campo de Estase", "Colapso Suave" },
                    pEn: new[] { "Orbital Focus", "Time Fold", "Stasis Field", "Soft Collapse" })
            );

            // 3. Lança-Trilho Hélios (LONGO ALCANCE.glb / 6.jpeg) — 4 skills
            AddShip(map, "ship_anu_railgun_destroyer",
                Mk("anu_rg_lance", 1, "Disparo Trilho Supernova", "Supernova Railgun", "TRILHO", "RAILGUN",
                    "Acelera projétil hiper-relativístico pelos 3 anéis dourados: 3,15× ATK perfurando múltiplos alvos a 1.150m!",
                    "Accelerates a hyper-velocity slug through 3 gold rings: 3.15x ATK piercing multiple targets at 1150m!",
                    ShipUniqueSkillEffectKind.HyperRailgunPierce, ShipSkillUxArchetype.RailgunChargeConduit,
                    IconBase + "skill_armada_railgun_beam", "#36F2FF", "#FFE078",
                    energy: 26f, cd: 4.2f, dur: 0f, dmg: 3.15f, range: 1150f, proj: 1, rad: 38f, ignoresShield: true,
                    pPt: new[] { "Carga dos 3 Anéis", "Arco Magnético", "Lança Supernova", "Dissipação" },
                    pEn: new[] { "3-Ring Charge", "Magnetic Arc", "Supernova Lance", "Heat Vent" }),
                Mk("anu_rg_overcharge", 2, "Anéis de Sobrecarga", "Overcharge Rings", "CARGA+", "OVERCHARGE",
                    "Eletriza os anéis aceleradores do canhão: +55% ATK e +35% Crítico por 6s.",
                    "Electrifies the accelerator rings: +55% ATK and +35% Crit Chance for 6s.",
                    ShipUniqueSkillEffectKind.RailRingOvercharge, ShipSkillUxArchetype.RailgunChargeConduit,
                    IconBase + "skill_armada_fleet_resonance", "#FFD454", "#36F2FF",
                    energy: 24f, cd: 11.5f, dur: 6.0f, dmg: 0f, range: 0f, proj: 0, rad: 0f,
                    pPt: new[] { "Indução I", "Indução II", "Sobrecarga Total", "Descarga" },
                    pEn: new[] { "Induction I", "Induction II", "Full Overcharge", "Discharge" }),
                Mk("anu_rg_pierce", 3, "Mira Quântica Penetrante", "Quantum Armor Pierce", "CRÍTICO", "PIERCE",
                    "Calibra telemetria quântica: o próximo disparo ignora 100% do escudo e causa dano crítico garantido!",
                    "Calibrates quantum lock: next strike ignores 100% shields and guarantees a critical hit!",
                    ShipUniqueSkillEffectKind.QuantumArmorPierce, ShipSkillUxArchetype.RailgunChargeConduit,
                    LegacyIconBase + "skill_space_force_field", "#88F4FF", "#FFFFFF",
                    energy: 16f, cd: 7.0f, dur: 8.0f, dmg: 0f, range: 1200f, proj: 0, rad: 0f, ignoresShield: true,
                    pPt: new[] { "Varredura Quântica", "Brecha de Escudo", "Trava Letal", "Disparo Livre" },
                    pEn: new[] { "Quantum Scan", "Shield Breach", "Lethal Lock", "Clear Shot" }),
                Mk("anu_rg_recoil", 4, "Recuo de Dobra Tático", "Tactical Warp Recoil", "RECUO", "RECOIL",
                    "Salto reverso instantâneo de 180m para manter alcance de sniper + pulso de 35% de escudo.",
                    "Instant 180m backward warp recoil to preserve sniper range + 35% shield surge.",
                    ShipUniqueSkillEffectKind.TacticalWarpRecoil, ShipSkillUxArchetype.PhaseBlinkTachyon,
                    IconBase + "skill_armada_phase_blink", "#56E0FF", "#F5D06A",
                    energy: 18f, cd: 8.0f, dur: 2.0f, dmg: 1.2f, range: 180f, proj: 0, rad: 65f, shieldHeal: 0.35f,
                    pPt: new[] { "Vetor Reverso", "Impulso de Dobra", "Escudo Frontal", "Reenquadramento" },
                    pEn: new[] { "Reverse Vector", "Warp Impulse", "Front Shield", "Re-Acquire" })
            );

            // 4. Tempestade de Órion (2.zip / 7.jpeg) — 4 skills
            AddShip(map, "ship_anu_missile_cruiser",
                Mk("anu_mc_storm", 1, "Salva Apocalíptica (18 Mísseis)", "Apocalyptic 18-Missile Salvo", "18 MÍSSEIS", "18-SALVO",
                    "Dispara 18 mísseis teleguiados dos lançadores dorsais em arcos convergentes saturando o esquadrão inimigo!",
                    "Launches 18 homing missiles from twin dorsal pods in converging arcs saturating enemy squadrons!",
                    ShipUniqueSkillEffectKind.ApocalypticMissileBarrage, ShipSkillUxArchetype.MissileSalvoRadar,
                    IconBase + "skill_armada_missile_storm", "#FFB842", "#40E8FF",
                    energy: 30f, cd: 5.8f, dur: 0f, dmg: 2.85f, range: 940f, proj: 18, rad: 85f,
                    pPt: new[] { "Trava Múltipla", "Abertura dos 36 Tubos", "Chuva de 18 Mísseis", "Detonação em Cadeia" },
                    pEn: new[] { "Multi-Lock", "36 Pods Open", "18-Missile Rain", "Chain Detonation" }),
                Mk("anu_mc_breaker", 2, "Torpedos Quebra-Casco", "Hull-Breaker Torpedoes", "TORPEDO", "TORPEDO",
                    "Salva focada de 6 torpedos de plasma pesado contra capitânias e bosses (+50% dano em alvos grandes).",
                    "Focused volley of 6 heavy plasma torpedoes against capital ships & bosses (+50% vs bosses).",
                    ShipUniqueSkillEffectKind.ArmorBreakerSalvo, ShipSkillUxArchetype.MissileSalvoRadar,
                    LegacyIconBase + "skill_space_missile_salvo", "#FF8636", "#FFE066",
                    energy: 24f, cd: 4.5f, dur: 0f, dmg: 2.55f, range: 860f, proj: 6, rad: 48f,
                    pPt: new[] { "Trava Capital", "Ignição Pesada", "Impacto Perfurante", "Fenda de Casco" },
                    pEn: new[] { "Capital Lock", "Heavy Ignition", "Piercing Impact", "Hull Breach" }),
                Mk("anu_mc_pds", 3, "Cortina Antimíssil", "Anti-Missile Screen", "CORTINA", "POINT-DEF",
                    "Ativa rede defensiva de 360° pelo astrolábio frontal: 60% de redução de dano e +30% escudo por 5s.",
                    "Activates 360° bow astrolabe defense grid: 60% damage reduction and +30% shield for 5s.",
                    ShipUniqueSkillEffectKind.PointDefenseScreen, ShipSkillUxArchetype.ArmillaryShieldHalo,
                    IconBase + "skill_armada_armillary_aegis", "#46E4FF", "#F2CA66",
                    energy: 20f, cd: 9.5f, dur: 5.0f, dmg: 0f, range: 120f, proj: 0, rad: 120f, shieldHeal: 0.30f,
                    pPt: new[] { "Varredura Radar", "Cortina Laser", "Interceptação Ativa", "Perímetro Limpo" },
                    pEn: new[] { "Radar Sweep", "Laser Curtain", "Active Intercept", "Clear Perimeter" }),
                Mk("anu_mc_mines", 4, "Campo de Minas Cósmicas", "Cosmic Mine Cluster", "MINAS×3", "MINES×3",
                    "Semeia 3 minas gravitacionais simultâneas que explodem em singularidade cromática ao contato!",
                    "Deploys 3 gravitational mines at once detonating in chromatic singularity blasts on contact!",
                    ShipUniqueSkillEffectKind.OrbitalMineCluster, ShipSkillUxArchetype.MissileSalvoRadar,
                    LegacyIconBase + "skill_space_cosmic_mine", "#C86AFF", "#FF5A78",
                    energy: 26f, cd: 8.5f, dur: 0f, dmg: 2.40f, range: 220f, proj: 3, rad: 70f,
                    pPt: new[] { "Armamento Triplo", "Dispersão Orbital", "Campo Armado", "Ruptura" },
                    pEn: new[] { "Triple Arm", "Orbital Spread", "Field Armed", "Rupture" })
            );

            // 5. Ziggurat de Núcleo (6.zip / 5.jpeg) — 5 skills
            AddShip(map, "ship_anu_ziggurat_battlecruiser",
                Mk("anu_zg_spear", 1, "Feixe Lança do Núcleo", "Core Spear Beam", "LANÇA", "SPEAR",
                    "Concentra o reator central através do anel dourado frontal num super-feixe ciano de 3,3× ATK!",
                    "Channels the central reactor through the golden bow ring into a colossal 3.3x ATK cyan beam!",
                    ShipUniqueSkillEffectKind.ZigguratCoreSpear, ShipSkillUxArchetype.ZigguratCoreRing,
                    IconBase + "skill_armada_ziggurat_core", "#3AF5FF", "#FFD85E",
                    energy: 28f, cd: 4.8f, dur: 1.4f, dmg: 3.30f, range: 980f, proj: 1, rad: 46f,
                    pPt: new[] { "Ressonância do Templo", "Giro do Anel Dourado", "Lança do Núcleo", "Eco Solar" },
                    pEn: new[] { "Temple Resonance", "Gold Ring Spin", "Core Spear", "Solar Echo" }),
                Mk("anu_zg_grav", 2, "Anel Gravitacional Dourado", "Golden Gravity Ring", "GRAVIDADE", "GRAVITY",
                    "Expande onda gravitacional de 190m a partir do anel frontal esmagando naves e puxando alvos ao centro!",
                    "Expands a 190m gravitational ring crushing ships and pulling targets into the blast center!",
                    ShipUniqueSkillEffectKind.GoldenGravityRing, ShipSkillUxArchetype.GravityCrushRings,
                    IconBase + "skill_armada_gravity_crush", "#FFD460", "#42E8FF",
                    energy: 26f, cd: 9.0f, dur: 3.5f, dmg: 2.55f, range: 460f, proj: 1, rad: 190f,
                    pPt: new[] { "Pulso do Anel", "Poço Gravitacional", "Implosão Dourada", "Onda de Choque" },
                    pEn: new[] { "Ring Pulse", "Gravity Well", "Golden Implosion", "Shockwave" }),
                Mk("anu_zg_wall", 3, "Muralha Ziggurat", "Ziggurat Bastion", "MURALHA", "BASTION",
                    "Ativa blindagem sagrada do templo: restaura 65% de escudo e reduz dano sofrido em 55% por 6,5s.",
                    "Activates sacred temple plating: restores 65% shield and reduces incoming damage by 55% for 6.5s.",
                    ShipUniqueSkillEffectKind.ZigguratFortressShield, ShipSkillUxArchetype.ArmillaryShieldHalo,
                    IconBase + "skill_armada_armillary_aegis", "#5CEBFF", "#F5CC58",
                    energy: 24f, cd: 12.0f, dur: 6.5f, dmg: 0f, range: 0f, proj: 0, rad: 0f, shieldHeal: 0.65f,
                    pPt: new[] { "Selo Ziggurat", "Paredes de Plasma", "Bastião Sagrado", "Sustentação" },
                    pEn: new[] { "Ziggurat Seal", "Plasma Walls", "Sacred Bastion", "Sustain" }),
                Mk("anu_zg_torp", 4, "Torpedos Solares", "Solar Torpedoes", "SOLARES", "TORPEDO",
                    "Lança 8 torpedos solares em arco largo que iluminam e perfuram esquadrões inimigos.",
                    "Launches 8 wide-arc solar torpedoes that pierce and scatter enemy squadrons.",
                    ShipUniqueSkillEffectKind.SolarTorpedoVolley, ShipSkillUxArchetype.MissileSalvoRadar,
                    IconBase + "skill_armada_missile_storm", "#FFC448", "#3CE6FF",
                    energy: 22f, cd: 5.5f, dur: 0f, dmg: 2.35f, range: 820f, proj: 8, rad: 54f,
                    pPt: new[] { "Baterias Abertas", "Ignição Solar", "Salva Óctupla", "Explosão Estelar" },
                    pEn: new[] { "Bays Open", "Solar Ignition", "Octo Salvo", "Star Burst" }),
                Mk("anu_zg_assault", 5, "Dobra de Assalto", "Assault Warp", "ASSALTO", "WARP-RAM",
                    "Salto ofensivo de dobra de 260m detonando uma onda de plasma ciano ao chegar no meio do inimigo!",
                    "260m offensive warp strike detonating a cyan plasma wave upon arrival amidst enemies!",
                    ShipUniqueSkillEffectKind.AssaultWarpImpact, ShipSkillUxArchetype.PhaseBlinkTachyon,
                    IconBase + "skill_armada_phase_blink", "#42F0FF", "#FFD454",
                    energy: 26f, cd: 10.5f, dur: 2.0f, dmg: 2.65f, range: 260f, proj: 1, rad: 135f,
                    pPt: new[] { "Vetor de Assalto", "Salto de Dobra", "Impacto Quântico", "Onda Expansiva" },
                    pEn: new[] { "Assault Vector", "Warp Leap", "Quantum Impact", "Blast Wave" })
            );

            // 6. Arca Planetária ANU (11.zip / PLANETARIA.jpeg) — 6 skills (Nave Suprema!)
            AddShip(map, "ship_anu_ark_planetary",
                Mk("anu_ark_cannon", 1, "Canhão Solar Primordial", "Primordial Solar Cannon", "SOLAR", "SOLAR",
                    "Super-feixe primordial disparado pela proa dupla da Arca: 3,8× ATK obliterando linhas inimigas!",
                    "Primordial super-beam fired from the Ark's twin bow: 3.8x ATK obliterating enemy lines!",
                    ShipUniqueSkillEffectKind.PrimordialSolarCannon, ShipSkillUxArchetype.PlanetaryArkCommand,
                    IconBase + "skill_armada_ziggurat_core", "#FFE168", "#3EF5FF",
                    energy: 32f, cd: 5.5f, dur: 1.6f, dmg: 3.80f, range: 1200f, proj: 1, rad: 65f, ignoresShield: true,
                    pPt: new[] { "Cúpula em Foco", "Fusão Solar", "Feixe Primordial", "Radiação Residual" },
                    pEn: new[] { "Dome Focus", "Solar Fusion", "Primordial Beam", "Afterglow" }),
                Mk("anu_ark_wing", 2, "Lançar Asa de Caças ANU", "Deploy ANU Fighter Wing", "CAÇAS×4", "WING×4",
                    "Abre os hangares laterais ciano da Arca lançando 4 Águias Solares ANU aliadas na batalha!",
                    "Opens the Ark's cyan side hangars deploying 4 allied ANU Solar Interceptors into battle!",
                    ShipUniqueSkillEffectKind.DeployAlliedFighterWing, ShipSkillUxArchetype.PlanetaryArkCommand,
                    IconBase + "skill_armada_ark_command", "#44F2FF", "#FFD75C",
                    energy: 30f, cd: 16.0f, dur: 0f, dmg: 0f, range: 300f, proj: 0, rad: 120f, spawnEscorts: 4, affectsFleet: true,
                    pPt: new[] { "Hangares Abertos", "Decolagem de Asa", "Formação de Ataque", "Supremacia Aérea" },
                    pEn: new[] { "Hangars Open", "Wing Launch", "Attack Formation", "Air Superiority" }),
                Mk("anu_ark_dome", 3, "Cúpula da Gênese Planetária", "Planetary Genesis Dome", "GÊNESE", "GENESIS",
                    "Restaura 100% do escudo, concede invulnerabilidade breve, 72% DR e cura 30% do casco de TODA a frota!",
                    "Restores 100% shields, brief invulnerability, 72% DR, and heals 30% hull across the ENTIRE fleet!",
                    ShipUniqueSkillEffectKind.PlanetaryGenesisDome, ShipSkillUxArchetype.ArmillaryShieldHalo,
                    IconBase + "skill_armada_armillary_aegis", "#62FFFF", "#FFE47A",
                    energy: 34f, cd: 15.0f, dur: 6.5f, dmg: 0f, range: 700f, proj: 0, rad: 700f, shieldHeal: 0.30f, affectsFleet: true,
                    pPt: new[] { "Pulso da Gênese", "Cúpula Planetária", "Regeneração Total", "Égide Eterna" },
                    pEn: new[] { "Genesis Pulse", "Planetary Dome", "Full Recovery", "Eternal Aegis" }),
                Mk("anu_ark_storm", 4, "Tempestade Orbital (16 Mísseis)", "Orbital Missile Storm", "TEMPESTADE", "STORM",
                    "Saturação massiva de 16 mísseis solares teleguiados atingindo todas as naves hostis no setor!",
                    "Massive saturation of 16 homing solar missiles striking hostiles across the sector!",
                    ShipUniqueSkillEffectKind.ApocalypticMissileBarrage, ShipSkillUxArchetype.MissileSalvoRadar,
                    IconBase + "skill_armada_missile_storm", "#FFB83E", "#48EFFF",
                    energy: 28f, cd: 6.5f, dur: 0f, dmg: 3.10f, range: 1050f, proj: 16, rad: 95f,
                    pPt: new[] { "Saturação Orbital", "Disparo em Arco", "Chuva Solar", "Aniquilação" },
                    pEn: new[] { "Orbital Lock", "Arc Launch", "Solar Rain", "Annihilation" }),
                Mk("anu_ark_resonance", 5, "Ressonância Soberana da Frota", "Sovereign Fleet Resonance", "FROTA+50%", "BUFF+50%",
                    "Irradia o poder do Ziggurat para TODAS as naves aliadas: +50% dano e +30% velocidade por 9 segundos!",
                    "Broadcasts Ziggurat power to ALL allied ships: +50% damage and +30% speed for 9 seconds!",
                    ShipUniqueSkillEffectKind.SovereignFleetResonance, ShipSkillUxArchetype.FleetResonanceBeacon,
                    IconBase + "skill_armada_fleet_resonance", "#FFD958", "#42F4FF",
                    energy: 26f, cd: 14.0f, dur: 9.0f, dmg: 0f, range: 900f, proj: 0, rad: 900f, fleetBuff: 1.50f, affectsFleet: true,
                    pPt: new[] { "Selo Soberano", "Vínculo de Frota", "Sobrecarga Coletiva", "Triunfo de ANU" },
                    pEn: new[] { "Sovereign Seal", "Fleet Link", "Collective Overdrive", "ANU Triumph" }),
                Mk("anu_ark_surge", 6, "Salto Quântico de Armada", "Armada Quantum Surge", "ARMADA", "SURGE",
                    "Recarrega 100% da energia, +50% velocidade, +30% escudo e impulsiona toda a frota para o avanço!",
                    "Recharges 100% energy, +50% speed, +30% shield, and propels the entire fleet forward!",
                    ShipUniqueSkillEffectKind.ArmadaQuantumSurge, ShipSkillUxArchetype.PhaseBlinkTachyon,
                    IconBase + "skill_armada_phase_blink", "#50E8FF", "#FFE168",
                    energy: 0f, cd: 16.0f, dur: 6.0f, dmg: 1.8f, range: 600f, proj: 0, rad: 220f, shieldHeal: 0.30f, fleetBuff: 1.28f, affectsFleet: true,
                    pPt: new[] { "Reator Quântico", "Onda de Impulso", "Avanço de Armada", "Velocidade Estelar" },
                    pEn: new[] { "Quantum Core", "Impulse Wave", "Armada Advance", "Star Velocity" })
            );

            // =========================================================================
            // 5 NOVAS NAVES — ARMADA ARCONTE ABISSAL (Google Drive NAVES Pack)
            // =========================================================================

            // 7. Foice do Vazio (CAÇA ARCON.glb / 10.jpeg) — 2 skills
            AddShip(map, "ship_archon_void_scythe",
                Mk("arc_vs_slash", 1, "Corte de Lâmina Carmesim", "Crimson Scythe Slash", "FOICE", "SCYTHE",
                    "Asas em meia-lua disparam ondas cortantes de energia magenta que rasgam cascos em 2,1× ATK!",
                    "Crescent scythe wings unleash slicing magenta energy waves ripping hulls for 2.1x ATK!",
                    ShipUniqueSkillEffectKind.VoidScytheSlash, ShipSkillUxArchetype.VoidScytheSlashArc,
                    IconBase + "skill_armada_void_scythe", "#FF3888", "#A855FF",
                    energy: 15f, cd: 2.3f, dur: 0f, dmg: 2.10f, range: 600f, proj: 2, rad: 34f,
                    pPt: new[] { "Lâminas Acesas", "Arco da Foice", "Corte Carmesim", "Eco do Vazio" },
                    pEn: new[] { "Blades Lit", "Scythe Arc", "Crimson Slash", "Void Echo" }),
                Mk("arc_vs_blink", 2, "Salto da Fenda Abissal", "Abyssal Rift Blink", "FENDA", "RIFT",
                    "Rasga uma micro-fenda pelo núcleo dorsal, teleportando com invulnerabilidade e +25% crítico!",
                    "Tears a micro-rift through the dorsal core, blinking with invulnerability and +25% crit!",
                    ShipUniqueSkillEffectKind.AbyssalRiftBlink, ShipSkillUxArchetype.VoidScytheSlashArc,
                    IconBase + "skill_armada_phase_blink", "#C44AFF", "#FF3878",
                    energy: 18f, cd: 5.2f, dur: 1.8f, dmg: 1.35f, range: 190f, proj: 0, rad: 55f,
                    pPt: new[] { "Núcleo Negro", "Rasgo Espacial", "Emboscada", "Saída da Fenda" },
                    pEn: new[] { "Dark Core", "Space Tear", "Ambush", "Rift Exit" })
            );

            // 8. Lança-Relâmpago Catedral (7.zip / 8.jpeg) — 3 skills
            AddShip(map, "ship_archon_lightning_lance",
                Mk("arc_ll_chain", 1, "Relâmpago Catódico em Cadeia", "Cathodic Chain Lightning", "CADEIA", "CHAIN",
                    "Pinças frontais disparam relâmpagos carmesim que saltam automaticamente entre até 5 naves inimigas!",
                    "Bow prongs fire crimson lightning jumping automatically across up to 5 enemy ships!",
                    ShipUniqueSkillEffectKind.ArchonChainLightning, ShipSkillUxArchetype.ArchonTeslaConduit,
                    IconBase + "skill_armada_tesla_lance", "#FF3C82", "#D060FF",
                    energy: 24f, cd: 3.8f, dur: 0f, dmg: 2.65f, range: 940f, proj: 5, rad: 180f,
                    pPt: new[] { "Carga nas Pinças", "Arco Catódico", "Salto em 5 Alvos", "Sobretensão" },
                    pEn: new[] { "Prong Charge", "Cathodic Arc", "5-Target Chain", "Overvoltage" }),
                Mk("arc_ll_emp", 2, "Pinça de Sobrecarga PEM", "EMP Prong Disruptor", "PEM", "EMP",
                    "Detona pulso eletromagnético de 175m que drena escudos hostis e ignora blindagem.",
                    "Detonates a 175m EMP blast stripping hostile shields and piercing armor.",
                    ShipUniqueSkillEffectKind.EmpProngDisruptor, ShipSkillUxArchetype.ArchonTeslaConduit,
                    IconBase + "skill_armada_tesla_lance", "#E848FF", "#FF4066",
                    energy: 26f, cd: 8.5f, dur: 0f, dmg: 2.35f, range: 760f, proj: 1, rad: 175f, ignoresShield: true,
                    pPt: new[] { "Bobina Catedral", "Pulso PEM", "Quebra de Escudo", "Estática Morta" },
                    pEn: new[] { "Cathedral Coil", "EMP Pulse", "Shield Shatter", "Dead Static" }),
                Mk("arc_ll_veil", 3, "Véu de Estática Gótica", "Gothic Static Veil", "VÉU", "VEIL",
                    "Envolve o casco em gaiola de raios magenta: +40% escudo, 42% DR e devolve dano elétrico por 5s!",
                    "Wraps the hull in a magenta lightning cage: +40% shield, 42% DR, and reflects arc damage for 5s!",
                    ShipUniqueSkillEffectKind.StaticCathedralVeil, ShipSkillUxArchetype.ArchonTeslaConduit,
                    IconBase + "skill_armada_singularity_vortex", "#B450FF", "#FF4488",
                    energy: 22f, cd: 10.0f, dur: 5.0f, dmg: 0.9f, range: 130f, proj: 0, rad: 130f, shieldHeal: 0.40f,
                    pPt: new[] { "Gaiola Elétrica", "Barreira Gótica", "Retorno de Arco", "Descarga" },
                    pEn: new[] { "Lightning Cage", "Gothic Barrier", "Arc Return", "Discharge" })
            );

            // 9. Dreadnought de Cerco Catedral (1.zip / 9.jpeg) — 4 skills
            AddShip(map, "ship_archon_siege_dreadnought",
                Mk("arc_sd_artillery", 1, "Artilharia Dupla Carmesim", "Twin Crimson Artillery", "CERCO", "SIEGE",
                    "Os dois super-canhões dorsais disparam salvas explosivas rubi de alto impacto em área!",
                    "Twin dorsal super-cannons unleash high-impact ruby plasma siege shells with AoE blast!",
                    ShipUniqueSkillEffectKind.TwinCathedralArtillery, ShipSkillUxArchetype.CathedralArtilleryLock,
                    IconBase + "skill_armada_cathedral_siege", "#FF365E", "#FFB050",
                    energy: 28f, cd: 4.5f, dur: 0f, dmg: 3.10f, range: 1020f, proj: 4, rad: 95f,
                    pPt: new[] { "Elevação Dupla", "Ignição Rubi", "Bombardeio de Cerco", "Cratera de Plasma" },
                    pEn: new[] { "Twin Elevation", "Ruby Ignition", "Siege Bombardment", "Plasma Blast" }),
                Mk("arc_sd_jaw", 2, "Mandíbula Trituradora", "Devourer Jaw Beam", "MANDÍBULA", "JAW",
                    "Dispara raio frontal devastador direto das presas blindadas da proa (3,0× ATK)!",
                    "Fires a devastating forward beam straight from the armored bow fangs (3.0x ATK)!",
                    ShipUniqueSkillEffectKind.DevourerJawBeam, ShipSkillUxArchetype.CathedralArtilleryLock,
                    IconBase + "skill_armada_singularity_vortex", "#FF2E63", "#C842FF",
                    energy: 26f, cd: 5.2f, dur: 1.2f, dmg: 3.00f, range: 860f, proj: 1, rad: 42f,
                    pPt: new[] { "Presas Abertas", "Núcleo Carmesim", "Feixe Triturador", "Braseiro" },
                    pEn: new[] { "Jaws Open", "Crimson Core", "Crushing Beam", "Ember" }),
                Mk("arc_sd_bastion", 3, "Armadura Gótica Inabalável", "Gothic Bastion Armor", "BASTIÃO", "BASTION",
                    "Reforça o casco catedral: cura 32% de casco e reduz todo dano sofrido em 52% por 7s!",
                    "Reinforces cathedral hull: repairs 32% hull and reduces all incoming damage by 52% for 7s!",
                    ShipUniqueSkillEffectKind.GothicBastionArmor, ShipSkillUxArchetype.CathedralArtilleryLock,
                    IconBase + "skill_armada_nanite_repair", "#FF7852", "#D4A056",
                    energy: 24f, cd: 12.5f, dur: 7.0f, dmg: 0f, range: 0f, proj: 0, rad: 0f, shieldHeal: 0.32f,
                    pPt: new[] { "Placas Seladas", "Fortaleza Gótica", "Reparo Pesado", "Inabalável" },
                    pEn: new[] { "Plates Sealed", "Gothic Fortress", "Heavy Repair", "Unbreakable" }),
                Mk("arc_sd_barrage", 4, "Barragem Incendiária", "Incendiary Barrage", "BARRAGEM", "BARRAGE",
                    "Chuva de 10 foguetes incendiários de cerco cobrindo todo o flanco inimigo!",
                    "Rain of 10 incendiary siege rockets blanketing the entire enemy flank!",
                    ShipUniqueSkillEffectKind.ApocalypticMissileBarrage, ShipSkillUxArchetype.MissileSalvoRadar,
                    IconBase + "skill_armada_missile_storm", "#FF4848", "#FFA83E",
                    energy: 26f, cd: 6.8f, dur: 0f, dmg: 2.55f, range: 900f, proj: 10, rad: 75f,
                    pPt: new[] { "Baterias Laterais", "Fogo Incendiário", "Chuva Rubi", "Chamas no Vazio" },
                    pEn: new[] { "Broadside Bays", "Incendiary Fire", "Ruby Rain", "Void Flames" })
            );

            // 10. Leviatã da Singularidade (5.zip / 4.jpeg) — 5 skills
            AddShip(map, "ship_archon_singularity_leviathan",
                Mk("arc_sl_vortex", 1, "Vórtice de Singularidade", "Singularity Vortex", "VÓRTICE", "VORTEX",
                    "Libera um Buraco Negro do núcleo central puxando naves num raio de 230m e esmagando seus cascos!",
                    "Unleashes a Black Hole from the central core pulling ships within 230m and crushing their hulls!",
                    ShipUniqueSkillEffectKind.SingularityBlackHoleVortex, ShipSkillUxArchetype.SingularityEventHorizon,
                    IconBase + "skill_armada_singularity_vortex", "#E038FF", "#FF2468",
                    energy: 32f, cd: 8.5f, dur: 4.5f, dmg: 3.40f, range: 780f, proj: 1, rad: 230f,
                    pPt: new[] { "Horizonte Aberto", "Sucção Gravitacional", "Vórtice Devorador", "Colapso" },
                    pEn: new[] { "Horizon Open", "Gravity Pull", "Devouring Vortex", "Collapse" }),
                Mk("arc_sl_jaw", 2, "Canhão Mandíbula do Abismo", "Abyssal Jaw Cannon", "ABISMO", "ABYSS",
                    "Feixe penetrante carmesim-negro disparado pela boca armada do Leviatã (3,2× ATK, ignora escudo)!",
                    "Piercing crimson-dark beam fired from the Leviathan's fanged maw (3.2x ATK, pierces shields)!",
                    ShipUniqueSkillEffectKind.DevourerJawBeam, ShipSkillUxArchetype.SingularityEventHorizon,
                    IconBase + "skill_armada_cathedral_siege", "#FF265C", "#B83BFF",
                    energy: 26f, cd: 4.8f, dur: 1.3f, dmg: 3.20f, range: 960f, proj: 1, rad: 46f, ignoresShield: true,
                    pPt: new[] { "Mandíbula Aberta", "Matéria Negra", "Feixe do Abismo", "Dissipação" },
                    pEn: new[] { "Maw Open", "Dark Matter", "Abyssal Beam", "Dissipation" }),
                Mk("arc_sl_siphon", 3, "Dreno Gravitacional", "Gravity Shield Siphon", "DRENO", "SIPHON",
                    "Suga energia de escudo das naves em 210m convertendo em +50% escudo e +22% casco próprio!",
                    "Siphons shield energy from ships within 210m converting into +50% shield and +22% self hull!",
                    ShipUniqueSkillEffectKind.GravityShieldSiphon, ShipSkillUxArchetype.GravityCrushRings,
                    IconBase + "skill_armada_gravity_crush", "#D852FF", "#FF3E88",
                    energy: 22f, cd: 10.5f, dur: 0f, dmg: 1.95f, range: 210f, proj: 0, rad: 210f, shieldHeal: 0.50f,
                    pPt: new[] { "Campo de Sucção", "Dreno de Escudo", "Absorção", "Casco Fortalecido" },
                    pEn: new[] { "Siphon Field", "Shield Drain", "Absorption", "Hull Fortified" }),
                Mk("arc_sl_shock", 4, "Onda de Choque Entrópica", "Entropic Shockwave", "ENTROPIA", "ENTROPY",
                    "Pulso esférico magenta de 190m que arremessa caças inimigos e aplica dano entrópico massivo.",
                    "190m magenta spherical pulse knocking back enemy fighters and dealing massive entropic damage.",
                    ShipUniqueSkillEffectKind.EntropicShockwave, ShipSkillUxArchetype.SingularityEventHorizon,
                    IconBase + "skill_armada_tesla_lance", "#FF42A8", "#9D42FF",
                    energy: 24f, cd: 7.5f, dur: 0f, dmg: 2.50f, range: 190f, proj: 0, rad: 190f,
                    pPt: new[] { "Compressão", "Pulso Entrópico", "Repulsão Radial", "Silêncio" },
                    pEn: new[] { "Compression", "Entropic Pulse", "Radial Knockback", "Silence" }),
                Mk("arc_sl_warp", 5, "Salto Abissal", "Abyssal Warp Jump", "SALTO", "WARP",
                    "Atravessa a singularidade teleportando 240m e detonando uma onda magenta na saída!",
                    "Steps through the singularity warping 240m and detonating a magenta shockwave on arrival!",
                    ShipUniqueSkillEffectKind.AssaultWarpImpact, ShipSkillUxArchetype.PhaseBlinkTachyon,
                    IconBase + "skill_armada_phase_blink", "#C446FF", "#FF3070",
                    energy: 24f, cd: 10.0f, dur: 2.0f, dmg: 2.45f, range: 240f, proj: 1, rad: 130f,
                    pPt: new[] { "Fenda Aberta", "Trânsito Abissal", "Emergência", "Onda Carmesim" },
                    pEn: new[] { "Rift Open", "Abyssal Transit", "Emergence", "Crimson Wave" })
            );

            // 11. Devorador de Mundos Arconte (10.zip / PLANETARIO ARCO.jpeg) — 6 skills (Fortaleza Planetária Mítica!)
            AddShip(map, "ship_archon_world_eater",
                Mk("arc_we_spears", 1, "5 Lanças de Relâmpago Abissal", "Five Abyssal Lightning Spears", "5 LANÇAS", "5 SPEARS",
                    "As 5 lanças gravitacionais da fissura frontal disparam simultaneamente raios roxo-carmesim (3,9× ATK)!",
                    "All 5 frontal fissure spears fire simultaneous violet-crimson lightning lances (3.9x ATK)!",
                    ShipUniqueSkillEffectKind.FiveAbyssalSpears, ShipSkillUxArchetype.WorldEaterCataclysm,
                    IconBase + "skill_armada_world_eater", "#FF3078", "#B848FF",
                    energy: 32f, cd: 5.0f, dur: 0f, dmg: 3.90f, range: 1180f, proj: 5, rad: 70f, ignoresShield: true,
                    pPt: new[] { "5 Lanças Alinhadas", "Fissura em Ignição", "Descarga Quíntupla", "Clima do Abismo" },
                    pEn: new[] { "5 Spears Aligned", "Fissure Ignition", "Quintuple Discharge", "Abyssal Aftershock" }),
                Mk("arc_we_rupture", 2, "Ruptura Tectônica Planetária", "Planetary Tectonic Rupture", "RUPTURA", "RUPTURE",
                    "O núcleo planetário explode em tempestade tectônica de 270m devastando todas as frotas ao redor!",
                    "The planetary core erupts in a 270m tectonic storm devastating all surrounding fleets!",
                    ShipUniqueSkillEffectKind.PlanetaryTectonicRupture, ShipSkillUxArchetype.WorldEaterCataclysm,
                    IconBase + "skill_armada_world_eater", "#FF5630", "#D038FF",
                    energy: 34f, cd: 9.5f, dur: 0f, dmg: 3.70f, range: 270f, proj: 1, rad: 270f,
                    pPt: new[] { "Fissuras Abertas", "Magma Estelar", "Ruptura Planetária", "Cinzas Cósmicas" },
                    pEn: new[] { "Fissures Open", "Stellar Magma", "Planetary Rupture", "Cosmic Ash" }),
                Mk("arc_we_rings", 3, "Anéis Gravitacionais de Esmagamento", "Crushing Gravity Rings", "ANÉIS", "CRUSH",
                    "Os anéis cruzados giram em hiper-gravidade puxando e esmagando inimigos em 240m!",
                    "Crossed planetary rings spin into hyper-gravity pulling and crushing foes within 240m!",
                    ShipUniqueSkillEffectKind.CrushingGravityRings, ShipSkillUxArchetype.GravityCrushRings,
                    IconBase + "skill_armada_gravity_crush", "#D84CFF", "#FF9844",
                    energy: 28f, cd: 8.5f, dur: 4.0f, dmg: 2.95f, range: 640f, proj: 1, rad: 240f,
                    pPt: new[] { "Rotação Cruzada", "Hiper-Gravidade", "Esmagamento", "Implosão" },
                    pEn: new[] { "Cross Rotation", "Hyper-Gravity", "Crush Phase", "Implosion" }),
                Mk("arc_we_swarm", 4, "Convocar Enxame de Foices", "Summon Void Scythe Swarm", "ENXAME×5", "SWARM×5",
                    "Libera 5 Caças Foice do Vazio das catacumbas orbitais para caçar a frota adversária!",
                    "Releases 5 Void Scythe fighters from orbital catacombs to hunt down opposing fleets!",
                    ShipUniqueSkillEffectKind.SummonVoidScytheSwarm, ShipSkillUxArchetype.VoidScytheSlashArc,
                    IconBase + "skill_armada_void_scythe", "#C442FF", "#FF3468",
                    energy: 30f, cd: 16.0f, dur: 0f, dmg: 0f, range: 350f, proj: 0, rad: 150f, spawnEscorts: 5, affectsFleet: true,
                    pPt: new[] { "Catacumbas Abertas", "Enxame Liberado", "Caça em Matilha", "Cerco Total" },
                    pEn: new[] { "Catacombs Open", "Swarm Released", "Pack Hunt", "Total Siege" }),
                Mk("arc_we_core", 5, "Núcleo de Antimatéria", "Antimatter Core Shield", "NÚCLEO", "CORE",
                    "Regenera 100% do escudo, cura 35% do casco, recarrega energia e concede 65% DR + +25% ATK!",
                    "Restores 100% shield, repairs 35% hull, refills energy, and grants 65% DR + 25% ATK!",
                    ShipUniqueSkillEffectKind.AntimatterCoreShield, ShipSkillUxArchetype.SingularityEventHorizon,
                    IconBase + "skill_armada_singularity_vortex", "#FF3C8A", "#9D54FF",
                    energy: 0f, cd: 15.0f, dur: 7.0f, dmg: 0f, range: 0f, proj: 0, rad: 0f, shieldHeal: 0.35f,
                    pPt: new[] { "Inversão de Núcleo", "Escudo Antimatéria", "Sobrecarga", "Imortalidade" },
                    pEn: new[] { "Core Inversion", "Antimatter Shield", "Overcharge", "Undying" }),
                Mk("arc_we_omega", 6, "Colapso Estelar Ômega", "Omega Stellar Collapse", "ÔMEGA", "OMEGA",
                    "Cataclismo supremo: buraco negro + tempestade de relâmpagos atingindo TODOS os inimigos em 420m (4,5× ATK)!",
                    "Supreme cataclysm: black hole + lightning storm striking ALL enemies within 420m (4.5x ATK)!",
                    ShipUniqueSkillEffectKind.OmegaStellarCollapse, ShipSkillUxArchetype.WorldEaterCataclysm,
                    IconBase + "skill_armada_world_eater", "#FF2460", "#FFE066",
                    energy: 42f, cd: 18.0f, dur: 5.0f, dmg: 4.50f, range: 900f, proj: 8, rad: 420f, ignoresShield: true,
                    pPt: new[] { "Selo Ômega", "Colapso Gravitacional", "Tempestade Final", "Fim dos Mundos" },
                    pEn: new[] { "Omega Seal", "Gravity Collapse", "Final Storm", "World's End" })
            );

            // =========================================================================
            // 8 NAVES CLÁSSICAS EXISTENTES (todas garantidas com 2 a 5 habilidades únicas!)
            // =========================================================================
            AddShip(map, PlayableShipCatalog.DefaultShipId, // ship_falcon_light — 2 skills
                Mk("cl_fl_burst", 1, "Canhões Gêmeos Falcão", "Falcon Twin Cannons", "GÊMEOS", "TWIN",
                    "Rajada rápida de laser tático do caça leve de reconhecimento.",
                    "Rapid tactical laser burst from the light recon starfighter.",
                    ShipUniqueSkillEffectKind.SolarTwinBurst, ShipSkillUxArchetype.SolarInterceptorPrism,
                    LegacyIconBase + "skill_space_laser_twin", "#38E0FF", "#88F4FF",
                    energy: 12f, cd: 1.8f, dur: 0f, dmg: 1.55f, range: 560f, proj: 3, rad: 14f,
                    pPt: new[] { "Mira Leve", "Disparo Duplo", "Rajada", "Livre" },
                    pEn: new[] { "Light Lock", "Twin Shot", "Burst", "Clear" }),
                Mk("cl_fl_dash", 2, "Propulsão Evasiva", "Evasive Thruster", "IMPULSO", "BOOST",
                    "Impulso imediato de pós-queima: +45% velocidade e manobra evasiva por 3,5s.",
                    "Immediate afterburner surge: +45% speed and evasive boost for 3.5s.",
                    ShipUniqueSkillEffectKind.SolarAfterburnerOverdrive, ShipSkillUxArchetype.PhaseBlinkTachyon,
                    LegacyIconBase + "skill_space_warp_surge", "#4CE8FF", "#FFD866",
                    energy: 16f, cd: 6.5f, dur: 3.5f, dmg: 0f, range: 0f, proj: 0, rad: 0f,
                    pPt: new[] { "Ignição", "Aceleração", "Velocidade Máx", "Estável" },
                    pEn: new[] { "Ignition", "Accel", "Max Speed", "Stable" })
            );

            AddShip(map, PlayableShipCatalog.SovereignShipId, // ship_sovereign_cosmic — 5 skills
                Mk("cl_sv_laser", 1, "Laser Duplo ANU", "ANU Twin Laser", "LASER", "LASER",
                    "Rajada de plasma soberano pelos canhões gêmeos da Nave-Mãe.",
                    "Sovereign plasma volley from the Mothership twin cannons.",
                    ShipUniqueSkillEffectKind.SolarTwinBurst, ShipSkillUxArchetype.SolarInterceptorPrism,
                    LegacyIconBase + "skill_space_laser_twin", "#36E4FF", "#FFD75E",
                    energy: 14f, cd: 2.0f, dur: 0f, dmg: 1.75f, range: 680f, proj: 4, rad: 18f,
                    pPt: new[] { "Alinhamento", "Descarga Dupla", "Impacto", "Pronto" },
                    pEn: new[] { "Align", "Twin Fire", "Impact", "Ready" }),
                Mk("cl_sv_missile", 2, "Salva de Mísseis Táticos", "Tactical Missile Salvo", "MÍSSEIS", "MISSILES",
                    "Dispara 6 mísseis teleguiados com cauda de cometa contra o alvo travado.",
                    "Launches 6 homing comet-trail missiles at the locked target.",
                    ShipUniqueSkillEffectKind.ArmorBreakerSalvo, ShipSkillUxArchetype.MissileSalvoRadar,
                    LegacyIconBase + "skill_space_missile_salvo", "#FFB83E", "#38E4FF",
                    energy: 24f, cd: 4.5f, dur: 0f, dmg: 2.35f, range: 820f, proj: 6, rad: 42f,
                    pPt: new[] { "Trava", "Salva", "Rastreio", "Explosão" },
                    pEn: new[] { "Lock", "Salvo", "Track", "Blast" }),
                Mk("cl_sv_shield", 3, "Campo de Força Merkaba", "Merkaba Force Field", "ESCUDO", "SHIELD",
                    "Restaura 50% do escudo e cria cúpula de geometria sagrada reduzindo 45% do dano!",
                    "Restores 50% shields and projects a sacred geometry dome reducing damage by 45%!",
                    ShipUniqueSkillEffectKind.ArmillaryFleetShield, ShipSkillUxArchetype.ArmillaryShieldHalo,
                    LegacyIconBase + "skill_space_force_field", "#46F2FF", "#FFD868",
                    energy: 24f, cd: 9.5f, dur: 5.5f, dmg: 0f, range: 350f, proj: 0, rad: 350f, shieldHeal: 0.50f, affectsFleet: true,
                    pPt: new[] { "Merkaba", "Domo Aegis", "Sustentação", "Estável" },
                    pEn: new[] { "Merkaba", "Aegis Dome", "Sustain", "Stable" }),
                Mk("cl_sv_regen", 4, "Pulso IA Regenerativa", "Regen AI Pulse", "NANITES", "REGEN",
                    "Cura 25% do casco próprio e da escolta aliada com enxame de nanites.",
                    "Repairs 25% hull of self and allied escorts via nanite swarm.",
                    ShipUniqueSkillEffectKind.FleetNaniteRepairWave, ShipSkillUxArchetype.NaniteRepairMatrix,
                    LegacyIconBase + "skill_space_regen_ai", "#4EFFAC", "#42E8FF",
                    energy: 18f, cd: 12.5f, dur: 4.5f, dmg: 0f, range: 420f, proj: 0, rad: 420f, shieldHeal: 0.25f, affectsFleet: true,
                    pPt: new[] { "Diagnóstico IA", "Enxame", "Reparo", "Online" },
                    pEn: new[] { "AI Scan", "Swarm", "Repair", "Online" }),
                Mk("cl_sv_mine", 5, "Minas Cósmicas", "Cosmic Mines", "MINAS", "MINES",
                    "Lança 3 minas cósmicas gravitacionais no setor de combate.",
                    "Deploys 3 gravitational cosmic mines across the combat zone.",
                    ShipUniqueSkillEffectKind.OrbitalMineCluster, ShipSkillUxArchetype.MissileSalvoRadar,
                    LegacyIconBase + "skill_space_cosmic_mine", "#C86AFF", "#FF5478",
                    energy: 22f, cd: 7.5f, dur: 0f, dmg: 2.25f, range: 200f, proj: 3, rad: 65f,
                    pPt: new[] { "Ejeção", "Armamento", "Espera", "Detonação" },
                    pEn: new[] { "Eject", "Arming", "Standby", "Detonate" })
            );

            AddShip(map, "ship_vyper_t1",
                Mk("cl_v1_burst", 1, "Rajada Víbora", "Vyper Burst", "RAJADA", "BURST",
                    "3 disparos ultravelozes otimizados para dogfight contra caças.",
                    "3 high-velocity bursts tuned for fighter dogfights.",
                    ShipUniqueSkillEffectKind.SolarTwinBurst, ShipSkillUxArchetype.SolarInterceptorPrism,
                    IconBase + "skill_armada_solar_interceptor", "#42E8FF", "#84F4FF",
                    energy: 13f, cd: 1.9f, dur: 0f, dmg: 1.70f, range: 600f, proj: 3, rad: 16f,
                    pPt: new[] { "Trava", "Disparo", "Corte", "Livre" }, pEn: new[] { "Lock", "Fire", "Cut", "Clear" }),
                Mk("cl_v1_blink", 2, "Manobra Fásica", "Phase Maneuver", "ESQUIVA", "BLINK",
                    "Salto evasivo curto com 1,5s de invulnerabilidade.",
                    "Short evasive blink with 1.5s invulnerability.",
                    ShipUniqueSkillEffectKind.PhaseBlinkDash, ShipSkillUxArchetype.PhaseBlinkTachyon,
                    IconBase + "skill_armada_phase_blink", "#6AE8FF", "#B47CFF",
                    energy: 16f, cd: 5.8f, dur: 1.5f, dmg: 0.8f, range: 150f, proj: 0, rad: 40f,
                    pPt: new[] { "Dobra", "Salto", "Esquiva", "Retorno" }, pEn: new[] { "Fold", "Blink", "Evade", "Return" })
            );

            AddShip(map, "ship_titan_t1",
                Mk("cl_t1_torp", 1, "Torpedos Titã", "Titan Torpedoes", "TORPEDO", "TORPEDO",
                    "Salva pesada de 5 torpedos anti-casco.",
                    "Heavy 5-torpedo anti-hull salvo.",
                    ShipUniqueSkillEffectKind.ArmorBreakerSalvo, ShipSkillUxArchetype.MissileSalvoRadar,
                    LegacyIconBase + "skill_space_missile_salvo", "#FFA83E", "#FF6842",
                    energy: 24f, cd: 4.6f, dur: 0f, dmg: 2.35f, range: 780f, proj: 5, rad: 46f,
                    pPt: new[] { "Carga", "Salva", "Impacto", "Recarga" }, pEn: new[] { "Load", "Salvo", "Impact", "Reload" }),
                Mk("cl_t1_mines", 2, "Campo Minado Titã", "Titan Minefield", "MINAS", "MINES",
                    "Lança 3 minas de área de alto impacto.",
                    "Drops 3 high-impact area mines.",
                    ShipUniqueSkillEffectKind.OrbitalMineCluster, ShipSkillUxArchetype.MissileSalvoRadar,
                    LegacyIconBase + "skill_space_cosmic_mine", "#C86AFF", "#FF5478",
                    energy: 22f, cd: 8.0f, dur: 0f, dmg: 2.30f, range: 200f, proj: 3, rad: 65f,
                    pPt: new[] { "Dispersão", "Armamento", "Vigia", "Explosão" }, pEn: new[] { "Spread", "Arm", "Watch", "Blast" }),
                Mk("cl_t1_shield", 3, "Blindagem Pesada", "Heavy Plating", "BLINDAGEM", "ARMOR",
                    "Restaura 50% do escudo e reduz dano em 50% por 5,5s.",
                    "Restores 50% shield and grants 50% damage reduction for 5.5s.",
                    ShipUniqueSkillEffectKind.ZigguratFortressShield, ShipSkillUxArchetype.ArmillaryShieldHalo,
                    LegacyIconBase + "skill_space_force_field", "#FFB84D", "#44E4FF",
                    energy: 22f, cd: 11.0f, dur: 5.5f, dmg: 0f, range: 0f, proj: 0, rad: 0f, shieldHeal: 0.50f,
                    pPt: new[] { "Placas", "Escudo", "Bastião", "Firme" }, pEn: new[] { "Plates", "Shield", "Bastion", "Hold" })
            );

            AddShip(map, "ship_longshot_t1",
                Mk("cl_l1_rail", 1, "Disparo Railgun T1", "Railgun Shot T1", "RAILGUN", "RAILGUN",
                    "Tiro perfurante de longo alcance atravessando escudos.",
                    "Long-range piercing rail shot penetrating shields.",
                    ShipUniqueSkillEffectKind.HyperRailgunPierce, ShipSkillUxArchetype.RailgunChargeConduit,
                    IconBase + "skill_armada_railgun_beam", "#40F2FF", "#FFE074",
                    energy: 24f, cd: 4.5f, dur: 0f, dmg: 2.75f, range: 1050f, proj: 1, rad: 30f, ignoresShield: true,
                    pPt: new[] { "Carga", "Alinhamento", "Disparo", "Eco" }, pEn: new[] { "Charge", "Align", "Fire", "Echo" }),
                Mk("cl_l1_pierce", 2, "Mira Penetrante", "Piercing Sight", "CRÍTICO", "CRIT",
                    "Garante crítico e penetração total de escudo no próximo tiro.",
                    "Guarantees crit and full shield pierce on the next shot.",
                    ShipUniqueSkillEffectKind.QuantumArmorPierce, ShipSkillUxArchetype.RailgunChargeConduit,
                    LegacyIconBase + "skill_space_force_field", "#76F4FF", "#FFFFFF",
                    energy: 16f, cd: 7.5f, dur: 7.0f, dmg: 0f, range: 1100f, proj: 0, rad: 0f, ignoresShield: true,
                    pPt: new[] { "Scan", "Brecha", "Trava", "Pronto" }, pEn: new[] { "Scan", "Breach", "Lock", "Ready" }),
                Mk("cl_l1_recoil", 3, "Recuo Tático", "Tactical Recoil", "RECUO", "RECOIL",
                    "Salto reverso de 160m + +30% escudo.",
                    "160m backward warp + 30% shield.",
                    ShipUniqueSkillEffectKind.TacticalWarpRecoil, ShipSkillUxArchetype.PhaseBlinkTachyon,
                    IconBase + "skill_armada_phase_blink", "#56E0FF", "#FFD464",
                    energy: 18f, cd: 8.5f, dur: 1.8f, dmg: 1.0f, range: 160f, proj: 0, rad: 50f, shieldHeal: 0.30f,
                    pPt: new[] { "Reverso", "Dobra", "Escudo", "Distância" }, pEn: new[] { "Reverse", "Warp", "Shield", "Range" })
            );

            AddShip(map, "ship_vyper_mk2",
                Mk("cl_v2_burst", 1, "Tempestade de Plasma Duplo", "Twin Plasma Storm", "TEMPESTADE", "STORM",
                    "5 disparos rápidos de plasma com crítico elevado.",
                    "5 rapid plasma volleys with elevated crit.",
                    ShipUniqueSkillEffectKind.SolarTwinBurst, ShipSkillUxArchetype.SolarInterceptorPrism,
                    IconBase + "skill_armada_solar_interceptor", "#38F0FF", "#B07CFF",
                    energy: 15f, cd: 2.0f, dur: 0f, dmg: 2.05f, range: 640f, proj: 5, rad: 18f,
                    pPt: new[] { "Carga", "Rajada", "Impacto", "Livre" }, pEn: new[] { "Charge", "Volley", "Hit", "Clear" }),
                Mk("cl_v2_blink", 2, "Salto Fásico Mk.II", "Phase Blink Mk.II", "FÁSICO", "BLINK",
                    "Salto fásico com invulnerabilidade e +25% crítico.",
                    "Phase blink with invulnerability and +25% crit.",
                    ShipUniqueSkillEffectKind.PhaseBlinkDash, ShipSkillUxArchetype.PhaseBlinkTachyon,
                    IconBase + "skill_armada_phase_blink", "#72ECFF", "#C47CFF",
                    energy: 18f, cd: 5.0f, dur: 1.8f, dmg: 1.15f, range: 180f, proj: 0, rad: 48f,
                    pPt: new[] { "Dobra", "Salto", "Vulto", "Ataque" }, pEn: new[] { "Fold", "Blink", "Phantom", "Strike" }),
                Mk("cl_v2_over", 3, "Sobrecarga de Caça", "Hunter Overdrive", "SOBRECARGA", "OVERDRIVE",
                    "+45% velocidade e +32% dano por 5s.",
                    "+45% speed and +32% damage for 5s.",
                    ShipUniqueSkillEffectKind.SolarAfterburnerOverdrive, ShipSkillUxArchetype.SolarInterceptorPrism,
                    LegacyIconBase + "skill_space_warp_surge", "#FFD65A", "#40F0FF",
                    energy: 20f, cd: 8.5f, dur: 5.0f, dmg: 0f, range: 0f, proj: 0, rad: 0f,
                    pPt: new[] { "Ignição", "Sobrecarga", "Caça", "Estável" }, pEn: new[] { "Ignite", "Overdrive", "Hunt", "Stable" })
            );

            AddShip(map, "ship_titan_mk2",
                Mk("cl_t2_torp", 1, "Chuva de Torpedos Mk.II", "Torpedo Rain Mk.II", "TORPEDOS", "TORPEDOES",
                    "Salva de 8 torpedos pesados de alto impacto.",
                    "Salvo of 8 heavy high-impact torpedoes.",
                    ShipUniqueSkillEffectKind.ArmorBreakerSalvo, ShipSkillUxArchetype.MissileSalvoRadar,
                    IconBase + "skill_armada_missile_storm", "#FFA438", "#FF5E40",
                    energy: 26f, cd: 4.8f, dur: 0f, dmg: 2.75f, range: 860f, proj: 8, rad: 56f,
                    pPt: new[] { "Trava", "Salva", "Chuva", "Impacto" }, pEn: new[] { "Lock", "Salvo", "Rain", "Impact" }),
                Mk("cl_t2_mines", 2, "Campo Minado Orbital", "Orbital Minefield", "MINAS×3", "MINES×3",
                    "Lança 3 minas gravitacionais de grande raio.",
                    "Drops 3 large-radius gravitational mines.",
                    ShipUniqueSkillEffectKind.OrbitalMineCluster, ShipSkillUxArchetype.MissileSalvoRadar,
                    LegacyIconBase + "skill_space_cosmic_mine", "#C86AFF", "#FF5478",
                    energy: 24f, cd: 7.8f, dur: 0f, dmg: 2.55f, range: 220f, proj: 3, rad: 75f,
                    pPt: new[] { "Ejeção", "Campo", "Trava", "Ruptura" }, pEn: new[] { "Eject", "Field", "Armed", "Blast" }),
                Mk("cl_t2_wall", 3, "Fortaleza de Escudo", "Shield Fortress", "FORTALEZA", "FORTRESS",
                    "+60% escudo e 55% redução de dano por 6s.",
                    "+60% shield and 55% damage reduction for 6s.",
                    ShipUniqueSkillEffectKind.ZigguratFortressShield, ShipSkillUxArchetype.ArmillaryShieldHalo,
                    IconBase + "skill_armada_armillary_aegis", "#4EEBFF", "#FFD25C",
                    energy: 24f, cd: 11.5f, dur: 6.0f, dmg: 0f, range: 0f, proj: 0, rad: 0f, shieldHeal: 0.60f,
                    pPt: new[] { "Escudo", "Bastião", "Muralha", "Firme" }, pEn: new[] { "Shield", "Bastion", "Wall", "Hold" }),
                Mk("cl_t2_nanite", 4, "Nanites de Casco", "Hull Nanites", "REPARO", "REPAIR",
                    "Repara 30% do casco próprio e da escolta próxima.",
                    "Repairs 30% hull of self and nearby escorts.",
                    ShipUniqueSkillEffectKind.FleetNaniteRepairWave, ShipSkillUxArchetype.NaniteRepairMatrix,
                    IconBase + "skill_armada_nanite_repair", "#4EFFB2", "#FFD96A",
                    energy: 22f, cd: 13.0f, dur: 4.0f, dmg: 0f, range: 420f, proj: 0, rad: 420f, shieldHeal: 0.30f, affectsFleet: true,
                    pPt: new[] { "Nanites", "Selo", "Reparo", "Inteiro" }, pEn: new[] { "Nanites", "Seal", "Repair", "Intact" })
            );

            AddShip(map, "ship_longshot_mk2",
                Mk("cl_l2_rail", 1, "Lança Railgun Supernova", "Supernova Railgun Mk.II", "SUPERNOVA", "SUPERNOVA",
                    "Feixe railgun lendário atravessando escudos e múltiplos alvos (3,35× ATK)!",
                    "Legendary railgun beam piercing shields and multiple targets (3.35x ATK)!",
                    ShipUniqueSkillEffectKind.HyperRailgunPierce, ShipSkillUxArchetype.RailgunChargeConduit,
                    IconBase + "skill_armada_railgun_beam", "#3CF5FF", "#FFE47A",
                    energy: 28f, cd: 4.2f, dur: 0f, dmg: 3.35f, range: 1200f, proj: 1, rad: 42f, ignoresShield: true,
                    pPt: new[] { "Carga Máx", "Arco", "Supernova", "Eco" }, pEn: new[] { "Max Charge", "Arc", "Supernova", "Echo" }),
                Mk("cl_l2_over", 2, "Sobrecarga Quântica", "Quantum Overcharge", "CARGA+", "OVERCHARGE",
                    "+55% ATK e +35% Crítico por 6s.",
                    "+55% ATK and +35% Crit for 6s.",
                    ShipUniqueSkillEffectKind.RailRingOvercharge, ShipSkillUxArchetype.RailgunChargeConduit,
                    IconBase + "skill_armada_fleet_resonance", "#FFD454", "#36F2FF",
                    energy: 24f, cd: 11.0f, dur: 6.0f, dmg: 0f, range: 0f, proj: 0, rad: 0f,
                    pPt: new[] { "Sintonia", "Carga", "Sobrecarga", "Estável" }, pEn: new[] { "Tune", "Charge", "Overcharge", "Stable" }),
                Mk("cl_l2_pierce", 3, "Trava Quântica Letal", "Lethal Quantum Lock", "CRÍTICO", "LETHAL",
                    "Próximo disparo ignora 100% do escudo com crítico garantido!",
                    "Next shot ignores 100% shield with guaranteed crit!",
                    ShipUniqueSkillEffectKind.QuantumArmorPierce, ShipSkillUxArchetype.RailgunChargeConduit,
                    LegacyIconBase + "skill_space_force_field", "#88F4FF", "#FFFFFF",
                    energy: 16f, cd: 6.8f, dur: 8.0f, dmg: 0f, range: 1250f, proj: 0, rad: 0f, ignoresShield: true,
                    pPt: new[] { "Scan", "Foco", "Trava", "Disparo" }, pEn: new[] { "Scan", "Focus", "Lock", "Fire" }),
                Mk("cl_l2_recoil", 4, "Dobra de Reposicionamento", "Reposition Warp", "RECUO", "WARP",
                    "Recuo quântico de 200m + +40% escudo.",
                    "200m quantum recoil + 40% shield.",
                    ShipUniqueSkillEffectKind.TacticalWarpRecoil, ShipSkillUxArchetype.PhaseBlinkTachyon,
                    IconBase + "skill_armada_phase_blink", "#56E0FF", "#F5D06A",
                    energy: 18f, cd: 7.8f, dur: 2.0f, dmg: 1.3f, range: 200f, proj: 0, rad: 70f, shieldHeal: 0.40f,
                    pPt: new[] { "Vetor", "Salto", "Escudo", "Sniper" }, pEn: new[] { "Vector", "Jump", "Shield", "Sniper" })
            );

            return map;
        }

        private static void AddShip(Dictionary<string, List<ShipUniqueSkillDefinition>> map, string shipId, params ShipUniqueSkillDefinition[] skills)
        {
            var list = new List<ShipUniqueSkillDefinition>(skills.Length);
            for (int i = 0; i < skills.Length; i++)
            {
                skills[i].ShipId = shipId;
                skills[i].KeySlot = i + 1;
                list.Add(skills[i]);
            }
            map[shipId] = list;
        }

        private static ShipUniqueSkillDefinition Mk(
            string id,
            int keySlot,
            string namePt, string nameEn,
            string shortPt, string shortEn,
            string descPt, string descEn,
            ShipUniqueSkillEffectKind kind,
            ShipSkillUxArchetype ux,
            string iconPath,
            string accentHex,
            string secondaryHex,
            float energy,
            float cd,
            float dur,
            float dmg,
            float range,
            int proj,
            float rad,
            float shieldHeal = 0f,
            float fleetBuff = 1f,
            int spawnEscorts = 0,
            bool ignoresShield = false,
            bool affectsFleet = false,
            string[] pPt = null,
            string[] pEn = null)
        {
            return new ShipUniqueSkillDefinition
            {
                SkillId = id,
                KeySlot = keySlot,
                NamePt = namePt,
                NameEn = nameEn,
                ShortTagPt = shortPt,
                ShortTagEn = shortEn,
                DescriptionPt = descPt,
                DescriptionEn = descEn,
                EffectKind = kind,
                UxArchetype = ux,
                IconResourcePath = iconPath,
                AccentHex = accentHex,
                SecondaryHex = secondaryHex,
                EnergyCost = energy,
                CooldownSeconds = cd,
                DurationSeconds = dur,
                DamageMultiplier = dmg,
                RangeMeters = range,
                ProjectileCount = proj,
                RadiusMeters = rad,
                ShieldOrHealPercent = shieldHeal,
                FleetBuffMultiplier = fleetBuff,
                SpawnEscortCount = spawnEscorts,
                IgnoresShield = ignoresShield,
                AffectsAlliedFleet = affectsFleet,
                PhaseNamesPt = pPt ?? new[] { "Início", "Carga", "Execução", "Conclusão" },
                PhaseNamesEn = pEn ?? new[] { "Start", "Charge", "Execute", "Finish" }
            };
        }
    }
}
