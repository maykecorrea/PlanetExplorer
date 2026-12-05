using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>Fases da luta do 1º Boss com o Cristal da Gênese Viva (Mayke, 05/12/2026).</summary>
    public enum CrabGenesisPhase
    {
        /// <summary>100%..50%: Pinça Regenerativa + Raízes Sísmicas.</summary>
        Phase1 = 1,
        /// <summary>50%..25%: Brotos de Esporos (Nódulos Vitais nos cantos da arena).</summary>
        Phase2SporeBloom = 2,
        /// <summary>25%..0%: Troca de Casca — golpes mais lentos e pesados, núcleo exposto após cada investida.</summary>
        Phase3ShellMolt = 3
    }

    /// <summary>Estado de uma pinça blindada.</summary>
    public enum CrabClawState
    {
        Armored = 0,
        /// <summary>Quebrada: raízes douradas regenerando uma pinça de cristal (ponto fraco esmeralda).</summary>
        Regenerating = 1,
        /// <summary>Regeneração cancelada pelo foco do jogador: coto sem pinça até voltar a crescer blindada.</summary>
        Severed = 2
    }

    /// <summary>Onde o golpe do jogador acertou o Boss.</summary>
    public enum CrabHitZone { Body = 0, LeftClaw = 1, RightClaw = 2 }

    public enum GenesisRootShape { Line = 0, Cone = 1 }

    public enum CrabGenesisEventKind
    {
        ClawBroken, ClawRegenStarted, ClawRegenCompleted, ClawRegenCancelled, ClawRegrown,
        PostureBroken, StaggerEnded,
        RootsTelegraph, RootsResolved, UnitRooted, RootsCut, RootsExpired,
        PhaseChanged, NodesSprouted, NodeDestroyed, PoolHealed,
        CoreExposed, CoreClosed
    }

    public sealed class CrabGenesisEvent
    {
        public CrabGenesisEventKind Kind;
        public int Index = -1;
        public string UnitId;
        public float Value;
        public string TextPt;
        public string TextEn;
    }

    /// <summary>
    /// Números da luta (todos num lugar só). HP do Boss = curva do CombatEarlyGameBalanceSystem (UniqueBoss);
    /// frações abaixo são do HP máximo do Boss, para valer em qualquer nível.
    /// </summary>
    public static class CrabGenesisTuning
    {
        // ── Quebra de Postura (Stagger) ──
        public const float PostureMax = 100f;
        /// <summary>Postura por golpe no corpo: (dano / HP máx) × 100 × este fator (10% do HP em dano = 12 de postura).</summary>
        public const float BodyPosturePerHpPercent = 1.2f;
        /// <summary>Golpe na pinça blindada rende 1,5× a postura de um golpe no corpo.</summary>
        public const float ArmoredClawPostureFactor = 1.5f;
        public const float PostureDecayDelaySeconds = 2.5f;
        public const float PostureDecayPerSecond = 8f;
        /// <summary>Boss derrubado (Stagger) por 4,5 s; toma +50% de dano enquanto está no chão.</summary>
        public const float StaggerSeconds = 4.5f;
        public const float StaggeredDamageTakenMultiplier = 1.5f;

        // ── 1. Pinça Regenerativa ──
        /// <summary>Blindagem de cada pinça = 6% do HP máx do Boss (golpes na pinça blindada tiram 60% do dano normal do HP).</summary>
        public const float ClawArmorHpFraction = 0.06f;
        public const float ArmoredClawHpDamageFactor = 0.6f;
        /// <summary>Fios de raízes douradas regeneram uma pinça de cristal em 6 s.</summary>
        public const float ClawRegenSeconds = 6.0f;
        /// <summary>Ponto fraco esmeralda: golpe na pinça regenerando tira 2× do HP.</summary>
        public const float RegenWeakPointDamageMultiplier = 2.0f;
        /// <summary>Dano focado na regeneração (3% do HP máx do Boss) cancela a regeneração → postura cheia → Boss derrubado.</summary>
        public const float RegenCancelDamageFraction = 0.03f;
        public const float RegenCancelPostureDamage = PostureMax;
        /// <summary>Depois do cancelamento a pinça fica decepada 10 s e volta a crescer blindada (pode ser quebrada de novo).</summary>
        public const float SeveredSeconds = 10f;
        /// <summary>Pinça que terminou a regeneração volta com 70% da blindagem (cristal mais frágil que a casca original).</summary>
        public const float RegrownCrystalArmorFraction = 0.7f;

        // ── 2. Raízes Sísmicas ──
        public const float RootSlamFirstDelaySeconds = 7f;
        public const float RootSlamCooldownPhase1 = 12f;
        public const float RootSlamCooldownLater = 10f;
        public const float RootTelegraphSeconds = 1.3f;
        public const float RootSlamRecoverSeconds = 0.6f;
        public const float RootLineLength = 18f;
        public const float RootLineHalfWidth = 1.5f;
        public const float RootConeRadius = 11f;
        public const float RootConeHalfAngleDeg = 32f;
        /// <summary>Enraizado (Immobilize) por 3 s; aliado a até 2,6 m corta as raízes ([F] ou golpe).</summary>
        public const float RootedSeconds = 3.0f;
        public const float RootCutReachMeters = 2.6f;
        public const float RootStrikeDamageMultiplier = 0.6f;
        /// <summary>Rugido antes da investida de punição: janela justa para o aliado chegar e cortar (corte do parceiro leva 0,6 s).</summary>
        public const float FollowUpChargeDelaySeconds = 1.1f;

        // ── 3. Brotos de Esporos (fase 2) ──
        public const float Phase2HpFraction = 0.50f;
        public const int VitalNodeCount = 3;
        public const float VitalNodeHpFraction = 0.045f;
        public const int VitalNodeMinHp = 40;
        /// <summary>Cada nódulo vivo cura o Boss em 0,25% do HP máx/s (3 nódulos = 0,75%/s) — até no máximo 50% do HP.</summary>
        public const float NodeHealFractionPerSecond = 0.0025f;
        public const float NodeHealCapFraction = Phase2HpFraction;
        /// <summary>Cada nódulo vivo endurece a carapaça: -12% de dano recebido (3 nódulos = -36%).</summary>
        public const float NodeDamageReductionEach = 0.12f;
        public const float NodeCornerInsetFraction = 0.62f;
        public const float PhaseShiftSeconds = 2.0f;
        /// <summary>Nódulo estourado vira poça luminosa (raio 2,4 m, 12 s) que cura 1,5% do HP máx/s de quem pisa.</summary>
        public const float PoolRadius = 2.4f;
        public const float PoolSeconds = 12f;
        public const float PoolHealFractionPerSecond = 0.015f;

        // ── 4. Troca de Casca (fase 3) ──
        public const float Phase3HpFraction = 0.25f;
        /// <summary>Golpes 30% mais lentos (duração ×1,3) e 35% mais pesados.</summary>
        public const float MoltAttackDurationScale = 1.3f;
        public const float MoltAttackDamageScale = 1.35f;
        public const float MoltChargeCooldownSeconds = 6f;
        /// <summary>Núcleo exposto 3 s logo após cada investida: dano ×1,8 (janela de finalização).</summary>
        public const float CoreExposedSeconds = 3.0f;
        public const float CoreExposedDamageMultiplier = 1.8f;
        public const float CoreExposedPostureFactor = 1.5f;
    }

    public sealed class CrabClawPart
    {
        public int Index;
        public CrabClawState State = CrabClawState.Armored;
        public float ArmorMax;
        public float Armor;
        public float RegenRemaining;
        public float FocusDamage;
        public float SeveredRemaining;
        public bool IsWeakPoint => State == CrabClawState.Regenerating;
        /// <summary>0 = coto recém-quebrado, 1 = pinça de cristal completa.</summary>
        public float RegenProgress01 => State == CrabClawState.Regenerating
            ? Clamp01(1f - RegenRemaining / CrabGenesisTuning.ClawRegenSeconds)
            : (State == CrabClawState.Severed ? 0f : 1f);
        internal static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    /// <summary>Linha reta ou cone de raízes brancas e douradas rasgando o chão.</summary>
    public sealed class GenesisRootStrike
    {
        public bool IsTelegraphing;
        public GenesisRootShape Shape;
        public float OriginX, OriginZ;
        public float DirX, DirZ = 1f;
        public float TelegraphTotal;
        public float TelegraphRemaining;
        public float Length => Shape == GenesisRootShape.Line ? CrabGenesisTuning.RootLineLength : CrabGenesisTuning.RootConeRadius;
        public float TelegraphProgress01 => TelegraphTotal > 0.001f ? CrabClawPart.Clamp01(1f - TelegraphRemaining / TelegraphTotal) : 1f;

        public bool Contains(float x, float z)
        {
            float dx = x - OriginX, dz = z - OriginZ;
            float along = dx * DirX + dz * DirZ;
            if (along < 0f) return false;
            if (Shape == GenesisRootShape.Line)
            {
                if (along > CrabGenesisTuning.RootLineLength) return false;
                float side = Math.Abs(dx * -DirZ + dz * DirX);
                return side <= CrabGenesisTuning.RootLineHalfWidth;
            }
            float dist = (float)Math.Sqrt(dx * dx + dz * dz);
            if (dist > CrabGenesisTuning.RootConeRadius) return false;
            if (dist < 0.01f) return true;
            double cos = along / dist;
            return cos >= Math.Cos(CrabGenesisTuning.RootConeHalfAngleDeg * Math.PI / 180.0);
        }
    }

    public sealed class GenesisRootSnare
    {
        public string UnitId;
        public float Remaining;
        public float X, Z;
    }

    public sealed class GenesisVitalNode
    {
        public int Index;
        public float X, Z;
        public int MaxHp;
        public int Hp;
        public bool IsAlive => Hp > 0;
    }

    public sealed class GenesisSporePool
    {
        public float X, Z;
        public float Radius = CrabGenesisTuning.PoolRadius;
        public float Remaining = CrabGenesisTuning.PoolSeconds;
        public bool Contains(float x, float z) { float dx = x - X, dz = z - Z; return dx * dx + dz * dz <= Radius * Radius; }
    }

    /// <summary>
    /// Mecânicas do Cristal da Gênese Viva no 1º Boss (puro C#, determinístico, testável em EditMode).
    /// O <see cref="CrabBossCombatBrain"/> é o dono: chama <see cref="ResolveIncomingDamage"/> no TakeDamage,
    /// <see cref="Tick"/> no Tick e pergunta as fases/janelas para a IA. A apresentação lê o estado para o VFX.
    /// </summary>
    public sealed class CrabGenesisMechanics
    {
        public readonly int BossMaxHp;
        public CrabGenesisPhase Phase { get; private set; } = CrabGenesisPhase.Phase1;
        public float Posture { get; private set; }
        public float StaggerRemaining { get; private set; }
        public bool IsStaggered => StaggerRemaining > 0f;
        public float CoreExposedRemaining { get; private set; }
        public bool IsCoreExposed => CoreExposedRemaining > 0f;
        public readonly CrabClawPart[] Claws = { new CrabClawPart { Index = 0 }, new CrabClawPart { Index = 1 } };
        public readonly List<GenesisVitalNode> Nodes = new List<GenesisVitalNode>();
        public readonly List<GenesisSporePool> Pools = new List<GenesisSporePool>();
        public readonly List<GenesisRootSnare> Snares = new List<GenesisRootSnare>();
        public readonly GenesisRootStrike RootStrike = new GenesisRootStrike();
        public float RootSlamCooldown { get; set; } = CrabGenesisTuning.RootSlamFirstDelaySeconds;
        public string FollowUpChargeUnitId { get; set; }
        public float FollowUpChargeDelay { get; set; } = -1f;
        public int RootStrikeCount { get; private set; }
        /// <summary>true enquanto o Boss prepara uma habilidade (raízes brilham em esmeralda).</summary>
        public bool IsTelegraphing => RootStrike.IsTelegraphing || _abilityGlow > 0f;
        public bool IsInnerTreeLit => Phase >= CrabGenesisPhase.Phase2SporeBloom;
        public bool IsShellHardened => Phase >= CrabGenesisPhase.Phase3ShellMolt;

        private readonly List<CrabGenesisEvent> _events = new List<CrabGenesisEvent>();
        private float _sincePostureHit = 99f;
        private float _abilityGlow;
        private float _healCarry;

        public CrabGenesisMechanics(int bossMaxHp)
        {
            BossMaxHp = Math.Max(1, bossMaxHp);
            foreach (var c in Claws) { c.ArmorMax = Math.Max(1f, BossMaxHp * CrabGenesisTuning.ClawArmorHpFraction); c.Armor = c.ArmorMax; }
        }

        // ───────────────────────── eventos ─────────────────────────
        public IReadOnlyList<CrabGenesisEvent> PendingEvents => _events;
        public List<CrabGenesisEvent> DrainEvents() { var l = new List<CrabGenesisEvent>(_events); _events.Clear(); return l; }
        private void Raise(CrabGenesisEventKind k, int idx, string pt, string en, string unit = null, float value = 0f)
            => _events.Add(new CrabGenesisEvent { Kind = k, Index = idx, TextPt = pt, TextEn = en, UnitId = unit, Value = value });

        /// <summary>Pulso de brilho esmeralda ao preparar qualquer habilidade (golpes, investida, especial).</summary>
        public void PulseAbilityGlow(float seconds) { if (seconds > _abilityGlow) _abilityGlow = seconds; }

        // ───────────────────────── dano recebido ─────────────────────────
        public float NodeDamageReduction
        {
            get
            {
                int alive = AliveNodeCount;
                return Math.Min(0.9f, alive * CrabGenesisTuning.NodeDamageReductionEach);
            }
        }

        public int AliveNodeCount { get { int n = 0; foreach (var nd in Nodes) if (nd.IsAlive) n++; return n; } }

        /// <summary>Multiplicador de dano no HP do Boss para um golpe nesta zona (antes de aplicar).</summary>
        public float IncomingDamageMultiplier(CrabHitZone zone)
        {
            float m = 1f;
            var claw = ClawFor(zone);
            if (claw != null)
            {
                if (claw.State == CrabClawState.Regenerating) m *= CrabGenesisTuning.RegenWeakPointDamageMultiplier;
                else if (claw.State == CrabClawState.Armored) m *= CrabGenesisTuning.ArmoredClawHpDamageFactor;
            }
            if (IsStaggered) m *= CrabGenesisTuning.StaggeredDamageTakenMultiplier;
            if (IsCoreExposed) m *= CrabGenesisTuning.CoreExposedDamageMultiplier;
            m *= 1f - NodeDamageReduction;
            return m;
        }

        public CrabClawPart ClawFor(CrabHitZone zone)
        {
            if (zone == CrabHitZone.LeftClaw) return Claws[0];
            if (zone == CrabHitZone.RightClaw) return Claws[1];
            return null;
        }

        /// <summary>Zona efetiva: pinça decepada (sem pinça) conta como corpo.</summary>
        public CrabHitZone EffectiveZone(CrabHitZone zone)
        {
            var c = ClawFor(zone);
            return c != null && c.State == CrabClawState.Severed ? CrabHitZone.Body : zone;
        }

        /// <summary>Depois do HP aplicado: postura, blindagem da pinça, foco na regeneração.</summary>
        public void OnDamageApplied(int dealt, CrabHitZone zone)
        {
            if (dealt <= 0) return;
            zone = EffectiveZone(zone);
            float hpPct = dealt * 100f / BossMaxHp;
            float posture = hpPct * CrabGenesisTuning.BodyPosturePerHpPercent;
            var claw = ClawFor(zone);
            if (claw != null && claw.State == CrabClawState.Armored)
            {
                posture *= CrabGenesisTuning.ArmoredClawPostureFactor;
                // a blindagem leva o dano "cheio" do golpe (o HP levou só 60%)
                claw.Armor -= dealt / CrabGenesisTuning.ArmoredClawHpDamageFactor;
                if (claw.Armor <= 0f) BreakClaw(claw);
            }
            else if (claw != null && claw.State == CrabClawState.Regenerating)
            {
                claw.FocusDamage += dealt;
                if (claw.FocusDamage >= BossMaxHp * CrabGenesisTuning.RegenCancelDamageFraction)
                {
                    claw.State = CrabClawState.Severed;
                    claw.SeveredRemaining = CrabGenesisTuning.SeveredSeconds;
                    claw.RegenRemaining = 0f;
                    claw.FocusDamage = 0f;
                    Raise(CrabGenesisEventKind.ClawRegenCancelled, claw.Index,
                        "REGENERAÇÃO CANCELADA! O Devorador desaba — Quebra de Postura!",
                        "REGENERATION CANCELLED! The Devourer collapses — Posture Break!");
                    AddPosture(CrabGenesisTuning.RegenCancelPostureDamage);
                    return;
                }
                posture = 0f; // o foco na pinça vira cancelamento, não postura comum
            }
            if (IsCoreExposed) posture *= CrabGenesisTuning.CoreExposedPostureFactor;
            AddPosture(posture);
        }

        private void BreakClaw(CrabClawPart claw)
        {
            claw.Armor = 0f;
            claw.State = CrabClawState.Regenerating;
            claw.RegenRemaining = CrabGenesisTuning.ClawRegenSeconds;
            claw.FocusDamage = 0f;
            Raise(CrabGenesisEventKind.ClawBroken, claw.Index, "Pinça quebrada!", "Claw broken!");
            Raise(CrabGenesisEventKind.ClawRegenStarted, claw.Index,
                "Raízes douradas regeneram a pinça — FOQUE o ponto esmeralda (Pausa Tática)!",
                "Golden roots are regrowing the claw — FOCUS the emerald weak point (Tactical Pause)!");
        }

        public void AddPosture(float amount)
        {
            if (amount <= 0f || IsStaggered) return;
            _sincePostureHit = 0f;
            Posture = Math.Min(CrabGenesisTuning.PostureMax, Posture + amount);
            if (Posture >= CrabGenesisTuning.PostureMax)
            {
                Posture = 0f;
                StaggerRemaining = CrabGenesisTuning.StaggerSeconds;
                RootStrike.IsTelegraphing = false; // derrubado no meio do golpe: as raízes não saem
                FollowUpChargeUnitId = null; FollowUpChargeDelay = -1f;
                CoreExposedRemaining = 0f;
                Raise(CrabGenesisEventKind.PostureBroken, -1, "QUEBRA DE POSTURA! Devorador de Crosta derrubado!", "POSTURE BREAK! Crust Devourer knocked down!", null, CrabGenesisTuning.StaggerSeconds);
            }
        }

        public float Posture01 => Posture / CrabGenesisTuning.PostureMax;

        // ───────────────────────── fases ─────────────────────────
        /// <summary>Chamado após cada mudança de HP. Retorna true na virada de fase. Fases nunca regridem.</summary>
        public bool UpdatePhase(int currentHp, Func<float, float, bool> isWalkable, float centerX, float centerZ, float halfExtent, float bossX, float bossZ)
        {
            float f = currentHp / (float)BossMaxHp;
            if (Phase == CrabGenesisPhase.Phase1 && f <= CrabGenesisTuning.Phase2HpFraction && currentHp > 0)
            {
                Phase = CrabGenesisPhase.Phase2SporeBloom;
                SproutNodes(isWalkable, centerX, centerZ, halfExtent, bossX, bossZ);
                Raise(CrabGenesisEventKind.PhaseChanged, 2, "A árvore do cristal acende — Nódulos Vitais brotam nos cantos!", "The crystal's tree ignites — Vital Nodes sprout in the corners!");
                // Pode cair direto abaixo de 25% num golpe enorme: as duas viradas valem.
                UpdatePhase(currentHp, isWalkable, centerX, centerZ, halfExtent, bossX, bossZ);
                return true;
            }
            if (Phase == CrabGenesisPhase.Phase2SporeBloom && f <= CrabGenesisTuning.Phase3HpFraction && currentHp > 0)
            {
                Phase = CrabGenesisPhase.Phase3ShellMolt;
                Raise(CrabGenesisEventKind.PhaseChanged, 3, "Troca de Casca! Raízes endurecem nas costas — golpes lentos e pesados. Ataque o núcleo após cada investida!",
                    "Shell Molt! Roots harden on its back — slower, heavier blows. Strike the core after each charge!");
                return true;
            }
            return false;
        }

        /// <summary>2–3 Nódulos Vitais nos cantos da arena, os mais longe do Boss primeiro (sempre em chão andável).</summary>
        public void SproutNodes(Func<float, float, bool> isWalkable, float cx, float cz, float half, float bossX, float bossZ)
        {
            Nodes.Clear();
            float inset = half * CrabGenesisTuning.NodeCornerInsetFraction;
            var corners = new List<(float x, float z)> { (cx + inset, cz + inset), (cx - inset, cz + inset), (cx - inset, cz - inset), (cx + inset, cz - inset) };
            corners.Sort((a, b) => Dist(b.x, b.z, bossX, bossZ).CompareTo(Dist(a.x, a.z, bossX, bossZ)));
            int hp = Math.Max(CrabGenesisTuning.VitalNodeMinHp, (int)Math.Round(BossMaxHp * CrabGenesisTuning.VitalNodeHpFraction));
            foreach (var c in corners)
            {
                if (Nodes.Count >= CrabGenesisTuning.VitalNodeCount) break;
                float x = c.x, z = c.z;
                bool ok = isWalkable == null || isWalkable(x, z);
                for (int k = 1; !ok && k <= 4; k++)
                {
                    float t = k * 0.2f; // puxa para o centro até achar chão andável
                    x = c.x + (cx - c.x) * t; z = c.z + (cz - c.z) * t;
                    ok = isWalkable(x, z);
                }
                if (!ok) continue;
                Nodes.Add(new GenesisVitalNode { Index = Nodes.Count, X = x, Z = z, MaxHp = hp, Hp = hp });
            }
            if (Nodes.Count > 0) Raise(CrabGenesisEventKind.NodesSprouted, Nodes.Count, $"{Nodes.Count} Nódulos Vitais brotaram!", $"{Nodes.Count} Vital Nodes sprouted!");
        }

        /// <summary>Dano num nódulo. Ao estourar, vira poça luminosa de cura. Retorna o dano aplicado.</summary>
        public int DamageNode(int index, int dmg)
        {
            if (index < 0 || index >= Nodes.Count || dmg <= 0) return 0;
            var n = Nodes[index];
            if (!n.IsAlive) return 0;
            int d = Math.Min(n.Hp, dmg);
            n.Hp -= d;
            if (n.Hp <= 0)
            {
                Pools.Add(new GenesisSporePool { X = n.X, Z = n.Z });
                Raise(CrabGenesisEventKind.NodeDestroyed, index, "Nódulo estourado — os esporos viram uma poça de cura!", "Node burst — the spores become a healing pool!");
            }
            return d;
        }

        // ───────────────────────── raízes sísmicas ─────────────────────────
        public void BeginRootStrike(float originX, float originZ, float targetX, float targetZ, float telegraphScale = 1f)
        {
            float dx = targetX - originX, dz = targetZ - originZ;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            if (len < 0.01f) { dx = 0f; dz = 1f; len = 1f; }
            RootStrike.Shape = (RootStrikeCount % 2 == 0) ? GenesisRootShape.Line : GenesisRootShape.Cone;
            RootStrike.OriginX = originX; RootStrike.OriginZ = originZ;
            RootStrike.DirX = dx / len; RootStrike.DirZ = dz / len;
            RootStrike.TelegraphTotal = CrabGenesisTuning.RootTelegraphSeconds * Math.Max(0.5f, telegraphScale);
            RootStrike.TelegraphRemaining = RootStrike.TelegraphTotal;
            RootStrike.IsTelegraphing = true;
            RootStrikeCount++;
            Raise(CrabGenesisEventKind.RootsTelegraph, (int)RootStrike.Shape,
                RootStrike.Shape == GenesisRootShape.Line ? "As pinças se erguem — RAÍZES EM LINHA! Saia da faixa!" : "As pinças se erguem — RAÍZES EM CONE! Saia da frente!",
                RootStrike.Shape == GenesisRootShape.Line ? "Claws rise — ROOT LINE! Leave the lane!" : "Claws rise — ROOT CONE! Get out of the front!");
        }

        /// <summary>Resolve as raízes: quem está dentro fica Enraizado. Retorna os ids presos.</summary>
        public List<string> ResolveRootStrike(IEnumerable<(string id, float x, float z)> units)
        {
            var rooted = new List<string>();
            if (!RootStrike.IsTelegraphing) return rooted;
            RootStrike.IsTelegraphing = false;
            if (units != null)
                foreach (var u in units)
                {
                    if (string.IsNullOrEmpty(u.id) || !RootStrike.Contains(u.x, u.z)) continue;
                    ApplyRoot(u.id, u.x, u.z, CrabGenesisTuning.RootedSeconds);
                    rooted.Add(u.id);
                }
            Raise(CrabGenesisEventKind.RootsResolved, rooted.Count, "", "");
            if (rooted.Count > 0)
            {
                FollowUpChargeUnitId = rooted[0];
                FollowUpChargeDelay = CrabGenesisTuning.FollowUpChargeDelaySeconds;
            }
            return rooted;
        }

        public void ApplyRoot(string unitId, float x, float z, float seconds)
        {
            var s = SnareOf(unitId);
            if (s == null) { s = new GenesisRootSnare { UnitId = unitId }; Snares.Add(s); }
            s.Remaining = Math.Max(s.Remaining, seconds);
            s.X = x; s.Z = z;
            Raise(CrabGenesisEventKind.UnitRooted, -1, "Enraizado! Um aliado pode cortar as raízes [F].", "Rooted! An ally can cut the roots [F].", unitId, seconds);
        }

        public GenesisRootSnare SnareOf(string unitId)
        {
            foreach (var s in Snares) if (s.UnitId == unitId && s.Remaining > 0f) return s;
            return null;
        }

        public bool IsRooted(string unitId) => SnareOf(unitId) != null;
        public float RootRemaining(string unitId) { var s = SnareOf(unitId); return s != null ? s.Remaining : 0f; }

        /// <summary>Aliado corta as raízes (interação [F] ou golpe nas raízes): precisa estar a até 2,6 m.</summary>
        public bool TryCutRoots(string trappedUnitId, float cutterX, float cutterZ)
        {
            var s = SnareOf(trappedUnitId);
            if (s == null || Dist(cutterX, cutterZ, s.X, s.Z) > CrabGenesisTuning.RootCutReachMeters) return false;
            Snares.Remove(s);
            if (FollowUpChargeUnitId == trappedUnitId && FollowUpChargeDelay >= 0f) { FollowUpChargeUnitId = null; FollowUpChargeDelay = -1f; }
            Raise(CrabGenesisEventKind.RootsCut, -1, "Raízes cortadas!", "Roots cut!", trappedUnitId);
            return true;
        }

        // ───────────────────────── tick ─────────────────────────
        /// <summary>
        /// Avança timers. `healBoss` recebe a cura inteira dos nódulos para o HP do Boss (respeitando o teto de 50%).
        /// `healUnitInPool(x,z,fracPerSecond*dt)` é chamado pela apresentação para quem pisa nas poças (via TickPools).
        /// </summary>
        public void Tick(float dt, int currentHp, Action<int> healBoss)
        {
            if (dt <= 0f) return;
            _sincePostureHit += dt;
            if (_abilityGlow > 0f) _abilityGlow = Math.Max(0f, _abilityGlow - dt);
            if (!IsStaggered && _sincePostureHit > CrabGenesisTuning.PostureDecayDelaySeconds && Posture > 0f)
                Posture = Math.Max(0f, Posture - CrabGenesisTuning.PostureDecayPerSecond * dt);

            if (StaggerRemaining > 0f)
            {
                StaggerRemaining -= dt;
                if (StaggerRemaining <= 0f) { StaggerRemaining = 0f; Raise(CrabGenesisEventKind.StaggerEnded, -1, "O Devorador se levanta!", "The Devourer gets back up!"); }
            }
            if (CoreExposedRemaining > 0f)
            {
                CoreExposedRemaining -= dt;
                if (CoreExposedRemaining <= 0f) { CoreExposedRemaining = 0f; Raise(CrabGenesisEventKind.CoreClosed, -1, "", ""); }
            }
            if (RootStrike.IsTelegraphing && !IsStaggered) RootStrike.TelegraphRemaining = Math.Max(0f, RootStrike.TelegraphRemaining - dt);
            if (RootSlamCooldown > 0f && !IsStaggered) RootSlamCooldown = Math.Max(0f, RootSlamCooldown - dt);
            if (FollowUpChargeDelay > 0f) FollowUpChargeDelay = Math.Max(0f, FollowUpChargeDelay - dt);

            foreach (var c in Claws)
            {
                if (c.State == CrabClawState.Regenerating && !IsStaggered)
                {
                    c.RegenRemaining -= dt;
                    if (c.RegenRemaining <= 0f)
                    {
                        c.State = CrabClawState.Armored;
                        c.ArmorMax = Math.Max(1f, BossMaxHp * CrabGenesisTuning.ClawArmorHpFraction * CrabGenesisTuning.RegrownCrystalArmorFraction);
                        c.Armor = c.ArmorMax;
                        c.FocusDamage = 0f;
                        Raise(CrabGenesisEventKind.ClawRegenCompleted, c.Index, "A pinça de cristal se completou.", "The crystal claw has regrown.");
                    }
                }
                else if (c.State == CrabClawState.Severed)
                {
                    c.SeveredRemaining -= dt;
                    if (c.SeveredRemaining <= 0f)
                    {
                        c.State = CrabClawState.Armored;
                        c.ArmorMax = Math.Max(1f, BossMaxHp * CrabGenesisTuning.ClawArmorHpFraction);
                        c.Armor = c.ArmorMax;
                        Raise(CrabGenesisEventKind.ClawRegrown, c.Index, "Uma nova pinça blindada cresceu.", "A new armored claw has grown.");
                    }
                }
            }

            for (int i = Snares.Count - 1; i >= 0; i--)
            {
                Snares[i].Remaining -= dt;
                if (Snares[i].Remaining <= 0f)
                {
                    Raise(CrabGenesisEventKind.RootsExpired, -1, "", "", Snares[i].UnitId);
                    Snares.RemoveAt(i);
                }
            }

            // Esporos verdes: cura lenta do Boss enquanto houver nódulo de pé (teto: 50% do HP)
            int alive = AliveNodeCount;
            if (alive > 0 && healBoss != null && currentHp > 0)
            {
                int cap = (int)Math.Round(BossMaxHp * CrabGenesisTuning.NodeHealCapFraction);
                _healCarry += BossMaxHp * CrabGenesisTuning.NodeHealFractionPerSecond * alive * dt;
                int heal = (int)_healCarry;
                if (heal > 0)
                {
                    _healCarry -= heal;
                    heal = Math.Min(heal, Math.Max(0, cap - currentHp));
                    if (heal > 0) healBoss(heal);
                }
            }
            else _healCarry = 0f;

            for (int i = Pools.Count - 1; i >= 0; i--)
            {
                Pools[i].Remaining -= dt;
                if (Pools[i].Remaining <= 0f) Pools.RemoveAt(i);
            }
        }

        /// <summary>Cura da poça luminosa para uma unidade em (x,z) neste passo (0 fora das poças). Várias poças não somam.</summary>
        public int PoolHealFor(float x, float z, int unitMaxHp, float dt, ref float carry)
        {
            bool inside = false;
            foreach (var p in Pools) if (p.Remaining > 0f && p.Contains(x, z)) { inside = true; break; }
            if (!inside || unitMaxHp <= 0 || dt <= 0f) return 0;
            carry += unitMaxHp * CrabGenesisTuning.PoolHealFractionPerSecond * dt;
            int h = (int)carry;
            carry -= h;
            return h;
        }

        /// <summary>Fase 3: logo após cada investida o núcleo fica exposto (3 s).</summary>
        public void OnChargeFinished()
        {
            if (Phase != CrabGenesisPhase.Phase3ShellMolt || IsStaggered) return;
            CoreExposedRemaining = CrabGenesisTuning.CoreExposedSeconds;
            Raise(CrabGenesisEventKind.CoreExposed, -1, "NÚCLEO EXPOSTO! Janela de finalização!", "CORE EXPOSED! Finishing window!");
        }

        public float AttackDurationScale => IsShellHardened ? CrabGenesisTuning.MoltAttackDurationScale : 1f;
        public float AttackDamageScale => IsShellHardened ? CrabGenesisTuning.MoltAttackDamageScale : 1f;

        private static float Dist(float ax, float az, float bx, float bz) { float dx = ax - bx, dz = az - bz; return (float)Math.Sqrt(dx * dx + dz * dz); }
    }
}
