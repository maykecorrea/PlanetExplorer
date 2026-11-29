using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Story
{
    /// <summary>Comportamento geral do parceiro controlado pela IA (painel "Controle da IA dos Parceiros").</summary>
    public enum PartnerAiMode
    {
        Aggressive = 0, // Agressivo: ataca qualquer inimigo perto do grupo
        Defensive = 1,  // Defensivo: só luta contra quem está atacando o herói ou ele
        Passive = 2,    // Passivo: não puxa luta; só revida quem bate nele
        Follow = 3      // Seguir: ignora inimigos e fica colado no herói
    }

    /// <summary>Quem o parceiro escolhe como alvo quando pode lutar.</summary>
    public enum PartnerTargetPolicy
    {
        AssistHero = 0, // o mesmo alvo do herói (senão quem ameaça o herói)
        Nearest = 1,
        Weakest = 2     // menor HP atual
    }

    /// <summary>Quando o parceiro gasta a habilidade especial dele.</summary>
    public enum PartnerSkillPolicy
    {
        Auto = 0,
        SaveForBoss = 1
    }

    /// <summary>Distância que o parceiro mantém do herói quando está só acompanhando.</summary>
    public enum PartnerKeepDistance
    {
        Close = 0,
        Medium = 1,
        Far = 2
    }

    /// <summary>
    /// Configuração da IA de um parceiro. Serializável (JsonUtility) dentro do save
    /// (<see cref="Chapter01TrilogyProgressState.PartnerAi"/>).
    /// </summary>
    [Serializable]
    public sealed class PartnerAiSettings
    {
        public string MemberId = PartyCompanionIds.ValeriusKorr;
        public PartnerAiMode Mode = PartnerAiMode.Aggressive;
        public PartnerTargetPolicy Target = PartnerTargetPolicy.AssistHero;
        public PartnerSkillPolicy Skill = PartnerSkillPolicy.Auto;
        /// <summary>Bebe poção abaixo deste % de HP. 0 = desligado.</summary>
        public int PotionThresholdPercent = 35;
        public PartnerKeepDistance KeepDistance = PartnerKeepDistance.Medium;

        public static readonly int[] PotionThresholdOptions = { 0, 25, 35, 50 };

        public PartnerAiSettings Clone() => (PartnerAiSettings)MemberwiseClone();

        /// <summary>Corrige valores vindos de saves antigos/editados à mão.</summary>
        public void Sanitize()
        {
            if (string.IsNullOrEmpty(MemberId)) MemberId = PartyCompanionIds.ValeriusKorr;
            if (!Enum.IsDefined(typeof(PartnerAiMode), Mode)) Mode = PartnerAiMode.Aggressive;
            if (!Enum.IsDefined(typeof(PartnerTargetPolicy), Target)) Target = PartnerTargetPolicy.AssistHero;
            if (!Enum.IsDefined(typeof(PartnerSkillPolicy), Skill)) Skill = PartnerSkillPolicy.Auto;
            if (!Enum.IsDefined(typeof(PartnerKeepDistance), KeepDistance)) KeepDistance = PartnerKeepDistance.Medium;
            // o painel só oferece Desligado/25/35/50: valores fora disso (save editado/antigo) vão para a opção mais próxima
            int best = PotionThresholdOptions[0];
            foreach (int o in PotionThresholdOptions)
                if (Math.Abs(o - PotionThresholdPercent) < Math.Abs(best - PotionThresholdPercent)) best = o;
            PotionThresholdPercent = best;
        }

        public void CyclePotionThreshold()
        {
            int idx = Array.IndexOf(PotionThresholdOptions, PotionThresholdPercent);
            PotionThresholdPercent = PotionThresholdOptions[(idx + 1 + PotionThresholdOptions.Length) % PotionThresholdOptions.Length];
        }
    }

    public static class PartyCompanionIds
    {
        /// <summary>Id do 1º Parceiro na party da Fase 1 (o mesmo do NPC no save e da cutscene de meditação).</summary>
        public const string ValeriusKorr = "valerius_korr";
        /// <summary>Id do arquétipo lendário (AetherChroniclesCatalog / MainStory).</summary>
        public const string ValeriusLegendaryId = "grao_arquiteto_lamina";
        public const string ValeriusDisplayName = "Valerius Korr";
    }

    /// <summary>Rótulos PT-BR exibidos no painel, no HUD e no tutorial.</summary>
    public static class PartnerAiLabels
    {
        public static string Mode(PartnerAiMode m)
        {
            switch (m)
            {
                case PartnerAiMode.Aggressive: return "Agressivo";
                case PartnerAiMode.Defensive: return "Defensivo";
                case PartnerAiMode.Passive: return "Passivo";
                default: return "Seguir";
            }
        }

        public static string ModeShort(PartnerAiMode m)
        {
            switch (m)
            {
                case PartnerAiMode.Aggressive: return "AGR";
                case PartnerAiMode.Defensive: return "DEF";
                case PartnerAiMode.Passive: return "PAS";
                default: return "SEG";
            }
        }

        public static string ModeDescription(PartnerAiMode m)
        {
            switch (m)
            {
                case PartnerAiMode.Aggressive: return "Ataca qualquer inimigo que chegar perto do grupo.";
                case PartnerAiMode.Defensive: return "Só luta contra quem está atacando você ou ele.";
                case PartnerAiMode.Passive: return "Não puxa briga. Só revida quem bater nele.";
                default: return "Ignora os inimigos e fica sempre do seu lado.";
            }
        }

        public static string Target(PartnerTargetPolicy t)
        {
            switch (t)
            {
                case PartnerTargetPolicy.AssistHero: return "Ajudar o herói";
                case PartnerTargetPolicy.Nearest: return "Mais próximo";
                default: return "Mais fraco";
            }
        }

        public static string Skill(PartnerSkillPolicy s) => s == PartnerSkillPolicy.Auto ? "Automático" : "Guardar p/ chefe";

        public static string Potion(int pct) => pct <= 0 ? "Desligado" : $"{pct}% HP";

        public static string Distance(PartnerKeepDistance d)
        {
            switch (d)
            {
                case PartnerKeepDistance.Close: return "Perto";
                case PartnerKeepDistance.Medium: return "Médio";
                default: return "Longe";
            }
        }
    }

    /// <summary>Um inimigo visto pela IA do parceiro (dados puros, sem Unity).</summary>
    public struct PartnerTargetCandidate
    {
        public int Index;
        public bool Alive;
        public bool IsBoss;
        public bool IsHeroTarget;
        /// <summary>Está perseguindo/atacando o herói ou o parceiro.</summary>
        public bool ThreatensParty;
        /// <summary>Está atacando o próprio parceiro (enmity no parceiro).</summary>
        public bool AttackingPartner;
        public float DistToPartner;
        public float DistToHero;
        public int Hp;
        public int MaxHp;
    }

    /// <summary>
    /// Regras puras da IA dos parceiros: quem pode ser atacado em cada modo, escolha de alvo,
    /// poção e habilidade. Usadas pelo combate no mapa (KharDunWorldCombatController) e pelos testes.
    /// </summary>
    public static class PartnerAiRules
    {
        /// <summary>Raio (em volta do herói) em que o modo Agressivo procura inimigos.</summary>
        public const float AggressiveRadiusMeters = 10f;
        /// <summary>Raio (em volta do herói) em que o modo Defensivo protege o grupo.</summary>
        public const float DefensiveRadiusMeters = 7f;
        /// <summary>Passivo só revida quem estiver colado nele.</summary>
        public const float PassiveRetaliateMeters = 3.5f;
        /// <summary>O parceiro nunca se afasta mais que isto do herói para perseguir alguém.</summary>
        public const float MaxChaseFromHeroMeters = 14f;
        public const float MeleeRangeMeters = 3.0f;
        public const float BossMeleeRangeMeters = 5.0f;
        public const float SkillCooldownSeconds = 10f;
        public const float PotionCooldownSeconds = 18f;

        public static bool IsEligible(PartnerAiMode mode, in PartnerTargetCandidate c)
        {
            if (!c.Alive) return false;
            if (c.DistToHero > MaxChaseFromHeroMeters && !c.AttackingPartner) return false;
            switch (mode)
            {
                case PartnerAiMode.Aggressive:
                    return c.IsHeroTarget || c.ThreatensParty || c.DistToHero <= AggressiveRadiusMeters;
                case PartnerAiMode.Defensive:
                    return (c.ThreatensParty || c.IsHeroTarget) && c.DistToHero <= DefensiveRadiusMeters + 2f
                           || c.AttackingPartner;
                case PartnerAiMode.Passive:
                    return c.AttackingPartner && c.DistToPartner <= PassiveRetaliateMeters;
                default:
                    return false;
            }
        }

        /// <summary>Escolhe o alvo pela política. Devolve -1 se ninguém pode ser atacado neste modo.</summary>
        public static int SelectTarget(IReadOnlyList<PartnerTargetCandidate> candidates, PartnerAiSettings settings)
        {
            if (candidates == null || settings == null) return -1;
            var mode = settings.Mode;
            if (mode == PartnerAiMode.Follow) return -1;

            // Passivo: só revida o agressor mais próximo dele, sem considerar política.
            var policy = mode == PartnerAiMode.Passive ? PartnerTargetPolicy.Nearest : settings.Target;

            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (!IsEligible(mode, c)) continue;
                float score;
                switch (policy)
                {
                    case PartnerTargetPolicy.AssistHero:
                        // alvo do herói primeiro; depois quem ameaça o grupo; depois o mais próximo do herói
                        score = (c.IsHeroTarget ? 0f : c.ThreatensParty ? 1000f : 2000f) + c.DistToHero;
                        break;
                    case PartnerTargetPolicy.Weakest:
                        score = c.Hp * 10f + c.DistToPartner * 0.01f;
                        break;
                    default:
                        score = c.DistToPartner;
                        break;
                }
                if (score < bestScore)
                {
                    bestScore = score;
                    best = c.Index;
                }
            }
            return best;
        }

        public static bool ShouldDrinkPotion(int hp, int maxHp, int thresholdPercent, bool hasPotion, float potionCooldownLeft)
        {
            if (thresholdPercent <= 0 || !hasPotion || maxHp <= 0 || hp <= 0) return false;
            if (potionCooldownLeft > 0f) return false;
            return hp * 100 < thresholdPercent * maxHp;
        }

        public static bool ShouldUseSkill(PartnerSkillPolicy policy, bool targetIsBoss, float skillCooldownLeft, int mp, int mpCost)
        {
            if (skillCooldownLeft > 0f || mp < mpCost) return false;
            return policy == PartnerSkillPolicy.Auto || targetIsBoss;
        }

        public static float KeepDistanceMeters(PartnerKeepDistance d)
        {
            switch (d)
            {
                case PartnerKeepDistance.Close: return 1.8f;
                case PartnerKeepDistance.Far: return 4.2f;
                default: return 2.8f;
            }
        }
    }

    public enum PartnerFollowGait
    {
        Idle = 0,
        Walk = 1,
        Run = 2,
        Teleport = 3
    }

    /// <summary>Regras puras do "seguir o herói": posição alvo, passo (andar/correr) e teleporte de alcance.</summary>
    public static class PartnerFollowRules
    {
        public const float ArriveMeters = 0.45f;
        public const float RunBeyondMeters = 2.5f;
        public const float TeleportBeyondMeters = 25f;
        /// <summary>Raio mínimo entre os centros do herói e do parceiro (sem atravessar o herói).</summary>
        public const float MinHeroSeparationMeters = 1.15f;
        public const float WalkSpeed = 2.9f;
        /// <summary>Corre um pouco mais rápido que o herói (7 m/s) para alcançar; o sprint (9,7) abre distância.</summary>
        public const float RunSpeed = 7.8f;
        /// <summary>Teto da corrida de alcance (o sprint do herói é ~9,7 m/s).</summary>
        public const float MaxCatchUpSpeed = 11.5f;
        public const float SideOffsetMeters = 1.2f;

        /// <summary>
        /// Ponto atrás e ao lado do herói. <paramref name="sideSign"/> = +1 direita, -1 esquerda.
        /// </summary>
        public static void ComputeSlot(float heroX, float heroZ, float fwdX, float fwdZ, float keepDistance, float sideSign,
            out float slotX, out float slotZ)
        {
            float len = (float)Math.Sqrt(fwdX * fwdX + fwdZ * fwdZ);
            if (len < 1e-4f) { fwdX = 0f; fwdZ = 1f; len = 1f; }
            fwdX /= len; fwdZ /= len;
            // direita = (fwdZ, -fwdX) no plano XZ (Unity: y para cima, mão esquerda)
            float rightX = fwdZ, rightZ = -fwdX;
            slotX = heroX - fwdX * keepDistance + rightX * SideOffsetMeters * sideSign;
            slotZ = heroZ - fwdZ * keepDistance + rightZ * SideOffsetMeters * sideSign;
        }

        public static PartnerFollowGait DecideGait(float distToSlot, float distToHero)
        {
            if (distToHero > TeleportBeyondMeters) return PartnerFollowGait.Teleport;
            if (distToSlot <= ArriveMeters) return PartnerFollowGait.Idle;
            return distToSlot > RunBeyondMeters ? PartnerFollowGait.Run : PartnerFollowGait.Walk;
        }

        public static float SpeedFor(PartnerFollowGait gait, float distToSlot)
        {
            switch (gait)
            {
                // corre um pouco mais que o herói e acelera quanto mais longe ficou (alcança sem teleportar)
                case PartnerFollowGait.Run: return Math.Min(MaxCatchUpSpeed, RunSpeed + Math.Max(0f, distToSlot - RunBeyondMeters) * 0.55f);
                case PartnerFollowGait.Walk:
                    // desacelera perto do ponto (sem "patinar" no fim)
                    return Math.Max(1.2f, Math.Min(WalkSpeed, distToSlot * 2.4f));
                default: return 0f;
            }
        }

        /// <summary>Empurra o ponto para fora do raio do herói (nunca entra no corpo dele).</summary>
        public static void ResolveHeroSeparation(float heroX, float heroZ, ref float x, ref float z, float minSep = MinHeroSeparationMeters)
        {
            float dx = x - heroX, dz = z - heroZ;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d >= minSep) return;
            if (d < 1e-4f) { dx = -1f; dz = 0f; d = 1f; }
            x = heroX + dx / d * minSep;
            z = heroZ + dz / d * minSep;
        }
    }
}
