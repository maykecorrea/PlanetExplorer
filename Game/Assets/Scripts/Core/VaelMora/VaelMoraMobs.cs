using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.VaelMora
{
    public enum VaelMoraMobKind
    {
        // Labirinto do Abismo (2.5D)
        SlimeAcidoComum = 0, SlimeEspinhoCristal = 1, SlimeDivisorMeduso = 2, SlimeMiniDivisor = 3,
        // Fossa Baixa do labirinto: criatura abissal (MONSTRO1 do Mayke)
        CriaturaDaFossa = 5,
        // Bosque de Vidro / Clareira (árvores)
        BrotoDeVidro = 10, TroncoEscudo = 11, FlorEsporoTecelaDeRaiz = 12,
        // Patrulha do Bosque
        DroneOrdemCrepuscular = 20,
        // Elite opcional das Ruínas
        SentinelaEliteDeAnu = 30,
        // Templo (só no Passado)
        SentinelaDeCristal = 40,
        // Slimes de superfície (modelos do Mayke): Ruínas externas e rota do Abismo
        SlimeBruto = 50, SlimeAtirador = 51, SlimeRapido = 52,
        // Guardião de Cristal errante do Bosque de Vidro (monstro43d do Mayke; os soldados da Árvore são do branch da luta)
        GuardiaoCristalBosque = 60,
        // Aracnídeos da Grande Caverna da Serpente (modelos 3D rigados do pacote da caverna — 2 espécies distintas com habilidades e UI-UX)
        AracnideoOsseo = 61,
        AracnideoVenenoCaverna = 62
    }

    public sealed class VaelMoraMobDef
    {
        public VaelMoraMobKind Kind;
        public string NamePt, NameEn, BehaviorPt;
        public int Level, MaxHp, Atk, Def;
        public float MoveSpeed;
        public bool IsElite, IsPriorityTarget;
        public string AssetSlotId;
    }

    public static class VaelMoraMobCatalog
    {
        public static readonly VaelMoraMobDef[] All =
        {
            D(VaelMoraMobKind.SlimeAcidoComum, "Slime Ácido Comum", "Common Acid Slime", "Patrulha A↔B balançando; detecta a 9 m com linha de visão → investida telegrafada; morre deixando nuvem ácida (~2,5 s).", 18, 260, 34, 10, 2.4f, slot: "mob_slime_acido_comum"),
            D(VaelMoraMobKind.SlimeEspinhoCristal, "Slime Espinho-Cristal", "Crystal-Spine Slime", "Estático no teto/parede; mira, brilha 0,7 s e dispara 1–3 estilhaços retos; arcos de ANU bloqueiam os estilhaços.", 19, 200, 40, 14, 0f, slot: "mob_slime_espinho_cristal"),
            D(VaelMoraMobKind.SlimeDivisorMeduso, "Slime Divisor (Meduso)", "Splitter Slime (Meduso)", "Elite: aos 50% de HP contrai 0,4 s (invulnerável) e se divide em 2 mini com metade do HP restante, lançados a ±6 m/s para flanquear.", 21, 900, 46, 20, 2.0f, elite: true, slot: "mob_slime_divisor_meduso"),
            D(VaelMoraMobKind.SlimeMiniDivisor, "Mini Divisor", "Mini Splitter", "Metade do Divisor; persegue pelos flancos.", 20, 1, 30, 12, 3.2f, slot: "mob_slime_divisor_meduso"),
            D(VaelMoraMobKind.BrotoDeVidro, "Broto de Vidro", "Glass Sprout", "Enxame rápido nas raízes elevadas; se não for interrompido em 1,6 s explode em estilhaços de vidro.", 17, 120, 30, 6, 5.8f, slot: "mob_arvore_broto_de_vidro"),
            D(VaelMoraMobKind.TroncoEscudo, "Tronco-Escudo", "Shield-Trunk", "Tanque lento com escudo frontal de galhos (−85% de dano pela frente); flanquear ou 2 golpes pesados quebram o escudo.", 19, 1100, 38, 30, 1.6f, slot: "mob_arvore_tronco_escudo"),
            D(VaelMoraMobKind.FlorEsporoTecelaDeRaiz, "Flor-Esporo / Tecelã de Raiz", "Spore-Bloom / Root-Weaver", "Suporte enraizado: pólen cura árvores num raio de 8 m e raízes prendem o herói; alvo prioritário.", 19, 520, 26, 12, 0f, priority: true, slot: "mob_arvore_flor_esporo"),
            D(VaelMoraMobKind.DroneOrdemCrepuscular, "Drone da Ordem Crepuscular", "Twilight Order Drone", "Patrulha do Bosque de Vidro por waypoints.", 17, 300, 32, 14, 3.6f, slot: "mob_drone_ordem_crepuscular"),
            D(VaelMoraMobKind.SentinelaEliteDeAnu, "Sentinela Elite de ANU", "ANU Elite Sentinel", "Encontro opcional de elite nas Ruínas Afundadas (marcador de caveira do blueprint).", 22, 2200, 52, 28, 2.8f, elite: true, slot: "mob_sentinela_elite_anu"),
            D(VaelMoraMobKind.SentinelaDeCristal, "Sentinela de Cristal", "Crystal Sentinel", "Patrulha o Salão Octogonal SOMENTE no Passado.", 20, 700, 44, 22, 3.0f, slot: "mob_sentinela_de_cristal"),
            // ---- fase 3, modelos do Mayke (nível 18–21 = faixa da fase; vida/ataque/defesa pela curva oficial × papel)
            D(VaelMoraMobKind.CriaturaDaFossa, "Criatura da Fossa", "Trench Creature", "Fera abissal da Fossa Baixa: ronda o bolsão do baú e investe pesado (telegrafada) quando o herói entra no alcance.", 21, 1500, 50, 26, 2.0f, elite: true, slot: "mob_criatura_fossa"),
            D(VaelMoraMobKind.SlimeBruto, "Slime Bruto", "Brute Slime", "Tanque lento: ergue os braços (0,8 s) e esmaga o chão num raio de 4 m.", 20, 980, 50, 26, 1.8f, slot: "mob_slime_bruto"),
            D(VaelMoraMobKind.SlimeAtirador, "Slime Atirador", "Gunner Slime", "Mantém 7–13 m, mira (0,7 s) e cospe uma bolha ácida em linha reta; foge se o herói colar.", 19, 320, 42, 10, 2.4f, slot: "mob_slime_atirador"),
            D(VaelMoraMobKind.SlimeRapido, "Slime Rápido", "Swift Slime", "Corredor: circula, agacha (0,35 s) e dá o bote a 12 m/s; frágil.", 18, 230, 36, 8, 5.2f, slot: "mob_slime_rapido"),
            D(VaelMoraMobKind.GuardiaoCristalBosque, "Guardião de Cristal", "Crystal Guardian", "Ronda o Bosque de Vidro por waypoints; golpe de garras telegrafado (0,55 s) em arco à frente.", 20, 860, 46, 22, 2.4f, slot: "mob_guardiao_cristal_bosque"),
            // ---- Grande Caverna da Serpente: 2 espécies aracnídeas com habilidades telegrafadas e UI-UX dedicada
            D(VaelMoraMobKind.AracnideoOsseo, "Aracnídeo Ósseo", "Bone Stalker Spider", "Caçador ágil da Grande Caverna: dispara Teia Venenosa (lentidão + área tóxica) e executa Salto Ósseo telegrafado em alta velocidade.", 18, 740, 46, 20, 4.6f, slot: "mob_aracnideo_osseo"),
            D(VaelMoraMobKind.AracnideoVenenoCaverna, "Matriarca Abissal", "Obsidian Venom Matriarch", "Elite couraçada da Grande Caverna: libera Erupção de Espinhos Ósseos em área e Rajada de Ácido Esmeralda em leque triplo com poças corrosivas.", 19, 1520, 52, 26, 3.2f, elite: true, slot: "mob_aracnideo_veneno"),
        };

        private static VaelMoraMobDef D(VaelMoraMobKind k, string pt, string en, string beh, int lv, int hp, int atk, int def, float spd, bool elite = false, bool priority = false, string slot = null) =>
            new VaelMoraMobDef { Kind = k, NamePt = pt, NameEn = en, BehaviorPt = beh, Level = lv, MaxHp = hp, Atk = atk, Def = def, MoveSpeed = spd, IsElite = elite, IsPriorityTarget = priority, AssetSlotId = slot };

        public static VaelMoraMobDef Get(VaelMoraMobKind k) { foreach (var d in All) if (d.Kind == k) return d; return null; }
    }

    public enum SlimeAiState { Patrulha = 0, Telegrafando = 1, Investida = 2, Recuperando = 3, Contraindo = 4, Morto = 5 }

    public sealed class Projectile2D { public float X, Y, Vx, Vy, Life; public bool Dead; }

    /// <summary>IA 2D dos slimes do labirinto: waypoints + steering por raycast curto (delegate), SEM navmesh.</summary>
    public sealed class Slime2DBrain
    {
        public const float DetectRange = 9f;
        public const float DashTelegraph = 0.55f, DashSpeed = 13f, DashTime = 0.45f, DashRecover = 1.1f;
        public const float SpineTelegraph = 0.7f, SpineRange = 15f, SpineShardSpeed = 16f, SpineCooldown = 2.4f;
        public const float SplitContractSeconds = 0.4f, SplitPushSpeed = 6f;
        public const float AcidCloudSeconds = 2.5f;

        public VaelMoraMobKind Kind;
        public float X, Y, Vx, Vy;
        public float AX, AY, BX, BY;    // patrulha A↔B
        public int MaxHp, Hp;
        public SlimeAiState State;
        public float Timer;
        public float AimX, AimY;
        public bool HasSplit;
        public bool Invulnerable => State == SlimeAiState.Contraindo;
        private bool _toB = true;
        private float _bobT;
        private int _volley;
        public readonly List<Projectile2D> Shards = new List<Projectile2D>();
        /// <summary>Preenchido quando o Divisor se divide: 2 mini prontos para a apresentação instanciar.</summary>
        public readonly List<Slime2DBrain> SpawnedMinis = new List<Slime2DBrain>();
        public float AcidCloudRemaining { get; private set; }

        public static Slime2DBrain Create(VaelMoraMobKind k, float x, float y, float patrolHalf = 6f)
        {
            var def = VaelMoraMobCatalog.Get(k);
            int baseHp = def != null ? def.MaxHp : 100;
            int scaledHp = Math.Max(1, (int)Math.Round(baseHp * CombatEarlyGameBalanceSystem.GlobalMonsterHpMultiplier));
            var b = new Slime2DBrain { Kind = k, X = x, Y = y, AX = x - patrolHalf, AY = y, BX = x + patrolHalf, BY = y, MaxHp = scaledHp };
            b.Hp = b.MaxHp;
            return b;
        }

        /// <param name="los">(x0,y0,x1,y1) → true se há linha de visão (raycast curto da apresentação).</param>
        /// <param name="blockedAhead">(x,y,dirX,dirY) → true se há parede logo à frente (steering).</param>
        /// <param name="inSafeAura">(x,y) → true se o ponto está dentro da aura da Âncora de Luz (slime não entra).</param>
        public void Tick(float dt, float px, float py, Func<float, float, float, float, bool> los, Func<float, float, float, float, bool> blockedAhead, Func<float, float, bool> inSafeAura)
        {
            if (dt <= 0f) return;
            if (AcidCloudRemaining > 0f) AcidCloudRemaining = Math.Max(0f, AcidCloudRemaining - dt);
            TickShards(dt);
            if (State == SlimeAiState.Morto) return;
            float dx = px - X, dy = py - Y;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            bool sees = los == null || los(X, Y, px, py);
            bool playerSafe = inSafeAura != null && inSafeAura(px, py);

            switch (Kind)
            {
                case VaelMoraMobKind.SlimeEspinhoCristal:
                    Timer -= dt;
                    if (State == SlimeAiState.Telegrafando)
                    {
                        if (Timer <= 0f)
                        {
                            int n = 1 + (_volley++ % 3);
                            ResolveAimDirection(out float ux, out float uy);
                            for (int i = 0; i < n; i++)
                                Shards.Add(new Projectile2D { X = X + ux * (0.6f + i * 0.9f), Y = Y + uy * (0.6f + i * 0.9f), Vx = ux * SpineShardSpeed, Vy = uy * SpineShardSpeed, Life = 1.6f });
                            State = SlimeAiState.Recuperando; Timer = SpineCooldown;
                        }
                    }
                    else if (Timer <= 0f && dist <= SpineRange && sees && !playerSafe)
                    {
                        State = SlimeAiState.Telegrafando; Timer = SpineTelegraph;
                        SetAimVector(dx, dy);
                    }
                    return;

                default:
                    if (State == SlimeAiState.Contraindo)
                    {
                        Timer -= dt;
                        if (Timer <= 0f) DoSplit();
                        return;
                    }
                    if (State == SlimeAiState.Telegrafando)
                    {
                        Timer -= dt; Vx = Vy = 0f;
                        if (Timer <= 0f)
                        {
                            ResolveAimDirection(out float ux, out float uy);
                            Vx = ux * DashSpeed; Vy = uy * DashSpeed;
                            State = SlimeAiState.Investida; Timer = DashTime;
                        }
                        return;
                    }
                    if (State == SlimeAiState.Investida)
                    {
                        Timer -= dt;
                        MoveRespecting(dt, blockedAhead, inSafeAura);
                        if (Timer <= 0f) { State = SlimeAiState.Recuperando; Timer = DashRecover; Vx = Vy = 0f; }
                        return;
                    }
                    if (State == SlimeAiState.Recuperando)
                    {
                        Timer -= dt;
                        if (Timer <= 0f) State = SlimeAiState.Patrulha;
                        return;
                    }
                    // Patrulha A↔B com balanço senoidal
                    _bobT += dt;
                    var def = VaelMoraMobCatalog.Get(Kind);
                    float sp = def != null ? def.MoveSpeed : 2f;
                    float tx = _toB ? BX : AX;
                    float ddx = tx - X;
                    if (Math.Abs(ddx) < 0.25f) _toB = !_toB;
                    Vx = Math.Sign(ddx) * sp;
                    Vy = (float)Math.Cos(_bobT * 2.2f) * 0.6f;
                    MoveRespecting(dt, blockedAhead, inSafeAura);
                    if (dist <= DetectRange && sees && !playerSafe)
                    {
                        State = SlimeAiState.Telegrafando; Timer = DashTelegraph;
                        SetAimVector(dx, dy);
                    }
                    return;
            }
        }

        private void SetAimVector(float dx, float dy)
        {
            if (dx * dx + dy * dy <= 0.000001f) { AimX = 1f; AimY = 0f; }
            else { AimX = dx; AimY = dy; }
        }

        private void ResolveAimDirection(out float ux, out float uy)
        {
            float rawLen = (float)Math.Sqrt(AimX * AimX + AimY * AimY);
            if (rawLen <= 0.001f) { ux = 1f; uy = 0f; return; }
            ux = AimX / rawLen;
            uy = AimY / rawLen;
        }

        private void MoveRespecting(float dt, Func<float, float, float, float, bool> blockedAhead, Func<float, float, bool> inSafeAura)
        {
            float nx = X + Vx * dt, ny = Y + Vy * dt;
            if (blockedAhead != null && blockedAhead(X, Y, Math.Sign(Vx), 0f)) { Vx = 0f; nx = X; _toB = !_toB; }
            if (blockedAhead != null && Vy != 0f && blockedAhead(X, Y, 0f, Math.Sign(Vy))) { Vy = 0f; ny = Y; }
            if (inSafeAura != null && inSafeAura(nx, ny)) { Vx = -Vx; Vy = -Vy; _toB = !_toB; return; }
            X = nx; Y = ny;
        }

        private void TickShards(float dt)
        {
            for (int i = Shards.Count - 1; i >= 0; i--)
            {
                var s = Shards[i];
                s.X += s.Vx * dt; s.Y += s.Vy * dt; s.Life -= dt;
                if (s.Life <= 0f || s.Dead) Shards.RemoveAt(i);
            }
        }

        /// <summary>Retorna o dano efetivo. Divisor: ao cruzar 50% (mesmo em one-shot) entra em contração (0,4 s invulnerável) e depois divide.</summary>
        public int TakeDamage(int dmg)
        {
            if (State == SlimeAiState.Morto || Invulnerable || dmg <= 0) return 0;
            int prevHp = Hp;
            int dealt = Math.Min(Hp, dmg);
            Hp -= dealt;
            if (Kind == VaelMoraMobKind.SlimeDivisorMeduso && !HasSplit && Hp <= MaxHp / 2)
            {
                if (Hp <= 0)
                {
                    Hp = 1;
                    dealt = Math.Max(0, prevHp - Hp);
                }
                State = SlimeAiState.Contraindo; Timer = SplitContractSeconds; Vx = Vy = 0f;
                return dealt;
            }
            if (Hp <= 0)
            {
                State = SlimeAiState.Morto;
                if (Kind == VaelMoraMobKind.SlimeAcidoComum) AcidCloudRemaining = AcidCloudSeconds;
            }
            return dealt;
        }

        private void DoSplit()
        {
            HasSplit = true;
            int half = Math.Max(1, Hp / 2);
            for (int s = -1; s <= 1; s += 2)
            {
                var m = Create(VaelMoraMobKind.SlimeMiniDivisor, X + s * 0.8f, Y);
                m.MaxHp = half; m.Hp = half; m.Vx = s * SplitPushSpeed; m.State = SlimeAiState.Recuperando; m.Timer = 0.5f;
                SpawnedMinis.Add(m);
            }
            Hp = 0;
            State = SlimeAiState.Morto;
        }
    }

    /// <summary>Regras dos mobs-árvore (Bosque/Clareira).</summary>
    public static class TreeMobRules
    {
        public const float BrotoFuseSeconds = 1.6f;
        public const float BrotoExplosionRadius = 3.2f;
        public const float ShieldFrontHalfAngle = 60f;
        public const float ShieldDamageMultiplier = 0.15f;
        public const int ShieldHeavyHitsToBreak = 2;
        public const float SporeHealRadius = 8f;
        public const float SporeHealPercentPerSecond = 0.03f;
        public const float RootSnareInterval = 6f;
        public const float RootSnareSeconds = 1.8f;

        /// <summary>Ângulo entre a frente do Tronco-Escudo e a direção de onde veio o golpe (graus, 0 = de frente).</summary>
        public static int ApplyShieldTrunkDamage(int dmg, float hitAngleFromFrontDeg, bool heavyHit, ref int heavyHitsTaken, ref bool shieldBroken)
        {
            if (!shieldBroken && heavyHit) { heavyHitsTaken++; if (heavyHitsTaken >= ShieldHeavyHitsToBreak) shieldBroken = true; }
            bool frontal = Math.Abs(hitAngleFromFrontDeg) <= ShieldFrontHalfAngle;
            if (!shieldBroken && frontal) return Math.Max(1, (int)Math.Round(dmg * ShieldDamageMultiplier));
            return dmg;
        }

        /// <summary>Broto de Vidro: o pavio corre perto do herói; interromper (acertar) reseta. true = explodiu agora.</summary>
        public static bool TickBrotoFuse(ref float fuse, float dt, bool nearHero, bool interruptedThisFrame)
        {
            if (interruptedThisFrame) { fuse = 0f; return false; }
            if (!nearHero) { fuse = Math.Max(0f, fuse - dt); return false; }
            fuse += dt;
            if (fuse >= BrotoFuseSeconds) { fuse = 0f; return true; }
            return false;
        }

        public static int SporeHealPerSecond(int targetMaxHp) => Math.Max(1, (int)Math.Round(targetMaxHp * SporeHealPercentPerSecond));
    }

    /// <summary>Parede de cristal rachada: só golpe pesado / stagger / explosão; 3 golpes pesados (explosão conta 2).</summary>
    public sealed class BreakableCrystalWall
    {
        public const int HitsToBreak = 3;
        public int Hits { get; private set; }
        public bool Broken => Hits >= HitsToBreak;
        public enum HitKind { Leve = 0, Pesado = 1, Stagger = 2, Explosao = 3 }

        public bool Hit(HitKind k)
        {
            if (Broken || k == HitKind.Leve) return false;
            Hits = Math.Min(HitsToBreak, Hits + (k == HitKind.Explosao ? 2 : 1));
            return Broken;
        }

        public void ForceBreak() => Hits = HitsToBreak;
    }

    /// <summary>Âncora de Luz: cura o grupo, define respawn, aura segura onde slimes não entram.</summary>
    public static class LightAnchorRules
    {
        public const float SafeAuraRadius = 5.5f;
        public static bool InSafeAura(float ax, float ay, float x, float y) { float dx = x - ax, dy = y - ay; return dx * dx + dy * dy <= SafeAuraRadius * SafeAuraRadius; }
    }
}
