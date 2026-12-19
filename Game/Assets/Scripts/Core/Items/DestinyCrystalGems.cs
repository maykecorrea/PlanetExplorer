using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Core.Items
{
    /// <summary>Modificadores concretos de combate de um (ou da soma de) Cristal(is) do Destino engastado(s).</summary>
    public sealed class DestinyCrystalModifiers
    {
        public float PhysicalDamagePercent;
        public float MagicalDamagePercent;
        public float FireDamagePercent;
        public float DefPenetrationPercent;
        public float MDefPenetrationPercent;
        public float KnockbackMeters;
        public float CooldownReductionPercent;
        public float HealingBonusPercent;
        public float AllElementalResistPercent;
        /// <summary>Quantos cristais estão ativos nos encaixes do destino.</summary>
        public int ActiveCount;
        /// <summary>Os 7 cristais engastados: Despertar Completo da Espada do Destino.</summary>
        public bool FullAwakening;

        public void Add(DestinyCrystalModifiers o)
        {
            if (o == null) return;
            PhysicalDamagePercent += o.PhysicalDamagePercent;
            MagicalDamagePercent += o.MagicalDamagePercent;
            FireDamagePercent += o.FireDamagePercent;
            DefPenetrationPercent += o.DefPenetrationPercent;
            MDefPenetrationPercent += o.MDefPenetrationPercent;
            KnockbackMeters += o.KnockbackMeters;
            CooldownReductionPercent += o.CooldownReductionPercent;
            HealingBonusPercent += o.HealingBonusPercent;
            AllElementalResistPercent += o.AllElementalResistPercent;
        }

        public bool IsEmpty => ActiveCount == 0;
    }

    /// <summary>
    /// Os 7 Cristais do Destino como GEMAS (Mayke, 06/12/2026: "os cristais do destino vão ser considerados gemas,
    /// vai ser aqui que a gente equipa as gemas").
    ///
    /// Regras oficiais (fonte única: este arquivo + GemSocketRules; espelho no servidor em Server/gem_sockets.mjs):
    /// 1. Cada cristal de <see cref="DestinyCrystalCatalog"/> vira um item-gema próprio (id = CrystalId, tipo "Cristal do Destino",
    ///    raridade Lendária, ÚNICO: no máximo 1 cópia somando bolsa + encaixes; não combina 2→1; não pode ser vendido/descartado).
    /// 2. A Espada do Destino tem 7 ENCAIXES DO DESTINO dedicados (além dos 2 encaixes normais), índices 100..106 na mesma lista
    ///    de engastes do herói (100 + SwordSocketSlotIndex). Cada encaixe aceita SOMENTE o seu cristal.
    /// 3. Cristais do Destino não entram em encaixes normais (nem da espada, nem de outros itens); gemas comuns não entram
    ///    nos encaixes do destino.
    /// 4. Remover é grátis (item de história): o cristal volta intacto à bolsa. Desequipar/trocar a espada devolve os cristais.
    /// 5. Efeitos reais (texto canônico SwordAuraBonusSummaryPt → modificadores concretos abaixo); só contam quando ativos.
    /// 6. Obtenção: quando a história concede o fragmento (MainStoryChronicles), o item cai na bolsa (idempotente; saves antigos
    ///    migram no load).
    /// </summary>
    public static class DestinyCrystalGems
    {
        public const string SwordOfDestinyItemId = "wpn_espada_do_destino";
        public const int DestinySocketBase = 100;
        public const int SocketCount = DestinyCrystalCatalog.TotalCrystals;
        public const string KindLabelPt = "Cristal do Destino";
        public const string KindLabelEn = "Destiny Crystal";

        private static readonly string[] NamesEn =
        {
            "Matter Crystal", "Solar Flame Crystal", "Kinetic Crystal", "Crystal of the Past",
            "Crystal of the Future", "Crystal of Life", "Crystals of Polarity"
        };

        private static readonly string[] SummariesEn =
        {
            "Consolidates the physical blade (+8% Physical Damage and armor break).",
            "Imbues the blade with a solar core (+10% Fire Damage and Burn).",
            "Accelerates the kinetic pulse (+12% Attack Speed and Knockback).",
            "Anchors temporal memory (+15% Debuff Resistance and Cooldown).",
            "Foresees enemy flaws (+10% Critical and Magic Penetration).",
            "Vital pulse of the Mother Canopy (+10% Healing and Regeneration in Combat).",
            "Unites Light and Shadow — Full Awakening of the Sword of Destiny."
        };

        // ---------------------------------------------------------------------------------------------
        // Identidade
        // ---------------------------------------------------------------------------------------------
        public static bool IsDestinyCrystal(string itemId) => DestinyCrystalCatalog.GetById(itemId) != null;

        public static bool IsDestinySocketIndex(int socketIndex) => socketIndex >= DestinySocketBase && socketIndex < DestinySocketBase + SocketCount;

        public static int SocketIndexFor(DestinyCrystalDefinition def) => def == null ? -1 : DestinySocketBase + def.SwordSocketSlotIndex;

        /// <summary>Cristal que o encaixe do destino (100..106) aceita; null se o índice não é de destino.</summary>
        public static DestinyCrystalDefinition ExpectedCrystalForSocket(int socketIndex)
        {
            if (!IsDestinySocketIndex(socketIndex)) return null;
            int slot = socketIndex - DestinySocketBase;
            foreach (var d in DestinyCrystalCatalog.All)
                if (d.SwordSocketSlotIndex == slot) return d;
            return null;
        }

        /// <summary>Cristais ordenados pelo SwordSocketSlotIndex (ordem dos encaixes na espada).</summary>
        public static List<DestinyCrystalDefinition> OrderedBySocket()
        {
            var list = new List<DestinyCrystalDefinition>(DestinyCrystalCatalog.All);
            list.Sort((a, b) => a.SwordSocketSlotIndex.CompareTo(b.SwordSocketSlotIndex));
            return list;
        }

        public static bool IsSwordOfDestiny(string itemId) =>
            string.Equals(itemId, SwordOfDestinyItemId, StringComparison.OrdinalIgnoreCase);

        public static string NameOf(string crystalId, bool portuguese)
        {
            var d = DestinyCrystalCatalog.GetById(crystalId);
            if (d == null) return crystalId ?? "";
            return portuguese ? d.ShortTitlePt : NamesEn[Math.Max(0, Math.Min(NamesEn.Length - 1, d.FragmentNumber - 1))];
        }

        public static string LoreSummary(string crystalId, bool portuguese)
        {
            var d = DestinyCrystalCatalog.GetById(crystalId);
            if (d == null) return "";
            return portuguese ? d.SwordAuraBonusSummaryPt : SummariesEn[Math.Max(0, Math.Min(SummariesEn.Length - 1, d.FragmentNumber - 1))];
        }

        // ---------------------------------------------------------------------------------------------
        // Efeitos concretos (SwordAuraBonusSummaryPt → números)
        // ---------------------------------------------------------------------------------------------
        /// <summary>Modificadores de combate do cristal (os bônus que já existem como atributo de item — Vel. Ataque,
        /// Res. Debuff e Crítico — ficam no próprio ItemDefinition e entram pelo cálculo normal de atributos).</summary>
        public static DestinyCrystalModifiers GetModifiers(string crystalId)
        {
            var m = new DestinyCrystalModifiers();
            var d = DestinyCrystalCatalog.GetById(crystalId);
            if (d == null) return m;
            switch (d.FragmentNumber)
            {
                case 1: m.PhysicalDamagePercent = 0.08f; m.DefPenetrationPercent = 0.08f; break;           // Dano Físico + quebra de armadura
                case 2: m.FireDamagePercent = 0.10f; break;                                                 // Dano Ígneo
                case 3: m.KnockbackMeters = 0.5f; break;                                                    // (+12% Vel. Ataque no item) + Recuo
                case 4: m.CooldownReductionPercent = 0.15f; break;                                          // (+15% Res. Debuff no item) + Recarga
                case 5: m.MDefPenetrationPercent = 0.10f; break;                                            // (+10% Crítico no item) + Penetração Mágica
                case 6: m.HealingBonusPercent = 0.10f; break;                                               // Cura e Regeneração
                case 7: m.PhysicalDamagePercent = 0.05f; m.MagicalDamagePercent = 0.05f; m.AllElementalResistPercent = 0.05f; break;
            }
            return m;
        }

        /// <summary>Bônus extra do Despertar Completo (os 7 cristais ativos ao mesmo tempo).</summary>
        public const float FullAwakeningDamageBonus = 0.10f;

        /// <summary>Soma dos modificadores dos cristais ATIVOS do herói (espada equipada, encaixe correto).</summary>
        public static DestinyCrystalModifiers EvaluateActive(CombatUnitState unit)
        {
            var total = new DestinyCrystalModifiers();
            if (unit?.SocketedGems == null) return total;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in unit.SocketedGems)
            {
                if (e == null || !IsDestinySocketIndex(e.SocketIndex)) continue;
                if (!GemSocketRules.IsEntryActive(unit, e)) continue;
                if (!seen.Add(e.GemItemId)) continue;
                total.Add(GetModifiers(e.GemItemId));
                total.ActiveCount++;
            }
            if (total.ActiveCount >= SocketCount)
            {
                total.FullAwakening = true;
                total.PhysicalDamagePercent += FullAwakeningDamageBonus;
                total.MagicalDamagePercent += FullAwakeningDamageBonus;
            }
            return total;
        }

        /// <summary>Aplica os modificadores no resumo de passivas usado pelos 2 motores de combate.</summary>
        public static void ApplyTo(GearPassiveSummary s, DestinyCrystalModifiers m)
        {
            if (s == null || m == null || m.IsEmpty) return;
            s.PhysicalDamageBonusPercent += m.PhysicalDamagePercent;
            s.MagicalDamageBonusPercent += m.MagicalDamagePercent;
            s.FireDamageBonusPercent += m.FireDamagePercent;
            s.DefPenetrationPercent += m.DefPenetrationPercent;
            s.MDefPenetrationPercent += m.MDefPenetrationPercent;
            s.KnockbackBonusMeters += m.KnockbackMeters;
            s.CooldownReductionPercent = Math.Min(0.60f, s.CooldownReductionPercent + m.CooldownReductionPercent);
            s.HealingBonusPercent += m.HealingBonusPercent;
            s.AllElementalResistPercent += m.AllElementalResistPercent;
        }

        /// <summary>Linhas de efeito concretas (PT ou EN) — tooltip, janela de engaste e testes.</summary>
        public static List<string> EffectLines(string crystalId, bool pt)
        {
            var lines = new List<string>();
            var def = ItemCatalog.Get(crystalId);
            var m = GetModifiers(crystalId);
            string P(float v) => $"+{Math.Round(v * 100f)}%";
            if (m.PhysicalDamagePercent > 0f) lines.Add(pt ? $"{P(m.PhysicalDamagePercent)} Dano Físico" : $"{P(m.PhysicalDamagePercent)} Physical Damage");
            if (m.MagicalDamagePercent > 0f) lines.Add(pt ? $"{P(m.MagicalDamagePercent)} Dano Mágico" : $"{P(m.MagicalDamagePercent)} Magic Damage");
            if (m.FireDamagePercent > 0f) lines.Add(pt ? $"{P(m.FireDamagePercent)} Dano Ígneo (Fogo)" : $"{P(m.FireDamagePercent)} Fire Damage");
            if (m.DefPenetrationPercent > 0f) lines.Add(pt ? $"{P(m.DefPenetrationPercent)} Quebra de Armadura (ignora DEF)" : $"{P(m.DefPenetrationPercent)} Armor Break (ignores DEF)");
            if (m.MDefPenetrationPercent > 0f) lines.Add(pt ? $"{P(m.MDefPenetrationPercent)} Penetração Mágica" : $"{P(m.MDefPenetrationPercent)} Magic Penetration");
            if (def != null && def.BonusAttackSpeedPercent > 0f) lines.Add(pt ? $"{P(def.BonusAttackSpeedPercent)} Velocidade de Ataque" : $"{P(def.BonusAttackSpeedPercent)} Attack Speed");
            if (m.KnockbackMeters > 0f) lines.Add(pt ? $"+{m.KnockbackMeters:0.0} m de Recuo no crítico" : $"+{m.KnockbackMeters:0.0} m Knockback on crit");
            if (def != null && def.BonusDebuffResistPercent > 0f) lines.Add(pt ? $"{P(def.BonusDebuffResistPercent)} Resistência a Debuffs" : $"{P(def.BonusDebuffResistPercent)} Debuff Resistance");
            if (m.CooldownReductionPercent > 0f) lines.Add(pt ? $"-{Math.Round(m.CooldownReductionPercent * 100f)}% Tempo de Recarga" : $"-{Math.Round(m.CooldownReductionPercent * 100f)}% Skill Cooldown");
            if (def != null && def.BonusCritChance > 0f) lines.Add(pt ? $"{P(def.BonusCritChance)} Chance de Crítico" : $"{P(def.BonusCritChance)} Critical Chance");
            if (m.HealingBonusPercent > 0f) lines.Add(pt ? $"{P(m.HealingBonusPercent)} Cura e Regeneração em Combate" : $"{P(m.HealingBonusPercent)} Healing and Combat Regeneration");
            if (m.AllElementalResistPercent > 0f) lines.Add(pt ? $"{P(m.AllElementalResistPercent)} Resistência Elemental" : $"{P(m.AllElementalResistPercent)} Elemental Resistance");
            var cd = DestinyCrystalCatalog.GetById(crystalId);
            if (cd != null && cd.FragmentNumber == 7)
                lines.Add(pt ? $"Com os 7 cristais: Despertar Completo (+{Math.Round(FullAwakeningDamageBonus * 100f)}% Dano Físico e Mágico)"
                             : $"With all 7 crystals: Full Awakening (+{Math.Round(FullAwakeningDamageBonus * 100f)}% Physical and Magic Damage)");
            return lines;
        }

        public static string DescriptionOf(string crystalId, bool pt)
        {
            var d = DestinyCrystalCatalog.GetById(crystalId);
            if (d == null) return "";
            return pt
                ? $"{KindLabelPt} · Fragmento {d.FragmentNumber}/7 ({d.WorldName}). {d.SwordAuraBonusSummaryPt} " +
                  "Engaste no encaixe do destino correspondente da Espada do Destino. Único: não combina 2→1, não pode ser vendido nem descartado."
                : $"{KindLabelEn} · Fragment {d.FragmentNumber}/7 ({WorldNameEn(d.WorldName)}). {LoreSummary(crystalId, false)} " +
                  "Socket it into its matching Destiny socket on the Sword of Destiny. Unique: cannot be combined 2→1, sold or discarded.";
        }

        /// <summary>Nome EN dos mundos dos fragmentos (mesmos termos do glossário do EnglishTextCatalog).</summary>
        public static string WorldNameEn(string worldPt)
        {
            switch (worldPt)
            {
                case "Nó-Zero": return "Node-Zero";
                case "Miragem de Vidro": return "Glass Mirage";
                case "Selva de Vyr": return "Jungle of Vyr";
                case "Santuário do Eclipse": return "Eclipse Sanctuary";
                default: return worldPt;
            }
        }

        /// <summary>Tradução EN exata dos textos dos cristais (nome, descrição, efeito) — usada pelo EnglishTextCatalog.</summary>
        public static string TryTranslateToEnglish(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            foreach (var d in DestinyCrystalCatalog.All)
            {
                if (text == d.ShortTitlePt) return NameOf(d.CrystalId, false);
                if (text == d.SwordAuraBonusSummaryPt) return LoreSummary(d.CrystalId, false);
                if (text == DescriptionOf(d.CrystalId, true)) return DescriptionOf(d.CrystalId, false);
            }
            if (text == KindLabelPt) return KindLabelEn;
            return null;
        }

        // ---------------------------------------------------------------------------------------------
        // Itens (registrados no ItemCatalog)
        // ---------------------------------------------------------------------------------------------
        public static void RegisterAll(Action<ItemDefinition> add)
        {
            if (add == null) return;
            foreach (var d in DestinyCrystalCatalog.All)
            {
                var item = new ItemDefinition
                {
                    Id = d.CrystalId,
                    Name = d.ShortTitlePt,
                    Description = DescriptionOf(d.CrystalId, true),
                    Category = ItemCategory.Ore,
                    RarityTier = EquipmentRarityTier.Legendary,
                    BasePrice = 0,
                    MaxStack = 1,
                    Weight = 0.1f,
                    IsStoryBound = true,
                    ThumbnailResourcePath = d.IconResourcePath,
                    ResourceModelPath = $"Models/Crystals/cristal_destino_{d.FragmentNumber:00}",
                    SpecialEffect = d.SwordAuraBonusSummaryPt
                };
                switch (d.FragmentNumber)
                {
                    case 3: item.BonusAttackSpeedPercent = 0.12f; break;
                    case 4: item.BonusDebuffResistPercent = 0.15f; break;
                    case 5: item.BonusCritChance = 0.10f; break;
                }
                add(item);
            }
        }

        // ---------------------------------------------------------------------------------------------
        // Posse / unicidade / concessão pela história
        // ---------------------------------------------------------------------------------------------
        public static int CountSocketed(string crystalId, IEnumerable<CombatUnitState> units)
        {
            int n = 0;
            if (units == null || string.IsNullOrEmpty(crystalId)) return 0;
            foreach (var u in units)
            {
                if (u?.SocketedGems == null) continue;
                foreach (var e in u.SocketedGems)
                    if (e != null && string.Equals(e.GemItemId, crystalId, StringComparison.OrdinalIgnoreCase)) n++;
            }
            return n;
        }

        public static int CountOwned(string crystalId, InventorySystem inv, IEnumerable<CombatUnitState> units)
            => (inv?.GetCount(crystalId) ?? 0) + CountSocketed(crystalId, units);

        public static bool IsObtained(string crystalId, InventorySystem inv, IEnumerable<CombatUnitState> units)
            => CountOwned(crystalId, inv, units) > 0;

        /// <summary>Coloca o cristal na bolsa se o jogador ainda não o possui (bolsa + encaixes). Idempotente.</summary>
        public static bool GrantIfMissing(string crystalId, InventorySystem inv, IEnumerable<CombatUnitState> units)
        {
            if (inv == null || !IsDestinyCrystal(crystalId)) return false;
            if (CountOwned(crystalId, inv, units) > 0) return false;
            return inv.AddItem(crystalId, 1);
        }

        public sealed class StorySyncReport
        {
            public readonly List<string> Granted = new List<string>();
            public readonly List<string> PendingBagFull = new List<string>();
            public int DuplicatesRemoved;
        }

        /// <summary>
        /// Sincroniza a posse dos cristais com a história (fragmentos coletados → item na bolsa) e aplica a regra de
        /// unicidade (cópias extras na bolsa são removidas). Chamado no load do save e quando a história concede um fragmento.
        /// Quando <paramref name="suppressMatterCrystalForGenesis"/> é verdadeiro (coleta do cristal verde no Cenário B de Khar-Dûn),
        /// não concede <c>crystal_01_materia</c> e remove qualquer cópia solta na bolsa (migrando saves antigos para o Cristal da Gênese Viva).
        /// </summary>
        public static StorySyncReport SyncWithStory(
            MainStoryChroniclesState story,
            InventorySystem inv,
            IEnumerable<CombatUnitState> units,
            bool suppressMatterCrystalForGenesis = false)
        {
            var rep = new StorySyncReport();
            if (inv == null) return rep;
            var unitList = units != null ? new List<CombatUnitState>(units) : new List<CombatUnitState>();
            foreach (var d in DestinyCrystalCatalog.All)
            {
                int socketed = CountSocketed(d.CrystalId, unitList);
                int inBag = inv.GetCount(d.CrystalId);

                if (suppressMatterCrystalForGenesis && d.FragmentNumber == 1)
                {
                    if (inBag > 0 && socketed == 0 && inv.RemoveItem(d.CrystalId, inBag))
                        rep.DuplicatesRemoved += inBag;
                    continue;
                }

                int allowedInBag = socketed > 0 ? 0 : 1;
                if (inBag > allowedInBag)
                {
                    int extra = inBag - allowedInBag;
                    if (inv.RemoveItem(d.CrystalId, extra)) rep.DuplicatesRemoved += extra;
                }
                if (story != null && DestinyCrystalCatalog.IsCrystalCollected(story, d.FragmentNumber) && CountOwned(d.CrystalId, inv, unitList) == 0)
                {
                    if (inv.AddItem(d.CrystalId, 1)) rep.Granted.Add(d.CrystalId);
                    else rep.PendingBagFull.Add(d.CrystalId);
                }
            }
            return rep;
        }

        /// <summary>Cor média (glow HDR do catálogo) dos cristais ativos — usada para tingir a aura da lâmina.</summary>
        public static bool TryGetAuraResonance(CombatUnitState unit, out float r, out float g, out float b, out int activeCount)
        {
            r = g = b = 0f;
            activeCount = 0;
            if (unit?.SocketedGems == null) return false;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in unit.SocketedGems)
            {
                if (e == null || !IsDestinySocketIndex(e.SocketIndex) || !GemSocketRules.IsEntryActive(unit, e)) continue;
                if (!seen.Add(e.GemItemId)) continue;
                var d = DestinyCrystalCatalog.GetById(e.GemItemId);
                if (d == null) continue;
                r += d.GlowR; g += d.GlowG; b += d.GlowB;
                activeCount++;
            }
            if (activeCount == 0) return false;
            r /= activeCount; g /= activeCount; b /= activeCount;
            return true;
        }
    }
}
