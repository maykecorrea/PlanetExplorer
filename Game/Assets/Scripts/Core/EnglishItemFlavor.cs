using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core
{
    /// <summary>
    /// Descrições de item, efeitos de conjunto, habilidades únicas de armadura
    /// e chrome da modal de personagem / inventário / equipamento em EN.
    /// O texto-fonte permanece em PT-BR; esta é a fonte da verdade para EN.
    /// </summary>
    public static partial class EnglishTextCatalog
    {
        private static readonly Regex SkillNecklaceDescRx = new Regex(
            @"^\[Colar de Habilidade · Tier (\d+)\] Concede \+(.+)% de potência exclusiva em \[(.+)\](.*)$",
            RegexOptions.Compiled);

        private static readonly Regex SkillNecklacePotencyRx = new Regex(
            @"^\+(\d+)% potência em \[(.+)\]( e -15% custo de MP da habilidade)?\.?$",
            RegexOptions.Compiled);

        private static readonly Regex PotionHealRx = new Regex(
            @"^Recupera \+(.+)% HP/s por (\S+)s \((.+) HP\)(?: e \+(.+)% MP/s por (\S+)s \((.+) Mana\))?\.$",
            RegexOptions.Compiled);

        private static readonly Regex PotionManaRx = new Regex(
            @"^(Elixir raríssimo\. )?Recupera \+(.+)% MP/s por (\S+)s \((.+) MP\)\.$",
            RegexOptions.Compiled);

        private static readonly Regex ArmorUniqueDescRx = new Regex(
            @"^\[Tier (\d+) · (.+) · (.+)\] Habilidade Única — (.+): (.+)$",
            RegexOptions.Compiled);

        private static readonly Regex SetPieceWrapperRx = new Regex(
            @"^\((\d+) peças\):\s*(.+)$",
            RegexOptions.Compiled);

        private static readonly Regex SuperiorFoodDrinkRx = new Regex(
            @"^\[Nível Superior — Grande Sucesso\] (.+) por (\d+) min · Cura (\d+) HP · \+(\d+) Fome / \+(\d+) Sede(?: · Escudo \(-(\d+)% sede · (\d+)h\))?\.$",
            RegexOptions.Compiled);

        private static readonly Regex OpalGemDescRx = new Regex(
            @"^Gema Opala T(\d+): harmonia cósmica engastável\. (.+) Crít, (.+) Res\. Elem\.$",
            RegexOptions.Compiled);

        private static readonly Regex PetExpandedDescRx = new Regex(
            @"^Companheiro cósmico que segue o herói 24h no mapa\.\s*Passiva\s+(?:\[([^\]]+)\]|([^:]+)):\s*(.+)$",
            RegexOptions.Compiled);

        private static readonly Regex PetPassiveLineRx = new Regex(
            @"^Passiva\s+(?:\[([^\]]+)\]|([^:]+))(?::\s*(.+))?$",
            RegexOptions.Compiled);

        private static readonly Regex PetUniquePassiveLineRx = new Regex(
            @"^([✦★]\s*)?Passiva Única:\s*(.+)$",
            RegexOptions.Compiled);

        private static readonly Regex PetColonPairRx = new Regex(
            @"^([^:]+):\s*(.+)$",
            RegexOptions.Compiled);

        private static readonly Dictionary<string, string> ItemFlavorExact =
            new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // Vael-Mora (fase 3)
            ["Despertado pelo Núcleo do Pêndulo: libera a Alternância Temporal (Passado ↔ Presente) no Salão Octogonal."] = "Awakened by the Pendulum Core: unlocks Temporal Shift (Past ↔ Present) in the Octagonal Hall.",
            ["Gravada no Anel Dimensional ao estabilizar o Núcleo do Pêndulo. Prova de boa-fé diante da Serpente de 3 Cabeças."] = "Recorded in the Dimensional Ring when the Pendulum Core was stabilized. Proof of good faith before the Three-Headed Serpent.",
            ["Primeira chave do Portão de Luz de Vael-Mora."] = "First key to Vael-Mora's Gate of Light.",
            ["Segunda chave do Portão de Luz de Vael-Mora."] = "Second key to Vael-Mora's Gate of Light.",
            ["Terceira chave do Portão de Luz de Vael-Mora."] = "Third key to Vael-Mora's Gate of Light.",
            ["Drop do Gigante Árvore vencido em combate: bônus direto de ataque/quebra de postura para forjar/equipar."] = "Dropped by the Tree Giant when defeated in combat: a direct attack/posture-break bonus to forge or equip.",
            ["Drop da Serpente de 3 Cabeças vencida em combate: bônus de dano crítico contra alvos em Stagger."] = "Dropped by the Three-Headed Serpent when defeated in combat: bonus critical damage against Staggered targets.",
            ["Drop do Slime Cósmico vencido em combate: infusão de dano corrosivo na arma."] = "Dropped by the Cosmic Slime when defeated in combat: infuses the weapon with corrosive damage.",
            ["Colar raro do bolsão secreto do Labirinto do Abismo. Equipado: +15% de velocidade de nado e −10% na recarga do Anel Dimensional."] = "Rare necklace from the Abyss Labyrinth's secret pocket. Equipped: +15% swim speed and −10% Dimensional Ring cooldown.",
            ["Nódulo coletável da Margem dos Destroços."] = "Collectible nodule from the Wreckage Shore.",
            // Tier ÚNICO DE CHEFE (BossUnique — Print 9)
            ["Exclusivo de Chefe · Nunca vendido em lojas"] = "Boss-exclusive drop · Never sold in shops",
            ["Relíquia exclusiva do Guardião Micélio Alfa: anel bioluminescente que fortalece vigor e resistências."] = "Exclusive relic of the Alpha Mycelium Warden: a bioluminescent ring that strengthens vitality and resistances.",
            ["Drop exclusivo de Chefe: +8% Resistência Elemental e +10% Resistência a Efeitos."] = "Boss-exclusive drop: +8% Elemental Resistance and +10% Effect Resistance.",
            ["Espada única forjada de uma das lâminas cravadas no Colosso Caranguejo Cósmico de Khar-Dûn."] = "Unique sword forged from one of the blades embedded in the Cosmic Sword-Crab Colossus of Khar-Dûn.",
            ["Drop exclusivo de Chefe: corte sísmico de alta penetração com vigor cristalino."] = "Boss-exclusive drop: high-penetration seismic slash with crystalline vigor.",
            ["Núcleo vulcânico pulsante arrancado do Colosso Caranguejo Cósmico das Espadas em Khar-Dûn."] = "Pulsing volcanic core torn from the Cosmic Sword-Crab Colossus in Khar-Dûn.",
            ["Relíquia temporal exclusiva de Vael, o Mestre do Tempo: condensa ecos do Passado e Presente."] = "Exclusive temporal relic of Vael, the Master of Time: condenses echoes of Past and Present.",
            ["Amuleto prismático exclusivo do Leviatã de Vidro de Vael-Mora que refrata feixes arcanos."] = "Exclusive prismatic amulet of Vael-Mora's Glass Leviathan that refracts arcane beams.",
            ["Drop exclusivo de Chefe: +10% Resistência Elemental e grande reserva de Mana."] = "Boss-exclusive drop: +10% Elemental Resistance and a large Mana reserve.",
            ["Escudo termoblindado exclusivo do General Blindado Kargos, forjado nas caldeiras de Ferrum-IX."] = "Exclusive heat-armored shield of Armored General Kargos, forged in the boilers of Ferrum-IX.",
            ["Drop exclusivo de Chefe: muralha térmica com +12% Resistência Elemental."] = "Boss-exclusive drop: thermal bulwark with +12% Elemental Resistance.",
            ["Diadema geométrico exclusivo da Sentinela Prismática de Nó-Zero, amplificando precisão arcana."] = "Exclusive geometric diadem of the Node-Zero Prismatic Sentinel, amplifying arcane precision.",
            ["Drop exclusivo de Chefe: +8% Crítico e +12% Resistência a Efeitos."] = "Boss-exclusive drop: +8% Critical and +12% Effect Resistance.",
            ["Anel mecânico-térmico exclusivo da Hidra Mecânica de ANU que acelera cadência e poder híbrido."] = "Exclusive thermal-clockwork ring of the Mechanical Hydra of ANU that accelerates attack cadence and hybrid power.",
            ["Drop exclusivo de Chefe: +12% Velocidade de Ataque e +15% Resistência Elemental."] = "Boss-exclusive drop: +12% Attack Speed and +15% Elemental Resistance.",
            ["Coroa estelar exclusiva da Esfinge de Vidro da Miragem, canalizando clarividência psíquica."] = "Exclusive stellar crown of the Mirage Glass Sphinx, channeling psychic clairvoyance.",
            ["Drop exclusivo de Chefe: +5 Velocidade e +12% Crítico arcano."] = "Boss-exclusive drop: +5 Speed and +12% arcane Critical.",
            ["Manoplas bioluminescentes exclusivas da Soberana de Vyr, imbuídas de vitalidade selvagem."] = "Exclusive bioluminescent gauntlets of the Vyr Sovereign, imbued with wild vitality.",
            ["Drop exclusivo de Chefe: +12% Crítico e +18% Resistência a Efeitos."] = "Boss-exclusive drop: +12% Critical and +18% Effect Resistance.",
            ["Anel gravitacional exclusivo do Leviatã-Casco da Fenda, dobrando o ritmo de ataque."] = "Exclusive gravitational ring of the Rift Hull-Leviathan, bending attack cadence.",
            ["Drop exclusivo de Chefe: +18% Velocidade de Ataque e +14% Crítico."] = "Boss-exclusive drop: +18% Attack Speed and +14% Critical.",
            ["Escudo supremo exclusivo do Guardião Umbral do Santuário do Eclipse."] = "Exclusive supreme shield of the Umbral Warden of the Eclipse Sanctuary.",
            ["Drop exclusivo de Chefe: +24% Resistência Elemental e +28% Resistência a Efeitos."] = "Boss-exclusive drop: +24% Elemental Resistance and +28% Effect Resistance.",
            ["Relíquia suprema exclusiva de Malakor, o Soberano do Éter Partido no Coração de ANU."] = "Exclusive supreme relic of Malakor, the Sovereign of Shattered Aether in the Heart of ANU.",
            ["Drop exclusivo de Chefe Supremo: poder cósmico absoluto, +18% Crítico e +25% Resistência Elemental."] = "Supreme Boss-exclusive drop: absolute cosmic power, +18% Critical and +25% Elemental Resistance.",
            ["(2 peças): +12% Resistência Elemental e +10% Ganho de TP"] = "(2-piece): +12% Elemental Resistance & +10% TP Gain",
            ["(2 peças): +14% dano elemental e -10% custo de MP"] = "(2-piece): +14% elemental damage & -10% MP cost",
            ["(2 peças): +6% ATQ e +6% DEF em combate"] = "(2-piece): +6% ATK & +6% DEF in combat",
            ["(2 peças): +8% DEF e +40 HP Máximo"] = "(2-piece): +8% DEF & +40 Max HP",
            ["(2 peças): +8% MAG e +5% Crítico"] = "(2-piece): +8% MAG & +5% Critical",
            ["(2 peças): -10% dano físico recebido e firmeza contra empurrão"] = "(2-piece): -10% physical damage taken & knockback resistance",
            ["(4 peças): +12% Resistência Elemental e +10% Ganho de TP"] = "(4-piece): +12% Elemental Resistance & +10% TP Gain",
            ["(4 peças): +14% dano elemental e -10% custo de MP"] = "(4-piece): +14% elemental damage & -10% MP cost",
            ["(4 peças): +6% ATQ e +6% DEF em combate"] = "(4-piece): +6% ATK & +6% DEF in combat",
            ["(4 peças): +8% DEF e +40 HP Máximo"] = "(4-piece): +8% DEF & +40 Max HP",
            ["(4 peças): +8% MAG e +5% Crítico"] = "(4-piece): +8% MAG & +5% Critical",
            ["(4 peças): -10% dano físico recebido e firmeza contra empurrão"] = "(4-piece): -10% physical damage taken & knockback resistance",
            ["+0.8m de arremesso em Critical Knockback."] = "+0.8m of arremesso on Critical Knockback.",
            ["+1.2m de arremesso em Critical Knockback."] = "+1.2m of arremesso on Critical Knockback.",
            ["+10 DEF, +10 MAG + Espelho de Fase por 10 min."] = "+10 DEF, +10 MAG + Phase Mirror for 10 min.",
            ["+10% chance de Headshot em terreno alto."] = "+10% Headshot chance on high ground.",
            ["+10% ganho de TP e -8% custo de MovePoints."] = "+10% TP gain and -8% Move Point cost.",
            ["+10% ganho de TP por ataque."] = "+10% TP gain per attack.",
            ["+10% Resist. Elemental · +16% Debuff Resist"] = "+10% Resist. Elemental · +16% Debuff Resist",
            ["+10% resistência a Knockback."] = "+10% Knockback resistance.",
            ["+11 Destreza (DEX) · +13% Attack Speed"] = "+11 Dexterity (DEX) · +13% Attack Speed",
            ["+11 Força (STR) · +13% Attack Speed"] = "+11 Strength (STR) · +13% Attack Speed",
            ["+11 Inteligência (INT) · +13% Attack Speed"] = "+11 Intelligence (INT) · +13% Attack Speed",
            ["+11 Vitalidade (STA) · +13% Attack Speed"] = "+11 Vitality (STA) · +13% Attack Speed",
            ["+12% dano elemental (Fogo/Gelo/Veneno/Éter)."] = "+12% elemental damage (Fire/Ice/Poison/Aether).",
            ["+12% dano em ataques pelas costas/flanco."] = "+12% damage on back/flank attacks.",
            ["+12% dano em golpes laterais."] = "+12% damage on side attacks.",
            ["+12% dano em Skillchains e +10% DEF após usar skill."] = "+12% Skillchain damage and +10% DEF after using a skill.",
            ["+12% dano pelas costas e flancos."] = "+12% damage from behind and the flanks.",
            ["+12% eficácia de curas recebidas e lançadas."] = "+12% effectiveness of healing received and dealt.",
            ["+12% esquiva física."] = "+12% physical evasion.",
            ["+12% Resistência Elemental e +10% Ganho de TP"] = "+12% Elemental Resistance & +10% TP Gain",
            ["+14% dano elemental e -10% custo de MP"] = "+14% elemental damage & -10% MP cost",
            ["+15% ATK, +15% MAG e +12% DEF quando em terreno alto."] = "+15% ATK, +15% MAG and +12% DEF while on high ground.",
            ["+15% chance de bloqueio frontal."] = "+15% chance of frontal block.",
            ["+15% chance de Headshot em terreno alto."] = "+15% Headshot chance on high ground.",
            ["+15% Crítico, +25% Dano Crítico e +10% Precisão por 5 min."] = "+15% Critical, +25% Critical Damage and +10% Accuracy for 5 min.",
            ["+15% Haste e +10% dano de Skillchain."] = "+15% Haste and +10% Skillchain damage.",
            ["+15% resistência a dano físico frontal."] = "+15% resistance to frontal physical damage.",
            ["+16 DEF, -20% Dano Recebido + Campo Físico e Campo Arcano por 10 min."] = "+16 DEF, -20% Damage Taken + Physical Field and Arcane Field for 10 min.",
            ["+16% dano crítico e +8% chance de Headshot."] = "+16% critical damage and +8% Headshot chance.",
            ["+16% Resist. Elemental · +26% Debuff Resist"] = "+16% Resist. Elemental · +26% Debuff Resist",
            ["+17 Destreza (DEX) · +19% Attack Speed"] = "+17 Dexterity (DEX) · +19% Attack Speed",
            ["+17 Força (STR) · +19% Attack Speed"] = "+17 Strength (STR) · +19% Attack Speed",
            ["+17 Inteligência (INT) · +19% Attack Speed"] = "+17 Intelligence (INT) · +19% Attack Speed",
            ["+17 Vitalidade (STA) · +19% Attack Speed"] = "+17 Vitality (STA) · +19% Attack Speed",
            ["+18 ATQ, +22% ATQ físico e +5% Crítico por 10 min."] = "+18 ATK, +22% physical ATK and +5% Critical for 10 min.",
            ["+18 MAG, +24% MAG, +30 MP Máx + Super-Sintonia por 10 min."] = "+18 MAG, +24% MAG, +30 Max MP + Super-Attunement for 10 min.",
            ["+18% dano em magias elementais de Fogo, Gelo, Veneno e Éter."] = "+18% damage on Fire, Ice, Poison and Aether elemental spells.",
            ["+18% dano mágico e recupera 4% MP ao eliminar inimigo."] = "+18% magic damage and recovers 4% MP on defeating an enemy.",
            ["+20% dano em Magic Burst e ataques críticos na cabeça."] = "+20% Magic Burst damage and critical attacks to the head.",
            ["+20% dano em Skillchain Lv.2+ e ondas cortantes de luz."] = "+20% Skillchain Lv.2+ damage and cutting waves of light.",
            ["+20% em todas as resistências elementais e regenera 4% MP por turno."] = "+20% to all elemental resistances and regenerates 4% MP per turn.",
            ["+20% EXP e JP ganhos + 10% chance de repetir magia sem gastar MP."] = "+20% EXP and JP gained + 10% chance to repeat a spell without spending MP.",
            ["+20% todos os atributos efetivos por 3 turnos ao disparar Skillchain."] = "+20% to all effective attributes for 3 turns when triggering a Skillchain.",
            ["+22% dano de Fogo, Gelo, Veneno e Éter + -10% custo de MP."] = "+22% Fire, Ice, Poison and Aether damage + -10% MP cost.",
            ["+23% Resist. Elemental · +38% Debuff Resist"] = "+23% Resist. Elemental · +38% Debuff Resist",
            ["+24 Destreza (DEX) · +26% Attack Speed"] = "+24 Dexterity (DEX) · +26% Attack Speed",
            ["+24 Força (STR) · +26% Attack Speed"] = "+24 Strength (STR) · +26% Attack Speed",
            ["+24 Inteligência (INT) · +26% Attack Speed"] = "+24 Intelligence (INT) · +26% Attack Speed",
            ["+24 Vitalidade (STA) · +26% Attack Speed"] = "+24 Vitality (STA) · +26% Attack Speed",
            ["+24% dano físico contra alvos abaixo de 50% HP + 10% esquiva."] = "+24% physical damage against targets below 50% HP + 10% evasion.",
            ["+25% ATK/MAG/DEF/MDEF + 20% Haste permanente + imunidade a Slow/Stop."] = "+25% ATK/MAG/DEF/MDEF + 20% permanent Haste + immunity to Slow/Stop.",
            ["+25% dano quando ataca de altura superior (+1.5m)."] = "+25% damage when attacking from higher ground (+1.5m).",
            ["+25% regeneração de MovePoints na Arena 360°."] = "+25% Move Point regeneration on the Arena 360°.",
            ["+26% dano em Magic Burst e -15% tempo de Precast."] = "+26% Magic Burst damage and -15% precast time.",
            ["+3 Destreza (DEX) · +4% Attack Speed"] = "+3 Dexterity (DEX) · +4% Attack Speed",
            ["+3 Força (STR) · +4% Attack Speed"] = "+3 Strength (STR) · +4% Attack Speed",
            ["+3 Inteligência (INT) · +4% Attack Speed"] = "+3 Intelligence (INT) · +4% Attack Speed",
            ["+3 Vitalidade (STA) · +4% Attack Speed"] = "+3 Vitality (STA) · +4% Attack Speed",
            ["+32% Resist. Elemental · +52% Debuff Resist"] = "+32% Resist. Elemental · +52% Debuff Resist",
            ["+34 Destreza (DEX) · +35% Attack Speed"] = "+34 Dexterity (DEX) · +35% Attack Speed",
            ["+34 Força (STR) · +35% Attack Speed"] = "+34 Strength (STR) · +35% Attack Speed",
            ["+34 Inteligência (INT) · +35% Attack Speed"] = "+34 Intelligence (INT) · +35% Attack Speed",
            ["+34 Vitalidade (STA) · +35% Attack Speed"] = "+34 Vitality (STA) · +35% Attack Speed",
            ["+36% dano mágico total e ignora 30% da MDEF inimiga."] = "+36% total magic damage and ignores 30% of the enemy's MDEF.",
            ["+4 VEL, +18% de Aceleração, +1 Movimento + Aceleração por 5 min."] = "+4 SPD, +18% Haste, +1 Movement + Haste for 5 min.",
            ["+4% ATK e +4% DEF ao iniciar o combate."] = "+4% ATK and +4% DEF at the start of combat.",
            ["+40% Pó de Estrela e +35% SOB por 15 min."] = "+40% Star Dust and +35% SOB for 15 min.",
            ["+42% Resist. Elemental · +70% Debuff Resist"] = "+42% Resist. Elemental · +70% Debuff Resist",
            ["+45 HP Máx, cura 40 HP, +6 HP/seg + Nanoregeneração por 5 min."] = "+45 Max HP, heals 40 HP, +6 HP/sec + Nanoregeneration for 5 min.",
            ["+45% dano físico e crítico; todo crítico causa sangramento cósmico e +200 TP."] = "+45% physical and critical damage; every critical inflicts cosmic bleed and +200 TP.",
            ["+5% ganho de TP ao atacar ou defender."] = "+5% TP gain when attacking or defending.",
            ["+5% Resist. Elemental · +8% Debuff Resist"] = "+5% Resist. Elemental · +8% Debuff Resist",
            ["+50% dano mágico, -30% custo de MP e 20% chance de duplo cast grátis."] = "+50% magic damage, -30% MP cost and 20% chance of a free double cast.",
            ["+50% XP e +50% JP por 15 min."] = "+50% XP and +50% JP for 15 min.",
            ["+6 Destreza (DEX) · +8% Attack Speed"] = "+6 Dexterity (DEX) · +8% Attack Speed",
            ["+6 Força (STR) · +8% Attack Speed"] = "+6 Strength (STR) · +8% Attack Speed",
            ["+6 Inteligência (INT) · +8% Attack Speed"] = "+6 Intelligence (INT) · +8% Attack Speed",
            ["+6 Vitalidade (STA) · +8% Attack Speed"] = "+6 Vitality (STA) · +8% Attack Speed",
            ["+6% ATQ e +6% DEF em combate"] = "+6% ATK & +6% DEF in combat",
            ["+6% dano em ataques críticos e +3% velocidade."] = "+6% damage on critical attacks and +3% speed.",
            ["+6% dano mágico em todas as habilidades."] = "+6% magic damage on all skills.",
            ["+8 ATQ e +12% ATQ físico por 5 min."] = "+8 ATK and +12% physical ATK for 5 min.",
            ["+8 DEF, -12% Dano Recebido + Campo Físico por 5 min."] = "+8 DEF, -12% Damage Taken + Physical Field for 5 min.",
            ["+8 MAG, +12% MAG e +15 MP Máx por 5 min."] = "+8 MAG, +12% MAG and +15 Max MP for 5 min.",
            ["+8% ATK/MAG no primeiro turno de cada batalha."] = "+8% ATK/MAG on the first turn of each battle.",
            ["+8% dano elemental."] = "+8% elemental damage.",
            ["+8% DEF e +40 HP Máximo"] = "+8% DEF & +40 Max HP",
            ["+8% MAG e +5% Crítico"] = "+8% MAG & +5% Critical",
            ["-10% dano físico recebido e firmeza contra empurrão"] = "-10% physical damage taken & knockback resistance",
            ["-30% dano de queda de platô."] = "-30% plateau fall damage.",
            ["18% de chance de agir duas vezes seguidas sem resetar combo."] = "18% chance to act twice in a row without resetting the combo.",
            ["25% de chance de aplicar Queimadura (Burn)."] = "25% chance to apply Burn.",
            ["[Tier 1 · Normal] +3 Destreza (DEX) e +4% Attack Speed."] = "[Tier 1 · Normal] +3 Dexterity (DEX) and +4% Attack Speed.",
            ["[Tier 1 · Normal] +3 Força (STR) e +4% Attack Speed."] = "[Tier 1 · Normal] +3 Strength (STR) and +4% Attack Speed.",
            ["[Tier 1 · Normal] +3 Inteligência (INT) e +4% Attack Speed."] = "[Tier 1 · Normal] +3 Intelligence (INT) and +4% Attack Speed.",
            ["[Tier 1 · Normal] +3 Vitalidade (STA) e +4% Attack Speed."] = "[Tier 1 · Normal] +3 Vitality (STA) and +4% Attack Speed.",
            ["[Tier 1 · Normal] +5% Resistência Elemental (Fogo/Gelo/Veneno/Raio/Cósmico) e +8% Resistência a Debuffs."] = "[Tier 1 · Normal] +5% Elemental Resistance (Fire/Ice/Poison/Lightning/Cosmic) and +8% Debuff Resistance.",
            ["[Tier 2 · Raro] +10% Resistência Elemental (Fogo/Gelo/Veneno/Raio/Cósmico) e +16% Resistência a Debuffs."] = "[Tier 2 · Rare] +10% Elemental Resistance (Fire/Ice/Poison/Lightning/Cosmic) and +16% Debuff Resistance.",
            ["[Tier 2 · Raro] +6 Destreza (DEX) e +8% Attack Speed."] = "[Tier 2 · Rare] +6 Dexterity (DEX) and +8% Attack Speed.",
            ["[Tier 2 · Raro] +6 Força (STR) e +8% Attack Speed."] = "[Tier 2 · Rare] +6 Strength (STR) and +8% Attack Speed.",
            ["[Tier 2 · Raro] +6 Inteligência (INT) e +8% Attack Speed."] = "[Tier 2 · Rare] +6 Intelligence (INT) and +8% Attack Speed.",
            ["[Tier 2 · Raro] +6 Vitalidade (STA) e +8% Attack Speed."] = "[Tier 2 · Rare] +6 Vitality (STA) and +8% Attack Speed.",
            ["[Tier 3 · Épico] +11 Destreza (DEX) e +13% Attack Speed."] = "[Tier 3 · Epic] +11 Dexterity (DEX) and +13% Attack Speed.",
            ["[Tier 3 · Épico] +11 Força (STR) e +13% Attack Speed."] = "[Tier 3 · Epic] +11 Strength (STR) and +13% Attack Speed.",
            ["[Tier 3 · Épico] +11 Inteligência (INT) e +13% Attack Speed."] = "[Tier 3 · Epic] +11 Intelligence (INT) and +13% Attack Speed.",
            ["[Tier 3 · Épico] +11 Vitalidade (STA) e +13% Attack Speed."] = "[Tier 3 · Epic] +11 Vitality (STA) and +13% Attack Speed.",
            ["[Tier 3 · Épico] +16% Resistência Elemental (Fogo/Gelo/Veneno/Raio/Cósmico) e +26% Resistência a Debuffs."] = "[Tier 3 · Epic] +16% Elemental Resistance (Fire/Ice/Poison/Lightning/Cosmic) and +26% Debuff Resistance.",
            ["[Tier 4 · Lendário] +17 Destreza (DEX) e +19% Attack Speed."] = "[Tier 4 · Legendary] +17 Dexterity (DEX) and +19% Attack Speed.",
            ["[Tier 4 · Lendário] +17 Força (STR) e +19% Attack Speed."] = "[Tier 4 · Legendary] +17 Strength (STR) and +19% Attack Speed.",
            ["[Tier 4 · Lendário] +17 Inteligência (INT) e +19% Attack Speed."] = "[Tier 4 · Legendary] +17 Intelligence (INT) and +19% Attack Speed.",
            ["[Tier 4 · Lendário] +17 Vitalidade (STA) e +19% Attack Speed."] = "[Tier 4 · Legendary] +17 Vitality (STA) and +19% Attack Speed.",
            ["[Tier 4 · Lendário] +23% Resistência Elemental (Fogo/Gelo/Veneno/Raio/Cósmico) e +38% Resistência a Debuffs."] = "[Tier 4 · Legendary] +23% Elemental Resistance (Fire/Ice/Poison/Lightning/Cosmic) and +38% Debuff Resistance.",
            ["[Tier 5 · Ultra Lendário] +24 Destreza (DEX) e +26% Attack Speed."] = "[Tier 5 · Ultra Legendary] +24 Dexterity (DEX) and +26% Attack Speed.",
            ["[Tier 5 · Ultra Lendário] +24 Força (STR) e +26% Attack Speed."] = "[Tier 5 · Ultra Legendary] +24 Strength (STR) and +26% Attack Speed.",
            ["[Tier 5 · Ultra Lendário] +24 Inteligência (INT) e +26% Attack Speed."] = "[Tier 5 · Ultra Legendary] +24 Intelligence (INT) and +26% Attack Speed.",
            ["[Tier 5 · Ultra Lendário] +24 Vitalidade (STA) e +26% Attack Speed."] = "[Tier 5 · Ultra Legendary] +24 Vitality (STA) and +26% Attack Speed.",
            ["[Tier 5 · Ultra Lendário] +32% Resistência Elemental (Fogo/Gelo/Veneno/Raio/Cósmico) e +52% Resistência a Debuffs."] = "[Tier 5 · Ultra Legendary] +32% Elemental Resistance (Fire/Ice/Poison/Lightning/Cosmic) and +52% Debuff Resistance.",
            ["[Tier 6 · Único] +34 Destreza (DEX) e +35% Attack Speed."] = "[Tier 6 · Unique] +34 Dexterity (DEX) and +35% Attack Speed.",
            ["[Tier 6 · Único] +34 Força (STR) e +35% Attack Speed."] = "[Tier 6 · Unique] +34 Strength (STR) and +35% Attack Speed.",
            ["[Tier 6 · Único] +34 Inteligência (INT) e +35% Attack Speed."] = "[Tier 6 · Unique] +34 Intelligence (INT) and +35% Attack Speed.",
            ["[Tier 6 · Único] +34 Vitalidade (STA) e +35% Attack Speed."] = "[Tier 6 · Unique] +34 Vitality (STA) and +35% Attack Speed.",
            ["[Tier 6 · Único] +42% Resistência Elemental (Fogo/Gelo/Veneno/Raio/Cósmico) e +70% Resistência a Debuffs."] = "[Tier 6 · Unique] +42% Elemental Resistance (Fire/Ice/Poison/Lightning/Cosmic) and +70% Debuff Resistance.",
            ["Absorve 15% do dano mágico em MP."] = "Absorbs 15% of magic damage as MP.",
            ["Absorve 20% do dano fatal convertendo em escudo + imune a Petrify/Doom."] = "Absorbs 20% of fatal damage, converting it into a shield + immune to Petrify/Doom.",
            ["Absorve choques pesados sem perder postura."] = "Absorbs heavy shocks without losing stance.",
            ["Acelera a barra CT em +45% (não recupera MP)."] = "Accelerates the CT bar by +45% (does not restore MP).",
            ["Acelerador magnético de 2 mãos com alcance extremo."] = "2-handed magnetic accelerator with extreme range.",
            ["Adaptação Quântica III"] = "Quantum Adaptation III",
            ["Adaptação Quântica III: Ao receber dano elemental, ganha +15% resistência àquele elemento por 2 turnos."] = "Quantum Adaptation III: When taking elemental damage, gains +15% resistance to that element for 2 turns.",
            ["Adereço sagrado cyberpunk que amplia Poder Mágico, Sabedoria e Crítico."] = "Sacred cyberpunk adornment that increases Magic Power, Wisdom and Critical.",
            ["Aliados a até 4m recebem +12% DEF/MDEF e regeneram 2% HP/turno."] = "Allies within 4m receive +12% DEF/MDEF and regenerate 2% HP/turn.",
            ["Alinha Fé e Bravura do portador em batalha."] = "Aligns the bearer's Faith and Bravery in battle.",
            ["Alinhamento Estelar IV"] = "Stellar Alignment IV",
            ["Alinhamento Estelar IV: +15% ATK, +15% MAG e +12% DEF quando em terreno alto."] = "Stellar Alignment IV: +15% ATK, +15% MAG and +12% DEF while on high ground.",
            ["Amplifica o fluxo arcano e resistência elemental."] = "Amplifies arcane flow and elemental resistance.",
            ["Amplifica Skillchains e Magic Bursts em +35% e regenera 5% HP/MP/turno."] = "Amplifies Skillchains and Magic Bursts by +35% and regenerates 5% HP/MP/turn.",
            ["Amplificam golpes críticos e empurrão cinético."] = "Amplify critical hits and kinetic knockback.",
            ["Amuleto de cristal nativo que eleva Inteligência e Mana máxima."] = "Native crystal amulet that raises Intelligence and maximum Mana.",
            ["Amuleto simples de proteção mágica."] = "Simple amulet of magical protection.",
            ["Anel energético que aumenta velocidade, ataque e chance crítica."] = "Energy ring that increases speed, attack and critical chance.",
            ["Anel Único supremo de ANU; ressona em Anel 1 ou Anel 2."] = "Supreme Unique ring of ANU; resonates in Ring 1 or Ring 2.",
            ["Antebraço com computador de punho e bobinas estabilizadoras."] = "Forearm bracer with a wrist computer and stabilizer coils.",
            ["Anulam o arrasto em rampas e terrenos alagados."] = "Negate drag on ramps and flooded ground.",
            ["Anéis orbitais que antecipam golpes inimigos."] = "Orbital rings that anticipate enemy strikes.",
            ["Ao receber dano elemental, ganha +15% resistência àquele elemento por 2 turnos."] = "When taking elemental damage, gains +15% resistance to that element for 2 turns.",
            ["Arco de 2 mãos preciso para alvos distantes."] = "Precise 2-handed bow for distant targets.",
            ["Arco de longo alcance com flechas energizadas."] = "Long-range bow with energized arrows.",
            ["Arco Ultra Lendário que dispara constelações perfurantes."] = "Ultra Legendary bow that looses piercing constellations.",
            ["Arma de 2 mãos de alto impacto físico."] = "2-handed weapon of high physical impact.",
            ["Arma de arremesso Ultra Lendária gravada com runas ciano que retorna à mão."] = "Ultra Legendary throwing weapon engraved with cyan runes that returns to the hand.",
            ["Arma lateral de 1 mão com disparos energéticos."] = "1-handed sidearm with energy shots.",
            ["Arma oculta de punho: bônus letal em flanco, costas e crítico."] = "Hidden fist weapon: lethal bonus on flanks, from behind, and on criticals.",
            ["Arma orbital rápida para Caças/Naves: +14 ATQ e +2 Velocidade."] = "Fast orbital weapon for Fighters/Ships: +14 ATK and +2 Speed.",
            ["Arma Única de Angelica Solis (Paladina Solar): escala com o nível do portador e desperta 0→5 gemas."] = "Unique weapon of Angelica Solis (Solar Paladin): scales with the bearer's level and awakens 0→5 gems.",
            ["Arma Única de 2 Mãos de Aurelia / Angelica Solis (Paladina Solar): lança alada sagrada de éter solar que escala com o nível do portador e desperta 0→5 gemas."] = "Unique 2-Handed weapon of Aurelia / Angelica Solis (Solar Paladin): sacred winged solar-aether lance that scales with the bearer's level and awakens 0→5 gems.",
            ["Arma Única de Dante Ferros (Engenheiro Balístico): escala com o nível do portador e desperta 0→5 gemas."] = "Unique weapon of Dante Ferros (Ballistic Engineer): scales with the bearer's level and awakens 0→5 gems.",
            ["Arma Única de Darian Locke (Corsário Estelar): escala com o nível do portador e desperta 0→5 gemas."] = "Unique weapon of Darian Locke (Stellar Corsair): scales with the bearer's level and awakens 0→5 gems.",
            ["Arma Única de Kieran Ashvale (Mercenário Dimensional): escala com o nível do portador e desperta 0→5 gemas."] = "Unique weapon of Kieran Ashvale (Dimensional Mercenary): scales with the bearer's level and awakens 0→5 gems.",
            ["Arma Única de Lucien Vey (Inquisidor Psiônico): escala com o nível do portador e desperta 0→5 gemas."] = "Unique weapon of Lucien Vey (Psionic Inquisitor): scales with the bearer's level and awakens 0→5 gems.",
            ["Arma Única de Nyra Astria (Híbrida Dracônica): escala com o nível do portador e desperta 0→5 gemas."] = "Unique weapon of Nyra Astria (Draconic Hybrid): scales with the bearer's level and awakens 0→5 gems.",
            ["Arma Única de Rhea Voss (Quebradora de Sistemas): escala com o nível do portador e desperta 0→5 gemas."] = "Unique weapon of Rhea Voss (System Breaker): scales with the bearer's level and awakens 0→5 gems.",
            ["Arma Única de Selene & Noxian Vaelor (Gêmeos da Anomalia): escala com o nível do portador e desperta 0→5 gemas."] = "Unique weapon of Selene & Noxian Vaelor (Twins of the Anomaly): scales with the bearer's level and awakens 0→5 gems.",
            ["Arma Única de Valerius Korr (Grão-Arquiteto): escala com o nível do portador e desperta 0→5 gemas."] = "Unique weapon of Valerius Korr (Grand Architect): scales with the bearer's level and awakens 0→5 gems.",
            ["Armadura inteligente que recalibra densidade no impacto."] = "Smart armor that recalibrates density on impact.",
            ["Armadura leve padrão de exploração cósmica."] = "Standard light armor for cosmic exploration.",
            ["Armadura peitoral recuperada da Nave-Mãe."] = "Chest armor recovered from the Mothership.",
            ["Armadura Única da linhagem real de ANU; harmoniza matéria e consciência."] = "Unique armor of ANU's royal lineage; harmonizes matter and consciousness.",
            ["Arraste para girar o personagem 3D"] = "Drag to rotate the 3D character",
            ["Ataque duplo rápido; +20% esquiva e gera rajada flamejante em cone."] = "Fast double attack; +20% evasion and unleashes a flaming cone burst.",
            ["Ataques ignoram 30% DEF + +32% dano crítico (+1.2m Knockback)."] = "Attacks ignore 30% DEF + +32% critical damage (+1.2m Knockback).",
            ["Atravessa até 3 inimigos em linha e retorna causando 60% de dano extra na volta."] = "Pierces up to 3 enemies in a line and returns, dealing 60% extra damage on the way back.",
            ["Aumenta velocidade de ataque e evasão: +5 Velocidade e +8% Precisão."] = "Increases attack speed and evasion: +5 Speed and +8% Accuracy.",
            ["Aura Protetora IV"] = "Guardian Aura IV",
            ["Aura Protetora IV: Aliados a até 4m recebem +12% DEF/MDEF e regeneram 2% HP/turno."] = "Guardian Aura IV: Allies within 4m receive +12% DEF/MDEF and regenerate 2% HP/turn.",
            ["Auto-Reraise 1x por batalha (ressuscita com 40% HP)."] = "Auto-Reraise once per battle (revives with 40% HP).",
            ["Bastião Imortal IV"] = "Immortal Bastion IV",
            ["Bastião Imortal IV: Reduz todo dano recebido em 14% e imunidade a Critical Knockback."] = "Immortal Bastion IV: Reduces all damage taken by 14% and grants immunity to Critical Knockback.",
            ["Blindagem orbital pesada: +110 HP Máx e +10 DEF."] = "Heavy orbital plating: +110 Max HP and +10 DEF.",
            ["Bloqueia 30% de dano frontal + cura 5% HP ao bloquear golpe crítico."] = "Blocks 30% of frontal damage + heals 5% HP when blocking a critical hit.",
            ["Bombardeio de alto impacto para Tanques: +24 ATQ e +5% Crítico."] = "High-impact bombardment for Tanks: +24 ATK and +5% Critical.",
            ["Botas leves de explorador que aumentam agilidade e defesa."] = "Light explorer boots that increase agility and defense.",
            ["Botas magnetizadas para terrenos planetários."] = "Magnetized boots for planetary terrain.",
            ["Botas Únicas de antigravidade absoluta; imunes a Slow e Immobilize."] = "Unique absolute-antigravity boots; immune to Slow and Immobilize.",
            ["Bônus de Agilidade (+3 Velocidade / CT mais rápido) por 10 min."] = "Agility bonus (+3 Speed / faster CT) for 10 min.",
            ["Bônus de Força (+8 ATQ) por 10 min."] = "Strength bonus (+8 ATK) for 10 min.",
            ["Bônus de Inteligência / Poder Mágico (+10 MAG) por 10 min."] = "Intelligence / Magic Power bonus (+10 MAG) for 10 min.",
            ["Bônus de Precisão (+12% Crítico e +8% Acerto) por 10 min."] = "Accuracy bonus (+12% Critical and +8% Accuracy) for 10 min.",
            ["Bônus de Resistência (+7 DEF) por 10 min."] = "Resistance bonus (+7 DEF) for 10 min.",
            ["Bônus de Sabedoria (+25 Mana Máxima) por 10 min (não regenera MP atual)."] = "Wisdom bonus (+25 Maximum Mana) for 10 min (does not restore current MP).",
            ["Bônus de Vitalidade (+45 HP Máx) por 10 min."] = "Vitality bonus (+45 Max HP) for 10 min.",
            ["Bônus Supremo multi-atributo + Aceleração + Nanoregeneração + 25% XP/JP/Cristal por 15 min!"] = "Supreme multi-attribute bonus + Haste + Nanoregeneration + 25% XP/JP/Crystal for 15 min!",
            ["Cada ataque libera onda sonora (+18% dano mágico bônus e +80 TP)."] = "Each attack releases a sonic wave (+18% bonus magic damage and +80 TP).",
            ["Cadência Versátil II"] = "Versatile Cadence II",
            ["Cadência Versátil II: +8% ATK/MAG no primeiro turno de cada batalha."] = "Versatile Cadence II: +8% ATK/MAG on the first turn of each battle.",
            ["Cajado canalizador com núcleo de cristal; amplia Poder Mágico e alcance."] = "Channeling staff with a crystal core; increases Magic Power and range.",
            ["Cajado de 2 mãos que amplifica feitiços de longo alcance."] = "2-handed staff that amplifies long-range spells.",
            ["Cajado Lendário de 2 mãos canalizador de magias elementais supremas."] = "Legendary 2-handed staff that channels supreme elemental magics.",
            ["Calças Únicas que amplificam base corporal e estabilidade dimensional."] = "Unique legguards that amplify bodily foundation and dimensional stability.",
            ["Canalizam energia do braço direto para a arma."] = "Channel arm energy straight into the weapon.",
            ["Capacete leve com leitura básica de terreno."] = "Light helmet with basic terrain readout.",
            ["Casco Inabalável I"] = "Unyielding Carapace I",
            ["Casco Inabalável I: Reduz dano físico sofrido em 5% quando HP > 60%."] = "Unyielding Carapace I: Reduces physical damage taken by 5% while HP > 60%.",
            ["Centelha Arcana I"] = "Arcane Spark I",
            ["Centelha Arcana I: +6% dano mágico em todas as habilidades."] = "Arcane Spark I: +6% magic damage on all skills.",
            ["Centralizar frente"] = "Center front view",
            ["Colar Único ancestral; irradia a harmonia de todas as 7 dimensões."] = "Ancestral Unique necklace; radiates the harmony of all 7 dimensions.",
            ["Companheiro guardião leal: anda atrás do herói 24h e concede bônus passivos de Ataque, Defesa, HP e Crítico."] = "Loyal guardian companion: follows the hero at all times and grants passive bonuses to Attack, Defense, HP and Critical.",
            ["Companheiro místico ágil: anda atrás do herói 24h e concede bônus passivos de Magia, Mana, Velocidade e Crítico."] = "Agile mystic companion: follows the hero at all times and grants passive bonuses to Magic, Mana, Speed and Critical.",
            ["Companheiro robótico blindado com farol noturno: concede bônus passivos de Defesa, HP, Acerto e Alcance."] = "Armored robotic companion with a night beacon: grants passive bonuses to Defense, HP, Accuracy and Range.",
            ["Compartimento tático inicial com espaço para 20 itens de cura."] = "Starter tactical pack with room for 20 healing items.",
            ["Concede Flutuação (Float) automática ao saltar de platôs."] = "Grants automatic Float when leaping from plateaus.",
            ["Concede Reflect mágico periódico e reduz em 40% dano em área recebido pelo grupo."] = "Grants periodic magic Reflect and reduces area damage taken by the party by 40%.",
            ["Contra-Pulso Cinético III"] = "Kinetic Counterpulse III",
            ["Contra-Pulso Cinético III: Devolve 10% do dano corpo-a-corpo sofrido ao atacante."] = "Kinetic Counterpulse III: Returns 10% of melee damage taken to the attacker.",
            ["Convergência dos 7 Cristais VI"] = "Convergence of the 7 Crystals VI",
            ["Convergência dos 7 Cristais VI: Amplifica Skillchains e Magic Bursts em +35% e regenera 5% HP/MP/turno."] = "Convergence of the 7 Crystals VI: Amplifies Skillchains and Magic Bursts by +35% and regenerates 5% HP/MP/turn.",
            ["Converte 25% da DEF em ATK/MAG bônus + cura 6% HP/turno ao grupo."] = "Converts 25% of DEF into bonus ATK/MAG + heals 6% HP/turn to the party.",
            ["Corte Relâmpago I"] = "Lightning Slash I",
            ["Corte Relâmpago I: +6% dano em ataques críticos e +3% velocidade."] = "Lightning Slash I: +6% damage on critical attacks and +3% speed.",
            ["Deixam rastro de fótons e ampliam o alcance de salto."] = "Leave a trail of photons and extend jump range.",
            ["Deslocamento quase instantâneo acima da velocidade da luz local."] = "Near-instant displacement above local light speed.",
            ["Devolve 10% do dano corpo-a-corpo sofrido ao atacante."] = "Returns 10% of melee damage taken to the attacker.",
            ["Dispara 2x por ação com chance aumentada de crítico."] = "Fires 2× per action with increased critical chance.",
            ["Disparam pares de fótons sincronizados em média distância."] = "Fire synchronized photon pairs at mid range.",
            ["Disparo de longo alcance guiado: +20 ATQ, +12% Precisão e +10% Crítico."] = "Guided long-range shot: +20 ATK, +12% Accuracy and +10% Critical.",
            ["Disparos ricocheteiam em até 2 alvos secundários causando 55% de dano."] = "Shots ricochet to up to 2 secondary targets, dealing 55% damage.",
            ["Dobra o tempo local acelerando cada turno (Anel 1 ou 2)."] = "Folds local time, hastening every turn (Ring 1 or 2).",
            ["Dobra Tática IV"] = "Tactical Fold IV",
            ["Dobra Tática IV: Reduz cooldown de skills em 1 turno e +15% ganho de TP."] = "Tactical Fold IV: Reduces skill cooldowns by 1 turn and +15% TP gain.",
            ["Drena 12% do dano causado como HP e +30% dano em alvos abaixo de 35% HP."] = "Drains 12% of damage dealt as HP and +30% damage to targets below of 35% HP.",
            ["Drone aéreo companheiro que paira atrás do herói 24h: concede bônus passivos de Ataque, Magia, Velocidade, Alcance e Acerto."] = "Companion aerial drone that hovers behind the hero at all times: grants passive bonuses to Attack, Magic, Speed, Range and Accuracy.",
            ["Eco Cronométrico V"] = "Chronometric Echo V",
            ["Eco Cronométrico V: 18% de chance de agir duas vezes seguidas sem resetar combo."] = "Chronometric Echo V: 18% chance to act twice in a row without resetting the combo.",
            ["Elixir raríssimo. Restaura 50 MP fora da Base Principal."] = "Exceedingly rare elixir. Restores 50 MP outside the Main Base.",
            ["Equilibra luz solar e gravidade do vazio (Anel 1 ou 2)."] = "Balances solar light and Void gravity (Ring 1 or 2).",
            ["Equilíbrio Tático I"] = "Tactical Balance I",
            ["Equilíbrio Tático I: +4% ATK e +4% DEF ao iniciar o combate."] = "Tactical Balance I: +4% ATK and +4% DEF at the start of combat.",
            ["Escala com o nível do portador (Lv.1→100) + Gemas progressivas (0→5) + +30% Silence/Petrify/Blind."] = "Scales with the bearer's level (Lv.1→100) + progressive Gems (0→5) + +30% Silence/Petrify/Blind.",
            ["Escala com o nível do portador (Lv.1→100) + Gemas progressivas (0→5) + Supernova Sagrada (+40% Luz)."] = "Scales with the bearer's level (Lv.1→100) + progressive Gems (0→5) + Sacred Supernova (+40% Light).",
            ["Lança de 2 Mãos · Escala com o nível do portador (Lv.1→100) + Gemas progressivas (0→5) + Supernova Sagrada (+40% Luz e alcance estendido)."] = "2-Handed Lance · Scales with the bearer's level (Lv.1→100) + progressive Gems (0→5) + Sacred Supernova (+40% Light & extended reach).",
            ["Escala Lv.1→100 + Gemas 0→5 + alterna Celeste/Abissal dobrando bônus de Magic Burst."] = "Scales Lv.1→100 + Gems 0→5 + swaps Celestial/Abyssal doubling Magic Burst bonuses.",
            ["Escala Lv.1→100 + Gemas 0→5 + Arte Suprema da Lâmina (+45% Skillchain Lv.3/4 e corte AoE)."] = "Scales Lv.1→100 + Gems 0→5 + Supreme Blade Art (+45% Skillchain Lv.3/4 and AoE slash).",
            ["Escala Lv.1→100 + Gemas 0→5 + Overdrive/Onicorte (+50% dano crítico e teleporte curto)."] = "Scales Lv.1→100 + Gems 0→5 + Overdrive/Oni-Slash (+50% critical damage and short teleport).",
            ["Escala Lv.1→100 + Gemas 0→5 + puxa inimigos e aplica Veneno/Fogo (+35% Sopro Cósmico)."] = "Scales Lv.1→100 + Gems 0→5 + pulls enemies and applies Poison/Fire (+35% Cosmic Breath).",
            ["Escala Lv.1→100 + Gemas 0→5 + quebra 40% DEF/Escudo + explosão ígnea e Wall Slam."] = "Scales Lv.1→100 + Gems 0→5 + breaks 40% DEF/Shield + fiery explosion and Wall Slam.",
            ["Escala Lv.1→100 + Gemas 0→5 + Rajada Orbital (4 golpes) e +25% drop/roubo de loot."] = "Scales Lv.1→100 + Gems 0→5 + Orbital Barrage (4 hits) and +25% loot drop/steal.",
            ["Escala Lv.1→100 + Gemas 0→5 + Tiro Cirúrgico (Immobilize/Disable + 2× Headshot)."] = "Scales Lv.1→100 + Gems 0→5 + Surgical Shot (Immobilize/Disable + 2× Headshot).",
            ["Escudo compacto de 1 mão para defesa básica."] = "Compact 1-handed shield for basic defense.",
            ["Escudo de mão secundária com placa de reentrada reforçada."] = "Off-hand shield with a reinforced reentry plate.",
            ["Escudo Gravitacional III"] = "Gravity Shield III",
            ["Escudo Gravitacional III: Gera barreira absorvendo 10% do HP Máximo no início da luta."] = "Gravity Shield III: Generates a barrier absorbing 10% of Max HP at the start of the fight.",
            ["Escudo Lendário de luz sólida que devolve faíscas solares ao atacante."] = "Legendary shield of solid light that returns solar sparks to the attacker.",
            ["Escudo Ultra Lendário esculpido em madrepérola estelar, ouro vivo e turquesa abissal."] = "Ultra Legendary shield carved from stellar nacre, living gold and abyssal turquoise.",
            ["Escudo Único impenetrável que cria cúpula de estase defensiva."] = "Impenetrable Unique shield that raises a defensive stasis dome.",
            ["Escudo-torre colossal de 2 mãos esculpido em pedra escura com rosto humano ancestral e runas azuis luminosas. Ocupa ambas as mãos para formar uma muralha viva."] = "Colossal 2-handed tower shield carved from dark stone with an ancestral human face and glowing blue runes. Occupies both hands to form a living bulwark.",
            ["Escudo de 2 Mãos: bloqueia 45% do dano frontal, imune a Knockback e cada bloqueio libera pulso rúnico azul em área."] = "2-Handed Shield: blocks 45% of frontal damage, immune to Knockback, and every block unleashes an area blue runic pulse.",
            ["Espada de plasma de alta precisão e corte rápido."] = "High-precision plasma sword with a swift edge.",
            ["Espada equilibrada da Nave-Mãe."] = "Balanced sword of the Mothership.",
            ["Espada Lendária de 2 mãos forjada em titânio pérola e ouro solar."] = "Legendary 2-handed sword forged from pearl titanium and solar gold.",
            ["Espada leve de 1 mão para combate próximo."] = "Light 1-handed sword for close combat.",
            ["Estabiliza precisão e fluxo de mana (Anel 1 ou 2)."] = "Stabilizes accuracy and mana flow (Ring 1 or 2).",
            ["Estabilizam a empunhadura de armas leves."] = "Stabilize the grip of light weapons.",
            ["Execução Dimensional IV"] = "Dimensional Execution IV",
            ["Execução Dimensional IV: +24% dano físico contra alvos abaixo de 50% HP + 10% esquiva."] = "Dimensional Execution IV: +24% physical damage against targets below 50% HP + 10% evasion.",
            ["Explosão de Magic Burst IV"] = "Magic Burst Explosion IV",
            ["Explosão de Magic Burst IV: +26% dano em Magic Burst e -15% tempo de Precast."] = "Magic Burst Explosion IV: +26% Magic Burst damage and -15% precast time.",
            ["Fabricado somente na Base Principal. Dá +12 ATQ, +12 MAG, +8 DEF, +3 VEL, +60 HP, +30 MP e +10% Crítico."] = "Crafted only at the Main Base. Grants +12 ATK, +12 MAG, +8 DEF, +3 SPD, +60 HP, +30 MP and +10% Critical.",
            ["Fabricado somente na Base Principal. Força (+15 ATQ), +10 DEF, +80 HP Máx e +3 VEL."] = "Crafted only at the Main Base. Strength (+15 ATK), +10 DEF, +80 Max HP and +3 SPD.",
            ["Fabricado somente na Base Principal. Inteligência (+18 MAG), +40 MP Máx, +6 DEF e +10% Crítico."] = "Crafted only at the Main Base. Intelligence (+18 MAG), +40 Max MP, +6 DEF and +10% Critical.",
            ["Fissão Primordial V"] = "Primordial Fission V",
            ["Fissão Primordial V: +36% dano mágico total e ignora 30% da MDEF inimiga."] = "Primordial Fission V: +36% total magic damage and ignores 30% of the enemy's MDEF.",
            ["Foco arcano de 1 mão que dispara raios à distância."] = "1-handed arcane focus that fires bolts at range.",
            ["Foice Ultra Lendária de 2 mãos com ampulheta de areia estelar que drena o tempo."] = "Ultra Legendary 2-handed scythe with a stellar-sand hourglass that drains time.",
            ["Foice Ultra Lendária forjada em matéria abissal negra e cristal violeta."] = "Ultra Legendary scythe forged from black abyssal matter and violet crystal.",
            ["Forjada nos reatores da Cidadela com fios de ouro solar."] = "Forged in the Citadel reactors with threads of solar gold.",
            ["Fortaleza Viva V"] = "Living Fortress V",
            ["Fortaleza Viva V: Regenera 5% HP por turno e reflete 20% do dano físico e mágico."] = "Living Fortress V: Regenerates 5% HP per turn and reflects 20% of physical and magic damage.",
            ["Frenesi Cirúrgico III"] = "Surgical Frenzy III",
            ["Frenesi Cirúrgico III: +16% dano crítico e +8% chance de Headshot."] = "Surgical Frenzy III: +16% critical damage and +8% Headshot chance.",
            ["Gema Ametista T1: engastável em slots de equipamento. +4% Res. Elemental, +5% Res. Debuff, +2 MAG, +2 MDEF."] = "Amethyst Gem T1: socketable in equipment slots. +4% Elem. Res., +5% Debuff Res., +2 MAG, +2 MDEF.",
            ["Gema Ametista T2: engastável em slots de equipamento. +7% Res. Elemental, +9% Res. Debuff, +4 MAG, +4 MDEF."] = "Amethyst Gem T2: socketable in equipment slots. +7% Elem. Res., +9% Debuff Res., +4 MAG, +4 MDEF.",
            ["Gema Ametista T3: engastável em slots de equipamento. +11% Res. Elemental, +14% Res. Debuff, +7 MAG, +7 MDEF."] = "Amethyst Gem T3: socketable in equipment slots. +11% Elem. Res., +14% Debuff Res., +7 MAG, +7 MDEF.",
            ["Gema Ametista T4: engastável em slots de equipamento. +16% Res. Elemental, +20% Res. Debuff, +11 MAG, +11 MDEF."] = "Amethyst Gem T4: socketable in equipment slots. +16% Elem. Res., +20% Debuff Res., +11 MAG, +11 MDEF.",
            ["Gema Ametista T5: engastável em slots de equipamento. +22% Res. Elemental, +28% Res. Debuff, +17 MAG, +17 MDEF."] = "Amethyst Gem T5: socketable in equipment slots. +22% Elem. Res., +28% Debuff Res., +17 MAG, +17 MDEF.",
            ["Gema Ametista T6: engastável em slots de equipamento. +30% Res. Elemental, +38% Res. Debuff, +26 MAG, +25 MDEF."] = "Amethyst Gem T6: socketable in equipment slots. +30% Elem. Res., +38% Debuff Res., +26 MAG, +25 MDEF.",
            ["Gema Diamante T1: engastável em slots de equipamento. +4 DEF, +4 MDEF, +25 HP, +2 STA."] = "Diamond Gem T1: socketable in equipment slots. +4 DEF, +4 MDEF, +25 HP, +2 STA.",
            ["Gema Diamante T2: engastável em slots de equipamento. +8 DEF, +8 MDEF, +55 HP, +4 STA."] = "Diamond Gem T2: socketable in equipment slots. +8 DEF, +8 MDEF, +55 HP, +4 STA.",
            ["Gema Diamante T3: engastável em slots de equipamento. +14 DEF, +14 MDEF, +100 HP, +7 STA."] = "Diamond Gem T3: socketable in equipment slots. +14 DEF, +14 MDEF, +100 HP, +7 STA.",
            ["Gema Diamante T4: engastável em slots de equipamento. +22 DEF, +22 MDEF, +170 HP, +11 STA."] = "Diamond Gem T4: socketable in equipment slots. +22 DEF, +22 MDEF, +170 HP, +11 STA.",
            ["Gema Diamante T5: engastável em slots de equipamento. +34 DEF, +34 MDEF, +270 HP, +16 STA."] = "Diamond Gem T5: socketable in equipment slots. +34 DEF, +34 MDEF, +270 HP, +16 STA.",
            ["Gema Diamante T6: engastável em slots de equipamento. +50 DEF, +50 MDEF, +420 HP, +24 STA."] = "Diamond Gem T6: socketable in equipment slots. +50 DEF, +50 MDEF, +420 HP, +24 STA.",
            ["Gema Esmeralda T1: engastável em slots de equipamento. +1 SPD, +2 DEX, +3% Vel. Ataque, +2% Precisão."] = "Emerald Gem T1: socketable in equipment slots. +1 SPD, +2 DEX, +3% Vel. Attack, +2% Accuracy.",
            ["Gema Esmeralda T2: engastável em slots de equipamento. +2 SPD, +4 DEX, +5% Vel. Ataque, +4% Precisão."] = "Emerald Gem T2: socketable in equipment slots. +2 SPD, +4 DEX, +5% Vel. Attack, +4% Accuracy.",
            ["Gema Esmeralda T3: engastável em slots de equipamento. +3 SPD, +7 DEX, +8% Vel. Ataque, +6% Precisão."] = "Emerald Gem T3: socketable in equipment slots. +3 SPD, +7 DEX, +8% Vel. Attack, +6% Accuracy.",
            ["Gema Esmeralda T4: engastável em slots de equipamento. +5 SPD, +11 DEX, +12% Vel. Ataque, +8% Precisão."] = "Emerald Gem T4: socketable in equipment slots. +5 SPD, +11 DEX, +12% Vel. Attack, +8% Accuracy.",
            ["Gema Esmeralda T5: engastável em slots de equipamento. +7 SPD, +16 DEX, +17% Vel. Ataque, +11% Precisão."] = "Emerald Gem T5: socketable in equipment slots. +7 SPD, +16 DEX, +17% Vel. Attack, +11% Accuracy.",
            ["Gema Esmeralda T6: engastável em slots de equipamento. +10 SPD, +24 DEX, +24% Vel. Ataque, +15% Precisão."] = "Emerald Gem T6: socketable in equipment slots. +10 SPD, +24 DEX, +24% Vel. Attack, +15% Accuracy.",
            ["Gema Opala T1: harmonia cósmica engastável. +2 ATK, +2 MAG, +2 DEF, +15 HP, +1% Crít, +2% Res. Elem."] = "Opal Gem T1: socketable cosmic harmony. +2 ATK, +2 MAG, +2 DEF, +15 HP, +1% Crit, +2% Res. Elem.",
            ["Gema Opala T2: harmonia cósmica engastável. +5 ATK, +5 MAG, +4 DEF, +30 HP, +2% Crít, +4% Res. Elem."] = "Opal Gem T2: socketable cosmic harmony. +5 ATK, +5 MAG, +4 DEF, +30 HP, +2% Crit, +4% Res. Elem.",
            ["Gema Opala T3: harmonia cósmica engastável. +8 ATK, +8 MAG, +7 DEF, +55 HP, +3% Crít, +5% Res. Elem."] = "Opal Gem T3: socketable cosmic harmony. +8 ATK, +8 MAG, +7 DEF, +55 HP, +3% Crit, +5% Res. Elem.",
            ["Gema Opala T4: harmonia cósmica engastável. +13 ATK, +13 MAG, +11 DEF, +94 HP, +4% Crít, +8% Res. Elem."] = "Opal Gem T4: socketable cosmic harmony. +13 ATK, +13 MAG, +11 DEF, +94 HP, +4% Crit, +8% Res. Elem.",
            ["Gema Opala T5: harmonia cósmica engastável. +20 ATK, +20 MAG, +17 DEF, +149 HP, +6% Crít, +11% Res. Elem."] = "Opal Gem T5: socketable cosmic harmony. +20 ATK, +20 MAG, +17 DEF, +149 HP, +6% Crit, +11% Res. Elem.",
            ["Gema Opala T6: harmonia cósmica engastável. +31 ATK, +31 MAG, +25 DEF, +231 HP, +8% Crít, +15% Res. Elem."] = "Opal Gem T6: socketable cosmic harmony. +31 ATK, +31 MAG, +25 DEF, +231 HP, +8% Crit, +15% Res. Elem.",
            ["Gema Rubi T1: engastável em slots de equipamento. +4 ATK, +2 STR, +2% Crítico."] = "Ruby Gem T1: socketable in equipment slots. +4 ATK, +2 STR, +2% Critical.",
            ["Gema Rubi T2: engastável em slots de equipamento. +8 ATK, +4 STR, +3% Crítico."] = "Ruby Gem T2: socketable in equipment slots. +8 ATK, +4 STR, +3% Critical.",
            ["Gema Rubi T3: engastável em slots de equipamento. +14 ATK, +7 STR, +5% Crítico."] = "Ruby Gem T3: socketable in equipment slots. +14 ATK, +7 STR, +5% Critical.",
            ["Gema Rubi T4: engastável em slots de equipamento. +22 ATK, +11 STR, +7% Crítico."] = "Ruby Gem T4: socketable in equipment slots. +22 ATK, +11 STR, +7% Critical.",
            ["Gema Rubi T5: engastável em slots de equipamento. +34 ATK, +16 STR, +10% Crítico."] = "Ruby Gem T5: socketable in equipment slots. +34 ATK, +16 STR, +10% Critical.",
            ["Gema Rubi T6: engastável em slots de equipamento. +52 ATK, +24 STR, +14% Crítico."] = "Ruby Gem T6: socketable in equipment slots. +52 ATK, +24 STR, +14% Critical.",
            ["Gema Safira T1: engastável em slots de equipamento. +4 MAG, +2 INT, +12 MP."] = "Sapphire Gem T1: socketable in equipment slots. +4 MAG, +2 INT, +12 MP.",
            ["Gema Safira T2: engastável em slots de equipamento. +8 MAG, +4 INT, +24 MP."] = "Sapphire Gem T2: socketable in equipment slots. +8 MAG, +4 INT, +24 MP.",
            ["Gema Safira T3: engastável em slots de equipamento. +14 MAG, +7 INT, +42 MP."] = "Sapphire Gem T3: socketable in equipment slots. +14 MAG, +7 INT, +42 MP.",
            ["Gema Safira T4: engastável em slots de equipamento. +22 MAG, +11 INT, +70 MP."] = "Sapphire Gem T4: socketable in equipment slots. +22 MAG, +11 INT, +70 MP.",
            ["Gema Safira T5: engastável em slots de equipamento. +34 MAG, +16 INT, +110 MP."] = "Sapphire Gem T5: socketable in equipment slots. +34 MAG, +16 INT, +110 MP.",
            ["Gema Safira T6: engastável em slots de equipamento. +52 MAG, +24 INT, +170 MP."] = "Sapphire Gem T6: socketable in equipment slots. +52 MAG, +24 INT, +170 MP.",
            ["Gera barreira absorvendo 10% do HP Máximo no início da luta."] = "Generates a barrier absorbing 10% of Max HP at the start of the fight.",
            ["Girar  ▸"] = "Rotate  ▸",
            ["Girar direita"] = "Rotate right",
            ["Girar esquerda"] = "Rotate left",
            ["Girar ▸"] = "Rotate ▸",
            ["Golpe da Singularidade VI"] = "Singularity Strike VI",
            ["Golpe da Singularidade VI: +45% dano físico e crítico; todo crítico causa sangramento cósmico e +200 TP."] = "Singularity Strike VI: +45% physical and critical damage; every critical inflicts cosmic bleed and +200 TP.",
            ["Golpes críticos ignoram 35% da DEF inimiga e concedem +150 TP."] = "Critical hits ignore 35% of the enemy's DEF and grant +150 TP.",
            ["Guarda uma fração do continuum espaço-tempo ao redor do pescoço."] = "Holds a fraction of the space-time continuum around the neck.",
            ["Gume ionizado capaz de fatiar ligas pesadas."] = "Ionized edge able to slice through heavy alloys.",
            ["Harmonia Absoluta VI"] = "Absolute Harmony VI",
            ["Harmonia Absoluta VI: +25% ATK/MAG/DEF/MDEF + 20% Haste permanente + imunidade a Slow/Stop."] = "Absolute Harmony VI: +25% ATK/MAG/DEF/MDEF + 20% permanent Haste + immunity to Slow/Stop.",
            ["Harmonia de Combate III"] = "Combat Harmony III",
            ["Harmonia de Combate III: +12% dano em Skillchains e +10% DEF após usar skill."] = "Combat Harmony III: +12% Skillchain damage and +10% DEF after using a skill.",
            ["Ignora penalidade de velocidade na água."] = "Ignores the speed penalty in water.",
            ["Imune a Blind e Confuse."] = "Immune to Blind and Confuse.",
            ["Imune a Doom (Sentença) e Petrify."] = "Immune to Doom (Sentence) and Petrify.",
            ["Imune a Wall Slam e Queda de Platô; +10% HP Máximo."] = "Immune to Wall Slam and Plateau Fall; +10% Max HP.",
            ["Imunidade Cósmica VI"] = "Cosmic Immunity VI",
            ["Imunidade Cósmica VI: Inicia batalha com Protect + Shell + Auto-Reraise + -25% dano sofrido."] = "Cosmic Immunity VI: Starts the battle with Protect + Shell + Auto-Reraise + -25% damage taken.",
            ["Imunidade total a Slow, Stop e Immobilize + Antigravidade permanente."] = "Full immunity to Slow, Stop and Immobilize + permanent antigravity.",
            ["Inicia batalha com Protect + Shell + Auto-Reraise + -25% dano sofrido."] = "Starts the battle with Protect + Shell + Auto-Reraise + -25% damage taken.",
            ["Inicia combate com Protect + Shell e reduz dano crítico recebido em 30%."] = "Starts combat with Protect + Shell and reduces critical damage taken by 30%.",
            ["Instinto Predador II"] = "Predator Instinct II",
            ["Instinto Predador II: +12% dano pelas costas e flancos."] = "Predator Instinct II: +12% damage from behind and the flanks.",
            ["Irradia calor estelar concentrado em cada corte."] = "Radiates concentrated stellar heat with every cut.",
            ["Lança Lendária de 2 mãos com alcance estendido corpo-a-corpo."] = "Legendary 2-handed lance with extended melee reach.",
            ["Leve"] = "Light",
            ["Liga de matéria escura estabilizada que dobra vetores de dano."] = "Stabilized dark-matter alloy that folds damage vectors.",
            ["Livro de Magia arcana que eleva muito a Inteligência (Poder Mágico) e MP."] = "Arcane spellbook that greatly raises Intelligence (Magic Power) and MP.",
            ["Luvas Únicas que fundem força física absoluta e maestria etérea."] = "Unique gloves that fuse absolute physical might and aetheric mastery.",
            ["Lâmina dupla energizada que esmaga escudos."] = "Energized double blade that shatters shields.",
            ["Lâmina longa de 2 mãos com grande alcance de corte."] = "Long 2-handed blade with a wide cutting reach.",
            ["Lâmina Real de ANU · +5% Crítico"] = "Royal Blade of ANU · +5% Critical",
            ["Lâmina soberana alada de ANU empunhada pelo protagonista desde a queda em Khar-Dûn. Canaliza os 7 Fragmentos dos Cristais do Destino."] = "Winged sovereign blade of ANU, wielded by the protagonist since the fall in Khar-Dûn. Channels the 7 Fragments of the Crystals of Destiny.",
            ["Lâmina Ultra Lendária com cordas de plasma harmônico que vibram no corte."] = "Ultra Legendary blade with harmonic plasma strings that vibrate on the cut.",
            ["Machado pesado de alto impacto físico e dano crítico brutal."] = "Heavy axe of high physical impact and brutal critical damage.",
            ["Malha hexagonal de ouro solar e titânio safira."] = "Hexagonal mesh of solar gold and sapphire titanium.",
            ["Manipulam matéria em nível subatômico a cada golpe."] = "Manipulate matter at the subatomic level with every strike.",
            ["Mantêm equilíbrio em terreno elevado e quedas."] = "Keep your balance on high ground and during falls.",
            ["Micro-estabilizadores aumentam agilidade na corrida."] = "Micro-stabilizers increase running agility.",
            ["Mochila de expedição orbital com capacidade máxima para 150 itens de cura."] = "Orbital expedition pack with maximum capacity for 150 healing items.",
            ["Mochila expandida com compartimento térmico para 50 itens de cura."] = "Expanded backpack with a thermal compartment for 50 healing items.",
            ["Muralha de Impacto II"] = "Impact Rampart II",
            ["Muralha de Impacto II: Reduz dano físico em 9% e resistência a Knockback +15%."] = "Impact Rampart II: Reduces physical damage by 9% and Knockback resistance +15%.",
            ["Médio"] = "Medium",
            ["Núcleo luminoso que protege contra morte instantânea."] = "Luminous core that protects against instant death.",
            ["Núcleo Regenerativo II"] = "Regenerative Core II",
            ["Núcleo Regenerativo II: Regenera +12 HP por turno e +8% resistência a veneno."] = "Regenerative Core II: Regenerates +12 HP per turn and +8% poison resistance.",
            ["Onisciência Arcana VI"] = "Arcane Omniscience VI",
            ["Onisciência Arcana VI: +50% dano mágico, -30% custo de MP e 20% chance de duplo cast grátis."] = "Arcane Omniscience VI: +50% magic damage, -30% MP cost and 20% chance of a free double cast.",
            ["Otimiza disparo autônomo: +10 ATQ, +12% Crítico e +10% Precisão."] = "Optimizes autonomous fire: +10 ATK, +12% Critical and +10% Accuracy.",
            ["Par de pistolas ágeis que aumentam muito a velocidade e crítico."] = "Pair of agile pistols that greatly increase speed and critical chance.",
            ["Par Ultra Lendário de leques negros cortantes com veios de ouro incandescente."] = "Ultra Legendary pair of cutting black fans with veins of incandescent gold.",
            ["Pequeno amplificador de energia vital (Anel 1 ou 2)."] = "Small vitality amplifier (Ring 1 or 2).",
            ["Pesado"] = "Heavy",
            ["Peso da mochila"] = "Bag weight",
            ["Placas anodizadas com malha dissipadora de plasma."] = "Anodized plates with a plasma-dissipating mesh.",
            ["Primeiro fragmento da Espada do Destino: obsidiana e ouro com relâmpagos prateados."] = "First fragment of the Sword of Destiny: obsidian and gold with silver lightning.",
            ["Projeta malha energética que amortece projéteis."] = "Projects an energy mesh that cushions projectiles.",
            ["Proteção articulada nos joelhos e coxas."] = "Articulated protection for the knees and thighs.",
            ["Proteção assimétrica de ombro combinando casco espacial e carapaça."] = "Asymmetric shoulder guard combining a space hull and a carapace.",
            ["Proteção de perna, canela e joelho que facilita escalada."] = "Leg, shin and knee protection that makes climbing easier.",
            ["Pulsa sincronizado ao batimento do portador (Anel 1 ou 2)."] = "Pulses in sync with the bearer's heartbeat (Ring 1 or 2).",
            ["Pulso Estabilizador I"] = "Stabilizer Pulse I",
            ["Pulso Estabilizador I: +5% ganho de TP ao atacar ou defender."] = "Stabilizer Pulse I: +5% TP gain when attacking or defending.",
            ["Purifica todos os efeitos negativos + Imunidade a Efeitos Negativos por 5 min."] = "Purifies all negative effects + Immunity to Negative Effects for 5 min.",
            ["Quarto fragmento da Espada do Destino: prisma de cristal suspenso em anéis de ouro, guardião da memória."] = "Fourth fragment of the Sword of Destiny: a crystal prism suspended in golden rings, keeper of memory.",
            ["Quinto fragmento da Espada do Destino: obelisco de ametista com constelações e 3º Olho."] = "Fifth fragment of the Sword of Destiny: an amethyst obelisk with constellations and the Third Eye.",
            ["Recupera +11% HP/s por 14s (154% HP)."] = "Restores +11% HP/s for 14s (154% HP).",
            ["Recupera +14.5% HP/s por 15s (217.5% HP)."] = "Restores +14.5% HP/s for 15s (217.5% HP).",
            ["Recupera +3.5% HP/s por 10s (35% HP)."] = "Restores +3.5% HP/s for 10s (35% HP).",
            ["Recupera +5% HP/s por 10s (50% HP)."] = "Restores +5% HP/s for 10s (50% HP).",
            ["Recupera +6.5% HP/s por 12s (78% HP)."] = "Restores +6.5% HP/s for 12s (78% HP).",
            ["Recupera +8.5% HP/s por 12s (102% HP)."] = "Restores +8.5% HP/s for 12s (102% HP).",
            ["Reduz cooldown de skills em 1 turno e +15% ganho de TP."] = "Reduces skill cooldowns by 1 turn and +15% TP gain.",
            ["Reduz custo de MP de todas as magias em 25% e concede Visão Verdadeira."] = "Reduces the MP cost of all spells by 25% and grants True Sight.",
            ["Reduz dano de Plasma em 8%."] = "Reduces Plasma damage by 8%.",
            ["Reduz dano físico em 9% e resistência a Knockback +15%."] = "Reduces physical damage by 9% and Knockback resistance +15%.",
            ["Reduz dano físico sofrido em 5% quando HP > 60%."] = "Reduces physical damage taken by 5% while HP > 60%.",
            ["Reduz DEF do alvo em 15% por 2 turnos."] = "Reduces DEF of the target by 15% for 2 turns.",
            ["Reduz tempo de Precast de magias em 15%."] = "Reduces spell precast time by 15%.",
            ["Reduz todo dano recebido em 14% e imunidade a Critical Knockback."] = "Reduces all damage taken by 14% and grants immunity to Critical Knockback.",
            ["Reflete 15% do dano corpo-a-corpo recebido."] = "Reflects 15% of melee damage taken.",
            ["Reforçam socos e velocidade de golpe."] = "Reinforce punches and strike speed.",
            ["Refrata interferências mentais e amplia precisão."] = "Refracts mental interference and heightens accuracy.",
            ["Refrata luz em golpes ultrarrápidos de 1 mão."] = "Refracts light into ultra-fast 1-handed strikes.",
            ["Regenera +12 HP por turno e +8% resistência a veneno."] = "Regenerates +12 HP per turn and +8% poison resistance.",
            ["Regenera +4 HP no fim de cada turno."] = "Regenerates +4 HP at the end of each turn.",
            ["Regenera 2% HP por turno em combate."] = "Regeneratestes 2% HP per turn in combat.",
            ["Regenera 5% HP por turno e reflete 20% do dano físico e mágico."] = "Regenerates 5% HP per turn and reflects 20% of physical and magic damage.",
            ["Reinicia todos os atributos salvos de um herói para o valor base (10), devolvendo 100% dos pontos investidos para redistribuir."] = "Resets all of a hero's saved attributes to the base value (10), refunding 100% of invested points to redistribute.",
            ["Relíquia cósmica de dano mágico colossal, alcance e crítico arcano."] = "Cosmic relic of colossal magic damage, range and arcane critical.",
            ["Relíquia soberana herdada do Grande Rei de ANU; armazena e sincroniza as 22 Classes Arcanas."] = "Sovereign relic inherited from the Great King of ANU; stores and synchronizes the 22 Arcane Classes.",
            ["Mapa estelar cifrado entregue por Kieran Ashvale na Fenda dos Destroços; revela a rota orbital para o Santuário do Eclipse Perpétuo."] = "Encrypted star map delivered by Kieran Ashvale in the Debris Rift; reveals the orbital route to the Sanctuary of Perpetual Eclipse.",
            ["Instrumento gravitacional de Darian Locke forjado no Mar de Névoa Ômega; abre a passagem pela tempestade iônica até o Coração de ANU."] = "Gravitational instrument of Darian Locke forged in the Omega Mist Sea; opens passage through the ionic storm to the Heart of ANU.",
            ["Relíquia Única da divindade de ANU com 10 penas de cristal ciano."] = "Unique relic of ANU's divinity with 10 cyan crystal feathers.",
            ["Reserva Vital I"] = "Vital Reserve I",
            ["Reserva Vital I: Regenera +4 HP no fim de cada turno."] = "Vital Reserve I: Regenerates +4 HP at the end of each turn.",
            ["Ressonância de Mana III"] = "Mana Resonance III",
            ["Ressonância de Mana III: +18% dano mágico e recupera 4% MP ao eliminar inimigo."] = "Mana Resonance III: +18% magic damage and recovers 4% MP on defeating an enemy.",
            ["Restaura 15 MP em combate ou exploração. Estoque raro nas cavernas de Khar-Dûn."] = "Restores 15 MP in combat or exploration. Rare stock in the caverns of Khar-Dûn.",
            ["Revestimento articulado para braço superior."] = "Articulated plating for the upper arm.",
            ["Revestimento energético avançado: +180 HP Máx e +16 DEF."] = "Advanced energy plating: +180 Max HP and +16 DEF.",
            ["Revive aliado caído (50% HP) ou aplica Backup Vital preventivo + 30 HP Máx."] = "Revives a fallen ally (50% HP) or applies preventive Vital Backup + 30 Max HP.",
            ["Rifle de precisão extrema a longa distância com alto crítico."] = "Extreme long-range precision rifle with high critical chance.",
            ["Rifle Lendário de longo alcance que dispara feixes energizados."] = "Legendary long-range rifle that fires energized beams.",
            ["Rouba 25% de CT do alvo a cada golpe e aplica Slow/Stop em críticos."] = "Steals 25% of the target's CT with each hit and applies Slow/Stop on criticals.",
            ["Ruptura de Realidade V"] = "Reality Rupture V",
            ["Ruptura de Realidade V: Ataques ignoram 30% DEF + +32% dano crítico (+1.2m Knockback)."] = "Reality Rupture V: Attacks ignore 30% DEF + +32% critical damage (+1.2m Knockback).",
            ["Segundo fragmento da Espada do Destino: núcleo solar rubi em astrolábio octogonal de ouro."] = "Second fragment of the Sword of Destiny: a ruby solar core in a golden octagonal astrolabe.",
            ["Sexto fragmento da Espada do Destino: bio-cristal esmeralda com a Árvore da Vida dourada."] = "Sixth fragment of the Sword of Destiny: an emerald bio-crystal with the golden Tree of Life.",
            ["Sincronia de Carga II"] = "Charge Sync II",
            ["Sincronia de Carga II: +10% ganho de TP e -8% custo de MovePoints."] = "Charge Sync II: +10% TP gain and -8% Move Point cost.",
            ["Sincroniza o terceiro olho com o fluxo de Éter."] = "Synchronizes the third eye with the flow of Aether.",
            ["Singularidade Defensiva V"] = "Defensive Singularity V",
            ["Singularidade Defensiva V: Absorve 20% do dano fatal convertendo em escudo + imune a Petrify/Doom."] = "Defensive Singularity V: Absorbs 20% of fatal damage, converting it into a shield + immune to Petrify/Doom.",
            ["Sobrecarga Elemental II"] = "Elemental Overload II",
            ["Sobrecarga Elemental II: +12% dano elemental (Fogo/Gelo/Veneno/Éter)."] = "Elemental Overload II: +12% elemental damage (Fire/Ice/Poison/Aether).",
            ["Superposição Tática V"] = "Tactical Superposition V",
            ["Superposição Tática V: +20% todos os atributos efetivos por 3 turnos ao disparar Skillchain."] = "Tactical Superposition V: +20% to all effective attributes for 3 turns when triggering a Skillchain.",
            ["Sétimo fragmento da Espada do Destino: crescentes gêmeos de Luz Solar e Vazio Violeta."] = "Seventh fragment of the Sword of Destiny: twin crescents of Solar Light and Violet Void.",
            ["Tecidas com fibras quânticas que amplificam mobilidade e vigor."] = "Woven with quantum fibers that amplify mobility and stamina.",
            ["Tecido balístico leve para expedições."] = "Light ballistic fabric for expeditions.",
            ["Terceiro fragmento da Espada do Destino: pilar cinético de cristal ciano sobre base dourada."] = "Third fragment of the Sword of Destiny: a cyan kinetic crystal pillar on a golden base.",
            ["Tomo orbital de 1 mão que projeta feitiços de longo alcance."] = "1-handed orbital tome that projects long-range spells.",
            ["Visor quântico que revela todas as fraquezas elementais."] = "Quantum visor that reveals every elemental weakness.",
            ["Égide Soberana VI"] = "Sovereign Aegis VI",
            ["Égide Soberana VI: Converte 25% da DEF em ATK/MAG bônus + cura 6% HP/turno ao grupo."] = "Sovereign Aegis VI: Converts 25% of DEF into bonus ATK/MAG + heals 6% HP/turn to the party.",
            ["Frente"] = "Front",
            ["◂  Girar"] = "◂  Rotate",
            ["◂ Girar"] = "◂ Rotate",
            // Arsenal Expandido 3D (39 descrições + efeitos especiais)
            ["Lâmina curta lascada em vidro vulcânico escuro, leve e ágil para golpes rápidos."] = "Short blade chipped from dark volcanic glass, light and agile for swift strikes.",
            ["Adaga curva de obsidiana com núcleo esmeralda tóxico que corrói defesas inimigas."] = "Curved obsidian dagger with a toxic emerald core that corrodes enemy defenses.",
            ["20% de chance de aplicar Veneno (Poison) ao acertar."] = "20% chance to inflict Poison on hit.",
            ["Ponta bruta de ametista encravada em rocha vulcânica e empunhadura âmbar."] = "Raw amethyst crystal point set in volcanic stone with an amber-wrapped hilt.",
            ["Cada acerto crítico restaura +6 MP ao portador."] = "Each critical hit restores +6 MP to the wielder.",
            ["Lâmina curva serrilhada esculpida em dente de leviatã oceânico com guarda azulada."] = "Serrated curved blade carved from oceanic leviathan fang with a cerulean guard.",
            ["Cortes serrilhados causam +12% dano em alvos sem escudo."] = "Serrated slashes deal +12% damage to unshielded targets.",
            ["Espada de rocha basáltica fraturada por veios incandescentes de lava viva."] = "Basalt stone sword fractured by incandescent veins of living lava.",
            ["22% de chance de aplicar Queimadura (Burn) de magma."] = "22% chance to inflict magma Burn.",
            ["Lâmina orgânica de coral vermelho-sangue sobre empunhadura de osso fossilizado."] = "Organic blood-red coral blade mounted on a fossilized bone hilt.",
            ["Drena 5% do dano físico causado como cura de HP."] = "Drains 5% of physical damage dealt as HP healing.",
            ["Espada Lendária forjada em vértebras fossilizadas e plasma violeta coroada por um crânio."] = "Legendary sword forged from fossilized vertebrae and violet plasma, crowned with a skull.",
            ["Golpes críticos reduzem a DEF do alvo em -15% por 6s."] = "Critical strikes reduce the target's DEF by -15% for 6s.",
            ["Clava orgânica de cogumelo lunar com esporos ciano brilhantes de impacto contundente."] = "Organic lunar mushroom club studded with glowing cyan spores for heavy impact.",
            ["Machadinha compacta fundida em liga cromada espelhada de alta densidade."] = "Compact hatchet cast from high-density mirrored chrome alloy.",
            ["Lâmina pesada incrustada com espiral de crustáceo pré-histórico de energia turquesa."] = "Heavy blade inlaid with a prehistoric ammonite spiral pulsing with turquoise energy.",
            ["Cetro contundente esculpido em busto de pedra antiga vertendo lágrimas de ouro puro."] = "Blunt relic scepter carved as an ancient stone bust weeping tears of pure gold.",
            ["+15% dano sagrado contra criaturas abissais e +10% SOB."] = "+15% holy damage against abyssal creatures and +10% SOB.",
            ["Maça cerimonial de obsidiana em forma de sino pesado que ressoa ondas de choque."] = "Ceremonial obsidian mace shaped like a heavy bell that rings with shockwaves.",
            ["18% de chance de aplicar Atordoamento breve (Stun) no impacto."] = "18% chance to inflict a brief Stun on impact.",
            ["Martelo pesado de 2 mãos com cabeça de bigorna e núcleo térmico laranja de oficina espacial."] = "Heavy 2-handed hammer with an anvil head and orange thermal foundry core.",
            ["Bloco maciço de titânio equipado com propulsor violeta traseiro para golpes esmagadores."] = "Massive titanium block fitted with a rear violet thruster for crushing blows.",
            ["Impactos pesados empurram inimigos comuns e quebram guarda."] = "Heavy impacts knock back standard foes and break guard.",
            ["Machado de 2 mãos com lâmina translúcida de gelo eterno forjada sobre rocha gélida."] = "2-handed greataxe with a translucent eternal ice blade forged onto froststone.",
            ["20% de chance de aplicar Lentidão Glacial (Slow) por 4s."] = "20% chance to inflict Glacial Slow for 4s.",
            ["Lâmina larga de 2 mãos em basalto negro rasgado por fissuras de fogo vulcânico intenso."] = "Broad 2-handed black basalt blade split by fissures of intense volcanic fire.",
            ["25% de chance de incendiar o alvo causando dano contínuo de fogo."] = "25% chance to ignite the target with continuous fire damage.",
            ["Machado biomecânico de 2 mãos com fio curvo guarnecido de presas afiadas em metal esverdeado."] = "Biomechanical 2-handed greataxe with a curved fang-lined edge in verdigris steel.",
            ["Acertos críticos causam Sangramento profundo por 5s."] = "Critical strikes inflict deep Bleeding for 5s.",
            ["Machado Lendário de lâminas duplas esculpidas em asas de mariposa negra com olhos solares."] = "Legendary double-bladed greataxe sculpted as obsidian moth wings with solar eyespots.",
            ["Golpes giratórios atingem inimigos adjacentes com +20% dano."] = "Sweeping blows strike adjacent enemies for +20% damage.",
            ["Martelo Lendário de 2 mãos forjado em crânio de tubarão-martelo com gemas safira laterais."] = "Legendary 2-handed maul forged from a hammerhead skull with twin sapphire eyes.",
            ["Esmaga armaduras ignorando 22% da DEF física do alvo."] = "Crushes armor, ignoring 22% of the target's physical DEF.",
            ["Maça Lendária de 2 mãos empilhando três cabeças alienígenas ancestrais com chifres de guerra."] = "Legendary 2-handed mace stacking three ancestral horned alien heads.",
            ["Cada 3º golpe libera pulso arcano-físico em área."] = "Every 3rd strike unleashes an area arcane-physical pulse.",
            ["Arma orgânica de 1 mão com câmara em espiral de concha que dispara jatos corrosivos."] = "Organic 1-handed sidearm with a spiral shell chamber firing corrosive bolts.",
            ["Blaster cefalópode violeta de 1 mão cujos tentáculos estabilizam disparos rápidos de plasma."] = "Violet cephalopod 1-handed blaster whose tentacles steady rapid plasma volleys.",
            ["15% de chance de cegar brevemente o alvo com névoa escura."] = "15% chance to briefly blind the target in dark ink mist.",
            ["Revólver biomecânico de cano duplo carmesim pulsando com núcleo cardíaco de alta cadência."] = "Twin-barrel crimson biomechanical revolver pulsing with a rapid-fire heart core.",
            ["Disparos críticos aceleram a recarga das habilidades em -1s."] = "Critical shots reduce skill cooldowns by -1s.",
            ["Tomo arcano de 1 mão envolto em ataduras milenares seladas com osso rúnico."] = "1-handed arcane tome bound in ancient wrappings sealed with a runic bone clasp.",
            ["Tomo hexagonal de ouro e âmbar coroado pela abelha-rainha que amplifica feitiços de suporte."] = "Hexagonal gold-and-amber tome crowned by a queen bee that amplifies support spells.",
            ["+15% potência em magias de cura e regeneração de MP."] = "+15% potency on healing spells and MP regeneration.",
            ["Tomo de pedra negra viva cujo olho violeta canaliza rajadas concentradas de magia sombria."] = "Living black-stone tome whose violet eye channels focused blasts of shadow magic.",
            ["Feitiços têm 20% de chance de aplicar Fraqueza Mágica (-15% MDEF)."] = "Spells have a 20% chance to inflict Magic Weakness (-15% MDEF).",
            ["Cetro arcano de 1 mão em madeira rúnica ciano segurando uma esfera pura de luz estelar."] = "1-handed arcane scepter in cyan runewood cradling a pure sphere of starlight.",
            ["Orbes de luz reduzem o custo de MP das magias em -10%."] = "Light orbs reduce spell MP cost by -10%.",
            ["Arco leve de 2 mãos amarrado em ossos antigos para caçadas de longa distância."] = "Light 2-handed bow bound from ancient bones for long-range hunting.",
            ["Arco esculpido em chifres de alce gigante com membranas translúcidas de éter esmeralda."] = "Bow carved from giant antlers with translucent emerald aether webbing.",
            ["+12% dano contra monstros bestiais e alados."] = "+12% damage against beast and winged monsters.",
            ["Arco quitinoso negro coroado por ferrão de escorpião com glândula de veneno violeta."] = "Black chitinous bow crowned by a scorpion stinger with a violet venom gland.",
            ["Flechas têm 25% de chance de aplicar Veneno Letal cumulativo."] = "Arrows have a 25% chance to apply stacking Lethal Poison.",
            ["Espingarda clássica de 2 mãos com três canos de latão dourado e coronha entalhada."] = "Classic 2-handed shotgun with triple gilded brass barrels and a carved stock.",
            ["Canhão acústico de 2 mãos em bronze com coronha de vértebras que dispara ondas sônicas ciano."] = "2-handed bronze acoustic cannon with a spine stock firing cyan sonic waves.",
            ["Disparos sônicos empurram levemente inimigos próximos."] = "Sonic blasts lightly knock back nearby enemies.",
            ["Rifle aerodinâmico de 2 mãos com asas de arraia metálica e canhão frontal de plasma ciano."] = "Sleek 2-handed rifle with metallic manta wings and a forward cyan plasma barrel.",
            ["Disparos perfuram 18% da DEF física a longa distância."] = "Shots pierce 18% of physical DEF at long range.",
            ["Cajado longo de 2 mãos em pedra vulcânica cuja garra aprisiona uma esfera de fogo destrutivo."] = "Long 2-handed volcanic stone staff whose claw clutches an orb of destructive fire.",
            ["+18% dano em magias de Fogo e explosões de área."] = "+18% damage on Fire spells and area blasts.",
            ["Escudo pesado improvisado de uma porta blindada de nave espacial com visor reforçado."] = "Heavy shield salvaged from an armored starship bulkhead hatch with a reinforced porthole.",
            ["Carapaça colossal coberta por musgo, pedras e uma nascente cristalina de vitalidade."] = "Colossal shell covered in moss, stones, and a crystalline spring of vitality.",
            ["Regenera +2% de HP máximo fora de combate e reduz dano físico."] = "Regenerates +2% max HP out of combat and reduces physical damage.",
            ["Escudo circular escamoso com um olho dourado vivo que vigia e desvia golpes inimigos."] = "Scaled round shield with a living golden eye that watches and deflects incoming strikes.",
            ["+12% chance de bloqueio mágico e reflete 10% do dano arcano."] = "+12% magic block chance and reflects 10% of arcane damage.",
            ["Escudo-torre Lendário entalhado em ouro e basalto egípcio que protege todo o corpo."] = "Legendary tower shield carved in royal gold and dark basalt protecting the entire stance.",
            ["Concede imunidade a empurrões e +15% resistência a maldições."] = "Grants knockback immunity and +15% curse resistance.",
            ["Escudo-torre Ultra Lendário forjado em crânio demoníaco com chifres e orbe solar ardente."] = "Ultra Legendary tower shield forged from a horned demonic skull with a blazing solar core.",
            ["Bloquear ataques dispara onda de fogo que reduz o ATK do atacante em -15%."] = "Blocking attacks unleashes a fiery wave reducing the attacker's ATK by -15%.",
            // Chrome, armas, escudos, armaduras de conjunto, naves, plantas, consumíveis, comidas e bebidas ausentes
            ["Armadura (Ombro)"] = "Armor (Shoulder)",
            ["+6% resistência a Knockback."] = "+6% Knockback resistance.",
            ["Arco recurvo em asas esculpidas de falcão de jade e osso com corda de energia turquesa."] = "Recurve bow shaped like carved jade-and-bone falcon wings with a turquoise energy bowstring.",
            ["Arma Única (Espada de Fogo/Lava) de Valerius Korr (Grão-Arquiteto): escala com o nível do portador e desperta 0→5 gemas."] = "Unique Weapon (Fire/Lava Sword) of Valerius Korr (Grand Architect): scales with the bearer's level and awakens 0→5 gems.",
            ["Espada de Lava · Escala Lv.1→100 + Gemas 0→5 + Arte Suprema da Lâmina (+45% Skillchain Lv.3/4 e corte AoE)."] = "Lava Sword · Scales Lv.1→100 + Gems 0→5 + Supreme Blade Art (+45% Skillchain Lv.3/4 and AoE slash).",
            ["Barbatana de leviatã em ferro meteorítico e magma com contrapeso de esmeralda bruta."] = "Leviathan fin forged from meteoric iron and magma with a raw emerald counterweight.",
            ["Blaster cerâmico em forma de crânio alienígena e náutilo com núcleo âmbar solar."] = "Ceramic blaster shaped like an alien skull and nautilus with a solar amber core.",
            ["Canhão-arraia bio-cerâmico alienígena de longo alcance com aletas de plasma ciano."] = "Long-range bio-ceramic alien manta cannon with cyan plasma fins.",
            ["Chifres de serafim em porcelana, ouro rosê e cristal de nebulosa com corda de plasma violeta."] = "Seraph horns crafted from porcelain, rose gold and nebula crystal with a violet plasma string.",
            ["Escudo compacto de 1 mão esculpido em carapaça de escaravelho estelar."] = "Compact 1-handed shield carved from a stellar scarab carapace.",
            ["Escudo-torre Único de asas celestiais que cria cúpula de estase defensiva."] = "Unique tower shield of celestial wings that creates a defensive stasis dome.",
            ["Espinha dorsal de coral espacial e ametista que refrata luz em golpes ultrarrápidos."] = "Space coral and amethyst spine that refracts light into ultra-fast strikes.",
            ["Garra biomecânica de 1 mão com veios de bioenergia turquesa para combate próximo."] = "1-handed biomechanical claw veined with turquoise bioenergy for close combat.",
            ["Geodo de safira em rocha lunar que projeta malha energética amortecedora."] = "Sapphire geode set in lunar rock that projects a cushioning energy mesh.",
            ["Lâminas gêmeas em S de ouro e cristal turquesa emergindo de um escaravelho celestial."] = "Twin S-curved blades of gold and turquoise crystal emerging from a celestial scarab.",
            ["Máscara-totem guardiã de obsidiana que absorve choques pesados sem perder postura."] = "Guardian obsidian totem mask that absorbs heavy shocks without losing stance.",
            ["Par de presas de serpente em obsidiana e mercúrio com prisma quântico sincronizado."] = "Twin serpent fangs of obsidian and mercury with a synchronized quantum prism.",
            ["Raiz petrificada de dragão cósmico com ouro vivo empunhando um obelisco de esmeralda-ciano."] = "Petrified cosmic dragon root inlaid with living gold, cradling a cyan-emerald obelisk.",
            ["Relicário hexagonal vivo do Olho Cósmico em obsidiana e ametista que projeta feitiços."] = "Living hexagonal Cosmic Eye reliquary of obsidian and amethyst that casts spells.",
            ["Relâmpago cristalizado em safira com guarda de asa de mariposa capaz de fatiar ligas pesadas."] = "Sapphire-crystallized lightning with a moth-wing guard able to slice through heavy alloys.",
            ["Relíquia floral cósmica em porcelana, ouro e safira que canaliza esferas arcanas à distância."] = "Cosmic floral relic of porcelain, gold and sapphire that channels arcane spheres from afar.",
            ["Égide Real de ANU · Defesa Frontal"] = "Royal Aegis of ANU · Frontal Defense",
            ["Égide espiral de nácar real de ANU empunhada pelo protagonista desde a queda em Khar-Dûn. Protege o portador em combate próximo."] = "Royal nacre spiral aegis of ANU wielded by the protagonist since the fall on Khar-Dûn. Protects its bearer in close combat.",
            // Peças de conjunto de armadura (T1-T2)
            ["Botas leves aerodinâmicas com aletas safira do Conjunto Falcão Quântico (T2 Leve)."] = "Aerodynamic light boots with sapphire fins from the Quantum Falcon Set (T2 Light).",
            ["Botas leves furtivas de fibra de carbono do Conjunto Espectro Fóton (T1 Leve)."] = "Stealthy light carbon-fiber boots from the Photon Specter Set (T1 Light).",
            ["Botas médias branco-prata com reforço cinético do Conjunto Vanguarda (T2 Médio)."] = "White-and-silver medium boots with kinetic reinforcement from the Vanguard Set (T2 Medium).",
            ["Botas médias de cerâmica branca e titânio do Conjunto Explorador Estelar (T1 Médio)."] = "White ceramic and titanium medium boots from the Stellar Explorer Set (T1 Medium).",
            ["Calças leves de carbono com lâminas safira do Conjunto Falcão Quântico (T2 Leve)."] = "Carbon light legguards with sapphire blades from the Quantum Falcon Set (T2 Light).",
            ["Calças leves furtivas de fibra de carbono do Conjunto Espectro Fóton (T1 Leve)."] = "Stealthy light carbon-fiber legguards from the Photon Specter Set (T1 Light).",
            ["Calças médias branco-prata com joelheiras chanfradas do Conjunto Vanguarda (T2 Médio)."] = "White-and-silver medium legguards with beveled knee plates from the Vanguard Set (T2 Medium).",
            ["Calças médias com placas brancas de cerâmica do Conjunto Explorador Estelar (T1 Médio)."] = "Medium legguards with white ceramic plates from the Stellar Explorer Set (T1 Medium).",
            ["Capacete médio branco-cerâmica com visor panorâmico do Conjunto Explorador Estelar (T1 Médio)."] = "White ceramic medium helmet with panoramic visor from the Stellar Explorer Set (T1 Medium).",
            ["Capuz furtivo de carbono com circuitos ciano do Conjunto Espectro Fóton (T1 Leve)."] = "Stealthy carbon hood with cyan circuitry from the Photon Specter Set (T1 Light).",
            ["Elmo aerodinâmico safira com aletas laterais do Conjunto Falcão Quântico (T2 Leve)."] = "Aerodynamic sapphire helm with side fins from the Quantum Falcon Set (T2 Light).",
            ["Elmo angular branco-prata com visor V ciano do Conjunto Vanguarda (T2 Médio)."] = "Angular white-and-silver helm with cyan V-visor from the Vanguard Set (T2 Medium).",
            ["Grevas pesadas de liga safira anodizada do Conjunto Colosso Safira (Tier 2 Pesado)."] = "Heavy greaves of anodized sapphire alloy from the Sapphire Colossus Set (Tier 2 Heavy).",
            ["Luvas leves furtivas com linhas de fóton ciano do Conjunto Espectro Fóton (T1 Leve)."] = "Stealthy light gloves with cyan photon lines from the Photon Specter Set (T1 Light).",
            ["Luvas leves safira com lâminas de precisão do Conjunto Falcão Quântico (T2 Leve)."] = "Light sapphire gloves with precision blades from the Quantum Falcon Set (T2 Light).",
            ["Luvas médias com placas brancas e punho titânio do Conjunto Explorador Estelar (T1 Médio)."] = "Medium gloves with white plates and titanium cuffs from the Stellar Explorer Set (T1 Medium).",
            ["Manoplas médias branco-prata articuladas do Conjunto Vanguarda (T2 Médio)."] = "Articulated white-and-silver medium gauntlets from the Vanguard Set (T2 Medium).",
            // Módulos de Nave & Projetos (Blueprints)
            ["Armamento laser rápido: +14 ATQ, +2 Velocidade e +15 Energia Máx."] = "Rapid laser armament: +14 ATK, +2 Speed and +15 Max Energy.",
            ["Artilharia híbrida de elite da Nave-Mãe: +36 ATQ, +14% Crítico e +35 Energia Máx."] = "Elite Mothership hybrid artillery: +36 ATK, +14% Critical and +35 Max Energy.",
            ["Auto-reparo de casco e recarga de força para ataques: +6 HP/s, +9 Energia/s e +30 Energia Máx."] = "Hull self-repair and attack power recharge: +6 HP/s, +9 Energy/s and +30 Max Energy.",
            ["Campo de força energético avançado: +180 HP Máx, +16 DEF e +130 Escudo."] = "Advanced energy force field: +180 Max HP, +16 DEF and +130 Shield.",
            ["Consciência estelar suprema: +20 HP/s, +26 Energia/s, +100 Energia Máx, +12 ATQ e +8 DEF."] = "Supreme stellar consciousness: +20 HP/s, +26 Energy/s, +100 Max Energy, +12 ATK and +8 DEF.",
            ["Dobra hiper-espacial de ponta: +10 Velocidade, +48 m/s Voo e aceleração estelar extrema."] = "Cutting-edge hyperspace warp: +10 Speed, +48 m/s Flight and extreme stellar acceleration.",
            ["Dobra tática com mira assistida: +10 ATQ, +12% Crítico, +10% Precisão e +30 m/s Voo."] = "Tactical warp with assisted targeting: +10 ATK, +12% Critical, +10% Accuracy and +30 m/s Flight.",
            ["Domo defletor prismático soberano: +240 HP Máx, +24 DEF e +210 Escudo."] = "Sovereign prismatic deflector dome: +240 Max HP, +24 DEF and +210 Shield.",
            ["Impulsiona velocidade de cruzeiro e dobra: +5 Velocidade, +22 m/s Voo e +8% Precisão."] = "Boosts cruising and warp speed: +5 Speed, +22 m/s Flight and +8% Accuracy.",
            ["Matriz bio-quântica contínua: +12 HP/s, +16 Energia/s, +60 Energia Máx e +6 ATQ."] = "Continuous bio-quantum matrix: +12 HP/s, +16 Energy/s, +60 Max Energy and +6 ATK.",
            ["Mísseis de alto impacto orbital: +24 ATQ, +5% Crítico e +20 Energia Máx."] = "High-impact orbital missiles: +24 ATK, +5% Critical and +20 Max Energy.",
            ["Salva guiada de longo alcance: +20 ATQ, +12% Precisão, +10% Crítico e +25 Energia Máx."] = "Guided long-range salvo: +20 ATK, +12% Accuracy, +10% Critical and +25 Max Energy.",
            ["Projeto holográfico raro. Decodifique na Forja Espacial do Hangar para liberar a fabricação do Escudo Defletor Aether Mk.II."] = "Holographic rare blueprint. Decode it at the Hangar Space Forge to unlock crafting the Aether Deflector Shield Mk.II.",
            ["Projeto holográfico raro. Decodifique na Forja Espacial do Hangar para liberar a fabricação do Lançador de Torpedos Pesados."] = "Holographic rare blueprint. Decode it at the Hangar Space Forge to unlock crafting the Heavy Torpedo Launcher.",
            ["Projeto holográfico épico. Decodifique na Forja Espacial do Hangar para liberar a fabricação da Bateria de Mísseis Railgun."] = "Holographic epic blueprint. Decode it at the Hangar Space Forge to unlock crafting the Railgun Missile Battery.",
            ["Projeto holográfico épico. Decodifique na Forja Espacial do Hangar para liberar a fabricação da IA Regenerativa Núcleo Aether Mk.II."] = "Holographic epic blueprint. Decode it at the Hangar Space Forge to unlock crafting the Aether Core Mk.II Regenerative AI.",
            ["Projeto holográfico épico. Decodifique na Forja Espacial do Hangar para liberar a fabricação do Motor & Navegação Marechal Mk.II."] = "Holographic epic blueprint. Decode it at the Hangar Space Forge to unlock crafting the Marshal Drive & Navigation Mk.II.",
            ["Projeto mestre lendário. Decodifique na Forja Espacial do Hangar para forjar a IA Regenerativa Singularidade de ANU."] = "Legendary master blueprint. Decode it at the Hangar Space Forge to forge the ANU Singularity Regenerative AI.",
            ["Projeto mestre lendário. Decodifique na Forja Espacial do Hangar para forjar o Campo de Força Prisma Aegis."] = "Legendary master blueprint. Decode it at the Hangar Space Forge to forge the Aegis Prism Force Field.",
            ["Projeto mestre lendário. Decodifique na Forja Espacial do Hangar para forjar o Canhão Laser & Míssil Supernova."] = "Legendary master blueprint. Decode it at the Hangar Space Forge to forge the Supernova Laser & Missile Cannon.",
            ["Projeto mestre lendário. Decodifique na Forja Espacial do Hangar para forjar o Motor de Dobra Táquion Soberano."] = "Legendary master blueprint. Decode it at the Hangar Space Forge to forge the Sovereign Tachyon Warp Drive.",
            // Poções, alimentos & bebidas
            ["Revive aliado caído (50% HP) ou aplica Backup Vital preventivo + 30 HP Máx por 10 min."] = "Revives a fallen ally (50% HP) or applies preventive Vital Backup + 30 Max HP for 10 min.",
            ["Provisão comum de expedição. Restaura +45 Fome e +8 HP."] = "Common expedition provision. Refills +45 Hunger and +8 HP.",
            ["Ração selada para longas marchas. Restaura +55 Fome e +12 HP."] = "Sealed ration for long marches. Refills +55 Hunger and +12 HP.",
            ["Lanche leve e suculento. Restaura +42 Fome, +28 Sede e +14 HP."] = "Light, juicy snack. Refills +42 Hunger, +28 Thirst and +14 HP.",
            ["Banquete cósmico completo: +12 ATQ, +12 MAG, +8 DEF, +3 VEL, +60 HP Máx, +30 MP Máx e +10% Crítico por 20 min. Restaura +100 Fome e +85 Sede."] = "Full cosmic feast: +12 ATK, +12 MAG, +8 DEF, +3 SPD, +60 Max HP, +30 Max MP and +10% Critical for 20 min. Refills +100 Hunger and +85 Thirst.",
            ["Bônus de Agilidade (+3 Velocidade / CT mais rápido) por 10 min. Restaura +58 Fome."] = "Agility bonus (+3 Speed / faster CT) for 10 min. Refills +58 Hunger.",
            ["Bônus de Força (+8 ATQ) por 10 min. Restaura +65 Fome e +10 Sede."] = "Strength bonus (+8 ATK) for 10 min. Refills +65 Hunger and +10 Thirst.",
            ["Bônus de Inteligência / Poder Mágico (+10 MAG) por 10 min. Restaura +48 Fome e +62 Sede."] = "Intelligence / Magic Power bonus (+10 MAG) for 10 min. Refills +48 Hunger and +62 Thirst.",
            ["Bônus de Precisão (+12% Crítico e +8% Acerto) por 10 min. Restaura +60 Fome e +15 Sede."] = "Accuracy bonus (+12% Critical and +8% Hit) for 10 min. Refills +60 Hunger and +15 Thirst.",
            ["Bônus de Resistência (+7 DEF) por 10 min. Restaura +62 Fome e +20 Sede."] = "Resistance bonus (+7 DEF) for 10 min. Refills +62 Hunger and +20 Thirst.",
            ["Bônus de Sabedoria (+25 Mana Máxima) por 10 min. Restaura +20 Fome, +75 Sede e Escudo (-30% sede por 7h)."] = "Wisdom bonus (+25 Max Mana) for 10 min. Refills +20 Hunger, +75 Thirst and Shield (-30% thirst for 7h).",
            ["Bônus de Vitalidade (+45 HP Máx) por 10 min. Restaura +70 Fome e +12 Sede."] = "Vitality bonus (+45 Max HP) for 10 min. Refills +70 Hunger and +12 Thirst.",
            ["Elixir gastronômico arcano: +18 MAG, +40 MP Máx, +6 DEF e +10% Crítico por 20 min. Restaura +80 Fome e +100 Sede."] = "Arcane culinary elixir: +18 MAG, +40 Max MP, +6 DEF and +10% Critical for 20 min. Refills +80 Hunger and +100 Thirst.",
            ["Ração tática de alto vigor: +15 ATQ, +10 DEF, +80 HP Máx e +3 VEL por 20 min. Restaura +100 Fome e +75 Sede."] = "High-vigor tactical ration: +15 ATK, +10 DEF, +80 Max HP and +3 SPD for 20 min. Refills +100 Hunger and +75 Thirst.",
            ["Água filtrada de sobrevivência. Restaura +55 Sede e ativa Escudo de Hidratação (-20% sede por 4h)."] = "Filtered survival water. Refills +55 Thirst and activates Hydration Shield (-20% thirst for 4h).",
            ["Água mineral estelar de alta pureza. Restaura +80 Sede, +12 HP, limpa Lentidão/Sono e ativa Escudo (-35% sede por 8h)."] = "High-purity stellar mineral water. Refills +80 Thirst, +12 HP, clears Slow/Sleep and activates Shield (-35% thirst for 8h).",
            ["Bebida isotônica de expedição. Restaura +68 Sede, +6 HP, +10% CT e ativa Escudo (-30% sede por 6h)."] = "Isotonic expedition drink. Refills +68 Thirst, +6 HP, +10% CT and activates Shield (-30% thirst for 6h).",
            ["Bebida láctea nutritiva: +40 HP Máx e +5 DEF por 10 min. Restaura +72 Sede, +35 Fome, +32 HP e Escudo (-25% sede por 6h)."] = "Nutritious dairy drink: +40 Max HP and +5 DEF for 10 min. Refills +72 Thirst, +35 Hunger, +32 HP and Shield (-25% thirst for 6h).",
            ["Cápsula pressurizada de alta voltagem: +4 VEL, +8 ATQ e +8% Crít por 15 min, +35% CT imediato, +65 Sede, +15 HP e Escudo (-25% sede por 6h)."] = "High-voltage pressurized capsule: +4 SPD, +8 ATK and +8% Crit for 15 min, +35% instant CT, +65 Thirst, +15 HP and Shield (-25% thirst for 6h).",
            ["Elixir líquido arcano especial (empilha com banquetes!): +14 MAG, +35 MP Máx, +8 DEF e +8% Crít por 20 min, purifica todos os debuffs, +100 Sede, +25 Fome, +45 HP e Escudo (-50% sede por 14h)."] = "Special arcane liquid elixir (stacks with feasts!): +14 MAG, +35 Max MP, +8 DEF and +8% Crit for 20 min, clears all debuffs, +100 Thirst, +25 Hunger, +45 HP and Shield (-50% thirst for 14h).",
            ["Espumante estrelado de precisão: +10% Crít, +8% Acerto e +2 VEL por 15 min, +15% CT, +90 Sede, +14 Fome, +28 HP e Escudo (-35% sede por 9h)."] = "Sparkling starlight precision brew: +10% Crit, +8% Hit and +2 SPD for 15 min, +15% CT, +90 Thirst, +14 Hunger, +28 HP and Shield (-35% thirst for 9h).",
            ["Estimulante aromático: +3 VEL e +6% Acerto por 10 min, +22% CT imediato, limpa Lentidão/Sono, +50 Sede e Escudo (-15% sede por 5h)."] = "Aromatic stimulant: +3 SPD and +6% Hit for 10 min, +22% instant CT, clears Slow/Sleep, +50 Thirst and Shield (-15% thirst for 5h).",
            ["Hidratação criogênica rara: +5 DEF e +35 HP Máx por 15 min, limpa Queimadura/Veneno, +100 Sede, +18 Fome, +25 HP e Escudo (-45% sede por 10h)."] = "Exotic cryogenic hydration: +5 DEF and +35 Max HP for 15 min, clears Burn/Poison, +100 Thirst, +18 Hunger, +25 HP and Shield (-45% thirst for 10h).",
            ["Infusão purificadora: +8 MAG, +22 MP Máx e +4 DEF por 10 min, limpa Veneno/Silêncio/Cegueira, +86 Sede, +10 Fome, +18 HP e Escudo (-35% sede por 8h)."] = "Purifying infusion: +8 MAG, +22 Max MP and +4 DEF for 10 min, clears Poison/Silence/Blind, +86 Thirst, +10 Hunger, +18 HP and Shield (-35% thirst for 8h).",
            ["Néctar doce de frutos cósmicos: +4% Crít e +5% Acerto por 10 min. Restaura +78 Sede, +12 Fome, +10 HP e Escudo (-25% sede por 6h)."] = "Sweet cosmic fruit nectar: +4% Crit and +5% Hit for 10 min. Refills +78 Thirst, +12 Hunger, +10 HP and Shield (-25% thirst for 6h).",
            ["Néctar real soberano (empilha com banquetes!): +12 ATQ, +10 MAG, +8 DEF, +3 VEL e +55 HP Máx por 20 min, +25% CT, purifica todos os debuffs, +100 Sede, +35 Fome, +60 HP e Escudo (-55% sede por 16h)."] = "Sovereign royal nectar (stacks with feasts!): +12 ATK, +10 MAG, +8 DEF, +3 SPD and +55 Max HP for 20 min, +25% CT, clears all debuffs, +100 Thirst, +35 Hunger, +60 HP and Shield (-55% thirst for 16h).",
            ["Receita tradicional dos anões de Koor: +9 ATQ, +6 DEF e +25 HP Máx por 10 min. Restaura +75 Sede, +15 Fome, +24 HP e Escudo (-30% sede por 8h)."] = "Traditional recipe from the dwarves of Koor: +9 ATK, +6 DEF and +25 Max HP for 10 min. Refills +75 Thirst, +15 Hunger, +24 HP and Shield (-30% thirst for 8h).",
            ["Suco cristalino revigorante: +7 MAG e +15 MP Máx por 10 min. Restaura +82 Sede, +16 Fome, +22 HP e Escudo (-30% sede por 7h)."] = "Refreshing crystalline juice: +7 MAG and +15 Max MP for 10 min. Refills +82 Thirst, +16 Hunger, +22 HP and Shield (-30% thirst for 7h).",
            // Pets Companheiros & Passivas Únicas (4 Iniciais + 61 T1..T6)
            ["Companheiro cósmico que segue o herói 24h no mapa."] = "Cosmic companion that follows the hero across the map at all times.",
            ["Companheiro cósmico que segue o herói 24h no mapa"] = "Cosmic companion that follows the hero across the map at all times",
            ["Passiva Única"] = "Unique Passive",
            ["PASSIVA ÚNICA"] = "UNIQUE PASSIVE",
            // Nomes das 65 passivas de Pet
            ["Guardião Fiel"] = "Faithful Guardian",
            ["Farejo Estelar"] = "Stellar Scent",
            ["Bússola Blindada"] = "Armored Compass",
            ["Impulso Orbital"] = "Orbital Impulse",
            ["Pulso Binário"] = "Binary Pulse",
            ["Véu de Neblina"] = "Mist Veil",
            ["Centelha de Brasa"] = "Ember Spark",
            ["Pólen Revigorante"] = "Invigorating Pollen",
            ["Chama-Guia"] = "Guiding Flame",
            ["Salto de Sucata"] = "Scrap Leap",
            ["Gota Serena"] = "Serene Drop",
            ["Pinça Salina"] = "Saline Pincer",
            ["Radar Inicial"] = "Starter Radar",
            ["Couraça Oxidada"] = "Oxidized Carapace",
            ["Asa de Varredura"] = "Sweep Wing",
            ["Pó Fosforescente"] = "Phosphor Dust",
            ["Carga Dourada"] = "Gilded Cargo",
            ["Escama de Cobre"] = "Copper Scale",
            ["Ampola Alquímica"] = "Alchemical Vial",
            ["Casco de Recife"] = "Reef Shell",
            ["Miragem Ágil"] = "Agile Mirage",
            ["Descarga Rápida"] = "Quick Discharge",
            ["Mira Balística"] = "Ballistic Sight",
            ["Ferrão Prismático"] = "Prismatic Sting",
            ["Interceptação Estelar"] = "Stellar Intercept",
            ["Ferrão de Âmbar"] = "Amber Sting",
            ["Muralha de Basalto"] = "Basalt Bulwark",
            ["Garra de Latão"] = "Brass Talon",
            ["Jato Hidrodinâmico"] = "Hydrodynamic Jet",
            ["Lâmina Vítrea"] = "Vitreous Blade",
            ["Engrenagem Astral"] = "Astral Gearwork",
            ["Badalada Oracular"] = "Oracular Chime",
            ["Aegis Cristalino"] = "Crystalline Aegis",
            ["Incenso Sagrado"] = "Sacred Incense",
            ["Semente da Gênese"] = "Genesis Seed",
            ["Sentinela da Cidadela"] = "Citadel Sentinel",
            ["Corrente de Aurora"] = "Aurora Current",
            ["Voo Táquion"] = "Tachyon Flight",
            ["Chama Mensageira"] = "Messenger Flame",
            ["Escudo de Esquadra"] = "Squadron Shield",
            ["Garras do Eclipse"] = "Eclipse Claws",
            ["Espiral Sacra"] = "Sacred Spiral",
            ["Sangue de Fenda"] = "Rift Blood",
            ["Rumo das Estrelas"] = "Starward Course",
            ["Colosso de Ônix"] = "Onyx Colossus",
            ["Néctar da Alvorada"] = "Nectar of Dawn",
            ["Rastro de Cometa"] = "Comet Trail",
            ["Maré do Leviatã"] = "Leviathan Tide",
            ["Artilharia Ômega"] = "Omega Artillery",
            ["Engrenagem Crono"] = "Chrono Clockwork",
            ["Enigma de Sílica"] = "Silica Enigma",
            ["Florescência Hidra"] = "Hydra Bloom",
            ["Ceifa do Eclipse"] = "Eclipse Reap",
            ["Asas de Plasma"] = "Plasma Wings",
            ["Soberania da Borboleta"] = "Butterfly Sovereignty",
            ["Égide do Arquiteto"] = "Architect's Aegis",
            ["Renascimento Cronal"] = "Chronal Rebirth",
            ["Dupla Polaridade"] = "Dual Polarity",
            ["Sopro Draconis"] = "Draconis Breath",
            ["Graça do Kirin Áureo"] = "Golden Kirin's Grace",
            ["Lótus Imortal"] = "Immortal Lotus",
            ["Visão do Astrolábio"] = "Astrolabe Vision",
            ["Salto Singular"] = "Singularity Leap",
            ["Fortaleza Ambulante"] = "Walking Fortress",
            ["Fúria da Armada"] = "Armada Fury",
            // Descrições numéricas das 65 passivas de Pet
            ["+3% Dano Físico e -2% Dano Físico recebido."] = "+3% Physical Damage and -2% Physical Damage taken.",
            ["+3% Dano Mágico e -3% custo de MP."] = "+3% Magic Damage and -3% MP cost.",
            ["+4% Res. Elemental e +3% Res. Debuff."] = "+4% Elemental Res. and +3% Debuff Res.",
            ["+3% Velocidade de Ataque e +3% Dano Crítico."] = "+3% Attack Speed and +3% Critical Damage.",
            ["+3% Vel. Ataque e +2% Perfuração DEF."] = "+3% Attack Speed and +2% DEF Penetration.",
            ["+4% Res. Elemental e +2% Cura."] = "+4% Elemental Res. and +2% Healing.",
            ["+5% Dano de Fogo."] = "+5% Fire Damage.",
            ["+4% Eficiência de Cura e +3% XP."] = "+4% Healing Efficiency and +3% XP.",
            ["+4% Ouro e +2% Dano de Fogo."] = "+4% SOB and +2% Fire Damage.",
            ["+4% Vel. Movimento e +3% Drop."] = "+4% Move Speed and +3% Drop Rate.",
            ["+3% Cura e -3% custo de MP."] = "+3% Healing and -3% MP cost.",
            ["+3% Dano Físico e +3% Reflexão corpo a corpo."] = "+3% Physical Damage and +3% Melee Reflect.",
            ["+4% XP e +2% Recarga (CDR)."] = "+4% XP and +2% Cooldown Reduction (CDR).",
            ["-4% Dano Físico recebido."] = "-4% Physical Damage taken.",
            ["+5% Vel. Ataque e +4% Vel. Movimento."] = "+5% Attack Speed and +4% Move Speed.",
            ["+6% Dano Mágico e +4% Perfuração MDEF."] = "+6% Magic Damage and +4% MDEF Penetration.",
            ["+8% Ouro e +6% Taxa de Drop."] = "+8% SOB and +6% Drop Rate.",
            ["-6% Dano Físico recebido e +5% Reflexão corpo a corpo."] = "-6% Physical Damage taken and +5% Melee Reflect.",
            ["+7% Cura e +4% Res. Debuff."] = "+7% Healing and +4% Debuff Res.",
            ["-5% todo Dano recebido e +5% Res. Elemental."] = "-5% all Damage taken and +5% Elemental Res.",
            ["+8% Dano Flanco/Costas e +4% Dano Crítico."] = "+8% Flank/Back Damage and +4% Critical Damage.",
            ["+5% Vel. Ataque e +4% Recarga (CDR)."] = "+5% Attack Speed and +4% Cooldown Reduction (CDR).",
            ["+6% Dano Físico e +5% Perfuração DEF."] = "+6% Physical Damage and +5% DEF Penetration.",
            ["+7% Dano Crítico e +4% Executar (<50% HP)."] = "+7% Critical Damage and +4% Execute (<50% HP).",
            ["+9% Dano Físico e +6% Vel. Ataque."] = "+9% Physical Damage and +6% Attack Speed.",
            ["+10% Dano Crítico e +8% Perfuração DEF."] = "+10% Critical Damage and +8% DEF Penetration.",
            ["Inicia com Shield, -8% Dano Físico e imune a Knockback."] = "Starts with Shield, -8% Physical Damage taken, and immune to Knockback.",
            ["+8% Dano Físico e +8% Dano Flanco/Costas."] = "+8% Physical Damage and +8% Flank/Back Damage.",
            ["+8% Vel. Movimento e +6% Recarga (CDR)."] = "+8% Move Speed and +6% Cooldown Reduction (CDR).",
            ["+10% Executar (<50% HP) e +6% Dano Crítico."] = "+10% Execute (<50% HP) and +6% Critical Damage.",
            ["+8% Ouro, +10% XP e +5% Drop."] = "+8% SOB, +10% XP and +5% Drop Rate.",
            ["+10% Dano Mágico e -8% custo de MP."] = "+10% Magic Damage and -8% MP cost.",
            ["+10% Res. Elemental e +8% Reflexão corpo a corpo."] = "+10% Elemental Res. and +8% Melee Reflect.",
            ["+12% Cura e +8% Res. Debuff."] = "+12% Healing and +8% Debuff Res.",
            ["+16% Cura e +10% Res. Debuff."] = "+16% Healing and +10% Debuff Res.",
            ["Inicia com Protect, -10% Dano Físico e +8% Dano de Fogo."] = "Starts with Protect, -10% Physical Damage taken, and +8% Fire Damage.",
            ["+12% Dano Mágico e +8% Recarga (CDR)."] = "+12% Magic Damage and +8% Cooldown Reduction (CDR).",
            ["+10% Vel. Ataque, +10% Vel. Movimento e +8% Dano Flanco."] = "+10% Attack Speed, +10% Move Speed and +8% Flank Damage.",
            ["+12% Dano de Fogo, +12% XP e +10% Ouro."] = "+12% Fire Damage, +12% XP and +10% SOB.",
            ["Inicia com Shield e Shell, -9% todo Dano recebido."] = "Starts with Shield and Shell, -9% all Damage taken.",
            ["+14% Dano Crítico e +14% Executar (<50% HP)."] = "+14% Critical Damage and +14% Execute (<50% HP).",
            ["+14% Res. Elemental e -12% custo de MP."] = "+14% Elemental Res. and -12% MP cost.",
            ["+14% Dano de Fogo e +12% Perfuração DEF."] = "+14% Fire Damage and +12% DEF Penetration.",
            ["+12% Perfuração MDEF, +10% Drop e +6% Eco Duplo."] = "+12% MDEF Penetration, +10% Drop Rate and +6% Double Echo.",
            ["Inicia com Shield/Protect, -14% Dano Físico e imune a Knockback."] = "Starts with Shield/Protect, -14% Physical Damage taken, and immune to Knockback.",
            ["+22% Cura, +14% Res. Debuff e -12% custo de MP."] = "+22% Healing, +14% Debuff Res. and -12% MP cost.",
            ["+16% Dano Físico, +12% Vel. Ataque e +12% Vel. Movimento."] = "+16% Physical Damage, +12% Attack Speed and +12% Move Speed.",
            ["+16% Dano Mágico, +16% Perfuração MDEF e +14% Res. Elemental."] = "+16% Magic Damage, +16% MDEF Penetration and +14% Elemental Res.",
            ["+15% Dano Físico, +15% Perfuração DEF e +8% Eco Duplo."] = "+15% Physical Damage, +15% DEF Penetration and +8% Double Echo.",
            ["Inicia com Haste, +12% Recarga (CDR) e imune a Slow/Stop."] = "Starts with Haste, +12% Cooldown Reduction (CDR), and immune to Slow/Stop.",
            ["+16% Ouro, +16% XP, +14% Drop e +10% Res. Debuff."] = "+16% SOB, +16% XP, +14% Drop Rate and +10% Debuff Res.",
            ["+18% Cura, +10% Reflexão Geral e +12% Res. Elemental."] = "+18% Healing, +10% All-Damage Reflect and +12% Elemental Res.",
            ["+20% Dano Crítico, +18% Executar (<50% HP) e +12% Dano Flanco."] = "+20% Critical Damage, +18% Execute (<50% HP) and +12% Flank Damage.",
            ["+18% Dano Mágico, +14% Dano de Fogo e +12% Dano Crítico."] = "+18% Magic Damage, +14% Fire Damage and +12% Critical Damage.",
            ["Haste, +18% Dano Fís/Mág, +14% Recarga (CDR) e imune a Slow/Stop."] = "Haste, +18% Phys/Magic Damage, +14% Cooldown Reduction (CDR), and immune to Slow/Stop.",
            ["Shield/Protect/Shell, -16% todo Dano e imune a Knockback/Petrify."] = "Shield/Protect/Shell, -16% all Damage taken, and immune to Knockback/Petrify.",
            ["Inicia com Reraise, +18% Dano de Fogo e +12% Recarga (CDR)."] = "Starts with Reraise, +18% Fire Damage and +12% Cooldown Reduction (CDR).",
            ["+14% Eco Duplo, +16% Dano Físico e +16% Dano Mágico."] = "+14% Double Echo, +16% Physical Damage and +16% Magic Damage.",
            ["+22% Dano Mágico, +20% Perfuração DEF/MDEF e +16% Dano de Fogo."] = "+22% Magic Damage, +20% DEF/MDEF Penetration and +16% Fire Damage.",
            ["+14% Vel. Movimento, +16% Dano Crítico, +18% Cura e -12% todo Dano recebido."] = "+14% Move Speed, +16% Critical Damage, +18% Healing, and -12% all Damage taken.",
            ["Inicia com Reraise, +28% Cura, -18% custo de MP e +18% Res. Debuff."] = "Starts with Reraise, +28% Healing, -18% MP cost and +18% Debuff Res.",
            ["+22% Ouro, +22% XP, +20% Drop e +12% Recarga (CDR)."] = "+22% SOB, +22% XP, +20% Drop Rate and +12% Cooldown Reduction (CDR).",
            ["+26% Dano Crítico, +22% Executar (<50% HP) e +16% Vel. Ataque."] = "+26% Critical Damage, +22% Execute (<50% HP) and +16% Attack Speed.",
            ["-18% todo Dano, +15% Reflexão Geral, +20% Res. Elemental e imune Knockback."] = "-18% all Damage taken, +15% All-Damage Reflect, +20% Elemental Res., and immune to Knockback.",
            ["+22% Dano Físico, +18% Vel. Ataque, +18% Vel. Movimento e +10% Eco Duplo."] = "+22% Physical Damage, +18% Attack Speed, +18% Move Speed and +10% Double Echo.",
            // SpecialEffect completo de todos os 65 Pets ("NamePt: DescriptionPt")
            ["Guardião Fiel: +3% Dano Físico e -2% Dano Físico recebido."] = "Faithful Guardian: +3% Physical Damage and -2% Physical Damage taken.",
            ["Farejo Estelar: +3% Dano Mágico e -3% custo de MP."] = "Stellar Scent: +3% Magic Damage and -3% MP cost.",
            ["Bússola Blindada: +4% Res. Elemental e +3% Res. Debuff."] = "Armored Compass: +4% Elemental Res. and +3% Debuff Res.",
            ["Impulso Orbital: +3% Velocidade de Ataque e +3% Dano Crítico."] = "Orbital Impulse: +3% Attack Speed and +3% Critical Damage.",
            ["Pulso Binário: +3% Vel. Ataque e +2% Perfuração DEF."] = "Binary Pulse: +3% Attack Speed and +2% DEF Penetration.",
            ["Véu de Neblina: +4% Res. Elemental e +2% Cura."] = "Mist Veil: +4% Elemental Res. and +2% Healing.",
            ["Centelha de Brasa: +5% Dano de Fogo."] = "Ember Spark: +5% Fire Damage.",
            ["Pólen Revigorante: +4% Eficiência de Cura e +3% XP."] = "Invigorating Pollen: +4% Healing Efficiency and +3% XP.",
            ["Chama-Guia: +4% Ouro e +2% Dano de Fogo."] = "Guiding Flame: +4% SOB and +2% Fire Damage.",
            ["Salto de Sucata: +4% Vel. Movimento e +3% Drop."] = "Scrap Leap: +4% Move Speed and +3% Drop Rate.",
            ["Gota Serena: +3% Cura e -3% custo de MP."] = "Serene Drop: +3% Healing and -3% MP cost.",
            ["Pinça Salina: +3% Dano Físico e +3% Reflexão corpo a corpo."] = "Saline Pincer: +3% Physical Damage and +3% Melee Reflect.",
            ["Radar Inicial: +4% XP e +2% Recarga (CDR)."] = "Starter Radar: +4% XP and +2% Cooldown Reduction (CDR).",
            ["Couraça Oxidada: -4% Dano Físico recebido."] = "Oxidized Carapace: -4% Physical Damage taken.",
            ["Asa de Varredura: +5% Vel. Ataque e +4% Vel. Movimento."] = "Sweep Wing: +5% Attack Speed and +4% Move Speed.",
            ["Pó Fosforescente: +6% Dano Mágico e +4% Perfuração MDEF."] = "Phosphor Dust: +6% Magic Damage and +4% MDEF Penetration.",
            ["Carga Dourada: +8% Ouro e +6% Taxa de Drop."] = "Gilded Cargo: +8% SOB and +6% Drop Rate.",
            ["Escama de Cobre: -6% Dano Físico recebido e +5% Reflexão corpo a corpo."] = "Copper Scale: -6% Physical Damage taken and +5% Melee Reflect.",
            ["Ampola Alquímica: +7% Cura e +4% Res. Debuff."] = "Alchemical Vial: +7% Healing and +4% Debuff Res.",
            ["Casco de Recife: -5% todo Dano recebido e +5% Res. Elemental."] = "Reef Shell: -5% all Damage taken and +5% Elemental Res.",
            ["Miragem Ágil: +8% Dano Flanco/Costas e +4% Dano Crítico."] = "Agile Mirage: +8% Flank/Back Damage and +4% Critical Damage.",
            ["Descarga Rápida: +5% Vel. Ataque e +4% Recarga (CDR)."] = "Quick Discharge: +5% Attack Speed and +4% Cooldown Reduction (CDR).",
            ["Mira Balística: +6% Dano Físico e +5% Perfuração DEF."] = "Ballistic Sight: +6% Physical Damage and +5% DEF Penetration.",
            ["Ferrão Prismático: +7% Dano Crítico e +4% Executar (<50% HP)."] = "Prismatic Sting: +7% Critical Damage and +4% Execute (<50% HP).",
            ["Interceptação Estelar: +9% Dano Físico e +6% Vel. Ataque."] = "Stellar Intercept: +9% Physical Damage and +6% Attack Speed.",
            ["Ferrão de Âmbar: +10% Dano Crítico e +8% Perfuração DEF."] = "Amber Sting: +10% Critical Damage and +8% DEF Penetration.",
            ["Muralha de Basalto: Inicia com Shield, -8% Dano Físico e imune a Knockback."] = "Basalt Bulwark: Starts with Shield, -8% Physical Damage taken, and immune to Knockback.",
            ["Garra de Latão: +8% Dano Físico e +8% Dano Flanco/Costas."] = "Brass Talon: +8% Physical Damage and +8% Flank/Back Damage.",
            ["Jato Hidrodinâmico: +8% Vel. Movimento e +6% Recarga (CDR)."] = "Hydrodynamic Jet: +8% Move Speed and +6% Cooldown Reduction (CDR).",
            ["Lâmina Vítrea: +10% Executar (<50% HP) e +6% Dano Crítico."] = "Vitreous Blade: +10% Execute (<50% HP) and +6% Critical Damage.",
            ["Engrenagem Astral: +8% Ouro, +10% XP e +5% Drop."] = "Astral Gearwork: +8% SOB, +10% XP and +5% Drop Rate.",
            ["Badalada Oracular: +10% Dano Mágico e -8% custo de MP."] = "Oracular Chime: +10% Magic Damage and -8% MP cost.",
            ["Aegis Cristalino: +10% Res. Elemental e +8% Reflexão corpo a corpo."] = "Crystalline Aegis: +10% Elemental Res. and +8% Melee Reflect.",
            ["Incenso Sagrado: +12% Cura e +8% Res. Debuff."] = "Sacred Incense: +12% Healing and +8% Debuff Res.",
            ["Semente da Gênese: +16% Cura e +10% Res. Debuff."] = "Genesis Seed: +16% Healing and +10% Debuff Res.",
            ["Sentinela da Cidadela: Inicia com Protect, -10% Dano Físico e +8% Dano de Fogo."] = "Citadel Sentinel: Starts with Protect, -10% Physical Damage taken, and +8% Fire Damage.",
            ["Corrente de Aurora: +12% Dano Mágico e +8% Recarga (CDR)."] = "Aurora Current: +12% Magic Damage and +8% Cooldown Reduction (CDR).",
            ["Voo Táquion: +10% Vel. Ataque, +10% Vel. Movimento e +8% Dano Flanco."] = "Tachyon Flight: +10% Attack Speed, +10% Move Speed and +8% Flank Damage.",
            ["Chama Mensageira: +12% Dano de Fogo, +12% XP e +10% Ouro."] = "Messenger Flame: +12% Fire Damage, +12% XP and +10% SOB.",
            ["Escudo de Esquadra: Inicia com Shield e Shell, -9% todo Dano recebido."] = "Squadron Shield: Starts with Shield and Shell, -9% all Damage taken.",
            ["Garras do Eclipse: +14% Dano Crítico e +14% Executar (<50% HP)."] = "Eclipse Claws: +14% Critical Damage and +14% Execute (<50% HP).",
            ["Espiral Sacra: +14% Res. Elemental e -12% custo de MP."] = "Sacred Spiral: +14% Elemental Res. and -12% MP cost.",
            ["Sangue de Fenda: +14% Dano de Fogo e +12% Perfuração DEF."] = "Rift Blood: +14% Fire Damage and +12% DEF Penetration.",
            ["Rumo das Estrelas: +12% Perfuração MDEF, +10% Drop e +6% Eco Duplo."] = "Starward Course: +12% MDEF Penetration, +10% Drop Rate and +6% Double Echo.",
            ["Colosso de Ônix: Inicia com Shield/Protect, -14% Dano Físico e imune a Knockback."] = "Onyx Colossus: Starts with Shield/Protect, -14% Physical Damage taken, and immune to Knockback.",
            ["Néctar da Alvorada: +22% Cura, +14% Res. Debuff e -12% custo de MP."] = "Nectar of Dawn: +22% Healing, +14% Debuff Res. and -12% MP cost.",
            ["Rastro de Cometa: +16% Dano Físico, +12% Vel. Ataque e +12% Vel. Movimento."] = "Comet Trail: +16% Physical Damage, +12% Attack Speed and +12% Move Speed.",
            ["Maré do Leviatã: +16% Dano Mágico, +16% Perfuração MDEF e +14% Res. Elemental."] = "Leviathan Tide: +16% Magic Damage, +16% MDEF Penetration and +14% Elemental Res.",
            ["Artilharia Ômega: +15% Dano Físico, +15% Perfuração DEF e +8% Eco Duplo."] = "Omega Artillery: +15% Physical Damage, +15% DEF Penetration and +8% Double Echo.",
            ["Engrenagem Crono: Inicia com Haste, +12% Recarga (CDR) e imune a Slow/Stop."] = "Chrono Clockwork: Starts with Haste, +12% Cooldown Reduction (CDR), and immune to Slow/Stop.",
            ["Enigma de Sílica: +16% Ouro, +16% XP, +14% Drop e +10% Res. Debuff."] = "Silica Enigma: +16% SOB, +16% XP, +14% Drop Rate and +10% Debuff Res.",
            ["Florescência Hidra: +18% Cura, +10% Reflexão Geral e +12% Res. Elemental."] = "Hydra Bloom: +18% Healing, +10% All-Damage Reflect and +12% Elemental Res.",
            ["Ceifa do Eclipse: +20% Dano Crítico, +18% Executar (<50% HP) e +12% Dano Flanco."] = "Eclipse Reap: +20% Critical Damage, +18% Execute (<50% HP) and +12% Flank Damage.",
            ["Asas de Plasma: +18% Dano Mágico, +14% Dano de Fogo e +12% Dano Crítico."] = "Plasma Wings: +18% Magic Damage, +14% Fire Damage and +12% Critical Damage.",
            ["Soberania da Borboleta: Haste, +18% Dano Fís/Mág, +14% Recarga (CDR) e imune a Slow/Stop."] = "Butterfly Sovereignty: Haste, +18% Phys/Magic Damage, +14% Cooldown Reduction (CDR), and immune to Slow/Stop.",
            ["Égide do Arquiteto: Shield/Protect/Shell, -16% todo Dano e imune a Knockback/Petrify."] = "Architect's Aegis: Shield/Protect/Shell, -16% all Damage taken, and immune to Knockback/Petrify.",
            ["Renascimento Cronal: Inicia com Reraise, +18% Dano de Fogo e +12% Recarga (CDR)."] = "Chronal Rebirth: Starts with Reraise, +18% Fire Damage and +12% Cooldown Reduction (CDR).",
            ["Dupla Polaridade: +14% Eco Duplo, +16% Dano Físico e +16% Dano Mágico."] = "Dual Polarity: +14% Double Echo, +16% Physical Damage and +16% Magic Damage.",
            ["Sopro Draconis: +22% Dano Mágico, +20% Perfuração DEF/MDEF e +16% Dano de Fogo."] = "Draconis Breath: +22% Magic Damage, +20% DEF/MDEF Penetration and +16% Fire Damage.",
            ["Graça do Kirin Áureo: +14% Vel. Movimento, +16% Dano Crítico, +18% Cura e -12% todo Dano recebido."] = "Golden Kirin's Grace: +14% Move Speed, +16% Critical Damage, +18% Healing, and -12% all Damage taken.",
            ["Lótus Imortal: Inicia com Reraise, +28% Cura, -18% custo de MP e +18% Res. Debuff."] = "Immortal Lotus: Starts with Reraise, +28% Healing, -18% MP cost and +18% Debuff Res.",
            ["Visão do Astrolábio: +22% Ouro, +22% XP, +20% Drop e +12% Recarga (CDR)."] = "Astrolabe Vision: +22% SOB, +22% XP, +20% Drop Rate and +12% Cooldown Reduction (CDR).",
            ["Salto Singular: +26% Dano Crítico, +22% Executar (<50% HP) e +16% Vel. Ataque."] = "Singularity Leap: +26% Critical Damage, +22% Execute (<50% HP) and +16% Attack Speed.",
            ["Fortaleza Ambulante: -18% todo Dano, +15% Reflexão Geral, +20% Res. Elemental e imune Knockback."] = "Walking Fortress: -18% all Damage taken, +15% All-Damage Reflect, +20% Elemental Res., and immune to Knockback.",
            ["Fúria da Armada: +22% Dano Físico, +18% Vel. Ataque, +18% Vel. Movimento e +10% Eco Duplo."] = "Armada Fury: +22% Physical Damage, +18% Attack Speed, +18% Move Speed and +10% Double Echo.",
            // Descrições completas dos 61 Pets Expandidos (ExpandedPetCatalog.cs)
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Pulso Binário]: +3% Vel. Ataque e +2% Perfuração DEF."] = "Cosmic companion that follows the hero across the map at all times. Passive [Binary Pulse]: +3% Attack Speed and +2% DEF Penetration.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Véu de Neblina]: +4% Res. Elemental e +2% Cura."] = "Cosmic companion that follows the hero across the map at all times. Passive [Mist Veil]: +4% Elemental Res. and +2% Healing.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Centelha de Brasa]: +5% Dano de Fogo."] = "Cosmic companion that follows the hero across the map at all times. Passive [Ember Spark]: +5% Fire Damage.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Pólen Revigorante]: +4% Eficiência de Cura e +3% XP."] = "Cosmic companion that follows the hero across the map at all times. Passive [Invigorating Pollen]: +4% Healing Efficiency and +3% XP.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Chama-Guia]: +4% Ouro e +2% Dano de Fogo."] = "Cosmic companion that follows the hero across the map at all times. Passive [Guiding Flame]: +4% SOB and +2% Fire Damage.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Salto de Sucata]: +4% Vel. Movimento e +3% Drop."] = "Cosmic companion that follows the hero across the map at all times. Passive [Scrap Leap]: +4% Move Speed and +3% Drop Rate.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Gota Serena]: +3% Cura e -3% custo de MP."] = "Cosmic companion that follows the hero across the map at all times. Passive [Serene Drop]: +3% Healing and -3% MP cost.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Pinça Salina]: +3% Dano Físico e +3% Reflexão corpo a corpo."] = "Cosmic companion that follows the hero across the map at all times. Passive [Saline Pincer]: +3% Physical Damage and +3% Melee Reflect.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Radar Inicial]: +4% XP e +2% Recarga (CDR)."] = "Cosmic companion that follows the hero across the map at all times. Passive [Starter Radar]: +4% XP and +2% Cooldown Reduction (CDR).",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Couraça Oxidada]: -4% Dano Físico recebido."] = "Cosmic companion that follows the hero across the map at all times. Passive [Oxidized Carapace]: -4% Physical Damage taken.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Asa de Varredura]: +5% Vel. Ataque e +4% Vel. Movimento."] = "Cosmic companion that follows the hero across the map at all times. Passive [Sweep Wing]: +5% Attack Speed and +4% Move Speed.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Pó Fosforescente]: +6% Dano Mágico e +4% Perfuração MDEF."] = "Cosmic companion that follows the hero across the map at all times. Passive [Phosphor Dust]: +6% Magic Damage and +4% MDEF Penetration.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Carga Dourada]: +8% Ouro e +6% Taxa de Drop."] = "Cosmic companion that follows the hero across the map at all times. Passive [Gilded Cargo]: +8% SOB and +6% Drop Rate.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Escama de Cobre]: -6% Dano Físico recebido e +5% Reflexão corpo a corpo."] = "Cosmic companion that follows the hero across the map at all times. Passive [Copper Scale]: -6% Physical Damage taken and +5% Melee Reflect.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Ampola Alquímica]: +7% Cura e +4% Res. Debuff."] = "Cosmic companion that follows the hero across the map at all times. Passive [Alchemical Vial]: +7% Healing and +4% Debuff Res.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Casco de Recife]: -5% todo Dano recebido e +5% Res. Elemental."] = "Cosmic companion that follows the hero across the map at all times. Passive [Reef Shell]: -5% all Damage taken and +5% Elemental Res.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Miragem Ágil]: +8% Dano Flanco/Costas e +4% Dano Crítico."] = "Cosmic companion that follows the hero across the map at all times. Passive [Agile Mirage]: +8% Flank/Back Damage and +4% Critical Damage.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Descarga Rápida]: +5% Vel. Ataque e +4% Recarga (CDR)."] = "Cosmic companion that follows the hero across the map at all times. Passive [Quick Discharge]: +5% Attack Speed and +4% Cooldown Reduction (CDR).",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Mira Balística]: +6% Dano Físico e +5% Perfuração DEF."] = "Cosmic companion that follows the hero across the map at all times. Passive [Ballistic Sight]: +6% Physical Damage and +5% DEF Penetration.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Ferrão Prismático]: +7% Dano Crítico e +4% Executar (<50% HP)."] = "Cosmic companion that follows the hero across the map at all times. Passive [Prismatic Sting]: +7% Critical Damage and +4% Execute (<50% HP).",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Interceptação Estelar]: +9% Dano Físico e +6% Vel. Ataque."] = "Cosmic companion that follows the hero across the map at all times. Passive [Stellar Intercept]: +9% Physical Damage and +6% Attack Speed.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Ferrão de Âmbar]: +10% Dano Crítico e +8% Perfuração DEF."] = "Cosmic companion that follows the hero across the map at all times. Passive [Amber Sting]: +10% Critical Damage and +8% DEF Penetration.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Muralha de Basalto]: Inicia com Shield, -8% Dano Físico e imune a Knockback."] = "Cosmic companion that follows the hero across the map at all times. Passive [Basalt Bulwark]: Starts with Shield, -8% Physical Damage taken, and immune to Knockback.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Garra de Latão]: +8% Dano Físico e +8% Dano Flanco/Costas."] = "Cosmic companion that follows the hero across the map at all times. Passive [Brass Talon]: +8% Physical Damage and +8% Flank/Back Damage.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Jato Hidrodinâmico]: +8% Vel. Movimento e +6% Recarga (CDR)."] = "Cosmic companion that follows the hero across the map at all times. Passive [Hydrodynamic Jet]: +8% Move Speed and +6% Cooldown Reduction (CDR).",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Lâmina Vítrea]: +10% Executar (<50% HP) e +6% Dano Crítico."] = "Cosmic companion that follows the hero across the map at all times. Passive [Vitreous Blade]: +10% Execute (<50% HP) and +6% Critical Damage.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Engrenagem Astral]: +8% Ouro, +10% XP e +5% Drop."] = "Cosmic companion that follows the hero across the map at all times. Passive [Astral Gearwork]: +8% SOB, +10% XP and +5% Drop Rate.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Badalada Oracular]: +10% Dano Mágico e -8% custo de MP."] = "Cosmic companion that follows the hero across the map at all times. Passive [Oracular Chime]: +10% Magic Damage and -8% MP cost.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Aegis Cristalino]: +10% Res. Elemental e +8% Reflexão corpo a corpo."] = "Cosmic companion that follows the hero across the map at all times. Passive [Crystalline Aegis]: +10% Elemental Res. and +8% Melee Reflect.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Incenso Sagrado]: +12% Cura e +8% Res. Debuff."] = "Cosmic companion that follows the hero across the map at all times. Passive [Sacred Incense]: +12% Healing and +8% Debuff Res.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Semente da Gênese]: +16% Cura e +10% Res. Debuff."] = "Cosmic companion that follows the hero across the map at all times. Passive [Genesis Seed]: +16% Healing and +10% Debuff Res.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Sentinela da Cidadela]: Inicia com Protect, -10% Dano Físico e +8% Dano de Fogo."] = "Cosmic companion that follows the hero across the map at all times. Passive [Citadel Sentinel]: Starts with Protect, -10% Physical Damage taken, and +8% Fire Damage.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Corrente de Aurora]: +12% Dano Mágico e +8% Recarga (CDR)."] = "Cosmic companion that follows the hero across the map at all times. Passive [Aurora Current]: +12% Magic Damage and +8% Cooldown Reduction (CDR).",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Voo Táquion]: +10% Vel. Ataque, +10% Vel. Movimento e +8% Dano Flanco."] = "Cosmic companion that follows the hero across the map at all times. Passive [Tachyon Flight]: +10% Attack Speed, +10% Move Speed and +8% Flank Damage.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Chama Mensageira]: +12% Dano de Fogo, +12% XP e +10% Ouro."] = "Cosmic companion that follows the hero across the map at all times. Passive [Messenger Flame]: +12% Fire Damage, +12% XP and +10% SOB.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Escudo de Esquadra]: Inicia com Shield e Shell, -9% todo Dano recebido."] = "Cosmic companion that follows the hero across the map at all times. Passive [Squadron Shield]: Starts with Shield and Shell, -9% all Damage taken.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Garras do Eclipse]: +14% Dano Crítico e +14% Executar (<50% HP)."] = "Cosmic companion that follows the hero across the map at all times. Passive [Eclipse Claws]: +14% Critical Damage and +14% Execute (<50% HP).",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Espiral Sacra]: +14% Res. Elemental e -12% custo de MP."] = "Cosmic companion that follows the hero across the map at all times. Passive [Sacred Spiral]: +14% Elemental Res. and -12% MP cost.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Sangue de Fenda]: +14% Dano de Fogo e +12% Perfuração DEF."] = "Cosmic companion that follows the hero across the map at all times. Passive [Rift Blood]: +14% Fire Damage and +12% DEF Penetration.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Rumo das Estrelas]: +12% Perfuração MDEF, +10% Drop e +6% Eco Duplo."] = "Cosmic companion that follows the hero across the map at all times. Passive [Starward Course]: +12% MDEF Penetration, +10% Drop Rate and +6% Double Echo.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Colosso de Ônix]: Inicia com Shield/Protect, -14% Dano Físico e imune a Knockback."] = "Cosmic companion that follows the hero across the map at all times. Passive [Onyx Colossus]: Starts with Shield/Protect, -14% Physical Damage taken, and immune to Knockback.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Néctar da Alvorada]: +22% Cura, +14% Res. Debuff e -12% custo de MP."] = "Cosmic companion that follows the hero across the map at all times. Passive [Nectar of Dawn]: +22% Healing, +14% Debuff Res. and -12% MP cost.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Rastro de Cometa]: +16% Dano Físico, +12% Vel. Ataque e +12% Vel. Movimento."] = "Cosmic companion that follows the hero across the map at all times. Passive [Comet Trail]: +16% Physical Damage, +12% Attack Speed and +12% Move Speed.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Maré do Leviatã]: +16% Dano Mágico, +16% Perfuração MDEF e +14% Res. Elemental."] = "Cosmic companion that follows the hero across the map at all times. Passive [Leviathan Tide]: +16% Magic Damage, +16% MDEF Penetration and +14% Elemental Res.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Artilharia Ômega]: +15% Dano Físico, +15% Perfuração DEF e +8% Eco Duplo."] = "Cosmic companion that follows the hero across the map at all times. Passive [Omega Artillery]: +15% Physical Damage, +15% DEF Penetration and +8% Double Echo.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Engrenagem Crono]: Inicia com Haste, +12% Recarga (CDR) e imune a Slow/Stop."] = "Cosmic companion that follows the hero across the map at all times. Passive [Chrono Clockwork]: Starts with Haste, +12% Cooldown Reduction (CDR), and immune to Slow/Stop.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Enigma de Sílica]: +16% Ouro, +16% XP, +14% Drop e +10% Res. Debuff."] = "Cosmic companion that follows the hero across the map at all times. Passive [Silica Enigma]: +16% SOB, +16% XP, +14% Drop Rate and +10% Debuff Res.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Florescência Hidra]: +18% Cura, +10% Reflexão Geral e +12% Res. Elemental."] = "Cosmic companion that follows the hero across the map at all times. Passive [Hydra Bloom]: +18% Healing, +10% All-Damage Reflect and +12% Elemental Res.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Ceifa do Eclipse]: +20% Dano Crítico, +18% Executar (<50% HP) e +12% Dano Flanco."] = "Cosmic companion that follows the hero across the map at all times. Passive [Eclipse Reap]: +20% Critical Damage, +18% Execute (<50% HP) and +12% Flank Damage.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Asas de Plasma]: +18% Dano Mágico, +14% Dano de Fogo e +12% Dano Crítico."] = "Cosmic companion that follows the hero across the map at all times. Passive [Plasma Wings]: +18% Magic Damage, +14% Fire Damage and +12% Critical Damage.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Soberania da Borboleta]: Haste, +18% Dano Fís/Mág, +14% Recarga (CDR) e imune a Slow/Stop."] = "Cosmic companion that follows the hero across the map at all times. Passive [Butterfly Sovereignty]: Haste, +18% Phys/Magic Damage, +14% Cooldown Reduction (CDR), and immune to Slow/Stop.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Égide do Arquiteto]: Shield/Protect/Shell, -16% todo Dano e imune a Knockback/Petrify."] = "Cosmic companion that follows the hero across the map at all times. Passive [Architect's Aegis]: Shield/Protect/Shell, -16% all Damage taken, and immune to Knockback/Petrify.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Renascimento Cronal]: Inicia com Reraise, +18% Dano de Fogo e +12% Recarga (CDR)."] = "Cosmic companion that follows the hero across the map at all times. Passive [Chronal Rebirth]: Starts with Reraise, +18% Fire Damage and +12% Cooldown Reduction (CDR).",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Dupla Polaridade]: +14% Eco Duplo, +16% Dano Físico e +16% Dano Mágico."] = "Cosmic companion that follows the hero across the map at all times. Passive [Dual Polarity]: +14% Double Echo, +16% Physical Damage and +16% Magic Damage.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Sopro Draconis]: +22% Dano Mágico, +20% Perfuração DEF/MDEF e +16% Dano de Fogo."] = "Cosmic companion that follows the hero across the map at all times. Passive [Draconis Breath]: +22% Magic Damage, +20% DEF/MDEF Penetration and +16% Fire Damage.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Graça do Kirin Áureo]: +14% Vel. Movimento, +16% Dano Crítico, +18% Cura e -12% todo Dano recebido."] = "Cosmic companion that follows the hero across the map at all times. Passive [Golden Kirin's Grace]: +14% Move Speed, +16% Critical Damage, +18% Healing, and -12% all Damage taken.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Lótus Imortal]: Inicia com Reraise, +28% Cura, -18% custo de MP e +18% Res. Debuff."] = "Cosmic companion that follows the hero across the map at all times. Passive [Immortal Lotus]: Starts with Reraise, +28% Healing, -18% MP cost and +18% Debuff Res.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Visão do Astrolábio]: +22% Ouro, +22% XP, +20% Drop e +12% Recarga (CDR)."] = "Cosmic companion that follows the hero across the map at all times. Passive [Astrolabe Vision]: +22% SOB, +22% XP, +20% Drop Rate and +12% Cooldown Reduction (CDR).",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Salto Singular]: +26% Dano Crítico, +22% Executar (<50% HP) e +16% Vel. Ataque."] = "Cosmic companion that follows the hero across the map at all times. Passive [Singularity Leap]: +26% Critical Damage, +22% Execute (<50% HP) and +16% Attack Speed.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Fortaleza Ambulante]: -18% todo Dano, +15% Reflexão Geral, +20% Res. Elemental e imune Knockback."] = "Cosmic companion that follows the hero across the map at all times. Passive [Walking Fortress]: -18% all Damage taken, +15% All-Damage Reflect, +20% Elemental Res., and immune to Knockback.",
            ["Companheiro cósmico que segue o herói 24h no mapa. Passiva [Fúria da Armada]: +22% Dano Físico, +18% Vel. Ataque, +18% Vel. Movimento e +10% Eco Duplo."] = "Cosmic companion that follows the hero across the map at all times. Passive [Armada Fury]: +22% Physical Damage, +18% Attack Speed, +18% Move Speed and +10% Double Echo.",
        };

        /// <summary>Traduz descrição / efeito / chrome de item quando a linha inteira é conhecida ou segue um padrão parametrizado.</summary>
        private static bool TryTranslateItemFlavor(string line, out string translated)
        {
            translated = null;
            if (string.IsNullOrEmpty(line)) return false;
            if (ItemFlavorExact.TryGetValue(line, out translated))
                return true;

            var n = SkillNecklaceDescRx.Match(line);
            if (n.Success)
            {
                string skillPt = n.Groups[3].Value;
                string skillEn = TranslateKnownFragment(skillPt);
                string extraPt = n.Groups[4].Value ?? "";
                string extraEn = extraPt;
                if (extraPt == " e -15% custo de MP da habilidade.")
                    extraEn = " and -15% MP cost for the skill.";
                else if (extraPt == " e -15% custo de MP da habilidade")
                    extraEn = " and -15% MP cost for the skill";
                else if (ItemFlavorExact.TryGetValue(extraPt.TrimStart(' ').TrimEnd('.'), out string ex2))
                    extraEn = extraPt.StartsWith(" ") ? " " + ex2 : ex2;
                translated = "[Skill Necklace · Tier " + n.Groups[1].Value + "] Grants +" + n.Groups[2].Value
                    + "% exclusive potency to [" + skillEn + "]" + extraEn;
                return true;
            }

            var p = SkillNecklacePotencyRx.Match(line);
            if (p.Success)
            {
                string skillEn = TranslateKnownFragment(p.Groups[2].Value);
                string extra = p.Groups[3].Success
                    ? " and -15% MP cost for the skill"
                    : "";
                translated = "+" + p.Groups[1].Value + "% potency to [" + skillEn + "]" + extra;
                return true;
            }

            var h = PotionHealRx.Match(line);
            if (h.Success)
            {
                if (h.Groups[4].Success)
                {
                    translated = "Restores +" + h.Groups[1].Value + "% HP/s for " + h.Groups[2].Value
                        + "s (" + h.Groups[3].Value + " HP) and +" + h.Groups[4].Value + "% MP/s for "
                        + h.Groups[5].Value + "s (" + h.Groups[6].Value + " Mana).";
                }
                else
                {
                    translated = "Restores +" + h.Groups[1].Value + "% HP/s for " + h.Groups[2].Value
                        + "s (" + h.Groups[3].Value + " HP).";
                }
                return true;
            }

            var mp = PotionManaRx.Match(line);
            if (mp.Success)
            {
                string prefix = mp.Groups[1].Success ? "Exceedingly rare elixir. " : "";
                translated = prefix + "Restores +" + mp.Groups[2].Value + "% MP/s for "
                    + mp.Groups[3].Value + "s (" + mp.Groups[4].Value + " MP).";
                return true;
            }

            var a = ArmorUniqueDescRx.Match(line);
            if (a.Success)
            {
                string rar = TranslateKnownFragment(a.Groups[2].Value);
                string weight = TranslateKnownFragment(a.Groups[3].Value);
                if (weight == a.Groups[3].Value)
                {
                    if (weight == "Pesado") weight = "Heavy";
                    else if (weight == "Médio") weight = "Medium";
                    else if (weight == "Leve") weight = "Light";
                }
                string abName = TranslateKnownFragment(a.Groups[4].Value);
                string abDesc = TranslateKnownFragment(a.Groups[5].Value);
                translated = "[Tier " + a.Groups[1].Value + " · " + rar + " · " + weight
                    + "] Unique Ability — " + abName + ": " + abDesc;
                return true;
            }

            var w = SetPieceWrapperRx.Match(line);
            if (w.Success)
            {
                string bonusEn = TranslateKnownFragment(w.Groups[2].Value);
                translated = "(" + w.Groups[1].Value + "-piece): " + bonusEn;
                return true;
            }

            var sup = SuperiorFoodDrinkRx.Match(line);
            if (sup.Success)
            {
                string statsEn = sup.Groups[1].Value
                    .Replace("HP Máx", "Max HP")
                    .Replace("MP Máx", "Max MP")
                    .Replace("ATQ", "ATK")
                    .Replace("VEL", "SPD")
                    .Replace("Crít", "Crit")
                    .Replace("Acerto", "Hit");
                string shieldEn = sup.Groups[6].Success
                    ? " · Shield (-" + sup.Groups[6].Value + "% thirst · " + sup.Groups[7].Value + "h)"
                    : "";
                translated = "[Superior Tier — Great Success] " + statsEn
                    + " for " + sup.Groups[2].Value + " min · Heals " + sup.Groups[3].Value
                    + " HP · +" + sup.Groups[4].Value + " Hunger / +" + sup.Groups[5].Value
                    + " Thirst" + shieldEn + ".";
                return true;
            }

            var opal = OpalGemDescRx.Match(line);
            if (opal.Success)
            {
                translated = "Opal Gem T" + opal.Groups[1].Value + ": socketable cosmic harmony. "
                    + opal.Groups[2].Value + " Crit, " + opal.Groups[3].Value + " Res. Elem.";
                return true;
            }

            var petDesc = PetExpandedDescRx.Match(line);
            if (petDesc.Success)
            {
                bool bracketed = petDesc.Groups[1].Success;
                string rawName = bracketed ? petDesc.Groups[1].Value.Trim() : petDesc.Groups[2].Value.Trim();
                string rawPassiveDesc = petDesc.Groups[3].Value.Trim();
                string nameEn = TryTranslateKnownFragmentAllowTrimDot(rawName, out string nEn) ? nEn : rawName;
                string descEn = TryTranslateKnownFragmentAllowTrimDot(rawPassiveDesc, out string dEn) ? dEn : rawPassiveDesc;
                translated = "Cosmic companion that follows the hero across the map at all times. Passive "
                    + (bracketed ? "[" + nameEn + "]" : nameEn) + ": " + descEn;
                return true;
            }

            var petPass = PetPassiveLineRx.Match(line);
            if (petPass.Success)
            {
                bool bracketed = petPass.Groups[1].Success;
                string rawName = bracketed ? petPass.Groups[1].Value.Trim() : petPass.Groups[2].Value.Trim();
                if (TryTranslateKnownFragmentAllowTrimDot(rawName, out string nameEn))
                {
                    if (petPass.Groups[3].Success)
                    {
                        string rawPassiveDesc = petPass.Groups[3].Value.Trim();
                        string descEn = TryTranslateKnownFragmentAllowTrimDot(rawPassiveDesc, out string dEn) ? dEn : rawPassiveDesc;
                        translated = "Passive " + (bracketed ? "[" + nameEn + "]" : nameEn) + ": " + descEn;
                    }
                    else
                    {
                        translated = "Passive " + (bracketed ? "[" + nameEn + "]" : nameEn);
                    }
                    return true;
                }
            }

            var uniqPass = PetUniquePassiveLineRx.Match(line);
            if (uniqPass.Success)
            {
                string prefix = uniqPass.Groups[1].Success ? uniqPass.Groups[1].Value : "";
                string body = uniqPass.Groups[2].Value.Trim();
                if (TryTranslateKnownFragmentAllowTrimDot(body, out string bodyEn))
                {
                    translated = prefix + "Unique Passive: " + bodyEn;
                    return true;
                }
                int colonIdx = body.IndexOf(':');
                if (colonIdx > 0)
                {
                    string left = body.Substring(0, colonIdx).Trim();
                    string right = body.Substring(colonIdx + 1).Trim();
                    if (TryTranslateKnownFragmentAllowTrimDot(left, out string leftEn))
                    {
                        string rightEn = TryTranslateKnownFragmentAllowTrimDot(right, out string rEn) ? rEn : right;
                        translated = prefix + "Unique Passive: " + leftEn + ": " + rightEn;
                        return true;
                    }
                }
            }

            var colonPair = PetColonPairRx.Match(line);
            if (colonPair.Success)
            {
                string left = colonPair.Groups[1].Value.Trim();
                string right = colonPair.Groups[2].Value.Trim();
                if (TryTranslateKnownFragmentAllowTrimDot(left, out string leftEn) &&
                    TryTranslateKnownFragmentAllowTrimDot(right, out string rightEn))
                {
                    translated = leftEn + ": " + rightEn;
                    return true;
                }
            }

            if (!line.EndsWith(".", StringComparison.Ordinal) &&
                ItemFlavorExact.TryGetValue(line + ".", out string withDot))
            {
                translated = withDot.EndsWith(".", StringComparison.Ordinal)
                    ? withDot.Substring(0, withDot.Length - 1)
                    : withDot;
                return true;
            }

            if (TryTranslateArmorSetSummary(line, out translated))
                return true;

            return false;
        }

        private static Dictionary<string, string> _armorSetSummaryPtToEn;

        private static bool TryTranslateArmorSetSummary(string fragment, out string translated)
        {
            if (_armorSetSummaryPtToEn == null)
            {
                var map = new Dictionary<string, string>(StringComparer.Ordinal);
                ArmorWeightClass[] weights = { ArmorWeightClass.Heavy, ArmorWeightClass.Medium, ArmorWeightClass.Light };
                for (int t = 1; t <= 6; t++)
                {
                    for (int wi = 0; wi < weights.Length; wi++)
                    {
                        ArmorSetCatalog.GetThresholds(t, weights[wi], out var p2, out var p3, out var p5);
                        if (p2 != null && !string.IsNullOrEmpty(p2.SummaryPt)) map[p2.SummaryPt] = p2.SummaryEn;
                        if (p3 != null && !string.IsNullOrEmpty(p3.SummaryPt)) map[p3.SummaryPt] = p3.SummaryEn;
                        if (p5 != null && !string.IsNullOrEmpty(p5.SummaryPt)) map[p5.SummaryPt] = p5.SummaryEn;
                    }
                }
                _armorSetSummaryPtToEn = map;
            }
            return _armorSetSummaryPtToEn.TryGetValue(fragment, out translated);
        }

        private static bool TryTranslateKnownFragmentAllowTrimDot(string fragment, out string translated)
        {
            if (string.IsNullOrEmpty(fragment))
            {
                translated = fragment;
                return false;
            }
            string direct = TranslateKnownFragment(fragment);
            if (!string.Equals(direct, fragment, StringComparison.Ordinal))
            {
                translated = direct;
                return true;
            }
            if (!fragment.EndsWith(".", StringComparison.Ordinal))
            {
                string plusDot = fragment + ".";
                string withDot = TranslateKnownFragment(plusDot);
                if (!string.Equals(withDot, plusDot, StringComparison.Ordinal))
                {
                    translated = withDot.EndsWith(".", StringComparison.Ordinal)
                        ? withDot.Substring(0, withDot.Length - 1)
                        : withDot;
                    return true;
                }
            }
            else
            {
                string noDot = fragment.TrimEnd('.');
                string withoutDot = TranslateKnownFragment(noDot);
                if (!string.Equals(withoutDot, noDot, StringComparison.Ordinal))
                {
                    translated = withoutDot.EndsWith(".", StringComparison.Ordinal)
                        ? withoutDot
                        : withoutDot + ".";
                    return true;
                }
            }
            translated = fragment;
            return false;
        }

        private static string TranslateKnownFragment(string fragment)
        {
            if (string.IsNullOrEmpty(fragment)) return fragment;
            if (Exact.TryGetValue(fragment, out string exact)) return exact;
            if (ItemFlavorExact.TryGetValue(fragment, out string flavor)) return flavor;
            if (ItemExact.TryGetValue(fragment, out string item)) return item;
            if (TryTranslateArmorSetSummary(fragment, out string setEn)) return setEn;
            return fragment;
        }
    }
}
