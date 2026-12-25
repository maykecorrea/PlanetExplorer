using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>Quem a onda de raízes pega: comum fica preso; pesado (General) e Chefe só ficam lentos.</summary>
    public enum GenesisRootTargetClass { Common = 0, Heavy = 1, Boss = 2 }

    /// <summary>
    /// Habilidade Ativa da Espada do Destino desbloqueada pelo Cristal da Gênese Viva (recompensa do 1º Boss):
    /// "Raízes da Gênese" — o [Portador] crava a Espada do Destino no solo e solta uma onda de raízes douradas e
    /// esmeralda à frente. Dano moderado + Enraizamento (comum: preso; pesado/chefe: lento).
    /// Entra normalmente nos slots livres 1–8 da barra de habilidades (<see cref="SkillHotbarBindings"/>), mantendo [X] como atalho opcional em Khar-Dûn.
    /// </summary>
    public static class GenesisRootsSkill
    {
        public const string SkillId = "relic_raizes_genese";
        public const string RelicItemId = "relic_cristal_genese_viva";

        public static bool IsSkillId(string skillId)
            => !string.IsNullOrEmpty(skillId) && string.Equals(skillId, SkillId, StringComparison.OrdinalIgnoreCase);

        public const string NamePt = "Raízes da Gênese";
        public const string NameEn = "Genesis Roots";
        public const string RelicNamePt = "Cristal da Gênese Viva";
        public const string RelicNameEn = "Living Genesis Crystal";

        // ── Balanceamento (comparado à barra do Herdeiro de ANU) ──
        // Lâmina do Destino 8 MP/5 s · Passo Dimensional 10 MP/10 s · Quebra do Casulo 16 MP/20 s (1,58×, leque + Slow).
        // Raízes da Gênese é controle com dano moderado: 14 MP, 18 s, 1,30× (abaixo da Quebra do Casulo em dano).
        public const int MpCost = 14;
        public const float CooldownSeconds = 18f;
        public const float PowerMultiplier = 1.30f;
        public const float RangeMeters = 8f;
        public const float HalfAngleDeg = 28f;
        public const float ImpactSeconds = 0.42f;
        /// <summary>Inimigo comum: Enraizado (Immobilize) 3,5 s.</summary>
        public const float CommonRootSeconds = 3.5f;
        /// <summary>Inimigo pesado (General): Lento (Slow -50%) 4 s.</summary>
        public const float HeavySlowSeconds = 4f;
        /// <summary>Chefe: Lento 3 s (chefe nunca fica preso).</summary>
        public const float BossSlowSeconds = 3f;
        public const float SlowMoveMultiplier = 0.5f;
        public const ElementType Element = ElementType.Earth;
        public const string IconResource = "Textures/UI/Skills/relic_raizes_genese";
        /// <summary>Relíquia e skill: arte exclusiva do Google Flow (cristal vivo com coração dourado e raízes/folhas). O ícone da skill (256², vinheta e anel ouro/esmeralda no molde dos ícones de classe) é um recorte composto dessa pintura — não uma ilustração exclusiva pintada do zero como as das classes.</summary>
        public const bool IconIsPlaceholder = false;

        public const string DescriptionPt =
            "O [Portador] crava a Espada do Destino no solo e dispara uma onda de raízes douradas e esmeralda à frente (8 m). " +
            "Dano moderado e Enraizamento: inimigos comuns ficam presos 3,5 s; inimigos pesados e chefes ficam lentos. " +
            "Ideal para segurar alvos enquanto um companheiro prepara um ataque em área. (14 MP · CD 18 s)";
        public const string DescriptionEn =
            "The [Bearer] plunges the Sword of Destiny into the ground, releasing a wave of golden and emerald roots forward (8 m). " +
            "Moderate damage and Rooting: common enemies are held in place for 3.5 s; heavy enemies and bosses are slowed. " +
            "Perfect to hold targets while an ally prepares an area attack. (14 MP · CD 18 s)";

        public const string RelicDescriptionPt =
            "Esmeralda translúcida com uma árvore dourada e raízes brancas envolvendo o núcleo, recolhida no Altar do Precipício da Caverna dos 4 Pilares em Khar-Dûn. " +
            "Desperta na Espada do Destino a habilidade Raízes da Gênese. " +
            "Quando chega perto do receptor da nave, a seiva dourada pulsa na direção de Vael-Mora — como se as raízes reconhecessem um pântano de vidro que ainda não vimos.";
        public const string RelicDescriptionEn =
            "Translucent emerald with a golden tree and white roots wrapping its core, recovered from the Precipice Altar of the Four Pillars Cavern in Khar-Dûn. " +
            "Awakens the Genesis Roots skill in the Sword of Destiny. " +
            "Near the ship's receiver, the golden sap pulses toward Vael-Mora — as if the roots recognized a glass swamp we have yet to see.";

        public const string UnlockToastPt = "✦ CRISTAL DA GÊNESE VIVA obtido! A Espada do Destino aprendeu RAÍZES DA GÊNESE [{0}]. As raízes apontam para Vael-Mora…";
        public const string UnlockToastEn = "✦ LIVING GENESIS CRYSTAL obtained! The Sword of Destiny learned GENESIS ROOTS [{0}]. The roots point toward Vael-Mora…";
        public const string DefaultKeycap = "X";
        public static string FormatUnlockToast(bool english, string keycap = null)
        {
            string cap = string.IsNullOrWhiteSpace(keycap) ? DefaultKeycap : keycap.Trim();
            return string.Format(english ? UnlockToastEn : UnlockToastPt, cap);
        }

        public static string Name(bool english) => english ? NameEn : NamePt;
        public static string Description(bool english, string bearerName = null)
        {
            string d = english ? DescriptionEn : DescriptionPt;
            if (!string.IsNullOrWhiteSpace(bearerName)) d = d.Replace(english ? "[Bearer]" : "[Portador]", bearerName.Trim());
            return d;
        }

        public static bool IsUnlocked(CombatUnitState hero)
        {
            if (hero?.UnlockedSkillIds == null) return false;
            foreach (var id in hero.UnlockedSkillIds) if (string.Equals(id, SkillId, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Recompensa do Altar do Precipício no Cenário B (Khar-Dûn): entrega o Cristal da Gênese Viva (verde) e desperta Raízes da Gênese (uma vez). true = foi a primeira vez.</summary>
        public static bool GrantFromCenarioBPedestal(CombatUnitState hero, InventorySystem inventory)
        {
            if (hero == null) return false;
            bool first = !IsUnlocked(hero);
            if (hero.UnlockedSkillIds == null) hero.UnlockedSkillIds = new List<string>();
            if (first) hero.UnlockedSkillIds.Add(SkillId);
            if (inventory != null && inventory.GetCount(RelicItemId) <= 0) inventory.AddItem(RelicItemId, 1);
            SkillHotbarBindings.BindNewlyLearnedSkill(hero, SkillId);
            return first;
        }

        /// <summary>Alias de compatibilidade para testes unitários antigos; o Boss não concede mais o cristal (ele é coletado no Cenário B).</summary>
        public static bool GrantFromBossDefeat(CombatUnitState hero, InventorySystem inventory)
            => GrantFromCenarioBPedestal(hero, inventory);

        public static GenesisRootTargetClass Classify(bool isBoss, MonsterCombatRank rank)
        {
            if (isBoss || rank == MonsterCombatRank.UniqueBoss) return GenesisRootTargetClass.Boss;
            if (rank == MonsterCombatRank.General) return GenesisRootTargetClass.Heavy;
            return GenesisRootTargetClass.Common;
        }

        /// <summary>Status e duração da onda: comum = Immobilize 3,5 s; pesado = Slow 4 s; chefe = Slow 3 s.</summary>
        public static void ResolveRootEffect(GenesisRootTargetClass cls, out StatusEffectType status, out float seconds)
        {
            switch (cls)
            {
                case GenesisRootTargetClass.Boss: status = StatusEffectType.Slow; seconds = BossSlowSeconds; break;
                case GenesisRootTargetClass.Heavy: status = StatusEffectType.Slow; seconds = HeavySlowSeconds; break;
                default: status = StatusEffectType.Immobilize; seconds = CommonRootSeconds; break;
            }
        }

        /// <summary>Movimento restante sob a onda (0 = preso no lugar, 0,5 = lento).</summary>
        public static float MoveMultiplierFor(GenesisRootTargetClass cls) => cls == GenesisRootTargetClass.Common ? 0f : SlowMoveMultiplier;

        /// <summary>Alvo (x,z, raio do corpo) dentro da onda em leque à frente de (ox,oz) na direção (dx,dz)?</summary>
        public static bool IsInWave(float ox, float oz, float dirX, float dirZ, float x, float z, float bodyRadius = 0f)
        {
            float len = (float)Math.Sqrt(dirX * dirX + dirZ * dirZ);
            if (len < 0.0001f) return false;
            dirX /= len; dirZ /= len;
            float vx = x - ox, vz = z - oz;
            float dist = (float)Math.Sqrt(vx * vx + vz * vz);
            if (dist - bodyRadius > RangeMeters) return false;
            if (dist <= bodyRadius + 0.6f) return true; // colado no Portador
            float cos = (vx * dirX + vz * dirZ) / dist;
            // corpo grande entra pela borda do leque
            double half = HalfAngleDeg * Math.PI / 180.0 + Math.Atan2(bodyRadius, Math.Max(0.5f, dist));
            return cos >= Math.Cos(Math.Min(Math.PI * 0.5, half));
        }

        public static bool CanCast(CombatUnitState hero, float cooldownRemaining, out string reasonPt)
        {
            reasonPt = null;
            if (!IsUnlocked(hero)) { reasonPt = "Raízes da Gênese: colete o Cristal da Gênese Viva no Altar do Precipício da Caverna dos 4 Pilares."; return false; }
            if (cooldownRemaining > 0.01f) { reasonPt = $"Raízes da Gênese recarregando ({cooldownRemaining:0}s)."; return false; }
            if (hero.CurrentMp < MpCost) { reasonPt = "MP insuficiente para Raízes da Gênese!"; return false; }
            return true;
        }

        /// <summary>Slot no formato da barra (para tooltip/HUD/SFX). Não entra na barra de 8 da classe.</summary>
        public static ClassSkillBarSlotData BuildSlot(CombatUnitState hero, bool english = false)
        {
            return new ClassSkillBarSlotData
            {
                SlotIndex = 8,
                HasSkill = true,
                SkillId = SkillId,
                ShortLabel = english ? "ROOTS" : "RAÍZES",
                DisplayName = Name(english),
                Description = Description(english, hero?.Name),
                OwnerClassId = ClassSkillBarAndCooldownSystem.ProtagonistClassId,
                OwnerClassName = ClassSkillBarAndCooldownSystem.ProtagonistClassDisplayName,
                IconKey = SkillId,
                RequiredLevel = 1,
                IsUnlocked = IsUnlocked(hero),
                MpCost = MpCost,
                CooldownTotalSeconds = CooldownSeconds,
                CooldownRemainingSeconds = hero != null ? Math.Max(0f, hero.GetSkillCooldown(SkillId)) : 0f,
                PowerMultiplier = PowerMultiplier,
                RangeMax = 4,
                IsAreaOfEffect = true,
                Element = Element,
                InflictsStatus = StatusEffectType.Immobilize
            };
        }

        /// <summary>Entrada de catálogo para incluir Raízes da Gênese no pool normal da barra de 8 slots (mantendo DescriptionPt para tradução automática).</summary>
        public static ArcanaSkillEntry ToArcanaEntry(bool english = false)
        {
            return new ArcanaSkillEntry
            {
                Id = SkillId,
                Name = Name(english),
                Mechanics = english ? DescriptionEn : DescriptionPt,
                MpCost = MpCost,
                RangeMax = 4,
                Element = Element,
                InflictsStatus = StatusEffectType.Immobilize,
                RequiredLevel = 1,
                CooldownSeconds = CooldownSeconds
            };
        }

        /// <summary>Item da relíquia (registrado no ItemCatalog). Miniatura = arte exclusiva do Flow (fundo preto recortado para alfa, 512²).</summary>
        public static ItemDefinition BuildRelicItem()
        {
            return new ItemDefinition
            {
                Id = RelicItemId,
                Name = RelicNamePt,
                Description = RelicDescriptionPt,
                Category = ItemCategory.MonsterDrop,
                BasePrice = 0,
                MaxStack = 1,
                OriginBiome = PlanetBiome.Volcanic,
                Weight = 0.1f,
                ThumbnailResourcePath = "Textures/UI/Items/" + RelicItemId
            };
        }
    }
}
