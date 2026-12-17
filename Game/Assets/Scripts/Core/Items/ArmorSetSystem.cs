using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Items
{
    public enum ArmorSetThresholdPreviewState
    {
        Inactive = 0,
        Active = 1,
        WillActivate = 2,
        WillDeactivate = 3
    }

    public sealed class ArmorSetThresholdBonus
    {
        public int RequiredPieces; // 2, 3 ou 5
        public string SummaryPt;
        public string SummaryEn;

        // Atributos concretos aplicados em CombatUnitState (todos os modos de combate + HUD + Poder)
        public int BonusAtk;
        public int BonusMag;
        public int BonusDef;
        public int BonusMaxHp;
        public int BonusMaxMp;
        public int BonusSpeed;
        public float BonusCritChance;
        public float BonusHitChance;
        public float BonusAttackSpeedPercent;
        public float BonusElementalResistPercent;
        public float BonusDebuffResistPercent;

        // Passivas concretas aplicadas em GearPassiveEffectsEngine (Tactical + Arena 360° + Status)
        public float PhysicalDamageTakenReduction;
        public float PhysicalDamageBonusPercent;
        public float MagicalDamageBonusPercent;
        public float CritDamageBonusPercent;
        public float DefPenetrationPercent;
        public float MDefPenetrationPercent;
        public float PercentHpRegenPerRound;
        public float PercentMpRegenPerRound;
        public float MpCostDiscountPercent;
        public float CooldownReductionPercent;
        public bool ImmuneKnockback;
    }

    public sealed class ArmorSetTotalBonuses
    {
        public int BonusAtk;
        public int BonusMag;
        public int BonusDef;
        public int BonusMaxHp;
        public int BonusMaxMp;
        public int BonusSpeed;
        public float BonusCritChance;
        public float BonusHitChance;
        public float BonusAttackSpeedPercent;
        public float BonusElementalResistPercent;
        public float BonusDebuffResistPercent;

        public float PhysicalDamageTakenReduction;
        public float PhysicalDamageBonusPercent;
        public float MagicalDamageBonusPercent;
        public float CritDamageBonusPercent;
        public float DefPenetrationPercent;
        public float MDefPenetrationPercent;
        public float PercentHpRegenPerRound;
        public float PercentMpRegenPerRound;
        public float MpCostDiscountPercent;
        public float CooldownReductionPercent;
        public bool ImmuneKnockback;

        public void Add(ArmorSetThresholdBonus t)
        {
            if (t == null) return;
            BonusAtk += t.BonusAtk;
            BonusMag += t.BonusMag;
            BonusDef += t.BonusDef;
            BonusMaxHp += t.BonusMaxHp;
            BonusMaxMp += t.BonusMaxMp;
            BonusSpeed += t.BonusSpeed;
            BonusCritChance += t.BonusCritChance;
            BonusHitChance += t.BonusHitChance;
            BonusAttackSpeedPercent += t.BonusAttackSpeedPercent;
            BonusElementalResistPercent += t.BonusElementalResistPercent;
            BonusDebuffResistPercent += t.BonusDebuffResistPercent;

            PhysicalDamageTakenReduction += t.PhysicalDamageTakenReduction;
            PhysicalDamageBonusPercent += t.PhysicalDamageBonusPercent;
            MagicalDamageBonusPercent += t.MagicalDamageBonusPercent;
            CritDamageBonusPercent += t.CritDamageBonusPercent;
            DefPenetrationPercent += t.DefPenetrationPercent;
            MDefPenetrationPercent += t.MDefPenetrationPercent;
            PercentHpRegenPerRound += t.PercentHpRegenPerRound;
            PercentMpRegenPerRound += t.PercentMpRegenPerRound;
            MpCostDiscountPercent += t.MpCostDiscountPercent;
            CooldownReductionPercent += t.CooldownReductionPercent;
            if (t.ImmuneKnockback) ImmuneKnockback = true;
        }
    }

    public struct ArmorSetSlotStatus
    {
        public EquipmentSlot Slot;
        public string SlotShortNamePt;
        public bool IsEquippedInSet;
        public bool IsCandidateSlot;
        public string EquippedItemName;
    }

    public sealed class ActiveArmorSetState
    {
        public string SetId;
        public string SetName;
        public int Tier;
        public ArmorWeightClass Archetype;
        public string ArchetypeLabelPt;
        public int EquippedPieces;
        public int TotalPieces = ArmorSetCatalog.FullSetPieceCount;
        public ArmorSetThresholdBonus TwoPiece;
        public ArmorSetThresholdBonus ThreePiece;
        public ArmorSetThresholdBonus FivePiece;
        public bool TwoPieceActive => EquippedPieces >= 2;
        public bool ThreePieceActive => EquippedPieces >= 3;
        public bool FivePieceActive => EquippedPieces >= 5;
        public readonly ArmorSetSlotStatus[] Slots = new ArmorSetSlotStatus[ArmorSetCatalog.FullSetPieceCount];
    }

    public sealed class ArmorSetCandidatePreview
    {
        public string SetId;
        public string SetName;
        public int Tier;
        public ArmorWeightClass Archetype;
        public string ArchetypeLabelPt;
        public int CurrentPieces;
        public int ProjectedPieces;
        public int TotalPieces = ArmorSetCatalog.FullSetPieceCount;
        public bool IsAlreadyEquipped;
        public ArmorSetThresholdBonus TwoPiece;
        public ArmorSetThresholdBonus ThreePiece;
        public ArmorSetThresholdBonus FivePiece;
        public ArmorSetThresholdPreviewState TwoPieceState;
        public ArmorSetThresholdPreviewState ThreePieceState;
        public ArmorSetThresholdPreviewState FivePieceState;
        public readonly ArmorSetSlotStatus[] Slots = new ArmorSetSlotStatus[ArmorSetCatalog.FullSetPieceCount];
        public readonly List<string> LostOtherSetNotes = new List<string>();
    }

    /// <summary>
    /// Catálogo oficial dos 6 Conjuntos de Armadura (Tiers 1..6) × 3 Arquétipos de Peso (Pesada / Média / Leve)
    /// com 5 peças oficiais (Cabeça, Peitoral, Luvas, Pernas, Botas) e patamares reais de 2p / 3p / 5p.
    /// Todas as 70+ peças existentes (36 peitorais por peso + 30 peças SixTier + 4 iniciais) participam dos conjuntos.
    /// </summary>
    public static class ArmorSetCatalog
    {
        public const int FullSetPieceCount = 5;

        public static readonly EquipmentSlot[] ArmorSetSlots =
        {
            EquipmentSlot.Headpiece,
            EquipmentSlot.Armor,
            EquipmentSlot.Gloves,
            EquipmentSlot.LegShinKnee,
            EquipmentSlot.Feet
        };

        public static bool IsArmorSetSlot(EquipmentSlot slot)
        {
            for (int i = 0; i < ArmorSetSlots.Length; i++)
                if (ArmorSetSlots[i] == slot) return true;
            return false;
        }

        public static string GetSlotShortNamePt(EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.Headpiece:   return "Cabeça";
                case EquipmentSlot.Armor:       return "Peitoral";
                case EquipmentSlot.Gloves:      return "Luvas";
                case EquipmentSlot.LegShinKnee: return "Pernas";
                case EquipmentSlot.Feet:        return "Botas";
                default:                        return "Peça";
            }
        }

        public static string GetArchetypeLabelPt(ArmorWeightClass archetype)
        {
            switch (archetype)
            {
                case ArmorWeightClass.Heavy: return "Pesada";
                case ArmorWeightClass.Light: return "Leve";
                default:                     return "Média";
            }
        }

        /// <summary>
        /// Determina o SetId canônico (`set_t1`..`set_t6`) de qualquer peça de armadura nos 5 espaços oficiais.
        /// </summary>
        public static string ResolveArmorSetId(ItemDefinition def)
        {
            if (def == null || !IsArmorSetSlot(def.EquipSlot))
                return null;

            if (!string.IsNullOrEmpty(def.ArmorSetId))
                return def.ArmorSetId;

            int tier = Math.Max(1, Math.Min(6, (int)def.RarityTier));
            return $"set_t{tier}";
        }

        public static int ExtractTierFromSetId(string setId)
        {
            if (string.IsNullOrEmpty(setId)) return 1;
            if (setId.StartsWith("set_t", StringComparison.OrdinalIgnoreCase) && setId.Length >= 6)
            {
                char c = setId[5];
                if (c >= '1' && c <= '6') return c - '0';
            }
            return 1;
        }

        public static string GetCanonicalTierSetName(int tier)
        {
            switch (Math.Max(1, Math.Min(6, tier)))
            {
                case 1: return "Conjunto do Explorador Orbital";
                case 2: return "Conjunto da Liga Safira";
                case 3: return "Conjunto do Arconte Quântico";
                case 4: return "Conjunto Solar de ANU";
                case 5: return "Conjunto do Horizonte de Eventos";
                case 6: return "Conjunto Primordial de ANU";
                default: return "Conjunto do Explorador Orbital";
            }
        }

        public static string ResolveSetDisplayName(int tier, ItemDefinition anchorChest)
        {
            if (anchorChest != null && !string.IsNullOrEmpty(anchorChest.Name))
            {
                string n = anchorChest.Name;
                int idxDo = n.IndexOf(" do ", StringComparison.OrdinalIgnoreCase);
                if (idxDo > 0) return "Conjunto" + n.Substring(idxDo);
                int idxDa = n.IndexOf(" da ", StringComparison.OrdinalIgnoreCase);
                if (idxDa > 0) return "Conjunto" + n.Substring(idxDa);
                int idxDas = n.IndexOf(" das ", StringComparison.OrdinalIgnoreCase);
                if (idxDas > 0) return "Conjunto" + n.Substring(idxDas);
                int idxDe = n.IndexOf(" de ", StringComparison.OrdinalIgnoreCase);
                if (idxDe > 0) return "Conjunto" + n.Substring(idxDe);
            }
            return GetCanonicalTierSetName(tier);
        }

        public static ArmorWeightClass ResolveChestArchetype(ItemDefinition chest)
        {
            if (chest == null) return ArmorWeightClass.Medium;
            if (chest.WeightClass != ArmorWeightClass.None) return chest.WeightClass;
            if (string.Equals(chest.Id, "arm_t2_couraca_safira", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(chest.Id, "arm_t4_manto_solar_anu", StringComparison.OrdinalIgnoreCase))
                return ArmorWeightClass.Heavy;
            return ArmorWeightClass.Medium;
        }

        public static void GetThresholds(
            int tier,
            ArmorWeightClass archetype,
            out ArmorSetThresholdBonus twoPiece,
            out ArmorSetThresholdBonus threePiece,
            out ArmorSetThresholdBonus fivePiece)
        {
            int idx = Math.Max(0, Math.Min(5, tier - 1));
            if (archetype == ArmorWeightClass.None) archetype = ArmorWeightClass.Medium;

            if (archetype == ArmorWeightClass.Heavy)
            {
                int[] p2Def = { 6, 12, 22, 36, 54, 78 };
                int[] p2Hp  = { 45, 95, 175, 290, 440, 640 };
                int[] p3El  = { 6, 9, 12, 16, 20, 25 };
                int[] p3Db  = { 8, 12, 16, 20, 25, 30 };
                int[] p5Red = { 8, 10, 13, 16, 20, 24 };
                int[] p5Reg = { 2, 3, 4, 5, 6, 8 };
                int[] p5Def = { 6, 12, 20, 32, 48, 68 };
                bool kb = tier >= 2;

                twoPiece = new ArmorSetThresholdBonus
                {
                    RequiredPieces = 2,
                    BonusDef = p2Def[idx],
                    BonusMaxHp = p2Hp[idx],
                    SummaryPt = $"+{p2Def[idx]} DEF e +{p2Hp[idx]} HP Máximo",
                    SummaryEn = $"+{p2Def[idx]} DEF and +{p2Hp[idx]} Max HP"
                };
                threePiece = new ArmorSetThresholdBonus
                {
                    RequiredPieces = 3,
                    BonusElementalResistPercent = p3El[idx] / 100f,
                    BonusDebuffResistPercent = p3Db[idx] / 100f,
                    SummaryPt = $"+{p3El[idx]}% Resistência Elemental e +{p3Db[idx]}% Resistência a Efeitos",
                    SummaryEn = $"+{p3El[idx]}% Elemental Resistance and +{p3Db[idx]}% Status Resistance"
                };
                fivePiece = new ArmorSetThresholdBonus
                {
                    RequiredPieces = 5,
                    BonusDef = p5Def[idx],
                    PhysicalDamageTakenReduction = p5Red[idx] / 100f,
                    PercentHpRegenPerRound = p5Reg[idx] / 100f,
                    ImmuneKnockback = kb,
                    SummaryPt = kb
                        ? $"+{p5Def[idx]} DEF, -{p5Red[idx]}% dano físico recebido, +{p5Reg[idx]}% HP/turno e firmeza contra empurrão"
                        : $"+{p5Def[idx]} DEF, -{p5Red[idx]}% dano físico recebido e +{p5Reg[idx]}% HP/turno",
                    SummaryEn = kb
                        ? $"+{p5Def[idx]} DEF, -{p5Red[idx]}% physical damage taken, +{p5Reg[idx]}% HP/turn and knockback immunity"
                        : $"+{p5Def[idx]} DEF, -{p5Red[idx]}% physical damage taken and +{p5Reg[idx]}% HP/turn"
                };
                return;
            }

            if (archetype == ArmorWeightClass.Light)
            {
                int[] p2Mag  = { 6, 12, 22, 36, 54, 78 };
                int[] p2Crit = { 4, 5, 7, 9, 11, 14 };
                int[] p3Spd  = { 1, 2, 3, 4, 5, 6 };
                int[] p3Mp   = { 30, 65, 115, 190, 290, 420 };
                int[] p5Dmg  = { 10, 14, 18, 22, 28, 35 };
                int[] p5Disc = { 8, 10, 12, 15, 18, 22 };
                int[] p5Pen  = { 8, 10, 13, 16, 20, 25 };
                int[] p5Reg  = { 2, 2, 3, 4, 5, 6 };

                twoPiece = new ArmorSetThresholdBonus
                {
                    RequiredPieces = 2,
                    BonusMag = p2Mag[idx],
                    BonusCritChance = p2Crit[idx] / 100f,
                    SummaryPt = $"+{p2Mag[idx]} MAG e +{p2Crit[idx]}% Crítico",
                    SummaryEn = $"+{p2Mag[idx]} MAG and +{p2Crit[idx]}% Crit"
                };
                threePiece = new ArmorSetThresholdBonus
                {
                    RequiredPieces = 3,
                    BonusSpeed = p3Spd[idx],
                    BonusMaxMp = p3Mp[idx],
                    SummaryPt = $"+{p3Spd[idx]} VEL e +{p3Mp[idx]} MP Máximo",
                    SummaryEn = $"+{p3Spd[idx]} SPD and +{p3Mp[idx]} Max MP"
                };
                fivePiece = new ArmorSetThresholdBonus
                {
                    RequiredPieces = 5,
                    CritDamageBonusPercent = p5Dmg[idx] / 100f,
                    MagicalDamageBonusPercent = (p5Dmg[idx] / 2) / 100f,
                    MpCostDiscountPercent = p5Disc[idx] / 100f,
                    DefPenetrationPercent = p5Pen[idx] / 100f,
                    MDefPenetrationPercent = p5Pen[idx] / 100f,
                    PercentMpRegenPerRound = p5Reg[idx] / 100f,
                    SummaryPt = $"+{p5Dmg[idx]}% dano crítico, -{p5Disc[idx]}% custo de MP, +{p5Pen[idx]}% penetração e +{p5Reg[idx]}% MP/turno",
                    SummaryEn = $"+{p5Dmg[idx]}% crit damage, -{p5Disc[idx]}% MP cost, +{p5Pen[idx]}% penetration and +{p5Reg[idx]}% MP/turn"
                };
                return;
            }

            // Medium (Equilíbrio / Tático)
            {
                int[] p2Atk  = { 5, 10, 18, 28, 42, 60 };
                int[] p2Def  = { 5, 10, 18, 28, 42, 60 };
                int[] p3El   = { 6, 9, 12, 15, 18, 22 };
                int[] p3Aspd = { 5, 7, 10, 13, 16, 20 };
                int[] p5Off  = { 6, 12, 22, 34, 50, 72 };
                int[] p5Spd  = { 1, 2, 2, 3, 4, 5 };
                int[] p5Hp   = { 40, 85, 150, 240, 340, 460 };
                int[] p5Mp   = { 25, 50, 90, 145, 210, 290 };
                int[] p5Dmg  = { 6, 8, 10, 12, 15, 18 };
                int[] p5Cdr  = { 5, 7, 9, 11, 13, 15 };

                twoPiece = new ArmorSetThresholdBonus
                {
                    RequiredPieces = 2,
                    BonusAtk = p2Atk[idx],
                    BonusDef = p2Def[idx],
                    SummaryPt = $"+{p2Atk[idx]} ATQ e +{p2Def[idx]} DEF em combate",
                    SummaryEn = $"+{p2Atk[idx]} ATK and +{p2Def[idx]} DEF in combat"
                };
                threePiece = new ArmorSetThresholdBonus
                {
                    RequiredPieces = 3,
                    BonusElementalResistPercent = p3El[idx] / 100f,
                    BonusAttackSpeedPercent = p3Aspd[idx] / 100f,
                    SummaryPt = $"+{p3El[idx]}% Resistência Elemental e +{p3Aspd[idx]}% Vel. de Ataque",
                    SummaryEn = $"+{p3El[idx]}% Elemental Resistance and +{p3Aspd[idx]}% Attack Speed"
                };
                fivePiece = new ArmorSetThresholdBonus
                {
                    RequiredPieces = 5,
                    BonusAtk = p5Off[idx],
                    BonusMag = p5Off[idx],
                    BonusSpeed = p5Spd[idx],
                    BonusMaxHp = p5Hp[idx],
                    BonusMaxMp = p5Mp[idx],
                    PhysicalDamageBonusPercent = p5Dmg[idx] / 100f,
                    MagicalDamageBonusPercent = p5Dmg[idx] / 100f,
                    CooldownReductionPercent = p5Cdr[idx] / 100f,
                    SummaryPt = $"+{p5Off[idx]} ATQ/MAG, +{p5Spd[idx]} VEL, +{p5Dmg[idx]}% dano total e -{p5Cdr[idx]}% recarga",
                    SummaryEn = $"+{p5Off[idx]} ATK/MAG, +{p5Spd[idx]} SPD, +{p5Dmg[idx]}% total damage and -{p5Cdr[idx]}% cooldown"
                };
            }
        }
    }

    /// <summary>
    /// Motor puro e determinístico de avaliação de Conjuntos de Armadura (2p / 3p / 5p):
    /// suporta múltiplos conjuntos simultâneos (ex.: 2p T2 + 3p T3), calcula bônus reais de combate
    /// e gera previews completos para Tooltips de Hover e Barra de Status ao Vivo.
    /// </summary>
    public static class ArmorSetEvaluator
    {
        public static List<ActiveArmorSetState> EvaluateAllSets(CombatUnitState unit)
        {
            if (unit == null) return new List<ActiveArmorSetState>();
            return EvaluateSetsFromSlotIds(
                unit.EquippedHeadpieceId,
                unit.EquippedArmorId,
                unit.EquippedGlovesId,
                unit.EquippedLegShinKneeId,
                unit.EquippedFeetId);
        }

        public static List<ActiveArmorSetState> EvaluateSetsFromSlotIds(
            string headId,
            string armorId,
            string glovesId,
            string legsId,
            string feetId)
        {
            var result = new List<ActiveArmorSetState>();
            string[] ids = { headId, armorId, glovesId, legsId, feetId };
            var defs = new ItemDefinition[5];
            var setIds = new string[5];
            var distinctSets = new List<string>(5);

            for (int i = 0; i < 5; i++)
            {
                if (string.IsNullOrEmpty(ids[i])) continue;
                var d = ItemCatalog.Get(ids[i]);
                if (d == null) continue;
                string sid = ArmorSetCatalog.ResolveArmorSetId(d);
                if (string.IsNullOrEmpty(sid)) continue;
                defs[i] = d;
                setIds[i] = sid;
                if (!distinctSets.Contains(sid))
                    distinctSets.Add(sid);
            }

            for (int s = 0; s < distinctSets.Count; s++)
            {
                string sid = distinctSets[s];
                int tier = ArmorSetCatalog.ExtractTierFromSetId(sid);
                ItemDefinition anchorChest = string.Equals(setIds[1], sid, StringComparison.OrdinalIgnoreCase) ? defs[1] : null;
                ArmorWeightClass archetype = ArmorSetCatalog.ResolveChestArchetype(anchorChest);
                string setName = ArmorSetCatalog.ResolveSetDisplayName(tier, anchorChest);

                ArmorSetCatalog.GetThresholds(tier, archetype, out var p2, out var p3, out var p5);
                var state = new ActiveArmorSetState
                {
                    SetId = sid,
                    SetName = setName,
                    Tier = tier,
                    Archetype = archetype,
                    ArchetypeLabelPt = ArmorSetCatalog.GetArchetypeLabelPt(archetype),
                    TwoPiece = p2,
                    ThreePiece = p3,
                    FivePiece = p5
                };

                int count = 0;
                for (int i = 0; i < 5; i++)
                {
                    bool inSet = string.Equals(setIds[i], sid, StringComparison.OrdinalIgnoreCase);
                    if (inSet) count++;
                    state.Slots[i] = new ArmorSetSlotStatus
                    {
                        Slot = ArmorSetCatalog.ArmorSetSlots[i],
                        SlotShortNamePt = ArmorSetCatalog.GetSlotShortNamePt(ArmorSetCatalog.ArmorSetSlots[i]),
                        IsEquippedInSet = inSet,
                        IsCandidateSlot = false,
                        EquippedItemName = inSet && defs[i] != null ? defs[i].Name : null
                    };
                }

                state.EquippedPieces = count;
                result.Add(state);
            }

            result.Sort((a, b) =>
            {
                int cmp = b.EquippedPieces.CompareTo(a.EquippedPieces);
                if (cmp != 0) return cmp;
                return b.Tier.CompareTo(a.Tier);
            });
            return result;
        }

        public static ArmorSetTotalBonuses ComputeTotalBonuses(CombatUnitState unit)
        {
            var total = new ArmorSetTotalBonuses();
            if (unit == null) return total;
            return ComputeTotalBonusesFromSlotIds(
                unit.EquippedHeadpieceId,
                unit.EquippedArmorId,
                unit.EquippedGlovesId,
                unit.EquippedLegShinKneeId,
                unit.EquippedFeetId);
        }

        public static ArmorSetTotalBonuses ComputeTotalBonusesFromSlotIds(
            string headId,
            string armorId,
            string glovesId,
            string legsId,
            string feetId)
        {
            var total = new ArmorSetTotalBonuses();
            var sets = EvaluateSetsFromSlotIds(headId, armorId, glovesId, legsId, feetId);
            for (int i = 0; i < sets.Count; i++)
            {
                var st = sets[i];
                if (st.TwoPieceActive) total.Add(st.TwoPiece);
                if (st.ThreePieceActive) total.Add(st.ThreePiece);
                if (st.FivePieceActive) total.Add(st.FivePiece);
            }
            return total;
        }

        public static void ApplyToGearPassives(CombatUnitState unit, GearPassiveSummary s)
        {
            if (unit == null || s == null) return;
            ApplyBonusesToGearPassives(ComputeTotalBonuses(unit), s);
        }

        public static void ApplyToGearPassivesFromSlotIds(
            string headId,
            string armorId,
            string glovesId,
            string legsId,
            string feetId,
            GearPassiveSummary s)
        {
            if (s == null) return;
            ApplyBonusesToGearPassives(ComputeTotalBonusesFromSlotIds(headId, armorId, glovesId, legsId, feetId), s);
        }

        public static void ApplyBonusesToGearPassives(ArmorSetTotalBonuses b, GearPassiveSummary s)
        {
            if (b == null || s == null) return;
            if (b.PhysicalDamageTakenReduction > 0f)
                s.PhysicalDamageTakenMult *= Math.Max(0.40f, 1.0f - b.PhysicalDamageTakenReduction);
            s.PhysicalDamageBonusPercent += b.PhysicalDamageBonusPercent;
            s.MagicalDamageBonusPercent += b.MagicalDamageBonusPercent;
            s.CritDamageBonusPercent += b.CritDamageBonusPercent;
            s.DefPenetrationPercent += b.DefPenetrationPercent;
            s.MDefPenetrationPercent += b.MDefPenetrationPercent;
            s.PercentHpRegenPerRound += b.PercentHpRegenPerRound;
            s.PercentMpRegenPerRound += b.PercentMpRegenPerRound;
            s.MpCostDiscountPercent = Math.Min(0.60f, s.MpCostDiscountPercent + b.MpCostDiscountPercent);
            s.CooldownReductionPercent = Math.Min(0.50f, s.CooldownReductionPercent + b.CooldownReductionPercent);
            if (b.ImmuneKnockback) s.ImmuneKnockback = true;
        }

        /// <summary>
        /// Calcula o delta líquido de bônus de conjunto (Projetado - Atual) ao equipar <paramref name="candidate"/>.
        /// Retorna zeros caso o candidato não seja uma peça de armadura ou já esteja equipado no espaço alvo.
        /// </summary>
        public static ArmorSetTotalBonuses ComputeProjectedBonusDelta(CombatUnitState unit, ItemDefinition candidate)
        {
            var delta = new ArmorSetTotalBonuses();
            if (unit == null || candidate == null || !ArmorSetCatalog.IsArmorSetSlot(candidate.EquipSlot))
                return delta;

            string curId = EquipmentManager.GetEquippedItemId(unit, candidate.EquipSlot);
            if (string.Equals(curId, candidate.Id, StringComparison.OrdinalIgnoreCase))
                return delta;

            var cur = ComputeTotalBonuses(unit);
            GetProjectedSlotIds(unit, candidate, out string h, out string a, out string g, out string l, out string f);
            var proj = ComputeTotalBonusesFromSlotIds(h, a, g, l, f);

            delta.BonusAtk = proj.BonusAtk - cur.BonusAtk;
            delta.BonusMag = proj.BonusMag - cur.BonusMag;
            delta.BonusDef = proj.BonusDef - cur.BonusDef;
            delta.BonusMaxHp = proj.BonusMaxHp - cur.BonusMaxHp;
            delta.BonusMaxMp = proj.BonusMaxMp - cur.BonusMaxMp;
            delta.BonusSpeed = proj.BonusSpeed - cur.BonusSpeed;
            delta.BonusCritChance = proj.BonusCritChance - cur.BonusCritChance;
            delta.BonusHitChance = proj.BonusHitChance - cur.BonusHitChance;
            delta.BonusAttackSpeedPercent = proj.BonusAttackSpeedPercent - cur.BonusAttackSpeedPercent;
            delta.BonusElementalResistPercent = proj.BonusElementalResistPercent - cur.BonusElementalResistPercent;
            delta.BonusDebuffResistPercent = proj.BonusDebuffResistPercent - cur.BonusDebuffResistPercent;
            return delta;
        }

        /// <summary>
        /// Monta o preview detalhado de Conjunto para tooltips de hover, loja e gaveta de equipamentos.
        /// </summary>
        public static ArmorSetCandidatePreview BuildCandidatePreview(CombatUnitState unit, ItemDefinition candidate)
        {
            if (candidate == null) return null;
            string setId = ArmorSetCatalog.ResolveArmorSetId(candidate);
            if (string.IsNullOrEmpty(setId)) return null;

            int tier = ArmorSetCatalog.ExtractTierFromSetId(setId);
            var curSets = unit != null ? EvaluateAllSets(unit) : new List<ActiveArmorSetState>();
            ActiveArmorSetState curMatch = curSets.Find(x => string.Equals(x.SetId, setId, StringComparison.OrdinalIgnoreCase));

            string equippedInSlot = unit != null ? EquipmentManager.GetEquippedItemId(unit, candidate.EquipSlot) : null;
            bool alreadyEquipped = !string.IsNullOrEmpty(equippedInSlot)
                && string.Equals(equippedInSlot, candidate.Id, StringComparison.OrdinalIgnoreCase);

            List<ActiveArmorSetState> projSets;
            if (unit != null)
            {
                GetProjectedSlotIds(unit, candidate, out string h, out string a, out string g, out string l, out string f);
                projSets = EvaluateSetsFromSlotIds(h, a, g, l, f);
            }
            else
            {
                projSets = EvaluateSetsFromSlotIds(
                    candidate.EquipSlot == EquipmentSlot.Headpiece ? candidate.Id : null,
                    candidate.EquipSlot == EquipmentSlot.Armor ? candidate.Id : null,
                    candidate.EquipSlot == EquipmentSlot.Gloves ? candidate.Id : null,
                    candidate.EquipSlot == EquipmentSlot.LegShinKnee ? candidate.Id : null,
                    candidate.EquipSlot == EquipmentSlot.Feet ? candidate.Id : null);
            }

            ActiveArmorSetState projMatch = projSets.Find(x => string.Equals(x.SetId, setId, StringComparison.OrdinalIgnoreCase));

            ItemDefinition anchorChest = candidate.EquipSlot == EquipmentSlot.Armor
                ? candidate
                : (unit != null && !string.IsNullOrEmpty(unit.EquippedArmorId)
                    ? ItemCatalog.Get(unit.EquippedArmorId)
                    : null);
            if (anchorChest != null && !string.Equals(ArmorSetCatalog.ResolveArmorSetId(anchorChest), setId, StringComparison.OrdinalIgnoreCase))
                anchorChest = null;

            ArmorWeightClass archetype = ArmorSetCatalog.ResolveChestArchetype(anchorChest);
            string setName = ArmorSetCatalog.ResolveSetDisplayName(tier, anchorChest);
            ArmorSetCatalog.GetThresholds(tier, archetype, out var p2, out var p3, out var p5);

            int curCount = curMatch?.EquippedPieces ?? 0;
            int projCount = projMatch?.EquippedPieces ?? Math.Max(curCount, 1);

            var preview = new ArmorSetCandidatePreview
            {
                SetId = setId,
                SetName = setName,
                Tier = tier,
                Archetype = archetype,
                ArchetypeLabelPt = ArmorSetCatalog.GetArchetypeLabelPt(archetype),
                CurrentPieces = curCount,
                ProjectedPieces = projCount,
                IsAlreadyEquipped = alreadyEquipped,
                TwoPiece = p2,
                ThreePiece = p3,
                FivePiece = p5,
                TwoPieceState = ResolveThresholdState(curCount, projCount, 2),
                ThreePieceState = ResolveThresholdState(curCount, projCount, 3),
                FivePieceState = ResolveThresholdState(curCount, projCount, 5)
            };

            for (int i = 0; i < ArmorSetCatalog.FullSetPieceCount; i++)
            {
                var slot = ArmorSetCatalog.ArmorSetSlots[i];
                bool equippedNow = curMatch != null && curMatch.Slots[i].IsEquippedInSet;
                string eqName = curMatch != null ? curMatch.Slots[i].EquippedItemName : null;
                preview.Slots[i] = new ArmorSetSlotStatus
                {
                    Slot = slot,
                    SlotShortNamePt = ArmorSetCatalog.GetSlotShortNamePt(slot),
                    IsEquippedInSet = equippedNow,
                    IsCandidateSlot = slot == candidate.EquipSlot,
                    EquippedItemName = eqName
                };
            }

            // Verifica se equipar este item quebra algum patamar ativo de OUTRO conjunto
            if (unit != null && !alreadyEquipped)
            {
                for (int i = 0; i < curSets.Count; i++)
                {
                    var oldSet = curSets[i];
                    if (string.Equals(oldSet.SetId, setId, StringComparison.OrdinalIgnoreCase)) continue;
                    var afterSet = projSets.Find(x => string.Equals(x.SetId, oldSet.SetId, StringComparison.OrdinalIgnoreCase));
                    int afterCount = afterSet?.EquippedPieces ?? 0;
                    if (oldSet.EquippedPieces >= 5 && afterCount < 5)
                        preview.LostOtherSetNotes.Add($"▼ Perde (5 peças) de {oldSet.SetName}");
                    else if (oldSet.EquippedPieces >= 3 && afterCount < 3)
                        preview.LostOtherSetNotes.Add($"▼ Perde (3 peças) de {oldSet.SetName}");
                    else if (oldSet.EquippedPieces >= 2 && afterCount < 2)
                        preview.LostOtherSetNotes.Add($"▼ Perde (2 peças) de {oldSet.SetName}");
                }
            }

            return preview;
        }

        private static ArmorSetThresholdPreviewState ResolveThresholdState(int curCount, int projCount, int required)
        {
            bool curOn = curCount >= required;
            bool projOn = projCount >= required;
            if (curOn && projOn) return ArmorSetThresholdPreviewState.Active;
            if (!curOn && projOn) return ArmorSetThresholdPreviewState.WillActivate;
            if (curOn && !projOn) return ArmorSetThresholdPreviewState.WillDeactivate;
            return ArmorSetThresholdPreviewState.Inactive;
        }

        private static void GetProjectedSlotIds(
            CombatUnitState unit,
            ItemDefinition candidate,
            out string headId,
            out string armorId,
            out string glovesId,
            out string legsId,
            out string feetId)
        {
            headId   = unit.EquippedHeadpieceId;
            armorId  = unit.EquippedArmorId;
            glovesId = unit.EquippedGlovesId;
            legsId   = unit.EquippedLegShinKneeId;
            feetId   = unit.EquippedFeetId;

            switch (candidate.EquipSlot)
            {
                case EquipmentSlot.Headpiece:   headId = candidate.Id; break;
                case EquipmentSlot.Armor:       armorId = candidate.Id; break;
                case EquipmentSlot.Gloves:      glovesId = candidate.Id; break;
                case EquipmentSlot.LegShinKnee: legsId = candidate.Id; break;
                case EquipmentSlot.Feet:        feetId = candidate.Id; break;
            }
        }

        /// <summary>
        /// Cor cósmica assinatura de cada conjunto de armadura para que peças irmãs do mesmo conjunto
        /// brilhem em uníssono na ficha de Equipamentos e na bandeja de status do HUD.
        /// </summary>
        public struct ArmorSetSiblingPalette
        {
            public uint PrimaryHex;
            public uint GlowHex;
            public uint FillHex;
            public string ThemeLabelPt;
        }

        /// <summary>
        /// Resultado da Ressonância Irmã das peças de armadura equipadas no herói.
        /// Quando todas as peças de armadura equipadas pertencem ao mesmo conjunto (ou 5/5 completas),
        /// <see cref="AllEquippedArmorSameSet"/> acende a aura unificada de irmãos em todos os espaços do conjunto.
        /// </summary>
        public sealed class ArmorSetSiblingResonance
        {
            public string DominantSetId;
            public string DominantSetName;
            public int DominantTier;
            public ArmorWeightClass DominantArchetype;
            public int EquippedArmorSlotCount;
            public int DominantSetPieceCount;
            public bool HasSiblingLink => DominantSetPieceCount >= 2;
            public bool AllEquippedArmorSameSet => EquippedArmorSlotCount >= 2 && DominantSetPieceCount == EquippedArmorSlotCount;
            public bool IsFullFivePieceSet => DominantSetPieceCount >= ArmorSetCatalog.FullSetPieceCount;
            public ArmorSetSiblingPalette Palette;
            public readonly Dictionary<string, ArmorSetSiblingPalette> SetPalettes = new Dictionary<string, ArmorSetSiblingPalette>(StringComparer.OrdinalIgnoreCase);
            public readonly Dictionary<string, int> SetPieceCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            public bool TryGetSlotSibling(
                string slotSetId,
                out ArmorSetSiblingPalette palette,
                out int pieceCount,
                out bool isUnifiedSiblingGlow)
            {
                palette = default;
                pieceCount = 0;
                isUnifiedSiblingGlow = false;
                if (string.IsNullOrEmpty(slotSetId)) return false;
                if (!SetPieceCounts.TryGetValue(slotSetId, out pieceCount) || pieceCount < 2) return false;
                SetPalettes.TryGetValue(slotSetId, out palette);
                isUnifiedSiblingGlow = (AllEquippedArmorSameSet || IsFullFivePieceSet)
                    && string.Equals(slotSetId, DominantSetId, StringComparison.OrdinalIgnoreCase);
                return true;
            }
        }

        public static ArmorSetSiblingPalette ResolveSetSignaturePalette(int tier, ArmorWeightClass archetype)
        {
            int t = Math.Max(1, Math.Min(6, tier));
            switch (t)
            {
                case 1: // Explorador Orbital — Ciano Estelar
                    return new ArmorSetSiblingPalette { PrimaryHex = 0x4CE2FF, GlowHex = 0x8EF2FF, FillHex = 0x0A2438, ThemeLabelPt = "Ciano Orbital" };
                case 2: // Liga Safira — Safira Cósmica
                    return new ArmorSetSiblingPalette { PrimaryHex = 0x4FA6FF, GlowHex = 0x9ED0FF, FillHex = 0x0B1E3E, ThemeLabelPt = "Safira Estelar" };
                case 3: // Arconte Quântico — Esmeralda Quântica
                    return new ArmorSetSiblingPalette { PrimaryHex = 0x35E8A8, GlowHex = 0x90FFD4, FillHex = 0x082A24, ThemeLabelPt = "Esmeralda Quântica" };
                case 4: // Solar de ANU — Ouro Solar
                    return new ArmorSetSiblingPalette { PrimaryHex = 0xFFC84A, GlowHex = 0xFFEA9C, FillHex = 0x2B1F08, ThemeLabelPt = "Ouro Solar" };
                case 5: // Horizonte de Eventos — Ametista Astral
                    return new ArmorSetSiblingPalette { PrimaryHex = 0xC678FF, GlowHex = 0xE7C2FF, FillHex = 0x201038, ThemeLabelPt = "Ametista Astral" };
                default: // Primordial de ANU — Dourado Celestial
                    return archetype == ArmorWeightClass.Light
                        ? new ArmorSetSiblingPalette { PrimaryHex = 0x7DF4FF, GlowHex = 0xFFF2B8, FillHex = 0x10283A, ThemeLabelPt = "Prisma Celestial" }
                        : new ArmorSetSiblingPalette { PrimaryHex = 0xFFD966, GlowHex = 0xFFF6C2, FillHex = 0x302208, ThemeLabelPt = "Ouro Primordial" };
            }
        }

        public static ArmorSetSiblingResonance EvaluateSiblingResonance(CombatUnitState unit)
        {
            var res = new ArmorSetSiblingResonance();
            if (unit == null) return res;

            var sets = EvaluateAllSets(unit);
            int equippedSlots = 0;
            for (int i = 0; i < ArmorSetCatalog.ArmorSetSlots.Length; i++)
            {
                string id = EquipmentManager.GetEquippedItemId(unit, ArmorSetCatalog.ArmorSetSlots[i]);
                if (!string.IsNullOrEmpty(id) && ItemCatalog.Get(id) != null)
                    equippedSlots++;
            }
            res.EquippedArmorSlotCount = equippedSlots;

            ActiveArmorSetState best = null;
            for (int i = 0; i < sets.Count; i++)
            {
                var st = sets[i];
                if (st == null || string.IsNullOrEmpty(st.SetId)) continue;
                var pal = ResolveSetSignaturePalette(st.Tier, st.Archetype);
                res.SetPalettes[st.SetId] = pal;
                res.SetPieceCounts[st.SetId] = st.EquippedPieces;
                if (best == null || st.EquippedPieces > best.EquippedPieces || (st.EquippedPieces == best.EquippedPieces && st.Tier > best.Tier))
                    best = st;
            }

            if (best != null)
            {
                res.DominantSetId = best.SetId;
                res.DominantSetName = best.SetName;
                res.DominantTier = best.Tier;
                res.DominantArchetype = best.Archetype;
                res.DominantSetPieceCount = best.EquippedPieces;
                res.Palette = ResolveSetSignaturePalette(best.Tier, best.Archetype);
            }
            return res;
        }
    }
}
