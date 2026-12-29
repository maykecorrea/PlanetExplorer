using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>Como a habilidade entrega o golpe no mundo em tempo real.</summary>
    public enum SkillDeliveryType
    {
        Single = 0,         // golpe corpo a corpo num alvo (comportamento atual)
        BlinkStrike = 1,    // teleporta para as costas do alvo (Passo Dimensional / Salto de Sombra)
        AreaAtTarget = 2,   // área centrada no alvo (cruz/diamante/"em área")
        AreaAroundSelf = 3, // área em volta do herói ("adjacentes", "ao redor", "360°")
        Projectile = 4,     // projétil com voo e impacto ("disparo", "projeta", "arremesso")
        Dash = 5,           // investida até o alvo ("avanço", "investida")
        Cone = 6,           // leque/cone frontal
        LineBeam = 7,       // feixe/corte em linha reta ("em linha", "feixe")
        GroundTarget = 8    // mira no chão (cursor): "chuva", "saraivada", "bombardeio", "cometas"
    }

    public enum SupportGesture { Heal = 0, Buff = 1, Summon = 2 }

    /// <summary>De onde vem o ponto mirado de uma skill de mira no chão.</summary>
    public enum GroundTargetAimSource { SelectedTarget = 0, CursorGround = 1, CasterFacing = 2 }

    /// <summary>Entrega resolvida de uma skill: tudo em metros, derivado do registro (texto Mechanics + RangeMax
    /// do ClassSkillBarSlotData/ArcanaSkillEntry e Shape/AoeRadius do JobCatalog quando a skill existe lá).</summary>
    public sealed class SkillDeliverySpec
    {
        public string SkillId;
        public SkillDeliveryType Type;
        public float RangeMeters;
        public float RadiusMeters;        // área (ou explosão do projétil); 0 = sem área
        public float ConeCosHalfAngle;
        public float HalfWidthMeters;     // feixe / projétil
        public string Keyword;            // palavra do registro que decidiu o tipo (auditoria)
        /// <summary>Raio só para telegraph/VFX: skills globais (40 m) desenham um anel de no máx. 12 m; o acerto usa <see cref="RadiusMeters"/>.</summary>
        public float VisualRadiusMeters => RadiusMeters > 12f ? 12f : RadiusMeters;
    }

    /// <summary>
    /// Regras puras (sem cena) de tipo de skill e resolução de acerto. Nenhum número de dano aqui:
    /// cada alvo atingido usa a fórmula documentada já existente (PerformHeroStrike → CombatEarlyGameBalanceSystem).
    /// </summary>
    public static class SkillDeliveryRules
    {
        /// <summary>Unidade de alcance das skills (1 "tile" de combate). Fixa em 1,6 m: o mapa da Zona A foi ampliado
        /// (tile do grid A = 3,2 m), mas o alcance das skills continua o mesmo em todos os cenários.</summary>
        public const float TileMeters = 1.6f;

        /// <summary>Meia-abertura do cone = arco "Frente" oficial (FFXIEnvironmentAndPhysicsSystem.ComputeFreeRoamArc: dot ≥ 0,45 ≈ ±63°).</summary>
        public const float ConeCosHalfAngleFront = 0.45f;

        /// <summary>Corpo do Colosso: o mesmo +2,2 m que o combate já soma ao alcance contra o Boss.</summary>
        public const float BossBodyRadiusMeters = 2.2f;

        // Constantes de apresentação/jogo SEM número na doc (ajustáveis; listadas no relatório):
        public const float ProjectileSpeedMetersPerSecond = 22f;
        public const float LineHalfWidthMeters = 0.5f * TileMeters;   // meia célula para cada lado
        public const float ProjectileHitRadiusMeters = 0.5f * TileMeters;
        public const float GridProbeStepMeters = 0.2f;                // passo da validação no grid 1/0

        /// <summary>Raio das skills "em todos os inimigos / pelo mapa / em toda a arena" (global): cobre qualquer luta da zona.
        /// Antes elas caíam em alvo único (ou numa cruz de 4 m) e só acertavam o alvo atual.</summary>
        public const float GlobalRadiusMeters = 40f;

        // ===== Palavras do registro (Mechanics) =====
        private static readonly string[] KOffensiveInBuff = { "ataca", "devastand", "inimigo", "corte" };
        private static readonly string[] KSummon = { "invoca" };
        private static readonly string[] KGlobal = { "todos os inimigos", "pelo mapa", "área global", "area global", "toda a arena" };
        private static readonly string[] KLine = { "em linha", "feixe", "railgun" };
        private static readonly string[] KGround = { "saraivada", "chuva", "bombardeio", "cometas", "despencam", "meteoro" };
        private static readonly string[] KCone = { "leque", "cone", "frontal" };
        private static readonly string[] KDash = { "avanço", "avanco", "investida", "arremet" };
        private static readonly string[] KSelf = { "adjacentes", "ao redor", "em volta", "circular", "360" };
        private static readonly string[] KProjectile = { "dispar", "projet", "arremess", "flecha", "tiro ", "lança ", "onda" };
        private static readonly string[] KArea = { "área", "area ", "cruz", "diamante", "explos" };
        private static readonly string[] KBigArea = { "grande", "gigante", "diamante", "ultimate", "toda a arena", "global" };

        private static readonly Dictionary<string, SkillDeliverySpec> _cache =
            new Dictionary<string, SkillDeliverySpec>(StringComparer.OrdinalIgnoreCase);

        private static string Hit(string lowerText, string[] keys)
        {
            if (string.IsNullOrEmpty(lowerText)) return null;
            for (int i = 0; i < keys.Length; i++)
                if (lowerText.IndexOf(keys[i], StringComparison.Ordinal) >= 0) return keys[i];
            return null;
        }

        public static bool IsBlinkBehindSkill(string skillId)
            => skillId == "anu_passo_dimensional"
            || skillId == "esp_shadow_step"
            || string.Equals(skillId, ClonePathCatalog.EteDobraRealidade, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// A barra marca como buff qualquer texto com "concede"/"ativa " (ClassSkillBarAndCooldownSystem), inclusive
        /// skills que atacam ("ataca rápido e concede Haste", "devastando inimigos e concedendo Haste"). Essas são
        /// ofensivas no mundo; cura e invocações nunca são reclassificadas.
        /// </summary>
        public static bool IsOffensiveDespiteBuffFlag(bool isHeal, bool isBuff, string mechanics)
        {
            if (isHeal || !isBuff) return false;
            string lower = (mechanics ?? "").ToLowerInvariant();
            if (Hit(lower, KSummon) != null) return false;
            return Hit(lower, KOffensiveInBuff) != null;
        }

        /// <summary>
        /// Sobrecarga com <paramref name="skillId"/>: garante que invocações como o Espectro do Vazio ou <c>inv_*</c>
        /// nunca sejam desviadas para ataque AoE ofensivo, independentemente do texto descritivo.
        /// </summary>
        public static bool IsOffensiveDespiteBuffFlag(bool isHeal, bool isBuff, string mechanics, string skillId)
        {
            if (!string.IsNullOrEmpty(skillId)
                && (VoidSpecterSummonRules.IsVoidSpecterSkill(skillId)
                    || skillId.StartsWith("inv_", StringComparison.OrdinalIgnoreCase)))
                return false;
            return IsOffensiveDespiteBuffFlag(isHeal, isBuff, mechanics);
        }

        public static SupportGesture ClassifySupportGesture(bool isHeal, string mechanics, string skillId)
        {
            string t = (mechanics ?? "").ToLowerInvariant();
            if (string.Equals(skillId, ClonePathCatalog.VazInvocarEspectro, StringComparison.OrdinalIgnoreCase)
                || Hit(t, KSummon) != null
                || (skillId != null && skillId.StartsWith("inv_", StringComparison.OrdinalIgnoreCase)))
                return SupportGesture.Summon;
            return isHeal ? SupportGesture.Heal : SupportGesture.Buff;
        }

        /// <summary>Entrega da skill de um slot da barra (cacheada por id).</summary>
        public static SkillDeliverySpec ForSlot(ClassSkillBarSlotData s)
        {
            if (s == null) return Classify(null, null, 1, TargetShape.Single, 0);
            if (!string.IsNullOrEmpty(s.SkillId) && _cache.TryGetValue(s.SkillId, out var cached)) return cached;
            var job = string.IsNullOrEmpty(s.SkillId) ? null : JobCatalog.GetSkill(s.SkillId);
            var spec = Classify(s.SkillId, s.Description, s.RangeMax,
                job != null ? job.Shape : TargetShape.Single, job != null ? job.AoeRadius : 0);
            if (!string.IsNullOrEmpty(s.SkillId)) _cache[s.SkillId] = spec;
            return spec;
        }

        /// <summary>
        /// Tipo pela descrição oficial (Mechanics) + alcance (RangeMax, em células de 1,6 m) + forma do JobCatalog.
        /// Raio: AoeRadius do JobCatalog; sem ele, 1 célula (padrão "cruz", JobCatalog AoeRadius=1) ou 2 células para
        /// "grande/gigante/diamante/Ultimate" (padrão "diamante"/Ultimate, JobCatalog AoeRadius=2). A forma em células
        /// vira um círculo de (raio + 0,5) células no mundo contínuo (cobre a célula inteira da borda).
        /// </summary>
        public static SkillDeliverySpec Classify(string skillId, string mechanics, int rangeMaxTiles, TargetShape jobShape, int jobAoeRadiusTiles)
        {
            string t = (mechanics ?? "").ToLowerInvariant();
            int rangeTiles = Math.Max(1, rangeMaxTiles);
            var spec = new SkillDeliverySpec
            {
                SkillId = skillId,
                Type = SkillDeliveryType.Single,
                RangeMeters = rangeTiles <= 2 ? 2.4f : rangeTiles * TileMeters, // = SlotRangeMeters do combate
                ConeCosHalfAngle = ConeCosHalfAngleFront,
                HalfWidthMeters = LineHalfWidthMeters
            };
            int radiusTiles = jobAoeRadiusTiles > 0 ? jobAoeRadiusTiles : (Hit(t, KBigArea) != null ? 2 : 1);
            float radiusM = (radiusTiles + 0.5f) * TileMeters;

            if (TryClassifyClonePathSkill(skillId, spec)) return spec; // antes do blink: a Dobra da Realidade leva o raio da pós-imagem
            if (IsBlinkBehindSkill(skillId)) { spec.Type = SkillDeliveryType.BlinkStrike; spec.Keyword = "blink"; return spec; }
            if (SpecialCosmicMageClassSystem.IsDualMeteorSkill(skillId))
            {
                // Meteoro de Luz e Escuridão: SEMPRE alvo único marcado (nunca AoE no chão!)
                spec.Type = SkillDeliveryType.Single;
                spec.RadiusMeters = 0f;
                spec.Keyword = "dual_meteor_single";
                return spec;
            }
            if (string.Equals(skillId, SpecialCosmicMageClassSystem.SkillGroundId, StringComparison.OrdinalIgnoreCase))
            {
                spec.Type = SkillDeliveryType.GroundTarget;
                spec.RadiusMeters = (2 + 0.5f) * TileMeters;
                spec.Keyword = "ground_resonance";
                return spec;
            }
            if (string.Equals(skillId, SpecialCosmicMageClassSystem.SkillChain1Id, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(skillId, SpecialCosmicMageClassSystem.SkillChain2Id, StringComparison.OrdinalIgnoreCase))
            {
                spec.Type = SkillDeliveryType.Projectile;
                spec.HalfWidthMeters = ProjectileHitRadiusMeters;
                spec.RadiusMeters = 0f;
                spec.Keyword = "cosmic_chain";
                return spec;
            }

            string k;
            if ((k = Hit(t, KGlobal)) != null)
            {
                // "todos os inimigos" / "pelo mapa" / "toda a arena": área global em volta do herói (não só o alvo atual)
                spec.Type = SkillDeliveryType.AreaAroundSelf;
                spec.RadiusMeters = GlobalRadiusMeters;
                spec.Keyword = "global:" + k;
                return spec;
            }
            if ((k = Hit(t, KLine)) != null) { spec.Type = SkillDeliveryType.LineBeam; spec.Keyword = k; return spec; }
            if ((k = Hit(t, KGround)) != null) { spec.Type = SkillDeliveryType.GroundTarget; spec.RadiusMeters = radiusM; spec.Keyword = k; return spec; }
            if ((k = Hit(t, KCone)) != null) { spec.Type = SkillDeliveryType.Cone; spec.Keyword = k; return spec; }
            if ((k = Hit(t, KDash)) != null && t.IndexOf("para trás", StringComparison.Ordinal) < 0)
            { spec.Type = SkillDeliveryType.Dash; spec.Keyword = k; return spec; }
            if ((k = Hit(t, KSelf)) != null) { spec.Type = SkillDeliveryType.AreaAroundSelf; spec.RadiusMeters = radiusM; spec.Keyword = k; return spec; }
            if ((k = Hit(t, KProjectile)) != null && rangeTiles >= 3)
            {
                spec.Type = SkillDeliveryType.Projectile;
                spec.HalfWidthMeters = ProjectileHitRadiusMeters;
                string ka = Hit(t, KArea);
                if (ka != null) spec.RadiusMeters = radiusM; // projétil que explode em área
                spec.Keyword = ka != null ? k + "+" + ka : k;
                return spec;
            }
            k = Hit(t, KArea);
            if (k == null && t.IndexOf("ultimate", StringComparison.Ordinal) >= 0 && t.IndexOf("inimigos", StringComparison.Ordinal) >= 0)
                k = "ultimate_inimigos"; // "Ultimate ... transforma inimigos em estátua": plural = grupo em volta do alvo, não alvo único
            if (k != null || jobShape != TargetShape.Single)
            {
                spec.Type = rangeTiles <= 1 ? SkillDeliveryType.AreaAroundSelf : SkillDeliveryType.AreaAtTarget;
                spec.RadiusMeters = radiusM;
                spec.Keyword = k ?? ("JobCatalog." + jobShape);
                return spec;
            }
            spec.Keyword = "-";
            return spec;
        }

        private static bool TryClassifyClonePathSkill(string skillId, SkillDeliverySpec spec)
        {
            if (string.IsNullOrEmpty(skillId) || !ClonePathCatalog.TryGetSkill(skillId, out _))
                return false;

            switch (skillId.ToLowerInvariant())
            {
                // ---- Caminho do Sol ----
                case ClonePathCatalog.SolChamaAurora:
                    spec.Type = SkillDeliveryType.Projectile;
                    spec.HalfWidthMeters = ProjectileHitRadiusMeters;
                    spec.RadiusMeters = (1 + 0.5f) * TileMeters; // projétil solar explosivo em pequena área
                    spec.Keyword = "clone_sol_projectile_aoe";
                    return true;
                case ClonePathCatalog.SolRaioHelio:
                    spec.Type = SkillDeliveryType.LineBeam;
                    spec.HalfWidthMeters = LineHalfWidthMeters * 1.15f;
                    spec.Keyword = "clone_sol_beam";
                    return true;
                case ClonePathCatalog.SolPilaresFogo:
                    spec.Type = SkillDeliveryType.GroundTarget;
                    spec.RadiusMeters = (2 + 0.5f) * TileMeters; // 4.0 m
                    spec.Keyword = "clone_sol_pillars";
                    return true;
                case ClonePathCatalog.SolJulgamentoRadiante:
                    spec.Type = SkillDeliveryType.Cone;
                    spec.ConeCosHalfAngle = 0.35f; // cone largo purificador
                    spec.Keyword = "clone_sol_cone_heal";
                    return true;
                case ClonePathCatalog.SolSupernovaEterna:
                    spec.Type = SkillDeliveryType.AreaAroundSelf;
                    spec.RadiusMeters = (4 + 0.5f) * TileMeters; // 7.2 m ULTIMATE AoE gigante!
                    spec.Keyword = "clone_sol_ultimate_aoe";
                    return true;

                // ---- Caminho do Vazio ----
                case ClonePathCatalog.VazToqueEntropia:
                    spec.Type = SkillDeliveryType.Single;
                    spec.RadiusMeters = 0f;
                    spec.Keyword = "clone_vaz_single";
                    return true;
                case ClonePathCatalog.VazNevoaVenenosa:
                    spec.Type = SkillDeliveryType.AreaAtTarget;
                    spec.RadiusMeters = (2 + 0.5f) * TileMeters; // 4.0 m
                    spec.Keyword = "clone_vaz_poison_aoe";
                    return true;
                case ClonePathCatalog.VazMaldicaoAbissal:
                    spec.Type = SkillDeliveryType.AreaAtTarget;
                    spec.RadiusMeters = (2 + 0.5f) * TileMeters; // 4.0 m
                    spec.Keyword = "clone_vaz_curse_aoe";
                    return true;
                case ClonePathCatalog.VazChuvaMeteoros:
                    spec.Type = SkillDeliveryType.GroundTarget;
                    spec.RadiusMeters = (2.5f + 0.5f) * TileMeters; // 4.8 m
                    spec.Keyword = "clone_vaz_meteors";
                    return true;
                case ClonePathCatalog.VazBuracoNegro:
                    spec.Type = SkillDeliveryType.GroundTarget;
                    spec.RadiusMeters = (3 + 0.5f) * TileMeters; // 5.6 m vórtice gravitacional
                    spec.Keyword = "clone_vaz_blackhole";
                    return true;
                case ClonePathCatalog.VazColapsoApocalipse:
                    spec.Type = SkillDeliveryType.GroundTarget;
                    spec.RadiusMeters = (4.2f + 0.5f) * TileMeters; // 7.52 m ULTIMATE AoE gigante!
                    spec.Keyword = "clone_vaz_ultimate_aoe";
                    return true;

                // ---- Caminho do Eterno ----
                case ClonePathCatalog.EteLaminaCronos:
                    spec.Type = SkillDeliveryType.Single;
                    spec.RadiusMeters = 0f;
                    spec.Keyword = "clone_ete_single";
                    return true;
                case ClonePathCatalog.EteCampoEstase:
                    spec.Type = SkillDeliveryType.AreaAtTarget;
                    spec.RadiusMeters = (2 + 0.5f) * TileMeters; // 4.0 m domo temporal
                    spec.Keyword = "clone_ete_stasis_aoe";
                    return true;
                case ClonePathCatalog.EteDobraRealidade:
                    spec.Type = SkillDeliveryType.BlinkStrike;
                    spec.RadiusMeters = (1.5f + 0.5f) * TileMeters; // raio da explosão de pós-imagem
                    spec.Keyword = "clone_ete_blink_fold";
                    return true;
                case ClonePathCatalog.EteFraturaEspaco:
                    spec.Type = SkillDeliveryType.LineBeam;
                    spec.HalfWidthMeters = LineHalfWidthMeters * 1.25f;
                    spec.Keyword = "clone_ete_fracture_beam";
                    return true;
                case ClonePathCatalog.EteJuizoEternidade:
                    spec.Type = SkillDeliveryType.AreaAroundSelf;
                    spec.RadiusMeters = (4.2f + 0.5f) * TileMeters; // 7.52 m ULTIMATE AoE gigante!
                    spec.Keyword = "clone_ete_ultimate_aoe";
                    return true;

                default:
                    // Suportes puros (sol_bencao_alvorada, sol_manto_solar, vaz_invocar_espectro, ete_pulso_aceleracao, ete_reversao_quantica)
                    spec.Type = SkillDeliveryType.AreaAroundSelf;
                    spec.RadiusMeters = (2 + 0.5f) * TileMeters;
                    spec.Keyword = "clone_support";
                    return true;
            }
        }

        // ===== Resolução de acerto (plano XZ). bodyRadii: raio extra do corpo (Boss = 2,2 m). =====
        // lineClear(de, para): verdadeiro se o grid 1/0 permite a linha (nav.CanMoveWorld); null = sem grid.

        public static void ResolveAreaHits(Vector3 center, float radius, IList<Vector3> positions, IList<float> bodyRadii,
            Func<Vector3, Vector3, bool> lineClear, List<int> outHits)
        {
            outHits.Clear();
            for (int i = 0; i < positions.Count; i++)
            {
                float body = bodyRadii != null && i < bodyRadii.Count ? bodyRadii[i] : 0f;
                if (FlatDistance(center, positions[i]) > radius + body) continue;
                if (lineClear != null && !lineClear(center, positions[i])) continue;
                outHits.Add(i);
            }
        }

        public static void ResolveConeHits(Vector3 origin, Vector3 forward, float length, float cosHalfAngle,
            IList<Vector3> positions, IList<float> bodyRadii, Func<Vector3, Vector3, bool> lineClear, List<int> outHits)
        {
            outHits.Clear();
            Vector2 f = new Vector2(forward.x, forward.z);
            if (f.sqrMagnitude < 1e-6f) return;
            f.Normalize();
            for (int i = 0; i < positions.Count; i++)
            {
                float body = bodyRadii != null && i < bodyRadii.Count ? bodyRadii[i] : 0f;
                Vector2 to = new Vector2(positions[i].x - origin.x, positions[i].z - origin.z);
                float d = to.magnitude;
                if (d > length + body) continue;
                if (d > body + 0.05f && Vector2.Dot(to / d, f) < cosHalfAngle) continue;
                if (lineClear != null && !lineClear(origin, positions[i])) continue;
                outHits.Add(i);
            }
        }

        /// <summary>Feixe/linha: do origin na direção forward até length, meia-largura halfWidth.</summary>
        public static void ResolveLineHits(Vector3 origin, Vector3 forward, float length, float halfWidth,
            IList<Vector3> positions, IList<float> bodyRadii, Func<Vector3, Vector3, bool> lineClear, List<int> outHits)
        {
            outHits.Clear();
            Vector2 f = new Vector2(forward.x, forward.z);
            if (f.sqrMagnitude < 1e-6f) return;
            f.Normalize();
            for (int i = 0; i < positions.Count; i++)
            {
                float body = bodyRadii != null && i < bodyRadii.Count ? bodyRadii[i] : 0f;
                Vector2 to = new Vector2(positions[i].x - origin.x, positions[i].z - origin.z);
                float along = Vector2.Dot(to, f);
                if (along < -body || along > length + body) continue;
                float perp = Mathf.Abs(to.x * f.y - to.y * f.x);
                if (perp > halfWidth + body) continue;
                if (lineClear != null && !lineClear(origin, positions[i])) continue;
                outHits.Add(i);
            }
        }

        /// <summary>Primeiro alvo cruzado pelo segmento a→b (projétil neste quadro); -1 se nenhum.</summary>
        public static int FirstHitAlongSegment(Vector3 a, Vector3 b, float radius, IList<Vector3> positions, IList<float> bodyRadii)
        {
            Vector2 p0 = new Vector2(a.x, a.z), seg = new Vector2(b.x - a.x, b.z - a.z);
            float len2 = seg.sqrMagnitude;
            int best = -1;
            float bestT = float.MaxValue;
            for (int i = 0; i < positions.Count; i++)
            {
                float body = bodyRadii != null && i < bodyRadii.Count ? bodyRadii[i] : 0f;
                Vector2 c = new Vector2(positions[i].x, positions[i].z);
                float tt = len2 > 1e-6f ? Mathf.Clamp01(Vector2.Dot(c - p0, seg) / len2) : 0f;
                Vector2 closest = p0 + seg * tt;
                if ((c - closest).magnitude > radius + body) continue;
                if (tt < bestT) { bestT = tt; best = i; }
            }
            return best;
        }

        /// <summary>
        /// Mira no chão (PILARES, METEOROS, BURACO...): o alvo selecionado (anel do alvo, Caps Lock/Mouse 4 ou clique)
        /// manda; o cursor no chão só vale quando não há alvo vivo selecionado; sem os dois, à frente do herói.
        /// Antes o cursor tinha prioridade e os pilares caíam onde o mouse estava, longe do alvo (t799u).
        /// </summary>
        public static GroundTargetAimSource ResolveGroundTargetAimSource(bool hasLiveSelectedTarget, bool cursorGroundAvailable)
        {
            if (hasLiveSelectedTarget) return GroundTargetAimSource.SelectedTarget;
            if (cursorGroundAvailable) return GroundTargetAimSource.CursorGround;
            return GroundTargetAimSource.CasterFacing;
        }

        /// <summary>
        /// Até onde dá para ir em linha reta pelo grid 1/0 (dash, esquiva, voo do projétil, mira no chão):
        /// avança em passos curtos e para antes do primeiro passo que canMove recusa (célula 0, degrau/penhasco).
        /// </summary>
        public static Vector3 ResolveLineEnd(Vector3 from, Vector3 dir, float maxDistance, float step,
            Func<float, float, float, float, bool> canMove)
        {
            Vector3 d = new Vector3(dir.x, 0f, dir.z);
            if (d.sqrMagnitude < 1e-6f || maxDistance <= 0f) return from;
            d.Normalize();
            step = Mathf.Max(0.05f, step);
            Vector3 cur = from;
            float done = 0f;
            while (done < maxDistance - 1e-4f)
            {
                float s = Mathf.Min(step, maxDistance - done);
                Vector3 next = cur + d * s;
                if (canMove != null && !canMove(cur.x, cur.z, next.x, next.z)) break;
                cur = next;
                done += s;
            }
            return cur;
        }

        /// <summary>Abaixo disto a esquiva "não saiu do lugar": tenta outras direções (ver <see cref="ResolveDodgeEnd"/>).</summary>
        public const float DodgeMinUsefulMeters = 1.0f;

        private static readonly float[] DodgeFallbackAngles = { 45f, -45f, 90f, -90f, 135f, -135f, 180f };

        /// <summary>
        /// Destino da esquiva: segue a direção pedida (mouse/analógico) pelo grid; se ela está bloqueada (parede/prop logo à frente) e o
        /// deslocamento sairia menor que <see cref="DodgeMinUsefulMeters"/>, testa 45°, 90°, 135° e 180° para cada lado (do mais perto da
        /// direção pedida ao mais longe) e usa a 1ª que dá deslocamento útil; se nenhuma der, a que andar mais. Encurralado = não sai do lugar.
        /// Sempre validada por <paramref name="canMove"/> (grid + props), então nunca atravessa parede.
        /// </summary>
        public static Vector3 ResolveDodgeEnd(Vector3 from, Vector3 preferredDir, float maxDistance, float step,
            Func<float, float, float, float, bool> canMove, out Vector3 usedDir)
        {
            Vector3 d = new Vector3(preferredDir.x, 0f, preferredDir.z);
            usedDir = Vector3.zero;
            if (d.sqrMagnitude < 1e-6f || maxDistance <= 0f) return from;
            d.Normalize();
            usedDir = d;

            Vector3 best = ResolveLineEnd(from, d, maxDistance, step, canMove);
            float bestDist = FlatDistance(from, best);
            float minUseful = Mathf.Min(DodgeMinUsefulMeters, maxDistance);
            if (bestDist >= minUseful) return best;

            for (int i = 0; i < DodgeFallbackAngles.Length; i++)
            {
                Vector3 cd = Quaternion.AngleAxis(DodgeFallbackAngles[i], Vector3.up) * d;
                Vector3 e = ResolveLineEnd(from, cd, maxDistance, step, canMove);
                float dist = FlatDistance(from, e);
                if (dist > bestDist + 0.05f)
                {
                    best = e; bestDist = dist; usedDir = cd;
                    if (bestDist >= minUseful) break;
                }
            }
            return best;
        }

        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }

    /// <summary>Esquiva/rolamento: i-frames curtos, deslocamento curto e recarga curta. Determinístico (só dt).</summary>
    public sealed class DodgeRollState
    {
        public const float IFrameSeconds = 0.25f;     // pedido do 3d Specialist (~0,25 s)
        public const float MoveSeconds = 0.30f;       // sem número na doc: ajustável
        public const float CooldownSeconds = 1.2f;    // sem número na doc: ajustável ("recarga curta")
        public const float DistanceMeters = 2f * SkillDeliveryRules.TileMeters; // 2 células (3,2 m), validado no grid

        public float IFrameLeft { get; private set; }
        public float MoveLeft { get; private set; }
        public float CooldownLeft { get; private set; }

        public bool IsInvulnerable => IFrameLeft > 0f;
        public bool IsMoving => MoveLeft > 0f;
        public bool CanStart => CooldownLeft <= 0f && MoveLeft <= 0f;

        public bool TryStart()
        {
            if (!CanStart) return false;
            IFrameLeft = IFrameSeconds;
            MoveLeft = MoveSeconds;
            CooldownLeft = CooldownSeconds;
            return true;
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            IFrameLeft = Mathf.Max(0f, IFrameLeft - dt);
            MoveLeft = Mathf.Max(0f, MoveLeft - dt);
            CooldownLeft = Mathf.Max(0f, CooldownLeft - dt);
        }

        public void Reset() { IFrameLeft = 0f; MoveLeft = 0f; CooldownLeft = 0f; }
    }
}
