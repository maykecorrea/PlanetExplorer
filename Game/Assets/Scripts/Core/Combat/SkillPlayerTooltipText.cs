using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Textos explicativos das habilidades mostrados ao jogador (tooltip da barra, seletor da barra,
    /// árvore de habilidades, profissões e criação de personagem).
    /// Só troca o texto EXIBIDO: os campos Mechanics/Description originais continuam intactos porque o
    /// combate lê palavras-chave deles (área, cura, entrega, número de golpes, dano dobrado etc.).
    /// </summary>
    public static class SkillPlayerTooltipText
    {
        private readonly struct Entry
        {
            public readonly string Pt;
            public readonly string En;
            public Entry(string pt, string en) { Pt = pt; En = en; }
        }

        private static readonly Dictionary<string, Entry> ById =
            new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase)
            {
            ["suc_rush"] = new Entry("Avança rapidamente contra o alvo e causa dano físico, com chance de empurrá-lo para trás.", "Quickly charges the target and deals physical damage, with a chance to knock it back."),
            ["suc_focus"] = new Entry("Sobrecarrega o próprio núcleo para aumentar o poder de ataque físico em 15%. O bônus pode ser acumulado ao longo da batalha.", "Overloads your core to raise physical attack power by 15%. The bonus can stack throughout the battle."),
            ["suc_shrapnel"] = new Entry("Arremessa um estilhaço à distância que causa dano perfurante e empurra o alvo.", "Throws a shard from a distance that deals piercing damage and knocks the target back."),
            ["suc_first_aid"] = new Entry("Restaura o HP de você ou de um aliado e remove Blefe Óptico, Radiação e Silenciador.", "Restores your HP or an ally's and removes Blind, Poison and Silence."),
            ["suc_magnet_barricade"] = new Entry("Ergue placas magnéticas ao seu redor que reduzem o dano sofrido e repelem com impacto físico os inimigos adjacentes.", "Raises magnetic plates around you that reduce damage taken and repel adjacent enemies with a physical impact."),
            ["suc_adapt_armor"] = new Entry("Ativa uma blindagem modular que reduz em 25% o dano sofrido e torna você imune a empurrões por 3 turnos.", "Activates modular armor that reduces damage taken by 25% and makes you immune to knockback for 3 turns."),
            ["suc_scrap_nova_burst"] = new Entry("Sobrecarrega o reator portátil e explode sucata incandescente em área, causando dano de Fogo e aplicando Queimadura.", "Overloads the portable reactor and bursts burning scrap in an area, dealing Fire damage and inflicting Burn."),
            ["suc_last_stand"] = new Entry("Habilidade suprema de sobrevivência: causa dano colossal, maior quanto mais HP você tiver perdido, e concede Aceleração e Backup Vital.", "Survival ultimate: deals colossal damage, greater the more HP you have lost, and grants Haste and Reraise."),
            ["alq_nanosoro"] = new Entry("Dispara uma cápsula curativa que restaura o HP de um aliado à distância.", "Fires a healing capsule that restores an ally's HP from a distance."),
            ["alq_acid_flask"] = new Entry("Arremessa uma ampola que explode em ácido em cruz, causando dano e aplicando Radiação, que causa dano contínuo.", "Throws a flask that bursts into acid in a cross shape, dealing damage and inflicting Poison, which deals damage over time."),
            ["alq_antitoxin"] = new Entry("Remove todos os efeitos negativos químicos e mentais de um aliado à distância.", "Removes all chemical and mental negative effects from an ally at a distance."),
            ["alq_eter_cell"] = new Entry("Injeta Éter em um aliado, restaurando uma grande quantidade de MP e acelerando seu fluxo mágico.", "Injects Aether into an ally, restoring a large amount of MP and speeding up their magical flow."),
            ["alq_cryo_catalyst"] = new Entry("Arremessa um frasco criogênico que congela o solo em área, causando dano de Gelo e aplicando Lentidão intensa.", "Throws a cryogenic flask that freezes the ground in an area, dealing Ice damage and inflicting a heavy Slow."),
            ["alq_defib"] = new Entry("Revive à distância um aliado caído com 65% do HP e uma barreira vital temporária.", "Revives a fallen ally from a distance with 65% HP and a temporary life barrier."),
            ["alq_mutagen_geyser"] = new Entry("Provoca uma erupção química em área que causa dano ácido severo e aplica Radiação e Blefe Óptico.", "Triggers a chemical eruption in an area that deals severe acid damage and inflicts Poison and Blind."),
            ["alq_panacea_nova"] = new Entry("Habilidade suprema alquímica: restaura 100% do HP e do MP dos aliados em área, remove efeitos negativos e aplica Nanoregeneração e Campo Físico.", "Alchemical ultimate: restores 100% HP and MP to allies in an area, removes negative effects and applies Regen and Protect."),
            ["van_bastion_taunt"] = new Entry("Provoca os inimigos em área, atraindo a atenção deles para você, e aplica Campo Físico em si mesmo.", "Taunts enemies in an area, drawing their attention to you, and applies Protect to yourself."),
            ["van_break_weapon"] = new Entry("Golpe pesado que danifica a arma do alvo, reduzindo seu ataque em 30%.", "Heavy blow that damages the target's weapon, reducing its attack by 30%."),
            ["van_break_armor"] = new Entry("Rompe a blindagem do inimigo, reduzindo sua defesa física em 35% por 3 turnos.", "Breaks the enemy's armor, reducing its physical defense by 35% for 3 turns."),
            ["van_kinetic_brake"] = new Entry("Trava as articulações do inimigo, causando dano e aplicando Desaceleração, que reduz a velocidade dele pela metade.", "Locks the enemy's joints, dealing damage and inflicting Slow, which halves its speed."),
            ["van_aegis_fortress"] = new Entry("Crava o escudo no solo e ergue uma muralha ao redor, concedendo Campo Físico e Campo Arcano aos aliados e atraindo os inimigos.", "Plants the shield in the ground and raises a wall around it, granting Protect and Shell to allies and drawing enemies in."),
            ["van_ether_drain"] = new Entry("Drena 35% do MP do alvo, reduz seu poder mágico e aplica Silenciador, impedindo o uso de magias.", "Drains 35% of the target's MP, lowers its magic power and inflicts Silence, preventing spellcasting."),
            ["van_seismic_cataclysm"] = new Entry("Golpeia o solo com força gravitacional, abrindo fissuras de magma em área que causam alto dano físico, empurram e podem imobilizar os inimigos.", "Strikes the ground with gravitational force, opening magma fissures in an area that deal heavy physical damage, knock back and may immobilize enemies."),
            ["van_titan_slam"] = new Entry("Habilidade suprema da Vanguarda: impacto sísmico em área ampla que causa dano massivo, atordoa e arremessa os inimigos.", "Vanguard ultimate: a wide seismic impact that deals massive damage, stuns and hurls enemies away."),
            ["ati_focused_shot"] = new Entry("Disparo de alta precisão à distância, com 15% a mais de chance de acerto crítico.", "Highly accurate shot from a distance, with 15% increased critical hit chance."),
            ["ati_knee_shot"] = new Entry("Disparo nas pernas do alvo que aplica Âncora Gravitacional, impedindo que ele se mova.", "Shot at the target's legs that inflicts Immobilize, preventing it from moving."),
            ["ati_recoil_vault"] = new Entry("Atira e salta para trás, ganhando distância segura e 20% a mais de chance de esquiva.", "Shoots and leaps backward, gaining safe distance and 20% more evasion."),
            ["ati_armor_pierce"] = new Entry("Dispara um feixe contínuo em linha reta que ignora 45% da defesa física do alvo.", "Fires a continuous beam in a straight line that ignores 45% of the target's physical defense."),
            ["ati_ricochet_salvo"] = new Entry("Dispara três projéteis sônicos que ricocheteiam em até 3 alvos próximos, causando dano perfurante.", "Fires three sonic projectiles that ricochet to up to 3 nearby targets, dealing piercing damage."),
            ["ati_headshot_aim"] = new Entry("Calibra um disparo mortal com 40% a mais de chance de tiro na cabeça, com bônus extra ao atirar de terreno elevado.", "Calibrates a deadly shot with 40% more headshot chance, plus an extra bonus when firing from high ground."),
            ["ati_orbital_rail_prism"] = new Entry("Após uma breve conjuração, dispara do céu um feixe devastador que atinge em linha, espalha ondas de choque e solta relâmpagos em cadeia, podendo atordoar.", "After a short cast, fires a devastating beam from the sky that strikes in a line, spreads shockwaves and releases chain lightning, possibly stunning."),
            ["ati_photon_rain"] = new Entry("Habilidade suprema balística: saraivada orbital sobre uma grande área, com vários acertos críticos.", "Ballistic ultimate: an orbital barrage over a large area with multiple critical hits."),
            ["mon_spin"] = new Entry("Gira o corpo causando dano físico a todos os inimigos adjacentes.", "Spins, dealing physical damage to all adjacent enemies."),
            ["mon_aura"] = new Entry("Lança uma esfera de energia comprimida contra um inimigo à distância.", "Launches a sphere of compressed energy at an enemy from a distance."),
            ["mon_chakra"] = new Entry("Canaliza Éter para restaurar o HP e o MP de você e dos aliados adjacentes.", "Channels Aether to restore HP and MP to you and adjacent allies."),
            ["mon_purif"] = new Entry("Libera uma onda purificadora que remove os efeitos negativos dos aliados adjacentes.", "Releases a purifying wave that removes negative effects from adjacent allies."),
            ["mon_rep"] = new Entry("Desfere uma sequência frenética de 3 a 9 socos, com chance de arremesso em acertos críticos.", "Unleashes a frantic sequence of 3 to 9 punches, with a chance to hurl the target away on critical hits."),
            ["mon_shock"] = new Entry("Libera uma onda de choque em linha reta que causa dano físico massivo e rasga o terreno.", "Releases a shockwave in a straight line that deals massive physical damage and tears up the ground."),
            ["mon_rev"] = new Entry("Libera uma descarga de energia que revive um aliado adjacente caído com 50% do HP.", "Releases an energy surge that revives an adjacent fallen ally with 50% HP."),
            ["mon_doom"] = new Entry("Habilidade suprema do Cibermonge: golpe de palma letal que causa dano colossal e aplica Sentença, que derrota o alvo após uma contagem regressiva.", "Cybermonk ultimate: a lethal palm strike that deals colossal damage and inflicts Doom, which defeats the target after a countdown."),
            ["saq_backstab"] = new Entry("Ataque preciso que causa dano massivo, com 60% de bônus ao atingir o alvo pelas costas ou pelo flanco.", "Precise attack that deals massive damage, with a 60% bonus when striking from behind or the flank."),
            ["saq_steal_gold"] = new Entry("Rouba créditos e Pó de Estrela do alvo e drena parte da experiência dele.", "Steals credits and Star Dust from the target and drains part of its experience."),
            ["saq_smoke_dash"] = new Entry("Desaparece numa cortina de fumaça, ganhando Camuflagem e podendo se reposicionar. Enquanto camuflado, os inimigos ignoram você.", "Vanishes in a smoke screen, gaining Invisibility and the chance to reposition. While invisible, enemies ignore you."),
            ["saq_steal_gear"] = new Entry("Arranca um item ou equipamento do inimigo, enfraquecendo-o na hora.", "Rips an item or piece of equipment from the enemy, weakening it immediately."),
            ["saq_mirage_feint"] = new Entry("Avança deixando uma pós-imagem que ataca o flanco do alvo com alta chance de crítico e concede Camuflagem por um breve período.", "Dashes forward leaving an afterimage that strikes the target's flank with high critical chance, and grants brief Invisibility."),
            ["saq_charm"] = new Entry("Aplica Sedução Neural, fazendo o inimigo lutar ao lado do seu grupo por um tempo.", "Inflicts Charm, making the enemy fight alongside your party for a while."),
            ["saq_vault_breaker"] = new Entry("Abre uma fenda espacial que atravessa a guarda do inimigo com um corte que ignora 40% da defesa e rouba créditos extras.", "Opens a spatial rift that slips past the enemy's guard with a slash that ignores 40% of its defense and steals extra credits."),
            ["saq_phantom_heist"] = new Entry("Habilidade suprema do Saqueador: desfere 4 golpes fantasma instantâneos, rouba efeitos positivos do alvo e saqueia itens raros.", "Thief ultimate: lands 4 instant phantom strikes, steals the target's positive effects and plunders rare loot."),
            ["lum_restore"] = new Entry("Cura o HP dos aliados em cruz com energia solar purificadora.", "Heals the HP of allies in a cross shape with purifying solar energy."),
            ["lum_regen"] = new Entry("Aplica Nanoregeneração nos aliados em cruz, que recuperam HP ao longo do tempo.", "Applies Regen to allies in a cross shape, letting them recover HP over time."),
            ["lum_protect"] = new Entry("Aplica Campo Físico nos aliados em cruz, reduzindo em 33% o dano físico que eles recebem.", "Applies Protect to allies in a cross shape, reducing the physical damage they take by 33%."),
            ["lum_shell"] = new Entry("Aplica Campo Arcano nos aliados em cruz, reduzindo em 33% o dano mágico que eles recebem.", "Applies Shell to allies in a cross shape, reducing the magical damage they take by 33%."),
            ["lum_purify"] = new Entry("Remove todos os efeitos negativos dos aliados em área.", "Removes all negative effects from allies in an area."),
            ["lum_sol_retrogrado"] = new Entry("Após uma breve conjuração, acende um pequeno sol invertido: por 3 segundos, o dano sofrido pelos aliados em área é devolvido como cura com Nanoregeneração, e o brilho cega os inimigos na borda.", "After a short cast, lights a small reversed sun: for 3 seconds, damage taken by allies in the area is returned as healing with Regen, and the glow blinds enemies at the edge."),
            ["lum_resurrect"] = new Entry("Revive um aliado com 100% do HP, aplica Backup Vital e destrói inimigos infectados por Necro-Vírus.", "Revives an ally with 100% HP, applies Reraise and destroys enemies infected with Undead."),
            ["lum_holy"] = new Entry("Habilidade suprema do Luminar: causa dano mágico colossal de Luz sagrada a um alvo e aos inimigos em cruz ao redor dele.", "Luminar ultimate: deals colossal holy Light damage to one target and to enemies in a cross around it."),
            ["arc_fire"] = new Entry("Explosão de plasma que causa dano mágico de Fogo aos inimigos em cruz, com chance de aplicar Queimadura.", "Plasma blast that deals magical Fire damage to enemies in a cross shape, with a chance to inflict Burn."),
            ["arc_bliz"] = new Entry("Lança de gelo que causa dano mágico de Gelo aos inimigos em cruz e reduz a velocidade deles.", "Ice lance that deals magical Ice damage to enemies in a cross shape and reduces their speed."),
            ["arc_thun"] = new Entry("Descarga elétrica que causa dano de Raio aos inimigos em área, com 30% a mais de dano contra inimigos na água.", "Electric discharge that deals Lightning damage to enemies in an area, with 30% more damage against enemies standing in water."),
            ["arc_pois"] = new Entry("Espalha uma nuvem tóxica em cruz que aplica Radiação e causa dano contínuo.", "Spreads a toxic cloud in a cross shape that inflicts Poison and deals damage over time."),
            ["arc_toad"] = new Entry("Transforma o alvo em um pequeno anfíbio mutante, impedindo que ele use habilidades.", "Transforms the target into a small mutant amphibian, preventing it from using skills."),
            ["arc_death"] = new Entry("Causa dano sombrio altíssimo, com chance de derrotar o alvo instantaneamente.", "Deals extremely high dark damage, with a chance to defeat the target instantly."),
            ["arc_antimatter_collapse"] = new Entry("Após uma breve conjuração, comprime uma microestrela sobre a área, que explode três vezes causando dano cataclísmico e aplicando Queimadura, Lentidão e descargas elétricas em cadeia.", "After a short cast, compresses a microstar over the area, which explodes three times dealing cataclysmic damage and inflicting Burn, Slow and chain lightning."),
            ["arc_flare"] = new Entry("Habilidade suprema arcana: explosão colossal de energia pura que ignora 30% da defesa mágica do alvo.", "Arcane ultimate: a colossal blast of pure energy that ignores 30% of the target's magic defense."),
            ["psi_blind"] = new Entry("Causa dano psíquico à distância e aplica Blefe Óptico, reduzindo em 50% a precisão física do alvo.", "Deals psychic damage from a distance and inflicts Blind, reducing the target's physical accuracy by 50%."),
            ["psi_silence"] = new Entry("Aplica Silenciador, impedindo que o alvo use magias e habilidades vocais.", "Inflicts Silence, preventing the target from using spells and vocal skills."),
            ["psi_drain"] = new Entry("Drena 25% do HP e do MP do alvo e transfere para você.", "Drains 25% of the target's HP and MP and transfers it to you."),
            ["psi_confuse"] = new Entry("Aplica Curto-Circuito, fazendo o inimigo atacar aliados aleatoriamente.", "Inflicts Confuse, making the enemy attack random allies."),
            ["psi_resonance_shatter"] = new Entry("Emite anéis psíquicos em área que causam dano cósmico, detonam marcas mentais e aplicam Silenciador.", "Emits psychic rings in an area that deal cosmic damage, detonate mental marks and inflict Silence."),
            ["psi_atheist"] = new Entry("Aplica Corte de Sinal, zerando a sintonia mágica do alvo e anulando seus efeitos mágicos positivos.", "Inflicts Atheist, reducing the target's magical attunement to zero and nullifying its positive magic effects."),
            ["psi_astral_singularity"] = new Entry("Cria um vórtice gravitacional em área que puxa os inimigos, drena o Éter deles e causa dano sombrio intenso.", "Creates a gravitational vortex in an area that pulls enemies in, drains their Aether and deals intense dark damage."),
            ["psi_petrify"] = new Entry("Habilidade suprema psiônica: causa dano severo e transforma os inimigos em estátuas de quartzo, deixando-os inertes.", "Psionic ultimate: deals severe damage and turns enemies into quartz statues, leaving them inert."),
            ["cro_haste"] = new Entry("Aplica Aceleração nos aliados em área, aumentando em 50% a velocidade deles.", "Applies Haste to allies in an area, increasing their speed by 50%."),
            ["cro_slow"] = new Entry("Causa dano temporal aos inimigos em cruz e aplica Desaceleração, reduzindo a velocidade deles pela metade.", "Deals temporal damage to enemies in a cross shape and inflicts Slow, halving their speed."),
            ["cro_float"] = new Entry("Aplica Antigravidade, fazendo o alvo flutuar acima do chão: ele fica imune a ataques terrestres e a dano de queda e pode escalar qualquer paredão.", "Applies Float, making the target hover above the ground: it becomes immune to earth attacks and fall damage and can climb any cliff."),
            ["cro_reflect"] = new Entry("Aplica Espelho de Fase, que rebate a próxima magia lançada contra o alvo.", "Applies Reflect, which bounces back the next spell cast at the target."),
            ["cro_time_barrier"] = new Entry("Ergue uma barreira temporal ao redor dos aliados, concedendo Campo Arcano e acelerando a recarga das habilidades de quem está perto.", "Raises a temporal barrier around allies, granting Shell and speeding up the skill cooldowns of those nearby."),
            ["cro_gravity"] = new Entry("Cria uma singularidade que arranca 35% do HP máximo dos inimigos em área.", "Creates a singularity that rips away 35% of the maximum HP of enemies in an area."),
            ["cro_gravity_inversion"] = new Entry("Após uma breve conjuração, inverte a gravidade em área, ergue os inimigos no ar e depois os esmaga contra o solo, causando dano e atordoando.", "After a short cast, inverts gravity in an area, lifts enemies into the air and then slams them into the ground, dealing damage and stunning them."),
            ["cro_meteor"] = new Entry("Habilidade suprema do Cronomante: bombardeio cósmico colossal sobre uma área gigante, que pode atordoar os inimigos.", "Chronomancer ultimate: a colossal cosmic bombardment over a huge area that may stun enemies."),
            ["ter_tectonic"] = new Entry("Faz brotar basalto cristalino em cruz, causando dano, com chance de aplicar Âncora Gravitacional e impedir o movimento do alvo.", "Erupts crystalline basalt in a cross shape, dealing damage, with a chance to inflict Immobilize and stop the target from moving."),
            ["ter_tidal"] = new Entry("Lança uma onda em área que causa dano de Água e aplica Lentidão nos alvos.", "Sends a wave across an area that deals Water damage and inflicts Slow on targets."),
            ["ter_spore_mist"] = new Entry("Espalha esporos em cruz que aplicam Radiação ou Hibernação nos inimigos.", "Spreads spores in a cross shape that inflict Poison or Sleep on enemies."),
            ["ter_solar_wind"] = new Entry("Dispara uma rajada térmica em linha que causa dano de Fogo, aplica Queimadura e empurra os inimigos.", "Fires a thermal gust in a line that deals Fire damage, inflicts Burn and knocks enemies back."),
            ["ter_magma_vent"] = new Entry("Rompe um bolsão vulcânico sob o alvo, lançando um gêiser de magma em área que causa dano de Fogo severo e aplica Queimadura.", "Bursts a volcanic pocket beneath the target, sending a magma geyser across an area that deals severe Fire damage and inflicts Burn."),
            ["ter_cryo_bloom"] = new Entry("Explode flores de gelo em área ampla, causando dano de Gelo e congelando os alvos em Estase.", "Bursts ice blossoms over a wide area, dealing Ice damage and freezing targets in Stop."),
            ["ter_zero_g_crystal_bloom"] = new Entry("Após uma breve conjuração, ergue cristais em gravidade zero: cura os aliados dentro do santuário e empala os inimigos suspensos no ar com dano de Gelo, podendo imobilizá-los.", "After a short cast, raises crystals in zero gravity: heals allies inside the sanctuary and impales enemies suspended in the air with Ice damage, possibly immobilizing them."),
            ["ter_planet_pulse"] = new Entry("Habilidade suprema do Terraformador: desperta o núcleo do planeta, causando dano colossal de vários elementos e podendo atordoar.", "Terraformer's ultimate: awakens the planet's core, dealing colossal multi-element damage and possibly stunning."),
            ["lan_thrust"] = new Entry("Estocada em linha reta à frente que perfura parte da armadura do alvo.", "Thrust straight ahead that pierces part of the target's armor."),
            ["lan_low_jump"] = new Entry("Salto rápido até o alvo, ignorando obstáculos e diferenças de altura.", "Quick leap to the target, ignoring obstacles and height differences."),
            ["lan_sky_pierce"] = new Entry("Golpe ascendente que causa 50% a mais de dano contra inimigos voadores ou sob Antigravidade.", "Upward strike that deals 50% more damage to flying enemies or enemies under Float."),
            ["lan_mach_sweep"] = new Entry("Gira a lança em 360 graus em velocidade supersônica, causando dano e arremessando todos os inimigos ao redor.", "Spins the lance 360 degrees at supersonic speed, dealing damage and hurling away all surrounding enemies."),
            ["lan_sonic_dive"] = new Entry("Mergulha do ar em velocidade supersônica, liberando ondas de choque em cone à frente que causam dano físico, empurram e podem deixar os inimigos lentos.", "Dives from the air at supersonic speed, releasing shockwaves in a cone ahead that deal physical damage, knock back and may slow enemies."),
            ["lan_orbital_drop"] = new Entry("Salta para fora do campo, ficando imune, e cai de grande altura sobre o alvo, causando 1,8 vez o dano normal e podendo atordoar.", "Leaps out of the field, becoming immune, and drops from great height onto the target, dealing 1.8 times normal damage and possibly stunning."),
            ["lan_hypervelocity_lance"] = new Entry("Investe em linha reta em velocidade extrema, atravessando os alvos com dano perfurante massivo.", "Charges in a straight line at extreme speed, piercing through targets with massive piercing damage."),
            ["lan_meteor_lance"] = new Entry("Habilidade suprema do Lançador Orbital: mergulha do céu em chamas e abre uma cratera em área ampla, causando dano de Fogo e podendo aplicar Queimadura.", "Orbital Lancer ultimate: dives from the sky in flames and opens a crater over a wide area, dealing Fire damage and possibly inflicting Burn."),
            ["emi_inspire"] = new Entry("Aumenta a determinação e o ataque dos aliados em área.", "Raises the bravery and attack of allies in an area."),
            ["emi_intimidate"] = new Entry("Reduz a determinação e a defesa física dos inimigos em cruz.", "Lowers the bravery and physical defense of enemies in a cross shape."),
            ["emi_attune"] = new Entry("Eleva ao máximo a sintonia mágica do alvo, aumentando o dano e a cura mágica que ele causa e recebe.", "Maximizes the target's magical attunement, boosting the magic damage and healing it deals and receives."),
            ["emi_alpha_sleep"] = new Entry("Emite uma frequência hipnótica que coloca em Hibernação os inimigos em cruz.", "Emits a hypnotic frequency that puts enemies in a cross shape to Sleep."),
            ["emi_harmonic_decree"] = new Entry("Dispara anéis sonoros em área que causam dano cósmico e aplicam Presságio, reduzindo em 25% as defesas dos inimigos.", "Fires sonic rings in an area that deal cosmic damage and inflict Omen, reducing enemy defenses by 25%."),
            ["emi_provoke_fury"] = new Entry("Aplica Fúria Neural, fazendo o alvo perder o controle e atacar sem estratégia, o que é especialmente eficaz contra magos e curandeiros.", "Inflicts Berserk, making the target lose control and attack without strategy, which is especially effective against mages and healers."),
            ["emi_sovereign_aegis"] = new Entry("Projeta uma cúpula sonora ao redor, concedendo Campo Físico e Campo Arcano aos aliados e anulando o Silenciador de quem está perto.", "Projects a sonic dome around you, granting Protect and Shell to allies and nullifying Silence on those nearby."),
            ["emi_verdict_doom"] = new Entry("Habilidade suprema do Emissário: decreto sonoro em área que causa dano massivo e aplica Sentença, que derrota o alvo após uma contagem regressiva.", "Emissary ultimate: a sonic decree in an area that deals massive damage and inflicts Doom, which defeats the target after a countdown."),
            ["inv_valkyrie_cryo"] = new Entry("Invoca a Valkíria Crio, que causa dano de Gelo em uma grande área sem ferir aliados e aplica Lentidão.", "Summons the Cryo Valkyrie, which deals Ice damage over a large area without harming allies and inflicts Slow."),
            ["inv_archon_volt"] = new Entry("Invoca o Arquiteto Voltaico, que causa dano de Raio em uma grande área, com 30% a mais de dano contra inimigos na água.", "Summons the Voltaic Architect, which deals Lightning damage over a large area, with 30% more damage against enemies in water."),
            ["inv_titan_solar"] = new Entry("Invoca o Titã Solar, que causa dano de Fogo em uma grande área e aplica Queimadura.", "Summons the Solar Titan, which deals Fire damage over a large area and inflicts Burn."),
            ["inv_aegis_prism"] = new Entry("Invocação defensiva que aplica Campo Físico, Campo Arcano e Espelho de Fase em todo o grupo.", "Defensive summon that applies Protect, Shell and Reflect to the whole party."),
            ["inv_colossus_earth"] = new Entry("Invoca o Colosso Tectônico, que causa dano massivo, quebra defesas e aplica Atordoamento.", "Summons the Tectonic Colossus, which deals massive damage, breaks defenses and inflicts Stun."),
            ["inv_leviathan"] = new Entry("Invoca o Leviatã Abissal, que inunda a arena com dano oceânico colossal e pode deixar os inimigos lentos.", "Summons the Abyssal Leviathan, which floods the arena with colossal ocean damage and may slow enemies."),
            ["inv_phoenix"] = new Entry("Invoca a Fênix Estelar, que revive todos os aliados caídos em área e causa dano massivo de Fogo e Luz.", "Summons the Stellar Phoenix, which revives all fallen allies in an area and deals massive Fire and Light damage."),
            ["inv_bahamut"] = new Entry("Habilidade suprema de invocação: o Dragão de Nébulas dispara um Mega-Fulgor cósmico que devasta a arena inteira sem ferir aliados.", "Summoning ultimate: the Nebula Dragon unleashes a cosmic Mega Flare that devastates the entire arena without harming allies."),
            ["ron_ashura"] = new Entry("Desfere um corte mágico instantâneo em todos os inimigos ao seu redor.", "Delivers an instant magical slash to all enemies around you."),
            ["ron_murasame"] = new Entry("Faz cair uma chuva curativa que restaura o HP dos aliados ao seu redor.", "Calls down a healing rain that restores the HP of allies around you."),
            ["ron_kiyomori"] = new Entry("Assume uma postura defensiva que aplica Campo Físico e Campo Arcano em você e nos aliados ao redor.", "Takes a defensive stance that applies Protect and Shell to you and nearby allies."),
            ["ron_kiku"] = new Entry("Desfere um corte mágico perfurante em linha reta a longa distância.", "Delivers a piercing magical slash in a straight line over a long distance."),
            ["ron_cryo_iaido"] = new Entry("Desembainha a lâmina num corte congelante em leque à frente, causando dano de Gelo e aplicando Lentidão.", "Draws the blade in a freezing slash across a frontal arc, dealing Ice damage and inflicting Slow."),
            ["ron_muramasa"] = new Entry("Libera uma onda amaldiçoada em área que causa dano alto e pode aplicar Curto-Circuito ou Sentença.", "Releases a cursed wave in an area that deals heavy damage and may inflict Confuse or Doom."),
            ["ron_phantom_zanshin"] = new Entry("Concentra a postura e desfere 3 cortes fantasma sucessivos que atravessam o inimigo, com alta chance de crítico.", "Focuses your stance and delivers 3 successive phantom slashes that pass through the enemy, with high critical chance."),
            ["ron_masamune"] = new Entry("Habilidade suprema do Ronin: concede Aceleração e Nanoregeneração aos aliados em área e libera um corte cristalino supremo.", "Ronin ultimate: grants Haste and Regen to allies in an area and unleashes a supreme crystalline slash."),
            ["esp_shuriken"] = new Entry("Arremessa um disco de plasma ultrarrápido à distância; o dano aumenta com a sua Velocidade.", "Throws an ultrafast plasma disc from a distance; damage increases with your Speed."),
            ["esp_venom_blade"] = new Entry("Desfere dois cortes rápidos que aplicam Radiação e Blefe Óptico.", "Delivers two quick slashes that inflict Poison and Blind."),
            ["esp_grenade"] = new Entry("Lança uma granada que explode em cruz, causando dano e cegando os inimigos.", "Throws a grenade that explodes in a cross shape, dealing damage and blinding enemies."),
            ["esp_utsusemi"] = new Entry("Cria 3 sombras ilusórias que anulam os próximos ataques físicos diretos contra você.", "Creates 3 illusory shadows that negate the next direct physical attacks against you."),
            ["esp_phase_decoy_slash"] = new Entry("Avança deixando um clone que desfere dois cortes sincronizados pelas costas do alvo, com dano físico crítico.", "Advances leaving a clone that delivers two synchronized slashes to the target's back, dealing critical physical damage."),
            ["esp_shadow_step"] = new Entry("Teleporta instantaneamente para trás do alvo e ataca com acerto crítico garantido.", "Instantly teleports behind the target and strikes with a guaranteed critical hit."),
            ["esp_wormhole_ambush"] = new Entry("Após uma breve conjuração, abre um portal atrás do inimigo mais distante e lança uma onda de lâminas pelas costas dele, com acerto crítico garantido e chance de cegar.", "After a short cast, opens a portal behind the farthest enemy and sends a wave of blades into its back, with a guaranteed critical hit and a chance to blind."),
            ["esp_phase_barrage"] = new Entry("Habilidade suprema do Espectro: chuva de lâminas dimensionais em área, com altíssima chance de crítico.", "Specter ultimate: a rain of dimensional blades over an area, with very high critical chance."),
            ["ora_chrono_dart"] = new Entry("Causa dano Cósmico e aplica Desaceleração. Se o alvo já estiver lento, ele fica congelado em Estase por vários turnos.", "Deals Cosmic damage and inflicts Slow. If the target is already slowed, it is frozen in Stop for several turns."),
            ["ora_echo_cast"] = new Entry("Ataque temporal que atinge duas vezes: um impacto imediato e um segundo pulso que causa 50% do dano.", "Temporal attack that hits twice: an immediate impact and a second pulse that deals 50% damage."),
            ["ora_time_dilation"] = new Entry("Causa dano Cósmico aos inimigos em cruz, atrasa a vez deles e aplica Desaceleração, ou Estase se já estiverem lentos.", "Deals Cosmic damage to enemies in a cross shape, delays their turn and inflicts Slow, or Stop if they are already slowed."),
            ["ora_stasis_prison"] = new Entry("Causa dano temporal e prende o inimigo em Estase absoluta por 3 turnos (20 segundos), impedindo qualquer ação.", "Deals temporal damage and traps the enemy in absolute Stop for 3 turns (20 seconds), preventing any action."),
            ["ora_accelerate_pulse"] = new Entry("Adianta a vez de um aliado, aumentando em 65% sua barra de ação, aplica Aceleração e zera a recarga das habilidades dele.", "Advances an ally's turn, increasing their action gauge by 65%, applies Haste and resets the cooldown of their skills."),
            ["ora_chrono_rewind_strike"] = new Entry("Após uma breve conjuração, desacelera o tempo numa área e marca os inimigos por 2,2 segundos; depois, todo o dano acumulado explode de uma vez sobre eles.", "After a short cast, slows time in an area and marks enemies for 2.2 seconds; then all accumulated damage explodes on them at once."),
            ["ora_rollback"] = new Entry("Grava o estado atual de um aliado (HP, MP, posição e recargas). Se ele cair enquanto o efeito durar, volta no tempo como estava, e todo o dano que causou aos inimigos é mantido.", "Records an ally's current state (HP, MP, position and cooldowns). If they fall while the effect lasts, they rewind to that state, and all damage they dealt to enemies is kept."),
            ["ora_temporal_collapse"] = new Entry("Habilidade suprema em área: causa dano Cósmico massivo, dobrado contra alvos lentos ou em Estase, e prolonga a Estase em 2 turnos.", "Area ultimate: deals massive Cosmic damage, doubled against slowed or stopped targets, and extends Stop by 2 turns."),
            ["sin_vital_pulse"] = new Entry("Canção que alcança todos os aliados no mapa e restaura o HP deles continuamente.", "Song that reaches all allies on the map and continuously restores their HP."),
            ["sin_ether_wave"] = new Entry("Melodia que alcança toda a equipe e restaura o MP de todos.", "Melody that reaches the whole party and restores everyone's MP."),
            ["sin_tempo_rhythm"] = new Entry("Acelera o ritmo do grupo, concedendo Aceleração e 15% a mais de velocidade de ataque.", "Speeds up the party's rhythm, granting Haste and 15% more attack speed."),
            ["sin_resonance_atk"] = new Entry("Aumenta em 25% o ataque físico e mágico de todos os aliados por 3 turnos.", "Increases the physical and magical attack of all allies by 25% for 3 turns."),
            ["sin_sonic_crescendo"] = new Entry("Toca um acorde amplificado em área que causa dano sonoro e aplica Blefe Óptico nos inimigos próximos.", "Plays an amplified chord over an area that deals sonic damage and inflicts Blind on nearby enemies."),
            ["sin_barrier_chord"] = new Entry("Projeta uma cúpula harmônica que concede Campo Físico e Campo Arcano a todo o grupo, em qualquer lugar do mapa.", "Projects a harmonic dome that grants Protect and Shell to the whole party, anywhere on the map."),
            ["sin_celestial_choir"] = new Entry("Restaura o HP de todos os aliados no mapa e concede Nanoregeneração e Super-Sintonia.", "Restores the HP of all allies on the map and grants Regen and Faith."),
            ["sin_cosmic_symphony"] = new Entry("Habilidade suprema do Sintetizador: cura todo o grupo, concede Aceleração, Super-Sintonia e Nanoregeneração e adiciona 300 TP a todos.", "Synthesizer ultimate: heals the whole party, grants Haste, Faith and Regen and adds 300 TP to everyone."),
            ["tec_siphon_dance"] = new Entry("Dança que causa dano sombrio a todos os inimigos no mapa e drena HP deles.", "Dance that deals dark damage to all enemies on the map and drains their HP."),
            ["tec_slow_waltz"] = new Entry("Aplica Desaceleração em todos os inimigos no mapa, reduzindo a velocidade deles.", "Inflicts Slow on all enemies on the map, reducing their speed."),
            ["tec_weaken_step"] = new Entry("Reduz ao mesmo tempo o ataque e a defesa de todos os inimigos.", "Reduces both the attack and defense of all enemies at once."),
            ["tec_chaos_ribbon"] = new Entry("Aplica um efeito mental negativo aleatório nos inimigos: Blefe Óptico, Silenciador ou Curto-Circuito.", "Inflicts a random negative mental effect on enemies: Blind, Silence or Confuse."),
            ["tec_prism_pirouette"] = new Entry("Gira lançando feixes de luz em linha que cortam as defesas inimigas, causam dano cósmico e aplicam Blefe Óptico.", "Spins while casting light beams in a line that cut enemy defenses, deal cosmic damage and inflict Blind."),
            ["tec_cycle_reset"] = new Entry("Zera a barra de ação dos inimigos em área e remove os efeitos positivos deles.", "Resets the action gauge of enemies in an area and removes their positive effects."),
            ["tec_tidal_veil"] = new Entry("Lança uma onda sombria e aquática que varre todos os inimigos, causando dano e aplicando Lentidão severa.", "Sends a dark, watery wave that sweeps all enemies, dealing damage and inflicting a severe Slow."),
            ["tec_entropy_dance"] = new Entry("Habilidade suprema da Tecelã: tempestade de luz sobre todos os inimigos que causa dano massivo e pode aplicar Lentidão, Silenciador e Sentença.", "Weaver ultimate: a storm of light over all enemies that deals massive damage and may inflict Slow, Silence and Doom."),
            ["hol_mimic"] = new Entry("Repete automaticamente a última ação de um aliado, gastando menos Éter.", "Automatically repeats an ally's last action, spending less Aether."),
            ["hol_decoy"] = new Entry("Projeta uma cópia luminosa que atrai e absorve ataques inimigos.", "Projects a luminous copy that draws and absorbs enemy attacks."),
            ["hol_prism_beam"] = new Entry("Dispara um feixe de luz que ricocheteia em até 3 alvos próximos.", "Fires a light beam that ricochets to up to 3 nearby targets."),
            ["hol_phase_swap"] = new Entry("Troca instantaneamente de posição com um aliado ou inimigo.", "Instantly swaps positions with an ally or enemy."),
            ["hol_hardlight_bulwark"] = new Entry("Materializa uma barreira ao redor, concedendo Campo Físico e Campo Arcano aos aliados e refletindo projéteis.", "Materializes a barrier around you, granting Protect and Shell to allies and reflecting projectiles."),
            ["hol_mirror_shield"] = new Entry("Envolve o grupo em espelhos de luz, aplicando Espelho de Fase e aumentando a chance de esquivar de magias.", "Surrounds the party with mirrors of light, applying Reflect and increasing the chance to evade spells."),
            ["hol_prism_refraction"] = new Entry("Após uma breve conjuração, posiciona 3 prismas que refletem um feixe de luz até o alvo, causando 3 impactos e aplicando Curto-Circuito e Blefe Óptico.", "After a short cast, places 3 prisms that reflect a light beam to the target, causing 3 impacts and inflicting Confuse and Blind."),
            ["hol_singularity_clone"] = new Entry("Habilidade suprema holográfica: invoca 2 clones que repetem todas as suas ações com 100% do poder.", "Holographic ultimate: summons 2 clones that repeat all your actions at 100% power."),
            ["cav_sang"] = new Entry("Golpe à distância curta que causa dano físico alto e converte 100% do dano causado em HP para você.", "Short-range strike that deals heavy physical damage and converts 100% of the damage dealt into HP for you."),
            ["cav_abis"] = new Entry("Golpe à distância curta que causa dano ao MP do inimigo, drenando o Éter dele.", "Short-range strike that damages the enemy's MP, draining its Aether."),
            ["cav_armor_pact"] = new Entry("Sacrifica 15% do seu HP para ganhar 40% a mais de ataque e uma blindagem sombria por 3 turnos.", "Sacrifices 15% of your HP to gain 40% more attack and dark armor for 3 turns."),
            ["cav_rupt"] = new Entry("Golpe à distância curta que causa dano físico altíssimo, com chance de prender o alvo em Estase.", "Short-range strike that deals extremely high physical damage, with a chance to trap the target in Stop."),
            ["cav_abyssal_crescent"] = new Entry("Desfere um corte crescente à frente que abre uma fenda espacial, converte 30% do dano em HP e aplica Lentidão gravitacional.", "Delivers a crescent slash ahead that opens a spatial rift, converts 30% of the damage into HP and inflicts a gravitational Slow."),
            ["cav_onda"] = new Entry("Consome 20% do seu HP para causar dano massivo de matéria escura em linha.", "Consumes 20% of your HP to deal massive dark matter damage in a line."),
            ["cav_singularity_fold"] = new Entry("Após uma breve conjuração, abre um vórtice gravitacional em área que desvia projéteis, puxa os inimigos para o centro e explode numa onda de choque.", "After a short cast, opens a gravitational vortex in an area that bends projectiles, pulls enemies to the center and explodes in a shockwave."),
            ["cav_colap"] = new Entry("Habilidade suprema do Cavaleiro do Vazio: consome 30% do seu HP para causar dano colossal a todos ao redor e aplicar Sentença.", "Void Knight ultimate: consumes 30% of your HP to deal colossal damage to everyone around you and inflict Doom."),
            ["nuc_omni_strike"] = new Entry("Ataque que combina dano físico e mágico, usando o maior atributo do personagem.", "Attack that combines physical and magical damage, using the character's highest attribute."),
            ["nuc_stellar_pulse"] = new Entry("Libera uma onda estelar em cruz que causa dano cósmico aos inimigos e cura os aliados próximos.", "Releases a stellar wave in a cross shape that deals cosmic damage to enemies and heals nearby allies."),
            ["nuc_zero_armor"] = new Entry("Ativa Campo Físico, Campo Arcano e imunidade a efeitos negativos por 3 turnos.", "Activates Protect, Shell and immunity to negative effects for 3 turns."),
            ["nuc_equinox"] = new Entry("Equilibra o HP e o MP do grupo e causa dano simultâneo de Luz e Sombra.", "Balances the party's HP and MP and deals simultaneous Light and Shadow damage."),
            ["nuc_celestial_ascension"] = new Entry("Abre asas de luz ao redor, restaurando o HP dos aliados, removendo efeitos negativos e concedendo Super-Sintonia e Aceleração.", "Spreads wings of light around you, restoring allies' HP, removing negative effects and granting Faith and Haste."),
            ["nuc_star_forge"] = new Entry("Sobrecarga divina que aumenta em 35% todos os atributos e em 25% o dano de combos encadeados por 4 turnos.", "Divine overload that increases all attributes by 35% and chained combo damage by 25% for 4 turns."),
            ["nuc_antimatter_orbit"] = new Entry("Condensa microestrelas em área que colapsam causando dano cósmico massivo e aplicando Presságio, que reduz as defesas inimigas.", "Condenses microstars in an area that collapse, dealing massive cosmic damage and inflicting Omen, which lowers enemy defenses."),
            ["nuc_big_bang"] = new Entry("Habilidade suprema do Núcleo Primordial: explosão de criação estelar que atinge a arena inteira e ignora 50% das defesas inimigas.", "Primordial Core ultimate: a stellar creation blast that hits the entire arena and ignores 50% of enemy defenses."),
            ["leg_pal_stasis"] = new Entry("Causa dano físico massivo aos inimigos em cruz e os prende em Estase.", "Deals massive physical damage to enemies in a cross shape and traps them in Stop."),
            ["leg_pal_split"] = new Entry("Causa dano físico alto à distância e aplica Sentença, que derrota o alvo após uma contagem regressiva.", "Deals heavy physical damage at a distance and inflicts Doom, which defeats the target after a countdown."),
            ["leg_pal_crush"] = new Entry("Causa dano físico alto, com chance de derrotar o alvo instantaneamente.", "Deals heavy physical damage, with a chance to defeat the target instantly."),
            ["leg_pal_solar_bastion"] = new Entry("Ergue uma barreira de luz sagrada ao redor, concedendo Campo Físico e Campo Arcano aos aliados e restaurando o HP de quem está perto.", "Raises a barrier of holy light around you, granting Protect and Shell to allies and restoring the HP of those nearby."),
            ["leg_pal_light"] = new Entry("Causa dano altíssimo aos inimigos em cruz e aplica Silenciador.", "Deals extremely high damage to enemies in a cross shape and inflicts Silence."),
            ["leg_pal_seraph_ascension"] = new Entry("Abre asas de luz em área, causando dano sagrado massivo, curando os aliados e aplicando Backup Vital.", "Spreads wings of light over an area, dealing massive holy damage, healing allies and applying Reraise."),
            ["leg_pal_nova"] = new Entry("Habilidade suprema lendária: causa dano colossal em linha, aplica Curto-Circuito nos inimigos e cura os aliados.", "Legendary ultimate: deals colossal damage in a line, inflicts Confuse on enemies and heals allies."),
            ["leg_orl_solar_cleave"] = new Entry("Corte solar veloz que atinge os inimigos em cruz.", "Swift solar slash that hits enemies in a cross shape."),
            ["leg_orl_void_siphon"] = new Entry("Corte sombrio que converte 100% do dano causado em HP e MP para você.", "Dark slash that converts 100% of the damage dealt into HP and MP for you."),
            ["leg_orl_phantom_iaido"] = new Entry("Avança em velocidade extrema deixando 3 pós-imagens que golpeiam juntas, causando dano físico e elétrico perfurante.", "Dashes at extreme speed leaving 3 afterimages that strike together, dealing piercing physical and electric damage."),
            ["leg_orl_armor_shatter"] = new Entry("Impacto em linha que estilhaça as defesas inimigas, reduzindo em 40% a defesa física e mágica.", "Line impact that shatters enemy defenses, reducing physical and magical defense by 40%."),
            ["leg_orl_rift_dominion"] = new Entry("Corte dimensional em cone à frente que atravessa escudos, causa dano alto e aplica Silenciador.", "Dimensional slash in a cone ahead that passes through shields, deals heavy damage and inflicts Silence."),
            ["leg_orl_trinity_blade"] = new Entry("Habilidade suprema lendária: combina três lâminas em 3 golpes devastadores, podendo atordoar o alvo.", "Legendary ultimate: combines three blades into 3 devastating strikes, possibly stunning the target."),
            ["leg_mus_leg"] = new Entry("Disparo à longa distância que aplica Âncora Gravitacional, impedindo o alvo de se mover.", "Long-range shot that inflicts Immobilize, preventing the target from moving."),
            ["leg_mus_arm"] = new Entry("Disparo à longa distância que aplica Travamento Motor, impedindo o alvo de atacar e usar habilidades.", "Long-range shot that inflicts Disable, preventing the target from attacking and using skills."),
            ["leg_mus_sonic_snare"] = new Entry("Dispara um projétil sonoro que explode em área, aplicando Lentidão e Blefe Óptico.", "Fires a sonic projectile that explodes in an area, inflicting Slow and Blind."),
            ["leg_mus_seal"] = new Entry("Causa alto dano de Luz e cristaliza instantaneamente inimigos infectados por Necro-Vírus.", "Deals high Light damage and instantly petrifies enemies infected with Undead."),
            ["leg_mus_rail_prism"] = new Entry("Dispara um feixe em linha reta que ignora 50% da defesa e aplica Travamento Motor.", "Fires a beam in a straight line that ignores 50% of defense and inflicts Disable."),
            ["leg_mus_head"] = new Entry("Habilidade suprema lendária: disparo perfurante com o dobro de dano de tiro na cabeça, ignorando 50% da defesa.", "Legendary ultimate: a piercing shot with double headshot damage, ignoring 50% of defense."),
            ["leg_beo_blind_blade"] = new Entry("Corte neural à distância que aplica Blefe Óptico e Silenciador, com acerto quase garantido.", "Neural slash from a distance that inflicts Blind and Silence, with a nearly guaranteed hit."),
            ["leg_beo_dispel"] = new Entry("Remove todos os efeitos positivos do inimigo e causa dano extra para cada efeito removido.", "Removes all positive effects from the enemy and deals extra damage for each effect removed."),
            ["leg_beo_hex_nullifier"] = new Entry("Ergue um selo psiônico em área que silencia as magias inimigas e concede Campo Arcano a você.", "Raises a psionic seal in an area that silences enemy spells and grants Shell to you."),
            ["leg_beo_shock"] = new Entry("Causa dano verdadeiro massivo, maior quanto mais HP você tiver perdido.", "Deals massive true damage, greater the more HP you have lost."),
            ["leg_beo_void_verdict"] = new Entry("Cria um vórtice em área que drena o Éter dos inimigos, causa dano sombrio massivo e aplica Sentença.", "Creates a vortex in an area that drains enemies' Aether, deals massive dark damage and inflicts Doom."),
            ["leg_beo_petrify_blade"] = new Entry("Habilidade suprema lendária: lâmina psiônica letal com altíssima chance de Cristalização, que também rompe a defesa mágica do alvo.", "Legendary ultimate: a lethal psionic blade with a very high chance of Petrify, which also breaks the target's magic defense."),
            ["leg_rei_cryo_breath"] = new Entry("Sopra um cone de gelo à frente, causando dano de Gelo e aplicando Lentidão.", "Breathes a cone of ice ahead, dealing Ice damage and inflicting Slow."),
            ["leg_rei_solar_breath"] = new Entry("Sopra um cone de chamas à frente, causando dano massivo de Fogo e aplicando Queimadura.", "Breathes a cone of flames ahead, dealing massive Fire damage and inflicting Burn."),
            ["leg_rei_tidal_surge"] = new Entry("Lança uma onda em cone à frente que causa dano de Água em área, aplica Lentidão e empurra os inimigos.", "Sends a wave in a cone ahead that deals Water damage in an area, inflicts Slow and knocks enemies back."),
            ["leg_rei_volt_breath"] = new Entry("Descarrega raios dracônicos que causam dano alto, com chance de atordoar.", "Unleashes draconic lightning that deals heavy damage, with a chance to stun."),
            ["leg_rei_magma_ascent"] = new Entry("Desperta o núcleo dracônico, lançando gêiseres de magma em área que causam dano de Fogo colossal e aplicam Queimadura.", "Awakens the draconic core, sending magma geysers across an area that deal colossal Fire damage and inflict Burn."),
            ["leg_rei_holy"] = new Entry("Habilidade suprema lendária: faz chover estrelas cadentes douradas sobre uma área enorme.", "Legendary ultimate: rains golden shooting stars over a huge area."),
            ["leg_mel_break_helm"] = new Entry("Causa dano alto à distância curta e destrói a mira do inimigo, reduzindo a chance de acerto e de crítico dele.", "Deals heavy damage at short range and destroys the enemy's aim, reducing its hit and critical chance."),
            ["leg_mel_break_armor"] = new Entry("Causa dano massivo à distância curta e pulveriza a armadura inimiga, reduzindo-a em 45%.", "Deals massive damage at short range and pulverizes the enemy's armor, reducing it by 45%."),
            ["leg_mel_cryo_fracture"] = new Entry("Golpe congelante em área que racha as armaduras, reduzindo a defesa, e aplica Lentidão.", "Freezing blow in an area that cracks armor, reducing defense, and inflicts Slow."),
            ["leg_mel_break_weapon"] = new Entry("Causa dano massivo à distância curta e quebra a arma do alvo, reduzindo em 40% seu poder de ataque.", "Deals massive damage at short range and breaks the target's weapon, reducing its attack power by 40%."),
            ["leg_mel_gravity_crush"] = new Entry("Cria uma área de gravidade invertida que derruba barreiras e esmaga os inimigos com dano físico, podendo imobilizá-los.", "Creates an area of inverted gravity that topples barriers and crushes enemies with physical damage, possibly immobilizing them."),
            ["leg_mel_system_crash"] = new Entry("Habilidade suprema lendária: onda vulcânica em área que destrói todos os escudos e arremessa os inimigos contra obstáculos.", "Legendary ultimate: a volcanic wave in an area that destroys all shields and hurls enemies into obstacles."),
            ["leg_cld_braver"] = new Entry("Salta alto e desce esmagando o alvo com um golpe físico de alto dano.", "Leaps high and comes down crushing the target with a high-damage physical blow."),
            ["leg_cld_cross"] = new Entry("Desfere três cortes cruzados que causam dano alto e aplicam Estase, paralisando o alvo.", "Delivers three crossing slashes that deal heavy damage and inflict Stop, paralyzing the target."),
            ["leg_cld_sonic_climhazzard"] = new Entry("Avança para cima com um golpe perfurante cercado de ondas sonoras, causando alto dano físico e lançando o alvo para o ar.", "Surges upward with a piercing strike surrounded by sonic waves, dealing heavy physical damage and launching the target into the air."),
            ["leg_cld_meteorain"] = new Entry("Invoca 6 cometas que bombardeiam vários inimigos em área.", "Summons 6 comets that bombard multiple enemies in an area."),
            ["leg_cld_portal_finisher"] = new Entry("Abre um portal atrás do alvo e desfere 3 cortes dimensionais em área, com chance de crítico ampliada.", "Opens a portal behind the target and delivers 3 dimensional slashes in an area, with increased critical chance."),
            ["leg_cld_omnislash"] = new Entry("Habilidade suprema lendária: sequência de múltiplos cortes dimensionais com 100% de chance de crítico.", "Legendary ultimate: a sequence of multiple dimensional slashes with a 100% critical chance."),
            ["leg_gem_celeste"] = new Entry("Faz brotar vários pilares de Luz celeste em cruz; o dano aumenta com a sintonia mágica.", "Raises several pillars of celestial Light in a cross shape; damage increases with magical attunement."),
            ["leg_gem_abissal"] = new Entry("Provoca explosões de antimatéria em cruz que ignoram escudos mágicos.", "Causes antimatter explosions in a cross shape that ignore magical shields."),
            ["leg_gem_prism_harmony"] = new Entry("Cruza feixes de luz em linha, restaurando o HP dos aliados próximos e ferindo os inimigos no caminho.", "Crosses beams of light in a line, restoring the HP of nearby allies and hurting enemies in the way."),
            ["leg_gem_asura"] = new Entry("Desfere uma rajada caótica de 3 a 6 golpes elementais, com bônus dobrado em explosões mágicas encadeadas.", "Unleashes a chaotic burst of 3 to 6 elemental strikes, with doubled bonus in chained magic bursts."),
            ["leg_gem_antimatter_twin"] = new Entry("Funde luz e trevas numa microestrela instável que explode em área, causando dano cósmico devastador e aplicando Blefe Óptico.", "Fuses light and darkness into an unstable microstar that explodes in an area, dealing devastating cosmic damage and inflicting Blind."),
            ["leg_gem_eclipse"] = new Entry("Habilidade suprema lendária: funde Luz e Sombra num eclipse que devasta os inimigos em área e pode atordoá-los.", "Legendary ultimate: fuses Light and Shadow into an eclipse that devastates enemies in an area and may stun them."),
            ["leg_bal_plunder"] = new Entry("Ataque físico que também rouba itens ou equipamento do alvo.", "Physical attack that also steals items or equipment from the target."),
            ["leg_bal_leg_snipe"] = new Entry("Disparo preciso de longo alcance que pode imobilizar o alvo ou travar suas ações.", "Precise long-range shot that may immobilize the target or lock its actions."),
            ["leg_bal_tidal_grapeshot"] = new Entry("Dispara uma rajada de água pressurizada em cone à frente, causando dano físico e de Água em área e empurrando os inimigos.", "Fires a burst of pressurized water in a cone ahead, dealing physical and Water damage in an area and knocking enemies back."),
            ["leg_bal_barrage"] = new Entry("Dispara 4 tiros seguidos e independentes, com chance de crítico aumentada.", "Fires 4 consecutive independent shots, with increased critical chance."),
            ["leg_bal_sky_broadside"] = new Entry("Marca o terreno para uma saraivada incendiária que abre explosões em área, causando dano de Fogo e aplicando Queimadura.", "Marks the ground for an incendiary barrage that opens explosions in an area, dealing Fire damage and inflicting Burn."),
            ["leg_bal_star_salvo"] = new Entry("Habilidade suprema lendária: chama um bombardeio coordenado da nave estelar sobre uma área gigante.", "Legendary ultimate: calls a coordinated bombardment from the starship over a huge area."),
            ["ete_lamina_cronos"] = new Entry("Corta o alvo com uma lâmina de energia temporal, causando dano Cósmico e aplicando Desaceleração, que reduz a velocidade dele pela metade.", "Slashes the target with a blade of temporal energy, dealing Cosmic damage and inflicting Slow, which halves its speed."),
            ["ete_pulso_aceleracao"] = new Entry("Acelera o tempo ao redor de você e dos aliados, aumentando a velocidade em 50%, e reduz imediatamente em 4 segundos a recarga de todas as outras habilidades.", "Speeds up time around you and your allies, increasing speed by 50%, and immediately reduces the cooldown of all other skills by 4 seconds."),
            ["ete_campo_estase"] = new Entry("Abre uma cúpula temporal em área que deixa os inimigos muito lentos; quem já estiver sob Lentidão fica congelado no tempo, em Estase.", "Opens a temporal dome over an area that greatly slows enemies; anyone already slowed is frozen in time, in Stop."),
            ["ete_dobra_realidade"] = new Entry("Dobra o espaço e teleporta você para trás do alvo com um golpe letal, deixando no ponto de partida um eco que explode em área.", "Folds space and teleports you behind the target with a lethal strike, leaving an echo at your starting point that explodes in an area."),
            ["ete_fratura_espaco"] = new Entry("Rasga a realidade em linha reta, causando dano Cósmico, e repete o golpe na mesma trilha um instante depois. Contra alvos sob Lentidão ou Estase, o dano é dobrado.", "Tears reality in a straight line, dealing Cosmic damage, and repeats the strike along the same path a moment later. Against targets under Slow or Stop, damage is doubled."),
            ["ete_reversao_quantica"] = new Entry("Volta seu próprio tempo, restaurando 35% do HP e 25% do MP, removendo todos os efeitos negativos e concedendo Campo Físico e Aceleração.", "Rewinds your own time, restoring 35% HP and 25% MP, removing all negative effects and granting Protect and Haste."),
            ["ete_juizo_eternidade"] = new Entry("Habilidade suprema em área gigante: congela o tempo, deixando os inimigos em Estase ou prolongando a Estase deles, e estilhaça a realidade em 5 impactos cósmicos com dano dobrado contra alvos sob Lentidão ou Estase. Também acelera você e reduz em 6 segundos as suas recargas.", "Huge area ultimate: freezes time, putting enemies in Stop or extending their Stop, and shatters reality in 5 cosmic impacts with doubled damage against targets under Slow or Stop. It also hastens you and reduces your cooldowns by 6 seconds."),
            ["sol_chama_aurora"] = new Entry("Dispara um projétil de luz e fogo solar que explode numa pequena área ao atingir o alvo e aplica Queimadura.", "Fires a projectile of solar light and fire that explodes in a small area on impact and inflicts Burn."),
            ["sol_raio_helio"] = new Entry("Dispara um feixe solar em linha reta que atravessa todos os inimigos no caminho, causando dano de luz e fogo e aplicando Queimadura.", "Fires a solar beam in a straight line that passes through all enemies in its path, dealing light and fire damage and inflicting Burn."),
            ["sol_bencao_alvorada"] = new Entry("Cura você e os aliados próximos com luz solar, restaurando 32% do HP, aplica Regeneração contínua e remove todos os efeitos negativos.", "Heals you and nearby allies with sunlight, restoring 32% HP, applies continuous Regeneration and removes all negative effects."),
            ["sol_pilares_fogo"] = new Entry("Faz cair 3 colunas de fogo e luz solar sobre a área escolhida, causando dano aos inimigos e aplicando Queimadura.", "Calls down 3 columns of fire and sunlight on the chosen area, damaging enemies and inflicting Burn."),
            ["sol_manto_solar"] = new Entry("Reduz em 33% o dano recebido e envolve você numa aura solar flamejante por 10 segundos, que causa dano de fogo e aplica Queimadura nos inimigos próximos.", "Reduces damage taken by 33% and surrounds you with a flaming solar aura for 10 seconds, which deals fire damage and inflicts Burn on nearby enemies."),
            ["sol_julgamento_radiante"] = new Entry("Libera uma onda de luz solar em cone à frente que causa alto dano luminoso e aplica Cegueira nos inimigos, enquanto cura você e os aliados.", "Releases a wave of sunlight in a cone ahead that deals heavy light damage and inflicts Blind on enemies, while healing you and your allies."),
            ["sol_supernova_eterna"] = new Entry("Habilidade suprema em área gigante: detona um sol em 5 impactos seguidos de luz e fogo, aplicando Queimadura e Atordoamento nos inimigos, enquanto cura e revigora o grupo.", "Huge area ultimate: detonates a sun in 5 consecutive impacts of light and fire, inflicting Burn and Stun on enemies, while healing and renewing the party."),
            ["vaz_toque_entropia"] = new Entry("Rasga o alvo com garras sombrias e aplica Veneno corrosivo, que causa dano contínuo.", "Tears the target with shadowy claws and inflicts corrosive Poison, which deals damage over time."),
            ["vaz_nevoa_venenosa"] = new Entry("Espalha uma nuvem tóxica em área que aplica Veneno severo e Presságio, reduzindo em 25% a defesa física e mágica dos inimigos.", "Spreads a toxic cloud over an area that inflicts severe Poison and Omen, reducing enemies' physical and magical defense by 25%."),
            ["vaz_invocar_espectro"] = new Entry("Invoca um Espectro do Vazio por 12 segundos, que persegue e ataca sozinho os monstros próximos com cortes sombrios e Veneno.", "Summons a Void Specter for 12 seconds, which hunts and attacks nearby monsters on its own with shadowy slashes and Poison."),
            ["vaz_maldicao_abissal"] = new Entry("Amaldiçoa os inimigos em área com Presságio, Lentidão e Cegueira, e drena vida de cada alvo atingido para você.", "Curses enemies in an area with Omen, Slow and Blind, and drains life from each target hit to you."),
            ["vaz_chuva_meteoros"] = new Entry("Faz cair 4 meteoros sombrios sobre a área escolhida, causando dano esmagador e empurrando os inimigos.", "Calls down 4 dark meteors on the chosen area, dealing crushing damage and knocking enemies back."),
            ["vaz_buraco_negro"] = new Entry("Abre um buraco negro na área escolhida por 4,2 segundos, que puxa continuamente os monstros próximos para o centro, causa dano sombrio em pulsos e aplica Lentidão.", "Opens a black hole in the chosen area for 4.2 seconds, which continuously pulls nearby monsters to the center, deals pulsing dark damage and inflicts Slow."),
            ["vaz_colapso_apocalipse"] = new Entry("Habilidade suprema em área gigante: invoca um buraco negro colossal que puxa todos os inimigos, bombardeia a área com 5 meteoros que aplicam Veneno, Presságio e Atordoamento, e invoca 2 Espectros do Vazio.", "Huge area ultimate: summons a colossal black hole that pulls in all enemies, bombards the area with 5 meteors that inflict Poison, Omen and Stun, and summons 2 Void Specters."),
            ["anu_corte_soberano"] = new Entry("Golpe básico da esgrima real de ANU. Causa dano físico, gera TP extra e ajuda a iniciar combos encadeados.", "ANU's basic royal fencing strike. Deals physical damage, generates extra TP and helps start chained combos."),
            ["anu_lamina_astral"] = new Entry("Lança uma onda cortante da Espada do Destino que atinge inimigos à distância.", "Launches a cutting wave from the Sword of Destiny that strikes enemies at a distance."),
            ["anu_passo_dimensional"] = new Entry("Avança como um relâmpago usando o Anel Dimensional, ataca rapidamente e concede Aceleração, aumentando sua velocidade.", "Dashes like lightning with the Dimensional Ring, strikes swiftly and grants Haste, increasing your speed."),
            ["anu_terceiro_olho"] = new Entry("Desperta a visão cristalina de ANU, aplicando Campo Físico e aumentando a precisão e a chance de crítico.", "Awakens ANU's crystalline sight, applying Protect and increasing accuracy and critical chance."),
            ["anu_quebra_casulo"] = new Entry("Corte ascendente explosivo em leque à frente que causa dano alto, empurra os inimigos e aplica Lentidão.", "Explosive upward slash in a frontal arc that deals heavy damage, knocks enemies back and inflicts Slow."),
            ["anu_ressonancia_cristal"] = new Entry("Pulso curativo que restaura o HP de você e dos aliados próximos e remove um efeito negativo.", "Healing pulse that restores the HP of you and nearby allies and removes one negative effect."),
            ["anu_julgamento_anu"] = new Entry("Técnica assinatura de ANU: desfere 3 cortes estelares velozes, fortalecidos pelos Fragmentos do Destino.", "ANU's signature technique: delivers 3 swift stellar slashes, empowered by the Destiny Shards."),
            ["anu_espiral_borboleta"] = new Entry("Habilidade suprema de ANU: abre asas prismáticas em área, devastando os inimigos e concedendo Aceleração e Regeneração ao grupo.", "ANU's ultimate: spreads prismatic wings over an area, devastating enemies and granting Haste and Regeneration to the party."),
            ["anu_convergencia_prismatica"] = new Entry("Dispara um feixe prismático em linha reta que se divide em vários impactos cósmicos e reduz as defesas dos inimigos atingidos.", "Fires a prismatic beam in a straight line that splits into several cosmic impacts and lowers the defenses of enemies hit."),
            ["anu_singularidade_soberana"] = new Entry("Ascensão suprema de ANU: abre asas celestes em área, fazendo gravidade e luz desabarem sobre os inimigos com dano colossal e atordoamento, enquanto restaura a vida do grupo.", "ANU's supreme ascension: spreads celestial wings over an area, bringing gravity and light crashing down on enemies with colossal damage and stun, while restoring the party's health."),
            ["eter_campo_gravidade"] = new Entry("Cria um campo gravitacional no chão, em área, que bombardeia o grupo inimigo com pulsos cósmicos e aplica Lentidão.", "Creates a gravitational field on the ground, over an area, that bombards the enemy group with cosmic pulses and inflicts Slow."),
            ["eter_corrente_astral"] = new Entry("Dispara uma descarga cósmica que ricocheteia em até 5 inimigos próximos.", "Fires a cosmic discharge that ricochets to up to 5 nearby enemies."),
            ["eter_cadeia_entropia"] = new Entry("Dispara um feixe de luz e sombra que ricocheteia em até 6 inimigos próximos, aplica Presságio (reduz em 25% as defesas física e mágica) e causa 25% a mais de dano a alvos que já estão sob Presságio.", "Fires a beam of light and shadow that ricochets to up to 6 nearby enemies, inflicts Omen (reducing physical and magical defenses by 25%) and deals 25% more damage to targets already under Omen."),
            ["eter_meteoro_dual"] = new Entry("Habilidade suprema contra um único alvo, ideal contra monstros fortes e chefes: faz cair um meteoro colossal de Luz e Escuridão sobre o inimigo marcado, causando dano cataclísmico.", "Single-target ultimate, ideal against strong monsters and bosses: drops a colossal meteor of Light and Darkness on the marked enemy, dealing cataclysmic damage."),
            ["skill_basic_strike"] = new Entry("Ataque físico básico e rápido. Causa dano e gera TP para usar habilidades mais fortes.", "Basic, fast physical attack. Deals damage and generates TP to use stronger skills."),
            ["skill_first_aid"] = new Entry("Restaura o HP de um aliado.", "Restores an ally's HP."),
            ["skill_shield_bash"] = new Entry("Golpeia o alvo com o escudo, causando dano e atordoando.", "Bashes the target with the shield, dealing damage and stunning it."),
            ["skill_aegis_guard"] = new Entry("Cura levemente e ergue um escudo que reduz em 30% o dano recebido.", "Lightly heals and raises a shield that reduces damage taken by 30%."),
            ["skill_flare_burst"] = new Entry("Explosão de fogo em cruz que causa dano e aplica Queimadura.", "Fire explosion in a cross shape that deals damage and inflicts Burn."),
            ["skill_volt_chain"] = new Entry("Descarga elétrica em área ampla que causa dano e aplica Lentidão.", "Electric discharge over a wide area that deals damage and inflicts Slow."),
            ["skill_sniper_shot"] = new Entry("Disparo preciso de longo alcance.", "Precise long-range shot."),
            ["skill_haste_pulse"] = new Entry("Concede Aceleração, aumentando em 40% a velocidade de ação do alvo.", "Grants Haste, increasing the target's action speed by 40%."),
            ["skill_holy_nova"] = new Entry("Onda cósmica em cruz que causa dano e concede um escudo.", "Cosmic wave in a cross shape that deals damage and grants a shield."),
            ["skill_meteor_drop"] = new Entry("Impacto cósmico em área ampla que causa dano e aplica Atordoamento.", "Cosmic impact over a wide area that deals damage and inflicts Stun."),
            ["skill_revive_spark"] = new Entry("Revive um aliado ou criatura caída com 50% do HP, desde que tenha caído há pouco tempo.", "Revives a fallen ally or creature with 50% HP, as long as they fell recently."),
            ["skill_grad_tier1"] = new Entry("Habilidade especial de graduação (nível 1): ataque preciso com bônus de velocidade.", "Graduation special skill (tier 1): precise attack with a speed bonus."),
            ["skill_grad_tier2"] = new Entry("Habilidade especial de graduação (nível 2): explosão em cruz que aplica Queimadura e concede um escudo.", "Graduation special skill (tier 2): explosion in a cross shape that inflicts Burn and grants a shield."),
            ["skill_grad_tier3"] = new Entry("Habilidade especial de graduação (nível 3): devastação cósmica em área ampla que aplica Atordoamento.", "Graduation special skill (tier 3): cosmic devastation over a wide area that inflicts Stun."),
            ["skill_species_acid_gel"] = new Entry("Habilidade única do Slime Broto: ataque orgânico que aplica Veneno contínuo.", "Sprout Slime unique skill: organic attack that inflicts continuous Poison."),
            ["skill_species_prism_shard"] = new Entry("Habilidade única do Caranguejo-Cristal: disparo cristalino perfurante em cruz.", "Crystal Crab unique skill: piercing crystalline shot in a cross shape."),
            ["skill_species_magma_eruption"] = new Entry("Habilidade única do Predador Magma: explosão vulcânica em área ampla que aplica Queimadura.", "Magma Predator unique skill: volcanic explosion over a wide area that inflicts Burn."),
            ["skill_species_tidal_surge"] = new Entry("Habilidade única do Tecelão das Marés: onda oceânica que causa dano e aplica Lentidão.", "Tide Weaver unique skill: ocean wave that deals damage and inflicts Slow."),
            ["skill_species_void_rift"] = new Entry("Habilidade única do Besouro do Vazio: raio cósmico devastador que aplica Atordoamento.", "Void Beetle unique skill: devastating cosmic ray that inflicts Stun."),
            ["passive_jp_boost"] = new Entry("Passiva: aumenta em 40% os pontos de habilidade (JP) ganhos em ações.", "Passive: increases skill points (JP) earned from actions by 40%."),
            ["passive_atk_up"] = new Entry("Passiva: aumenta em 20% o ataque físico efetivo, mais 5% por nível da habilidade.", "Passive: increases effective physical attack by 20%, plus 5% per skill rank."),
            ["passive_mag_up"] = new Entry("Passiva: aumenta em 20% o poder mágico efetivo, mais 5% por nível da habilidade.", "Passive: increases effective magic power by 20%, plus 5% per skill rank."),
            ["passive_move_plus"] = new Entry("Passiva: aumenta em 1 o alcance de movimento.", "Passive: increases movement range by 1."),
            ["passive_jump_plus"] = new Entry("Passiva: aumenta em 1 a altura de pulo.", "Passive: increases jump height by 1."),
            ["passive_auto_shield"] = new Entry("Passiva: começa as batalhas com um escudo ativo.", "Passive: starts battles with an active shield."),
            ["passive_ct_quick"] = new Entry("Passiva: aumenta em 25% a velocidade com que a barra de ação se enche.", "Passive: increases action gauge charge speed by 25%."),
            };

        private static readonly Dictionary<string, Entry> CloneTagById =
            new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase)
            {
            ["sol_chama_aurora"] = new Entry("Projétil explosivo que aplica Queimadura", "Explosive projectile that inflicts Burn"),
            ["sol_raio_helio"] = new Entry("Feixe solar que perfura em linha", "Piercing solar beam in a line"),
            ["sol_bencao_alvorada"] = new Entry("Cura, Regeneração e remoção de efeitos negativos", "Healing, Regeneration and cleanse"),
            ["sol_pilares_fogo"] = new Entry("3 colunas de fogo sagrado em área", "3 columns of sacred fire in an area"),
            ["sol_manto_solar"] = new Entry("Proteção e aura flamejante por 10s", "Protection and flaming aura for 10s"),
            ["sol_julgamento_radiante"] = new Entry("Cone de luz que cega inimigos e cura aliados", "Light cone that blinds enemies and heals allies"),
            ["sol_supernova_eterna"] = new Entry("Suprema em área: 5 impactos, Queimadura, Atordoamento e cura", "Area ultimate: 5 impacts, Burn, Stun and healing"),
            ["vaz_toque_entropia"] = new Entry("Garras sombrias que aplicam Veneno", "Shadow claws that inflict Poison"),
            ["vaz_nevoa_venenosa"] = new Entry("Área tóxica com Veneno e redução de defesas", "Toxic area with Poison and reduced defenses"),
            ["vaz_invocar_espectro"] = new Entry("Invoca um espectro que luta sozinho por 12s", "Summons a specter that fights on its own for 12s"),
            ["vaz_maldicao_abissal"] = new Entry("Três maldições em área e dreno de vida", "Three curses in an area and life drain"),
            ["vaz_chuva_meteoros"] = new Entry("4 meteoros sobre a área escolhida", "4 meteors on the chosen area"),
            ["vaz_buraco_negro"] = new Entry("Buraco negro que puxa os inimigos", "Black hole that pulls enemies in"),
            ["vaz_colapso_apocalipse"] = new Entry("Suprema em área: buraco negro, meteoros e 2 espectros", "Area ultimate: black hole, meteors and 2 specters"),
            ["ete_lamina_cronos"] = new Entry("Corte temporal que aplica Desaceleração", "Temporal slash that inflicts Slow"),
            ["ete_pulso_aceleracao"] = new Entry("Acelera o grupo e reduz recargas em 4s", "Hastens the party and cuts cooldowns by 4s"),
            ["ete_campo_estase"] = new Entry("Área de Lentidão que vira Estase", "Slow area that turns into Stop"),
            ["ete_dobra_realidade"] = new Entry("Teleporte para trás do alvo e explosão do eco", "Teleport behind the target and echo explosion"),
            ["ete_fratura_espaco"] = new Entry("Feixe com eco atrasado e dano dobrado em alvos lentos", "Beam with delayed echo and doubled damage on slowed targets"),
            ["ete_reversao_quantica"] = new Entry("Restaura HP e MP, remove efeitos negativos e protege", "Restores HP and MP, cleanses and protects"),
            ["ete_juizo_eternidade"] = new Entry("Suprema em área: congela o tempo e acelera você", "Area ultimate: freezes time and hastens you"),
            };

        public static bool HasText(string skillId)
            => !string.IsNullOrEmpty(skillId) && ById.ContainsKey(skillId.Trim());

        /// <summary>Descrição explicativa em PT-BR; devolve <paramref name="fallback"/> limpo se a habilidade não tiver texto próprio.</summary>
        public static string DescribePt(string skillId, string fallback)
        {
            if (!string.IsNullOrEmpty(skillId) && ById.TryGetValue(skillId.Trim(), out var e))
                return e.Pt;
            return CleanFallback(fallback);
        }

        /// <summary>Descrição explicativa no idioma pedido (EN usa o texto inglês; outros idiomas traduzem o PT-BR).</summary>
        public static string Describe(string skillId, string fallback, GameLanguage language)
        {
            bool pt = LocalizationCatalog.IsPortuguese(language);
            if (!string.IsNullOrEmpty(skillId) && ById.TryGetValue(skillId.Trim(), out var e))
            {
                if (pt) return e.Pt;
                if (language == GameLanguage.EN) return e.En;
                return LocalizationCatalog.TranslateText(e.Pt, language);
            }
            if (pt) return CleanFallback(fallback);
            return fallback ?? string.Empty;
        }

        /// <summary>Descrição para a barra/seletor: PT-BR, ou o texto inglês próprio (senão o original traduzido) nos demais idiomas.</summary>
        public static string DescribeForHud(string skillId, string originalDescription, bool english)
        {
            if (!english) return DescribePt(skillId, originalDescription);
            if (!string.IsNullOrEmpty(skillId) && ById.TryGetValue(skillId.Trim(), out var e)) return e.En;
            return LocalizationCatalog.TranslateText(originalDescription ?? string.Empty);
        }

        /// <summary>Etiqueta curta das habilidades exclusivas dos Caminhos de Clone, sem siglas em inglês.</summary>
        public static string CloneExclusiveTag(string skillId, string fallback, bool portuguese, GameLanguage? language = null)
        {
            if (!string.IsNullOrEmpty(skillId) && CloneTagById.TryGetValue(skillId.Trim(), out var e))
            {
                if (portuguese) return e.Pt;
                if (language.HasValue && language.Value != GameLanguage.EN)
                    return LocalizationCatalog.TranslateText(e.Pt, language.Value);
                return e.En;
            }
            return fallback ?? string.Empty;
        }

        private static readonly Regex CooldownSuffix = new Regex(
            @"\s*\((?:CD|Recarga)\s*[^)]*\)\.?|\s*Recarga de \d+ minutos? \(\d+s\)\.?",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Remove do texto original a recarga repetida "(CD 5s)", que já aparece no cabeçalho.</summary>
        public static string CleanFallback(string text)
        {
            if (string.IsNullOrEmpty(text)) return text ?? string.Empty;
            return CooldownSuffix.Replace(text, "").Trim();
        }
    }
}
