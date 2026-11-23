using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat
{
    public sealed class AetherStatusDefinition
    {
        public StatusEffectType Type;
        public string Id;
        public string NamePt;
        public string BaseName;
        public bool IsBuff;
        public string Mechanics;
        public string Vfx3DDescription;
        public string PrimaryColorHex;
    }

    public sealed class ArcanaSkillEntry
    {
        public string Id;
        public string Name;
        public string Mechanics;
        public string Vfx3D;
        public int MpCost;
        public int RangeMax;
        public ElementType Element = ElementType.Physical;
        public StatusEffectType InflictsStatus = StatusEffectType.None;
    }

    public sealed class ArcanaPrereq
    {
        public string ClassId;
        public int RequiredLevel;
    }

    public sealed class ArcanaClassDefinition
    {
        public string Id;
        public string Name;
        public string BaseJobName;
        public int ArcanaNumber; // 0..21
        public string ArcanaTitle;
        public JobType MappedCoreJob;
        public string CosmicOrigin;
        public List<ArcanaPrereq> Prerequisites = new List<ArcanaPrereq>();
        public int RequiredCrystallizedKills;
        public string[] AllowedEquipment;
        public string VisualStyle3D;
        public string CommandSetName;
        public List<ArcanaSkillEntry> ActiveSkills = new List<ArcanaSkillEntry>();
        public string[] ReactionSkills;
        public string[] SupportSkills;
        public string[] MovementSkills;
        public int BaseMove = 4;
        public int BaseJump = 3;
    }

    public sealed class LegendaryArchetypeDefinition
    {
        public string Id;
        public string Name;
        public string BaseReference;
        public string CosmicOrigin;
        public string VisualStyle3D;
        public string[] AllowedEquipment;
        public string UniqueCommandSetName;
        public List<ArcanaSkillEntry> UniqueSkills = new List<ArcanaSkillEntry>();
    }

    /// <summary>
    /// Motor de Regras dos Status e Evolução Arcana ("Crônicas do Éter Partido").
    /// </summary>
    public static class AetherStatusRules
    {
        public static bool CanUnitMove(CombatUnitState unit)
        {
            if (unit == null || !unit.IsAlive) return false;
            return !unit.HasStatus(StatusEffectType.Immobilize)
                && !unit.HasStatus(StatusEffectType.Stop)
                && !unit.HasStatus(StatusEffectType.Petrify)
                && !unit.HasStatus(StatusEffectType.Sleep)
                && !unit.HasStatus(StatusEffectType.Stun);
        }

        public static bool CanUnitAct(CombatUnitState unit)
        {
            if (unit == null || !unit.IsAlive) return false;
            return !unit.HasStatus(StatusEffectType.Disable)
                && !unit.HasStatus(StatusEffectType.Stop)
                && !unit.HasStatus(StatusEffectType.Petrify)
                && !unit.HasStatus(StatusEffectType.Sleep)
                && !unit.HasStatus(StatusEffectType.Stun);
        }

        public static bool CanCastMagic(CombatUnitState unit)
        {
            if (!CanUnitAct(unit)) return false;
            return !unit.HasStatus(StatusEffectType.Silence)
                && !unit.HasStatus(StatusEffectType.Berserk)
                && !unit.HasStatus(StatusEffectType.Toad);
        }

        public static float GetChargeTimeMultiplier(CombatUnitState unit)
        {
            if (unit == null) return 1f;
            if (unit.HasStatus(StatusEffectType.Stop) || unit.HasStatus(StatusEffectType.Petrify) || unit.HasStatus(StatusEffectType.Sleep))
                return 0f;

            float mult = 1f;
            if (unit.HasStatus(StatusEffectType.Haste)) mult *= 1.50f;
            if (unit.HasStatus(StatusEffectType.Slow)) mult *= 0.50f;
            return mult;
        }

        public static float GetPhysicalDamageMultiplier(CombatUnitState attacker, CombatUnitState defender)
        {
            float mult = 1f;
            if (attacker != null)
            {
                if (attacker.HasStatus(StatusEffectType.Berserk)) mult *= 1.50f;
                if (attacker.HasStatus(StatusEffectType.Invisible)) mult *= 2.00f;
                if (attacker.HasStatus(StatusEffectType.Toad)) mult *= 0.15f;
            }
            if (defender != null)
            {
                if (defender.HasStatus(StatusEffectType.Protect)) mult *= 0.67f;
            }
            return mult;
        }

        public static float GetMagicalDamageMultiplier(CombatUnitState attacker, CombatUnitState defender)
        {
            int atkFaith = attacker != null ? attacker.EffectiveFaith : 70;
            int defFaith = defender != null ? defender.EffectiveFaith : 70;

            // Atheist (Corte de Sinal) força Sintonia 0 -> imunidade mágica total
            if (atkFaith <= 0 || defFaith <= 0) return 0f;

            // Normalizado em torno de 70x70 = 1.0; Super-Sintonia (100x100) maximiza!
            float faithScale = (atkFaith / 70f) * (defFaith / 70f);
            if (defender != null && defender.HasStatus(StatusEffectType.Shell))
                faithScale *= 0.67f;
            return faithScale;
        }

        public static float GetPhysicalHitChanceMultiplier(CombatUnitState attacker)
        {
            if (attacker != null && attacker.HasStatus(StatusEffectType.Blind))
                return 0.50f;
            return 1.0f;
        }

        public static bool CanUnlockArcanaClass(string classId, Dictionary<string, int> classLevels, int crystallizedKills = 0)
        {
            var def = AetherChroniclesCatalog.GetClass(classId);
            if (def == null) return false;
            if (crystallizedKills < def.RequiredCrystallizedKills) return false;
            if (def.Prerequisites == null || def.Prerequisites.Count == 0) return true;
            if (classLevels == null) return false;

            for (int i = 0; i < def.Prerequisites.Count; i++)
            {
                var req = def.Prerequisites[i];
                if (!classLevels.TryGetValue(req.ClassId, out int lvl) || lvl < req.RequiredLevel)
                    return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Bíblia Completa de Backend: "Crônicas do Éter Partido"
    /// - 9 Buffs + 16 Debuffs (25 Status Effects com Mecânica + Cenografia 3D)
    /// - 22 Classes Arcanas (Arcanos 0 a XXI com Origem Cósmica, Pré-requisitos, Equipamentos, VFX 3D e Habilidades)
    /// - 9 Arquétipos Lendários (Heróis Únicos com Lore, Estilo 3D e Habilidades Exclusivas)
    /// </summary>
    public static class AetherChroniclesCatalog
    {
        private static readonly Dictionary<StatusEffectType, AetherStatusDefinition> _statuses = new Dictionary<StatusEffectType, AetherStatusDefinition>();
        private static readonly Dictionary<string, ArcanaClassDefinition> _classes = new Dictionary<string, ArcanaClassDefinition>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<ArcanaClassDefinition> _classList = new List<ArcanaClassDefinition>();
        private static readonly Dictionary<string, LegendaryArchetypeDefinition> _legendaries = new Dictionary<string, LegendaryArchetypeDefinition>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<LegendaryArchetypeDefinition> _legendaryList = new List<LegendaryArchetypeDefinition>();
        private static bool _initialized;

        public static IReadOnlyCollection<AetherStatusDefinition> AllStatuses
        {
            get { EnsureInitialized(); return _statuses.Values; }
        }

        public static IReadOnlyList<ArcanaClassDefinition> AllClasses
        {
            get { EnsureInitialized(); return _classList; }
        }

        public static IReadOnlyList<LegendaryArchetypeDefinition> AllLegendaries
        {
            get { EnsureInitialized(); return _legendaryList; }
        }

        public static AetherStatusDefinition GetStatus(StatusEffectType type)
        {
            EnsureInitialized();
            return _statuses.TryGetValue(type, out var d) ? d : null;
        }

        public static ArcanaClassDefinition GetClass(string id)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(id)) return null;
            return _classes.TryGetValue(id, out var c) ? c : null;
        }

        public static LegendaryArchetypeDefinition GetLegendary(string id)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(id)) return null;
            return _legendaries.TryGetValue(id, out var l) ? l : null;
        }

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            RegisterStatuses();
            Register22ArcanaClasses();
            Register9LegendaryArchetypes();
        }

        private static void AddStatus(StatusEffectType type, string id, string namePt, string baseName, bool isBuff, string mech, string vfx3d, string hex)
        {
            _statuses[type] = new AetherStatusDefinition
            {
                Type = type,
                Id = id,
                NamePt = namePt,
                BaseName = baseName,
                IsBuff = isBuff,
                Mechanics = mech,
                Vfx3DDescription = vfx3d,
                PrimaryColorHex = hex
            };
        }

        private static void RegisterStatuses()
        {
            // 9 Buffs
            AddStatus(StatusEffectType.Protect, "protect", "Campo Físico", "Protect", true, "Reduz dano físico recebido em 33%.", "Placas de energia âmbar-dourada metálica pulsando nos ombros e tórax.", "#F5B841");
            AddStatus(StatusEffectType.Shell, "shell", "Campo Arcano", "Shell", true, "Reduz dano mágico recebido em 33% e diminui chance de debuffs.", "Runas prateadas e violeta orbitando lentamente ao redor da cintura com poeira estelar.", "#B58CFF");
            AddStatus(StatusEffectType.Haste, "haste", "Aceleração", "Haste", true, "Velocidade de turno (CT) aumentada em +50%.", "Linhas de vento dourado e faíscas cinéticas saindo dos calcanhares e ombros.", "#FFD95A");
            AddStatus(StatusEffectType.Regen, "regen", "Nanoregeneração", "Regen", true, "Recupera 10% do HP máximo no início de cada turno.", "Enxame suave de micro-esporos luminosos verde-jade subindo da armadura.", "#2EE59D");
            AddStatus(StatusEffectType.Reraise, "reraise", "Backup Vital", "Reraise", true, "Ao cair a 0 HP, revive automaticamente no turno seguinte com pouco HP.", "Chama branca estelar em formato de fênix minimalista acima do ombro direito.", "#F0F8FF");
            AddStatus(StatusEffectType.Reflect, "reflect", "Espelho de Fase", "Reflect", true, "Rebate a próxima magia direcionada para o lado oposto.", "Três escudos de cristal lapidado prismático girando ao redor do personagem.", "#7AE8FF");
            AddStatus(StatusEffectType.Float, "float", "Antigravidade", "Float", true, "Flutua 1m acima do piso (+1.0m vantagem vertical); imune a ataques terrestres (Earth) e dano de queda; escala qualquer altura/paredão ignorando JumpHeight.", "Pedregulhos e poeira levitando sob as botas com distorção suave de ar.", "#64D2FF");
            AddStatus(StatusEffectType.Invisible, "invisible", "Camuflagem", "Invisible", true, "Inimigos ignoram o alvo; próximo ataque dá dano dobrado e encerra o efeito.", "Refração óptica estilo camaleão/vidro líquido quase transparente.", "#A8D5E5");
            AddStatus(StatusEffectType.Faith, "faith", "Super-Sintonia", "Faith", true, "Força Sintonia para 100 (maximiza dano e cura mágica causada e recebida).", "Olhos brilham em azul-celeste intenso com anéis de constelações acima da cabeça.", "#48BFFF");

            // 16 Debuffs
            AddStatus(StatusEffectType.Poison, "poison", "Radiação", "Poison", false, "Perde 12,5% do HP máximo ao fim de cada turno.", "Névoa tóxica verde-ácido escorrendo do corpo com bolhas químicas nos pés.", "#7CFF3A");
            AddStatus(StatusEffectType.Blind, "blind", "Blefe Óptico", "Blind", false, "Reduz drasticamente a precisão física (-50%).", "Fumaça escura densa com cinzas cintilantes cobrindo os olhos.", "#3C3E4A");
            AddStatus(StatusEffectType.Silence, "silence", "Silenciador", "Silence", false, "Impede uso de magias e habilidades vocais.", "Faixas de selos rúnicos vermelhos travados em 'X' diante do rosto.", "#E0485A");
            AddStatus(StatusEffectType.Sleep, "sleep", "Hibernação", "Sleep", false, "Perde turnos até o tempo acabar ou receber dano físico.", "Corpo inclinado; esporos azuis soníferos flutuam em espiral acima da cabeça.", "#5B84FF");
            AddStatus(StatusEffectType.Immobilize, "immobilize", "Âncora Gravitacional", "Immobilize", false, "Zera movimento (não anda), mas ainda ataca e usa skills.", "Pesos de energia gravitacional roxo-ferro prendendo as botas ao chão.", "#7F4CFF");
            AddStatus(StatusEffectType.Disable, "disable", "Travamento Motor", "Disable", false, "Impede ações (ataques/skills), mas permite caminhar.", "Filamentos de eletricidade estática laranja envolvendo os braços e mãos.", "#FF8A2B");
            AddStatus(StatusEffectType.Slow, "slow", "Desaceleração", "Slow", false, "Velocidade de turno (CT) reduzida pela metade (-50%).", "Lama temporal azul-escura escorrendo pelas pernas em câmera lenta.", "#284B8C");
            AddStatus(StatusEffectType.Stop, "stop", "Estase", "Stop", false, "Congela totalmente a unidade (sem turno, ação, movimento ou esquiva).", "Travado no frame exato envolto em película de gelo temporal transparente.", "#9BE8FF");
            AddStatus(StatusEffectType.Petrify, "petrify", "Cristalização", "Petrify", false, "Transforma em estátua mineral inativa; todo o time assim resulta em derrota.", "Malha 3D coberta por shader de quartzo cinza-azulado rachado e rígido.", "#7E8C9E");
            AddStatus(StatusEffectType.Confuse, "confuse", "Curto-Circuito", "Confuse", false, "Perde controle e ataca aliados/inimigos aleatoriamente; cura com dano físico.", "Faíscas desordenadas e estrelas de luz caótica girando tortas sobre a cabeça.", "#FFDC42");
            AddStatus(StatusEffectType.Berserk, "berserk", "Fúria Neural", "Berserk", false, "Perde controle, ganha +50% PA e só ataca fisicamente o inimigo mais próximo.", "Vapor escaldante vermelho-sangue nos ombros com veias luminosas no rosto.", "#D92626");
            AddStatus(StatusEffectType.Charm, "charm", "Sedução Neural", "Charm", false, "Luta temporariamente pelo time oposto; cura ao sofrer dano físico.", "Pétalas rosadas bioluminescentes e névoa aromática cintilante orbitando a cabeça.", "#FF6EB4");
            AddStatus(StatusEffectType.Doom, "doom", "Sentença", "Doom", false, "Contagem regressiva de 3 turnos; ao zerar, nocaute instantâneo (0 HP).", "Chama espectral roxo-negra formando relógio de caveira com 3, 2, 1 queimando.", "#6D1B99");
            AddStatus(StatusEffectType.Toad, "toad", "Mutação", "Toad", false, "Transforma o alvo em pequeno anfíbio bioluminescente mutado (sem skills).", "Substituição do modelo 3D por sapo-cristal pós-apocalíptico saltitante.", "#52D66A");
            AddStatus(StatusEffectType.Undead, "undead", "Necro-Vírus", "Undead", false, "Curas causam dano; pode voltar à vida sozinho após morrer.", "Pele/armadura desaturada com esporos cinzentos e olhos brilhando em roxo pálido.", "#8B7AA8");
            AddStatus(StatusEffectType.Atheist, "atheist", "Corte de Sinal", "Atheist", false, "Força Sintonia para 0 (imune a toda magia de dano, cura ou debuff mágico).", "Poeira de ferro cinzenta em aura opaca que absorve qualquer brilho mágico.", "#6E737D");
        }

        private static ArcanaSkillEntry Sk(string id, string name, string mech, string vfx, int mp = 0, int range = 1, ElementType el = ElementType.Physical, StatusEffectType st = StatusEffectType.None)
        {
            return new ArcanaSkillEntry { Id = id, Name = name, Mechanics = mech, Vfx3D = vfx, MpCost = mp, RangeMax = range, Element = el, InflictsStatus = st };
        }

        private static ArcanaPrereq Req(string classId, int level) => new ArcanaPrereq { ClassId = classId, RequiredLevel = level };

        private static void AddClass(ArcanaClassDefinition c)
        {
            _classes[c.Id] = c;
            _classList.Add(c);
        }

        private static void Register22ArcanaClasses()
        {
            // 1. Sucateiro — Arcano 0: O Louco
            AddClass(new ArcanaClassDefinition
            {
                Id = "sucateiro", Name = "Sucateiro", BaseJobName = "Squire", ArcanaNumber = 0, ArcanaTitle = "O Louco",
                MappedCoreJob = JobType.Colonist,
                CosmicOrigin = "Errantes sem nome que sobreviveram nas cinzas da Convergência com a faísca humana pura do ponto zero.",
                AllowedEquipment = new[] { "Vibro-Faca", "Espada Energética", "Machado Hidráulico", "Mangual Gravitacional", "Capuz", "Traje", "Acessório" },
                VisualStyle3D = "Sucata industrial reciclada, couro gasto, metal oxidado, faíscas quentes e poeira real.",
                CommandSetName = "Sobrevivência",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("suc_focus", "Sobrecarga", "+1 PA permanente na batalha.", "Vapor quente sai do traje com faíscas subindo do chão."),
                    Sk("suc_rush", "Investida", "Dano físico leve + chance de empurrar 1 tile.", "Avanço brusco levantando poeira e faíscas brancas."),
                    Sk("suc_stone", "Arremessar Sucata", "Dano físico leve à distância (alcance 4) + empurrão.", "Engrenagem/pedra arremessada em arco real.", 0, 4),
                    Sk("suc_salve", "Primeiros Socorros", "Cura Blefe Óptico, Radiação e Silenciador em si.", "Spray rápido de névoa medicinal branca.")
                },
                ReactionSkills = new[] { "Contragolpe Cinético" },
                SupportSkills = new[] { "Coleta de Dados (+JP)", "Modo Defesa", "Equipar Machados", "Domador de Mutantes" },
                MovementSkills = new[] { "Propulsor +1" }
            });

            // 2. Bio-Alquimista — Arcano I: O Mago
            AddClass(new ArcanaClassDefinition
            {
                Id = "bio_alquimista", Name = "Bio-Alquimista", BaseJobName = "Chemist", ArcanaNumber = 1, ArcanaTitle = "O Mago",
                MappedCoreJob = JobType.BioMage,
                CosmicOrigin = "Estudiosos do sangue luminescente das plantas mutadas e laboratórios orbitais que transformam matéria em milagre vivo.",
                AllowedEquipment = new[] { "Vibro-Faca", "Rifle de Pulso", "Capuz", "Traje", "Acessório" },
                VisualStyle3D = "Vidro temperado, tubos de ensaio bioluminescentes (esmeralda, ciano, âmbar) e vapores químicos.",
                CommandSetName = "Bio-Insumos",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("alq_soro", "Nano-Soro I/II/III", "Cura HP até 4 tiles de distância via Disparo de Cápsula.", "Frasco brilhante verde explode em gotículas curativas.", 0, 4),
                    Sk("alq_eter", "Células de Éter & Elixir Estelar", "Restaura MP ou HP/MP completos.", "Ampola azul/dourada estoura em névoa energética.", 0, 4),
                    Sk("alq_purif", "Antitoxina / Purificador / Panaceia", "Remove status negativos em aliado.", "Névoa branca limpa debuffs do alvo.", 0, 4),
                    Sk("alq_desfib", "Desfibrilador Rúnico", "Revive aliado caído à distância.", "Cápsula dourada dispara pulso vital.", 0, 4)
                },
                ReactionSkills = new[] { "Injeção Automática" },
                SupportSkills = new[] { "Disparo de Cápsula (Inata)", "Trava de Segurança", "Troca Rápida" },
                MovementSkills = new[] { "Scanner de Relíquias" }
            });

            // 3. Vanguarda — Arcano IV: O Imperador
            AddClass(new ArcanaClassDefinition
            {
                Id = "vanguarda", Name = "Vanguarda", BaseJobName = "Knight", ArcanaNumber = 4, ArcanaTitle = "O Imperador",
                MappedCoreJob = JobType.Vanguard,
                CosmicOrigin = "Muralhas vivas temperadas com pó de meteorito, encarnando Ordem, Gravidade Firme e Autoridade.",
                Prerequisites = new List<ArcanaPrereq> { Req("sucateiro", 2) },
                AllowedEquipment = new[] { "Espada Energética", "Espada-Relíquia", "Escudo Defletor", "Capacete Pesado", "Exo-Armadura", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Aço escovado pesado, placas hidráulicas, brasões dourado-cobre e impactos sísmicos.",
                CommandSetName = "Sabotagem Tática",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("van_rend_eq", "Romper Visor / Exo-Armadura / Escudo / Arma", "Destrói permanentemente o equipamento visado.", "Lâmina cobre-incandescente com estilhaços metálicos."),
                    Sk("van_rend_st", "Drenar Potência / Freio Cinético / Drenar Éter / Interferência", "Reduz PA (-3), Speed (-2), MP (-50%) ou MA (-3).", "Selo de ferro brilhante se racha liberando energia drenada.")
                },
                ReactionSkills = new[] { "Bloqueio de Lâmina (Parry)" },
                SupportSkills = new[] { "Equipar Exo-Armadura", "Equipar Escudos", "Equipar Espadas" },
                MovementSkills = Array.Empty<string>(), BaseMove = 3
            });

            // 4. Atirador de Fótons — Arcano XVI: A Torre
            AddClass(new ArcanaClassDefinition
            {
                Id = "atirador_fotons", Name = "Atirador de Fótons", BaseJobName = "Archer", ArcanaNumber = 16, ArcanaTitle = "A Torre",
                MappedCoreJob = JobType.StarRanger,
                CosmicOrigin = "Sentinelas das torres arruinadas canalizando luz estelar residual através de lentes de quartzo.",
                Prerequisites = new List<ArcanaPrereq> { Req("sucateiro", 2) },
                AllowedEquipment = new[] { "Arco de Fótons", "Besta Eletromagnética", "Escudo Defletor (com Besta)", "Capuz", "Traje", "Acessório" },
                VisualStyle3D = "Lentes ópticas, feixes solares concentrados, fibra luminosa branca-ciano e faíscas fotônicas.",
                CommandSetName = "Mira Calibrada",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("ati_carga", "Carga +1 a +20", "Carrega o disparo por ticks extras para dano físico massivo.", "Luz solar sugada em anéis ópticos estourando em estrela branca.", 0, 6)
                },
                ReactionSkills = new[] { "Overclock de Velocidade", "Defletor Balístico" },
                SupportSkills = new[] { "Equipar Bestas", "Mira a Laser (Concentration)" },
                MovementSkills = new[] { "Impulso Vertical +1" }
            });

            // 5. Cibermonge — Arcano VIII: A Força
            AddClass(new ArcanaClassDefinition
            {
                Id = "cibermonge", Name = "Cibermonge", BaseJobName = "Monk", ArcanaNumber = 8, ArcanaTitle = "A Força",
                MappedCoreJob = JobType.Vanguard,
                CosmicOrigin = "Monges das montanhas magnéticas que descobriram o corpo humano como o maior reator de Éter.",
                Prerequisites = new List<ArcanaPrereq> { Req("vanguarda", 3) },
                AllowedEquipment = new[] { "Mãos Vazias (Punhos Biônicos)", "Traje", "Acessório" },
                VisualStyle3D = "Energia chi dourado-âmbar orgânica com pistões de bronze e ondas de pressão no ar.",
                CommandSetName = "Artes Cinéticas",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("mon_spin", "Impacto Giratório", "Dano físico nos 4 tiles adjacentes.", "Anel de vento dourado e faíscas cinéticas."),
                    Sk("mon_rep", "Sequência Hidráulica", "1 a 9 golpes aleatórios em 1 alvo adjacente.", "Rajada frenética de socos com rastros de calor laranja."),
                    Sk("mon_aura", "Pulso de Éter", "Dano físico à distância (alcance 3).", "Bola densa de ar comprimido e aura dourada.", 0, 3),
                    Sk("mon_shock", "Onda de Choque", "Dano físico em linha reta de até 8 tiles.", "Fenda luminosa correndo pelo solo lançando pedras.", 0, 8),
                    Sk("mon_doom", "Golpe de Colapso", "Aplica Sentença (Doom) em alvo adjacente.", "Onda de pressão roxa atravessando o inimigo.", 0, 1, ElementType.Dark, StatusEffectType.Doom),
                    Sk("mon_purif", "Descontaminar", "Remove debuffs de aliados adjacentes.", "Onda de luz branca dissolve partículas escuras."),
                    Sk("mon_chakra", "Fluxo Interno", "Restaura HP e MP do usuário e adjacentes.", "Aura dourada e esmeralda sobe do solo."),
                    Sk("mon_rev", "Reanimar", "Revive aliado adjacente com 20% HP.", "Descarga vital acende o tórax do aliado.")
                },
                ReactionSkills = new[] { "Contra-Ataque", "Reflexo Preventivo", "Sobrevivência Crítica" },
                SupportSkills = new[] { "Punho Amplificado (Inata)" },
                MovementSkills = new[] { "Regeneração Cinética" }
            });

            // 6. Saqueador — Arcano XII: O Enforcado
            AddClass(new ArcanaClassDefinition
            {
                Id = "saqueador", Name = "Saqueador", BaseJobName = "Thief", ArcanaNumber = 12, ArcanaTitle = "O Enforcado",
                MappedCoreJob = JobType.StarRanger,
                CosmicOrigin = "Sobreviventes das metrópoles soterradas que invertem o ângulo para achar brechas em qualquer fortaleza.",
                Prerequisites = new List<ArcanaPrereq> { Req("atirador_fotons", 3) },
                AllowedEquipment = new[] { "Vibro-Faca", "Capuz", "Traje", "Acessório" },
                VisualStyle3D = "Capas esfarrapadas com néon discreto, cabos magnéticos prateados e movimentação ágil.",
                CommandSetName = "Extração",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("saq_steal", "Sifão de Créditos/EXP & Extrair Equipamentos", "Rouba recursos ou arranca o item equipado do inimigo.", "Cabo magnético prateado puxa o item brilhando."),
                    Sk("saq_charm", "Sedução Neural", "Aplica Sedução Neural (Charm) em alvo.", "Sopro de poeira estelar rosa-dourada.", 0, 3, ElementType.Cosmic, StatusEffectType.Charm)
                },
                ReactionSkills = new[] { "Evasão Dinâmica", "Mãos Magnéticas" },
                SupportSkills = new[] { "Colheita Biológica (Poach)" },
                MovementSkills = new[] { "Propulsor +2", "Salto +2" }, BaseMove = 4, BaseJump = 4
            });

            // 7. Luminar — Arcano II: A Sacerdotisa
            AddClass(new ArcanaClassDefinition
            {
                Id = "luminar", Name = "Luminar", BaseJobName = "White Mage", ArcanaNumber = 2, ArcanaTitle = "A Sacerdotisa",
                MappedCoreJob = JobType.BioMage,
                CosmicOrigin = "Guardiões da luz primordial que escutam a melodia das nebulosas berçário para curar e proteger.",
                Prerequisites = new List<ArcanaPrereq> { Req("bio_alquimista", 2) },
                AllowedEquipment = new[] { "Cajado Estelar", "Capuz", "Traje", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Luz divina branco pérola, ouro antigo, god rays volumétricos, penas luminosas e círculos astronômicos.",
                CommandSetName = "Luz Estelar",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("lum_cure", "Restaurar I / II / III / IV", "Cura HP em área crescente (cruz até 2 tiles).", "Colunas de luz solar e eclipse dourado curativo.", 12, 4, ElementType.Light),
                    Sk("lum_raise", "Ressuscitar / Ressuscitar Total", "Revive aliado (50%/100% HP); destrói Necro-Vírus.", "Raio de aurora celestial com asas de luz etérea.", 18, 4, ElementType.Light),
                    Sk("lum_reraise", "Backup Vital", "Aplica Reraise em 1 aliado.", "Estrela minúscula acende sobre o ombro.", 16, 4, ElementType.Light, StatusEffectType.Reraise),
                    Sk("lum_regen", "Nanoregeneração", "Aplica Regen em cruz.", "Brisa verde-dourada de pólen estelar.", 10, 4, ElementType.Light, StatusEffectType.Regen),
                    Sk("lum_prot", "Campo Físico / Campo Arcano / Barreira Total", "Aplica Protect, Shell ou ambos em área.", "Cúpulas concêntricas de ouro e prata.", 14, 4, ElementType.Light, StatusEffectType.Protect),
                    Sk("lum_esuna", "Purgar", "Remove debuffs em cruz.", "Onda de luz pura evapora selos negativos.", 14, 4, ElementType.Light),
                    Sk("lum_holy", "Feixe Solar (Holy)", "Dano mágico massivo de Luz em 1 alvo.", "Cinco esferas solares convergem em pilar de fogo solar.", 48, 5, ElementType.Light)
                },
                ReactionSkills = new[] { "Auto-Reparo" },
                SupportSkills = new[] { "Blindagem de Éter" },
                MovementSkills = Array.Empty<string>()
            });

            // 8. Arcanista de Plasma — Arcano XV: O Diabo
            AddClass(new ArcanaClassDefinition
            {
                Id = "arcanista_plasma", Name = "Arcanista de Plasma", BaseJobName = "Black Mage", ArcanaNumber = 15, ArcanaTitle = "O Diabo",
                MappedCoreJob = JobType.VoidChronomancer,
                CosmicOrigin = "Canalizadores dos reatores colapsados que dobram calor estelar, relâmpagos e o zero absoluto.",
                Prerequisites = new List<ArcanaPrereq> { Req("bio_alquimista", 2) },
                AllowedEquipment = new[] { "Condutor de Plasma", "Capuz", "Traje", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Plasma incandescente, relâmpagos ramificados violentos, geleiras pontiagudas e fumaça de combustão.",
                CommandSetName = "Fissão Elemental",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("arc_fire", "Plasma I / II / III / IV", "Dano mágico de Fogo/Plasma em área crescente.", "Mini-estrela instável detona em onda termobárica.", 16, 4, ElementType.Fire),
                    Sk("arc_thun", "Arco Voltaico I / II / III / IV", "Dano Elétrico em área crescente.", "Tempestade iônica dispara raios ramificados.", 16, 4, ElementType.Lightning),
                    Sk("arc_bliz", "Crio-Zero I / II / III / IV", "Dano de Gelo em área crescente.", "Estalagmites glaciais e nevasca cósmica.", 16, 4, ElementType.Ice),
                    Sk("arc_pois", "Radiação & Mutação", "Aplica Poison ou Toad em cruz.", "Nuvem química verde ou raio roxo genético.", 12, 4, ElementType.Dark, StatusEffectType.Poison),
                    Sk("arc_death", "Desintegração", "Chance de nocaute instantâneo em 1 alvo.", "Vórtice negro-carmesim e foice espectral.", 24, 4, ElementType.Dark),
                    Sk("arc_flare", "Fulgor Estelar (Flare)", "Dano mágico não-elemental colossal em 1 alvo.", "Implosão de luz seguida de explosão nuclear azul-branca.", 52, 5, ElementType.Cosmic)
                },
                ReactionSkills = new[] { "Retaliação de Éter" },
                SupportSkills = new[] { "Amplificador de Fluxo" },
                MovementSkills = Array.Empty<string>()
            });

            // 9. Psiônico — Arcano IX: O Eremita
            AddClass(new ArcanaClassDefinition
            {
                Id = "psionico", Name = "Psiônico", BaseJobName = "Mystic", ArcanaNumber = 9, ArcanaTitle = "O Eremita",
                MappedCoreJob = JobType.BioMage,
                CosmicOrigin = "Sábios das cavernas de obsidiana que manipulam a mente coletiva do cosmos com um sussurro.",
                Prerequisites = new List<ArcanaPrereq> { Req("luminar", 3) },
                AllowedEquipment = new[] { "Condutor de Plasma", "Cajado Estelar", "Bastão de Ressonância", "Grimório", "Capuz", "Traje", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Névoas índigo e magenta, olhos místicos flutuantes, ondas psíquicas e runas manuscritas.",
                CommandSetName = "Artes Psiônicas",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("psi_debuffs", "Blefe / Silenciador / Hibernação / Travamento / Caos / Fúria / Necro-Vírus", "Aplica debuffs mentais e neurais.", "Olho psíquico dispara onda violeta na mente do alvo.", 12, 4, ElementType.Dark),
                    Sk("psi_drain", "Dreno de Éter & Sifão Vital", "Drena 25% do MP ou HP máximo do alvo.", "Fios luminosos azul/rubi fluem até o bastão.", 16, 4, ElementType.Dark),
                    Sk("psi_faith", "Super-Sintonia / Corte de Sinal / Pânico / Resetar Buffs", "Altera Sintonia (100/0), Determinação (-20) ou limpa buffs.", "Selo astral ou onda circular branca-índigo.", 12, 4, ElementType.Cosmic),
                    Sk("psi_petrify", "Cristalização (Induration)", "Aplica Petrify em 1 alvo.", "Veios de quartzo cinza-azulado sobem do chão.", 20, 4, ElementType.Earth, StatusEffectType.Petrify)
                },
                ReactionSkills = new[] { "Reciclagem de Éter" },
                SupportSkills = new[] { "Reforço Estrutural" },
                MovementSkills = new[] { "Coletor de Fluxo" }
            });

            // 10. Cronomante Estelar — Arcano X: A Roda da Fortuna
            AddClass(new ArcanaClassDefinition
            {
                Id = "cronomante_estelar", Name = "Cronomante Estelar", BaseJobName = "Time Mage", ArcanaNumber = 10, ArcanaTitle = "A Roda da Fortuna",
                MappedCoreJob = JobType.VoidChronomancer,
                CosmicOrigin = "Sobreviventes das bolhas de dobra espacial que escutam o tique-taque das órbitas galácticas.",
                Prerequisites = new List<ArcanaPrereq> { Req("arcanista_plasma", 3) },
                AllowedEquipment = new[] { "Cajado Estelar", "Capuz", "Traje", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Astrolábios dourados, anéis planetários, lente gravitacional de Einstein e meteoros incandescentes.",
                CommandSetName = "Astro-Cronomancia",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("cro_haste", "Aceleração / Desaceleração (+)", "Altera velocidade de turno em área.", "Astrolábio dourado ou roxo gira sob os alvos.", 12, 4, ElementType.Cosmic, StatusEffectType.Haste),
                    Sk("cro_stop", "Estase (Stop)", "Congela alvos em cruz.", "Ampulheta astral congela a poeira no ar.", 18, 4, ElementType.Cosmic, StatusEffectType.Stop),
                    Sk("cro_grav_util", "Âncora Gravitacional / Antigravidade / Espelho de Fase", "Immobilize, Float ou Reflect.", "Ondas gravitacionais ou prisma fragmentado.", 12, 4, ElementType.Cosmic),
                    Sk("cro_quick", "Dobra Instantânea (Quick)", "Enche 100% da barra CT de 1 aliado.", "Fenda circular dourada impulsiona o aliado.", 24, 4, ElementType.Cosmic),
                    Sk("cro_grav", "Singularidade / Buraco Negro", "Dano de 25% ou 50% do HP máximo em área.", "Esfera negra distorce o cenário antes de implodir.", 30, 4, ElementType.Dark),
                    Sk("cro_meteor", "Chuva de Meteoros (Meteor)", "Dano mágico não-elemental massivo em área gigante.", "Rochas cósmicas em plasma roxo-laranja abrem crateras.", 60, 5, ElementType.Cosmic)
                },
                ReactionSkills = new[] { "Escudo de Éter", "Dobra de Emergência" },
                SupportSkills = new[] { "Processamento Rápido" },
                MovementSkills = new[] { "Teleporte Quântico", "Levitação" }
            });

            // 11. Terraformador — Arcano III: A Imperatriz
            AddClass(new ArcanaClassDefinition
            {
                Id = "terraformador", Name = "Terraformador", BaseJobName = "Geomancer", ArcanaNumber = 3, ArcanaTitle = "A Imperatriz",
                MappedCoreJob = JobType.Engineer,
                CosmicOrigin = "Caminhantes sintonizados com a vitalidade selvagem do planeta mutado que despertam a fúria de cada bioma.",
                Prerequisites = new List<ArcanaPrereq> { Req("cibermonge", 4) },
                AllowedEquipment = new[] { "Espada Energética", "Machado Hidráulico", "Escudo Defletor", "Capuz", "Traje", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Raízes bioluminescentes, pedras flutuantes com musgo, lava real, cristais e água luminosa.",
                CommandSetName = "Ressonância Ambiental",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("ter_biomas", "12 Ressonâncias de Bioma (Ruína, Maré Ácida, Esporo Cristalino, Fogo-Fátuo, Tectônico, Cipó, Vento Solar, Magma, Duna, Nevasca, Lâmina de Vento, Reator)", "Ataque mágico instantâneo 0 MP em cruz (alcance 5) + 25% debuff do terreno.", "Erupção tátil do elemento do piso sob os alvos.", 0, 5, ElementType.Earth)
                },
                ReactionSkills = new[] { "Fúria do Bioma" },
                SupportSkills = new[] { "Sobrecarga de Ataque" },
                MovementSkills = new[] { "Tração Total", "Isolamento Térmico" }
            });

            // 12. Lançador Orbital — Arcano VII: O Carro
            AddClass(new ArcanaClassDefinition
            {
                Id = "lancador_orbital", Name = "Lançador Orbital", BaseJobName = "Dragoon", ArcanaNumber = 7, ArcanaTitle = "O Carro",
                MappedCoreJob = JobType.StarPaladin,
                CosmicOrigin = "Ex-pilotos de queda orbital com lanças propulsoras que descem sobre o inimigo como cometas.",
                Prerequisites = new List<ArcanaPrereq> { Req("saqueador", 4) },
                AllowedEquipment = new[] { "Lança Propulsora", "Escudo Defletor", "Capacete Pesado", "Exo-Armadura", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Armadura escamada aeroespacial, chamas azuis de turbina, Mach cone e crateras de impacto.",
                CommandSetName = "Salto Orbital",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("lan_jump", "Salto Orbital (Alcance 2–8 / Altitude 2–8)", "Sai do mapa imune e cai causando dano físico massivo (1,5x com Lança).", "Turbinas azul-brancas decolam e despencam com cone sônico branco.", 0, 8)
                },
                ReactionSkills = new[] { "Reator de Emergência" },
                SupportSkills = new[] { "Equipar Lanças Propulsoras" },
                MovementSkills = new[] { "Jato Antigravidade (Ignore Elevation)" }
            });

            // 13. Emissário — Arcano V: O Hierofante
            AddClass(new ArcanaClassDefinition
            {
                Id = "emissario", Name = "Emissário", BaseJobName = "Orator", ArcanaNumber = 5, ArcanaTitle = "O Hierofante",
                MappedCoreJob = JobType.Engineer,
                CosmicOrigin = "Diplomatas místicos que usam vibração vocal rúnica e rifles de pulso para despertar ou quebrar consciências.",
                Prerequisites = new List<ArcanaPrereq> { Req("psionico", 3) },
                AllowedEquipment = new[] { "Vibro-Faca", "Rifle de Pulso", "Capuz", "Traje", "Acessório" },
                VisualStyle3D = "Casacos diplomáticos com colares acústicos de latão/cristal e anéis de vibração sonora.",
                CommandSetName = "Frequência Neural",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("emi_rec", "Recrutar / Inspirar / Intimidar / Sintonizar / Dessintonizar", "Converte inimigo ou altera Determinação/Sintonia (alcance 4).", "Anéis de vibração sonora dourados ou vermelhos viajam até o alvo.", 0, 4),
                    Sk("emi_freq", "Frequência Alfa (Sleep) / Provocação (Berserk) / Sentença (Doom) / Taxar", "Aplica status vocais ou rouba créditos.", "Ondas acústicas distorcem o ar ao redor da cabeça do alvo.", 0, 4)
                },
                ReactionSkills = new[] { "Cancelamento de Ruído" },
                SupportSkills = new[] { "Equipar Rifles", "Tradutor Xeno", "Controle de Feras" },
                MovementSkills = Array.Empty<string>()
            });

            // 14. Invocador Cósmico — Arcano XIX: O Sol
            AddClass(new ArcanaClassDefinition
            {
                Id = "invocador_cosmico", Name = "Invocador Cósmico", BaseJobName = "Summoner", ArcanaNumber = 19, ArcanaTitle = "O Sol",
                MappedCoreJob = JobType.VoidChronomancer,
                CosmicOrigin = "Abridores de portais celestes que chamam os Arquitetos Estelares das nebulosas para o plano físico.",
                Prerequisites = new List<ArcanaPrereq> { Req("cronomante_estelar", 3) },
                AllowedEquipment = new[] { "Condutor de Plasma", "Capuz", "Traje", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Portais rasgados no céu, entidades monumentais de constelações vivas e luz volumétrica sem fogo amigo.",
                CommandSetName = "Projeção Astral",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("inv_elem", "Valkíria Crio / Arquiteto Voltaico / Titã Solar / Colosso Tectônico / Leviatã / Fênix", "Dano elemental massivo em área grande sem fogo amigo.", "Colossos celestiais descem de portais no céu.", 32, 5, ElementType.Cosmic),
                    Sk("inv_sup", "Núcleo-Sonda / Luz Primordial / Égide Orbital / Prisma / Brisa Estelar", "Cura em área, escudo global (Golem), Reflect ou Silence.", "Entidades luminosas abençoam o grupo.", 26, 5, ElementType.Light),
                    Sk("inv_ult", "Dragão de Nébulas (Bahamut) / Ceifador Quântico (Odin) / Espectro do Vazio / Ciclope / Arquiteto Ômega (Zodiark)", "Dano cósmico supremo em área colossal.", "Dragão de galáxia ou eclipse dos 12 signos implode a arena.", 65, 5, ElementType.Cosmic)
                },
                ReactionSkills = new[] { "Recarga Crítica" },
                SupportSkills = new[] { "Eficiência Energética (Halve MP)" },
                MovementSkills = Array.Empty<string>()
            });

            // 15. Ronin de Cristal — Arcano XI: A Justiça
            AddClass(new ArcanaClassDefinition
            {
                Id = "ronin_cristal", Name = "Ronin de Cristal", BaseJobName = "Samurai", ArcanaNumber = 11, ArcanaTitle = "A Justiça",
                MappedCoreJob = JobType.StarPaladin,
                CosmicOrigin = "Forjadores de katanas de quartzo vitrificado que guardam memórias de guerreiros antigos.",
                Prerequisites = new List<ArcanaPrereq> { Req("vanguarda", 4), Req("cibermonge", 5), Req("lancador_orbital", 2) },
                AllowedEquipment = new[] { "Katana de Cristal", "Capacete Pesado", "Exo-Armadura", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Armadura samurai futurista com placas de quartzo, cortes cristalinos e pétalas minerais.",
                CommandSetName = "Descarga de Lâmina (Iaido)",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("ron_atk", "Ashura / Kotetsu / Osafune / Ama-no-Murakumo / Chirijiraden / Kiku-ichimonji / Muramasa", "Dano mágico instantâneo em área ao redor (ou linha de 8 tiles).", "Arcos gigantes de luz cristalina do azul ao rubi incandescente.", 0, 2, ElementType.Cosmic),
                    Sk("ron_sup", "Murasame / Kiyomori / Masamune", "Cura aliados, aplica Protect+Shell ou Haste+Regen ao redor.", "Chuva turquesa, pétalas de escudo ou anel branco-dourado.", 0, 2, ElementType.Light)
                },
                ReactionSkills = new[] { "Desvio Relâmpago (Shirahadori)", "Contragolpe Brutal" },
                SupportSkills = new[] { "Equipar Katanas", "Empunhadura Dupla" },
                MovementSkills = new[] { "Passo Hidrofóbico" }
            });

            // 16. Espectro de Fase — Arcano XVIII: A Lua
            AddClass(new ArcanaClassDefinition
            {
                Id = "espectro_fase", Name = "Espectro de Fase", BaseJobName = "Ninja", ArcanaNumber = 18, ArcanaTitle = "A Lua",
                MappedCoreJob = JobType.StarRanger,
                CosmicOrigin = "Assassinos que dobram a luz em fibra estelar escura, deslizando entre sombras com duas lâminas.",
                Prerequisites = new List<ArcanaPrereq> { Req("atirador_fotons", 4), Req("saqueador", 5), Req("terraformador", 2) },
                AllowedEquipment = new[] { "Vibro-Faca", "Lâmina de Fase", "Mangual Gravitacional", "Capuz", "Traje", "Acessório" },
                VisualStyle3D = "Silhueta azul-noturno e prata lunar, fumaça de sombra e rastros duplos néon ciano/violeta.",
                CommandSetName = "Arremesso Tático (Throw)",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("esp_throw", "Arremessar Discos de Plasma, Granadas e Armas", "Dano físico alto proporcional à Velocidade (alcance = Move).", "Salto acrobático com fumaça prateada lançando projétil luminoso.", 0, 5)
                },
                ReactionSkills = new[] { "Esquiva Quântica (Reflexes)", "Camuflagem Óptica (Vanish)" },
                SupportSkills = new[] { "Combate Duplo (Inata)" },
                MovementSkills = Array.Empty<string>(), BaseMove = 4, BaseJump = 4
            });

            // 17. Oráculo Quântico — Arcano XIV: A Temperança (Mestre Exclusivo do Tempo & Rollback Quântico)
            AddClass(new ArcanaClassDefinition
            {
                Id = "oraculo_quantico", Name = "Oráculo Quântico", BaseJobName = "Quantum Time Oracle", ArcanaNumber = 14, ArcanaTitle = "A Temperança",
                MappedCoreJob = JobType.VoidChronomancer,
                CosmicOrigin = "Senhores exclusivos do tempo que atacam desacelerando inimigos (Slow até Stop por vários turnos) e gravam o Rollback Quântico para rebobinar aliados à vida, mana e skills sem apagar o dano causado!",
                Prerequisites = new List<ArcanaPrereq> { Req("luminar", 5), Req("arcanista_plasma", 5), Req("cronomante_estelar", 4), Req("psionico", 4) },
                AllowedEquipment = new[] { "Condutor de Plasma", "Grimório", "Capuz", "Traje", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Relógios astrais dourados/ciano, ampulhetas flutuantes, anéis anti-horários de Rollback e estilhaços de vidro temporal.",
                CommandSetName = "Domínio Temporal",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("ora_chrono_dart", "Lança do Segundo Partido", "Dano Cósmico que aplica Slow; se o alvo já tiver Slow, congela em Stop por múltiplos turnos!", "Lança de cristal temporal dourado-ciano travando ponteiro sobre o inimigo.", 10, 5, ElementType.Cosmic, StatusEffectType.Slow),
                    Sk("ora_time_dilation", "Erosão de Segundos", "Dano Cósmico em cruz + drena -40 CT + aplica Slow (ou Stop se já estiver sob Slow).", "Bolha translúcida em cruz com anéis desacelerando em espiral.", 18, 5, ElementType.Cosmic, StatusEffectType.Slow),
                    Sk("ora_stasis_prison", "Prisão de Estase Absoluta", "Sela o inimigo fora do relógio em Stop absoluto por 3 turnos (20s) + dano temporal.", "Jaula hexagonal de vidro temporal congelando o alvo no ar.", 22, 4, ElementType.Cosmic, StatusEffectType.Stop),
                    Sk("ora_rollback", "Rollback Quântico", "Grava Foto Temporal (HP, MP, Posição, Cooldowns). Se o aliado morrer durante o buff, volta no tempo inteiro — mantendo TODO o dano causado aos inimigos!", "Dupla hélice anti-horária dourado-turquesa e anéis de relógio girando para trás.", 26, 5, ElementType.Cosmic),
                    Sk("ora_echo_cast", "Pulso do Futuro Próximo", "Ataque temporal que pulsa duas vezes no relógio (impacto imediato + 50% de pulso temporal).", "Projétil duplo defasado criando dois impactos gêmeos em cascata.", 16, 5, ElementType.Cosmic),
                    Sk("ora_accelerate_pulse", "Salto de Relógio", "Adianta um aliado no relógio (+65% CT), aplica Haste e zera os cooldowns das suas skills!", "Engrenagens e anéis solares subindo em velocidade ao redor do aliado.", 14, 5, ElementType.Cosmic, StatusEffectType.Haste),
                    Sk("ora_temporal_collapse", "Colapso da Ampulheta", "Ultimate em área: dano Cósmico massivo, DOBRA o dano (2.0x) em alvos sob Slow/Stop e estende Stop por +2 turnos!", "Ampulheta colossal flutuante implodindo em nova dourado-violeta sobre a arena.", 34, 5, ElementType.Cosmic)
                },
                ReactionSkills = new[] { "Vínculo de Dano", "Rebobinar Reflexo" },
                SupportSkills = new[] { "Processamento de Dados (+EXP)" },
                MovementSkills = new[] { "Mineração de EXP", "Mineração de JP" }, BaseMove = 3
            });

            // 18. Sintetizador — Arcano VI: Os Enamorados
            AddClass(new ArcanaClassDefinition
            {
                Id = "sintetizador", Name = "Sintetizador", BaseJobName = "Bard", ArcanaNumber = 6, ArcanaTitle = "Os Enamorados",
                MappedCoreJob = JobType.BioMage,
                CosmicOrigin = "Músicos de harpas laser que mantêm a humanidade unida elevando todos os aliados pelo mapa inteiro.",
                Prerequisites = new List<ArcanaPrereq> { Req("invocador_cosmico", 5), Req("emissario", 5) },
                AllowedEquipment = new[] { "Sintetizador/Harpa Laser", "Capuz", "Traje", "Acessório" },
                VisualStyle3D = "Cordas de luz ouro/âmbar/turquesa, partituras luminosas e ondas acústicas harmônicas.",
                CommandSetName = "Frequência Harmônica",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("sin_song", "Onda de Éter / Pulso Vital / Ritmo / Ressonância PA/MA / Sinfonia Cósmica / Acorde Final", "Buffs contínuos no mapa inteiro para todos os aliados.", "Fitas de luz melódica sobem ao céu e caem como aura quente.", 0, 99, ElementType.Light)
                },
                ReactionSkills = new[] { "Pico Arcano (+1 MA)" },
                SupportSkills = Array.Empty<string>(),
                MovementSkills = new[] { "Propulsor +3", "Voo Estelar (Fly)" }
            });

            // 19. Tecelã de Néon — Arcano XVII: A Estrela
            AddClass(new ArcanaClassDefinition
            {
                Id = "tecela_neon", Name = "Tecelã de Néon", BaseJobName = "Dancer", ArcanaNumber = 17, ArcanaTitle = "A Estrela",
                MappedCoreJob = JobType.StarRanger,
                CosmicOrigin = "Dançarinas de véus de fibra óptica que executam coreografias contínuas drenando todo o exército inimigo.",
                Prerequisites = new List<ArcanaPrereq> { Req("terraformador", 5), Req("lancador_orbital", 5) },
                AllowedEquipment = new[] { "Vibro-Faca", "Véu de Fibra Óptica", "Módulo Orbital", "Diadema Estelar", "Capuz", "Traje", "Acessório" },
                VisualStyle3D = "Tecidos fluidos com física real brilhando em magenta, ciano e índigo estelar.",
                CommandSetName = "Dissonância Cinética",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("tec_dance", "Sifão / Colapso / Distorção / Enfraquecimento / Interferência / Dança da Entropia / Reset de Ciclo", "Debuffs e dano contínuos em todos os inimigos do mapa.", "Arcos de tecido luminoso descem anéis magenta-índigo sobre os inimigos.", 0, 99, ElementType.Dark)
                },
                ReactionSkills = new[] { "Sobrecarga Física (+1 PA)" },
                SupportSkills = Array.Empty<string>(),
                MovementSkills = new[] { "Salto +3", "Voo Estelar (Fly)" }
            });

            // 20. Holográfico — Arcano XX: O Julgamento
            AddClass(new ArcanaClassDefinition
            {
                Id = "holografico", Name = "Holográfico", BaseJobName = "Mime", ArcanaNumber = 20, ArcanaTitle = "O Julgamento",
                MappedCoreJob = JobType.VoidChronomancer,
                CosmicOrigin = "Consciência de luz estruturada desperta nos servidores cristalinos que espelha qualquer ação aliada.",
                Prerequisites = new List<ArcanaPrereq> { Req("sucateiro", 8), Req("bio_alquimista", 8), Req("terraformador", 5), Req("lancador_orbital", 5), Req("emissario", 5), Req("invocador_cosmico", 5) },
                AllowedEquipment = Array.Empty<string>(),
                VisualStyle3D = "100% holográfico — malha Fresnel ciano-iridescente, scanlines sutis e projeções translúcidas.",
                CommandSetName = "Espelhamento (Mimic)",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("hol_mimic", "Espelhamento (Inata)", "Repete automaticamente a ação de qualquer aliado na direção relativa sem gastar turno/MP.", "Scanlines prismáticas projetam réplica ciano-iridescente da arma/magia.", 0, 99, ElementType.Cosmic)
                },
                ReactionSkills = Array.Empty<string>(),
                SupportSkills = new[] { "Punho Amplificado (Inata)", "Mira a Laser (Inata)", "Domador de Mutantes (Inata)" },
                MovementSkills = Array.Empty<string>()
            });

            // 21. Cavaleiro do Vazio — Arcano XIII: A Morte
            AddClass(new ArcanaClassDefinition
            {
                Id = "cavaleiro_vazio", Name = "Cavaleiro do Vazio", BaseJobName = "Dark Knight", ArcanaNumber = 13, ArcanaTitle = "A Morte",
                MappedCoreJob = JobType.StarPaladin,
                CosmicOrigin = "Guerreiros da Matéria Escura que dominam espada e plasma destrutivo sacrificando vitalidade por poder absoluto.",
                Prerequisites = new List<ArcanaPrereq> { Req("vanguarda", 8), Req("arcanista_plasma", 8), Req("terraformador", 8), Req("lancador_orbital", 8), Req("ronin_cristal", 8), Req("espectro_fase", 8) },
                RequiredCrystallizedKills = 20,
                AllowedEquipment = new[] { "Espada Energética", "Espada-Relíquia", "Lâmina do Vazio", "Machado Hidráulico", "Escudo Defletor", "Capacete Pesado", "Exo-Armadura", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Armadura de obsidiana cósmica com fendas carmesim-violeta, fumaça gravitacional e relâmpagos negros.",
                CommandSetName = "Entropia",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("cav_sang", "Lâmina Sanguínea", "Dano físico alto (alcance 3) drenando 100% em HP.", "Fenda vermelha projeta pilares sombrios retornando em corrente rubi.", 0, 3, ElementType.Dark),
                    Sk("cav_abis", "Corte Abissal", "Dano de MP (alcance 3) drenando Éter.", "Lâmina violeta-negra arranca faíscas azuis de Éter.", 0, 3, ElementType.Dark),
                    Sk("cav_rupt", "Ruptura", "Dano físico alto (alcance 3) + chance de Estase (Stop).", "Cruz de sombras e raios vermelhos trava o inimigo.", 0, 3, ElementType.Dark, StatusEffectType.Stop),
                    Sk("cav_onda", "Onda de Matéria Escura", "Consome 20% HP próprio para dano massivo em linha/área.", "Fenda de vazio rasga o solo com chamas negras.", 0, 4, ElementType.Dark),
                    Sk("cav_colap", "Colapso Gravitacional", "Consome 30% HP próprio para dano colossal ao redor + Radiação/Sentença.", "Esfera de matéria escura engole a luz da arena.", 0, 3, ElementType.Dark, StatusEffectType.Doom)
                },
                ReactionSkills = Array.Empty<string>(),
                SupportSkills = new[] { "Instabilidade (Vehemence: +50% dano causado/recebido)" },
                MovementSkills = new[] { "Propulsor +3" }
            });

            // 22. Núcleo Primordial — Arcano XXI: O Mundo
            AddClass(new ArcanaClassDefinition
            {
                Id = "nucleo_primordial", Name = "Núcleo Primordial", BaseJobName = "Onion Knight", ArcanaNumber = 21, ArcanaTitle = "O Mundo",
                MappedCoreJob = JobType.StarPaladin,
                CosmicOrigin = "A plenitude absoluta de quem percorreu todos os caminhos cósmicos, podendo empunhar qualquer relíquia.",
                Prerequisites = new List<ArcanaPrereq> { Req("sucateiro", 6), Req("bio_alquimista", 6) },
                AllowedEquipment = new[] { "TODOS os equipamentos e relíquias do jogo (Conjunto Primordial)" },
                VisualStyle3D = "Armadura branco-perolada e ouro astral com núcleo aurora refletindo todo o espectro cósmico.",
                CommandSetName = "Plenitude Cósmica",
                ActiveSkills = new List<ArcanaSkillEntry>(),
                ReactionSkills = Array.Empty<string>(),
                SupportSkills = Array.Empty<string>(),
                MovementSkills = Array.Empty<string>()
            });
        }

        private static void AddLegendary(LegendaryArchetypeDefinition l)
        {
            _legendaries[l.Id] = l;
            _legendaryList.Add(l);
        }

        private static void Register9LegendaryArchetypes()
        {
            AddLegendary(new LegendaryArchetypeDefinition
            {
                Id = "paladina_solar", Name = "Paladina Solar", BaseReference = "Agrias — Holy Knight",
                CosmicOrigin = "Última guardiã da Ordem da Aurora empunhando um fragmento estável de estrela branca.",
                VisualStyle3D = "Armadura branca e azul-real, capa esvoaçante, espada solar e trovões celestiais.",
                AllowedEquipment = new[] { "Espadas Energéticas", "Espadas-Relíquia", "Escudo Defletor", "Capacete Pesado", "Exo-Armadura", "Manto de Éter", "Acessório" },
                UniqueCommandSetName = "Lâmina Solar",
                UniqueSkills = new List<ArcanaSkillEntry>
                {
                    Sk("leg_pal_stasis", "Julgamento de Estase", "Dano físico massivo em cruz (alcance 2) + Estase.", "Cinco pilares de gelo solar dourado caem do céu.", 0, 2, ElementType.Light, StatusEffectType.Stop),
                    Sk("leg_pal_split", "Fenda Sísmica", "Dano físico alto (alcance 3) + Sentença (Doom).", "Rachadura luminosa azul-ouro explode sob o inimigo.", 0, 3, ElementType.Light, StatusEffectType.Doom),
                    Sk("leg_pal_crush", "Corte Aniquilador", "Dano físico alto (alcance 3) + Morte Instantânea.", "Feixe solar corta em 'X' com anel incandescente.", 0, 3, ElementType.Light),
                    Sk("leg_pal_light", "Estocada do Relâmpago", "Dano altíssimo em cruz (alcance 3) + Silenciador.", "Espada colossal de relâmpago dourado desce do céu.", 0, 3, ElementType.Lightning, StatusEffectType.Silence),
                    Sk("leg_pal_nova", "Supernova Sagrada", "Dano colossal em linha de 5 tiles + Curto-Circuito.", "Cinco explosões sequenciais de fogo solar.", 0, 5, ElementType.Light, StatusEffectType.Confuse)
                }
            });

            AddLegendary(new LegendaryArchetypeDefinition
            {
                Id = "grao_arquiteto_lamina", Name = "Grão-Arquiteto da Lâmina", BaseReference = "Orlandeau — Sword Saint",
                CosmicOrigin = "Comandante lendário 'Trovão Estelar' que dominou Lâmina Solar, Entropia e Corte Desmontador.",
                VisualStyle3D = "Manto aço e ouro envelhecido com relâmpagos brancos e sombras controladas.",
                AllowedEquipment = new[] { "Espadas Energéticas", "Espadas-Relíquia", "Katanas de Cristal", "Escudo", "Capacete Pesado", "Exo-Armadura", "Manto de Éter", "Acessório" },
                UniqueCommandSetName = "Arte Suprema da Lâmina",
                UniqueSkills = new List<ArcanaSkillEntry>
                {
                    Sk("leg_orl_all", "Lâmina Solar (5) + Dreno do Vazio (2) + Corte Desmontador (4)", "Combina integralmente os 3 arsenais lendários com velocidade superior.", "Traços de relâmpago prateado exclusivos em todos os golpes.", 0, 5, ElementType.Lightning)
                }
            });

            AddLegendary(new LegendaryArchetypeDefinition
            {
                Id = "engenheiro_balistico", Name = "Engenheiro Balístico", BaseReference = "Mustadio — Machinist",
                CosmicOrigin = "Mestre relojoeiro das oficinas subterrâneas restaurador de rifles pré-Colapso.",
                VisualStyle3D = "Dieselpunk/sci-fi tático, óculos de precisão, mira laser vermelha e cápsulas ejetadas.",
                AllowedEquipment = new[] { "Rifles de Pulso", "Capuz", "Traje", "Acessório" },
                UniqueCommandSetName = "Tiro Cirúrgico",
                UniqueSkills = new List<ArcanaSkillEntry>
                {
                    Sk("leg_mus_leg", "Disparo nos Propulsores", "Aplica Âncora Gravitacional (Immobilize) até 8 tiles.", "Mira laser trava nos pés liberando grampo gravitacional.", 0, 8, ElementType.Physical, StatusEffectType.Immobilize),
                    Sk("leg_mus_arm", "Disparo nos Atuadores", "Aplica Travamento Motor (Disable) até 8 tiles.", "Tiro no ombro gera estalo elétrico paralisante.", 0, 8, ElementType.Physical, StatusEffectType.Disable),
                    Sk("leg_mus_seal", "Selo Purificador", "Aplica Cristalização (Petrify) instantânea em Necro-Vírus.", "Munição de prata solar explode em selo rúnico branco.", 0, 8, ElementType.Light, StatusEffectType.Petrify)
                }
            });

            AddLegendary(new LegendaryArchetypeDefinition
            {
                Id = "inquisidor_psionico", Name = "Inquisidor Psiônico", BaseReference = "Beowulf — Templar",
                CosmicOrigin = "Caçador de anomalias que fundiu sua espada a um amplificador neural proibido.",
                VisualStyle3D = "Armadura grafite e índigo escuro com capa carmesim e lâmina de fumaça psiônica roxa.",
                AllowedEquipment = new[] { "Espadas Energéticas", "Espadas-Relíquia", "Escudo", "Capacete Pesado", "Exo-Armadura", "Manto de Éter", "Acessório" },
                UniqueCommandSetName = "Lâmina Neural",
                UniqueSkills = new List<ArcanaSkillEntry>
                {
                    Sk("leg_beo_cuts", "Cortes Neurais (Blind/Silence/Berserk/Sleep/Confuse/Faith/Pavor/Cristal/Sifão)", "Instantâneos à distância (alcance 4) com acerto altíssimo.", "Foice fina de névoa índigo atravessa o alvo.", 0, 4, ElementType.Dark),
                    Sk("leg_beo_shock", "Impacto de Choque", "Dano igual ao HP perdido pelo Inquisidor.", "Aura vermelha das feridas dispara feixe cinético carmesim.", 0, 4, ElementType.Physical),
                    Sk("leg_beo_dispel", "Purificação Total", "Remove todos os buffs do inimigo.", "Estocada libera onda prateada estilhaçando escudos.", 0, 4, ElementType.Light)
                }
            });

            AddLegendary(new LegendaryArchetypeDefinition
            {
                Id = "hibrida_draconica", Name = "Híbrida Dracônica", BaseReference = "Reis — Dragonkin",
                CosmicOrigin = "Fusão de DNA humano com o sangue cósmico dos Dragões Estelares guardiões dos pilares planetários.",
                VisualStyle3D = "Escamas iridescentes, olhos dourados reptilianos e asas dracônicas etéreas nos golpes fortes.",
                AllowedEquipment = new[] { "Mãos Vazias", "Módulos Orbitais", "Diademas Estelares", "Capuz", "Traje", "Acessório" },
                UniqueCommandSetName = "Sopro Cósmico",
                UniqueSkills = new List<ArcanaSkillEntry>
                {
                    Sk("leg_rei_breath", "Sopro Crio / Solar / Voltaico", "Dano elemental alto em linha de 2 tiles (0 MP).", "Asas dracônicas abrem projetando cone elemental.", 0, 2, ElementType.Fire),
                    Sk("leg_rei_bond", "Vínculo / Comando / Despertar Ancestral", "Sedução, recrutamento ou buff permanente em aliados dracônicos.", "Anel ou pilar de fogo dourado com rugido.", 0, 3, ElementType.Light),
                    Sk("leg_rei_holy", "Julgamento Estelar", "Múltiplos impactos aleatórios de Luz em área grande (0 MP).", "Chuva de estrelas cadentes douradas.", 0, 4, ElementType.Light)
                }
            });

            AddLegendary(new LegendaryArchetypeDefinition
            {
                Id = "quebradora_sistemas", Name = "Quebradora de Sistemas", BaseReference = "Meliadoul — Divine Knight",
                CosmicOrigin = "Engenheira-templária mestre em ondas de ressonância destrutiva que pulverizam defesas.",
                VisualStyle3D = "Armadura vermelho-vinho e prata polida com ondas de choque carmesim-ouro.",
                AllowedEquipment = new[] { "Espadas Energéticas", "Espadas-Relíquia", "Lanças Propulsoras", "Bestas", "Escudo", "Capacete Pesado", "Exo-Armadura", "Manto de Éter", "Acessório" },
                UniqueCommandSetName = "Corte Desmontador",
                UniqueSkills = new List<ArcanaSkillEntry>
                {
                    Sk("leg_mel_crush", "Demolir Visor / Carapaça / Escudo / Armamento / Implante", "Alcance 3, dano massivo + 100% de quebra do slot visado.", "Ondas carmesim-ouro desmontam placas em estilhaços.", 0, 3, ElementType.Physical)
                }
            });

            AddLegendary(new LegendaryArchetypeDefinition
            {
                Id = "mercenario_dimensional", Name = "Mercenário Dimensional", BaseReference = "Cloud — Soldier",
                CosmicOrigin = "Guerreiro arrancado de outra linha temporal carregando Matéria planetária condensada.",
                VisualStyle3D = "Espada larga colossal com ranhuras verde-turquesa e cortes aéreos cinematográficos.",
                AllowedEquipment = new[] { "Espadas Energéticas (requer Lâmina de Matéria)", "Capuz", "Traje", "Acessório" },
                UniqueCommandSetName = "Overdrive (Limit)",
                UniqueSkills = new List<ArcanaSkillEntry>
                {
                    Sk("leg_cld_braver", "Corte Valente / Corte Cruzado / Onda da Lâmina / Lâmina Ascendente", "Golpes de alta potência, execução e paralisia.", "Rastros azul-turquesa rachando o solo.", 0, 4, ElementType.Physical),
                    Sk("leg_cld_ult", "Chuva de Cometas / Tornado Final / Onicorte (Omnislash)", "Bombardeio, morte/cristalização em área ou sequência suprema de múltiplos cortes.", "Dezenas de cortes luminosos encerrando em explosão pura.", 0, 4, ElementType.Cosmic)
                }
            });

            AddLegendary(new LegendaryArchetypeDefinition
            {
                Id = "gemeos_anomalia", Name = "Gêmeos da Anomalia", BaseReference = "Rapha & Marach — Skyseer & Netherseer",
                CosmicOrigin = "Nascidos no epicentro de uma tempestade de Éter bipartida (alta Sintonia vs. baixa Sintonia).",
                VisualStyle3D = "Irmã em auroras celestes azul-douradas; irmão em vestes negras/violeta com fendas abissais.",
                AllowedEquipment = new[] { "Vibro-Facas", "Cajados Estelares", "Bastões de Ressonância", "Capuz", "Traje", "Manto de Éter", "Acessório" },
                UniqueCommandSetName = "Tempestades da Anomalia",
                UniqueSkills = new List<ArcanaSkillEntry>
                {
                    Sk("leg_gem_storm", "Mantra / Asura / Diamante / Hidragão / Vórtice / Demônio (Celeste vs. Abissal)", "1 a 6 acertos aleatórios em área em cruz.", "Pilares celestes claros ou explosões abissais de antimatéria.", 0, 4, ElementType.Cosmic)
                }
            });

            AddLegendary(new LegendaryArchetypeDefinition
            {
                Id = "corsario_estelar", Name = "Corsário Estelar", BaseReference = "Balthier — Sky Pirate",
                CosmicOrigin = "Capitão de aeronave a velas solares unindo extração de Saqueador e precisão balística.",
                VisualStyle3D = "Colete de couro técnico com latão dourado, anéis de navegação e pólvora azul-dourada.",
                AllowedEquipment = new[] { "Rifles de Pulso", "Espadas Energéticas", "Lanças Propulsoras", "Arcos de Fótons", "Bestas", "Capuz", "Traje", "Acessório" },
                UniqueCommandSetName = "Pirataria Espacial",
                UniqueSkills = new List<ArcanaSkillEntry>
                {
                    Sk("leg_bal_plunder", "Pilhagem Completa (Heart/Gil/EXP/Equipamentos)", "Extração aprimorada com maior taxa de sucesso.", "Gancho energético dourado arranca o item sem perder a pose.", 0, 3, ElementType.Physical),
                    Sk("leg_bal_snipe", "Disparo nos Propulsores / Atuadores / Selo Purificador", "Immobilize, Disable e Petrify em Necro-Vírus.", "Tiro balístico azul-dourado preciso.", 0, 8, ElementType.Physical),
                    Sk("leg_bal_barrage", "Rajada Orbital (Barrage)", "4 ataques consecutivos (50% cada = 200% com crítico independente).", "Quatro rastros azul-ouro paralelos com explosão final.", 0, 8, ElementType.Physical)
                }
            });
        }
    }
}
