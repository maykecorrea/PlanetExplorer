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
        /// <summary>Margem de segurança fora de qualquer área telegrafada do Boss/inimigo.</summary>
        public const float HazardMarginMeters = 1.85f;
        /// <summary>Velocidade de fuga do parceiro ao escapar de AoE do Boss ou recuar com o herói.</summary>
        public const float EvadeRunSpeed = 9.4f;
        /// <summary>Janela de recuo contínuo após o herói parar de atacar e correr para longe.</summary>
        public const float DisengageHoldSeconds = 0.85f;

        /// <summary>
        /// Retorna true quando o herói parou de atacar (sem alvo vivo) e está correndo para longe da ameaça
        /// ou se afastando do parceiro — sinal claro de que a IA deve parar de atacar e correr junto!
        /// </summary>
        public static bool IsHeroDisengagingFromThreat(
            bool heroHasLiveTarget,
            float heroSpeed,
            float heroVelX,
            float heroVelZ,
            float heroX,
            float heroZ,
            float threatX,
            float threatZ,
            float distHeroToPartner)
        {
            if (heroHasLiveTarget) return false;
            if (heroSpeed < 1.15f) return false;

            float ax = heroX - threatX;
            float az = heroZ - threatZ;
            float distThreat = (float)Math.Sqrt(ax * ax + az * az);
            if (distThreat > 6.2f) return true;
            if (distHeroToPartner > 5.0f) return true;

            if (distThreat > 0.05f)
            {
                float invT = 1f / distThreat;
                float invV = 1f / heroSpeed;
                float awayDot = (ax * invT) * (heroVelX * invV) + (az * invT) * (heroVelZ * invV);
                if (awayDot > 0.12f) return true;
            }
            return false;
        }

        /// <summary>
        /// Verifica se (unitX, unitZ) está dentro de um perigo circular (ex.: Bolão de Luz / anel elemental)
        /// e devolve um ponto seguro fora do raio + margem, puxando na direção do herói quando possível.
        /// </summary>
        public static bool TryComputeCircleHazardEscape(
            float unitX,
            float unitZ,
            float centerX,
            float centerZ,
            float radiusMeters,
            float preferX,
            float preferZ,
            float safetyMargin,
            out float escapeX,
            out float escapeZ)
        {
            escapeX = unitX;
            escapeZ = unitZ;
            float safeR = radiusMeters + safetyMargin;
            float dx = unitX - centerX;
            float dz = unitZ - centerZ;
            float distSq = dx * dx + dz * dz;
            if (distSq >= safeR * safeR) return false;

            float dirX, dirZ;
            if (distSq > 0.04f)
            {
                float inv = 1f / (float)Math.Sqrt(distSq);
                dirX = dx * inv;
                dirZ = dz * inv;
                // Puxa suavemente na direção do herói se o herói também estiver fora/do mesmo lado
                float hx = preferX - centerX;
                float hz = preferZ - centerZ;
                float hLen = (float)Math.Sqrt(hx * hx + hz * hz);
                if (hLen > safeR * 0.85f)
                {
                    float hdx = hx / hLen, hdz = hz / hLen;
                    if (dirX * hdx + dirZ * hdz > -0.25f)
                    {
                        dirX = dirX * 0.65f + hdx * 0.35f;
                        dirZ = dirZ * 0.65f + hdz * 0.35f;
                        float n = (float)Math.Sqrt(dirX * dirX + dirZ * dirZ);
                        if (n > 1e-4f) { dirX /= n; dirZ /= n; }
                    }
                }
            }
            else
            {
                float hx = preferX - centerX;
                float hz = preferZ - centerZ;
                float hLen = (float)Math.Sqrt(hx * hx + hz * hz);
                if (hLen > 0.05f) { dirX = hx / hLen; dirZ = hz / hLen; }
                else { dirX = 1f; dirZ = 0f; }
            }

            float targetDist = safeR + 2.2f;
            escapeX = centerX + dirX * targetDist;
            escapeZ = centerZ + dirZ * targetDist;
            return true;
        }

        /// <summary>
        /// Verifica se (unitX, unitZ) está na faixa reta de um golpe (Raízes em Linha / Investida Charge do Boss)
        /// e calcula a esquiva lateral perpendicular mais curta para sair da faixa.
        /// </summary>
        public static bool TryComputeLaneHazardEscape(
            float unitX,
            float unitZ,
            float originX,
            float originZ,
            float dirX,
            float dirZ,
            float lengthMeters,
            float halfWidthMeters,
            float preferX,
            float preferZ,
            float safetyMargin,
            out float escapeX,
            out float escapeZ)
        {
            escapeX = unitX;
            escapeZ = unitZ;
            float dLen = (float)Math.Sqrt(dirX * dirX + dirZ * dirZ);
            if (dLen < 1e-4f) return false;
            dirX /= dLen; dirZ /= dLen;

            float dx = unitX - originX;
            float dz = unitZ - originZ;
            float along = dx * dirX + dz * dirZ;
            if (along < -1.0f || along > lengthMeters + safetyMargin) return false;

            // Perpendicular à direita: (-dirZ, dirX)
            float perpX = -dirZ;
            float perpZ = dirX;
            float side = dx * perpX + dz * perpZ;
            float safeHalf = halfWidthMeters + safetyMargin;
            if (Math.Abs(side) >= safeHalf) return false;

            float preferSide = (preferX - originX) * perpX + (preferZ - originZ) * perpZ;
            float sign = Math.Abs(side) > 0.35f ? (side >= 0f ? 1f : -1f) : (preferSide >= 0f ? 1f : -1f);
            float outDist = safeHalf + 2.1f;
            float clampedAlong = Math.Max(0f, Math.Min(lengthMeters, along));
            escapeX = originX + dirX * clampedAlong + perpX * (sign * outDist);
            escapeZ = originZ + dirZ * clampedAlong + perpZ * (sign * outDist);
            return true;
        }

        /// <summary>
        /// Verifica se (unitX, unitZ) está dentro de um cone telegrafado (ex.: Raízes Sísmicas em Cone)
        /// e calcula o ponto de fuga lateral/radial mais curto para fora do cone.
        /// </summary>
        public static bool TryComputeConeHazardEscape(
            float unitX,
            float unitZ,
            float originX,
            float originZ,
            float dirX,
            float dirZ,
            float radiusMeters,
            float halfAngleDeg,
            float preferX,
            float preferZ,
            float safetyMargin,
            out float escapeX,
            out float escapeZ)
        {
            escapeX = unitX;
            escapeZ = unitZ;
            float dLen = (float)Math.Sqrt(dirX * dirX + dirZ * dirZ);
            if (dLen < 1e-4f) return false;
            dirX /= dLen; dirZ /= dLen;

            float dx = unitX - originX;
            float dz = unitZ - originZ;
            float dist = (float)Math.Sqrt(dx * dx + dz * dz);
            float safeRadius = radiusMeters + safetyMargin;
            if (dist >= safeRadius) return false;

            float along = dx * dirX + dz * dirZ;
            if (along < -0.8f) return false;

            float perpX = -dirZ;
            float perpZ = dirX;
            float side = dx * perpX + dz * perpZ;
            float halfRad = (float)(halfAngleDeg * Math.PI / 180.0);
            float marginRad = (float)Math.Atan2(safetyMargin, Math.Max(1.6f, dist));
            float expandedHalfRad = Math.Min((float)(Math.PI * 0.48), halfRad + marginRad);

            if (dist > 0.05f)
            {
                float cos = along / dist;
                if (cos < (float)Math.Cos(expandedHalfRad)) return false;
            }

            float preferSide = (preferX - originX) * perpX + (preferZ - originZ) * perpZ;
            float sign = Math.Abs(side) > 0.35f ? (side >= 0f ? 1f : -1f) : (preferSide >= 0f ? 1f : -1f);

            // Se já está perto da borda externa do cone, correr pra fora radialmente pode ser mais curto
            float radialNeed = safeRadius + 1.8f - dist;
            float edgeAngle = (halfRad + marginRad + 0.24f) * sign;
            float ca = (float)Math.Cos(edgeAngle);
            float sa = (float)Math.Sin(edgeAngle);
            // Gira (dirX, dirZ) por edgeAngle no plano XZ
            float sideDirX = dirX * ca - dirZ * sa;
            float sideDirZ = dirX * sa + dirZ * ca;
            float keepDist = Math.Max(3.2f, dist);
            float sideEscX = originX + sideDirX * keepDist;
            float sideEscZ = originZ + sideDirZ * keepDist;
            float sideNeed = (float)Math.Sqrt((sideEscX - unitX) * (sideEscX - unitX) + (sideEscZ - unitZ) * (sideEscZ - unitZ));

            if (radialNeed < sideNeed && dist > 1.0f)
            {
                float rDist = safeRadius + 2.0f;
                escapeX = originX + (dx / dist) * rDist;
                escapeZ = originZ + (dz / dist) * rDist;
            }
            else
            {
                escapeX = sideEscX;
                escapeZ = sideEscZ;
            }
            return true;
        }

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

        /// <summary>
        /// Calcula o ponto tático de acompanhamento no mundo 3D refletindo a Formação Ativa escolhida pelo jogador
        /// (Cunha = flanco diagonal atrás, Arco = lateral aberto envolvente, Falange = guarda fechada ombro a ombro, Losango = escolta 360°).
        /// </summary>
        public static void ComputeFormationSlot(
            float heroX, float heroZ, float fwdX, float fwdZ,
            float keepDistance, float sideSign,
            PartyFormationKind formation,
            out float slotX, out float slotZ)
        {
            float len = (float)Math.Sqrt(fwdX * fwdX + fwdZ * fwdZ);
            if (len < 1e-4f) { fwdX = 0f; fwdZ = 1f; len = 1f; }
            fwdX /= len; fwdZ /= len;
            float rightX = fwdZ, rightZ = -fwdX;

            float backFactor;
            float sideMeters;
            switch (formation)
            {
                case PartyFormationKind.PhalanxLine:
                    backFactor = 0.25f;
                    sideMeters = Math.Max(1.45f, keepDistance * 0.62f);
                    break;
                case PartyFormationKind.CrescentArc:
                    backFactor = 0.55f;
                    sideMeters = Math.Max(1.85f, keepDistance * 0.92f);
                    break;
                case PartyFormationKind.StarDiamond:
                    backFactor = 0.78f;
                    sideMeters = Math.Max(1.75f, keepDistance * 0.80f);
                    break;
                default: // VanguardWedge
                    backFactor = 1.00f;
                    sideMeters = SideOffsetMeters;
                    break;
            }

            slotX = heroX - fwdX * (keepDistance * backFactor) + rightX * sideMeters * sideSign;
            slotZ = heroZ - fwdZ * (keepDistance * backFactor) + rightZ * sideMeters * sideSign;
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

    /// <summary>Formações táticas 3D selecionáveis na aba GRUPO (até 5 membros ativos).</summary>
    public enum PartyFormationKind
    {
        VanguardWedge = 0, // Cunha de Vanguarda (líder na ponta, flancos e retaguarda em V)
        CrescentArc = 1,   // Arco Astral (semicírculo equilibrado)
        PhalanxLine = 2,   // Linha de Falange (frente unida de combate)
        StarDiamond = 3    // Losango Estelar (ponta + 2 flancos abertos + 2 suportes recuados)
    }

    public struct PartyFormationSlotPose
    {
        public float X;
        public float Z;
        public float YawDeg;
        public string SlotLabelPt;
        public string SlotLabelEn;
    }

    /// <summary>
    /// Perfil tático completo de uma Formação do Grupo: mapa visual, vantagens, desvantagens,
    /// coordenadas normalizadas dos 5 pins sobre o mapa e multiplicadores reais aplicados em combate.
    /// </summary>
    public sealed class PartyFormationTacticalProfile
    {
        public PartyFormationKind Kind;
        public string TitlePt;
        public string TitleEn;
        public string ArchetypeBadgePt;
        public string ArchetypeBadgeEn;
        public string TaglinePt;
        public string TaglineEn;
        public string IdealForPt;
        public string IdealForEn;
        public string MapTextureResource;
        public string AccentHex;
        public string ShortSummaryPt;
        public string ShortSummaryEn;

        public string[] AdvantagesPt;
        public string[] AdvantagesEn;
        public string[] DisadvantagesPt;
        public string[] DisadvantagesEn;

        // Coordenadas normalizadas (0..1) dos 5 espaços exatamente sobre os pads da arte holotática
        public float[] SlotMapX;
        public float[] SlotMapY;

        // Multiplicadores reais de gameplay aplicados em combate
        public float PhysicalDamageMult = 1f;
        public float MagicalDamageMult = 1f;
        public float PhysicalDamageTakenMult = 1f;
        public float MagicDamageTakenMult = 1f;
        public float CritChanceBonus;
        public float HealingAndMpMult = 1f;
        public float MoveAndAttackSpeedMult = 1f;
        public float RearGuardDamageTakenMult = 1f;
    }

    /// <summary>
    /// Geometria pura e regras táticas de combate das 4 formações 3D do grupo (palco da aba GRUPO — até 5 espaços ativos).
    /// A câmera do palco fica em +Z olhando para -Z; Yaw 0° olha direto para a câmera (+Z).
    /// </summary>
    public static class PartyFormationLayoutRules
    {
        public const int MaxFormationSlots = 5;

        public const string MapVanguardWedgeResource = "Textures/UI/party/map_formation_vanguard_wedge";
        public const string MapCrescentArcResource   = "Textures/UI/party/map_formation_crescent_arc";
        public const string MapPhalanxLineResource   = "Textures/UI/party/map_formation_phalanx_line";
        public const string MapStarDiamondResource   = "Textures/UI/party/map_formation_star_diamond";

        private static readonly PartyFormationTacticalProfile VanguardProfile = new PartyFormationTacticalProfile
        {
            Kind = PartyFormationKind.VanguardWedge,
            TitlePt = "Cunha de Vanguarda",
            TitleEn = "Vanguard Wedge",
            ArchetypeBadgePt = "ATAQUE PERFURANTE",
            ArchetypeBadgeEn = "SPEARHEAD ASSAULT",
            TaglinePt = "Líder na ponta da lança rompendo a defesa inimiga enquanto os flancos aceleram a ofensiva.",
            TaglineEn = "Leader at the spearhead shattering enemy lines while wingmen press the assault.",
            IdealForPt = "Chefes agressivos, embates rápidos e equipes focadas em dano físico corpo a corpo.",
            IdealForEn = "Aggressive bosses, fast clears, and melee-focused physical damage teams.",
            MapTextureResource = MapVanguardWedgeResource,
            AccentHex = "#F5C85B",
            ShortSummaryPt = "+14% Dano Físico · +10% Crítico · -10% Defesa",
            ShortSummaryEn = "+14% Phys DMG · +10% Crit · -10% Defense",
            AdvantagesPt = new[]
            {
                "+14% de Dano Físico para todo o esquadrão na investida frontal",
                "+10% de Chance Crítica ao atacar inimigos na linha de frente",
                "+8% de Velocidade de Avanço e perseguição tática dos aliados"
            },
            AdvantagesEn = new[]
            {
                "+14% Physical Damage for the entire squad on frontal assault",
                "+10% Critical Hit Chance when engaging frontline targets",
                "+8% Advance Speed and faster ally pursuit"
            },
            DisadvantagesPt = new[]
            {
                "-10% de Defesa Física contra golpes laterais e contra-ataques",
                "-8% de Resistência Mágica quando cercado por ataques em área"
            },
            DisadvantagesEn = new[]
            {
                "-10% Physical Defense against flanking strikes and counters",
                "-8% Magic Resistance when caught in area spells"
            },
            SlotMapX = new[] { 0.50f, 0.38f, 0.62f, 0.25f, 0.75f },
            SlotMapY = new[] { 0.42f, 0.56f, 0.56f, 0.73f, 0.73f },
            PhysicalDamageMult = 1.14f,
            MagicalDamageMult = 1.02f,
            PhysicalDamageTakenMult = 1.10f,
            MagicDamageTakenMult = 1.08f,
            CritChanceBonus = 0.10f,
            HealingAndMpMult = 1.00f,
            MoveAndAttackSpeedMult = 1.08f,
            RearGuardDamageTakenMult = 1.00f
        };

        private static readonly PartyFormationTacticalProfile CrescentProfile = new PartyFormationTacticalProfile
        {
            Kind = PartyFormationKind.CrescentArc,
            TitlePt = "Arco Astral",
            TitleEn = "Astral Crescent",
            ArchetypeBadgePt = "FOGO CRUZADO & ARCANA",
            ArchetypeBadgeEn = "CROSSFIRE & ARCANA",
            TaglinePt = "Semicírculo envolvente que abre campo de visão total para magos, arqueiros e curandeiros.",
            TaglineEn = "Sweeping crescent opening full line of sight for casters, rangers, and healers.",
            IdealForPt = "Combates contra grupos numerosos, composições mágicas/à distância e lutas prolongadas.",
            IdealForEn = "Multi-enemy encounters, magical/ranged compositions, and sustained fights.",
            MapTextureResource = MapCrescentArcResource,
            AccentHex = "#52E4FF",
            ShortSummaryPt = "+15% Dano Mágico · +12% Curas/MP · -12% Def. Física",
            ShortSummaryEn = "+15% Magic DMG · +12% Healing/MP · -12% Phys Def",
            AdvantagesPt = new[]
            {
                "+15% de Dano Mágico e elemental em habilidades e disparos à distância",
                "+12% de eficiência em Curas, Escudos e recuperação de MP em combate",
                "+10% de dispersão lateral — reduz risco de atingir todo o grupo em um golpe"
            },
            AdvantagesEn = new[]
            {
                "+15% Magical and elemental damage on spells and ranged attacks",
                "+12% Healing, barrier efficiency, and MP recovery in battle",
                "+10% lateral spread — lowers risk of multi-target AoE hits"
            },
            DisadvantagesPt = new[]
            {
                "-12% de Defesa Física em combate corpo a corpo fechado",
                "-6% de Dano Físico direto quando inimigos rompem o semicírculo"
            },
            DisadvantagesEn = new[]
            {
                "-12% Physical Defense in close-quarters melee combat",
                "-6% direct Physical Damage when enemies breach the crescent"
            },
            SlotMapX = new[] { 0.50f, 0.31f, 0.69f, 0.19f, 0.81f },
            SlotMapY = new[] { 0.72f, 0.64f, 0.64f, 0.49f, 0.49f },
            PhysicalDamageMult = 0.94f,
            MagicalDamageMult = 1.15f,
            PhysicalDamageTakenMult = 1.12f,
            MagicDamageTakenMult = 0.95f,
            CritChanceBonus = 0.03f,
            HealingAndMpMult = 1.12f,
            MoveAndAttackSpeedMult = 1.02f,
            RearGuardDamageTakenMult = 0.95f
        };

        private static readonly PartyFormationTacticalProfile PhalanxProfile = new PartyFormationTacticalProfile
        {
            Kind = PartyFormationKind.PhalanxLine,
            TitlePt = "Falange",
            TitleEn = "Phalanx Line",
            ArchetypeBadgePt = "MURALHA BLINDADA",
            ArchetypeBadgeEn = "ARMORED FORTRESS",
            TaglinePt = "Linha de escudos unida ombro a ombro criando uma barreira impenetrável contra chefes pesados.",
            TaglineEn = "Shoulder-to-shoulder shield wall forming an impenetrable fortress against heavy bosses.",
            IdealForPt = "Chefes colossais, ondas de monstros pesados e proteção de aliados com vida baixa.",
            IdealForEn = "Colossal bosses, heavy monster waves, and surviving lethal burst damage.",
            MapTextureResource = MapPhalanxLineResource,
            AccentHex = "#78C2FF",
            ShortSummaryPt = "-18% Dano Físico · -14% Dano Mágico · -12% Velocidade",
            ShortSummaryEn = "-18% Phys Taken · -14% Magic Taken · -12% Speed",
            AdvantagesPt = new[]
            {
                "-18% de Dano Físico recebido por todo o esquadrão na linha blindada",
                "-14% de Dano Mágico e elemental absorvido pela barreira hexagonal",
                "Estabilidade máxima: parceiros mantêm guarda colada ao Líder"
            },
            AdvantagesEn = new[]
            {
                "-18% Physical Damage taken by the entire squad behind the shield wall",
                "-14% Magical and elemental damage absorbed by the barrier",
                "Maximum stability: allies hold tight guard beside the Leader"
            },
            DisadvantagesPt = new[]
            {
                "-12% de Velocidade de Movimento e ritmo de ataques básicos",
                "-8% de Chance Crítica por priorizar postura defensiva fechada"
            },
            DisadvantagesEn = new[]
            {
                "-12% Movement Speed and basic attack cadence",
                "-8% Critical Chance due to compact defensive stance"
            },
            SlotMapX = new[] { 0.50f, 0.36f, 0.64f, 0.24f, 0.76f },
            SlotMapY = new[] { 0.56f, 0.53f, 0.53f, 0.48f, 0.48f },
            PhysicalDamageMult = 0.96f,
            MagicalDamageMult = 0.96f,
            PhysicalDamageTakenMult = 0.82f,
            MagicDamageTakenMult = 0.86f,
            CritChanceBonus = -0.08f,
            HealingAndMpMult = 1.06f,
            MoveAndAttackSpeedMult = 0.88f,
            RearGuardDamageTakenMult = 0.85f
        };

        private static readonly PartyFormationTacticalProfile StarDiamondProfile = new PartyFormationTacticalProfile
        {
            Kind = PartyFormationKind.StarDiamond,
            TitlePt = "Losango Estelar",
            TitleEn = "Star Diamond",
            ArchetypeBadgePt = "EQUILÍBRIO 360°",
            ArchetypeBadgeEn = "360° ANTI-AMBUSH",
            TaglinePt = "Perímetro estelar completo com cobertura em 360° e santuário seguro para a dupla de retaguarda.",
            TaglineEn = "Full 360-degree stellar perimeter with a protected sanctuary for the twin rear supports.",
            IdealForPt = "Exploração de masmorras, emboscadas de todos os lados e grupos híbridos (Tanque + Dano + Cura).",
            IdealForEn = "Dungeon exploration, multi-directional ambushes, and balanced hybrid parties.",
            MapTextureResource = MapStarDiamondResource,
            AccentHex = "#48F0A8",
            ShortSummaryPt = "+8% Dano Geral · -16% Dano na Retaguarda · -6% Explosão",
            ShortSummaryEn = "+8% All DMG · -16% Rear Damage Taken · -6% Burst",
            AdvantagesPt = new[]
            {
                "-16% de Dano recebido pelos aliados nos espaços de suporte/retaguarda",
                "+8% de Dano Físico e Mágico equilibrado contra alvos em qualquer ângulo",
                "Proteção 360° anti-emboscada com +6% de recuperação vital contínua"
            },
            AdvantagesEn = new[]
            {
                "-16% Damage taken by allies positioned in the protected rear support slots",
                "+8% balanced Physical and Magical damage from any direction",
                "360° anti-ambush coverage with +6% sustained healing boost"
            },
            DisadvantagesPt = new[]
            {
                "-6% de teto de dano explosivo em comparação à Cunha ou ao Arco Astral",
                "Menor redução bruta no Líder de frente em comparação à Falange"
            },
            DisadvantagesEn = new[]
            {
                "-6% peak burst ceiling compared to Wedge or Astral Crescent",
                "Lower raw frontal damage reduction on the Leader than Phalanx"
            },
            SlotMapX = new[] { 0.50f, 0.30f, 0.70f, 0.36f, 0.64f },
            SlotMapY = new[] { 0.27f, 0.42f, 0.42f, 0.70f, 0.70f },
            PhysicalDamageMult = 1.08f,
            MagicalDamageMult = 1.08f,
            PhysicalDamageTakenMult = 0.94f,
            MagicDamageTakenMult = 0.94f,
            CritChanceBonus = 0.04f,
            HealingAndMpMult = 1.06f,
            MoveAndAttackSpeedMult = 1.00f,
            RearGuardDamageTakenMult = 0.84f
        };

        public static PartyFormationTacticalProfile GetTacticalProfile(PartyFormationKind kind)
        {
            switch (kind)
            {
                case PartyFormationKind.CrescentArc: return CrescentProfile;
                case PartyFormationKind.PhalanxLine: return PhalanxProfile;
                case PartyFormationKind.StarDiamond: return StarDiamondProfile;
                default:                             return VanguardProfile;
            }
        }

        public static string FormationTitle(PartyFormationKind kind, bool english = false)
        {
            var p = GetTacticalProfile(kind);
            return english ? p.TitleEn : p.TitlePt;
        }

        public static string FormationSubtitle(PartyFormationKind kind, bool english = false)
        {
            var p = GetTacticalProfile(kind);
            return english ? p.TaglineEn : p.TaglinePt;
        }

        /// <summary>
        /// Posição local (X, Z) e ângulo Yaw (graus) para cada espaço ativo (0 = Líder, 1..4 = Aliados)
        /// no palco 3D de formação, sem sobreposição de corpos.
        /// </summary>
        public static PartyFormationSlotPose GetSlotPose(PartyFormationKind kind, int slotIndex)
        {
            int idx = Math.Max(0, Math.Min(MaxFormationSlots - 1, slotIndex));
            switch (kind)
            {
                case PartyFormationKind.CrescentArc:
                    switch (idx)
                    {
                        case 0:  return new PartyFormationSlotPose { X =  0.00f, Z =  0.35f, YawDeg =   0f, SlotLabelPt = "Líder · Centro",     SlotLabelEn = "Leader · Center" };
                        case 1:  return new PartyFormationSlotPose { X = -1.35f, Z =  0.65f, YawDeg =  16f, SlotLabelPt = "Arco Esq.",          SlotLabelEn = "Left Arc" };
                        case 2:  return new PartyFormationSlotPose { X =  1.35f, Z =  0.65f, YawDeg = -16f, SlotLabelPt = "Arco Dir.",          SlotLabelEn = "Right Arc" };
                        case 3:  return new PartyFormationSlotPose { X = -2.35f, Z =  1.25f, YawDeg =  26f, SlotLabelPt = "Ponta Esq.",         SlotLabelEn = "Left Wing" };
                        default: return new PartyFormationSlotPose { X =  2.35f, Z =  1.25f, YawDeg = -26f, SlotLabelPt = "Ponta Dir.",         SlotLabelEn = "Right Wing" };
                    }
                case PartyFormationKind.PhalanxLine:
                    switch (idx)
                    {
                        case 0:  return new PartyFormationSlotPose { X =  0.00f, Z =  0.75f, YawDeg =   0f, SlotLabelPt = "Líder · Vanguarda",  SlotLabelEn = "Leader · Vanguard" };
                        case 1:  return new PartyFormationSlotPose { X = -1.25f, Z =  0.70f, YawDeg =   8f, SlotLabelPt = "Linha Esq.",         SlotLabelEn = "Left Line" };
                        case 2:  return new PartyFormationSlotPose { X =  1.25f, Z =  0.70f, YawDeg =  -8f, SlotLabelPt = "Linha Dir.",         SlotLabelEn = "Right Line" };
                        case 3:  return new PartyFormationSlotPose { X = -2.45f, Z =  0.55f, YawDeg =  14f, SlotLabelPt = "Escudo Esq.",        SlotLabelEn = "Left Shield" };
                        default: return new PartyFormationSlotPose { X =  2.45f, Z =  0.55f, YawDeg = -14f, SlotLabelPt = "Escudo Dir.",        SlotLabelEn = "Right Shield" };
                    }
                case PartyFormationKind.StarDiamond:
                    switch (idx)
                    {
                        case 0:  return new PartyFormationSlotPose { X =  0.00f, Z =  1.20f, YawDeg =   0f, SlotLabelPt = "Líder · Ponta",      SlotLabelEn = "Leader · Spear" };
                        case 1:  return new PartyFormationSlotPose { X = -1.75f, Z =  0.20f, YawDeg =  18f, SlotLabelPt = "Flanco Esq.",        SlotLabelEn = "Left Flank" };
                        case 2:  return new PartyFormationSlotPose { X =  1.75f, Z =  0.20f, YawDeg = -18f, SlotLabelPt = "Flanco Dir.",        SlotLabelEn = "Right Flank" };
                        case 3:  return new PartyFormationSlotPose { X = -0.95f, Z = -1.05f, YawDeg =   8f, SlotLabelPt = "Suporte Esq.",       SlotLabelEn = "Left Support" };
                        default: return new PartyFormationSlotPose { X =  0.95f, Z = -1.05f, YawDeg =  -8f, SlotLabelPt = "Suporte Dir.",       SlotLabelEn = "Right Support" };
                    }
                default: // VanguardWedge
                    switch (idx)
                    {
                        case 0:  return new PartyFormationSlotPose { X =  0.00f, Z =  1.05f, YawDeg =   0f, SlotLabelPt = "Líder · Vértice",    SlotLabelEn = "Leader · Apex" };
                        case 1:  return new PartyFormationSlotPose { X = -1.30f, Z =  0.15f, YawDeg =  14f, SlotLabelPt = "Flanco Esq.",        SlotLabelEn = "Left Wing" };
                        case 2:  return new PartyFormationSlotPose { X =  1.30f, Z =  0.15f, YawDeg = -14f, SlotLabelPt = "Flanco Dir.",        SlotLabelEn = "Right Wing" };
                        case 3:  return new PartyFormationSlotPose { X = -2.25f, Z = -0.85f, YawDeg =  22f, SlotLabelPt = "Retaguarda Esq.",    SlotLabelEn = "Left Rear" };
                        default: return new PartyFormationSlotPose { X =  2.25f, Z = -0.85f, YawDeg = -22f, SlotLabelPt = "Retaguarda Dir.",    SlotLabelEn = "Right Rear" };
                    }
            }
        }
    }
}
