using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.VaelMora
{
    public enum GuardianPhase { Adormecido = 0, Negociacao = 1, MissaoDePaz = 2, Combate = 3, ResolvidoEmPaz = 4, ResolvidoEmCombate = 5 }

    /// <summary>Base: um guardião com caminho de combate e caminho de paz, resolvido uma única vez.</summary>
    public abstract class GuardianEncounterBase
    {
        public abstract VaelMoraGuardian Guardian { get; }
        public GuardianPhase Phase { get; protected set; } = GuardianPhase.Adormecido;
        public int MaxHp { get; protected set; }
        public int Hp { get; protected set; }
        public bool IsResolved => Phase == GuardianPhase.ResolvidoEmPaz || Phase == GuardianPhase.ResolvidoEmCombate;
        public GuardianOutcome Outcome => Phase == GuardianPhase.ResolvidoEmPaz ? GuardianOutcome.ConvencidoEmPaz
            : Phase == GuardianPhase.ResolvidoEmCombate ? GuardianOutcome.VencidoEmCombate : GuardianOutcome.Unresolved;

        public void StartCombat()
        {
            if (IsResolved) return;
            Phase = GuardianPhase.Combate;
            if (Hp <= 0) Hp = MaxHp;
        }

        /// <summary>Dano no corpo do guardião. Durante a missão de paz, qualquer golpe quebra a trégua e vira combate.</summary>
        public virtual int ApplyDamageToBody(int dmg)
        {
            if (IsResolved || dmg <= 0) return 0;
            if (Phase != GuardianPhase.Combate) StartCombat();
            int dealt = Math.Min(Hp, dmg);
            Hp -= dealt;
            if (Hp <= 0) Phase = GuardianPhase.ResolvidoEmCombate;
            return dealt;
        }

        /// <summary>Aplica o resultado no progresso (chave, drop/imunidade) — idempotente.</summary>
        public bool CommitTo(VaelMoraProgress p) => IsResolved && p != null && p.ResolveGuardian(Guardian, Outcome);

        /// <summary>Restaura o estado resolvido do guardião a partir de um save carregado (idempotente).</summary>
        public void RestoreFromOutcome(GuardianOutcome outcome)
        {
            if (outcome == GuardianOutcome.ConvencidoEmPaz)
            {
                Phase = GuardianPhase.ResolvidoEmPaz;
            }
            else if (outcome == GuardianOutcome.VencidoEmCombate)
            {
                Phase = GuardianPhase.ResolvidoEmCombate;
                Hp = 0;
            }
        }
    }

    /// <summary>
    /// Boss 1 — Gigante Árvore (Clareira Ancestral). Paz: o Cristal da Gênese Viva na lâmina faz o colosso parar (Cena 3);
    /// ele pede para purificar as 3 bolsas de ácido nas raízes SEM golpeá-lo; ao voltar, deposita a Chave 1.
    /// Sem o Cristal da Gênese o colosso ataca direto (só combate).
    /// </summary>
    public sealed class GiantTreeEncounter : GuardianEncounterBase
    {
        public const int PocketCount = 3;
        public const float PurifySecondsPerPocket = 2.5f;
        public override VaelMoraGuardian Guardian => VaelMoraGuardian.GiganteArvore;
        private readonly float[] _purify = new float[PocketCount];
        public int PocketsPurified { get; private set; }
        public bool AllPocketsPurified => PocketsPurified >= PocketCount;

        // +200% (3x) base HP aligned with ProgressionBalanceCurve.MonsterHpScaleMultiplier (was 13000).
        public GiantTreeEncounter(int maxHp = 39000) { MaxHp = maxHp; Hp = maxHp; }

        /// <summary>Jogador entra na arena. Retorna true se a negociação abriu (tem o Cristal da Gênese).</summary>
        public bool Approach(bool carriesGenesisCrystal)
        {
            if (Phase != GuardianPhase.Adormecido) return Phase == GuardianPhase.Negociacao;
            if (carriesGenesisCrystal) { Phase = GuardianPhase.Negociacao; return true; }
            StartCombat();
            return false;
        }

        public void AcceptPeaceQuest() { if (Phase == GuardianPhase.Negociacao) Phase = GuardianPhase.MissaoDePaz; }

        /// <summary>Canaliza a espada numa bolsa de ácido. Retorna true quando aquela bolsa terminou agora.</summary>
        public bool ChannelPurify(int pocket, float dt)
        {
            if (Phase != GuardianPhase.MissaoDePaz || pocket < 0 || pocket >= PocketCount || _purify[pocket] >= PurifySecondsPerPocket) return false;
            _purify[pocket] = Math.Min(PurifySecondsPerPocket, _purify[pocket] + dt);
            if (_purify[pocket] >= PurifySecondsPerPocket) { PocketsPurified++; return true; }
            return false;
        }

        public bool IsPocketPurified(int pocket) => pocket >= 0 && pocket < PocketCount && _purify[pocket] >= PurifySecondsPerPocket;
        public float PocketProgress(int pocket) => pocket >= 0 && pocket < PocketCount ? _purify[pocket] / PurifySecondsPerPocket : 0f;

        /// <summary>Volta ao colosso depois das 3 bolsas → Chave 1 em paz.</summary>
        public bool ReturnToTree()
        {
            if (Phase != GuardianPhase.MissaoDePaz || !AllPocketsPurified) return false;
            Phase = GuardianPhase.ResolvidoEmPaz;
            return true;
        }
    }

    /// <summary>
    /// Boss 3 — Slime Cósmico (Câmara do Boss no fim do labirinto). Paz: estabilizar os 4 cristais ressonantes com a espada,
    /// sem acertar o núcleo. Cada cristal só estabiliza no vale do pulso (janela) — golpe fora da janela não conta.
    /// </summary>
    public sealed class CosmicSlimeEncounter : GuardianEncounterBase
    {
        public const int CrystalCount = 4;
        public const float PulsePeriod = 2.4f;
        public const float StableWindow = 0.8f; // primeiros 0,8 s de cada ciclo
        public override VaelMoraGuardian Guardian => VaelMoraGuardian.SlimeCosmico;
        private readonly bool[] _stable = new bool[CrystalCount];
        private float _t;
        public int StableCount { get; private set; }

        // +200% (3x) base HP aligned with ProgressionBalanceCurve.MonsterHpScaleMultiplier (was 16000).
        public CosmicSlimeEncounter(int maxHp = 48000) { MaxHp = maxHp; Hp = maxHp; Phase = GuardianPhase.MissaoDePaz; }

        public void Tick(float dt) { if (dt > 0f) _t = (_t + dt) % PulsePeriod; }
        public bool InStableWindow => _t < StableWindow;
        public bool IsCrystalStable(int i) => i >= 0 && i < CrystalCount && _stable[i];

        public bool StrikeCrystal(int i)
        {
            if (Phase != GuardianPhase.MissaoDePaz || i < 0 || i >= CrystalCount || _stable[i] || !InStableWindow) return false;
            _stable[i] = true;
            StableCount++;
            if (StableCount >= CrystalCount) Phase = GuardianPhase.ResolvidoEmPaz;
            return true;
        }
    }

    public enum SerpentAttackKind { Nenhum = 0, CuspeAcidoEmCone = 1, LamentoDeChoque = 2, BotePreditivo = 3 }

    public sealed class SerpentHeadState
    {
        public SerpentHead Head;
        public int MaxHp, Hp;
        public bool Down => Hp <= 0;
        public float ReviveTimer;
        public float AttackCooldown;
        public SerpentAttackKind Telegraphing;
        public float TelegraphRemaining;
        public float TargetX, TargetZ;
    }

    public sealed class SerpentAttackEvent
    {
        public SerpentHead Head;
        public SerpentAttackKind Kind;
        public bool IsTelegraphStart;
        public float X, Z, Radius;
        /// <summary>Bote no chão cria cobertura (escombros) no ponto de impacto (Pass 2).</summary>
        public bool CreatesCover;
    }

    /// <summary>
    /// Boss 2 — Serpente de 3 Cabeças (combate). Corpo PARADO (não anda); só as 3 cabeças agem.
    /// Hidra: cabeça derrubada renasce após <see cref="HeadReviveSeconds"/> a menos que as 3 caiam dentro da janela.
    /// Passado = Lamento de Choque (anel lento em volta do altar); Presente = Cuspe Ácido em cone; Futuro = Bote Preditivo
    /// (mira onde o herói VAI estar). Sem mobs. Reprovar no Tribunal = começa agressiva (recargas mais curtas).
    /// </summary>
    public sealed class SerpentBossFight : GuardianEncounterBase
    {
        public const float HeadReviveSeconds = 22f;
        public const float PredictiveLeadSeconds = 1.1f;
        public override VaelMoraGuardian Guardian => VaelMoraGuardian.SerpenteTresCabecas;
        public readonly SerpentHeadState[] Heads = new SerpentHeadState[3];
        public bool Aggressive { get; private set; }
        private readonly List<SerpentAttackEvent> _events = new List<SerpentAttackEvent>();
        public IReadOnlyList<SerpentAttackEvent> Events => _events;
        public void ClearEvents() => _events.Clear();

        // +200% (3x) base HP aligned with ProgressionBalanceCurve.MonsterHpScaleMultiplier (was 9000/head -> MaxHp 81000).
        public SerpentBossFight(int hpPerHead = 27000)
        {
            MaxHp = hpPerHead * 3; Hp = MaxHp;
            for (int i = 0; i < 3; i++)
                Heads[i] = new SerpentHeadState { Head = (SerpentHead)i, MaxHp = hpPerHead, Hp = hpPerHead, AttackCooldown = 2f + i * 1.3f };
        }

        /// <summary>Peace pelo Tribunal (fora desta classe) → marca resolvido em paz.</summary>
        public void ResolveByTribunal() { if (!IsResolved) Phase = GuardianPhase.ResolvidoEmPaz; }

        public void BeginFight(bool aggressive)
        {
            Aggressive = aggressive;
            StartCombat();
            if (aggressive) foreach (var h in Heads) h.AttackCooldown *= 0.4f;
        }

        public static float TelegraphFor(SerpentAttackKind k) =>
            k == SerpentAttackKind.CuspeAcidoEmCone ? 0.9f : k == SerpentAttackKind.LamentoDeChoque ? 1.3f : 1.2f;

        public static SerpentAttackKind AttackOf(SerpentHead h) =>
            h == SerpentHead.Presente ? SerpentAttackKind.CuspeAcidoEmCone : h == SerpentHead.Passado ? SerpentAttackKind.LamentoDeChoque : SerpentAttackKind.BotePreditivo;

        public int DamageHead(SerpentHead head, int dmg)
        {
            if (Phase != GuardianPhase.Combate || dmg <= 0) return 0;
            var h = Heads[(int)head];
            if (h.Down) return 0;
            int dealt = Math.Min(h.Hp, dmg);
            h.Hp -= dealt;
            if (h.Down) { h.ReviveTimer = HeadReviveSeconds; h.Telegraphing = SerpentAttackKind.Nenhum; }
            Hp = 0; foreach (var x in Heads) Hp += Math.Max(0, x.Hp);
            bool allDown = Heads[0].Down && Heads[1].Down && Heads[2].Down;
            if (allDown) Phase = GuardianPhase.ResolvidoEmCombate;
            return dealt;
        }

        /// <summary>O corpo é imune (é a montanha): só as cabeças tomam dano.</summary>
        public override int ApplyDamageToBody(int dmg) => 0;

        public void Tick(float dt, float heroX, float heroZ, float heroVx, float heroVz, float altarX, float altarZ)
        {
            if (Phase != GuardianPhase.Combate || dt <= 0f) return;
            float cdScale = Aggressive ? 0.75f : 1f;
            foreach (var h in Heads)
            {
                if (h.Down)
                {
                    h.ReviveTimer -= dt;
                    if (h.ReviveTimer <= 0f) { h.Hp = (int)(h.MaxHp * 0.6f); h.AttackCooldown = 1.5f; }
                    continue;
                }
                if (h.Telegraphing != SerpentAttackKind.Nenhum)
                {
                    h.TelegraphRemaining -= dt;
                    if (h.TelegraphRemaining <= 0f)
                    {
                        _events.Add(new SerpentAttackEvent { Head = h.Head, Kind = h.Telegraphing, X = h.TargetX, Z = h.TargetZ,
                            Radius = h.Telegraphing == SerpentAttackKind.LamentoDeChoque ? 26f : h.Telegraphing == SerpentAttackKind.BotePreditivo ? 4.5f : 9f,
                            CreatesCover = h.Telegraphing == SerpentAttackKind.BotePreditivo });
                        h.Telegraphing = SerpentAttackKind.Nenhum;
                        h.AttackCooldown = (h.Head == SerpentHead.Passado ? 6.5f : h.Head == SerpentHead.Presente ? 4.2f : 5.2f) * cdScale;
                    }
                    continue;
                }
                h.AttackCooldown -= dt;
                if (h.AttackCooldown > 0f) continue;
                var k = AttackOf(h.Head);
                h.Telegraphing = k;
                h.TelegraphRemaining = TelegraphFor(k);
                if (k == SerpentAttackKind.BotePreditivo) { h.TargetX = heroX + heroVx * PredictiveLeadSeconds; h.TargetZ = heroZ + heroVz * PredictiveLeadSeconds; }
                else if (k == SerpentAttackKind.LamentoDeChoque) { h.TargetX = altarX; h.TargetZ = altarZ; }
                else { h.TargetX = heroX; h.TargetZ = heroZ; }
                _events.Add(new SerpentAttackEvent { Head = h.Head, Kind = k, IsTelegraphStart = true, X = h.TargetX, Z = h.TargetZ });
            }
        }
    }
}
