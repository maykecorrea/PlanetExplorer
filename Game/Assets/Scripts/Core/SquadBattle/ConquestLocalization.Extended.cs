using System.Collections.Generic;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>
    /// Extensão do catálogo de localização (7 idiomas oficiais: EN, BR, PT, CH, FR, AL, AR)
    /// cobrindo todas as chaves usadas em Conquista Planetária, RTS, Base Arconde,
    /// Planetas Secretos, Modo Construção de Base, Tutorial e erros do servidor.
    /// Zero dependências de UnityEngine/UnityEditor e zero glifos/emojis Unicode proibidos.
    /// </summary>
    public static partial class ConquestLocalization
    {
        private static void PopulateExtended(Dictionary<string, string[]> d)
        {
            // =========================================================================
            // ABILITIES (ab.*) (24)
            // =========================================================================
            Add(d, "ab.area_dmg",
                "Deals {0} area damage.", "Causa {0} de dano em área.", "Causa {0} de dano em área.", "造成 {0} 点范围伤害。", "Inflige {0} dégâts de zone.", "Verursacht {0} Flächenschaden.", "يُلحق {0} ضررًا في المنطقة.");
            Add(d, "ab.armor_shred",
                "Shreds enemy armor for {0} s (-{1} armor).", "Quebra a armadura inimiga por {0} s (-{1} de proteção).", "Quebra a armadura inimiga por {0} s (-{1} de proteção).", "削弱敌方护甲 {0} 秒（-{1} 护甲）。", "Réduit l'armure ennemie pendant {0} s (-{1} armure).", "Verringert gegnerische Rüstung für {0} s (-{1} Rüstung).", "يُضعف درع العدو لمدة {0} ث (-{1} درع).");
            Add(d, "ab.armor_shred_dmg",
                "Shreds enemy armor for {0} s (-{1} armor) and deals {2} damage.", "Quebra a armadura inimiga por {0} s (-{1} de proteção) e causa {2} de dano.", "Quebra a armadura inimiga por {0} s (-{1} de proteção) e causa {2} de dano.", "削弱敌方护甲 {0} 秒（-{1} 护甲），并造成 {2} 点伤害。", "Réduit l'armure ennemie pendant {0} s (-{1} armure) et inflige {2} dégâts.", "Verringert gegnerische Rüstung für {0} s (-{1} Rüstung) und verursacht {2} Schaden.", "يُضعف درع العدو لمدة {0} ث (-{1} درع) ويُلحق {2} ضررًا.");
            Add(d, "ab.blink_strike",
                "Blinks to target and strikes for {0} damage.", "Salta até o alvo e desfere golpe surpresa de {0} de dano.", "Salta até ao alvo e desfere um golpe surpresa de {0} de dano.", "闪现至目标并发动突袭，造成 {0} 点伤害。", "Se téléporte vers la cible et frappe pour {0} dégâts.", "Springt zum Ziel und trifft für {0} Schaden.", "ينتقل فورًا إلى الهدف ويضربه بضرر {0}.");
            Add(d, "ab.damage",
                "Deals {0} damage to target.", "Causa {0} de dano ao alvo.", "Causa {0} de dano ao alvo.", "对目标造成 {0} 点伤害。", "Inflige {0} dégâts à la cible.", "Verursacht {0} Schaden am Ziel.", "يُلحق {0} ضررًا بالهدف.");
            Add(d, "ab.detonate",
                "Detonates dealing {0} explosive area damage.", "Detona em sacrifício causando {0} de dano explosivo em área.", "Detona em sacrifício causando {0} de dano explosivo em área.", "自爆并造成 {0} 点爆炸范围伤害。", "Explose en infligeant {0} dégâts explosifs de zone.", "Detoniert und verursacht {0} explosiven Flächenschaden.", "ينفجر مُلحقًا {0} ضررًا انفجاريًا في المنطقة.");
            Add(d, "ab.dispel",
                "Cleanses debuffs on allies and removes enemy shields/buffs.", "Purifica efeitos negativos em aliados e remove escudos/benefícios inimigos.", "Purifica efeitos negativos em aliados e remove escudos/benefícios inimigos.", "净化友军负面效果并移除敌军护盾与增益。", "Purge les effets négatifs des alliés et retire les boucliers/bonus ennemis.", "Reinigt negative Effekte bei Verbündeten und entfernt feindliche Schilde/Stärkungen.", "يُطهّر الحلفاء من التأثيرات السلبية ويزيل دروع وتعزيزات الأعداء.");
            Add(d, "ab.ensnare",
                "Ensnares target (grounds flyers) for {0} s.", "Prende o alvo (traz voadores ao solo) por {0} s.", "Prende o alvo (traz voadores ao solo) por {0} s.", "诱捕目标（使飞行单位落地），持续 {0} 秒。", "Immobilise la cible (met les volants au sol) pendant {0} s.", "Fesselt das Ziel (holt Flieger zu Boden) für {0} s.", "يُقيّد الهدف (ويُسقط الوحدات الطائرة أرضًا) لمدة {0} ث.");
            Add(d, "ab.gravity_pull",
                "Gravity beam: pulls Cosmic ships down to Air layer for {0} s.", "Feixe gravitacional: puxa naves Cósmicas para camada Aérea por {0} s.", "Feixe gravitacional: puxa naves Cósmicas para a camada Aérea por {0} s.", "引力光束：将宇宙层星舰拉降至空中层，持续 {0} 秒。", "Rayon gravitationnel : attire les vaisseaux cosmiques vers la couche aérienne pendant {0} s.", "Gravitationsstrahl: zieht kosmische Schiffe für {0} s in die Luftschicht.", "شعاع جاذبية: يسحب السفن الكونية إلى الطبقة الجوية لمدة {0} ث.");
            Add(d, "ab.heal",
                "Heals nearby allies for {0}.", "Cura aliados próximos em {0}.", "Cura aliados próximos em {0}.", "为附近友军恢复 {0} 点生命值。", "Soigne les alliés proches de {0} PV.", "Heilt nahe Verbündete um {0}.", "يشفي الحلفاء القريبين بمقدار {0}.");
            Add(d, "ab.mana_burn",
                "Burns up to {0} target mana and converts it into damage.", "Queima até {0} de mana do alvo e converte em dano.", "Queima até {0} de mana do alvo e converte em dano.", "燃烧目标最多 {0} 点法力值并转化为伤害。", "Brûle jusqu'à {0} points de mana de la cible et les convertit en dégâts.", "Verbrennt bis zu {0} Zielmana und wandelt es in Schaden um.", "يحرق حتى {0} من مانا الهدف ويحوّلها إلى ضرر.");
            Add(d, "ab.poison",
                "Applies poison for {0} dmg/s over {1} s.", "Aplica veneno causando {0} de dano/s por {1} s.", "Aplica veneno causando {0} de dano/s por {1} s.", "施加毒素，每秒造成 {0} 点伤害，持续 {1} 秒。", "Applique un poison infligeant {0} dégâts/s pendant {1} s.", "Wirkt Gift für {0} Schaden/s über {1} s.", "يُصيب بالسم مُلحقًا {0} ضرر/ث لمدة {1} ث.");
            Add(d, "ab.poison_dmg",
                "Applies poison for {0} dmg/s over {1} s plus {2} initial damage.", "Aplica veneno causando {0} de dano/s por {1} s e causa {2} de dano inicial.", "Aplica veneno causando {0} de dano/s por {1} s e causa {2} de dano inicial.", "施加毒素（每秒 {0} 点，持续 {1} 秒）并造成 {2} 点初始伤害。", "Applique un poison ({0} dégâts/s pendant {1} s) plus {2} dégâts initiaux.", "Wirkt Gift für {0} Schaden/s über {1} s plus {2} Anfangsschaden.", "يُصيب بالسم ({0} ضرر/ث لمدة {1} ث) مع {2} ضرر ابتدائي.");
            Add(d, "ab.rally",
                "War cry: nearby allies deal bonus damage for {0} s.", "Grito de guerra: aliados próximos causam mais dano por {0} s.", "Grito de guerra: aliados próximos causam mais dano por {0} s.", "战吼：附近友军伤害提升，持续 {0} 秒。", "Cri de guerre : les alliés proches infligent plus de dégâts pendant {0} s.", "Kriegsruf: Nahe Verbündete verursachen {0} s lang mehr Schaden.", "صرخة حرب: يُلحق الحلفاء القريبون ضررًا إضافيًا لمدة {0} ث.");
            Add(d, "ab.reveal",
                "Detector pulse: reveals cloaked units in area for {0} s.", "Pulso detector: revela unidades furtivas na área por {0} s.", "Pulso detetor: revela unidades furtivas na área por {0} s.", "探测脉冲：显形区域内隐身单位，持续 {0} 秒。", "Impulsion détectrice : révèle les unités camouflées dans la zone pendant {0} s.", "Detektorimpuls: deckt getarnte Einheiten im Bereich für {0} s auf.", "نبضة كشف: تكشف الوحدات المتخفية في المنطقة لمدة {0} ث.");
            Add(d, "ab.shield",
                "Grants a shield absorbing up to {0} damage for {1} s.", "Concede escudo protetor absorvendo até {0} de dano por {1} s.", "Concede escudo protetor que absorve até {0} de dano por {1} s.", "赋予护盾，吸收最多 {0} 点伤害，持续 {1} 秒。", "Confère un bouclier absorbant jusqu'à {0} dégâts pendant {1} s.", "Gewährt einen Schild, der {1} s lang bis zu {0} Schaden absorbiert.", "يمنح درعًا يمتص حتى {0} ضرر لمدة {1} ث.");
            Add(d, "ab.siege_toggle",
                "Toggles Siege Mode: immobilizes for long range and splash damage.", "Alterna Modo de Cerco: imobiliza para ganhar longo alcance e dano em área.", "Alterna Modo de Cerco: imobiliza para ganhar longo alcance e dano em área.", "切换攻城模式：固定原地以获得超远射程与溅射伤害。", "Bascule le mode siège : immobilise pour gagner une longue portée et des dégâts de zone.", "Schaltet Belagerungsmodus um: fixiert für große Reichweite und Flächenschaden.", "يُبدّل وضع الحصار: يثبّت الوحدة لزيادة المدى والضرر الجماعي.");
            Add(d, "ab.silence",
                "Silences enemies in area for {0} s, blocking casts.", "Silencia inimigos em área por {0} s, bloqueando conjurações.", "Silencia inimigos em área por {0} s, bloqueando conjurações.", "沉默区域内敌人 {0} 秒，阻止施法。", "Réduit au silence les ennemis de la zone pendant {0} s, bloquant leurs sorts.", "Bringt Feinde im Bereich {0} s lang zum Schweigen und blockiert Zauber.", "يُصمت الأعداء في المنطقة لمدة {0} ث ويمنع الإلقاء.");
            Add(d, "ab.slow",
                "Slows move/attack speed for {0} s.", "Reduz velocidade de movimento/ataque por {0} s.", "Reduz a velocidade de movimento/ataque por {0} s.", "降低移动与攻击速度，持续 {0} 秒。", "Ralentit le déplacement et l'attaque pendant {0} s.", "Verlangsamt Bewegungs- und Angriffstempo für {0} s.", "يُبطئ سرعة الحركة والهجوم لمدة {0} ث.");
            Add(d, "ab.slow_dmg",
                "Slows move/attack speed for {0} s and deals {1} damage.", "Reduz velocidade de movimento/ataque por {0} s e causa {1} de dano.", "Reduz a velocidade de movimento/ataque por {0} s e causa {1} de dano.", "降低移动与攻击速度 {0} 秒，并造成 {1} 点伤害。", "Ralentit le déplacement/attaque pendant {0} s et inflige {1} dégâts.", "Verlangsamt Bewegung/Angriff für {0} s und verursacht {1} Schaden.", "يُبطئ سرعة الحركة والهجوم لمدة {0} ث ويُلحق {1} ضررًا.");
            Add(d, "ab.stimpack",
                "Overdrive: boosts attack and move speed for {0} s.", "Sobrecarga: aumenta velocidade de ataque e movimento por {0} s.", "Sobrecarga: aumenta a velocidade de ataque e movimento por {0} s.", "超频强化：提升攻击与移动速度，持续 {0} 秒。", "Surcharge : augmente la vitesse d'attaque et de déplacement pendant {0} s.", "Überladung: erhöht Angriffs- und Bewegungstempo für {0} s.", "تعزيز مفرط: يرفع سرعة الهجوم والحركة لمدة {0} ث.");
            Add(d, "ab.stun",
                "Stuns target for {0} s and deals {1} damage.", "Atordoa o alvo por {0} s e causa {1} de dano.", "Atordoa o alvo por {0} s e causa {1} de dano.", "眩晕目标 {0} 秒并造成 {1} 点伤害。", "Étourdit la cible pendant {0} s et inflige {1} dégâts.", "Betäubt das Ziel für {0} s und verursacht {1} Schaden.", "يُصيب الهدف بالذهول لمدة {0} ث ويُلحق {1} ضررًا.");
            Add(d, "ab.summon",
                "Summons an allied reinforcement for {0} s.", "Invoca reforço aliado por {0} s.", "Invoca um reforço aliado por {0} s.", "召唤一名友军增援，持续 {0} 秒。", "Invoque un renfort allié pendant {0} s.", "Beschwört eine verbündete Verstärkung für {0} s.", "يستدعي تعزيزًا حليفًا لمدة {0} ث.");
            Add(d, "ab.taunt",
                "Taunts nearby enemies for {0} s to focus this unit.", "Provoca inimigos próximos por {0} s para focarem esta unidade.", "Provoca inimigos próximos por {0} s para focarem esta unidade.", "嘲讽附近敌人 {0} 秒，迫使其集火该单位。", "Provoque les ennemis proches pendant {0} s pour qu'ils ciblent cette unité.", "Verspottet nahe Feinde für {0} s, damit sie diese Einheit angreifen.", "يستفز الأعداء القريبين لمدة {0} ث للتركيز على هذه الوحدة.");

            // =========================================================================
            // ARCHON BASE (archon.*) (29)
            // =========================================================================
            Add(d, "archon.active_abilities",
                "ACTIVE ABILITIES", "HABILIDADES ATIVAS", "HABILIDADES ATIVAS", "主动技能", "COMPÉTENCES ACTIVES", "AKTIVE FÄHIGKEITEN", "المهارات النشطة");
            Add(d, "archon.altar_subtitle",
                "Ritual pedestal tracking defeated Archon commanders", "Pedestal ritual rastreando os comandantes Arcondes derrotados", "Pedestal ritual que regista os comandantes Arcondes derrotados", "记录已击败执政官指挥官的仪式基座", "Piédestal rituel suivant les commandants Archontes vaincus", "Ritualsockel zur Erfassung besiegter Archon-Kommandanten", "منصة طقوس تتعقب قادة الأركون المهزومين");
            Add(d, "archon.citadel_short",
                "CITADEL", "CIDADELA", "CIDADELA", "堡垒", "CITADELLE", "ZITADELLE", "القلعة");
            Add(d, "archon.diff_easy",
                "EASY", "FÁCIL", "FÁCIL", "简单", "FACILE", "LEICHT", "سهل");
            Add(d, "archon.diff_hard",
                "HARD", "DIFÍCIL", "DIFÍCIL", "困难", "DIFFICILE", "SCHWER", "صعب");
            Add(d, "archon.diff_normal",
                "NORMAL", "NORMAL", "NORMAL", "普通", "NORMAL", "NORMAL", "عادي");
            Add(d, "archon.dock_body",
                "Docked Armada Units:\n- Archon Siege Dreadnought (High Orbit Berth)\n- Void Scythe Squadron (Active Patrol)\n- Lightning Lance Cruiser (Ready to Deploy)\n\nEmbark to return immediately to the Planetary Mothership and Star Map, or open the War Council to launch a Planetary Conquest RTS assault.", "Unidades da Armada Atracadas:\n- Dreadnought de Cerco Arconde (Berço de Órbita Alta)\n- Esquadrilha Foice do Vazio (Patrulha Ativa)\n- Cruzador Lança de Relâmpago (Pronto para Implantar)\n\nEmbarque para retornar imediatamente à Nave-Mãe Planetária e ao Mapa Estelar, ou abra o Conselho de Guerra para lançar uma Conquista Planetária RTS.", "Unidades da Armada Atracadas:\n- Dreadnought de Cerco Arconde (Berço de Órbita Alta)\n- Esquadrilha Foice do Vazio (Patrulha Ativa)\n- Cruzador Lança de Relâmpago (Pronto para Implantar)\n\nEmbarque para regressar imediatamente à Nave-Mãe Planetária e ao Mapa Estelar, ou abra o Conselho de Guerra para lançar uma Conquista Planetária RTS.", "已停泊的舰队单位：\n- 执政官攻城无畏舰（高轨泊位）\n- 虚空镰刀中队（巡逻执勤）\n- 闪电长矛巡洋舰（准备部署）\n\n登舰即可立即返回行星母舰与星图，或打开战争议会发起行星征服即时战略突袭。", "Unités de l'Armada amarrées :\n- Dreadnought de siège Archonte (Poste en haute orbite)\n- Escadrille Faux du Néant (Patrouille active)\n- Croiseur Lance de Foudre (Prêt au déploiement)\n\nEmbarquez pour retourner immédiatement au vaisseau-mère et à la carte stellaire, ou ouvrez le Conseil de guerre pour lancer un assaut RTS de conquête planétaire.", "Angedockte Armada-Einheiten:\n- Archon-Belagerungs-Dreadnought (Hochorbit-Liegeplatz)\n- Leere-Sensen-Staffel (Aktive Patrouille)\n- Blitzlanzen-Kreuzer (Einsatzbereit)\n\nGehen Sie an Bord, um sofort zum Planeten-Mutterschiff und zur Sternenkarte zurückzukehren, oder öffnen Sie den Kriegsrat für einen RTS-Eroberungsangriff.", "وحدات الأسطول الراسية:\n- مدرعة حصار الأركون (مرسى المدار العالي)\n- سرب منجل الفراغ (دورية نشطة)\n- طراد رمح البرق (جاهز للنشر)\n\nاركب للعودة فورًا إلى السفينة الأم وخريطة النجوم، أو افتح مجلس الحرب لشن هجوم فتح كوكبي.");
            Add(d, "archon.dock_short",
                "SHIP", "NAVE", "NAVE", "星舰", "VAISSEAU", "SCHIFF", "السفينة");
            Add(d, "archon.dock_subtitle",
                "Orbital berth for Siege Dreadnoughts, Void Scythes & Lightning Lances", "Atracadouro orbital de Dreadnoughts, Foices do Vazio e Lanças de Relâmpago", "Atracadouro orbital de Dreadnoughts, Foices do Vazio e Lanças de Relâmpago", "攻城无畏舰、虚空镰刀与闪电长矛的轨道泊位", "Quai orbital pour Dreadnoughts de siège, Faux du Néant et Lances de Foudre", "Orbitaldock für Belagerungs-Dreadnoughts, Leere-Sensen & Blitzlanzen", "مرسى مداري لمدرعات الحصار ومناجل الفراغ ورماح البرق");
            Add(d, "archon.dossier_theater_fmt",
                "Theater: {0} (Tier {1}+)  |  Lane: {2}", "Teatro: {0} (Nível {1}+)  |  Rota: {2}", "Teatro: {0} (Nível {1}+)  |  Rota: {2}", "战区：{0}（{1}+ 阶） |  兵线：{2}", "Théâtre : {0} (Palier {1}+)  |  Voie : {2}", "Schauplatz: {0} (Rang {1}+)  |  Linie: {2}", "المسرح: {0} (رتبة {1}+)  |  المسار: {2}");
            Add(d, "archon.extractor_dev_manifest_hdr",
                "--- DEV: 50 ASSET MANIFEST ---", "--- DEV: MANIFESTO 50 ATIVOS ---", "--- DEV: MANIFESTO 50 ATIVOS ---", "--- DEV：50 项资产清单 ---", "--- DEV : MANIFESTE 50 ASSETS ---", "--- DEV: 50-ASSET-MANIFEST ---", "--- تطوير: بيان الـ 50 أصلًا ---");
            Add(d, "archon.extractor_generals_hdr",
                "--- 6 ARCHON GENERALS ---", "--- 6 GENERAIS ARCONDES ---", "--- 6 GENERAIS ARCONDES ---", "--- 6 名执政官将军 ---", "--- 6 GÉNÉRAUX ARCHONTES ---", "--- 6 ARCHON-GENERÄLE ---", "--- 6 من قادة الأركون ---");
            Add(d, "archon.extractor_player_subtitle",
                "Live Archon extraction and colony resource telemetry", "Telemetria ao vivo da extração Arconde e recursos coloniais", "Telemetria em direto da extração Arconde e recursos coloniais", "执政官提取与殖民地资源实时遥测", "Télémétrie en direct de l'extraction Archonte et des ressources coloniales", "Live-Telemetrie zu Archon-Extraktion und Kolonieressourcen", "القياس المباشر لاستخراج الأركون وموارد المستعمرات");
            Add(d, "archon.extractor_subtitle",
                "Live status of Models/ArchonBase/ + Models/SquadBattle/Base/ + 6 Generals", "Estado ao vivo de Models/ArchonBase/ + Models/SquadBattle/Base/ + 6 Generais", "Estado em direto de Models/ArchonBase/ + Models/SquadBattle/Base/ + 6 Generais", "Models/ArchonBase/ + Models/SquadBattle/Base/ + 6 名将军实时状态", "Statut en direct de Models/ArchonBase/ + Models/SquadBattle/Base/ + 6 généraux", "Live-Status von Models/ArchonBase/ + Models/SquadBattle/Base/ + 6 Generälen", "الحالة المباشرة لـ Models/ArchonBase/ + Models/SquadBattle/Base/ + 6 قادة");
            Add(d, "archon.extractor_summary_fmt",
                "Drive FBXs Loaded: {0}/{1}  |  Generals Drop-In: {2}/6  |  Fallbacks Active: {3}", "FBXs Drive Carregados: {0}/{1}  |  Generais Integrados: {2}/6  |  Substitutos Ativos: {3}", "FBXs Drive Carregados: {0}/{1}  |  Generais Integrados: {2}/6  |  Substitutos Ativos: {3}", "已加载云端 FBX：{0}/{1}  |  将军模型就绪：{2}/6  |  启用替补：{3}", "FBX Drive chargés : {0}/{1}  |  Généraux prêts : {2}/6  |  Secours actifs : {3}", "Geladene Drive-FBX: {0}/{1}  |  Generäle bereit: {2}/6  |  Ersatz aktiv: {3}", "ملفات FBX المحملة: {0}/{1}  |  نماذج القادة: {2}/6  |  البدائل النشطة: {3}");
            Add(d, "archon.extractor_telemetry_hdr",
                "--- EXTRACTION TELEMETRY ---", "--- TELEMETRIA DE EXTRAÇÃO ---", "--- TELEMETRIA DE EXTRAÇÃO ---", "--- 提取遥测 ---", "--- TÉLÉMÉTRIE D'EXTRACTION ---", "--- EXTRAKTIONSTELEMETRIE ---", "--- قياس الاستخراج ---");
            Add(d, "archon.extractor_telemetry_summary_fmt",
                "Colonies: {0}  |  Active Sieges: {1}  |  Defeated Generals: {2}/6", "Colônias: {0}  |  Cercos Ativos: {1}  |  Generais Derrotados: {2}/6", "Colónias: {0}  |  Cercos Ativos: {1}  |  Generais Derrotados: {2}/6", "殖民地：{0}  |  进行中围城：{1}  |  已击败将军：{2}/6", "Colonies : {0}  |  Sièges actifs : {1}  |  Généraux vaincus : {2}/6", "Kolonien: {0}  |  Aktive Belagerungen: {1}  |  Besiegte Generäle: {2}/6", "المستعمرات: {0}  |  الحصارات النشطة: {1}  |  القادة المهزومون: {2}/6");
            Add(d, "archon.launch_failed",
                "Could not launch Planetary Conquest RTS right now.", "Não foi possível iniciar a Conquista Planetária RTS agora.", "Não foi possível iniciar a Conquista Planetária RTS agora.", "当前无法启动行星征服即时战略。", "Impossible de lancer la conquête planétaire RTS pour le moment.", "Die RTS-Planeteneroberung kann derzeit nicht gestartet werden.", "تعذر بدء معركة فتح الكواكب الآن.");
            Add(d, "archon.launch_selected",
                "LAUNCH SELECTED CONQUEST", "LANÇAR CONQUISTA RTS", "LANÇAR CONQUISTA RTS", "启动所选征服战", "LANCER LA CONQUÊTE RTS", "AUSGEWÄHLTE EROBERUNG STARTEN", "بدء الفتح المحدد");
            Add(d, "archon.layer_air",
                "AIR", "AÉREA", "AÉREA", "空中", "AÉRIEN", "LUFT", "جوي");
            Add(d, "archon.layer_cosmic",
                "COSMIC", "CÓSMICA", "CÓSMICA", "宇宙", "COSMIQUE", "KOSMISCH", "كوني");
            Add(d, "archon.layer_ground",
                "GROUND", "SOLO", "SOLO", "地面", "SOL", "BODEN", "أرضي");
            Add(d, "archon.portal_subtitle",
                "Direct breach gate to the Avatar of Malakor", "Portal direto para desafiar o Avatar de Malakor", "Portal direto para desafiar o Avatar de Malakor", "直面马拉科化身之门", "Portail direct vers l'Avatar de Malakor", "Direktes Durchbruchstor zum Avatar von Malakor", "بوابة اختراق مباشرة لمواجهة تجسّد مالاكور");
            Add(d, "archon.portal_warning",
                "WARNING: Entering the Citadel Portal initiates an immediate Tier {0} Planetary Conquest RTS battle against the Avatar of Malakor and his full Imperial Armada.\n\nEnsure your forces master Ground, Air & Cosmic altitude layers, Detectors vs Cloaked units, and Upkeep efficiency.", "ATENÇÃO: Atravessar o Portal da Cidadela inicia uma Batalha RTS Nível {0} imediata contra o Avatar de Malakor e toda a Armada Imperial Arconde.\n\nDomine as camadas Solo/Aérea/Cósmica, Detectores contra Furtivos e eficiência de Manutenção.", "ATENÇÃO: Atravessar o Portal da Cidadela inicia uma Batalha RTS de Nível {0} imediata contra o Avatar de Malakor e toda a Armada Imperial Arconde.\n\nDomine as camadas Solo/Aérea/Cósmica, Detetores contra Furtivos e eficiência de Manutenção.", "警告：穿越堡垒传送门将立即开启 {0} 阶行星征服即时战略决战，直面马拉科化身及执政官帝国全舰队。\n\n请确保部队掌握地面、空中与宇宙三层协同、反隐探测以及维护费效率。", "ATTENTION : Franchir le portail de la citadelle lance immédiatement une bataille RTS de palier {0} contre l'Avatar de Malakor et toute l'Armada impériale Archonte.\n\nMaîtrisez les couches sol/air/cosmos, les détecteurs anti-camouflage et l'efficacité de l'entretien.", "WARNUNG: Das Betreten des Zitadellenportals startet sofort eine Rang-{0}-RTS-Eroberungsschlacht gegen den Avatar von Malakor und seine kaiserliche Armada.\n\nBeherrschen Sie Boden-, Luft- und Kosmosschichten, Detektoren gegen Tarnung sowie die Unterhaltseffizienz.", "تحذير: دخول بوابة القلعة يبدأ فورًا معركة فتح كوكبي من الرتبة {0} ضد تجسّد مالاكور وكامل الأسطول الإمبراطوري للأركون.\n\nاحرص على إتقان الطبقات الأرضية والجوية والكونية، والكواشف ضد التخفي وكفاءة الصيانة.");
            Add(d, "archon.selected_summary_fmt",
                "Selected: {0}{1} | {2} (T{3}) | {4}: {5}", "Alvo: {0}{1} | Teatro: {2} (T{3}) | {4}: {5}", "Alvo: {0}{1} | Teatro: {2} (N{3}) | {4}: {5}", "目标：{0}{1} | 战区：{2}（T{3}） | {4}：{5}", "Cible : {0}{1} | Théâtre : {2} (P{3}) | {4} : {5}", "Ziel: {0}{1} | Schauplatz: {2} (R{3}) | {4}: {5}", "الهدف: {0}{1} | المسرح: {2} (T{3}) | {4}: {5}");
            Add(d, "archon.speed_short",
                "Speed", "Vel.", "Vel.", "速度", "Vit.", "Tempo", "السرعة");
            Add(d, "archon.view_all_generals",
                "VIEW ALL 6 GENERALS", "VER TODOS OS 6 GENERAIS", "VER TODOS OS 6 GENERAIS", "查看全部 6 名将军", "VOIR LES 6 GÉNÉRAUX", "ALLE 6 GENERÄLE ANZEIGEN", "عرض جميع القادة الـ 6");
            Add(d, "archon.view_dossier",
                "VIEW DOSSIER", "VER DOSSIÊ", "VER DOSSIÊ", "查看档案", "VOIR LE DOSSIER", "AKTE ANZEIGEN", "عرض الملف");
            Add(d, "archon.welcome_toast",
                "{0} - Approach the War Table [F] to launch Planetary Conquest RTS.", "{0} - Acesse a Mesa de Guerra [F] para iniciar a Conquista Planetária RTS.", "{0} - Aceda à Mesa de Guerra [F] para iniciar a Conquista Planetária RTS.", "{0} - 靠近战争沙盘 [F] 即可启动行星征服即时战略。", "{0} - Approchez la table de guerre [F] pour lancer la conquête planétaire RTS.", "{0} - Nähern Sie sich dem Kriegstisch [F], um die RTS-Planeteneroberung zu starten.", "{0} - اقترب من طاولة الحرب [F] لبدء فتح الكواكب الاستراتيجي.");

            // =========================================================================
            // ARMOR / ATTACK / LAYERS / RESOURCES / TAGS / TACTICAL / EVENTS / GHOST / HAZARDS / SELECTION / END / HUD / CMD (112)
            // =========================================================================
            Add(d, "arm.divine",
                "Divine", "Divina", "Divina", "神圣", "Divine", "Göttlich", "إلهي");
            Add(d, "arm.fortified",
                "Fortified", "Fortificada", "Fortificada", "城甲", "Fortifiée", "Befestigt", "محصّن");
            Add(d, "arm.heavy",
                "Heavy", "Pesada", "Pesada", "重甲", "Lourde", "Schwer", "ثقيل");
            Add(d, "arm.hero",
                "Hero", "Herói", "Herói", "英雄", "Héros", "Held", "بطل");
            Add(d, "arm.light",
                "Light", "Leve", "Leve", "轻甲", "Légère", "Leicht", "خفيف");
            Add(d, "arm.medium",
                "Medium", "Média", "Média", "中甲", "Moyenne", "Mittel", "متوسط");
            Add(d, "arm.unarmored",
                "Unarmored", "Sem armadura", "Sem armadura", "无甲", "Sans armure", "Ungepanzert", "بلا درع");
            Add(d, "atk.chaos",
                "Chaos", "Caos", "Caos", "混乱", "Chaos", "Chaos", "فوضى");
            Add(d, "atk.hero",
                "Hero", "Herói", "Herói", "英雄", "Héros", "Held", "بطل");
            Add(d, "atk.magic",
                "Magic", "Mágico", "Mágico", "魔法", "Magie", "Magie", "سحري");
            Add(d, "atk.normal",
                "Normal", "Normal", "Normal", "普通", "Normal", "Normal", "عادي");
            Add(d, "atk.pierce",
                "Pierce", "Perfurante", "Perfurante", "穿刺", "Perçant", "Stich", "ثاقب");
            Add(d, "atk.siege",
                "Siege", "Cerco", "Cerco", "攻城", "Siège", "Belagerung", "حصار");
            Add(d, "atk.spell",
                "Spell", "Feitiço", "Feitiço", "法术", "Sort", "Zauber", "تعويذة");
            Add(d, "cmd.autocast_toggle_hint",
                "Right-click to toggle", "Clique dir. alterna", "Clique dir. alterna", "右键切换", "Clic droit pour basculer", "Rechtsklick zum Umschalten", "نقرة يمين للتبديل");
            Add(d, "end.colony_defended",
                "COLONY DEFENDED", "COLÔNIA DEFENDIDA", "COLÓNIA DEFENDIDA", "殖民地守卫成功", "COLONIE DÉFENDUE", "KOLONIE VERTEIDIGT", "تم الدفاع عن المستعمرة");
            Add(d, "end.conquest_lost",
                "The ANU Citadel fell on {0}. Regroup your forces and try again!", "A Cidadela ANU caiu em {0}. Reorganize suas forças e tente novamente!", "A Cidadela ANU caiu em {0}. Reorganize as suas forças e tente novamente!", "ANU 堡垒在 {0} 陷落。请重整部队再战！", "La citadelle ANU est tombée sur {0}. Regroupez vos forces et réessayez !", "Die ANU-Zitadelle ist auf {0} gefallen. Sammeln Sie Ihre Kräfte und versuchen Sie es erneut!", "سقطت قلعة ANU في {0}. أعد تنظيم قواتك وحاول مجددًا!");
            Add(d, "end.conquest_won",
                "The Archon Citadel on {0} fell! Base Mode and Workers UNLOCKED!", "A Cidadela Arconde de {0} foi destruída! Modo Base e Coletores LIBERADOS!", "A Cidadela Arconde de {0} foi destruída! Modo Base e Coletores DESBLOQUEADOS!", "{0} 的执政官堡垒已摧毁！基地模式与采集单位已解锁！", "La citadelle Archonte de {0} est tombée ! Mode base et ouvriers DÉBLOQUÉS !", "Die Archon-Zitadelle auf {0} ist gefallen! Basismodus und Arbeiter FREIGESCHALTET!", "سقطت قلعة الأركون في {0}! تم فتح وضع القاعدة والعمال!");
            Add(d, "end.siege_lost",
                "Archon forces hold the siege on {0}. Regroup and try again.", "As forças Arcondes mantêm o cerco em {0}. Reorganize sua defesa e tente novamente.", "As forças Arcondes mantêm o cerco em {0}. Reorganize a sua defesa e tente novamente.", "执政官军团仍围困着 {0}。请重整防线再战。", "Les forces Archontes maintiennent le siège sur {0}. Regroupez-vous et réessayez.", "Archon-Truppen halten die Belagerung von {0} aufrecht. Sammeln Sie sich und versuchen Sie es erneut.", "لا تزال قوات الأركون تحاصر {0}. أعد التجمع وحاول مجددًا.");
            Add(d, "end.siege_won",
                "ARCHON SIEGE REPELLED ON {0}! Tributes restored to 100%.", "CERCO ARCONDE EXPULSO EM {0}! Tributos restaurados para 100%.", "CERCO ARCONDE REPELIDO EM {0}! Tributos restaurados para 100%.", "成功击退 {0} 的执政官围城！贡品产出恢复至 100%。", "SIÈGE ARCHONTE REPOUSSÉ SUR {0} ! Tributs rétablis à 100 %.", "ARCHON-BELAGERUNG AUF {0} ABGEWEHRT! Tribute auf 100 % wiederhergestellt.", "تم صد حصار الأركون عن {0}! عادت الجزية إلى 100%.");
            Add(d, "end.start_colonization",
                "START COLONIZATION", "INICIAR COLONIZAÇÃO", "INICIAR COLONIZAÇÃO", "开始殖民", "LANCER LA COLONISATION", "KOLONISIERUNG STARTEN", "بدء الاستعمار");
            Add(d, "end.stats_row1",
                "Troops trained: {0}   Kills: {1}   Losses: {2}", "Tropas treinadas: {0}   Inimigos derrotados: {1}   Perdas: {2}", "Tropas treinadas: {0}   Inimigos derrotados: {1}   Perdas: {2}", "训练部队：{0}   击杀：{1}   损失：{2}", "Troupes formées : {0}   Éliminations : {1}   Pertes : {2}", "Ausgebildet: {0}   Besiegt: {1}   Verluste: {2}", "الوحدات المدربة: {0}   القتلى: {1}   الخسائر: {2}");
            Add(d, "end.stats_row2",
                "Creeps killed: {0}   Archon Generals: {1}", "Criaturas eliminadas: {0}   Generais Arcondes: {1}", "Criaturas eliminadas: {0}   Generais Arcondes: {1}", "击杀野怪：{0}   执政官将军：{1}", "Monstres neutres : {0}   Généraux Archontes : {1}", "Neutrale besiegt: {0}   Archon-Generäle: {1}", "الوحوش المهزومة: {0}   قادة الأركون: {1}");
            Add(d, "end.stats_row3",
                "Relays captured: {0}   Relays held at end: {1}", "Relés capturados: {0}   Relés mantidos no fim: {1}", "Relés capturados: {0}   Relés mantidos no fim: {1}", "夺取中继站：{0}   终局控制：{1}", "Relais capturés : {0}   Relais détenus à la fin : {1}", "Relais erobert: {0}   Relais am Ende gehalten: {1}", "المرحلات المأسورة: {0}   المحتفظ بها عند النهاية: {1}");
            Add(d, "end.terra_nova_lost",
                "The ANU Base fell on Terra Nova. Regroup your Mining Robots, Soldiers and Heroes!", "A Base ANU caiu em Terra Nova. Reorganize seus Robôs Mineradores, Soldados e Heróis!", "A Base ANU caiu em Terra Nova. Reorganize os seus Robôs Mineiros, Soldados e Heróis!", "新地球的 ANU 基地失守。请重整你的采矿机器人、士兵与英雄！", "La base ANU est tombée sur Terra Nova. Regroupez vos robots mineurs, soldats et héros !", "Die ANU-Basis auf Terra Nova ist gefallen. Sammeln Sie Bergbauroboter, Soldaten und Helden!", "سقطت قاعدة ANU في تيرا نوفا. أعد تنظيم روبوتات التعدين والجنود والأبطال!");
            Add(d, "end.terra_nova_won",
                "TERRA NOVA CONQUERED! Enemy Base destroyed - Passive Mineral & Organic Income ACTIVATED!", "TERRA NOVA CONQUISTADA! A Base Inimiga foi destruída - Renda Passiva de Minerais e Matéria Orgânica ATIVADA!", "TERRA NOVA CONQUISTADA! A Base Inimiga foi destruída - Rendimento Passivo de Minerais e Matéria Orgânica ATIVADO!", "新地球已征服！敌方基地已被摧毁——矿物与有机物被动收益已激活！", "TERRA NOVA CONQUISE ! Base ennemie détruite - Revenu passif de minéraux et matière organique ACTIVÉ !", "TERRA NOVA EROBERT! Feindbasis zerstört - Passives Mineralien- & Organik-Einkommen AKTIVIERT!", "تم فتح تيرا نوفا! دُمّرت قاعدة العدو - تم تفعيل الدخل السلبي للمعادن والمادة العضوية!");
            Add(d, "evt.building_complete",
                "Construction complete: {0}", "Construção concluída: {0}", "Construção concluída: {0}", "建造完成：{0}", "Construction terminée : {0}", "Bau abgeschlossen: {0}", "اكتمل البناء: {0}");
            Add(d, "evt.hero_fell",
                "{0} fell! Revives at Base in {1} s.", "{0} caiu! Renasce no Bastião em {1} s.", "{0} caiu! Renasce no Bastião em {1} s.", "{0} 阵亡！将于 {1} 秒后在基地复活。", "{0} est tombé ! Réanimation à la base dans {1} s.", "{0} ist gefallen! Wiederbelebung in der Basis in {1} s.", "سقط {0}! سيعود للحياة في القاعدة خلال {1} ث.");
            Add(d, "evt.hero_level_up",
                "{0} reached level {1}!", "{0} alcançou o nível {1}!", "{0} atingiu o nível {1}!", "{0} 升至 {1} 级！", "{0} atteint le niveau {1} !", "{0} hat Stufe {1} erreicht!", "وصل {0} إلى المستوى {1}!");
            Add(d, "evt.hero_revived",
                "{0} returned to the battlefield!", "{0} voltou ao campo de batalha!", "{0} regressou ao campo de batalha!", "{0} 已重返战场！", "{0} est de retour sur le champ de bataille !", "{0} ist auf das Schlachtfeld zurückgekehrt!", "عاد {0} إلى ساحة المعركة!");
            Add(d, "evt.new_ability",
                "New ability: {0}!", "Nova habilidade: {0}!", "Nova habilidade: {0}!", "解锁新技能：{0}！", "Nouvelle compétence : {0} !", "Neue Fähigkeit: {0}!", "مهارة جديدة: {0}!");
            Add(d, "evt.research_complete",
                "Research complete: {0} (level {1})", "Pesquisa concluída: {0} (nível {1})", "Investigação concluída: {0} (nível {1})", "研究完成：{0}（{1} 级）", "Recherche terminée : {0} (niveau {1})", "Forschung abgeschlossen: {0} (Stufe {1})", "اكتمل البحث: {0} (المستوى {1})");
            Add(d, "evt.space_jump",
                "(Space to jump)", "(Espaço para ir até lá)", "(Espaço para saltar para lá)", "（按空格跳转）", "(Espace pour y aller)", "(Leertaste zum Springen)", "(المسافة للانتقال)");
            Add(d, "ghost.cost_both",
                "{0} Minerals, {1} Metals", "{0} Minerais, {1} Metais", "{0} Minerais, {1} Metais", "{0} 矿物、{1} 金属", "{0} minéraux, {1} métaux", "{0} Mineralien, {1} Metalle", "{0} معادن، {1} فلزات");
            Add(d, "ghost.cost_minerals",
                "{0} Minerals", "{0} Minerais", "{0} Minerais", "{0} 矿物", "{0} minéraux", "{0} Mineralien", "{0} معادن");
            Add(d, "ghost.place_blocked",
                "{0} ({1}) - BLOCKED: {2}", "{0} ({1}) - BLOQUEADO: {2}", "{0} ({1}) - BLOQUEADO: {2}", "{0}（{1}）- 无法放置：{2}", "{0} ({1}) - BLOQUÉ : {2}", "{0} ({1}) - BLOCKIERT: {2}", "{0} ({1}) - محظور: {2}");
            Add(d, "ghost.place_ok",
                "{0} ({1}) - Left-click confirms | Shift queues | Right-click cancels", "{0} ({1}) - Clique esquerdo confirma | Shift encadeia fila | Botão direito cancela", "{0} ({1}) - Clique esquerdo confirma | Shift encadeia fila | Botão direito cancela", "{0}（{1}）- 左键确认 | Shift 连续放置 | 右键取消", "{0} ({1}) - Clic gauche confirme | Shift enchaîne | Clic droit annule", "{0} ({1}) - Linksklick bestätigt | Shift reiht ein | Rechtsklick bricht ab", "{0} ({1}) - نقرة يسار للتأكيد | Shift للتكرار | نقرة يمين للإلغاء");
            Add(d, "hazard.aether",
                "AETHER FISSURE", "FISSURA DE ÉTER", "FISSURA DE ÉTER", "以太裂隙", "FISSURE D'ÉTHER", "ÄTHERRISS", "صدع الأثير");
            Add(d, "hazard.aether_fissure",
                "[BIOME HAZARD] Aether Fissure incoming! Move units clear.", "[PERIGO DE BIOMA] Fissura de Éter iminente! Afaste suas unidades.", "[PERIGO DE BIOMA] Fissura de Éter iminente! Afaste as suas unidades.", "[生态危险] 以太裂隙即将爆发！请撤离单位。", "[DANGER DE BIOME] Fissure d'éther imminente ! Éloignez vos unités.", "[BIOM-GEFAHR] Ätherriss steht bevor! Einheiten in Sicherheit bringen.", "[خطر بيئي] صدع الأثير قادم! أبعد وحداتك فورًا.");
            Add(d, "hazard.anomaly",
                "[BIOME HAZARD] Anomaly incoming! Move units clear.", "[PERIGO DE BIOMA] Anomalia iminente! Afaste suas unidades.", "[PERIGO DE BIOMA] Anomalia iminente! Afaste as suas unidades.", "[生态危险] 异常能量即将来袭！请撤离单位。", "[DANGER DE BIOME] Anomalie imminente ! Éloignez vos unités.", "[BIOM-GEFAHR] Anomalie steht bevor! Einheiten in Sicherheit bringen.", "[خطر بيئي] شذوذ قادم! أبعد وحداتك فورًا.");
            Add(d, "hazard.banner_fmt",
                "[BIOME HAZARD] {0} in {1}s!", "[PERIGO DE BIOMA] {0} em {1}s!", "[PERIGO DE BIOMA] {0} em {1}s!", "[生态危机] {0} 将在 {1}秒后袭来！", "[DANGER BIOME] {0} dans {1}s !", "[BIOM-GEFAHR] {0} in {1}s!", "[خطر حيوي] {0} خلال {1}ث!");
            Add(d, "hazard.ionic",
                "IONIC TIDE", "MARÉ IÔNICA", "MARÉ IÓNICA", "离子潮汐", "MARÉE IONIQUE", "IONENFLUT", "مد أيوني");
            Add(d, "hazard.ionic_tide",
                "[BIOME HAZARD] Ionic Tide incoming! Move units clear.", "[PERIGO DE BIOMA] Maré Iônica iminente! Afaste suas unidades.", "[PERIGO DE BIOMA] Maré Iónica iminente! Afaste as suas unidades.", "[生态危险] 离子潮汐即将袭来！请撤离单位。", "[DANGER DE BIOME] Marée ionique imminente ! Éloignez vos unités.", "[BIOM-GEFAHR] Ionenflut steht bevor! Einheiten in Sicherheit bringen.", "[خطر بيئي] مد أيوني قادم! أبعد وحداتك فورًا.");
            Add(d, "hazard.magma",
                "MAGMA PULSE", "PULSO DE MAGMA", "PULSO DE MAGMA", "岩浆脉冲", "IMPULSION MAGMA", "MAGMAPULS", "نبضة صهارة");
            Add(d, "hazard.magma_pulse",
                "[BIOME HAZARD] Magma Pulse incoming! Move units clear.", "[PERIGO DE BIOMA] Pulso de Magma iminente! Afaste suas unidades.", "[PERIGO DE BIOMA] Pulso de Magma iminente! Afaste as suas unidades.", "[生态危险] 岩浆脉冲即将爆发！请撤离单位。", "[DANGER DE BIOME] Impulsion de magma imminente ! Éloignez vos unités.", "[BIOM-GEFAHR] Magmapuls steht bevor! Einheiten in Sicherheit bringen.", "[خطر بيئي] نبضة صهارة قادمة! أبعد وحداتك فورًا.");
            Add(d, "hazard.spore",
                "SPORE STORM", "TEMPESTADE DE ESPOROS", "TEMPESTADE DE ESPOROS", "孢子风暴", "TEMPÊTE DE SPORES", "SPORENSTURM", "عاصفة أبواغ");
            Add(d, "hazard.spore_storm",
                "[BIOME HAZARD] Spore Storm incoming! Move units clear.", "[PERIGO DE BIOMA] Tempestade de Esporos iminente! Afaste suas unidades.", "[PERIGO DE BIOMA] Tempestade de Esporos iminente! Afaste as suas unidades.", "[生态危险] 孢子风暴即将来袭！请撤离单位。", "[DANGER DE BIOME] Tempête de spores imminente ! Éloignez vos unités.", "[BIOM-GEFAHR] Sporensturm steht bevor! Einheiten in Sicherheit bringen.", "[خطر بيئي] عاصفة أبواغ قادمة! أبعد وحداتك فورًا.");
            Add(d, "hud.army_chip",
                "{0} Army: {1}", "{0} Exército: {1}", "{0} Exército: {1}", "{0} 军队：{1}", "{0} Armée : {1}", "{0} Armee: {1}", "{0} الجيش: {1}");
            Add(d, "hud.bar_bestiary",
                "[L] BESTIARY", "[L] BESTIÁRIO", "[L] BESTIÁRIO", "[L] 图鉴", "[L] BESTIAIRE", "[L] BESTIARIUM", "[L] سجل الوحوش");
            Add(d, "hud.bar_classes",
                "[T] CLASSES ({0})", "[T] CLASSES ({0})", "[T] CLASSES ({0})", "[T] 职业 ({0})", "[T] CLASSES ({0})", "[T] KLASSEN ({0})", "[T] الفئات ({0})");
            Add(d, "hud.bar_monships",
                "[N] MONSTERS/SHIPS", "[N] MONSTROS/NAVES", "[N] MONSTROS/NAVES", "[N] 怪物/星舰", "[N] MONSTRES/VAIS.", "[N] MONSTER/SCHIFFE", "[N] الوحوش/السفن");
            Add(d, "hud.bar_techtree",
                "[K] TECH TREE", "[K] ÁRVORE TECH", "[K] ÁRVORE TECH", "[K] 科技树", "[K] ARBRE TECH", "[K] TECH-BAUM", "[K] شجرة التقنية");
            Add(d, "hud.exp_prompt",
                "Select units: drag a box or click.", "Selecione unidades: arraste uma caixa ou clique.", "Selecione unidades: arraste uma caixa ou clique.", "选择单位：框选或点击。", "Sélectionnez des unités : encadrez ou cliquez.", "Einheiten wählen: Rahmen ziehen oder klicken.", "حدد الوحدات: اسحب إطارًا أو انقر.");
            Add(d, "hud.exp_title",
                "ANU Expedition", "Expedição ANU", "Expedição ANU", "ANU 远征队", "Expédition ANU", "ANU-Expedition", "حملة ANU");
            Add(d, "hud.gq_empty",
                "No active orders.", "Nenhuma ordem ativa.", "Nenhuma ordem ativa.", "当前无进行中命令。", "Aucun ordre actif.", "Keine aktiven Befehle.", "لا توجد أوامر نشطة.");
            Add(d, "hud.gq_title",
                "GLOBAL QUEUE (RMB=CANCEL)", "FILA GLOBAL (DIR=CANC.)", "FILA GLOBAL (DIR=CANC.)", "全局队列 (右键取消)", "FILE GLOBALE (CD=ANNUL.)", "GLOB. SCHLANGE (RMB=ABBR.)", "القائمة العامة (يمين=إلغاء)");
            Add(d, "hud.idle_chip",
                "Idle: {0} [.]", "Ociosos: {0} [.]", "Ociosos: {0} [.]", "空闲：{0} [.]", "Inactifs : {0} [.]", "Untätig: {0} [.]", "خاملون: {0} [.]");
            Add(d, "hud.multi_overflow",
                "{0}: {1}  (+{2} more)", "{0}: {1}  (+{2} extra)", "{0}: {1}  (+{2} extra)", "{0}：{1}（另 {2} 个）", "{0} : {1}  (+{2} autres)", "{0}: {1}  (+{2} weitere)", "{0}: {1}  (+{2} إضافية)");
            Add(d, "hud.queue_cancel_tip",
                "<b>{0}</b> ({1}%)\nClick to cancel and refund.", "<b>{0}</b> ({1}%)\nClique para cancelar e reembolsar.", "<b>{0}</b> ({1}%)\nClique para cancelar e reembolsar.", "<b>{0}</b> ({1}%)\n点击取消并返还资源。", "<b>{0}</b> ({1} %)\nCliquez pour annuler et rembourser.", "<b>{0}</b> ({1} %)\nKlicken zum Abbrechen & Erstatten.", "<b>{0}</b> ({1}%)\nانقر للإلغاء والاسترداد.");
            Add(d, "hud.supply_full",
                "SUPPLY FULL!", "SUPRIMENTO CHEIO!", "SUPRIMENTO CHEIO!", "补给已满！", "RAVIT. PLEIN !", "VERSORGUNG VOLL!", "الإمداد ممتلئ!");
            Add(d, "hud.under_attack_chip",
                "UNDER ATTACK [Space]", "SOB ATAQUE [Espaço]", "SOB ATAQUE [Espaço]", "遭受攻击 [Space]", "ATTAQUÉ [Space]", "ANGRIFF [Space]", "تحت الهجوم [Space]");
            Add(d, "hud.under_attack_multi",
                "UNDER ATTACK ({0}) [Space]", "SOB ATAQUE ({0}) [Espaço]", "SOB ATAQUE ({0}) [Espaço]", "遭受攻击 ({0}) [Space]", "ATTAQUÉ ({0}) [Space]", "ANGRIFF ({0}) [Space]", "تحت الهجوم ({0}) [Space]");
            Add(d, "hud.upkeep_high",
                "HIGH", "ALTO", "ALTO", "高", "ÉLEVÉ", "HOCH", "مرتفع");
            Add(d, "hud.upkeep_low",
                "LOW", "BAIXO", "BAIXO", "低", "BAS", "NIEDRIG", "منخفض");
            Add(d, "hud.upkeep_none",
                "NONE", "LIVRE", "LIVRE", "无", "AUCUN", "KEINE", "بلا");
            Add(d, "hud.waves_manual",
                "Waves: Manual", "Ondas: Manual", "Vagas: Manual", "波次：手动", "Vagues : Manuel", "Wellen: Manuell", "الموجات: يدوي");
            Add(d, "layer.air",
                "AIR", "AÉREA", "AÉREA", "空中", "AÉRIEN", "LUFT", "جوي");
            Add(d, "layer.cosmic",
                "COSMIC", "CÓSMICA", "CÓSMICA", "宇宙", "COSMIQUE", "KOSMISCH", "كوني");
            Add(d, "layer.ground",
                "GROUND", "SOLO", "SOLO", "地面", "SOL", "BODEN", "أرضي");
            Add(d, "res.crystal_dust",
                "Crystal Dust", "Pó de Cristal", "Pó de Cristal", "晶尘", "Poussière de cristal", "Kristallstaub", "غبار الكريستال");
            Add(d, "res.dust",
                "Dust", "Pó", "Pó", "星尘", "Poussière", "Staub", "غبار");
            Add(d, "sel.archon",
                "Archon", "Arconde", "Arconde", "执政官", "Archonte", "Archon", "الأركون");
            Add(d, "sel.archon_general",
                "Archon General", "General Arconde", "General Arconde", "执政官将军", "Général Archonte", "Archon-General", "قائد الأركون");
            Add(d, "sel.carrying",
                "Carrying", "Carregando", "A carregar", "携带中", "Transporte", "Trägt", "يحمل");
            Add(d, "sel.neutral",
                "neutral", "neutro", "neutro", "中立", "neutre", "neutral", "محايد");
            Add(d, "sel.neutral_creep",
                "Level {0} creature - hero XP and mineral bounty.", "Criatura nível {0} - XP para campeões e minerais de recompensa.", "Criatura nível {0} - XP para campeões e minerais de recompensa.", "{0} 级生物——击败可获得英雄经验与矿物赏金。", "Créature de niveau {0} - XP de héros et prime en minéraux.", "Kreatur Stufe {0} - Helden-EP und Mineralien-Kopfgeld.", "مخلوق مستوى {0} - يمنح خبرة للأبطال ومكافأة معادن.");
            Add(d, "sel.party_hero",
                "Party Hero", "Campeão do Grupo", "Campeão do Grupo", "小队英雄", "Héros du groupe", "Gruppenheld", "بطل الفريق");
            Add(d, "sel.remaining",
                "Remaining: {0} / {1}", "Restante: {0} / {1}", "Restante: {0} / {1}", "剩余：{0} / {1}", "Restant : {0} / {1}", "Verbleibend: {0} / {1}", "المتبقي: {0} / {1}");
            Add(d, "sel.res_metals",
                "Metal vein: Mining Robots extract metals back to base.", "Veio de metal: Robôs Mineradores extraem metal e levam até a base.", "Veio de metal: Robôs Mineiros extraem metal e levam até à base.", "金属矿脉：采矿机器人开采金属并运回基地。", "Filon de métal : les robots mineurs extraient le métal vers la base.", "Metallader: Bergbauroboter fördern Metall zurück zur Basis.", "عرق فلزات: تستخرج روبوتات التعدين الفلزات وتنقلها للقاعدة.");
            Add(d, "sel.res_minerals",
                "Mineral field: Mining Robots extract minerals back to base.", "Campo de minerais: Robôs Mineradores extraem minerais e levam até a base.", "Campo de minerais: Robôs Mineiros extraem minerais e levam até à base.", "矿物矿区：采矿机器人开采矿物并运回基地。", "Champ de minéraux : les robots mineurs extraient les minéraux vers la base.", "Mineralfeld: Bergbauroboter fördern Mineralien zurück zur Basis.", "حقل معادن: تستخرج روبوتات التعدين المعادن وتنقلها للقاعدة.");
            Add(d, "sel.res_organic",
                "Organic node: Mining Robots extract organic matter back to base.", "Nódulo de Matéria Orgânica: Robôs Mineradores extraem matéria orgânica e entregam na base.", "Nódulo de Matéria Orgânica: Robôs Mineiros extraem matéria orgânica e entregam na base.", "有机节点：采矿机器人采集有机物并运回基地。", "Nœud organique : les robots mineurs extraient la matière organique vers la base.", "Organischer Knoten: Bergbauroboter fördern organische Materie zur Basis.", "عقدة عضوية: تستخرج روبوتات التعدين المادة العضوية وتنقلها للقاعدة.");
            Add(d, "sel.shield",
                "Shield", "Escudo", "Escudo", "护盾", "Bouclier", "Schild", "الدرع");
            Add(d, "sel.speed",
                "Speed", "Velocidade", "Velocidade", "速度", "Vitesse", "Tempo", "السرعة");
            Add(d, "tactical.alpha",
                "ALPHA", "ALFA", "ALFA", "阿尔法", "ALPHA", "ALPHA", "ألفا");
            Add(d, "tactical.archon",
                "ARCHON", "ARCONDE", "ARCONDE", "执政官", "ARCHONTE", "ARCHON", "أركون");
            Add(d, "tactical.atk_move",
                "[A] ATK-MOVE", "[A] ATQ-MOVER", "[A] ATQ-MOVER", "[A] 移动攻击", "[A] ATQ-DÉPL.", "[A] ANGR-BEW.", "[A] هجوم وتحرك");
            Add(d, "tactical.atk_on",
                "[A] ATK: ON", "[A] ATQ: ATIVO", "[A] ATQ: ATIVO", "[A] 攻移：开", "[A] ATQ : ACTIF", "[A] ANGR: EIN", "[A] هجوم: تشغيل");
            Add(d, "tactical.contested",
                "CONTEST", "DISPUTA", "DISPUTA", "争夺中", "CONTESTÉ", "UMKÄMPFT", "متنازع");
            Add(d, "tactical.enemy_orbital",
                "[ALERT] Enemy orbital strike detected!", "[ALERTA] Ataque orbital inimigo detectado!", "[ALERTA] Ataque orbital inimigo detetado!", "[警报] 检测到敌方轨道打击！", "[ALERTE] Frappe orbitale ennemie détectée !", "[ALARM] Feindlicher Orbitalschlag erkannt!", "[إنذار] تم رصد ضربة مدارية معادية!");
            Add(d, "tactical.neutral",
                "NEUTRAL", "NEUTRO", "NEUTRO", "中立", "NEUTRE", "NEUTRAL", "محايد");
            Add(d, "tactical.orbital_locked",
                "[ORBITAL] Beam locked! Impact in 1.8s.", "[ORBITAL] Feixe travado! Impacto em 1.8s.", "[ORBITAL] Feixe fixado! Impacto em 1,8s.", "[轨道] 光束已锁定！1.8秒后撞击。", "[ORBITAL] Faisceau verrouillé ! Impact dans 1,8 s.", "[ORBITAL] Strahl erfasst! Einschlag in 1,8 s.", "[مداري] تم قفل الشعاع! الارتطام خلال 1.8 ث.");
            Add(d, "tactical.orbital_targeting",
                "[O] TARGETING", "[O] MIRA ATIVA", "[O] MIRA ATIVA", "[O] 瞄准中", "[O] CIBLAGE", "[O] ZIELEN", "[O] تصويب");
            Add(d, "tactical.relay",
                "RELAY", "RELÉ", "RELÉ", "中继站", "RELAIS", "RELAIS", "مرحل");
            Add(d, "tag.armored",
                "ARMOR.", "BLIND.", "BLIND.", "重甲", "BLINDÉ", "GEPANZ.", "مدرّع");
            Add(d, "tag.biological",
                "BIO.", "BIO.", "BIO.", "生物", "BIO.", "BIO.", "حيوي");
            Add(d, "tag.cloaked",
                "CLOAKED", "FURTIVO", "FURTIVO", "隐身", "CAMOUFLÉ", "GETARNT", "متخفي");
            Add(d, "tag.detector",
                "DETECTOR", "DETECTOR", "DETETOR", "探测", "DÉTECTEUR", "DETEKTOR", "كاشف");
            Add(d, "tag.ensnared",
                "ENSNARED", "PRESO", "PRESO", "诱捕", "IMMOBILISÉ", "GEFESSELT", "مقيد");
            Add(d, "tag.heroic",
                "HEROIC", "HERÓICO", "HEROICO", "英雄", "HÉROÏQUE", "HELDENH.", "بطولي");
            Add(d, "tag.hover",
                "HOVER", "FLUTUA", "FLUTUA", "悬浮", "FLOTT.", "SCHWEB.", "طافٍ");
            Add(d, "tag.light",
                "LIGHT", "LEVE", "LEVE", "轻甲", "LÉGER", "LEICHT", "خفيف");
            Add(d, "tag.magic_immune",
                "MAGIC IMM.", "IMUNE MAG.", "IMUNE MAG.", "魔免", "IMM. MAGIE", "MAGIEIMM.", "حصانة سحر");
            Add(d, "tag.massive",
                "MASSIVE", "MASSIVO", "MASSIVO", "巨型", "MASSIF", "MASSIV", "ضخم");
            Add(d, "tag.mechanical",
                "MECH.", "MEC.", "MEC.", "机械", "MÉCA.", "MECH.", "آلي");
            Add(d, "tag.psionic",
                "PSIONIC", "PSIÔNICO", "PSIÓNICO", "灵能", "PSION.", "PSION.", "نفسي");
            Add(d, "tag.pulled",
                "PULLED", "PUXADO", "PUXADO", "牵引", "ATTIRÉ", "GEZOGEN", "مسحوب");
            Add(d, "tag.revealed",
                "REVEALED", "REVELADO", "REVELADO", "显形", "RÉVÉLÉ", "AUFGEDECKT", "مكشوف");
            Add(d, "tag.siege",
                "SIEGE", "CERCO", "CERCO", "攻城", "SIÈGE", "BELAGERUNG", "حصار");
            Add(d, "tag.structure",
                "STRUCT.", "ESTRUT.", "ESTRUT.", "建筑", "STRUCT.", "GEBÄUDE", "بناء");
            Add(d, "tag.suicide",
                "SUICIDE", "SUICIDA", "SUICIDA", "自爆", "SUICIDE", "SELBSTZER.", "انتحاري");
            Add(d, "tag.summoned",
                "SUMMON.", "INVOC.", "INVOC.", "召唤", "INVOQ.", "BESCHW.", "مستدعى");
            Add(d, "tag.transport",
                "TRANSP.", "TRANSP.", "TRANSP.", "运输", "TRANSP.", "TRANSP.", "نقل");

            // =========================================================================
            // BRIEFING MODAL (briefing.*) (54)
            // =========================================================================
            Add(d, "briefing.ai_difficulty",
                "ARCHON AI DIFFICULTY: ", "DIFICULDADE DA IA ARCONDE: ", "DIFICULDADE DA IA ARCONDE: ", "执政官 AI 难度：", "DIFFICULTÉ IA ARCHONTE : ", "ARCHON-KI-SCHWIERIGKEIT: ", "صعوبة ذكاء الأركون: ");
            Add(d, "briefing.anu_head",
                "ANU BASE | SOVEREIGN EXPEDITION (YOUR ARMY)", "BASE ANU | EXPEDIÇÃO SOBERANA (SEU EXÉRCITO)", "BASE ANU | EXPEDIÇÃO SOBERANA (O SEU EXÉRCITO)", "ANU 基地 | 主权远征军（你的部队）", "BASE ANU | EXPÉDITION SOUVERAINE (VOTRE ARMÉE)", "ANU-BASIS | SOUVERÄNE EXPEDITION (IHRE ARMEE)", "قاعدة ANU | الحملة السيادية (جيشك)");
            Add(d, "briefing.archon_fortress_desc",
                "Cathedral Citadel, 4 Crimson Spire Towers, Crypt ({0} exclusive/Lot D troops), Abyss Pit ({1} Monsters) and Orbital Dock ({2} Ships).", "Cidadela Catedral, 4 Torres Espinho Carmesim, Cripta ({0} exclusivas/Lote D), Fossa Abissal ({1} Monstros) e Doca Orbital ({2} Naves da Armada Arconde).", "Cidadela Catedral, 4 Torres Espinho Carmesim, Cripta ({0} exclusivas/Lote D), Fossa Abissal ({1} Monstros) e Doca Orbital ({2} Naves da Armada Arconde).", "大教堂堡垒、4 座绯红尖塔、地穴（{0} 专属/D批部队）、深渊裂坑（{1} 怪物）与轨道泊位（{2} 舰船）。", "Citadelle-cathédrale, 4 flèches cramoisies, crypte ({0} exclusives/lot D), fosse abyssale ({1} monstres) et quai orbital ({2} vaisseaux).", "Kathedralen-Zitadelle, 4 Karminspitztürme, Krypta ({0} exklusive/Los-D-Truppen), Abgrundgrube ({1} Monster) und Orbitaldock ({2} Schiffe).", "قلعة الكاتدرائية، 4 أبراج شوكية قرمزية، السرداب ({0} قوات حصرية/دفعة D)، حفرة الهاوية ({1} وحوش) والرصيف المداري ({2} سفن).");
            Add(d, "briefing.archon_fortress_title",
                "Archon Cathedral Fortress (NE)", "Fortaleza Catedral Arconde (NE)", "Fortaleza Catedral Arconde (NE)", "执政官大教堂要塞（东北）", "Forteresse-cathédrale Archonte (NE)", "Archon-Kathedralenfestung (NO)", "قلعة كاتدرائية الأركون (شمال شرق)");
            Add(d, "briefing.archon_generals_head",
                "ARCHON GENERALS ASSIGNED TO {0} ({1})", "GENERAIS ARCONDES DESIGNADOS PARA {0} ({1})", "GENERAIS ARCONDES DESIGNADOS PARA {0} ({1})", "派驻 {0} 的执政官将军（{1}）", "GÉNÉRAUX ARCHONTES ASSIGNÉS À {0} ({1})", "ARCHON-GENERÄLE AUF {0} ({1})", "قادة الأركون المعينون في {0} ({1})");
            Add(d, "briefing.archon_head",
                "ARCHON BASE | ENEMY FORCE & DEFENDING GENERALS", "BASE ARCONDE | FORÇA CONTRÁRIA & GENERAIS DEFENSORES", "BASE ARCONDE | FORÇA ADVERSÁRIA & GENERAIS DEFENSORES", "执政官基地 | 敌方兵力与守备将军", "BASE ARCHONTE | FORCE ENNEMIE ET GÉNÉRAUX DÉFENSEURS", "ARCHON-BASIS | FEINDTRUPPEN & VERTEIDIGENDE GENERÄLE", "قاعدة الأركون | قوة العدو والقادة المدافعون");
            Add(d, "briefing.biome_meta",
                "{0} | Rarity {1} | Min Lv. {2}", "{0} | Raridade {1} | Nível Mín. {2}", "{0} | Raridade {1} | Nível Mín. {2}", "{0} | 稀有度 {1} | 最低等级 {2}", "{0} | Rareté {1} | Niv. min. {2}", "{0} | Seltenheit {1} | Min. St. {2}", "{0} | الندرة {1} | أدنى مستوى {2}");
            Add(d, "briefing.diff_easy",
                "EASY", "FÁCIL", "FÁCIL", "简单", "FACILE", "LEICHT", "سهل");
            Add(d, "briefing.diff_hard",
                "HARD", "DIFÍCIL", "DIFÍCIL", "困难", "DIFFICILE", "SCHWER", "صعب");
            Add(d, "briefing.diff_normal",
                "NORMAL", "NORMAL", "NORMAL", "普通", "NORMAL", "NORMAL", "عادي");
            Add(d, "briefing.empire_head",
                "GALACTIC EMPIRE ({0} COLONIES)", "IMPÉRIO GALÁCTICO ({0} COLÔNIAS)", "IMPÉRIO GALÁCTICO ({0} COLÓNIAS)", "星际帝国（{0} 处殖民地）", "EMPIRE GALACTIQUE ({0} COLONIES)", "GALAKTISCHES IMPERIUM ({0} KOLONIEN)", "الإمبراطورية المجرية ({0} مستعمرات)");
            Add(d, "briefing.empire_vals",
                "+{0:0}% prod  /  -{1:0}% warp  /  +{2} starting RTS supply", "+{0:0}% prod  /  -{1:0}% dobra  /  +{2} sup. RTS inicial", "+{0:0}% prod  /  -{1:0}% salto  /  +{2} sup. RTS inicial", "+{0:0}% 产能  /  -{1:0}% 跃迁耗费  /  +{2} 初始补给", "+{0:0}% prod  /  -{1:0}% saut  /  +{2} ravit. RTS initial", "+{0:0}% Prod  /  -{1:0}% Sprung  /  +{2} Start-Versorgung", "+{0:0}% إنتاج  /  -{1:0}% قفز  /  +{2} إمداد ابتدائي");
            Add(d, "briefing.frontier_sector",
                "Frontier Sector", "Setor de Fronteira", "Setor de Fronteira", "边境星区", "Secteur frontalier", "Grenzsektor", "قطاع الحدود");
            Add(d, "briefing.general_meta",
                "Archetype: {0}  |  HP {1:0}  |  DMG {2}  |  Range {3:0.#}m", "Arquétipo: {0}  |  Vida {1:0}  |  Dano {2}  |  Alcance {3:0.#}m", "Arquétipo: {0}  |  Vida {1:0}  |  Dano {2}  |  Alcance {3:0.#}m", "类型：{0}  |  生命 {1:0}  |  伤害 {2}  |  射程 {3:0.#}m", "Archétype : {0}  |  PV {1:0}  |  Dégâts {2}  |  Portée {3:0.#}m", "Archetyp: {0}  |  LP {1:0}  |  Schaden {2}  |  Reichw. {3:0.#}m", "النمط: {0}  |  الصحة {1:0}  |  الضرر {2}  |  المدى {3:0.#}م");
            Add(d, "briefing.hazard_active",
                "[BIOME HAZARD] {0} every {1:0}s (dmg {2}, radius {3:0.#}m)", "[ALERTA DE BIOMA] {0} a cada {1:0}s (dano {2}, raio {3:0.#}m)", "[ALERTA DE BIOMA] {0} a cada {1:0}s (dano {2}, raio {3:0.#}m)", "[生态警报] 每 {1:0} 秒触发 {0}（伤害 {2}，半径 {3:0.#}m）", "[ALERTE BIOME] {0} toutes les {1:0}s (dég. {2}, rayon {3:0.#}m)", "[BIOM-ALARM] {0} alle {1:0}s (Schaden {2}, Radius {3:0.#}m)", "[إنذار بيئي] {0} كل {1:0} ث (ضرر {2}، نطاق {3:0.#}م)");
            Add(d, "briefing.hazard_aether",
                "Aether Fissure (stun)", "Fissura de Éter (atordoamento)", "Fissura de Éter (atordoamento)", "以太裂隙（眩晕）", "Fissure d'éther (étourdissement)", "Ätherriss (Betäubung)", "صدع الأثير (ذهول)");
            Add(d, "briefing.hazard_ionic",
                "Ionic Tide (stun)", "Maré Iônica (atordoamento)", "Maré Iónica (atordoamento)", "离子潮汐（眩晕）", "Marée ionique (étourdissement)", "Ionenflut (Betäubung)", "مد أيوني (ذهول)");
            Add(d, "briefing.hazard_magma",
                "Magma Pulse", "Pulso de Magma", "Pulso de Magma", "岩浆脉冲", "Impulsion de magma", "Magmapuls", "نبضة صهارة");
            Add(d, "briefing.hazard_none",
                "Stable climate - no periodic environmental hazard in this theater.", "Clima estável - sem perigo ambiental periódico neste teatro.", "Clima estável - sem perigo ambiental periódico neste teatro.", "气候稳定——该战区无周期性环境灾害。", "Climat stable - aucun danger environnemental périodique dans ce théâtre.", "Stabiles Klima - keine periodische Umweltgefahr in diesem Schauplatz.", "مناخ مستقر - لا توجد أخطار بيئية دورية في هذا المسرح.");
            Add(d, "briefing.hazard_spore",
                "Spore Storm (mana drain)", "Tempestade de Esporos (dreno de mana)", "Tempestade de Esporos (dreno de mana)", "孢子风暴（吸取法力）", "Tempête de spores (drain de mana)", "Sporensturm (Mana-Entzug)", "عاصفة أبواغ (استنزاف المانا)");
            Add(d, "briefing.hazard_stable",
                "Stable", "Estável", "Estável", "稳定", "Stable", "Stabil", "مستقر");
            Add(d, "briefing.kicker_conquest",
                "PLANETARY CONQUEST | STARCRAFT + LOL + WARCRAFT", "CONQUISTA PLANETÁRIA | STARCRAFT + LOL + WARCRAFT", "CONQUISTA PLANETÁRIA | STARCRAFT + LOL + WARCRAFT", "行星征服 | 星际 + 英雄 + 魔兽融合模式", "CONQUÊTE PLANÉTAIRE | STARCRAFT + LOL + WARCRAFT", "PLANETENEROBERUNG | STARCRAFT + LOL + WARCRAFT", "فتح الكواكب | النمط الاستراتيجي المتكامل");
            Add(d, "briefing.kicker_siege",
                "COLONY DEFENSE | ACTIVE ARCHON SIEGE", "DEFESA DE COLÔNIA | CERCO ARCONDE ATIVO", "DEFESA DE COLÓNIA | CERCO ARCONDE ATIVO", "殖民地保卫 | 执政官围城进行中", "DÉFENSE DE COLONIE | SIÈGE ARCHONTE ACTIF", "KOLONIEVERTEIDIGUNG | AKTIVE ARCHON-BELAGERUNG", "الدفاع عن المستعمرة | حصار الأركون نشط");
            Add(d, "briefing.launch_conquest",
                "LAUNCH PLANETARY CONQUEST", "INICIAR CONQUISTA PLANETÁRIA", "INICIAR CONQUISTA PLANETÁRIA", "启动行星征服", "LANCER LA CONQUÊTE PLANÉTAIRE", "PLANETENEROBERUNG STARTEN", "بدء فتح الكوكب");
            Add(d, "briefing.layout_archipelago",
                "Abyssal Archipelago", "Arquipélago Abissal", "Arquipélago Abissal", "深渊群岛", "Archipel abyssal", "Abgrund-Archipel", "أرخبيل الهاوية");
            Add(d, "briefing.layout_aurora",
                "Aurora Rift", "Fenda de Aurora", "Fenda de Aurora", "极光裂谷", "Faille d'Aurore", "Aurora-Riss", "صدع الشفق");
            Add(d, "briefing.layout_caldera",
                "Volcanic Caldera", "Caldeira Vulcânica", "Caldeira Vulcânica", "火山破火山口", "Caldeira volcanique", "Vulkan-Caldera", "الفوهة البركانية");
            Add(d, "briefing.layout_dunes",
                "Dune Canyon", "Cânion de Dunas", "Desfiladeiro de Dunas", "沙丘峡谷", "Canyon des dunes", "Dünenschlucht", "وادي الكثبان");
            Add(d, "briefing.layout_eclipse",
                "Eclipse Citadel", "Cidadela do Eclipse", "Cidadela do Eclipse", "日蚀堡垒", "Citadelle de l'Éclipse", "Finsternis-Zitadelle", "قلعة الكسوف");
            Add(d, "briefing.layout_prism",
                "Prism Labyrinth", "Labirinto de Prismas", "Labirinto de Prismas", "棱镜迷宫", "Labyrinthe de prismes", "Prismen-Labyrinth", "متاهة المنشور");
            Add(d, "briefing.mod_barracks_desc",
                "All Arcana Classes, Unique Heroes, tactical Detectors/Stealth, and vertical Ground/Air/Cosmic squads across 3 lanes!", "Todas as Classes Arcanas, Heróis Únicos, Detectores/Furtivas e tropas verticais Solo/Aérea/Cósmica nas 3 rotas (Topo/Meio/Baixo)!", "Todas as Classes Arcanas, Heróis Únicos, Detetores/Furtivas e tropas verticais Solo/Aérea/Cósmica nas 3 rotas (Topo/Meio/Baixo)!", "全奥秘职业、独特英雄、反隐/隐身战术兵种，以及横跨三路的地面/空中/宇宙立体军团！", "Toutes les classes Arcana, héros uniques, détecteurs/furtifs et escouades verticales sol/air/cosmos sur 3 voies !", "Alle Arcana-Klassen, einzigartigen Helden, Detektoren/Tarnung und vertikalen Boden/Luft/Kosmos-Trupps auf 3 Linien!", "جميع فئات أركانا والأبطال الفريدين والكواشف والمتخفين والفرق العمودية الأرضية/الجوية/الكونية على 3 مسارات!");
            Add(d, "briefing.mod_barracks_title",
                "Ground Troops: {0} Classes + {1} Uniques + {2} Tactical/Orbital", "Tropas Terrenas: {0} Classes + {1} Únicos + {2} Táticas/Orbitais", "Tropas Terrestres: {0} Classes + {1} Únicos + {2} Táticas/Orbitais", "地面部队：{0} 职业 + {1} 独特 + {2} 战术/轨道", "Troupes au sol : {0} classes + {1} uniques + {2} tactiques/orbitales", "Bodentruppen: {0} Klassen + {1} Einzigartige + {2} Taktisch/Orbital", "القوات البرية: {0} فئات + {1} فريدين + {2} تكتيكية/مدارية");
            Add(d, "briefing.mod_citadel_desc",
                "Built with Terra Nova & Aurea-Nexo 3D assets. Upgrade Towers (anti-Cosmic at Lv.4!), Citadel, Barracks, Den, Hangar & Mine!", "Construída com os modelos 3D de Terra Nova e Áurea-Nexo. Evolua Torres (anti-Cósmico no Nv.4!), Cidadela, Quartel, Covil, Hangar e Mina!", "Construída com os modelos 3D de Terra Nova e Áurea-Nexo. Melhore Torres (anti-Cósmico no Nv.4!), Cidadela, Quartel, Covil, Hangar e Mina!", "采用新地球与奥雷亚枢纽 3D 资产构建。可升级防御塔（4 级对空宇！）、堡垒、兵营、兽巢、机库与矿场！", "Bâtie avec les modèles 3D de Terra Nova et Aurea-Nexo. Améliorez tours (anti-cosmique niv.4 !), citadelle, caserne, antre, hangar et mine !", "Mit Terra-Nova- & Aurea-Nexo-3D-Modellen erbaut. Verbessern Sie Türme (Anti-Kosmos ab St.4!), Zitadelle, Kaserne, Bau, Hangar & Mine!", "مبنية بنماذج تيرا نوفا وأوريا-نيكسو ثلاثية الأبعاد. طوّر الأبراج (مضاد للكوني عند المستوى 4!) والقلعة والثكنة والعرين والحظيرة والمنجم!");
            Add(d, "briefing.mod_citadel_title",
                "ANU Citadel + Upgradeable Towers (Lv.1 to Lv.5)", "Cidadela ANU + Torres Evoluíveis (Nv.1 a Nv.5)", "Cidadela ANU + Torres Melhoráveis (Nv.1 a Nv.5)", "ANU 堡垒 + 可升级防御塔（1-5 级）", "Citadelle ANU + tours évolutives (Niv.1 à 5)", "ANU-Zitadelle + ausbaubare Türme (St.1 bis 5)", "قلعة ANU + أبراج قابلة للترقية (مستوى 1 إلى 5)");
            Add(d, "briefing.mod_monster_desc",
                "Mecha-Raccoon, Sentinel Bee, Quantum Frog, Magma Wolf, Wyvern, Crystal Guardian, and Mechanical Dragon with active Bestiary skills!", "Mecha-Guaxinim, Abelha Sentinela, Sapo Quântico, Lobo Magma, Serpe, Guardião Cristal e Dragão Mecânico usando skills reais do Bestiário!", "Mecha-Guaxinim, Abelha Sentinela, Sapo Quântico, Lobo Magma, Serpe, Guardião Cristal e Dragão Mecânico com skills reais do Bestiário!", "机甲浣熊、哨兵蜂、量子蛙、岩浆狼、飞龙、晶石守卫与机械龙，施展图鉴真实主动技能！", "Raton-méca, abeille sentinelle, grenouille quantique, loup magma, vouivre, gardien cristal et dragon mécanique avec compétences du bestiaire !", "Mecha-Waschbär, Wächterbiene, Quantenfrosch, Magmawolf, Wyvern, Kristallwächter & Mechadrache mit echten Bestiarium-Fähigkeiten!", "راكون ميكانيكي، نحلة حارسة، ضفدع كمي، ذئب صهارة، تنين طائر، حارس كريستال وتنين ميكانيكي بمهارات فعلية!");
            Add(d, "briefing.mod_monster_title",
                "ANU Monster Sanctuary ({0} Allied Creatures)", "Santuário de Monstros ANU ({0} Criaturas Aliadas)", "Santuário de Monstros ANU ({0} Criaturas Aliadas)", "ANU 怪物圣殿（{0} 种友方生物）", "Sanctuaire des monstres ANU ({0} créatures alliées)", "ANU-Monsterheiligtum ({0} verbündete Kreaturen)", "ملاذ وحوش ANU ({0} مخلوقات حليفة)");
            Add(d, "briefing.mod_ship_desc",
                "Falcon, Phoenix, Aegis Corvette, Enlil Lance, Ark of Anu & Leviathan flying across Air and Cosmic altitude layers!", "Falcão, Fênix, Corveta Aegis, Lança de Enlil, Arca de Anu e Leviatã — voam nas camadas Aérea e Cósmica sobre cordilheiras!", "Falcão, Fénix, Corveta Aegis, Lança de Enlil, Arca de Anu e Leviatã — voam nas camadas Aérea e Cósmica sobre cordilheiras!", "猎鹰、凤凰、宙斯盾护卫舰、恩利尔之矛、阿努方舟与利维坦，翱翔于空中与宇宙层！", "Faucon, Phénix, Corvette Aegis, Lance d'Enlil, Arche d'Anu et Léviathan volant entre les couches aérienne et cosmique !", "Falke, Phönix, Aegis-Korvette, Enlil-Lanze, Arche von Anu & Leviathan fliegen in Luft- und Kosmosschichten!", "صقر، عنقاء، فرقاطة إيجيس، رمح إنليل، فلك آنو وليفياثان تحلق فوق الطبقات الجوية والكونية!");
            Add(d, "briefing.mod_ship_title",
                "ANU Star Hangar ({0} Air/Cosmic Ships)", "Hangar Estelar ANU ({0} Naves Aéreas/Cósmicas)", "Hangar Estelar ANU ({0} Naves Aéreas/Cósmicas)", "ANU 星际机库（{0} 艘空中/宇宙舰船）", "Hangar stellaire ANU ({0} vaisseaux aériens/cosmiques)", "ANU-Sternenhangar ({0} Luft-/Kosmosschiffe)", "حظيرة نجوم ANU ({0} سفن جوية/كونية)");
            Add(d, "briefing.mod_worker_desc",
                "Automatically harvest Crystals & Metals to fund Lv.1 to Lv.5 base upgrades (Organic Matter is exclusive for living troops; watch Upkeep tiers 50/80!).", "Coletam Cristais e Metais automaticamente para financiar melhorias Nv.1 a 5 da base (Matéria Orgânica é exclusiva para tropas vivas; atenção ao Manutenção 50/80!).", "Recolhem Cristais e Metais automaticamente para financiar melhorias Nv.1 a 5 da base (Matéria Orgânica é exclusiva para tropas vivas; atenção à Manutenção 50/80!).", "自动采集水晶与金属以资助 1-5 级基地升级（有机物仅供生命部队使用；注意 50/80 维护费阈值！）。", "Récoltent cristaux et métaux automatiquement pour financer les améliorations niv.1-5 (matière organique réservée au vivant ; attention à l'entretien 50/80 !).", "Sammeln automatisch Kristalle & Metalle für Basis-Upgrades St.1-5 (Organik nur für lebende Truppen; Unterhalt 50/80 beachten!).", "تجمع البلورات والفلزات تلقائيًا لتمويل ترقيات القاعدة من مستوى 1 إلى 5 (المادة العضوية للقوات الحية فقط؛ انتبه لحد الصيانة 50/80!).");
            Add(d, "briefing.mod_worker_title",
                "Warcraft Harvesters (Spider Rover | Hover Drone | Golem)", "Coletores Warcraft (Rover Aranha | Drone Flutuante | Golem)", "Coletores Warcraft (Rover Aranha | Drone Flutuante | Golem)", "魔兽采集组（蜘蛛漫游车 | 浮游无人机 | 魔像）", "Récolteurs Warcraft (Rover araignée | Drone | Golem)", "Warcraft-Sammler (Spinnenrover | Schwebedrohne | Golem)", "حاصدات الموارد (روفر عنكبوت | درون طائر | غولم)");
            Add(d, "briefing.rewards_colony_cycle",
                "+{0} SOB/60s", "+{0} SOB/60s", "+{0} SOB/60s", "+{0} 主权币/60秒", "+{0} SOB/60s", "+{0} SOB/60s", "+{0} SOB/60ث");
            Add(d, "briefing.rewards_colony_empire",
                "+4% prod · +{0} SOB/60s", "+4% prod · +{0} SOB/60s", "+4% prod · +{0} SOB/60s", "+4% 产能 · +{0} 主权币/60秒", "+4 % prod · +{0} SOB/60s", "+4 % Prod · +{0} SOB/60s", "+4% إنتاج · +{0} SOB/60ث");
            Add(d, "briefing.rewards_colony_restore",
                "100% Tributes", "100% Tributos", "100% Tributos", "100% 贡品", "100 % tributs", "100 % Tribute", "100% جزية");
            Add(d, "briefing.rewards_colony_unlock",
                "+Colony", "+Colônia", "+Colónia", "+殖民地", "+Colonie", "+Kolonie", "+مستعمرة");
            Add(d, "briefing.rewards_sub_conquest",
                "Battle + Colony Founding", "Batalha + Fundação da Colônia", "Batalha + Fundação da Colónia", "战斗 + 殖民地建立", "Bataille + fondation de colonie", "Schlacht + Koloniegründung", "المعركة + تأسيس المستعمرة");
            Add(d, "briefing.rewards_sub_first",
                "Battle + 1st Base Founding", "Batalha + 1ª Fundação da Base", "Batalha + 1ª Fundação da Base", "战斗 + 首个基地建立", "Bataille + 1re fondation de base", "Schlacht + 1. Basisgründung", "المعركة + تأسيس أول قاعدة");
            Add(d, "briefing.rewards_sub_repeat",
                "Repeat skirmish (20%)", "Escaramuça repetida (20%)", "Escaramuça repetida (20%)", "重复遭遇战 (20%)", "Escarmouche répétée (20 %)", "Wiederholtes Scharmützel (20 %)", "مناوشة متكررة (20%)");
            Add(d, "briefing.rewards_sub_siege",
                "Siege defense (tributes restored)", "Defesa de cerco (tributos restaurados)", "Defesa de cerco (tributos restaurados)", "围城防御（恢复贡品）", "Défense de siège (tributs rétablis)", "Belagerungsabwehr (Tribute erneuert)", "دفاع الحصار (استعادة الجزية)");
            Add(d, "briefing.rewards_title",
                "EXPECTED REWARDS", "RECOMPENSAS ESPERADAS", "RECOMPENSAS ESPERADAS", "预期奖励", "RÉCOMPENSES ATTENDUES", "ERWARTETE BELOHNUNGEN", "المكافآت المتوقعة");
            Add(d, "briefing.sub_defend",
                "Repel the Archon Generals in {0} to restore 100% tribute and earn defense bonuses | {1}", "Expulse os Generais Arcondes em {0} para restaurar 100% dos tributos e garantir bônus de defesa | {1}", "Expulse os Generais Arcondes em {0} para restaurar 100% dos tributos e garantir bónus de defesa | {1}", "击退 {0} 的执政官将军，恢复 100% 贡品并获得防御加成 | {1}", "Repoussez les généraux Archontes sur {0} pour rétablir 100 % des tributs et gagner des bonus défensifs | {1}", "Wehren Sie die Archon-Generäle auf {0} ab, um 100 % Tribut und Verteidigungsboni zu sichern | {1}", "صد قادة الأركون في {0} لاستعادة 100% من الجزية وكسب مكافآت دفاعية | {1}");
            Add(d, "briefing.sub_invade",
                "Destroy the Archon Citadel in {0} to unlock BASE MODE + Warcraft Harvesters on {1} | {2}", "Destrua a Cidadela Arconde em {0} para liberar o MODO BASE + Coletores Warcraft em {1} | {2}", "Destrua a Cidadela Arconde em {0} para desbloquear o MODO BASE + Coletores Warcraft em {1} | {2}", "摧毁 {0} 的执政官堡垒，以在 {1} 解锁基地模式与采集单位 | {2}", "Détruisez la citadelle Archonte sur {0} pour débloquer le MODE BASE et les récolteurs sur {1} | {2}", "Zerstören Sie die Archon-Zitadelle auf {0}, um BASISMODUS + Sammler auf {1} freizuschalten | {2}", "دمّر قلعة الأركون في {0} لفتح وضع القاعدة والحاصدات في {1} | {2}");
            Add(d, "briefing.theater_bar",
                "THEATER: {0}  |  2 TACTICAL RELAYS (+25% economy / -30% Orbital CD)", "TEATRO: {0}  |  2 RELÉS TÁTICOS (+25% economia / -30% Recarga Orbital)", "TEATRO: {0}  |  2 RELÉS TÁTICOS (+25% economia / -30% Recarga Orbital)", "战区：{0}  |  2 座战术中继站（+25% 经济 / -30% 轨道冷却）", "THÉÂTRE : {0}  |  2 RELAIS TACTIQUES (+25 % éco / -30 % recharge orbitale)", "SCHAUPLATZ: {0}  |  2 TAKTIK-RELAIS (+25 % Öko / -30 % Orbital-Abklingzeit)", "المسرح: {0}  |  مرحلان تكتيكيان (+25% اقتصاد / -30% تهدئة مدارية)");
            Add(d, "briefing.title_defend",
                "DEFEND {0}  (TIER {1})  |  {2}", "DEFENDER {0}  (NÍVEL {1})  |  {2}", "DEFENDER {0}  (NÍVEL {1})  |  {2}", "保卫 {0}（{1} 阶） |  {2}", "DÉFENDRE {0}  (PALIER {1})  |  {2}", "{0} VERTEIDIGEN  (RANG {1})  |  {2}", "الدفاع عن {0}  (رتبة {1})  |  {2}");
            Add(d, "briefing.title_invade",
                "INVASION OF {0}  (TIER {1})  |  {2}", "INVASÃO DE {0}  (NÍVEL {1})  |  {2}", "INVASÃO DE {0}  (NÍVEL {1})  |  {2}", "入侵 {0}（{1} 阶） |  {2}", "INVASION DE {0}  (PALIER {1})  |  {2}", "INVASION VON {0}  (RANG {1})  |  {2}", "غزو {0}  (رتبة {1})  |  {2}");

            // =========================================================================
            // CONQUEST HUD, LAUNCHER & MOTHERSHIP (conquest.*) (68)
            // =========================================================================
            Add(d, "conquest.action_placeholder",
                "ACTION", "AÇÃO", "AÇÃO", "行动", "EXÉCUTER", "AKTION", "إجراء");
            Add(d, "conquest.archon_fortress_failed",
                "Could not open {0}.", "Não foi possível abrir {0}.", "Não foi possível abrir {0}.", "无法打开 {0}。", "Impossible d'ouvrir {0}.", "{0} konnte nicht geöffnet werden.", "تعذر فتح {0}.");
            Add(d, "conquest.archon_fortress_missing",
                "{0}: scene unavailable in build.", "{0}: cena indisponível na compilação.", "{0}: cena indisponível na compilação.", "{0}：场景在当前构建中不可用。", "{0} : scène indisponible dans cette version.", "{0}: Szene im Build nicht verfügbar.", "{0}: المشهد غير متاح في هذه النسخة.");
            Add(d, "conquest.archon_scene_missing",
                "Scene_ArchonBase failed to load. Check BuildSettings only if it is missing.", "Falha ao carregar a cena Scene_ArchonBase. Verifique o BuildSettings apenas se ela estiver ausente.", "Falha ao carregar a cena Scene_ArchonBase. Verifique o BuildSettings apenas se estiver em falta.", "Scene_ArchonBase 加载失败。仅在场景缺失时检查 BuildSettings。", "Échec du chargement de Scene_ArchonBase. Vérifiez BuildSettings uniquement si la scène est manquante.", "Scene_ArchonBase konnte nicht geladen werden. Prüfen Sie die BuildSettings nur, falls die Szene fehlt.", "فشل تحميل المشهد Scene_ArchonBase. تحقق من BuildSettings فقط إذا كان المشهد مفقودًا.");
            Add(d, "conquest.base_complete",
                "BASE COMPLETE ({0}/{1})", "BASE COMPLETA ({0}/{1})", "BASE COMPLETA ({0}/{1})", "基地竣工（{0}/{1}）", "BASE TERMINÉE ({0}/{1})", "BASIS KOMPLETT ({0}/{1})", "القاعدة مكتملة ({0}/{1})");
            Add(d, "conquest.btn_land_mothership",
                "LAND MOTHERSHIP", "POUSAR NAVE-MÃE", "ATERRAR NAVE-MÃE", "降落母舰", "POSER LE VAISSEAU-MÈRE", "MUTTERSCHIFF LANDEN", "إنزال السفينة الأم");
            Add(d, "conquest.build_tooltip",
                "Open Base Build Mode (hotkey [B])", "Abrir Modo Construção da Base (atalho [B])", "Abrir Modo Construção da Base (atalho [B])", "打开基地建造模式（快捷键 [B]）", "Ouvrir le mode construction de base (raccourci [B])", "Basisbaumodus öffnen (Taste [B])", "فتح وضع بناء القاعدة (الاختصار [B])");
            Add(d, "conquest.cancel_landing",
                "CANCEL LANDING", "CANCELAR POUSO", "CANCELAR ATERRAGEM", "取消降落", "ANNULER L'ATTERRISSAGE", "LANDUNG ABBRECHEN", "إلغاء الهبوط");
            Add(d, "conquest.colony_founded_fmt",
                "COLONY #{0} FOUNDED", "COLÔNIA #{0} FUNDADA", "COLÓNIA #{0} FUNDADA", "第 {0} 号殖民地已建立", "COLONIE N°{0} FONDÉE", "KOLONIE #{0} GEGRÜNDET", "تم تأسيس المستعمرة #{0}");
            Add(d, "conquest.colony_word",
                "COLONY", "COLÔNIA", "COLÓNIA", "殖民地", "COLONIE", "KOLONIE", "مستعمرة");
            Add(d, "conquest.core_short",
                "CORE", "NÚCLEO", "NÚCLEO", "核心", "NOYAU", "KERN", "النواة");
            Add(d, "conquest.cycle_fmt",
                "Cycle: +{0} SOB · +{1} Metals · +{2} Minerals{3}", "Ciclo: +{0} SOB · +{1} Metais · +{2} Minerais{3}", "Ciclo: +{0} SOB · +{1} Metais · +{2} Minerais{3}", "周期：+{0} 主权币 · +{1} 金属 · +{2} 矿物{3}", "Cycle : +{0} SOB · +{1} Métaux · +{2} Minéraux{3}", "Zyklus: +{0} SOB · +{1} Metalle · +{2} Mineralien{3}", "الدورة: +{0} SOB · +{1} فلزات · +{2} معادن{3}");
            Add(d, "conquest.cycle_tooltip_legacy",
                "Active source: Colony Tributes (60s). Legacy credited: +{0} Minerals / +{1} Organic.", "Fonte ativa: Tributos de Colônia (60s). Histórico legado: +{0} Cristal / +{1} Orgânico.", "Fonte ativa: Tributos de Colónia (60s). Histórico legado: +{0} Minerais / +{1} Orgânico.", "当前来源：殖民地贡品（60秒）。旧版累计：+{0} 矿物 / +{1} 有机物。", "Source active : Tributs de colonie (60s). Ancien cumul : +{0} minéraux / +{1} organique.", "Aktive Quelle: Kolonietribute (60s). Altbestand: +{0} Mineralien / +{1} Organik.", "المصدر النشط: جزية المستعمرة (60ث). الرصيد السابق: +{0} معادن / +{1} عضوي.");
            Add(d, "conquest.defeat_return_space",
                "Defeat on {0}. Returning to orbital space.", "Derrota em {0}. Retornando ao espaço orbital.", "Derrota em {0}. A regressar ao espaço orbital.", "在 {0} 战败。正在返回轨道空间。", "Défaite sur {0}. Retour en orbite.", "Niederlage auf {0}. Rückkehr in den Orbit.", "هزيمة في {0}. جارٍ العودة إلى الفضاء المداري.");
            Add(d, "conquest.defenses_short",
                "DEF", "DEF", "DEF", "防御", "DÉF", "VERT", "دفاع");
            Add(d, "conquest.empire_chip",
                "EMPIRE ({0}): +{1:0}% prod · -{2:0}% warp · +{3} sup", "IMPÉRIO ({0}): +{1:0}% prod · -{2:0}% dobra · +{3} sup", "IMPÉRIO ({0}): +{1:0}% prod · -{2:0}% salto · +{3} sup", "帝国（{0}）：+{1:0}% 产能 · -{2:0}% 跃迁 · +{3} 补给", "EMPIRE ({0}) : +{1:0}% prod · -{2:0}% saut · +{3} ravit.", "IMPERIUM ({0}): +{1:0}% Prod · -{2:0}% Sprung · +{3} Vers.", "الإمبراطورية ({0}): +{1:0}% إنتاج · -{2:0}% قفز · +{3} إمداد");
            Add(d, "conquest.empire_siege_bar",
                "ARCHON SIEGE ON {0}{1}  |  EMPIRE ({2}): +{3:0}% prod · -{4:0}% warp · +{5} sup", "CERCO ARCONDE EM {0}{1}  |  IMPÉRIO ({2}): +{3:0}% prod · -{4:0}% dobra · +{5} sup", "CERCO ARCONDE EM {0}{1}  |  IMPÉRIO ({2}): +{3:0}% prod · -{4:0}% salto · +{5} sup", "{0}{1} 正遭执政官围城  |  帝国 ({2})：+{3:0}% 产能 · -{4:0}% 跃迁 · +{5} 补给", "SIÈGE ARCHONTE SUR {0}{1}  |  EMPIRE ({2}) : +{3:0}% prod · -{4:0}% saut · +{5} ravit.", "ARCHON-BELAGERUNG AUF {0}{1}  |  IMPERIUM ({2}): +{3:0}% Prod · -{4:0}% Sprung · +{5} Vers.", "حصار الأركون على {0}{1}  |  الإمبراطورية ({2}): +{3:0}% إنتاج · -{4:0}% قفز · +{5} إمداد");
            Add(d, "conquest.empire_summary_bar",
                "EMPIRE ({0} colonies): +{1:0}% prod · -{2:0}% warp · +{3} supply", "IMPÉRIO ({0} colônias): +{1:0}% prod · -{2:0}% dobra · +{3} supr.", "IMPÉRIO ({0} colónias): +{1:0}% prod · -{2:0}% salto · +{3} supr.", "帝国（{0} 殖民地）：+{1:0}% 产能 · -{2:0}% 跃迁 · +{3} 补给", "EMPIRE ({0} colonies) : +{1:0}% prod · -{2:0}% saut · +{3} ravit.", "IMPERIUM ({0} Kolonien): +{1:0}% Prod · -{2:0}% Sprung · +{3} Vers.", "الإمبراطورية ({0} مستعمرات): +{1:0}% إنتاج · -{2:0}% قفز · +{3} إمداد");
            Add(d, "conquest.first_base",
                "1st Base", "1ª Base", "1ª Base", "首个基地", "1re base", "1. Basis", "القاعدة الأولى");
            Add(d, "conquest.first_base_founded",
                "1ST PLANETARY BASE FOUNDED", "1ª BASE PLANETÁRIA FUNDADA", "1ª BASE PLANETÁRIA FUNDADA", "首个行星基地已建立", "1RE BASE PLANÉTAIRE FONDÉE", "1. PLANETENBASIS GEGRÜNDET", "تم تأسيس أول قاعدة كوكبية");
            Add(d, "conquest.hostile_planet",
                "Hostile Planet", "Planeta Hostil", "Planeta Hostil", "敌对星球", "Planète hostile", "Feindplanet", "كوكب معادٍ");
            Add(d, "conquest.income_src_siege",
                "Tributes 60s (-50% siege)", "Tributos 60s (-50% cerco)", "Tributos 60s (-50% cerco)", "贡品 60秒（围城-50%）", "Tributs 60s (-50 % siège)", "Tribute 60s (-50 % Belag.)", "جزية 60ث (-50% حصار)");
            Add(d, "conquest.income_src_tributes",
                "Tributes 60s", "Tributos 60s", "Tributos 60s", "贡品 60秒", "Tributs 60s", "Tribute 60s", "جزية 60ث");
            Add(d, "conquest.launching_rts",
                "Launching Planetary Conquest RTS on {0}...", "Iniciando Conquista Planetária RTS em {0}...", "A iniciar Conquista Planetária RTS em {0}...", "正在 {0} 启动行星征服即时战略...", "Lancement de la conquête planétaire RTS sur {0}...", "RTS-Planeteneroberung auf {0} wird gestartet...", "جارٍ بدء فتح الكوكب الاستراتيجي في {0}...");
            Add(d, "conquest.launching_siege_defense",
                "Launching siege defense on {0}...", "Iniciando defesa contra cerco em {0}...", "A iniciar defesa contra cerco em {0}...", "正在 {0} 启动围城防御战...", "Lancement de la défense de siège sur {0}...", "Belagerungsverteidigung auf {0} wird gestartet...", "جارٍ بدء الدفاع ضد الحصار في {0}...");
            Add(d, "conquest.mothership_btn",
                "MOTHERSHIP", "NAVE-MÃE", "NAVE-MÃE", "母舰", "VAISSEAU-MÈRE", "MUTTERSCHIFF", "السفينة الأم");
            Add(d, "conquest.no_active_siege",
                "No active Archon siege to defend right now.", "Nenhum cerco Arconde ativo para defender agora.", "Nenhum cerco Arconde ativo para defender agora.", "当前没有需要防御的执政官围城。", "Aucun siège Archonte actif à défendre pour le moment.", "Derzeit keine aktive Archon-Belagerung zu verteidigen.", "لا يوجد حصار أركون نشط للدفاع عنه حاليًا.");
            Add(d, "conquest.not_completed_retry",
                "Battle on {0} not completed. Regroup your fleet and try again.", "Batalha em {0} não concluída. Reorganize sua frota e tente novamente.", "Batalha em {0} não concluída. Reorganize a sua frota e tente novamente.", "{0} 战斗尚未完成。请重整舰队再试。", "Bataille sur {0} non terminée. Regroupez votre flotte et réessayez.", "Schlacht auf {0} nicht abgeschlossen. Sammeln Sie Ihre Flotte und versuchen Sie es erneut.", "لم تكتمل المعركة في {0}. أعد تنظيم أسطولك وحاول مجددًا.");
            Add(d, "conquest.not_supported_secret",
                "{0} does not support Planetary Conquest RTS.", "{0} não suporta Conquista Planetária RTS.", "{0} não suporta Conquista Planetária RTS.", "{0} 不支持行星征服即时战略模式。", "{0} ne prend pas en charge la conquête planétaire RTS.", "{0} unterstützt keine RTS-Planeteneroberung.", "{0} لا يدعم معركة فتح الكوكب الاستراتيجية.");
            Add(d, "conquest.obj_conquered",
                "Active colony on {0} (Lv. {1}) - Base Mode and Warcraft harvesters active", "Colônia ativa em {0} (Nv. {1}) - Modo Base e coletores Warcraft ativos", "Colónia ativa em {0} (Nv. {1}) - Modo Base e coletores Warcraft ativos", "{0} 殖民地运行中（{1} 级）——基地模式与采集单位已启用", "Colonie active sur {0} (Niv. {1}) - Mode base et récolteurs actifs", "Aktive Kolonie auf {0} (St. {1}) - Basismodus & Sammler aktiv", "مستعمرة نشطة في {0} (مستوى {1}) - وضع القاعدة والحاصدات نشطان");
            Add(d, "conquest.obj_explore",
                "Explore {0} from the Mothership Star Map", "Explorar {0} a partir do Mapa Estelar da Nave-Mãe", "Explorar {0} a partir do Mapa Estelar da Nave-Mãe", "从母舰星图出发探索 {0}", "Explorer {0} depuis la carte stellaire du vaisseau-mère", "{0} von der Sternenkarte des Mutterschiffs aus erkunden", "استكشف {0} من خريطة النجوم في السفينة الأم");
            Add(d, "conquest.obj_ground",
                "Win the Planetary Conquest Battle (ANU Base vs Archon Base) on {0}", "Vencer a Batalha de Conquista Planetária (Base ANU vs Base Arconde) em {0}", "Vencer a Batalha de Conquista Planetária (Base ANU vs Base Arconde) em {0}", "在 {0} 赢得行星征服战（ANU 基地 vs 执政官基地）", "Remporter la bataille de conquête planétaire (Base ANU vs Archonte) sur {0}", "Die Planeteneroberung (ANU-Basis vs. Archon-Basis) auf {0} gewinnen", "اربح معركة فتح الكوكب (قاعدة ANU ضد قاعدة الأركون) في {0}");
            Add(d, "conquest.obj_hover",
                "Move cursor over the plateau and LEFT-CLICK (or [L]) to land the Droplet!", "Mova o cursor sobre o platô e CLIQUE ESQUERDO (ou [L]) para pousar a Gota d'Água!", "Mova o cursor sobre o planalto e CLIQUE ESQUERDO (ou [L]) para aterrar a Gota de Água!", "将光标移至高地并左键点击（或按 [L]）降落水滴母舰！", "Placez le curseur sur le plateau et CLIC GAUCHE (ou [L]) pour poser la Goutte !", "Bewegen Sie den Zeiger über das Plateau und LINKSCKLICK (oder [L]) zum Landen des Tropfens!", "حرّك المؤشر فوق الهضبة وانقر بالزر الأيسر (أو [L]) لإنزال القطرة!");
            Add(d, "conquest.obj_land",
                "Archon Base defeated on {0}! Summon the Mothership [L] to found your base", "Base Arconde derrotada em {0}! Convoque a Nave-Mãe [L] para fundar sua base", "Base Arconde derrotada em {0}! Convoque a Nave-Mãe [L] para fundar a sua base", "{0} 的执政官基地已击败！召唤母舰 [L] 建立你的基地", "Base Archonte vaincue sur {0} ! Appelez le vaisseau-mère [L] pour fonder votre base", "Archon-Basis auf {0} besiegt! Rufen Sie das Mutterschiff [L], um Ihre Basis zu gründen", "تم هزيمة قاعدة الأركون في {0}! استدعِ السفينة الأم [L] لتأسيس قاعدتك");
            Add(d, "conquest.obj_landing_fx",
                "Mothership transforming: raising Headquarters and deploying Warcraft Harvesters...", "Nave-Mãe em metamorfose: erguendo Quartel General e liberando Coletores Warcraft...", "Nave-Mãe em metamorfose: a erguer o Quartel-General e a lançar Coletores Warcraft...", "母舰变形中：正在升起指挥总部并部署采集单位...", "Transformation du vaisseau-mère : érection du QG et déploiement des récolteurs...", "Mutterschiff verwandelt sich: Hauptquartier entsteht und Sammler starten...", "السفينة الأم تتحول: جارٍ إنشاء المقر الرئيسي ونشر الحاصدات...");
            Add(d, "conquest.obj_need_rts",
                "Archon Base detected! Complete Planetary Conquest (StarCraft Mode) to destroy the Citadel and unlock Base Mode.", "Base Arconde detectada! Conclua a Conquista Planetária (Modo StarCraft) para destruir a Cidadela e liberar o Modo Base.", "Base Arconde detetada! Conclua a Conquista Planetária (Modo StarCraft) para destruir a Cidadela e desbloquear o Modo Base.", "检测到执政官基地！完成行星征服（星际模式）摧毁堡垒以解锁基地模式。", "Base Archonte détectée ! Terminez la conquête planétaire (Mode StarCraft) pour détruire la citadelle et débloquer le Mode Base.", "Archon-Basis erkannt! Schließen Sie die Planeteneroberung (StarCraft-Modus) ab, um die Zitadelle zu zerstören und den Basismodus freizuschalten.", "تم رصد قاعدة أركون! أكمل فتح الكوكب لتدمير القلعة وفتح وضع القاعدة.");
            Add(d, "conquest.obj_orbit_cleared",
                "Orbit cleared at {0}! Win the Planetary Conquest Battle [C] to unlock your base", "Órbita limpa em {0}! Vença a Batalha de Conquista Planetária [C] para liberar sua base", "Órbita limpa em {0}! Vença a Batalha de Conquista Planetária [C] para desbloquear a sua base", "{0} 轨道已肃清！赢得行星征服战 [C] 即可解锁基地", "Orbite libérée sur {0} ! Gagnez la bataille de conquête [C] pour débloquer votre base", "Orbit bei {0} gesichert! Gewinnen Sie die Planeteneroberung [C] für Ihre Basis", "تم تطهير مدار {0}! اربح معركة فتح الكوكب [C] لفتح قاعدتك");
            Add(d, "conquest.obj_orbital",
                "Break orbital blockade of {0} in 3D Space Flight", "Romper bloqueio orbital de {0} no Voo Espacial 3D", "Romper o bloqueio orbital de {0} no Voo Espacial 3D", "在 3D 太空飞行中突破 {0} 的轨道封锁", "Briser le blocus orbital de {0} en vol spatial 3D", "Orbitale Blockade von {0} im 3D-Weltraumflug brechen", "اكسر الحصار المداري لـ {0} في الطيران الفضائي ثلاثي الأبعاد");
            Add(d, "conquest.obj_ready_land",
                "Orbit and ground cleared! Land the Mothership (Droplet) [L] to found Headquarters.", "Órbita e terreno limpos! Pouse a Nave-Mãe (Gota d'Água) [L] para fundar o Quartel General.", "Órbita e terreno limpos! Aterre a Nave-Mãe (Gota de Água) [L] para fundar o Quartel-General.", "轨道与地面已肃清！降落母舰（水滴）[L] 建立指挥总部。", "Orbite et sol dégagés ! Posez le vaisseau-mère (Goutte) [L] pour fonder le QG.", "Orbit und Boden gesichert! Landen Sie das Mutterschiff (Tropfen) [L] für Ihr HQ.", "المدار والأرض آمنان! أنزل السفينة الأم (القطرة) [L] لتأسيس المقر الرئيسي.");
            Add(d, "conquest.obj_select",
                "Select {0} on the Star Map to begin conquest.", "Selecione {0} no Mapa Estelar para iniciar a conquista.", "Selecione {0} no Mapa Estelar para iniciar a conquista.", "在星图上选择 {0} 以开始征服。", "Sélectionnez {0} sur la carte stellaire pour lancer la conquête.", "Wählen Sie {0} auf der Sternenkarte, um die Eroberung zu starten.", "اختر {0} على خريطة النجوم لبدء الفتح.");
            Add(d, "conquest.orbital_contested",
                "Orbital Contested", "Órbita Contestada", "Órbita Contestada", "轨道争夺中", "Orbite contestée", "Orbit umkämpft", "المدار متنازع عليه");
            Add(d, "conquest.planet_fallback",
                "Planet", "Planeta", "Planeta", "星球", "Planète", "Planet", "كوكب");
            Add(d, "conquest.preparing_rts",
                "Preparing Planetary Conquest RTS on {0}...", "Preparando Conquista Planetária RTS em {0}...", "A preparar Conquista Planetária RTS em {0}...", "正在准备 {0} 的行星征服 RTS...", "Préparation de la conquête planétaire RTS sur {0}...", "RTS-Planeteneroberung auf {0} wird vorbereitet...", "جارٍ تجهيز فتح الكوكب الاستراتيجي في {0}...");
            Add(d, "conquest.quick_empty_hint",
                "Clear a planet's orbit in 3D Space Flight to unlock RTS Conquest.", "Limpe a órbita de um planeta no Voo Espacial 3D para liberar a Conquista RTS.", "Limpe a órbita de um planeta no Voo Espacial 3D para desbloquear a Conquista RTS.", "在 3D 太空飞行中肃清任意星球轨道即可解锁 RTS 征服。", "Libérez l'orbite d'une planète en vol spatial 3D pour débloquer la conquête RTS.", "Sichern Sie einen Planetenorbit im 3D-Weltraumflug für die RTS-Eroberung.", "طهّر مدار كوكب في الطيران الفضائي 3D لفتح معركة RTS.");
            Add(d, "conquest.quick_rts_label",
                "RTS: {0}", "RTS: {0}", "RTS: {0}", "RTS：{0}", "RTS : {0}", "RTS: {0}", "RTS: {0}");
            Add(d, "conquest.rts_battle_btn",
                "RTS BATTLE [C]", "BATALHA RTS [C]", "BATALHA RTS [C]", "即时战略 [C]", "BATAILLE RTS [C]", "RTS-SCHLACHT [C]", "معركة RTS [C]");
            Add(d, "conquest.secret_tag",
                "Secret", "Secreto", "Secreto", "秘密", "Secret", "Geheim", "سري");
            Add(d, "conquest.siege_defended",
                "Siege repelled on {0}! Tributes restored.", "Cerco repelido em {0}! Tributos restaurados.", "Cerco repelido em {0}! Tributos restaurados.", "{0} 围城已击退！贡品恢复正常。", "Siège repoussé sur {0} ! Tributs rétablis.", "Belagerung auf {0} abgewehrt! Tribute wiederhergestellt.", "تم صد الحصار في {0}! تمت استعادة الجزية.");
            Add(d, "conquest.siege_launch_failed",
                "Could not launch siege defense right now.", "Não foi possível iniciar a defesa contra cerco agora.", "Não foi possível iniciar a defesa contra cerco agora.", "当前无法启动围城防御战。", "Impossible de lancer la défense de siège pour le moment.", "Belagerungsverteidigung konnte derzeit nicht gestartet werden.", "تعذر بدء الدفاع ضد الحصار الآن.");
            Add(d, "conquest.stage_orbital",
                "HOSTILE ORBIT", "ÓRBITA HOSTIL", "ÓRBITA HOSTIL", "敌对轨道", "ORBITE HOSTILE", "FEINDLICHER ORBIT", "مدار معادٍ");
            Add(d, "conquest.stage_unexplored",
                "UNEXPLORED", "INEXPLORADO", "INEXPLORADO", "未探索", "INEXPLORÉ", "UNERKUNDET", "غير مستكشف");
            Add(d, "conquest.star_dust",
                "Star Dust", "Pó de Estrela", "Pó de Estrela", "星尘", "Poussière d'étoile", "Sternenstaub", "غبار النجوم");
            Add(d, "conquest.step_base",
                "3. BASE MODE", "3. MODO BASE", "3. MODO BASE", "3. 基地模式", "3. MODE BASE", "3. BASISMODUS", "3. وضع القاعدة");
            Add(d, "conquest.step_orbit",
                "1. 3D ORBIT", "1. ÓRBITA 3D", "1. ÓRBITA 3D", "1. 3D 轨道", "1. ORBITE 3D", "1. 3D-ORBIT", "1. مدار 3D");
            Add(d, "conquest.step_rts",
                "2. CONQUEST (RTS)", "2. CONQUISTA (RTS)", "2. CONQUISTA (RTS)", "2. 征服 (RTS)", "2. CONQUÊTE (RTS)", "2. EROBERUNG (RTS)", "2. الفتح (RTS)");
            Add(d, "conquest.tag_colony_active",
                "COLONY #{0} · ACTIVE", "COLÔNIA #{0} · ATIVA", "COLÓNIA #{0} · ATIVA", "殖民地 #{0} · 运行中", "COLONIE N°{0} · ACTIVE", "KOLONIE #{0} · AKTIV", "المستعمرة #{0} · نشطة");
            Add(d, "conquest.tag_first_active",
                "1ST OFFICIAL BASE · ACTIVE COLONY", "1ª BASE OFICIAL · COLÔNIA ATIVA", "1ª BASE OFICIAL · COLÓNIA ATIVA", "首个官方基地 · 运行中殖民地", "1RE BASE OFFICIELLE · COLONIE ACTIVE", "1. OFFIZIELLE BASIS · AKTIVE KOLONIE", "أول قاعدة رسمية · مستعمرة نشطة");
            Add(d, "conquest.tag_first_target",
                "OFFICIAL MISSION · 1ST PLANETARY BASE", "MISSÃO OFICIAL · 1ª BASE PLANETÁRIA", "MISSÃO OFICIAL · 1ª BASE PLANETÁRIA", "官方任务 · 首个行星基地", "MISSION OFFICIELLE · 1RE BASE PLANÉTAIRE", "OFFIZIELLE MISSION · 1. PLANETENBASIS", "مهمة رسمية · أول قاعدة كوكبية");
            Add(d, "conquest.tag_operation",
                "PLANETARY CONQUEST OPERATION", "OPERAÇÃO DE CONQUISTA PLANETÁRIA", "OPERAÇÃO DE CONQUISTA PLANETÁRIA", "行星征服行动", "OPÉRATION DE CONQUÊTE PLANÉTAIRE", "PLANETENEROBERUNGS-OPERATION", "عملية فتح الكوكب");
            Add(d, "conquest.tn_passive_fmt",
                "  ·  Terra Nova: +{0:0} Minerals/h{1}", "  ·  Terra Nova: +{0:0} Minerais/h{1}", "  ·  Terra Nova: +{0:0} Minerais/h{1}", "  ·  新地球：+{0:0} 矿物/时{1}", "  ·  Terra Nova : +{0:0} minéraux/h{1}", "  ·  Terra Nova: +{0:0} Mineralien/Std.{1}", "  ·  تيرا نوفا: +{0:0} معادن/س{1}");
            Add(d, "conquest.tn_passive_total",
                " (total +{0} Minerals)", " (total +{0} Minerais)", " (total +{0} Minerais)", "（累计 +{0} 矿物）", " (total +{0} minéraux)", " (gesamt +{0} Mineralien)", " (الإجمالي +{0} معادن)");
            Add(d, "conquest.upgrade_tooltip",
                "Upgrade colony to Lv.{0}: {1:N0} SOB · {2} Metals · {3} Minerals", "Evoluir colônia para Nv.{0}: {1:N0} SOB · {2} Metais · {3} Minerais", "Melhorar colónia para Nv.{0}: {1:N0} SOB · {2} Metais · {3} Minerais", "升级殖民地至 {0} 级：{1:N0} 主权币 · {2} 金属 · {3} 矿物", "Améliorer la colonie au niv.{0} : {1:N0} SOB · {2} métaux · {3} minéraux", "Kolonie auf St.{0} ausbauen: {1:N0} SOB · {2} Metalle · {3} Mineralien", "ترقية المستعمرة للمستوى {0}: {1:N0} SOB · {2} فلزات · {3} معادن");
            Add(d, "conquest.victory_base_unlocked",
                "Victory! Base Mode unlocked for {0}.", "Vitória! Modo Base liberado para {0}.", "Vitória! Modo Base desbloqueado para {0}.", "胜利！已为 {0} 解锁基地模式。", "Victoire ! Mode base débloqué pour {0}.", "Sieg! Basismodus für {0} freigeschaltet.", "انتصار! تم فتح وضع القاعدة لـ {0}.");
            Add(d, "conquest.victory_return_ship",
                "Victory on {0}! Returning to the Mothership.", "Vitória em {0}! Retornando à Nave-Mãe.", "Vitória em {0}! A regressar à Nave-Mãe.", "在 {0} 取得胜利！正在返回母舰。", "Victoire sur {0} ! Retour au vaisseau-mère.", "Sieg auf {0}! Rückkehr zum Mutterschiff.", "انتصار في {0}! جارٍ العودة إلى السفينة الأم.");
            Add(d, "conquest.victory_return_star_map",
                "Victory on {0}! Returning to the Star Map.", "Vitória em {0}! Retornando ao Mapa Estelar.", "Vitória em {0}! A regressar ao Mapa Estelar.", "在 {0} 取得胜利！正在返回星图。", "Victoire sur {0} ! Retour à la carte stellaire.", "Sieg auf {0}! Rückkehr zur Sternenkarte.", "انتصار في {0}! جارٍ العودة إلى خريطة النجوم.");
            Add(d, "conquest.victory_sub_first",
                "Headquarters raised! Press [B] or click BUILD to assemble your colony.", "Quartel General erguido! Aperte [B] ou clique em CONSTRUIR para montar sua colônia.", "Quartel-General erguido! Prima [B] ou clique em CONSTRUIR para montar a sua colónia.", "指挥总部已建起！按 [B] 或点击“建造”组建你的殖民地。", "QG érigé ! Appuyez sur [B] ou cliquez sur CONSTRUIRE pour bâtir votre colonie.", "Hauptquartier errichtet! Drücken Sie [B] oder BAUEN, um Ihre Kolonie aufzubauen.", "تم إنشاء المقر الرئيسي! اضغط [B] أو انقر على بناء لتشكيل مستعمرتك.");
            Add(d, "conquest.victory_title_fmt",
                "{0} CONQUERED!", "{0} CONQUISTADO COM SUCESSO!", "{0} CONQUISTADO COM SUCESSO!", "{0} 已成功征服！", "{0} CONQUIS !", "{0} EROBERT!", "تم فتح {0} بنجاح!");
            Add(d, "conquest.your_colony",
                "Your Colony", "Sua Colônia", "A Sua Colónia", "你的殖民地", "Votre colonie", "Ihre Kolonie", "مستعمرتك");

            // =========================================================================
            // BATTLE CONTROLLER & INPUT (ctrl.*) (82)
            // =========================================================================
            Add(d, "ctrl.ability_stats",
                "Mana {0}   CD {1} s", "Mana {0}   Recarga {1} s", "Mana {0}   Recarga {1} s", "法力 {0}   冷却 {1} 秒", "Mana {0}   Recharge {1} s", "Mana {0}   Abkl. {1} s", "مانا {0}   تهدئة {1} ث");
            Add(d, "ctrl.alert_cycle",
                "Alert ({0}/{1}): {2}", "Alerta ({0}/{1}): {2}", "Alerta ({0}/{1}): {2}", "警报 ({0}/{1})：{2}", "Alerte ({0}/{1}) : {2}", "Alarm ({0}/{1}): {2}", "إنذار ({0}/{1}): {2}");
            Add(d, "ctrl.all_army_selected",
                "All Army selected ({0}/{1} units).", "Todo o Exército selecionado ({0}/{1} un.).", "Todo o Exército selecionado ({0}/{1} un.).", "已选中全体部队（{0}/{1} 个单位）。", "Toute l'armée sélectionnée ({0}/{1} unités).", "Gesamte Armee ausgewählt ({0}/{1} Einheiten).", "تم تحديد كامل الجيش ({0}/{1} وحدة).");
            Add(d, "ctrl.archon_unavailable",
                "Archon Fortress unavailable right now (check Scene_ArchonBase in BuildSettings).", "Fortaleza Arconde indisponível neste momento (verifique Scene_ArchonBase no BuildSettings).", "Fortaleza Arconde indisponível neste momento (verifique Scene_ArchonBase no BuildSettings).", "执政官要塞当前不可用（请检查 BuildSettings 中的 Scene_ArchonBase）。", "Forteresse Archonte indisponible pour le moment (vérifiez Scene_ArchonBase dans BuildSettings).", "Archon-Festung derzeit nicht verfügbar (prüfen Sie Scene_ArchonBase in den BuildSettings).", "قلعة الأركون غير متاحة حاليًا (تحقق من Scene_ArchonBase في BuildSettings).");
            Add(d, "ctrl.attack_hint",
                "Attack: click target or ground.", "Atacar: clique no alvo ou no terreno.", "Atacar: clique no alvo ou no terreno.", "攻击：点击目标或地面。", "Attaquer : cliquez sur la cible ou le sol.", "Angriff: Ziel oder Boden anklicken.", "هجوم: انقر على الهدف أو الأرض.");
            Add(d, "ctrl.attack_move_hint",
                "ATTACK-MOVE [A]: left-click ground or minimap (right-click cancels).", "ATACAR-MOVER [A]: clique esquerdo no chão ou minimapa (botão direito cancela).", "ATACAR-MOVER [A]: clique esquerdo no solo ou minimapa (botão direito cancela).", "移动攻击 [A]：左键点击地面或小地图（右键取消）。", "ATTAQUE-DÉPLACEMENT [A] : clic gauche au sol ou sur la minicarte (clic droit annule).", "ANGRIFF-BEWEGUNG [A]: Linksklick auf Boden oder Minikarte (Rechtsklick bricht ab).", "هجوم وتحرك [A]: نقرة يسار على الأرض أو الخريطة المصغرة (نقرة يمين للإلغاء).");
            Add(d, "ctrl.audio_off",
                "Audio: OFF", "Áudio: DESATIVADO", "Áudio: DESATIVADO", "音频：关", "Audio : DÉSACTIVÉ", "Audio: AUS", "الصوت: إيقاف");
            Add(d, "ctrl.back_commands_tip",
                "Back to commands.", "Voltar aos comandos.", "Voltar aos comandos.", "返回指令栏。", "Retour aux commandes.", "Zurück zu den Befehlen.", "العودة إلى الأوامر.");
            Add(d, "ctrl.build_cancelled_refund",
                "Construction cancelled (75% refunded).", "Obra cancelada (75% reembolsado).", "Obra cancelada (75% reembolsado).", "已取消建造（返还 75% 资源）。", "Construction annulée (75 % remboursés).", "Bau abgebrochen (75 % erstattet).", "تم إلغاء البناء (استرداد 75%).");
            Add(d, "ctrl.cam_follow_off",
                "[Y] Free camera ON.", "[Y] Câmera livre ativada.", "[Y] Câmara livre ativada.", "[Y] 自由视角已开启。", "[Y] Caméra libre activée.", "[Y] Freie Kamera EIN.", "[Y] الكاميرا الحرة مفعلة.");
            Add(d, "ctrl.cam_follow_on",
                "[Y] Camera Hero Follow ON.", "[Y] Câmera seguindo o herói ativada.", "[Y] Câmara a seguir o herói ativada.", "[Y] 镜头跟随英雄已开启。", "[Y] Suivi caméra du héros activé.", "[Y] Kamera folgt dem Helden.", "[Y] تتبع الكاميرا للبطل مفعل.");
            Add(d, "ctrl.cancel_build_tip",
                "Cancel Build (75%)\nStops construction and refunds 75% of spent Minerals and Metals.", "Cancelar Obra (75%)\nInterrompe a construção atual e reembolsa 75% dos Minerais e Metais gastos.", "Cancelar Obra (75%)\nInterrompe a construção atual e reembolsa 75% dos Minerais e Metais gastos.", "取消建造 (75%)\n中止当前施工并返还已消耗矿物与金属的 75%。", "Annuler construction (75 %)\nArrête les travaux et rembourse 75 % des minéraux et métaux dépensés.", "Bau abbrechen (75 %)\nStoppt den Bau und erstattet 75 % der eingesetzten Mineralien und Metalle.", "إلغاء البناء (75%)\nيوقف البناء ويسترد 75% من المعادن والفلزات المنفقة.");
            Add(d, "ctrl.cancel_queue_tip",
                "Cancel last queue item (100% refund).", "Cancelar último item da fila (reembolso 100%).", "Cancelar último item da fila (reembolso 100%).", "取消队列最后一项（全额返还）。", "Annuler le dernier élément de la file (remboursement 100 %).", "Letztes Warteschlangenelement abbrechen (100 % Erstattung).", "إلغاء آخر عنصر في القائمة (استرداد 100%).");
            Add(d, "ctrl.choose_point",
                "select point.", "escolha o ponto.", "escolha o ponto.", "请选择位置。", "choisissez le point.", "Punkt wählen.", "اختر النقطة.");
            Add(d, "ctrl.choose_repair_target",
                "Select a damaged or unfinished allied structure to repair.", "Escolha uma estrutura aliada danificada ou em construção para reparar.", "Escolha uma estrutura aliada danificada ou em construção para reparar.", "请选择一座受损或未完工的友方建筑进行维修。", "Choisissez un bâtiment allié endommagé ou en chantier à réparer.", "Wählen Sie ein beschädigtes oder unfertiges Gebäude zur Reparatur.", "اختر مبنى حليفًا متضررًا أو غير مكتمل لإصلاحه.");
            Add(d, "ctrl.choose_resource",
                "Select a crystal field or metal vein.", "Escolha um campo de cristal ou veio de metal.", "Escolha um campo de cristal ou veio de metal.", "请选择一片水晶矿区或金属矿脉。", "Choisissez un champ de cristal ou un filon de métal.", "Wählen Sie ein Kristallfeld oder eine Metallader.", "اختر حقل كريستال أو عرق فلز.");
            Add(d, "ctrl.choose_target",
                "select target.", "escolha o alvo.", "escolha o alvo.", "请选择目标。", "choisissez la cible.", "Ziel wählen.", "اختر الهدف.");
            Add(d, "ctrl.cmd_attack_tip",
                "Attack-Move\nAdvances attacking enemies along the way.", "Atacar-mover\nAvança atacando tudo no caminho.", "Atacar-mover\nAvança atacando todos os inimigos no caminho.", "移动攻击\n行进途中自动攻击所有敌人。", "Attaque-Déplacement\nAvance en attaquant les ennemis sur la route.", "Angriff-Bewegung\nRückt vor und greift Gegner unterwegs an.", "هجوم وتحرك\nيتقدم مهاجمًا كل الأعداء في طريقه.");
            Add(d, "ctrl.cmd_build_tip",
                "Build [B]\nOpens the structure menu with 3D Ghost Placement.", "Construir [B]\nAbre o menu de estruturas com Posicionamento 3D.", "Construir [B]\nAbre o menu de estruturas com Posicionamento 3D.", "建造 [B]\n打开带 3D 虚影预览的建筑菜单。", "Construire [B]\nOuvre le menu des bâtiments avec placement 3D.", "Bauen [B]\nÖffnet das Gebäudemenü mit 3D-Vorschau.", "بناء [B]\nيفتح قائمة المباني مع معاينة ثلاثية الأبعاد.");
            Add(d, "ctrl.cmd_gather_tip",
                "Gather\nHarvests minerals, metal or organic matter to the Base.", "Coletar\nExtrai minerais, metal ou orgânica e leva ao Bastião.", "Recolher\nExtrai minerais, metal ou matéria orgânica para a Base.", "采集\n开采矿物、金属或有机物并运回基地。", "Récolter\nExtrait minéraux, métal ou matière organique vers la base.", "Sammeln\nFördert Mineralien, Metall oder Organik zur Basis.", "جمع\nيستخرج المعادن أو الفلزات أو المادة العضوية إلى القاعدة.");
            Add(d, "ctrl.cmd_hold_tip",
                "Hold Position\nDoes not chase enemies.", "Segurar posição\nNão persegue inimigos.", "Manter posição\nNão persegue inimigos.", "原地坚守\n不会追击敌人。", "Tenir position\nNe poursuit pas les ennemis.", "Position halten\nVerfolgt keine Feinde.", "ثبات في الموقع\nلا يطارد الأعداء.");
            Add(d, "ctrl.cmd_move_tip",
                "Move\nMoves to target point ignoring enemies.", "Mover\nAnda até o ponto ignorando inimigos.", "Mover\nAvança até ao ponto ignorando inimigos.", "移动\n前往目标点，忽略沿途敌人。", "Déplacer\nVa au point indiqué sans engager les ennemis.", "Bewegen\nZieht zum Zielpunkt und ignoriert Gegner.", "تحرك\nينتقل إلى النقطة متجاهلًا الأعداء.");
            Add(d, "ctrl.cmd_patrol_tip",
                "Patrol\nMoves back and forth engaging enemies.", "Patrulhar\nVai e volta atacando inimigos.", "Patrulhar\nVai e volta atacando inimigos.", "巡逻\n往返移动并主动攻击敌人。", "Patrouiller\nFait l'aller-retour en attaquant les ennemis.", "Patrouillieren\nLäuft hin und her und bekämpft Feinde.", "دورية\nيتحرك ذهابًا وإيابًا مهاجمًا الأعداء.");
            Add(d, "ctrl.cmd_repair_tip",
                "Repair Structure [R]\nRepairs damaged allied buildings or speeds construction.", "Reparar Estrutura [R]\nConserta prédios aliados danificados ou acelera obras em andamento.", "Reparar Estrutura [R]\nRepara edifícios aliados danificados ou acelera obras em curso.", "维修建筑 [R]\n修复受损友方建筑或加速建造。", "Réparer bâtiment [R]\nRépare les structures alliées ou accélère les chantiers.", "Gebäude reparieren [R]\nRepariert beschädigte Gebäude oder beschleunigt den Bau.", "إصلاح مبنى [R]\nيُصلح المباني الحليفة المتضررة أو يُسرّع البناء.");
            Add(d, "ctrl.cmd_return",
                "Return", "Devolver", "Devolver", "送回", "Rapporter", "Abgeben", "تسليم");
            Add(d, "ctrl.cmd_return_tip",
                "Return carried cargo to nearest drop-off.", "Devolver carga ao depósito mais próximo.", "Devolver carga ao depósito mais próximo.", "将携带资源交回最近仓库。", "Déposer la cargaison au point de collecte le plus proche.", "Ladung beim nächsten Lager abgeben.", "تسليم الحمولة إلى أقرب مستودع.");
            Add(d, "ctrl.cmd_stop_tip",
                "Stop\nCancels current orders.", "Parar\nCancela as ordens atuais.", "Parar\nCancela as ordens atuais.", "停止\n取消当前指令。", "Arrêter\nAnnule les ordres en cours.", "Stopp\nBricht aktuelle Befehle ab.", "توقف\nيلغي الأوامر الحالية.");
            Add(d, "ctrl.controls_btn",
                "Controls", "Controles", "Controlos", "按键说明", "Contrôles", "Steuerung", "التحكم");
            Add(d, "ctrl.default_planet",
                "Hostile Planet", "Planeta Hostil", "Planeta Hostil", "敌对星球", "Planète hostile", "Feindplanet", "كوكب معادٍ");
            Add(d, "ctrl.free_move_off",
                "[V] Classic RTS mode ON (Skills on Q/W/E/R).", "[V] Modo Clássico RTS ativado (Skills em Q/W/E/R).", "[V] Modo Clássico RTS ativado (Skills em Q/W/E/R).", "[V] 经典 RTS 模式已开启（技能键 Q/W/E/R）。", "[V] Mode RTS classique activé (Compétences sur Q/W/E/R).", "[V] Klassischer RTS-Modus EIN (Fähigkeiten auf Q/W/E/R).", "[V] الوضع الكلاسيكي مفعل (المهارات على Q/W/E/R).");
            Add(d, "ctrl.free_move_on",
                "[V] WASD + Camera Follow ON (Skills on Q/E/R/F & Alt+1..4).", "[V] WASD + Câmera no Herói ativados (Skills em Q/E/R/F e Alt+1..4).", "[V] WASD + Câmara no Herói ativados (Skills em Q/E/R/F e Alt+1..4).", "[V] WASD + 镜头跟随已开启（技能键 Q/E/R/F 与 Alt+1..4）。", "[V] WASD + Suivi caméra activés (Compétences sur Q/E/R/F et Alt+1..4).", "[V] WASD + Kameraverfolgung EIN (Fähigkeiten auf Q/E/R/F & Alt+1..4).", "[V] تحريك WASD وتتبع الكاميرا مفعلان (المهارات Q/E/R/F و Alt+1..4).");
            Add(d, "ctrl.gather_hint",
                "Gather: click a resource node.", "Coletar: clique num recurso.", "Recolher: clique num recurso.", "采集：点击资源点。", "Récolter : cliquez sur un gisement.", "Sammeln: Ressource anklicken.", "جمع: انقر على مورد.");
            Add(d, "ctrl.group_cleared",
                "Group [{0}] cleared.", "Grupo [{0}] limpo.", "Grupo [{0}] limpo.", "编队 [{0}] 已清空。", "Groupe [{0}] vidé.", "Gruppe [{0}] geleert.", "تم مسح المجموعة [{0}].");
            Add(d, "ctrl.group_empty",
                "Group [{0}] empty - select units and press Ctrl+{0}.", "Grupo [{0}] vazio - selecione unidades e pressione Ctrl+{0}.", "Grupo [{0}] vazio - selecione unidades e prima Ctrl+{0}.", "编队 [{0}] 为空——选中单位后按 Ctrl+{0}。", "Groupe [{0}] vide - sélectionnez des unités et faites Ctrl+{0}.", "Gruppe [{0}] leer - Einheiten wählen und Strg+{0} drücken.", "المجموعة [{0}] فارغة - حدد وحدات واضغط Ctrl+{0}.");
            Add(d, "ctrl.group_saved",
                "Group [{0}] saved ({1} units).", "Grupo [{0}] salvo ({1} un.).", "Grupo [{0}] guardado ({1} un.).", "编队 [{0}] 已保存（{1} 个单位）。", "Groupe [{0}] enregistré ({1} unités).", "Gruppe [{0}] gespeichert ({1} Einheiten).", "تم حفظ المجموعة [{0}] ({1} وحدة).");
            Add(d, "ctrl.guard_off",
                "[G] Defensive Guard Stance OFF.", "[G] Postura Defensiva desativada.", "[G] Postura Defensiva desativada.", "[G] 防御姿态已关闭。", "[G] Posture défensive désactivée.", "[G] Verteidigungshaltung AUS.", "[G] وضعية الدفاع متوقفة.");
            Add(d, "ctrl.guard_on",
                "[G] Defensive Guard Stance ON (+45% DR).", "[G] Postura Defensiva ativa (+45% mitigação de dano).", "[G] Postura Defensiva ativa (+45% mitigação de dano).", "[G] 防御姿态已开启（+45% 减伤）。", "[G] Posture défensive activée (+45 % réduction de dégâts).", "[G] Verteidigungshaltung EIN (+45 % Schadensminderung).", "[G] وضعية الدفاع مفعلة (+45% تقليل ضرر).");
            Add(d, "ctrl.help_body",
                "[V] Free-Move + Camera Follow  |  WASD: move selected hero\n[G] Hero Guard Stance (+45% DR)  |  [Y] Toggle Camera Follow\nHero Skills: Q / E / R / F ([V] Active) or Alt+1..4 (always)  |  Q/W/E/R classic\nCamera: Arrows / Edges / MMB drag  |  Alt+Scroll yaw  |  Alt+R / Home reset yaw\n[U] Upgrades (Lv.1-5)  |  [T] Classes  |  [N] Monsters/Ships  |  [I] Archon  |  [K] Tech  |  [L] Bestiary\n[Z] Army  |  [.] Idle  |  [B] Build/Toggle  |  [E] Gather (worker)  |  [R] Repair  |  [J] Rally\n[O] Orbital Strike  |  [A] Attack-Move (classic)  |  [Space] Alerts/Hero/Base  |  Shift: queue\nHeroes: F1..F5 (2x center)  |  Ctrl+0..9 groups  |  Alt: HP bars  |  Esc: pause", "[V] Movimento Livre + Câmera no Herói  |  WASD: mover herói selecionado\n[G] Postura Defensiva do Herói (+45% RD)  |  [Y] Câmera seguir/livre\nHabilidades do Herói: Q / E / R / F (com [V] ativo) ou Alt+1..4 (sempre)  |  Q/W/E/R clássico\nCâmera: Setas / Bordas / Botão do meio  |  Alt+Roda gira  |  Alt+R / Home reseta\n[U] Melhorias (Nv.1-5)  |  [T] Classes  |  [N] Monstros/Naves  |  [I] Arconde  |  [K] Tecnol.  |  [L] Bestiário\n[Z] Exército  |  [.] Ocioso  |  [B] Construir/Fechar  |  [E] Coletar (coletor)  |  [R] Reparar  |  [J] Encontro\n[O] Ataque Orbital  |  [A] Atacar-Mover (clássico)  |  [Espaço] Alertas/Herói/Base  |  Shift: enfileirar\nCampeões: F1..F5 (2x centraliza)  |  Ctrl+0..9 grupos  |  Alt: barras de Vida  |  Esc: pausa", "[V] Movimento Livre + Câmara no Herói  |  WASD: mover herói selecionado\n[G] Postura Defensiva do Herói (+45% RD)  |  [Y] Câmara seguir/livre\nHabilidades do Herói: Q / E / R / F (com [V] ativo) ou Alt+1..4 (sempre)  |  Q/W/E/R clássico\nCâmara: Setas / Bordas / Botão do meio  |  Alt+Roda roda  |  Alt+R / Home repõe\n[U] Melhorias (Nv.1-5)  |  [T] Classes  |  [N] Monstros/Naves  |  [I] Arconde  |  [K] Tecnol.  |  [L] Bestiário\n[Z] Exército  |  [.] Ocioso  |  [B] Construir/Fechar  |  [E] Recolher (coletor)  |  [R] Reparar  |  [J] Reunião\n[O] Ataque Orbital  |  [A] Atacar-Mover (clássico)  |  [Espaço] Alertas/Herói/Base  |  Shift: enfileirar\nCampeões: F1..F5 (2x centra)  |  Ctrl+0..9 grupos  |  Alt: barras Vida  |  Esc: pausa", "[V] 自由移动+镜头跟随  |  WASD：移动所选英雄\n[G] 英雄防御姿态 (+45% 减伤)  |  [Y] 切换镜头跟随\n英雄技能：Q/E/R/F（[V]开启）或 Alt+1..4（常驻）  |  经典 Q/W/E/R\n镜头：方向键/边缘/中键拖动  |  Alt+滚轮旋转  |  Alt+R/Home 复位\n[U] 升级 (1-5)  |  [T] 职业  |  [N] 怪物/星舰  |  [I] 执政官  |  [K] 科技  |  [L] 图鉴\n[Z] 全军  |  [.] 空闲  |  [B] 建造/切换  |  [E] 采集  |  [R] 维修  |  [J] 集结\n[O] 轨道打击  |  [A] 移动攻击  |  [Space] 警报/英雄/基地  |  Shift：排队\n英雄：F1..F5（双击居中）  |  Ctrl+0..9 编队  |  Alt：生命条  |  Esc：暂停", "[V] Déplacement libre + suivi caméra  |  WASD : déplacer le héros sélectionné\n[G] Posture défensive (+45 % RD)  |  [Y] Basculer suivi caméra\nCompétences : Q / E / R / F ([V] actif) ou Alt+1..4 (toujours)  |  Q/W/E/R classique\nCaméra : Flèches / Bords / Molette  |  Alt+Molette pivoter  |  Alt+R / Home réinitialiser\n[U] Améliorations (Niv.1-5)  |  [T] Classes  |  [N] Monstres/Vais.  |  [I] Archonte  |  [K] Tech  |  [L] Bestiaire\n[Z] Armée  |  [.] Inactif  |  [B] Construire  |  [E] Récolter  |  [R] Réparer  |  [J] Ralliement\n[O] Frappe orbitale  |  [A] Attaque-Déplacement  |  [Space] Alertes/Héros/Base  |  Shift : file\nHéros : F1..F5 (2x centrer)  |  Ctrl+0..9 groupes  |  Alt : barres PV  |  Esc : pause", "[V] Freie Bewegung + Kameraverfolgung  |  WASD: gewählten Held bewegen\n[G] Verteidigungshaltung (+45 % SR)  |  [Y] Kameraverfolgung umschalten\nHeldenfähigkeiten: Q / E / R / F ([V] Ein) oder Alt+1..4 (immer)  |  Q/W/E/R klassisch\nKamera: Pfeile / Ränder / MMB ziehen  |  Alt+Rad drehen  |  Alt+R / Pos1 zurücksetzen\n[U] Upgrades (St.1-5)  |  [T] Klassen  |  [N] Monster/Schiffe  |  [I] Archon  |  [K] Tech  |  [L] Bestiarium\n[Z] Armee  |  [.] Untätig  |  [B] Bauen/Wechseln  |  [E] Sammeln  |  [R] Reparieren  |  [J] Sammelpunkt\n[O] Orbitalschlag  |  [A] Angriff-Bewegung  |  [Space] Alarme/Held/Basis  |  Shift: einreihen\nHelden: F1..F5 (2x zentrieren)  |  Strg+0..9 Gruppen  |  Alt: LP-Balken  |  Esc: Pause", "[V] حركة حرة + تتبع الكاميرا  |  WASD: تحريك البطل المحدد\n[G] وضعية الدفاع (+45% تقليل ضرر)  |  [Y] تبديل تتبع الكاميرا\nمهارات البطل: Q / E / R / F (مع [V]) أو Alt+1..4 (دائمًا)  |  Q/W/E/R كلاسيكي\nالكاميرا: الأسهم / الحواف / الزر الأوسط  |  Alt+العجلة للتدوير  |  Alt+R / Home لإعادة الضبط\n[U] الترقيات (1-5)  |  [T] الفئات  |  [N] الوحوش/السفن  |  [I] الأركون  |  [K] التقنية  |  [L] السجل\n[Z] الجيش  |  [.] الخاملون  |  [B] البناء  |  [E] الجمع  |  [R] الإصلاح  |  [J] التجمع\n[O] الضربة المدارية  |  [A] هجوم وتحرك  |  [Space] إنذارات/بطل/قاعدة  |  Shift: صف\nالأبطال: F1..F5 (مرتين للتركيز)  |  Ctrl+0..9 المجموعات  |  Alt: أشرطة الصحة  |  Esc: إيقاف");
            Add(d, "ctrl.help_title",
                "CONTROLS - PLANETARY CONQUEST", "CONTROLES - CONQUISTA PLANETÁRIA", "CONTROLOS - CONQUISTA PLANETÁRIA", "按键说明 - 行星征服", "CONTRÔLES - CONQUÊTE PLANÉTAIRE", "STEUERUNG - PLANETENEROBERUNG", "عناصر التحكم - فتح الكواكب");
            Add(d, "ctrl.hero_reviving",
                "{0} revives in {1} s.", "{0} renasce em {1} s.", "{0} renasce em {1} s.", "{0} 将于 {1} 秒后复活。", "{0} ressuscite dans {1} s.", "{0} wird in {1} s wiederbelebt.", "يعود {0} للحياة خلال {1} ث.");
            Add(d, "ctrl.intro_conquest",
                "CONQUEST OF {0} - destroy the Archon Citadel (NE) to unlock BASE MODE!", "CONQUISTA DE {0} - destrua a Cidadela Arconde (NE) para liberar o MODO BASE!", "CONQUISTA DE {0} - destrua a Cidadela Arconde (NE) para desbloquear o MODO BASE!", "征服 {0}——摧毁东北方的执政官堡垒以解锁基地模式！", "CONQUÊTE DE {0} - détruisez la citadelle Archonte (NE) pour débloquer le MODE BASE !", "EROBERUNG VON {0} - zerstören Sie die Archon-Zitadelle (NO) für den BASISMODUS!", "فتح {0} - دمّر قلعة الأركون (شمال شرق) لفتح وضع القاعدة!");
            Add(d, "ctrl.intro_siege",
                "DEFENSE OF {0} - repel the Archon siege to restore 100% tributes!", "DEFESA DE {0} - expulse o cerco Arconde para restaurar 100% dos tributos!", "DEFESA DE {0} - repila o cerco Arconde para restaurar 100% dos tributos!", "保卫 {0}——击退执政官围城以恢复 100% 贡品！", "DÉFENSE DE {0} - repoussez le siège Archonte pour rétablir 100 % des tributs !", "VERTEIDIGUNG VON {0} - wehren Sie die Belagerung für 100 % Tribute ab!", "الدفاع عن {0} - صد حصار الأركون لاستعادة 100% من الجزية!");
            Add(d, "ctrl.intro_skirmish",
                "Aurora Rift - destroy all Archon Empire structures!", "Fenda de Aurora - destrua todas as construções do Império Arconde!", "Fenda de Aurora - destrua todas as construções do Império Arconde!", "极光裂谷——摧毁执政官帝国的所有建筑！", "Faille d'Aurore - détruisez tous les bâtiments de l'Empire Archonte !", "Aurora-Riss - zerstören Sie alle Gebäude des Archon-Imperiums!", "صدع الشفق - دمّر جميع مباني إمبراطورية الأركون!");
            Add(d, "ctrl.lane_all",
                "3 Lanes", "3 Rotas", "3 Rotas", "三路", "3 voies", "3 Linien", "3 مسارات");
            Add(d, "ctrl.lane_bot",
                "Bot", "Baixo", "Baixo", "下路", "Bas", "Unten", "أسفل");
            Add(d, "ctrl.lane_mid",
                "Mid", "Meio", "Meio", "中路", "Milieu", "Mitte", "وسط");
            Add(d, "ctrl.lane_top",
                "Top", "Topo", "Topo", "上路", "Haut", "Oben", "أعلى");
            Add(d, "ctrl.max_label",
                "max", "máx.", "máx.", "上限", "max", "max.", "الأقصى");
            Add(d, "ctrl.move_hint",
                "Move: click destination.", "Mover: clique no destino.", "Mover: clique no destino.", "移动：点击目的地。", "Déplacer : cliquez sur la destination.", "Bewegen: Ziel anklicken.", "تحرك: انقر على الوجهة.");
            Add(d, "ctrl.no_combat_units",
                "No combat units available.", "Nenhuma unidade de combate disponível.", "Nenhuma unidade de combate disponível.", "没有可用的作战单位。", "Aucune unité de combat disponible.", "Keine Kampfeinheiten verfügbar.", "لا توجد وحدات قتالية متاحة.");
            Add(d, "ctrl.no_idle_workers",
                "No idle workers.", "Nenhum coletor ocioso.", "Nenhum coletor ocioso.", "没有空闲工人。", "Aucun ouvrier inactif.", "Keine untätigen Arbeiter.", "لا يوجد عمال خاملون.");
            Add(d, "ctrl.no_worker_build",
                "No worker available to build.", "Nenhum coletor disponível para construir.", "Nenhum coletor disponível para construir.", "没有可用于建造的工人。", "Aucun ouvrier disponible pour construire.", "Kein Arbeiter zum Bauen verfügbar.", "لا يوجد عامل متاح للبناء.");
            Add(d, "ctrl.orbital_cooldown",
                "Orbital Strike recharging ({0}s).", "Ataque Orbital recarregando ({0}s).", "Ataque Orbital a recarregar ({0}s).", "轨道打击充能中（{0}秒）。", "Frappe orbitale en recharge ({0}s).", "Orbitalschlag lädt auf ({0}s).", "الضربة المدارية قيد الشحن ({0}ث).");
            Add(d, "ctrl.orbital_hint",
                "ORBITAL STRIKE [O]: left-click target (ground or minimap) to fire!", "ATAQUE ORBITAL [O]: clique esquerdo no alvo (chão ou minimapa) para disparar!", "ATAQUE ORBITAL [O]: clique esquerdo no alvo (solo ou minimapa) para disparar!", "轨道打击 [O]：左键点击目标（地面或小地图）发射！", "FRAPPE ORBITALE [O] : clic gauche sur la cible (sol ou minicarte) pour tirer !", "ORBITALSCHLAG [O]: Linksklick auf Ziel (Boden oder Minikarte) zum Feuern!", "ضربة مدارية [O]: نقرة يسار على الهدف (الأرض أو الخريطة المصغرة) للإطلاق!");
            Add(d, "ctrl.orbital_unavailable",
                "Orbital Strike unavailable.", "Ataque Orbital indisponível.", "Ataque Orbital indisponível.", "轨道打击当前不可用。", "Frappe orbitale indisponible.", "Orbitalschlag nicht verfügbar.", "الضربة المدارية غير متاحة.");
            Add(d, "ctrl.patrol_hint",
                "Patrol: click destination.", "Patrulhar: clique no ponto.", "Patrulhar: clique no ponto.", "巡逻：点击目标点。", "Patrouiller : cliquez sur le point.", "Patrouille: Zielpunkt anklicken.", "دورية: انقر على النقطة.");
            Add(d, "ctrl.pause_desc",
                "Destroy the Archon Citadel using your 22 Classes, Unique Heroes, Monsters, Air Ships, Upgradeable Towers and Workers.", "Destrua a Cidadela Arconde usando suas 22 Classes, Heróis Únicos, Monstros, Naves Aéreas, Torres Evoluíveis e Coletores.", "Destrua a Cidadela Arconde usando as suas 22 Classes, Heróis Únicos, Monstros, Naves Aéreas, Torres Melhoráveis e Coletores.", "指挥 22 大职业、独特英雄、怪物、空战星舰、升级防御塔与工人，摧毁执政官堡垒。", "Détruisez la citadelle Archonte avec vos 22 classes, héros uniques, monstres, vaisseaux, tours évolutives et ouvriers.", "Zerstören Sie die Archon-Zitadelle mit 22 Klassen, einzigartigen Helden, Monstern, Luftschiffen, Türmen und Arbeitern.", "دمّر قلعة الأركون باستخدام فئاتك الـ 22 والأبطال الفريدين والوحوش والسفن الجوية والأبراج المطورة والعمال.");
            Add(d, "ctrl.pause_map_conquest",
                "Conquest of {0}", "Conquista de {0}", "Conquista de {0}", "征服 {0}", "Conquête de {0}", "Eroberung von {0}", "فتح {0}");
            Add(d, "ctrl.pause_map_skirmish",
                "Squad Battle - Aurora Rift", "Batalha de Esquadrão - Fenda de Aurora", "Batalha de Esquadrão - Fenda de Aurora", "小队战斗 - 极光裂谷", "Bataille d'escouade - Faille d'Aurore", "Truppkampf - Aurora-Riss", "معركة الفصائل - صدع الشفق");
            Add(d, "ctrl.place_hint",
                "Place: {0}  (left-click confirms, Shift queues, right-click cancels)", "Posicione: {0}  (clique esquerdo confirma, Shift mantém, botão direito cancela)", "Posicione: {0}  (clique esquerdo confirma, Shift mantém, botão direito cancela)", "放置：{0}（左键确认，Shift 连续放置，右键取消）", "Placer : {0}  (clic gauche confirme, Shift enchaîne, clic droit annule)", "Platzieren: {0}  (Linksklick bestätigt, Shift reiht ein, Rechtsklick bricht ab)", "ضع: {0}  (نقرة يسار للتأكيد، Shift للتكرار، نقرة يمين للإلغاء)");
            Add(d, "ctrl.radius",
                "Radius", "Raio", "Raio", "半径", "Rayon", "Wirkradius", "النطاق");
            Add(d, "ctrl.rally_hint",
                "Select rally point.", "Escolha o ponto de encontro.", "Escolha o ponto de reunião.", "请选择集结点。", "Choisissez le point de ralliement.", "Sammelpunkt wählen.", "اختر نقطة التجمع.");
            Add(d, "ctrl.rally_tip",
                "Rally point\nSets where trained units move (right-click also sets it).", "Ponto de encontro\nDefine para onde as unidades treinadas vão (botão direito também define).", "Ponto de reunião\nDefine para onde as unidades treinadas seguem (botão direito também define).", "集结点\n指定训练完成后的单位去向（右键同样可设置）。", "Point de ralliement\nDéfinit la destination des unités formées (clic droit aussi).", "Sammelpunkt\nLegt fest, wohin ausgebildete Einheiten ziehen (Rechtsklick setzt ihn ebenfalls).", "نقطة التجمع\nتحدد وجهة الوحدات المدربة (يمكن تعيينها أيضًا بالنقر الأيمن).");
            Add(d, "ctrl.repair_hint",
                "REPAIR [R]: click an allied structure.", "REPARAR [R]: clique numa estrutura aliada.", "REPARAR [R]: clique numa estrutura aliada.", "维修 [R]：点击一座友方建筑。", "RÉPARER [R] : cliquez sur un bâtiment allié.", "REPARIEREN [R]: Verbündetes Gebäude anklicken.", "إصلاح [R]: انقر على مبنى حليف.");
            Add(d, "ctrl.requires_fmt",
                "Requires: {0}", "Requer: {0}", "Requer: {0}", "需要：{0}", "Requiert : {0}", "Benötigt: {0}", "يتطلب: {0}");
            Add(d, "ctrl.requires_hero_lv",
                "Requires hero level {0}", "Requer campeão nível {0}", "Requer campeão nível {0}", "需要英雄等级 {0}", "Requiert héros niveau {0}", "Benötigt Heldenstufe {0}", "يتطلب مستوى البطل {0}");
            Add(d, "ctrl.right_click_toggle",
                "right-click toggles", "clique direito alterna", "clique direito alterna", "右键切换", "clic droit pour basculer", "Rechtsklick schaltet um", "نقرة يمين للتبديل");
            Add(d, "ctrl.select_units_attack_move",
                "Select friendly units to Attack-Move [A].", "Selecione unidades próprias para Atacar-Mover [A].", "Selecione unidades aliadas para Atacar-Mover [A].", "请选择己方单位以执行移动攻击 [A]。", "Sélectionnez des unités alliées pour Attaque-Déplacement [A].", "Wählen Sie eigene Einheiten für Angriff-Bewegung [A].", "حدد وحداتك لتنفيذ هجوم وتحرك [A].");
            Add(d, "ctrl.select_worker_build",
                "Select a worker to build.", "Selecione um coletor para construir.", "Selecione um coletor para construir.", "请选择一名工人进行建造。", "Sélectionnez un ouvrier pour construire.", "Wählen Sie einen Arbeiter zum Bauen.", "حدد عاملًا للبناء.");
            Add(d, "ctrl.select_worker_repair",
                "Select at least one worker to repair.", "Selecione ao menos um coletor para reparar.", "Selecione pelo menos um coletor para reparar.", "请至少选择一名工人进行维修。", "Sélectionnez au moins un ouvrier pour réparer.", "Wählen Sie mindestens einen Arbeiter zum Reparieren.", "حدد عاملًا واحدًا على الأقل للإصلاح.");
            Add(d, "ctrl.settings_body",
                "Adjust audio and camera controls for this match.", "Ajuste áudio e controles de câmera para esta partida.", "Ajuste o áudio e os controlos de câmara para esta partida.", "调整本局的音频与镜头设置。", "Réglez l'audio et la caméra pour cette partie.", "Passen Sie Audio- und Kamerasteuerung für dieses Gefecht an.", "اضبط الصوت وتحكم الكاميرا لهذه الجولة.");
            Add(d, "ctrl.shortcuts_banner",
                "Shortcuts: [V] WASD+Follow | [G] Guard | [Y] Follow | [Z] Army | [.] Idle | [B] Build | [O] Orbital | [F1-F5] Heroes | [0-9] Groups", "Atalhos: [V] WASD+Câmera | [G] Defesa | [Y] Seguir | [Z] Exército | [.] Ocioso | [B] Construir | [O] Orbital | [F1-F5] Heróis | [0-9] Grupos", "Atalhos: [V] WASD+Câmara | [G] Defesa | [Y] Seguir | [Z] Exército | [.] Ocioso | [B] Construir | [O] Orbital | [F1-F5] Heróis | [0-9] Grupos", "快捷键：[V] WASD+跟随 | [G] 防御 | [Y] 跟随 | [Z] 全军 | [.] 空闲 | [B] 建造 | [O] 轨道 | [F1-F5] 英雄 | [0-9] 编队", "Raccourcis : [V] WASD+Suivi | [G] Garde | [Y] Suivre | [Z] Armée | [.] Inactif | [B] Construire | [O] Orbital | [F1-F5] Héros | [0-9] Groupes", "Tasten: [V] WASD+Folgen | [G] Wache | [Y] Folgen | [Z] Armee | [.] Untätig | [B] Bauen | [O] Orbital | [F1-F5] Helden | [0-9] Gruppen", "الاختصارات: [V] WASD+تتبع | [G] دفاع | [Y] متابعة | [Z] الجيش | [.] خامل | [B] بناء | [O] مداري | [F1-F5] أبطال | [0-9] مجموعات");
            Add(d, "ctrl.siege_active_tip",
                "SIEGE MODE ACTIVE (click to undeploy)", "MODO CERCO ATIVO (clique para recolher)", "MODO CERCO ATIVO (clique para recolher)", "攻城模式已激活（点击收起）", "MODE SIÈGE ACTIF (cliquez pour replier)", "BELAGERUNGSMODUS AKTIV (klicken zum Einfahren)", "وضع الحصار نشط (انقر للإلغاء)");
            Add(d, "ctrl.siege_inactive_tip",
                "Click to deploy Siege Mode.", "Clique para ativar Modo de Cerco.", "Clique para ativar Modo de Cerco.", "点击展开攻城模式。", "Cliquez pour activer le mode siège.", "Klicken, um Belagerungsmodus zu aktivieren.", "انقر لتفعيل وضع الحصار.");
            Add(d, "ctrl.siege_off",
                "Siege Mode OFF (mobile).", "Modo de Cerco DESATIVADO (móvel).", "Modo de Cerco DESATIVADO (móvel).", "攻城模式已关闭（可移动）。", "Mode siège DÉSACTIVÉ (mobile).", "Belagerungsmodus AUS (mobil).", "تم إيقاف وضع الحصار (متحرك).");
            Add(d, "ctrl.siege_on",
                "Siege Mode ON.", "Modo de Cerco ATIVADO.", "Modo de Cerco ATIVADO.", "攻城模式已开启。", "Mode siège ACTIVÉ.", "Belagerungsmodus EIN.", "تم تفعيل وضع الحصار.");
            Add(d, "ctrl.space_focus_hero",
                "Camera focused on primary hero.", "Câmera focada no herói principal.", "Câmara focada no herói principal.", "镜头已聚焦主英雄。", "Caméra centrée sur le héros principal.", "Kamera auf Hauptheld fokussiert.", "تم تركيز الكاميرا على البطل الرئيسي.");
            Add(d, "ctrl.ultimate",
                "Ultimate", "Suprema", "Suprema", "终极技", "Ultime", "Ultimativ", "المهارة القصوى");
            Add(d, "ctrl.undeploy",
                "Undeploy", "Recolher", "Recolher", "收起", "Replier", "Einfahren", "طي");
            Add(d, "ctrl.upgrade_citadel_tip",
                "Upgrade Command Center (Tier {0} -> {1})\nIncreases HP, armor, supply (+10) and unlocks advanced tech.", "Evoluir Centro de Comando (Nível {0} -> {1})\nAumenta Vida, blindagem, suprimento (+10) e desbloqueia tecnologia avançada.", "Melhorar Centro de Comando (Nível {0} -> {1})\nAumenta Vida, blindagem, suprimento (+10) e desbloqueia tecnologia avançada.", "升级指挥中心（{0} -> {1} 阶）\n提升生命、护甲、补给（+10）并解锁高阶科技。", "Améliorer le centre de commandement (Palier {0} -> {1})\nAugmente PV, armure, ravitaillement (+10) et débloque la tech avancée.", "Kommandozentrale ausbauen (Rang {0} -> {1})\nErhöht LP, Rüstung, Versorgung (+10) und schaltet Tech frei.", "ترقية مركز القيادة (رتبة {0} -> {1})\nتزيد الصحة والدرع والإمداد (+10) وتفتح التقنيات المتقدمة.");
            Add(d, "ctrl.visit_archon_siege_warn",
                "You are in an active siege defense. Leaving now will abandon the defense without rewards and return to the Archon Imperial Fortress.\n\nLeave anyway?", "Você está em uma defesa de cerco ativa. Sair agora abandonará a defesa sem recompensas e retornará à Fortaleza Imperial Arconde.\n\nDeseja realmente sair?", "Está numa defesa de cerco ativa. Sair agora abandonará a defesa sem recompensas e regressará à Fortaleza Imperial Arconde.\n\nDeseja mesmo sair?", "你正处于围城防御战中。现在离开将放弃防御且无奖励，并返回执政官帝国要塞。\n\n确定要离开吗？", "Vous êtes en pleine défense de siège. Quitter maintenant abandonne la défense sans récompense et retourne à la forteresse impériale Archonte.\n\nQuitter quand même ?", "Sie befinden sich in einer aktiven Belagerungsverteidigung. Verlassen bricht ohne Belohnung ab und kehrt zur Archon-Festung zurück.\n\nTrotzdem verlassen?", "أنت في خضم دفاع ضد حصار نشط. المغادرة الآن تُنهي الدفاع دون مكافآت وتعيدك إلى قلعة الأركون الإمبراطورية.\n\nهل تريد المغادرة على أي حال؟");
            Add(d, "ctrl.visit_archon_warn",
                "Leaving mid-battle ends this match without rewards and opens the Archon Imperial Fortress.\n\nLeave anyway?", "Sair no meio da batalha encerrará a partida atual sem aplicar recompensas e abrirá a Fortaleza Imperial Arconde.\n\nDeseja realmente sair?", "Sair a meio da batalha encerrará a partida atual sem atribuir recompensas e abrirá a Fortaleza Imperial Arconde.\n\nDeseja mesmo sair?", "战斗中途离开将结束当前对局且不发放奖励，并打开执政官帝国要塞。\n\n确定要离开吗？", "Quitter en pleine bataille termine cette partie sans récompense et ouvre la forteresse impériale Archonte.\n\nQuitter quand même ?", "Verlassen im Kampf beendet das Gefecht ohne Belohnung und öffnet die Archon-Festung.\n\nTrotzdem verlassen?", "المغادرة وسط المعركة تنهي الجولة دون مكافآت وتفتح قلعة الأركون الإمبراطورية.\n\nهل تريد المغادرة على أي حال؟");

            // =========================================================================
            // BASE UPGRADE MODAL, TECH TREE, BESTIARY & TAGS (pc.*) (143)
            // =========================================================================
            Add(d, "pc.archon_citadel_status",
                "ARCHON CATHEDRAL CITADEL: {0}/{1} HP (Lv.{2})  |  Spires: {3} (Lv.{4})  |  Waves: #{5}", "CIDADELA CATEDRAL ARCONDE: {0}/{1} Vida (Nv.{2})  |  Torres Espinho: {3} (Nv.{4})  |  Ondas Arconde: #{5}", "CIDADELA CATEDRAL ARCONDE: {0}/{1} Vida (Nv.{2})  |  Torres Espinho: {3} (Nv.{4})  |  Vagas Arconde: #{5}", "执政官大教堂堡垒：{0}/{1} 生命（{2} 级） |  尖塔：{3}（{4} 级） |  波次：#{5}", "CITADELLE-CATHÉDRALE ARCHONTE : {0}/{1} PV (Niv.{2})  |  Flèches : {3} (Niv.{4})  |  Vagues : #{5}", "ARCHON-KATHEDRALENZITADELLE: {0}/{1} LP (St.{2})  |  Türme: {3} (St.{4})  |  Wellen: #{5}", "قلعة كاتدرائية الأركون: {0}/{1} صحة (مستوى {2})  |  الأبراج: {3} (مستوى {4})  |  الموجات: #{5}");
            Add(d, "pc.arm_divine",
                "DIVINE", "DIVINA", "DIVINA", "神圣", "DIVINE", "GÖTTLICH", "إلهي");
            Add(d, "pc.arm_sum_default",
                "Standard protection", "Proteção padrão", "Proteção padrão", "标准防护", "Protection standard", "Standardschutz", "حماية قياسية");
            Add(d, "pc.arm_sum_divine",
                "Divine Armor: takes only 5% damage from all types except Chaos (100%)", "Armadura Divina: recebe apenas 5% de dano de todos os tipos exceto Caos (100%)", "Armadura Divina: recebe apenas 5% de dano de todos os tipos exceto Caos (100%)", "神圣护甲：仅承受非混乱攻击 5% 伤害（混乱为 100%）", "Armure divine : subit 5 % des dégâts de tous types sauf Chaos (100 %)", "Göttliche Rüstung: nimmt nur 5 % Schaden außer von Chaos (100 %)", "درع إلهي: يتلقى 5% فقط من الضرر باستثناء الفوضى (100%)");
            Add(d, "pc.arm_sum_fortified",
                "Resists Pierce/Magic (35%), Spell (60%), Hero (50%) & Normal (70%) | Weak vs Siege (150%)", "Resiste Perfurante/Magia (35%), Habilidade (60%), Herói (50%) e Normal (70%) | Fraco vs Cerco (150%)", "Resiste Perfurante/Magia (35%), Feitiço (60%), Herói (50%) e Normal (70%) | Fraco vs Cerco (150%)", "抗穿刺/魔法(35%)、法术(60%)、英雄(50%)、普通(70%) | 弱攻城(150%)", "Résiste Perçant/Magie (35 %), Sort (60 %), Héros (50 %) et Normal (70 %) | Faible vs Siège (150 %)", "Resistent gegen Stich/Magie (35 %), Zauber (60 %), Held (50 %) & Normal (70 %) | Schwach vs Belagerung (150 %)", "يقاوم الثاقب/السحر (35%) والتعويذة (60%) والبطل (50%) والعادي (70%) | ضعيف أمام الحصار (150%)");
            Add(d, "pc.arm_sum_heavy",
                "Resists Pierce (90%) | Weak vs Magic (200%)", "Resiste Perfurante (90%) | Fraco vs Magia (200%)", "Resiste Perfurante (90%) | Fraco vs Magia (200%)", "抗穿刺(90%) | 弱魔法(200%)", "Résiste Perçant (90 %) | Faible vs Magie (200 %)", "Resistent gegen Stich (90 %) | Schwach vs Magie (200 %)", "يقاوم الثاقب (90%) | ضعيف أمام السحر (200%)");
            Add(d, "pc.arm_sum_hero",
                "Resists Pierce, Siege & Magic (50%) and Spell (70%)", "Resiste Perfurante, Cerco e Magia (50%) e Habilidade (70%)", "Resiste Perfurante, Cerco e Magia (50%) e Feitiço (70%)", "抗穿刺/攻城/魔法(50%) 及法术(70%)", "Résiste Perçant, Siège et Magie (50 %) et Sort (70 %)", "Resistent gegen Stich, Belagerung & Magie (50 %) und Zauber (70 %)", "يقاوم الثاقب والحصار والسحر (50%) والتعويذة (70%)");
            Add(d, "pc.arm_sum_light",
                "Weak vs Pierce (200%) & Magic (125%)", "Fraco vs Perfurante (200%) e Magia (125%)", "Fraco vs Perfurante (200%) e Magia (125%)", "弱穿刺(200%) 与魔法(125%)", "Faible vs Perçant (200 %) et Magie (125 %)", "Schwach gegen Stich (200 %) & Magie (125 %)", "ضعيف أمام الثاقب (200%) والسحر (125%)");
            Add(d, "pc.arm_sum_medium",
                "Resists Siege (50%), Pierce (75%) & Magic (75%) | Weak vs Normal (150%)", "Resiste Cerco (50%), Perfurante (75%) e Magia (75%) | Fraco vs Normal (150%)", "Resiste Cerco (50%), Perfurante (75%) e Magia (75%) | Fraco vs Normal (150%)", "抗攻城(50%)、穿刺/魔法(75%) | 弱普通(150%)", "Résiste Siège (50 %), Perçant (75 %) et Magie (75 %) | Faible vs Normal (150 %)", "Resistent gegen Belagerung (50 %), Stich/Magie (75 %) | Schwach vs Normal (150 %)", "يقاوم الحصار (50%) والثاقب والسحر (75%) | ضعيف أمام العادي (150%)");
            Add(d, "pc.arm_sum_unarmored",
                "Weak vs Pierce (150%) & Siege (150%)", "Fraco vs Perfurante (150%) e Cerco (150%)", "Fraco vs Perfurante (150%) e Cerco (150%)", "弱穿刺(150%) 与攻城(150%)", "Faible vs Perçant (150 %) et Siège (150 %)", "Schwach gegen Stich (150 %) & Belagerung (150 %)", "ضعيف أمام الثاقب (150%) والحصار (150%)");
            Add(d, "pc.atk_spell",
                "SPELL", "MAGIA", "FEITIÇO", "法术", "SORT", "ZAUBER", "تعويذة");
            Add(d, "pc.atk_sum_chaos",
                "Full damage (100%) vs all armor types (incl. Divine & Fortified)", "Dano total (100%) contra todos os tipos de armadura (incl. Divina e Fortificada)", "Dano total (100%) contra todos os tipos de armadura (incl. Divina e Fortificada)", "对所有护甲类型造成 100% 全额伤害（含神圣与城甲）", "Dégâts complets (100 %) contre toutes les armures (y compris divine et fortifiée)", "Voller Schaden (100 %) gegen alle Rüstungen (inkl. Göttlich & Befestigt)", "ضرر كامل (100%) ضد جميع الدروع (بما فيها الإلهي والمحصّن)");
            Add(d, "pc.atk_sum_default",
                "Standard damage (100%)", "Dano padrão (100%)", "Dano padrão (100%)", "标准伤害 (100%)", "Dégâts standard (100 %)", "Standardschaden (100 %)", "ضرر قياسي (100%)");
            Add(d, "pc.atk_sum_hero",
                "Full damage (100%) vs troops | 50% vs Fortified | 5% vs Divine", "Dano total (100%) vs tropas | 50% vs Fortificado | 5% vs Divino", "Dano total (100%) vs tropas | 50% vs Fortificado | 5% vs Divino", "对部队 100% | 对城甲 50% | 对神圣 5%", "100 % vs troupes | 50 % vs fortifiée | 5 % vs divine", "100 % vs Truppen | 50 % vs Befestigt | 5 % vs Göttlich", "100% ضد القوات | 50% ضد المحصّن | 5% ضد الإلهي");
            Add(d, "pc.atk_sum_magic",
                "Strong vs Heavy (200%) & Light (125%) | Weak vs Fortified (35%), Divine (5%) & Magic Immune (0%)", "Forte vs Pesado (200%) e Leve (125%) | Fraco vs Fortificado (35%), Divino (5%) e Imune à Magia (0%)", "Forte vs Pesado (200%) e Leve (125%) | Fraco vs Fortificado (35%), Divino (5%) e Imune à Magia (0%)", "克重甲(200%)与轻甲(125%) | 弱城甲(35%)、神圣(5%)、魔免(0%)", "Fort vs Lourd (200 %) et Léger (125 %) | Faible vs Fortifié (35 %), Divin (5 %) et Immunité magie (0 %)", "Stark vs Schwer (200 %) & Leicht (125 %) | Schwach vs Befestigt (35 %), Göttlich (5 %) & Magieimmun (0 %)", "قوي ضد الثقيل (200%) والخفيف (125%) | ضعيف ضد المحصّن (35%) والإلهي (5%) والمحصّن سحريًا (0%)");
            Add(d, "pc.atk_sum_normal",
                "Strong vs Medium (150%) | Weak vs Fortified (70%) & Divine (5%)", "Forte vs Médio (150%) | Fraco vs Fortificado (70%) e Divino (5%)", "Forte vs Médio (150%) | Fraco vs Fortificado (70%) e Divino (5%)", "克中甲(150%) | 弱城甲(70%)、神圣(5%)", "Fort vs Moyen (150 %) | Faible vs Fortifié (70 %) et Divin (5 %)", "Stark vs Mittel (150 %) | Schwach vs Befestigt (70 %) & Göttlich (5 %)", "قوي ضد المتوسط (150%) | ضعيف ضد المحصّن (70%) والإلهي (5%)");
            Add(d, "pc.atk_sum_pierce",
                "Strong vs Light (200%) & Unarmored (150%) | Weak vs Fortified (35%) & Divine (5%)", "Forte vs Leve (200%) e Sem Armadura (150%) | Fraco vs Fortificado (35%) e Divino (5%)", "Forte vs Leve (200%) e Sem Armadura (150%) | Fraco vs Fortificado (35%) e Divino (5%)", "克轻甲(200%)与无甲(150%) | 弱城甲(35%)、神圣(5%)", "Fort vs Léger (200 %) et Sans armure (150 %) | Faible vs Fortifié (35 %) et Divin (5 %)", "Stark vs Leicht (200 %) & Ungepanzert (150 %) | Schwach vs Befestigt (35 %) & Göttlich (5 %)", "قوي ضد الخفيف (200%) وبلا درع (150%) | ضعيف ضد المحصّن (35%) والإلهي (5%)");
            Add(d, "pc.atk_sum_siege",
                "Strong vs Fortified (150%) & Unarmored (150%) | Weak vs Medium (50%) & Divine (5%)", "Forte vs Fortificado (150%) e Sem Armadura (150%) | Fraco vs Médio (50%) e Divino (5%)", "Forte vs Fortificado (150%) e Sem Armadura (150%) | Fraco vs Médio (50%) e Divino (5%)", "克城甲(150%)与无甲(150%) | 弱中甲(50%)、神圣(5%)", "Fort vs Fortifié (150 %) et Sans armure (150 %) | Faible vs Moyen (50 %) et Divin (5 %)", "Stark vs Befestigt (150 %) & Ungepanzert (150 %) | Schwach vs Mittel (50 %) & Göttlich (5 %)", "قوي ضد المحصّن (150%) وبلا درع (150%) | ضعيف ضد المتوسط (50%) والإلهي (5%)");
            Add(d, "pc.atk_sum_spell",
                "Skill damage (100% vs Light/Medium/Heavy) | 70% vs Hero | 60% vs Fortified | 5% vs Divine (reduced by Magic Resist)", "Dano de habilidade (100% vs Leve/Médio/Pesado) | 70% vs Herói | 60% vs Fortificado | 5% vs Divino (reduzido por Resistência Mágica)", "Dano de feitiço (100% vs Leve/Médio/Pesado) | 70% vs Herói | 60% vs Fortificado | 5% vs Divino (reduzido por Resistência Mágica)", "技能伤害（对轻/中/重甲 100%）| 英雄 70% | 城甲 60% | 神圣 5%（受魔抗减免）", "Dégâts de sort (100 % vs Léger/Moyen/Lourd) | 70 % vs Héros | 60 % vs Fortifié | 5 % vs Divin (réduit par résistance magique)", "Fähigkeitsschaden (100 % vs Leicht/Mittel/Schwer) | 70 % vs Held | 60 % vs Befestigt | 5 % vs Göttlich (Magieresistenz wirkt)", "ضرر مهارة (100% ضد الخفيف/المتوسط/الثقيل) | 70% ضد البطل | 60% ضد المحصّن | 5% ضد الإلهي (تخفضه مقاومة السحر)");
            Add(d, "pc.badge_boss",
                "BOSS Lv.{0}", "CHEFE Nv.{0}", "CHEFE Nv.{0}", "首领 {0} 级", "BOSS Niv.{0}", "BOSS St.{0}", "زعيم {0}");
            Add(d, "pc.badge_green",
                "GREEN Lv.{0}", "VERDE Nv.{0}", "VERDE Nv.{0}", "绿阶 {0} 级", "VERT Niv.{0}", "GRÜN St.{0}", "أخضر {0}");
            Add(d, "pc.badge_orange",
                "ORANGE Lv.{0}", "LAR. Nv.{0}", "LAR. Nv.{0}", "橙阶 {0} 级", "ORANGE Niv.{0}", "ORANGE St.{0}", "برتقالي {0}");
            Add(d, "pc.badge_red",
                "RED Lv.{0}", "VERM. Nv.{0}", "VERM. Nv.{0}", "红阶 {0} 级", "ROUGE Niv.{0}", "ROT St.{0}", "أحمر {0}");
            Add(d, "pc.br_barracks_desc",
                "Unlocks higher-tier Arcana Classes, Unique Heroes, Stealth & Orbital Flak.", "Desbloqueia Classes Arcanas, Heróis Únicos, Furtivos e Flak Orbital.", "Desbloqueia Classes Arcanas, Heróis Únicos, Furtivos e Flak Orbital.", "解锁高阶奥秘职业、独特英雄、隐身单位与轨道防空炮。", "Débloque les classes Arcana avancées, héros uniques, furtifs et flak orbital.", "Schaltet höhere Arcana-Klassen, Helden, Tarnung & Orbital-Flak frei.", "يفتح فئات أركانا المتقدمة والأبطال الفريدين والمتخفين ومضادات المدار.");
            Add(d, "pc.br_barracks_title",
                "BARRACKS (Classes + Uniques + Tactical)", "QUARTEL (Classes + Únicos + Táticas)", "QUARTEL (Classes + Únicos + Táticas)", "兵营（职业 + 独特 + 战术）", "CASERNE (Classes + Uniques + Tactique)", "KASERNE (Klassen + Einzigartige + Taktik)", "الثكنة (الفئات + الفريدون + التكتيكي)");
            Add(d, "pc.br_citadel_desc",
                "Raises Citadel HP & Armor and unlocks higher tiers for every structure.", "Eleva Vida e Armadura da Cidadela e desbloqueia níveis mais altos para todas as outras estruturas.", "Aumenta a Vida e Armadura da Cidadela e desbloqueia níveis superiores para todas as estruturas.", "提升堡垒生命与护甲，并解锁所有其他建筑的更高阶位。", "Augmente PV et armure de la citadelle et débloque les niveaux supérieurs de chaque bâtiment.", "Erhöht LP & Rüstung der Zitadelle und schaltet höhere Stufen für alle Gebäude frei.", "ترفع صحة ودرع القلعة وتفتح مستويات أعلى لجميع المباني الأخرى.");
            Add(d, "pc.br_citadel_title",
                "ANU CITADEL (Central Bastion)", "CIDADELA ANU (Bastião Central)", "CIDADELA ANU (Bastião Central)", "ANU 堡垒（中央要塞）", "CITADELLE ANU (Bastion central)", "ANU-ZITADELLE (Zentralbastion)", "قلعة ANU (الحصن المركزي)");
            Add(d, "pc.br_hangar_desc",
                "Unlocks Probes, Carriers, Fighters and Cosmic tier ships (Lv.3+).", "Desbloqueia Sondas, Porta-Drones, Caças e naves Cósmicas (Nv.3+).", "Desbloqueia Sondas, Porta-Drones, Caças e naves Cósmicas (Nv.3+).", "解锁探测器、母舰、战机与宇宙级星舰（3 级以上）。", "Débloque sondes, porte-drones, chasseurs et vaisseaux cosmiques (Niv.3+).", "Schaltet Sonden, Träger, Jäger und Kosmosschiffe (St.3+) frei.", "تفتح المجسات وحاملات الدرون والمقاتلات والسفن الكونية (مستوى 3+).");
            Add(d, "pc.br_hangar_title",
                "STAR HANGAR (Air & Cosmic)", "HANGAR ESTELAR (Aéreo & Cósmico)", "HANGAR ESTELAR (Aéreo & Cósmico)", "星际机库（空中与宇宙）", "HANGAR STELLAIRE (Air et Cosmos)", "STERNENHANGAR (Luft & Kosmos)", "حظيرة النجوم (جوي وكوني)");
            Add(d, "pc.br_monster_desc",
                "Unlocks allied monsters, Harpy, EMP Spark, Purifier and Basalt Mini-Boss.", "Desbloqueia criaturas aliadas, Garça, Vespa EMP, Purificador e Minichefe Basalto.", "Desbloqueia criaturas aliadas, Garça, Vespa EMP, Purificador e Minichefe Basalto.", "解锁友方怪物、鹰身女妖、电磁蜂、净化者与玄武小首领。", "Débloque créatures alliées, harpie, étincelle EMP, purificateur et mini-boss basalte.", "Schaltet Monster, Harpyie, EMP-Funke, Reiniger und Basalt-Miniboss frei.", "يفتح الوحوش الحليفة والهاربي ونبضة EMP والمطهّر وزعيم البازلت المصغر.");
            Add(d, "pc.br_monster_title",
                "ANU MONSTER SANCTUARY", "SANTUÁRIO DE MONSTROS ANU", "SANTUÁRIO DE MONSTROS ANU", "ANU 怪物圣殿", "SANCTUAIRE DES MONSTRES ANU", "ANU-MONSTERHEILIGTUM", "ملاذ وحوش ANU");
            Add(d, "pc.br_refinery_desc",
                "Increases carry capacity and harvest speed for Crystals & Metals (Organic is for living troops only).", "Aumenta carga e velocidade dos Rovers, Drones e Golens em Cristais e Metais (Orgânica é exclusiva para tropas vivas).", "Aumenta a carga e velocidade dos Rovers, Drones e Golens em Cristais e Metais (Orgânica é exclusiva para tropas vivas).", "提升漫游车、无人机与魔像的水晶和金属运载量与采集速度（有机物仅供生命部队）。", "Augmente capacité et vitesse de récolte des cristaux et métaux (organique réservé au vivant).", "Erhöht Tragkraft & Abbautempo für Kristalle & Metalle (Organik nur für lebende Truppen).", "تزيد سعة وسرعة حصد البلورات والفلزات (المادة العضوية للقوات الحية فقط).");
            Add(d, "pc.br_refinery_title",
                "REFINERY & WARCRAFT HARVESTERS", "REFINARIA & COLETORES WARCRAFT", "REFINARIA & COLETORES WARCRAFT", "精炼厂与魔兽采集者", "RAFFINERIE ET RÉCOLTEURS WARCRAFT", "RAFFINERIE & WARCRAFT-SAMMLER", "المصفاة وحاصدات الموارد");
            Add(d, "pc.br_short_barracks",
                "Barracks", "Quartel", "Quartel", "兵营", "Caserne", "Kaserne", "ثكنة");
            Add(d, "pc.br_short_base",
                "Base", "Base", "Base", "基地", "Base", "Basis", "قاعدة");
            Add(d, "pc.br_short_citadel",
                "Citadel", "Cidadela", "Cidadela", "堡垒", "Citadelle", "Zitadelle", "قلعة");
            Add(d, "pc.br_short_hangar",
                "Hangar", "Hangar", "Hangar", "机库", "Hangar", "Hangar", "حظيرة");
            Add(d, "pc.br_short_monster",
                "Sanctuary", "Santuário", "Santuário", "圣殿", "Sanctuaire", "Heiligtum", "ملاذ");
            Add(d, "pc.br_short_refinery",
                "Refinery", "Refinaria", "Refinaria", "精炼厂", "Raffinerie", "Raffinerie", "مصفاة");
            Add(d, "pc.br_short_tower",
                "Tower", "Torre", "Torre", "防御塔", "Tour", "Turm", "برج");
            Add(d, "pc.br_tower_desc",
                "Boosts Damage, Range, Fire Rate, Splash (Lv.3+) and anti-Cosmic flak (Lv.4+).", "Aumenta Dano, Alcance, Cadência, Área (Nv.3+) e alcance anti-Cósmico (Nv.4+).", "Aumenta Dano, Alcance, Cadência, Área (Nv.3+) e alcance anti-Cósmico (Nv.4+).", "提升伤害、射程、攻速、溅射（3级+）与对宇宙防空（4级+）。", "Augmente dégâts, portée, cadence, zone (Niv.3+) et portée anti-cosmique (Niv.4+).", "Steigert Schaden, Reichweite, Feuerrate, Flächenwirkung (St.3+) & Anti-Kosmos (St.4+).", "تعزز الضرر والمدى وسرعة الإطلاق والانفجار (مستوى 3+) ومضاد الكوني (مستوى 4+).");
            Add(d, "pc.br_tower_title",
                "DEFENSE TOWERS (3 Lanes)", "TORRES DE DEFESA (3 Rotas)", "TORRES DE DEFESA (3 Rotas)", "防御塔（三路）", "TOURS DE DÉFENSE (3 voies)", "VERTEIDIGUNGSTÜRME (3 Linien)", "أبراج الدفاع (3 مسارات)");
            Add(d, "pc.build_now",
                "BUILD NOW", "CONSTRUIR AGORA", "CONSTRUIR AGORA", "立即建造", "CONSTRUIRE", "JETZT BAUEN", "ابنِ الآن");
            Add(d, "pc.citadel_req",
                "Citadel Lv.{0}+", "Cidadela Nv.{0}+", "Cidadela Nv.{0}+", "堡垒 {0} 级+", "Citadelle Niv.{0}+", "Zitadelle St.{0}+", "القلعة مستوى {0}+");
            Add(d, "pc.creep_all",
                "ALL ({0})", "TODOS ({0})", "TODOS ({0})", "全部 ({0})", "TOUS ({0})", "ALLE ({0})", "الكل ({0})");
            Add(d, "pc.creep_boss",
                "BOSS (Lv.8+)", "CHEFE (Nv.8+)", "CHEFE (Nv.8+)", "首领 (8级+)", "BOSS (Niv.8+)", "BOSS (St.8+)", "زعيم (8+)");
            Add(d, "pc.creep_green",
                "GREEN (Lv.1-2)", "VERDE (Nv.1-2)", "VERDE (Nv.1-2)", "绿阶 (1-2级)", "VERT (Niv.1-2)", "GRÜN (St.1-2)", "أخضر (1-2)");
            Add(d, "pc.creep_orange",
                "ORANGE (Lv.3-5)", "LARANJA (Nv.3-5)", "LARANJA (Nv.3-5)", "橙阶 (3-5级)", "ORANGE (Niv.3-5)", "ORANGE (St.3-5)", "برتقالي (3-5)");
            Add(d, "pc.creep_red",
                "RED (Lv.6-7)", "VERMELHO (Nv.6-7)", "VERMELHO (Nv.6-7)", "红阶 (6-7级)", "ROUGE (Niv.6-7)", "ROT (St.6-7)", "أحمر (6-7)");
            Add(d, "pc.econ_army",
                "COMBAT UNITS", "UNIDADES COMBATE", "UNIDADES COMBATE", "作战单位", "UNITÉS DE COMBAT", "KAMPEINHEITEN", "وحدات قتالية");
            Add(d, "pc.econ_crystals",
                "EST. CRYSTALS", "CRISTAIS ESTIM.", "CRISTAIS ESTIM.", "预计水晶", "CRISTAUX EST.", "GESCH. KRISTALLE", "البلورات المقدرة");
            Add(d, "pc.econ_heroes",
                "ACTIVE HEROES", "CAMPEÕES ATIVOS", "CAMPEÕES ATIVOS", "出战英雄", "HÉROS ACTIFS", "AKTIVE HELDEN", "الأبطال النشطون");
            Add(d, "pc.econ_idle",
                "IDLE [.]", "OCIOSOS [.]", "OCIOSOS [.]", "空闲 [.]", "INACTIFS [.]", "UNTÄTIG [.]", "خاملون [.]");
            Add(d, "pc.econ_metal",
                "EST. METAL", "METAL ESTIM.", "METAL ESTIM.", "预计金属", "MÉTAL EST.", "GESCH. METALL", "الفلزات المقدرة");
            Add(d, "pc.econ_miners",
                "ACTIVE MINERS", "COLETORES ATIVOS", "COLETORES ATIVOS", "在岗工人", "MINEURS ACTIFS", "AKTIVE SAMMLER", "العمال النشطون");
            Add(d, "pc.econ_upkeep_band",
                "UPKEEP ({0})", "MANUT. ({0})", "MANUT. ({0})", "维护 ({0})", "ENTRETIEN ({0})", "UNTERHALT ({0})", "الصيانة ({0})");
            Add(d, "pc.econ_upkeep_income",
                "UPKEEP INCOME", "RENDA MANUT.", "REND. MANUT.", "维护收益", "REVENU NET", "UNTERHALTSEINK.", "دخل الصيانة");
            Add(d, "pc.empty_classes",
                "No class matches the current filter/search.", "Nenhuma classe encontrada para o filtro/busca atual.", "Nenhuma classe encontrada para o filtro/pesquisa atual.", "当前筛选/搜索下没有匹配的职业。", "Aucune classe ne correspond au filtre ou à la recherche.", "Keine Klasse entspricht dem aktuellen Filter/Suchbegriff.", "لا توجد فئة تطابق التصفية أو البحث الحالي.");
            Add(d, "pc.empty_creeps",
                "No creeps found for current filter.", "Nenhuma criatura encontrada para o filtro atual.", "Nenhuma criatura encontrada para o filtro atual.", "当前筛选下没有匹配的生物。", "Aucune créature trouvée pour ce filtre.", "Keine Kreaturen für den aktuellen Filter gefunden.", "لم يُعثر على مخلوقات لهذا الفلتر.");
            Add(d, "pc.err_not_ready",
                "Not ready yet.", "Ainda não está pronto.", "Ainda não está pronto.", "尚未就绪。", "Pas encore prêt.", "Noch nicht bereit.", "غير جاهز بعد.");
            Add(d, "pc.filter_all",
                "ALL ({0})", "TODAS ({0})", "TODAS ({0})", "全部 ({0})", "TOUTES ({0})", "ALLE ({0})", "الكل ({0})");
            Add(d, "pc.filter_balance",
                "BALANCE", "EQUILÍBRIO", "EQUILÍBRIO", "平衡", "ÉQUILIBRE", "GLEICHGEWICHT", "التوازن");
            Add(d, "pc.filter_chaos",
                "CHAOS", "CAOS", "CAOS", "混乱", "CHAOS", "CHAOS", "الفوضى");
            Add(d, "pc.filter_order",
                "ORDER", "ORDEM", "ORDEM", "秩序", "ORDRE", "ORDNUNG", "النظام");
            Add(d, "pc.filter_tactical",
                "TACTICAL/AA", "TÁTICAS/AA", "TÁTICAS/AA", "战术/防空", "TACTIQUE/AA", "TAKTIK/FLAK", "تكتيكي/مضاد جو");
            Add(d, "pc.filter_uniques",
                "UNIQUES ({0})", "ÚNICOS ({0})", "ÚNICOS ({0})", "独特 ({0})", "UNIQUES ({0})", "EINZIGARTIG ({0})", "فريدون ({0})");
            Add(d, "pc.filter_unlocked",
                "UNLOCKED", "DESBLOQUEADAS", "DESBLOQUEADAS", "已解锁", "DÉBLOQUÉES", "FREIGESCHALTET", "مفتوحة");
            Add(d, "pc.gen_live",
                "IN BATTLE (Lv.{0}) | HP {1}/{2}", "EM CAMPO (Nv.{0}) | Vida {1}/{2}", "EM CAMPO (Nv.{0}) | Vida {1}/{2}", "战场中（{0} 级） | 生命 {1}/{2}", "EN COMBAT (Niv.{0}) | PV {1}/{2}", "IM KAMPF (St.{0}) | LP {1}/{2}", "في المعركة (مستوى {0}) | صحة {1}/{2}");
            Add(d, "pc.gen_reserve",
                "IMPERIAL RESERVE (Other Planet)", "RESERVA IMPERIAL (Outro Planeta)", "RESERVA IMPERIAL (Outro Planeta)", "帝国预备队（其他星球）", "RÉSERVE IMPÉRIALE (Autre planète)", "KAISERL. RESERVE (Anderer Planet)", "الاحتياطي الإمبراطوري (كوكب آخر)");
            Add(d, "pc.gen_reviving",
                "DEFEATED | Revives in {0}s", "ABATIDO | Renasce no Altar em {0}s", "ABATIDO | Renasce no Altar em {0}s", "已被击败 | {0}秒后复活", "VAINCU | Réanime dans {0}s", "BESIEGT | Wiederbelebung in {0}s", "مهزوم | يعود خلال {0}ث");
            Add(d, "pc.global_queue_empty",
                "No items in ANU production queues.", "Nenhum item em produção nas estruturas ANU.", "Nenhum item em produção nas estruturas ANU.", "ANU 建筑生产队列为空。", "Aucun élément en production dans les files ANU.", "Keine Aufträge in den ANU-Produktionswarteschlangen.", "لا توجد عناصر في قوائم إنتاج ANU.");
            Add(d, "pc.global_queue_head",
                "GLOBAL QUEUE\n(CLICK CANCELS 100%)", "FILA GLOBAL\n(CLIQUE CANCELA 100%)", "FILA GLOBAL\n(CLIQUE CANCELA 100%)", "全局队列\n（点击全额取消）", "FILE GLOBALE\n(CLIC ANNULE 100 %)", "GLOBALE SCHLANGE\n(KLICK ERSTATTET 100 %)", "القائمة العامة\n(انقر لإلغاء 100%)");
            Add(d, "pc.head_archon_excl",
                "ARCHON EXCLUSIVE TROOPS ({0})", "TROPAS EXCLUSIVAS DO IMPÉRIO ARCONDE ({0})", "TROPAS EXCLUSIVAS DO IMPÉRIO ARCONDE ({0})", "执政官帝国专属部队 ({0})", "TROUPES EXCLUSIVES ARCHONTES ({0})", "EXKLUSIVE ARCHON-TRUPPEN ({0})", "قوات إمبراطورية الأركون الحصرية ({0})");
            Add(d, "pc.head_archon_generals",
                "ARCHON EMPIRE GENERALS ({0} COMMANDERS)", "GENERAIS ESPECIAIS DO IMPÉRIO ARCONDE ({0} COMANDANTES)", "GENERAIS ESPECIAIS DO IMPÉRIO ARCONDE ({0} COMANDANTES)", "执政官帝国特殊将军（{0} 位指挥官）", "GÉNÉRAUX DE L'EMPIRE ARCHONTE ({0} COMMANDANTS)", "ARCHON-IMPERIUMSGENERÄLE ({0} KOMMANDANTEN)", "قادة إمبراطورية الأركون ({0} قادة)");
            Add(d, "pc.head_archon_lotd",
                "ARCHON LOT D VERTICAL UNITS ({0})", "ARCONDE - LOTE D COMBATE VERTICAL ({0})", "ARCONDE - LOTE D COMBATE VERTICAL ({0})", "执政官——D批垂直空战兵种 ({0})", "ARCHONTE - LOT D COMBAT VERTICAL ({0})", "ARCHON - LOS D VERTIKALKAMPF ({0})", "الأركون - الدفعة D للقتال العمودي ({0})");
            Add(d, "pc.head_archon_monsters",
                "ARCHON ABYSSAL MONSTERS ({0})", "MONSTROS CORROMPIDOS DA FOSSA ARCONDE ({0})", "MONSTROS CORROMPIDOS DA FOSSA ARCONDE ({0})", "执政官深渊腐化怪物 ({0})", "MONSTRES ABYSSAUX ARCHONTES ({0})", "VERDERBTE ARCHON-ABGRUNDMONSTER ({0})", "وحوش هاوية الأركون الفاسدة ({0})");
            Add(d, "pc.head_archon_ships",
                "ARCHON ARMADA SHIPS ({0})", "NAVES DA ARMADA ORBITAL ARCONDE ({0})", "NAVES DA ARMADA ORBITAL ARCONDE ({0})", "执政官轨道舰队星舰 ({0})", "VAISSEAUX DE L'ARMADA ARCHONTE ({0})", "SCHIFFE DER ARCHON-ARMADA ({0})", "سفن أسطول الأركون المداري ({0})");
            Add(d, "pc.head_econ",
                "ECONOMY & REAL-TIME TELEMETRY", "ECONOMIA & TELEMETRIA EM TEMPO REAL", "ECONOMIA & TELEMETRIA EM TEMPO REAL", "经济与实时遥测", "ÉCONOMIE ET TÉLÉMÉTRIE EN DIRECT", "WIRTSCHAFT & ECHTZEIT-TELEMETRIE", "الاقتصاد والقياس المباشر");
            Add(d, "pc.head_monsters",
                "ANU MONSTER SANCTUARY ({0} CREATURES & TACTICALS)", "SANTUÁRIO DE MONSTROS ANU ({0} CRIATURAS & TÁTICAS)", "SANTUÁRIO DE MONSTROS ANU ({0} CRIATURAS & TÁTICAS)", "ANU 怪物圣殿（{0} 种生物与战术）", "SANCTUAIRE DES MONSTRES ANU ({0} CRÉATURES & TACTIQUES)", "ANU-MONSTERHEILIGTUM ({0} KREATUREN & TAKTIK)", "ملاذ وحوش ANU ({0} مخلوقات وتكتيكات)");
            Add(d, "pc.head_presets",
                "WAVE COMPOSITION PRESETS (LOL/SC2)", "PREDEFINIÇÕES DE COMPOSIÇÃO DE ONDA (ESTILO LOL/SC2)", "PREDEFINIÇÕES DE COMPOSIÇÃO DE VAGA (LOL/SC2)", "波次兵种编成预设（LOL/SC2）", "PRÉRÉGLAGES DE COMPOSITION DE VAGUE (LOL/SC2)", "WELLEN-ZUSAMMENSETZUNG (LOL/SC2)", "تشكيلات الموجات الجاهزة (LOL/SC2)");
            Add(d, "pc.head_quick_build",
                "QUICK CONSTRUCTION (ENTERS 3D GHOST PLACEMENT)", "CONSTRUÇÃO RÁPIDA DE ESTRUTURAS (MODO POSICIONAMENTO 3D)", "CONSTRUÇÃO RÁPIDA DE ESTRUTURAS (MODO POSICIONAMENTO 3D)", "快捷建造（进入 3D 虚影放置）", "CONSTRUCTION RAPIDE (PLACEMENT 3D)", "SCHNELLBAU (3D-PLATZIERUNG)", "البناء السريع (وضع المعاينة ثلاثي الأبعاد)");
            Add(d, "pc.head_ships",
                "ANU STAR HANGAR ({0} AIR & COSMIC SHIPS)", "HANGAR ESTELAR ANU ({0} NAVES AÉREAS & CÓSMICAS)", "HANGAR ESTELAR ANU ({0} NAVES AÉREAS & CÓSMICAS)", "ANU 星际机库（{0} 艘空中与宇宙星舰）", "HANGAR STELLAIRE ANU ({0} VAISSEAUX AÉRIENS & COSMIQUES)", "ANU-STERNENHANGAR ({0} LUFT- & KOSMOSSCHIFFE)", "حظيرة نجوم ANU ({0} سفن جوية وكونية)");
            Add(d, "pc.head_tech_tree",
                "ANU TECH TREE (TIER 1 to TIER 5)", "ÁRVORE TECNOLÓGICA ANU (NÍVEL 1 a NÍVEL 5)", "ÁRVORE TECNOLÓGICA ANU (NÍVEL 1 a NÍVEL 5)", "ANU 科技树（1 阶至 5 阶）", "ARBRE TECHNOLOGIQUE ANU (PALIER 1 à 5)", "ANU-TECHBAUM (RANG 1 bis 5)", "شجرة تقنية ANU (رتبة 1 إلى 5)");
            Add(d, "pc.head_workers",
                "WARCRAFT HARVESTERS (SPIDER ROVER | HOVER DRONE | GOLEM)", "COLETORES WARCRAFT (ROVER ARANHA | DRONE FLUTUANTE | GOLEM INDÍGENA)", "COLETORES WARCRAFT (ROVER ARANHA | DRONE FLUTUANTE | GOLEM INDÍGENA)", "魔兽采集者（蜘蛛漫游车 | 浮游无人机 | 魔像）", "RÉCOLTEURS WARCRAFT (ROVER ARAIGNÉE | DRONE | GOLEM)", "WARCRAFT-SAMMLER (SPINNENROVER | SCHWEBEDROHNE | GOLEM)", "حاصدات الموارد (روفر عنكبوت | درون طائر | غولم)");
            Add(d, "pc.kicker",
                "ANU BASE TACTICAL COMMAND | STARCRAFT + LOL + WARCRAFT", "CENTRAL TÁTICA DA BASE ANU | STARCRAFT + LOL + WARCRAFT", "CENTRAL TÁTICA DA BASE ANU | STARCRAFT + LOL + WARCRAFT", "ANU 基地战术指挥中心 | 星际 + 英雄 + 魔兽", "COMMANDEMENT TACTIQUE ANU | STARCRAFT + LOL + WARCRAFT", "ANU-BASIS-TAKTIKZENTRALE | STARCRAFT + LOL + WARCRAFT", "القيادة التكتيكية لقاعدة ANU");
            Add(d, "pc.lane_all",
                "3 LANES", "3 ROTAS", "3 ROTAS", "三路", "3 VOIES", "3 LINIEN", "3 مسارات");
            Add(d, "pc.lane_bot",
                "BOT", "BAIXO", "BAIXO", "下路", "BAS", "UNTEN", "أسفل");
            Add(d, "pc.lane_feedback_all",
                "Auto waves split across all 3 lanes (Top, Mid, Bot).", "Ondas automáticas divididas nas 3 rotas (Topo, Meio e Baixo).", "Vagas automáticas divididas nas 3 rotas (Topo, Meio e Baixo).", "自动波次将分配至三路（上、中、下）。", "Vagues auto réparties sur les 3 voies (Haut, Milieu, Bas).", "Auto-Wellen auf alle 3 Linien verteilt (Oben, Mitte, Unten).", "الموجات التلقائية موزعة على المسارات الثلاثة (أعلى، وسط، أسفل).");
            Add(d, "pc.lane_feedback_one",
                "All auto waves focused on lane: {0}!", "Foco total de ondas concentrado na rota: {0}!", "Foco total de vagas concentrado na rota: {0}!", "所有自动波次已集中至兵线：{0}！", "Toutes les vagues auto ciblent la voie : {0} !", "Alle Auto-Wellen fokussieren Linie: {0}!", "تم تركيز كل الموجات التلقائية على المسار: {0}!");
            Add(d, "pc.lane_mid",
                "MID", "MEIO", "MEIO", "中路", "MILIEU", "MITTE", "وسط");
            Add(d, "pc.lane_top",
                "TOP", "TOPO", "TOPO", "上路", "HAUT", "OBEN", "أعلى");
            Add(d, "pc.layer_air",
                "AIR", "AÉREA", "AÉREA", "空中", "AÉRIEN", "LUFT", "جوي");
            Add(d, "pc.layer_cosmic",
                "COSMIC", "CÓSMICA", "CÓSMICA", "宇宙", "COSMIQUE", "KOSMISCH", "كوني");
            Add(d, "pc.layer_ground",
                "GROUND", "SOLO", "SOLO", "地面", "SOL", "BODEN", "أرضي");
            Add(d, "pc.now_prefix",
                "Now: ", "Atual: ", "Atual: ", "当前：", "Actuel : ", "Aktuell: ", "الحالي: ");
            Add(d, "pc.preset_air",
                "Air & Cosmic Superiority", "Superioridade Aérea e Cósmica", "Superioridade Aérea e Cósmica", "制空与宇宙优势", "Supériorité aérienne et cosmique", "Luft- & Kosmosüberlegenheit", "التفوق الجوي والكوني");
            Add(d, "pc.preset_balanced",
                "Balanced", "Equilibrado", "Equilibrado", "均衡编成", "Équilibré", "Ausgewogen", "متوازن");
            Add(d, "pc.preset_changed",
                "Wave preset switched to: {0}.", "Predefinição de onda alterado para: {0}.", "Predefinição de vaga alterada para: {0}.", "波次预设已切换为：{0}。", "Préréglage de vague changé pour : {0}.", "Wellenvorlage geändert zu: {0}.", "تم تغيير تشكيلة الموجة إلى: {0}.");
            Add(d, "pc.preset_hero",
                "Hero Escort", "Escolta de Heróis", "Escolta de Heróis", "英雄护卫", "Escorte de héros", "Heldeneskorte", "مرافقة الأبطال");
            Add(d, "pc.preset_rush",
                "Fast Rush", "Ataque Rápido", "Ataque Rápido", "速攻突袭", "Assaut rapide", "Schneller Ansturm", "اندفاع سريع");
            Add(d, "pc.preset_siege",
                "Heavy Siege", "Cerco Pesado", "Cerco Pesado", "重装攻城", "Siège lourd", "Schwere Belagerung", "حصار ثقيل");
            Add(d, "pc.queue_cancelled",
                "Cancelled: {0} (100% refund).", "Cancelado: {0} (reembolso 100%).", "Cancelado: {0} (reembolso 100%).", "已取消：{0}（全额返还）。", "Annulé : {0} (remboursement 100 %).", "Abgebrochen: {0} (100 % Erstattung).", "تم الإلغاء: {0} (استرداد 100%).");
            Add(d, "pc.queued_fmt",
                "{0}x {1} queued in global production!", "{0}x {1} adicionado à fila global de produção!", "{0}x {1} adicionado à fila global de produção!", "{0}x {1} 已加入全局生产队列！", "{0}x {1} ajouté à la file globale de production !", "{0}x {1} zur globalen Produktion hinzugefügt!", "تمت إضافة {0}x {1} إلى قائمة الإنتاج العامة!");
            Add(d, "pc.requires_fmt",
                "Requires: {0}", "Requer: {0}", "Requer: {0}", "需要：{0}", "Requiert : {0}", "Benötigt: {0}", "يتطلب: {0}");
            Add(d, "pc.search_label",
                "SEARCH:", "BUSCAR:", "PESQUISAR:", "搜索：", "RECHERCHE :", "SUCHE:", "بحث:");
            Add(d, "pc.stat_anti_cosmic",
                " | Anti-Cosmic", " | Anti-Cósmico", " | Anti-Cósmico", " | 对宇宙", " | Anti-cosmique", " | Anti-Kosmos", " | مضاد للكوني");
            Add(d, "pc.stat_citadel",
                "HP x{0:0.00} | +{1:0} Armor | +{2} Sup.", "Vida x{0:0.00} | +{1:0} Armadura | +{2} Supr.", "Vida x{0:0.00} | +{1:0} Armadura | +{2} Supr.", "生命 x{0:0.00} | +{1:0} 护甲 | +{2} 补给", "PV x{0:0.00} | +{1:0} armure | +{2} ravit.", "LP x{0:0.00} | +{1:0} Rüstung | +{2} Vers.", "الصحة x{0:0.00} | +{1:0} درع | +{2} إمداد");
            Add(d, "pc.stat_default",
                "Troops +{0:0}% HP/DMG | Tier {1}", "Tropas +{0:0}% Vida/Dano | Nível {1}", "Tropas +{0:0}% Vida/Dano | Nível {1}", "部队 +{0:0}% 生命/伤害 | {1} 阶", "Troupes +{0:0}% PV/Dég. | Palier {1}", "Truppen +{0:0}% LP/Schaden | Rang {1}", "القوات +{0:0}% صحة/ضرر | رتبة {1}");
            Add(d, "pc.stat_refinery",
                "+{0} carry | Speed x{1:0.00}", "+{0} carga/viagem | Vel x{1:0.00}", "+{0} carga/viagem | Vel x{1:0.00}", "+{0} 运载量 | 速度 x{1:0.00}", "+{0} charge | Vit. x{1:0.00}", "+{0} Ladung | Tempo x{1:0.00}", "+{0} حمولة | السرعة x{1:0.00}");
            Add(d, "pc.stat_tower",
                "DMG x{0:0.00} | +{1:0.#}m rng | Splash {2:0.#}m{3}", "Dano x{0:0.00} | +{1:0.#}m alc | Área {2:0.#}m{3}", "Dano x{0:0.00} | +{1:0.#}m alc | Área {2:0.#}m{3}", "伤害 x{0:0.00} | +{1:0.#}m 射程 | 溅射 {2:0.#}m{3}", "Dég. x{0:0.00} | +{1:0.#}m portée | Zone {2:0.#}m{3}", "Schaden x{0:0.00} | +{1:0.#}m Rw. | Fläche {2:0.#}m{3}", "ضرر x{0:0.00} | +{1:0.#}م مدى | نطاق {2:0.#}م{3}");
            Add(d, "pc.tab_archon",
                "ARCHON INTEL", "ARCONDE", "ARCONDE", "执政官情报", "ARCHONTE", "ARCHON", "استخبارات الأركون");
            Add(d, "pc.tab_bestiary",
                "BESTIARY ({0})", "BESTIÁRIO ({0})", "BESTIÁRIO ({0})", "图鉴 ({0})", "BESTIAIRE ({0})", "BESTIARIUM ({0})", "سجل الوحوش ({0})");
            Add(d, "pc.tab_classes",
                "CLASSES ({0})", "CLASSES ({0})", "CLASSES ({0})", "职业 ({0})", "CLASSES ({0})", "KLASSEN ({0})", "الفئات ({0})");
            Add(d, "pc.tab_mon_ships",
                "MON./SHIPS ({0})", "MON./NAVES ({0})", "MON./NAVES ({0})", "怪物/星舰 ({0})", "MON./VAIS. ({0})", "MON./SCHIFFE ({0})", "وحوش/سفن ({0})");
            Add(d, "pc.tab_tech_bases",
                "TECH & BASES", "TECN. & BASES", "TECN. & BASES", "科技与基地", "TECH ET BASES", "TECH & BASEN", "التقنية والقواعد");
            Add(d, "pc.tab_upgrades",
                "UPGRADES (1-5)", "MELHORIAS (Nv.1-5)", "MELHORIAS (Nv.1-5)", "升级 (1-5)", "AMÉLIOR. (1-5)", "AUSBAU (1-5)", "الترقيات (1-5)");
            Add(d, "pc.tag_armored",
                "ARMOR.", "BLIND.", "BLIND.", "装甲", "BLINDÉ", "GEPANZ.", "مدرع");
            Add(d, "pc.tag_biological",
                "BIO.", "BIO.", "BIO.", "生物", "BIO.", "BIO.", "حيوي");
            Add(d, "pc.tag_cloaked",
                "CLOAKED", "FURTIVO", "FURTIVO", "隐身", "CAMOUFLÉ", "GETARNT", "متخفي");
            Add(d, "pc.tag_detector",
                "DETECTOR", "DETECTOR", "DETETOR", "探测", "DÉTECTEUR", "DETEKTOR", "كاشف");
            Add(d, "pc.tag_heroic",
                "HEROIC", "HERÓICO", "HEROICO", "英雄", "HÉROÏQUE", "HELDENH.", "بطولي");
            Add(d, "pc.tag_hover",
                "HOVER", "FLUTUA", "FLUTUA", "悬浮", "FLOTTANT", "SCHWEBT", "طافي");
            Add(d, "pc.tag_light",
                "LIGHT", "LEVE", "LEVE", "轻甲", "LÉGER", "LEICHT", "خفيف");
            Add(d, "pc.tag_magic_immune",
                "MAGIC IMM.", "IMUNE MAG.", "IMUNE MAG.", "魔免", "IMM. MAG.", "MAGIEIMM.", "حصانة سحر");
            Add(d, "pc.tag_massive",
                "MASSIVE", "MASSIVO", "MASSIVO", "巨型", "MASSIF", "MASSIV", "ضخم");
            Add(d, "pc.tag_mechanical",
                "MECH.", "MEC.", "MEC.", "机械", "MÉCA.", "MECH.", "ميكانيكي");
            Add(d, "pc.tag_psionic",
                "PSIONIC", "PSIÔNICO", "PSIÓNICO", "灵能", "PSIONIQUE", "PSIONISCH", "ذهني");
            Add(d, "pc.tag_structure",
                "STRUCT.", "ESTRUT.", "ESTRUT.", "建筑", "STRUCT.", "GEBÄUDE", "مبنى");
            Add(d, "pc.tag_suicide",
                "SUICIDE", "SUICIDA", "SUICIDA", "自爆", "SUICIDE", "SELBSTM.", "انتحاري");
            Add(d, "pc.tag_summoned",
                "SUMMON.", "INVOC.", "INVOC.", "召唤", "INVOQ.", "BESCHW.", "مستدعى");
            Add(d, "pc.tag_transport",
                "TRANSP.", "TRANSP.", "TRANSP.", "运输", "TRANSP.", "TRANSP.", "نقل");
            Add(d, "pc.tech_empty_tier",
                "No nodes in this Tier", "Sem nós neste Nível", "Sem nós neste Nível", "此阶暂无节点", "Aucun nœud à ce palier", "Keine Knoten auf diesem Rang", "لا توجد عقد في هذه الرتبة");
            Add(d, "pc.title_planet",
                "CONQUEST OF {0}", "CONQUISTA DE {0}", "CONQUISTA DE {0}", "征服 {0}", "CONQUÊTE DE {0}", "EROBERUNG VON {0}", "فتح {0}");
            Add(d, "pc.troop_meta",
                "HP {0:0} | DMG {1} | Rng {2:0.#}m | {3}", "Vida {0:0} | Dano {1} | Alc {2:0.#}m | {3}", "Vida {0:0} | Dano {1} | Alc {2:0.#}m | {3}", "生命 {0:0} | 伤害 {1} | 射程 {2:0.#}m | {3}", "PV {0:0} | Dég. {1} | Portée {2:0.#}m | {3}", "LP {0:0} | Sch. {1} | Rw. {2:0.#}m | {3}", "صحة {0:0} | ضرر {1} | مدى {2:0.#}م | {3}");
            Add(d, "pc.upgrade_btn_fmt",
                "UPGRADE Lv.{0} to Lv.{1}", "EVOLUIR Nv.{0} -> Nv.{1}", "MELHORAR Nv.{0} -> Nv.{1}", "升级 {0} 级 -> {1} 级", "AMÉLIORER Niv.{0} -> Niv.{1}", "AUSBAU St.{0} -> St.{1}", "ترقية مستوى {0} -> {1}");
            Add(d, "pc.upgraded_ok_fmt",
                "{0} upgraded to Level {1}!", "{0} evoluído para Nível {1}!", "{0} melhorado para Nível {1}!", "{0} 已升至 {1} 级！", "{0} amélioré au niveau {1} !", "{0} auf Stufe {1} ausgebaut!", "تمت ترقية {0} إلى المستوى {1}!");
            Add(d, "pc.upkeep_high",
                "HIGH", "ALTO", "ALTO", "高", "ÉLEVÉ", "HOCH", "مرتفع");
            Add(d, "pc.upkeep_low",
                "LOW", "BAIXO", "BAIXO", "低", "BAS", "NIEDRIG", "منخفض");
            Add(d, "pc.upkeep_none",
                "NONE", "LIVRE", "LIVRE", "无", "AUCUN", "KEINER", "بلا");
            Add(d, "pc.upkeep_pill_fmt",
                "Upkeep: {0}% ({1})", "Manut.: {0}% ({1})", "Manut.: {0}% ({1})", "维护：{0}% ({1})", "Entretien : {0} % ({1})", "Unterhalt: {0} % ({1})", "الصيانة: {0}% ({1})");
            Add(d, "pc.wave_added",
                "{0} added to auto waves across 3 lanes!", "{0} ativado nas ondas automáticas das 3 rotas!", "{0} ativado nas vagas automáticas das 3 rotas!", "{0} 已加入三路自动波次！", "{0} ajouté aux vagues auto sur 3 voies !", "{0} zu Auto-Wellen auf 3 Linien hinzugefügt!", "تمت إضافة {0} إلى الموجات التلقائية على 3 مسارات!");
            Add(d, "pc.wave_countdown",
                "Wave #{0} in {1}s", "Onda #{0} em {1}s", "Vaga #{0} em {1}s", "第 {0} 波：{1}秒后", "Vague #{0} dans {1}s", "Welle #{0} in {1}s", "الموجة #{0} خلال {1}ث");
            Add(d, "pc.wave_removed",
                "{0} removed from auto wave roster.", "{0} removido da escalação automática de ondas.", "{0} removido da escalação automática de vagas.", "{0} 已移出自动波次列表。", "{0} retiré des vagues automatiques.", "{0} aus der Auto-Wellenliste entfernt.", "تمت إزالة {0} من تشكيلة الموجات التلقائية.");

            // =========================================================================
            // SECRET PLANETS (secret.*) (76)
            // =========================================================================
            Add(d, "secret.altar_label",
                "Altar", "Altar", "Altar", "祭坛", "Autel", "Altar", "المذبح");
            Add(d, "secret.btn_aegis",
                "[Q] Aegis", "[Q] Égide", "[Q] Égide", "[Q] 圣盾", "[Q] Égide", "[Q] Ägis", "[Q] درع");
            Add(d, "secret.btn_aegis_name",
                "Aegis", "Égide", "Égide", "圣盾", "Égide", "Ägis", "درع");
            Add(d, "secret.btn_burst",
                "[E] Burst", "[E] Pulso", "[E] Pulso", "[E] 脉冲", "[E] Onde", "[E] Impuls", "[E] نبضة");
            Add(d, "secret.btn_burst_name",
                "Burst", "Pulso", "Pulso", "脉冲", "Onde", "Impuls", "نبضة");
            Add(d, "secret.btn_strike",
                "[SPC] Strike", "[ESP] Golpe", "[ESP] Golpe", "[空格] 斩击", "[ESP] Frappe", "[LEER] Schlag", "[مسافة] ضربة");
            Add(d, "secret.btn_strike_name",
                "Strike", "Golpe", "Golpe", "斩击", "Frappe", "Schlag", "ضربة");
            Add(d, "secret.cast_alert_fmt",
                "CAST: {0} ({1}s) - [Q]/[E]", "ATAQUE: {0} ({1}s) - [Q]/[E]", "ATAQUE: {0} ({1}s) - [Q]/[E]", "施法：{0}（{1}秒）- [Q]/[E]", "LANCEMENT : {0} ({1}s) - [Q]/[E]", "ANGRIFF: {0} ({1}s) - [Q]/[E]", "إلقاء: {0} ({1}ث) - [Q]/[E]");
            Add(d, "secret.class_already_unlocked",
                "Secret class Aether Archon is already unlocked for your hero.", "A classe secreta Arconte do Éter já está desbloqueada para seu herói.", "A classe secreta Arconte do Éter já está desbloqueada para o seu herói.", "秘密职业“以太执政官”已为你的英雄解锁。", "La classe secrète Archonte de l'Éther est déjà débloquée pour votre héros.", "Die Geheimklasse Äther-Archon ist bereits für Ihren Helden freigeschaltet.", "الفئة السرية أركون الأثير مفتوحة بالفعل لبطلك.");
            Add(d, "secret.class_unlocked_now",
                "Secret class Aether Archon unlocked! Open Professions to equip it.", "Classe secreta Arconte do Éter desbloqueada! Abra Profissões para equipá-la.", "Classe secreta Arconte do Éter desbloqueada! Abra Profissões para a equipar.", "已解锁秘密职业“以太执政官”！打开职业面板即可装备。", "Classe secrète Archonte de l'Éther débloquée ! Ouvrez Métiers pour l'équiper.", "Geheimklasse Äther-Archon freigeschaltet! Öffnen Sie Berufe zum Ausrüsten.", "تم فتح الفئة السرية أركون الأثير! افتح المهن لتجهيزها.");
            Add(d, "secret.gate_conquered_fmt",
                "{0} [{1}] - {2}: {3}", "{0} [{1}] - {2}: {3}", "{0} [{1}] - {2}: {3}", "{0} [{1}] - {2}：{3}", "{0} [{1}] - {2} : {3}", "{0} [{1}] - {2}: {3}", "{0} [{1}] - {2}: {3}");
            Add(d, "secret.gate_fmt",
                "{0} - {1}", "{0} - {1}", "{0} - {1}", "{0} - {1}", "{0} - {1}", "{0} - {1}", "{0} - {1}");
            Add(d, "secret.guardian_blocks_altar_fmt",
                "{0} blocks the altar. Defeat the Guardian first.", "{0} bloqueia o altar. Derrote o Guardião primeiro.", "{0} bloqueia o altar. Derrote o Guardião primeiro.", "{0} 挡住了祭坛。请先击败守护者。", "{0} bloque l'autel. Vainquez d'abord le gardien.", "{0} blockiert den Altar. Besiegen Sie zuerst den Wächter.", "{0} يسد المذبح. اهزم الحارس أولًا.");
            Add(d, "secret.move_closer_altar_fmt",
                "Move closer to {0} to attune the altar.", "Aproxime-se de {0} para sintonizar o altar.", "Aproxime-se de {0} para sintonizar o altar.", "请靠近 {0} 以共鸣祭坛。", "Approchez-vous de {0} pour accorder l'autel.", "Nähern Sie sich {0}, um den Altar einzustimmen.", "اقترب من {0} لمواءمة المذبح.");
            Add(d, "secret.move_closer_burst_fmt",
                "Move closer to {0} for Resonance Burst (<= {1}m).", "Aproxime-se de {0} para usar Pulso (<= {1}m).", "Aproxime-se de {0} para usar Pulso (<= {1}m).", "请靠近 {0} 释放共鸣脉冲（<= {1}m）。", "Approchez-vous de {0} pour Onde de résonance (<= {1}m).", "Nähern Sie sich {0} für Resonanzimpuls (<= {1}m).", "اقترب من {0} لإطلاق نبضة الرنين (<= {1}م).");
            Add(d, "secret.move_closer_strike_fmt",
                "Move closer to {0} to strike (<= {1}m).", "Aproxime-se de {0} para golpear (<= {1}m).", "Aproxime-se de {0} para golpear (<= {1}m).", "请靠近 {0} 进行斩击（<= {1}m）。", "Approchez-vous de {0} pour frapper (<= {1}m).", "Nähern Sie sich {0} für einen Schlag (<= {1}m).", "اقترب من {0} للضرب (<= {1}م).");
            Add(d, "secret.no_rts_theater",
                "This secret sanctuary is not a planetary RTS conquest theater.", "Este santuário secreto não possui teatro de Conquista RTS.", "Este santuário secreto não possui teatro de Conquista RTS.", "此秘密圣殿不包含行星 RTS 征服战区。", "Ce sanctuaire secret ne dispose pas d'un théâtre de conquête RTS.", "Dieses geheime Heiligtum besitzt keinen RTS-Eroberungsschauplatz.", "هذا الملاذ السري لا يضم مسرح فتح استراتيجي.");
            Add(d, "secret.open_professions",
                "Open Professions", "Abrir Profissões", "Abrir Profissões", "打开职业", "Ouvrir les métiers", "Berufe öffnen", "فتح المهن");
            Add(d, "secret.pacified_altar_ready",
                "PACIFIED - ALTAR READY [F]", "PACIFICADO - ALTAR PRONTO [F]", "PACIFICADO - ALTAR PRONTO [F]", "已平定——祭坛就绪 [F]", "PACIFIÉ - AUTEL PRÊT [F]", "BEFRIEDET - ALTAR BEREIT [F]", "تمت التهدئة - المذبح جاهز [F]");
            Add(d, "secret.planet.aether.altar_desc",
                "Attune the Altar after defeating the Aether Guardian Sentinel to awaken the secret Aether Archon class (arconte_eter).", "Sintonize o Altar após derrotar o Sentinela Guardião do Éter para despertar a classe secreta Arconte do Éter (arconte_eter).", "Sintonize o Altar após derrotar o Sentinela Guardião do Éter para despertar a classe secreta Arconte do Éter (arconte_eter).", "击败以太守卫哨兵后共鸣祭坛，觉醒秘密职业以太执政官（arconte_eter）。", "Accordez l'autel après avoir vaincu la Sentinelle gardienne de l'Éther pour éveiller la classe secrète Archonte de l'Éther (arconte_eter).", "Stimmen Sie den Altar nach dem Sieg über den Äther-Wächtersentinel ein, um die Geheimklasse Äther-Archon (arconte_eter) zu erwecken.", "واوِم المذبح بعد هزيمة حارس الأثير لإيقاظ الفئة السرية أركون الأثير (arconte_eter).");
            Add(d, "secret.planet.aether.altar_title",
                "Aether Archon Altar", "Altar do Arconte do Éter", "Altar do Arconte do Éter", "以太执政官祭坛", "Autel de l'Archonte de l'Éther", "Altar des Äther-Archons", "مذبح أركون الأثير");
            Add(d, "secret.planet.aether.guardian",
                "Aether Guardian Sentinel", "Sentinela Guardião do Éter", "Sentinela Guardião do Éter", "以太守卫哨兵", "Sentinelle gardienne de l'Éther", "Äther-Wächtersentinel", "حارس الأثير");
            Add(d, "secret.planet.aether.name",
                "Aether Sanctuary", "Santuário do Éter", "Santuário do Éter", "以太圣殿", "Sanctuaire de l'Éther", "Ätherheiligtum", "ملاذ الأثير");
            Add(d, "secret.planet.aether.reward_title",
                "Secret Class: Aether Archon (arconte_eter)", "Classe Secreta: Arconte do Éter (arconte_eter)", "Classe Secreta: Arconte do Éter (arconte_eter)", "秘密职业：以太执政官（arconte_eter）", "Classe secrète : Archonte de l'Éther (arconte_eter)", "Geheimklasse: Äther-Archon (arconte_eter)", "فئة سرية: أركون الأثير (arconte_eter)");
            Add(d, "secret.planet.aether.subtitle",
                "Secret Planet · Order of the Aether Archon", "Planeta Secreto · Ordem do Arconte do Éter", "Planeta Secreto · Ordem do Arconte do Éter", "秘密星球 · 以太执政官教团", "Planète secrète · Ordre de l'Archonte de l'Éther", "Geheimplanet · Orden des Äther-Archons", "كوكب سري · نظام أركون الأثير");
            Add(d, "secret.planet.draconic.altar_desc",
                "The Star Nest of Draconis Nebula holds the essence of cosmic dragons. Defeat the Wyvern Guardian to claim its relic.", "O Ninho das Estrelas da Nébula Draconis guarda a essência dos dragões cósmicos. Derrote o Wyvern Guardião para reclamar sua relíquia.", "O Ninho das Estrelas da Nébula Draconis guarda a essência dos dragões cósmicos. Derrote o Wyvern Guardião para reclamar a sua relíquia.", "天龙星云的星巢蕴藏着宇宙巨龙之魂。击败飞龙守卫即可夺取圣物。", "Le Nid stellaire de Draconis renferme l'essence des dragons cosmiques. Vainquez la vouivre gardienne pour saisir sa relique.", "Das Sternennest von Draconis birgt die Essenz kosmischer Drachen. Besiegen Sie den Wyvernwächter für das Relikt.", "يحتفظ عش النجوم في سديم دراكوينس بجوهر التنانين الكونية. اهزم التنين الحارس للاستيلاء على الأثر.");
            Add(d, "secret.planet.draconic.altar_title",
                "Draconis Altar", "Altar Draconis", "Altar Draconis", "天龙祭坛", "Autel Draconis", "Draconis-Altar", "مذبح دراكوينس");
            Add(d, "secret.planet.draconic.guardian",
                "Draconis Wyvern Guardian", "Wyvern Guardião de Draconis", "Wyvern Guardião de Draconis", "天龙飞龙守卫", "Vouivre gardienne de Draconis", "Draconis-Wyvernwächter", "تنين دراكوينس الحارس");
            Add(d, "secret.planet.draconic.name",
                "Draconis Nebula", "Nébula Draconis", "Nébula Draconis", "天龙星云", "Nébuleuse Draconis", "Draconis-Nebel", "سديم دراكوينس");
            Add(d, "secret.planet.draconic.reward_title",
                "Draconis Relic (+5200 Sovereigns · +300 Dust)", "Relíquia Draconis (+5200 Soberanos · +300 Poeira)", "Relíquia Draconis (+5200 Soberanos · +300 Poeira)", "天龙圣物（+5200 主权币 · +300 星尘）", "Relique Draconis (+5200 souverains · +300 poussière)", "Draconis-Relikt (+5200 Souveräne · +300 Staub)", "أثر دراكوينس (+5200 SOB · +300 غبار)");
            Add(d, "secret.planet.draconic.subtitle",
                "Draconic Citadel · Legendary Domain", "Cidadela Dracônica · Domínio Lendário", "Cidadela Dracónica · Domínio Lendário", "龙裔堡垒 · 传说领域", "Citadelle draconique · Domaine légendaire", "Drakonische Zitadelle · Legendäre Domäne", "قلعة التنين · نطاق أسطوري");
            Add(d, "secret.planet.forge.altar_desc",
                "The Crucible tempers star plasma and volcanic iron into dense alloys. Defeat the Automaton Guardian to claim its yield.", "O Cadinho funde plasma estelar e ferro vulcânico em ligas de alta densidade. Vença o Guardião Autômato para resgatar a carga.", "O Cadinho funde plasma estelar e ferro vulcânico em ligas de alta densidade. Vença o Guardião Autómato para resgatar a carga.", "坩埚将恒星等离子与火山铁淬炼为高密度合金。击败自动守卫即可收取产物。", "Le Creuset forge plasma stellaire et fer volcanique en alliages denses. Vainquez l'automate gardien pour récolter le butin.", "Der Tiegel schmiedet Sternenplasma und Vulkaneisen zu dichten Legierungen. Besiegen Sie den Automaten für die Ausbeute.", "تصهر البوتقة بلازما النجوم والحديد البركاني في سبائك كثيفة. اهزم الحارس الآلي للاستيلاء على الإنتاج.");
            Add(d, "secret.planet.forge.altar_title",
                "Aether Crucible", "Cadinho do Éter", "Cadinho do Éter", "以太坩埚", "Creuset de l'Éther", "Äthertiegel", "بوتقة الأثير");
            Add(d, "secret.planet.forge.guardian",
                "Forge Automaton Guardian", "Guardião Autômato da Forja", "Guardião Autómato da Forja", "熔炉自动守卫", "Gardien automate de la Forge", "Schmiede-Automatenwächter", "حارس المسبك الآلي");
            Add(d, "secret.planet.forge.name",
                "Aether Forge", "Forja de Éter", "Forja de Éter", "以太熔炉", "Forge de l'Éther", "Ätherschmiede", "مسبك الأثير");
            Add(d, "secret.planet.forge.reward_title",
                "Crucible Alloys (+420 Metals · +220 Dust)", "Ligas do Cadinho (+420 Metais · +220 Poeira)", "Ligas do Cadinho (+420 Metais · +220 Poeira)", "坩埚合金（+420 金属 · +220 星尘）", "Alliages du Creuset (+420 métaux · +220 poussière)", "Tiegellegierungen (+420 Metalle · +220 Staub)", "سبائك البوتقة (+420 فلزات · +220 غبار)");
            Add(d, "secret.planet.forge.subtitle",
                "Volcanic-Ethereal Terraces · Star Crucible", "Terraços Vulcânicos-Etéreos · Cadinho Estelar", "Terraços Vulcânicos-Etéreos · Cadinho Estelar", "火山以太梯台 · 星辰坩埚", "Terrasses volcaniques-éthérées · Creuset stellaire", "Vulkanisch-ätherische Terrassen · Sternentiegel", "مدرجات بركانية أثيرية · بوتقة النجوم");
            Add(d, "secret.planet.obsidian.altar_desc",
                "The caldera of the Obsidian Orb guards molten basalt cores. Defeat the Guardian to claim its volcanic alloys.", "A caldeira do Orbe de Obsidiana guarda núcleos de basalto incandescente. Derrote o Guardião para reclamar as ligas vulcânicas.", "A caldeira do Orbe de Obsidiana guarda núcleos de basalto incandescente. Derrote o Guardião para reclamar as ligas vulcânicas.", "黑曜石之球的火山口封存着熔融玄武岩核心。击败守卫即可夺取火山合金。", "La caldeira de l'Orbe d'Obsidienne abrite des noyaux de basalte en fusion. Vainquez le gardien pour obtenir ses alliages volcaniques.", "Die Caldera der Obsidiankugel hütet geschmolzene Basaltkerne. Besiegen Sie den Wächter für vulkanische Legierungen.", "تحرس فوهة جرم السبج نوى البازلت المنصهر. اهزم الحارس للحصول على السبائك البركانية.");
            Add(d, "secret.planet.obsidian.altar_title",
                "Obsidian Forge", "Forja de Obsidiana", "Forja de Obsidiana", "黑曜石熔炉", "Forge d'Obsidienne", "Obsidianschmiede", "مسبك السبج");
            Add(d, "secret.planet.obsidian.guardian",
                "Obsidian Guardian", "Guardião de Obsidiana", "Guardião de Obsidiana", "黑曜石守卫", "Gardien d'Obsidienne", "Obsidianwächter", "حارس السبج");
            Add(d, "secret.planet.obsidian.name",
                "Obsidian Orb", "Orbe de Obsidiana", "Orbe de Obsidiana", "黑曜石之球", "Orbe d'Obsidienne", "Obsidiankugel", "جرم السبج");
            Add(d, "secret.planet.obsidian.reward_title",
                "Obsidian Core (+320 Metals · +240 Minerals)", "Núcleo de Obsidiana (+320 Metais · +240 Minerais)", "Núcleo de Obsidiana (+320 Metais · +240 Minerais)", "黑曜石核心（+320 金属 · +240 矿物）", "Noyau d'Obsidienne (+320 métaux · +240 minéraux)", "Obsidiankern (+320 Metalle · +240 Mineralien)", "نواة السبج (+320 فلزات · +240 معادن)");
            Add(d, "secret.planet.obsidian.subtitle",
                "Volcanic Caldera · Basalt Forge", "Caldeira Vulcânica · Forja de Basalto", "Caldeira Vulcânica · Forja de Basalto", "火山破火山口 · 玄武熔炉", "Caldeira volcanique · Forge de basalte", "Vulkan-Caldera · Basaltschmiede", "فوهة بركانية · مسبك البازلت");
            Add(d, "secret.planet.throne.altar_desc",
                "The Throne of Stars radiates pure astral light above the constellations. Defeat the Celestial Sentinel to receive its blessing.", "O Trono das Estrelas irradia luz astral pura acima das constelações. Derrote o Sentinela Celestial para receber sua bênção.", "O Trono das Estrelas irradia luz astral pura acima das constelações. Derrote o Sentinela Celestial para receber a sua bênção.", "星辰王座在群星之上绽放纯粹星光。击败天界哨兵即可获赐祝福。", "Le Trône des Étoiles irradie une pure lumière astrale au-dessus des constellations. Vainquez la sentinelle céleste pour recevoir sa bénédiction.", "Der Sternenthron strahlt reines Astrallicht über den Sternbildern aus. Besiegen Sie den Himmlischen Wächter für seinen Segen.", "يشع عرش النجوم ضوءًا نجميًا نقيًا فوق الكوكبات. اهزم الحارس السماوي لتنال بركته.");
            Add(d, "secret.planet.throne.altar_title",
                "Stellar Throne", "Trono Estelar", "Trono Estelar", "星辰王座", "Trône stellaire", "Sternenthron", "العرش النجمي");
            Add(d, "secret.planet.throne.guardian",
                "Celestial Sentinel", "Sentinela Celestial", "Sentinela Celestial", "天界哨兵", "Sentinelle céleste", "Himmlischer Wächter", "الحارس السماوي");
            Add(d, "secret.planet.throne.name",
                "Throne of Stars", "Trono das Estrelas", "Trono das Estrelas", "星辰王座", "Trône des Étoiles", "Sternenthron", "عرش النجوم");
            Add(d, "secret.planet.throne.reward_title",
                "Stellar Blessing (+6800 Sovereigns · +420 Dust)", "Bênção Estelar (+6800 Soberanos · +420 Poeira)", "Bênção Estelar (+6800 Soberanos · +420 Poeira)", "星辰祝福（+6800 主权币 · +420 星尘）", "Bénédiction stellaire (+6800 souverains · +420 poussière)", "Sternensegen (+6800 Souveräne · +420 Staub)", "البركة النجمية (+6800 SOB · +420 غبار)");
            Add(d, "secret.planet.throne.subtitle",
                "Celestial Crystalline Citadel · Legendary World", "Cidadela Cristalina Celestial · Mundo Lendário", "Cidadela Cristalina Celestial · Mundo Lendário", "天界水晶堡垒 · 传说世界", "Citadelle cristalline céleste · Monde légendaire", "Himmlische Kristallzitadelle · Legendäre Welt", "قلعة الكريستال السماوية · عالم أسطوري");
            Add(d, "secret.planet_generic",
                "Secret Planet", "Planeta Secreto", "Planeta Secreto", "秘密星球", "Planète secrète", "Geheimplanet", "كوكب سري");
            Add(d, "secret.planet_generic_upper",
                "SECRET PLANET", "PLANETA SECRETO", "PLANETA SECRETO", "秘密星球", "PLANÈTE SECRÈTE", "GEHEIMPLANET", "كوكب سري");
            Add(d, "secret.professions",
                "Professions", "Profissões", "Profissões", "职业", "Métiers", "Berufe", "المهن");
            Add(d, "secret.resonance_fmt",
                "Resonance {0}/{1}", "Ressonância {0}/{1}", "Ressonância {0}/{1}", "共鸣值 {0}/{1}", "Résonance {0}/{1}", "Resonanz {0}/{1}", "الرنين {0}/{1}");
            Add(d, "secret.returned_from_conquest",
                "Returned from planetary conquest.", "Retornou da Conquista Planetária.", "Regressou da Conquista Planetária.", "已从行星征服战返回。", "Retour de la conquête planétaire.", "Aus der Planeteneroberung zurückgekehrt.", "تمت العودة من معركة فتح الكوكب.");
            Add(d, "secret.reward_unlocked_fmt",
                "Reward Claimed: {0}", "Recompensa Desbloqueada: {0}", "Recompensa Desbloqueada: {0}", "已领取奖励：{0}", "Récompense débloquée : {0}", "Belohnung freigeschaltet: {0}", "تم فتح المكافأة: {0}");
            Add(d, "secret.rts_label",
                "RTS Conquest", "Conquista RTS", "Conquista RTS", "RTS 征服", "Conquête RTS", "RTS-Eroberung", "فتح RTS");
            Add(d, "secret.skill.aether",
                "Shattered Aether Pulse", "Pulso de Éter Rupturado", "Pulso de Éter Rupturado", "碎裂以太脉冲", "Impulsion d'éther brisé", "Zerschmetterter Ätherpuls", "نبضة الأثير المحطم");
            Add(d, "secret.skill.default",
                "Resonance Pulse", "Pulso de Ressonância", "Pulso de Ressonância", "共鸣脉冲", "Impulsion de résonance", "Resonanzpuls", "نبضة الرنين");
            Add(d, "secret.skill.draconic",
                "Draconic Crystal Breath", "Sopro de Cristal Dracônico", "Sopro de Cristal Dracónico", "龙晶吐息", "Souffle de cristal draconique", "Drakonischer Kristallatem", "نَفَس الكريستال التنيني");
            Add(d, "secret.skill.forge",
                "Ether Forge Overload", "Sobrecarga da Forja Etérea", "Sobrecarga da Forja Etérea", "以太熔炉过载", "Surcharge de la forge éthérée", "Ätherschmiede-Überladung", "حمل مسبك الأثير الزائد");
            Add(d, "secret.skill.obsidian",
                "Magma Basalt Eruption", "Erupção de Basalto Magmático", "Erupção de Basalto Magmático", "岩浆玄武喷发", "Éruption de basalte magmatique", "Magmabasalt-Eruption", "ثوران بازلت الصهارة");
            Add(d, "secret.skill.throne",
                "Star Throne Judgment", "Julgamento do Trono Estelar", "Julgamento do Trono Estelar", "星辰王座裁决", "Jugement du trône stellaire", "Sternenthron-Urteil", "حُكم عرش النجوم");
            Add(d, "secret.skill_cooldown_fmt",
                "Skill: {0} ({1}s)", "Técnica: {0} ({1}s)", "Técnica: {0} ({1}s)", "技能：{0}（{1}秒）", "Technique : {0} ({1}s)", "Technik: {0} ({1}s)", "المهارة: {0} ({1}ث)");
            Add(d, "secret.status_aegis_heal_fmt",
                "Aegis active (-75% dmg) and +{0} Resonance restored.", "Égide ativa (-75% dano) e +{0} de Ressonância restaurada.", "Égide ativa (-75% dano) e +{0} de Ressonância restaurada.", "圣盾激活（-75% 伤害）并恢复 +{0} 共鸣。", "Égide active (-75 % dégâts) et +{0} résonance restaurée.", "Ägis aktiv (-75 % Schaden) und +{0} Resonanz wiederhergestellt.", "الدرع نشط (-75% ضرر) واستعادة +{0} رنين.");
            Add(d, "secret.status_aegis_shield",
                "Aegis active (-75% damage for 2.2s).", "Égide ativa (-75% dano por 2,2s).", "Égide ativa (-75% dano por 2,2s).", "圣盾激活（2.2秒内减伤75%）。", "Égide active (-75 % dégâts pendant 2,2 s).", "Ägis aktiv (-75 % Schaden für 2,2 s).", "الدرع نشط (-75% ضرر لمدة 2.2 ث).");
            Add(d, "secret.status_alert_fmt",
                "Guardian charging {0}! Press [Q] Aegis or [E] Burst to interrupt.", "Guardião carregando {0}! Use [Q] Égide ou [E] Pulso para interromper.", "Guardião a carregar {0}! Use [Q] Égide ou [E] Pulso para interromper.", "守护者正在蓄力 {0}！按 [Q] 圣盾或 [E] 脉冲打断。", "Gardien charge {0} ! Utilisez [Q] Égide ou [E] Onde pour interrompre.", "Wächter lädt {0}! Drücken Sie [Q] Ägis oder [E] Impuls zum Unterbrechen.", "الحارس يشحن {0}! استخدم [Q] درع أو [E] نبضة للمقاطعة.");
            Add(d, "secret.status_burst_hit_fmt",
                "Resonance Burst hit {0} for {1} damage.", "Pulso de Ressonância atingiu {0} por {1} de dano.", "Pulso de Ressonância atingiu {0} por {1} de dano.", "共鸣脉冲命中 {0}，造成 {1} 点伤害。", "Onde de résonance touche {0} pour {1} dégâts.", "Resonanzimpuls trifft {0} für {1} Schaden.", "أصابت نبضة الرنين {0} بضرر {1}.");
            Add(d, "secret.status_defeated_reset",
                "Resonance depleted! Guardian battle reset — regroup and strike again.", "Ressonância esgotada! Batalha reiniciada — reagrupe e tente novamente.", "Ressonância esgotada! Batalha reiniciada — reagrupe e tente novamente.", "共鸣耗尽！守护者战已重置——重整后再战。", "Résonance épuisée ! Combat réinitialisé — regroupez-vous et recommencez.", "Resonanz erschöpft! Kampf zurückgesetzt — sammeln Sie sich und greifen Sie erneut an.", "نفد الرنين! أُعيدت معركة الحارس — أعد التجمع وهاجم مجددًا.");
            Add(d, "secret.status_dodged_fmt",
                "Evaded {0}! Move outside the pulse ring.", "Esquivou de {0}! Fique fora do anel de pulso.", "Esquivou-se de {0}! Fique fora do anel de pulso.", "闪避了 {0}！保持在脉冲环外。", "{0} esquivé ! Restez hors de l'anneau d'impulsion.", "{0} ausgewichen! Bleiben Sie außerhalb des Impulsrings.", "تفاديت {0}! ابقَ خارج حلقة النبضة.");
            Add(d, "secret.status_guardian_defeated_fmt",
                "{0} defeated! Approach {1} and press [F].", "{0} derrotado! Aproxime-se de {1} e pressione [F].", "{0} derrotado! Aproxime-se de {1} e prima [F].", "{0} 已被击败！靠近 {1} 并按 [F]。", "{0} vaincu ! Approchez {1} et appuyez sur [F].", "{0} besiegt! Nähern Sie sich {1} und drücken Sie [F].", "تمت هزيمة {0}! اقترب من {1} واضغط [F].");
            Add(d, "secret.status_guarding_fmt",
                "{0} guards the sanctuary. Use [SPC] Strike, [E] Burst and [Q] Aegis.", "{0} protege o santuário. Use [ESP] Golpe, [E] Pulso e [Q] Égide.", "{0} protege o santuário. Use [ESP] Golpe, [E] Pulso e [Q] Égide.", "{0} 镇守着圣殿。使用 [空格] 斩击、[E] 脉冲与 [Q] 圣盾。", "{0} garde le sanctuaire. Utilisez [ESP] Frappe, [E] Onde et [Q] Égide.", "{0} bewacht das Heiligtum. Nutzen Sie [LEER] Schlag, [E] Impuls und [Q] Ägis.", "{0} يحرس الملاذ. استخدم [مسافة] ضربة و[E] نبضة و[Q] درع.");
            Add(d, "secret.status_hit_fmt",
                "Hit by {0}! -{1} Resonance.", "Atingido por {0}! -{1} de Ressonância.", "Atingido por {0}! -{1} de Ressonância.", "被 {0} 击中！-{1} 共鸣。", "Touché par {0} ! -{1} résonance.", "Von {0} getroffen! -{1} Resonanz.", "أُصبت بـ {0}! -{1} رنين.");
            Add(d, "secret.status_interrupted_fmt",
                "Interrupted {0}! Counter-hit for {1} damage!", "Interrompeu {0}! Contra-ataque de {1} de dano!", "Interrompeu {0}! Contra-ataque de {1} de dano!", "打断了 {0}！反击造成 {1} 点伤害！", "{0} interrompu ! Contre-attaque de {1} dégâts !", "{0} unterbrochen! Konter für {1} Schaden!", "تمت مقاطعة {0}! هجوم مضاد بضرر {1}!");
            Add(d, "secret.status_pacified_fmt",
                "{0} pacified. Attune the altar [F] to claim your reward.", "{0} pacificado. Sintonize o altar [F] para coletar a recompensa.", "{0} pacificado. Sintonize o altar [F] para recolher a recompensa.", "{0} 已平定。请共鸣祭坛 [F] 领取奖励。", "{0} pacifié. Accordez l'autel [F] pour récupérer votre récompense.", "{0} befriedet. Stimmen Sie den Altar [F] ein, um die Belohnung zu erhalten.", "تمت تهدئة {0}. واوِم المذبح [F] للحصول على المكافأة.");
            Add(d, "secret.status_recovery_invuln",
                "Aether recovery shield active briefly.", "Escudo de recuperação etérea ativo brevemente.", "Escudo de recuperação etérea ativo por instantes.", "以太恢复护盾短暂激活。", "Bouclier de récupération éthérée brièvement actif.", "Äther-Erholungsschild kurzzeitig aktiv.", "درع استعادة الأثير نشط لفترة وجيزة.");
            Add(d, "secret.status_strike_hit_fmt",
                "Strike hit {0} for {1} damage.", "Golpe atingiu {0} por {1} de dano.", "Golpe atingiu {0} por {1} de dano.", "斩击命中 {0}，造成 {1} 点伤害。", "Frappe touche {0} pour {1} dégâts.", "Schlag trifft {0} für {1} Schaden.", "أصابت الضربة {0} بضرر {1}.");

            // =========================================================================
            // BASE BUILD MODE, BUILDINGS, MODULES, ERRORS & 5-STEP TUTORIAL (base_build.*) (197)
            // =========================================================================
            Add(d, "base_build.bldg.anu_astral_shrine.name",
                "Astral Shrine", "Santuário Astral", "Santuário Astral", "星界神殿", "Sanctuaire astral", "Astralschrein", "المزار النجمي");
            Add(d, "base_build.bldg.anu_astral_shrine.role",
                "Boosts morale and vitality of living squad troops.", "Potencializa moral e vitalidade das tropas vivas do esquadrão.", "Potencia a moral e vitalidade das tropas vivas do esquadrão.", "提升小队生命部队的士气与生命力。", "Renforce moral et vitalité des troupes vivantes.", "Stärkt Moral und Vitalität lebender Truppen.", "يعزز معنويات وحيوية القوات الحية في الفريق.");
            Add(d, "base_build.bldg.anu_bridge.name",
                "ANU Modular Bridge", "Ponte Modular ANU", "Ponte Modular ANU", "ANU 模块化桥梁", "Pont modulaire ANU", "ANU-Modulbrücke", "جسر ANU المعياري");
            Add(d, "base_build.bldg.anu_bridge.role",
                "Structural walkway spanning plateaus, water and defenses.", "Passarela estrutural entre platôs, águas e defesas.", "Passarela estrutural entre planaltos, águas e defesas.", "跨越平台、水域与防线的结构桥道。", "Passerelle franchissant plateaux, eau et défenses.", "Brücke über Plateaus, Wasser und Verteidigung.", "ممر إنشائي يعبر الهضاب والمياه والدفاعات.");
            Add(d, "base_build.bldg.anu_defense_turret.name",
                "ANU Defense Turret", "Torreta de Defesa ANU", "Torreta de Defesa ANU", "ANU 防御炮塔", "Tourelle de défense ANU", "ANU-Verteidigungsgeschütz", "برج دفاع ANU الآلي");
            Add(d, "base_build.bldg.anu_defense_turret.role",
                "Automated colony ground and air defense.", "Defesa automática antiaérea e terrestre da colônia.", "Defesa automática antiaérea e terrestre da colónia.", "自动化殖民地对地对空防御。", "Défense automatique sol et air de la colonie.", "Automatische Boden- und Luftverteidigung.", "دفاع آلي أرضي وجوي للمستعمرة.");
            Add(d, "base_build.bldg.anu_gatehouse.name",
                "ANU Gatehouse", "Portão Fortificado ANU", "Portão Fortificado ANU", "ANU 强化城门", "Porte fortifiée ANU", "ANU-Torhaus", "بوابة ANU المحصنة");
            Add(d, "base_build.bldg.anu_gatehouse.role",
                "Armored gateway for base convoys and escorts.", "Entrada blindada para comboios e escolta da base.", "Entrada blindada para comboios e escolta da base.", "供基地车队与护卫通行的装甲大门。", "Portail blindé pour convois et escortes.", "Gepanzertes Tor für Konvois und Eskorten.", "مدخل مدرع للقوافل ومرافقات القاعدة.");
            Add(d, "base_build.bldg.anu_relay_beacon.name",
                "ANU Relay Beacon", "Sinalizador Relé ANU", "Sinalizador Relé ANU", "ANU 中继信标", "Balise relais ANU", "ANU-Relaisboje", "منارة ترحيل ANU");
            Add(d, "base_build.bldg.anu_relay_beacon.role",
                "Expands base sight radius and colony logistics.", "Amplia a visão da base e acelera a logística colonial.", "Amplia a visão da base e acelera a logística colonial.", "扩大基地视野范围并提升后勤效率。", "Étend la vision et la logistique coloniale.", "Erweitert Sichtradius und Kolonielogistik.", "توسّع مجال الرؤية وتُسرّع لوجستيات المستعمرة.");
            Add(d, "base_build.bldg.anu_spire_tower.name",
                "Orbital Spire Tower", "Torre Espiral Orbital", "Torre Espiral Orbital", "轨道尖塔", "Tour flèche orbitale", "Orbital-Spitzturm", "البرج الحلزوني المداري");
            Add(d, "base_build.bldg.anu_spire_tower.role",
                "Long-range spire fortified against cosmic threats.", "Torre de longo alcance preparada contra ameaças cósmicas.", "Torre de longo alcance preparada contra ameaças cósmicas.", "抵御宇宙级威胁的远程强化尖塔。", "Flèche longue portée contre les menaces cosmiques.", "Langstreckenturm gegen kosmische Bedrohungen.", "برج بعيد المدى محصن ضد التهديدات الكونية.");
            Add(d, "base_build.bldg.anu_wall_straight.name",
                "ANU Wall Segment", "Muralha ANU", "Muralha ANU", "ANU 城墙段", "Segment de mur ANU", "ANU-Mauerstück", "جدار ANU المحصن");
            Add(d, "base_build.bldg.anu_wall_straight.role",
                "Fortified wall segment to seal perimeters.", "Segmento de muralha fortificada para fechar perímetros.", "Segmento de muralha fortificada para fechar perímetros.", "用于封闭周界的强化城墙。", "Mur fortifié pour fermer le périmètre.", "Befestigtes Mauerstück zur Absicherung.", "جزء جدار محصن لإغلاق المحيط.");
            Add(d, "base_build.bldg.barn_building.name",
                "Biodome Barn", "Biodomo Celeiro", "Biodomo Celeiro", "生态穹顶畜棚", "Biodôme grange", "Biodom-Scheune", "حظيرة القبة الحيوية");
            Add(d, "base_build.bldg.barn_building.role",
                "Houses farm animals and supplies for living troops.", "Abriga os animais da fazenda e recursos para tropas vivas.", "Abriga os animais da quinta e recursos para tropas vivas.", "容纳农场动物并为生命部队提供物资。", "Abrite les animaux et provisions pour troupes vivantes.", "Beherbergt Farmtiere und Vorräte für Truppen.", "تؤوي حيوانات المزرعة ومؤن القوات الحية.");
            Add(d, "base_build.bldg.barracks_factory.name",
                "Barracks", "Quartel", "Quartel", "兵营", "Caserne", "Kaserne", "الثكنة");
            Add(d, "base_build.bldg.barracks_factory.role",
                "Trains troops and defends the colony.", "Treina tropas e defende a colônia.", "Treina tropas e defende a colónia.", "训练部队并保卫殖民地。", "Forme des troupes et défend la colonie.", "Bildet Truppen aus und verteidigt die Kolonie.", "تدرب القوات وتدافع عن المستعمرة.");
            Add(d, "base_build.bldg.base_hub.name",
                "Headquarters", "Quartel General", "Quartel-General", "指挥总部", "Quartier général", "Hauptquartier", "المقر الرئيسي");
            Add(d, "base_build.bldg.base_hub.role",
                "Landed Mothership: colony command center.", "Nave-Mãe pousada: centro de comando da colônia.", "Nave-Mãe aterrada: centro de comando da colónia.", "已降落母舰：殖民地指挥中心。", "Vaisseau-mère posé : centre de commandement.", "Gelandetes Mutterschiff: Kommandozentrale.", "السفينة الأم الهابطة: مركز قيادة المستعمرة.");
            Add(d, "base_build.bldg.embassy_comms.name",
                "Comms Embassy", "Embaixada de Comunicações", "Embaixada de Comunicações", "通讯大使馆", "Ambassade de comms", "Kommunikationsbotschaft", "سفارة الاتصالات");
            Add(d, "base_build.bldg.embassy_comms.role",
                "Contracts, trade and galactic diplomacy.", "Contratos, comércio e diplomacia galáctica.", "Contratos, comércio e diplomacia galáctica.", "负责合约、贸易与星际外交。", "Contrats, commerce et diplomatie galactique.", "Verträge, Handel und galaktische Diplomatie.", "العقود والتجارة والدبلوماسية المجرية.");
            Add(d, "base_build.bldg.hangar_building.name",
                "Orbital Hangar", "Hangar Orbital", "Hangar Orbital", "轨道机库", "Hangar orbital", "Orbitalhangar", "الحظيرة المدارية");
            Add(d, "base_build.bldg.hangar_building.role",
                "Stores and launches the fleet ships.", "Guarda e lança as naves da frota.", "Guarda e lança as naves da frota.", "停放并发射舰队星舰。", "Abrite et lance les vaisseaux de la flotte.", "Lagert und startet Flottenschiffe.", "تحفظ وتطلق سفن الأسطول.");
            Add(d, "base_build.bldg.planetary_mine.name",
                "Planetary Mine", "Mina Planetária", "Mina Planetária", "行星矿场", "Mine planétaire", "Planetenmine", "المنجم الكوكبي");
            Add(d, "base_build.bldg.planetary_mine.role",
                "Robots and beings extract Metals and Minerals.", "Robôs e seres extraem Metais e Minerais.", "Robôs e seres extraem Metais e Minerais.", "机器人与生物开采金属与矿物。", "Robots et êtres extraient métaux et minéraux.", "Roboter und Wesen fördern Metalle & Mineralien.", "تستخرج الروبوتات والكائنات الفلزات والمعادن.");
            Add(d, "base_build.bldg.starship_pad.name",
                "Starship Pad", "Plataforma Estelar", "Plataforma Estelar", "星舰停机坪", "Piste stellaire", "Raumschiffplattform", "منصة السفن النجمية");
            Add(d, "base_build.bldg.starship_pad.role",
                "Landing and refuel pad for ships.", "Pista de pouso e reabastecimento das naves.", "Pista de aterragem e reabastecimento das naves.", "星舰降落与补给平台。", "Piste d'atterrissage et de ravitaillement.", "Lande- und Auftankplattform für Schiffe.", "منصة هبوط وتزويد السفن بالوقود.");
            Add(d, "base_build.bldg.unknown.name",
                "Unknown Structure", "Estrutura Desconhecida", "Estrutura Desconhecida", "未知建筑", "Bâtiment inconnu", "Unbekanntes Gebäude", "مبنى غير معروف");
            Add(d, "base_build.bldg.unknown.role",
                "Unregistered blueprint.", "Planta não registrada.", "Planta não registada.", "未登记蓝图。", "Plan non enregistré.", "Nicht registrierter Bauplan.", "مخطط غير مسجل.");
            Add(d, "base_build.btn.cancel",
                "CANCEL", "CANCELAR", "CANCELAR", "取消", "ANNULER", "ABBRECHEN", "إلغاء");
            Add(d, "base_build.btn.close",
                "CLOSE [ESC]", "FECHAR [ESC]", "FECHAR [ESC]", "关闭 [ESC]", "FERMER [ESC]", "SCHLIESSEN [ESC]", "إغلاق [ESC]");
            Add(d, "base_build.btn.demolish_confirm",
                "DEMOLISH [ENTER]", "DEMOLIR [ENTER]", "DEMOLIR [ENTER]", "拆除 [ENTER]", "DÉMOLIR [ENTRÉE]", "ABRISS [ENTER]", "هدم [ENTER]");
            Add(d, "base_build.btn.module_max",
                "MAX", "MÁXIMO", "MÁXIMO", "已满", "MAX", "MAX", "الأقصى");
            Add(d, "base_build.btn.next_instance",
                "INSTANCE #{0}/{1}", "INSTÂNCIA #{0}/{1}", "INSTÂNCIA #{0}/{1}", "实例 #{0}/{1}", "INSTANCE N°{0}/{1}", "INSTANZ #{0}/{1}", "نسخة #{0}/{1}");
            Add(d, "base_build.btn.rotate_default",
                "ROTATE 90° [{0}]", "GIRAR 90° [{0}]", "RODAR 90° [{0}]", "旋转 90° [{0}]", "PIVOTER 90° [{0}]", "DREHEN 90° [{0}]", "تدوير 90° [{0}]");
            Add(d, "base_build.btn.rotate_deg",
                "ROTATE ({0}°) [{1}]", "GIRAR ({0}°) [{1}]", "RODAR ({0}°) [{1}]", "旋转 ({0}°) [{1}]", "PIVOTER ({0}°) [{1}]", "DREHEN ({0}°) [{1}]", "تدوير ({0}°) [{1}]");
            Add(d, "base_build.btn.tutorial",
                "GUIDE", "AJUDA", "AJUDA", "引导", "AIDE", "HILFE", "دليل");
            Add(d, "base_build.btn.tutorial_tip",
                "Replay the 5-step Base Mode tutorial.", "Rever o tutorial de 5 passos do Modo Base.", "Rever o tutorial de 5 passos do Modo Base.", "重看基地模式 5 步教程。", "Revoir le tutoriel en 5 étapes du mode base.", "Das 5-Schritte-Basis-Tutorial wiederholen.", "إعادة عرض شرح وضع القاعدة من 5 خطوات.");
            Add(d, "base_build.btn.upgrade_module",
                "UPGRADE MODULE", "EVOLUIR MÓDULO", "MELHORAR MÓDULO", "升级模块", "AMÉLIORER MODULE", "MODUL AUSBAUEN", "ترقية الوحدة");
            Add(d, "base_build.cancel_btn",
                "Cancel", "Cancelar", "Cancelar", "取消", "Annuler", "Abbrechen", "إلغاء");
            Add(d, "base_build.card.avail",
                "AVAILABLE", "DISPONÍVEL", "DISPONÍVEL", "可建造", "DISPONIBLE", "VERFÜGBAR", "متاح");
            Add(d, "base_build.card.avail_multi",
                "AVAIL ({0}/{1})", "DISP. ({0}/{1})", "DISP. ({0}/{1})", "可用 ({0}/{1})", "DISP. ({0}/{1})", "VERF. ({0}/{1})", "متاح ({0}/{1})");
            Add(d, "base_build.card.built",
                "BUILT", "CONSTRUÍDO", "CONSTRUÍDO", "已建造", "CONSTRUIT", "GEBAUT", "مبني");
            Add(d, "base_build.card.click_move",
                "CLICK TO MOVE", "CLIQUE P/ MOVER", "CLIQUE P/ MOVER", "点击移动", "CLIC P/ DÉPL.", "KLICK UMSETZ.", "انقر للنقل");
            Add(d, "base_build.card.demolish",
                "DEMOLISH (50%)", "DEMOLIR (50%)", "DEMOLIR (50%)", "拆除 (50%)", "DÉMOLIR (50 %)", "ABREISSEN (50 %)", "هدم (50%)");
            Add(d, "base_build.card.demolish_multi",
                "DEMOLISH ({0}/{1})", "DEMOLIR ({0}/{1})", "DEMOLIR ({0}/{1})", "拆除 ({0}/{1})", "DÉMOLIR ({0}/{1})", "ABRISS ({0}/{1})", "هدم ({0}/{1})");
            Add(d, "base_build.card.lack",
                "LOW RESOURCES", "SEM RECURSOS", "SEM RECURSOS", "资源不足", "MANQUE RESS.", "WENIG RESS.", "موارد غير كافية");
            Add(d, "base_build.card.lack_multi",
                "LOW RES ({0}/{1})", "FALTA ({0}/{1})", "FALTA ({0}/{1})", "缺资源 ({0}/{1})", "MANQUE ({0}/{1})", "FEHLT ({0}/{1})", "نقص ({0}/{1})");
            Add(d, "base_build.card.max_multi",
                "MAX ({0}/{1})", "MÁX ({0}/{1})", "MÁX ({0}/{1})", "上限 ({0}/{1})", "MAX ({0}/{1})", "MAX ({0}/{1})", "الحد ({0}/{1})");
            Add(d, "base_build.card.move_hint",
                "Free relocation\n[{0}] rotate 90°", "Realocação grátis\n[{0}] girar 90°", "Realocação grátis\n[{0}] rodar 90°", "免费移动\n[{0}] 旋转 90°", "Déplacement gratuit\n[{0}] pivoter 90°", "Gratis umsetzen\n[{0}] 90° drehen", "نقل مجاني\n[{0}] تدوير 90°");
            Add(d, "base_build.card.move_multi",
                "MOVE ({0}/{1})", "MOVER ({0}/{1})", "MOVER ({0}/{1})", "移动 ({0}/{1})", "DÉPL. ({0}/{1})", "UMSETZ. ({0}/{1})", "نقل ({0}/{1})");
            Add(d, "base_build.card.moving",
                "MOVING", "REALOCANDO", "A MOVER", "移动中", "DÉPLACEMENT", "UMSETZEN", "قيد النقل");
            Add(d, "base_build.card.moving_idx",
                "MOVING #{0}/{1}", "MOV. #{0}/{1}", "MOV. #{0}/{1}", "移动 #{0}/{1}", "DÉPL. #{0}/{1}", "UMSETZ. #{0}/{1}", "نقل #{0}/{1}");
            Add(d, "base_build.card.not_built",
                "Not built", "Não construído", "Não construído", "未建造", "Non construit", "Nicht gebaut", "غير مبني");
            Add(d, "base_build.card.placing",
                "PLACING", "POSICIONANDO", "A POSICIONAR", "放置中", "PLACEMENT", "PLATZIEREN", "قيد الوضع");
            Add(d, "base_build.card.placing_multi",
                "PLACING ({0}/{1})", "POSIC. ({0}/{1})", "POSIC. ({0}/{1})", "放置 ({0}/{1})", "PLACE. ({0}/{1})", "PLATZ. ({0}/{1})", "وضع ({0}/{1})");
            Add(d, "base_build.card.unavailable",
                "UNAVAILABLE", "INDISPONÍVEL", "INDISPONÍVEL", "不可用", "INDISPONIBLE", "NICHT VERF.", "غير متاح");
            Add(d, "base_build.close_btn",
                "Close", "Fechar", "Fechar", "关闭", "Fermer", "Schließen", "إغلاق");
            Add(d, "base_build.confirm_btn",
                "Confirm", "Confirmar", "Confirmar", "确认", "Confirmer", "Bestätigen", "تأكيد");
            Add(d, "base_build.confirm_demolish_body_fmt",
                "Refunds 50%: +{0} SOB · +{1} Metals · +{2} Minerals.", "Reembolsa 50%: +{0} SOB · +{1} Metais · +{2} Minerais.", "Reembolsa 50%: +{0} SOB · +{1} Metais · +{2} Minerais.", "返还 50%：+{0} 主权币 · +{1} 金属 · +{2} 矿物。", "Rembourse 50 % : +{0} SOB · +{1} métaux · +{2} minéraux.", "Erstattet 50 %: +{0} SOB · +{1} Metalle · +{2} Mineralien.", "استرداد 50%: +{0} SOB · +{1} فلزات · +{2} معادن.");
            Add(d, "base_build.confirm_demolish_named_fmt",
                "DEMOLISH {0}?", "DEMOLIR {0}?", "DEMOLIR {0}?", "确定拆除 {0} 吗？", "DÉMOLIR {0} ?", "{0} ABREISSEN?", "هل تريد هدم {0}؟");
            Add(d, "base_build.confirm_demolish_title",
                "CONFIRM DEMOLITION", "CONFIRMAR DEMOLIÇÃO", "CONFIRMAR DEMOLIÇÃO", "确认拆除", "CONFIRMER LA DÉMOLITION", "ABRISS BESTÄTIGEN", "تأكيد الهدم");
            Add(d, "base_build.cost_label",
                "Cost", "Custo", "Custo", "造价", "Coût", "Kosten", "التكلفة");
            Add(d, "base_build.default_colony",
                "Colony", "Colônia", "Colónia", "殖民地", "Colonie", "Kolonie", "مستعمرة");
            Add(d, "base_build.demolish.body_fmt",
                "You will receive a 50% refund:\n+{0:N0} SOB | +{1}M | +{2}Min", "Você receberá reembolso de 50% dos recursos:\n+{0:N0} SOB | +{1}M | +{2}Min", "Receberá reembolso de 50% dos recursos:\n+{0:N0} SOB | +{1}M | +{2}Min", "您将获得 50% 资源返还：\n+{0:N0} 主权币 | +{1}金属 | +{2}矿物", "Vous recevrez un remboursement de 50 % :\n+{0:N0} SOB | +{1}M | +{2}Min", "Sie erhalten 50 % Erstattung:\n+{0:N0} SOB | +{1}M | +{2}Min", "ستحصل على استرداد 50%:\n+{0:N0} SOB | +{1}M | +{2}Min");
            Add(d, "base_build.demolish.meta_multi",
                "Instance #{0}/{1} at ({2}, {3})", "Instância #{0}/{1} em ({2}, {3})", "Instância #{0}/{1} em ({2}, {3})", "实例 #{0}/{1} 位于 ({2}, {3})", "Instance n°{0}/{1} en ({2}, {3})", "Instanz #{0}/{1} bei ({2}, {3})", "نسخة #{0}/{1} عند ({2}, {3})");
            Add(d, "base_build.demolish.meta_single",
                "Coordinates: ({0}, {1})", "Coordenadas: ({0}, {1})", "Coordenadas: ({0}, {1})", "坐标：({0}, {1})", "Coordonnées : ({0}, {1})", "Koordinaten: ({0}, {1})", "الإحداثيات: ({0}, {1})");
            Add(d, "base_build.demolish.title_default",
                "CONFIRM DEMOLITION", "CONFIRMAR DEMOLIÇÃO", "CONFIRMAR DEMOLIÇÃO", "确认拆除", "CONFIRMER LA DÉMOLITION", "ABRISS BESTÄTIGEN", "تأكيد الهدم");
            Add(d, "base_build.demolish.title_fmt",
                "DEMOLISH {0}?", "DEMOLIR {0}?", "DEMOLIR {0}?", "确定拆除 {0}？", "DÉMOLIR {0} ?", "{0} ABREISSEN?", "هل تريد هدم {0}؟");
            Add(d, "base_build.err.blocked_ground",
                "Blocked terrain (water, farm, crop, or resource node).", "Chão bloqueado (água, fazenda, plantação ou recurso).", "Terreno bloqueado (água, quinta, plantação ou recurso).", "地形受阻（水域、农田、作物或资源点）。", "Terrain bloqué (eau, ferme, culture ou ressource).", "Blockiertes Gelände (Wasser, Farm, Saat oder Ressource).", "أرض محظورة (ماء أو مزرعة أو محصول أو مورد).");
            Add(d, "base_build.err.cannot_afford",
                "Insufficient resources to build this structure.", "Recursos insuficientes para construir esta estrutura.", "Recursos insuficientes para construir esta estrutura.", "资源不足，无法建造此建筑。", "Ressources insuffisantes pour ce bâtiment.", "Nicht genug Ressourcen für dieses Gebäude.", "الموارد غير كافية لبناء هذا المبنى.");
            Add(d, "base_build.err.colony_not_founded",
                "Land the Mothership and found the colony first.", "Pouse a Nave-Mãe e funde a colônia primeiro.", "Aterre a Nave-Mãe e funde a colónia primeiro.", "请先降落母舰并建立殖民地。", "Posez le vaisseau-mère et fondez d'abord la colonie.", "Landen Sie zuerst das Mutterschiff und gründen Sie die Kolonie.", "أنزل السفينة الأم وأسس المستعمرة أولًا.");
            Add(d, "base_build.err.hq_missing",
                "Headquarters is required before building.", "É necessário ter o Quartel General para construir.", "É necessário ter o Quartel-General para construir.", "建造前必须先拥有指挥总部。", "Un quartier général est requis pour construire.", "Ein Hauptquartier wird zum Bauen benötigt.", "يلزم وجود المقر الرئيسي قبل البناء.");
            Add(d, "base_build.err.limit_reached",
                "Structure limit reached for this colony.", "Limite de estruturas atingido nesta colônia.", "Limite de estruturas atingido nesta colónia.", "此殖民地已达到该建筑数量上限。", "Limite de ce bâtiment atteinte dans cette colonie.", "Gebäudelimit in dieser Kolonie erreicht.", "تم بلوغ حد المبنى في هذه المستعمرة.");
            Add(d, "base_build.err.none",
                "Valid placement position.", "Posição livre para construir.", "Posição livre para construir.", "位置可用，可进行建造。", "Emplacement valide.", "Gültiger Bauplatz.", "موقع صالح للبناء.");
            Add(d, "base_build.err.not_revealed",
                "Unrevealed ground: build near HQ or another building.", "Terreno não revelado: construa perto do QG ou de outra estrutura.", "Terreno não revelado: construa perto do QG ou de outra estrutura.", "未探索区域：请在总部或其他建筑附近建造。", "Zone non révélée : construisez près du QG ou d'un autre bâtiment.", "Unaufgedeckter Boden: Nahe HQ oder anderem Gebäude bauen.", "أرض غير مكشوفة: ابنِ قرب المقر أو مبنى آخر.");
            Add(d, "base_build.err.out_of_zone",
                "Outside the buildable colony zone.", "Fora da área construível da colônia.", "Fora da área construível da colónia.", "超出殖民地可建造区域。", "Hors de la zone constructible de la colonie.", "Außerhalb der bebaubaren Koloniezone.", "خارج منطقة البناء الخاصة بالمستعمرة.");
            Add(d, "base_build.err.overlap",
                "Overlaps another structure.", "Sobrepõe outra construção.", "Sobrepõe outra estrutura.", "与另一座建筑重叠。", "Chevauche un autre bâtiment.", "Überschneidet ein anderes Gebäude.", "يتداخل مع مبنى آخر.");
            Add(d, "base_build.err.unknown",
                "Unknown structure.", "Estrutura desconhecida.", "Estrutura desconhecida.", "未知建筑。", "Bâtiment inconnu.", "Unbekanntes Gebäude.", "مبنى غير معروف.");
            Add(d, "base_build.fail.blocked_ground",
                "Blocked terrain (water, farm, crop, or resource node).", "Chão impróprio (água, fazenda, plantação ou recurso).", "Chão impróprio (água, quinta, plantação ou recurso).", "地形受阻（水域、农田、作物或资源点）。", "Terrain bloqué (eau, ferme, culture ou ressource).", "Blockiertes Gelände (Wasser, Farm, Saat oder Ressource).", "أرض محظورة (ماء أو مزرعة أو محصول أو مورد).");
            Add(d, "base_build.fail.cannot_afford",
                "Insufficient resources: {0}.", "Recursos insuficientes: {0}.", "Recursos insuficientes: {0}.", "资源不足：{0}。", "Ressources insuffisantes : {0}.", "Nicht genug Ressourcen: {0}.", "موارد غير كافية: {0}.");
            Add(d, "base_build.fail.colony_not_founded",
                "Land the Mothership and found the colony before building.", "Pouse a Nave-Mãe e funde a colônia antes de construir.", "Aterre a Nave-Mãe e funde a colónia antes de construir.", "建造前请先降落母舰并建立殖民地。", "Posez le vaisseau-mère et fondez la colonie avant de construire.", "Landen Sie das Mutterschiff und gründen Sie die Kolonie zuerst.", "أنزل السفينة الأم وأسس المستعمرة قبل البناء.");
            Add(d, "base_build.fail.hq_missing",
                "The base requires a Headquarters before building.", "A base precisa do Quartel General para construir.", "A base precisa do Quartel-General para construir.", "基地须先建有指挥总部。", "La base requiert un QG pour construire.", "Die Basis benötigt ein Hauptquartier.", "تتطلب القاعدة وجود مقر رئيسي قبل البناء.");
            Add(d, "base_build.fail.limit_multi",
                "Limit reached for {0} ({1}/{1}).", "Limite atingido para {0} ({1}/{1}).", "Limite atingido para {0} ({1}/{1}).", "{0} 已达上限（{1}/{1}）。", "Limite atteinte pour {0} ({1}/{1}).", "Limit für {0} erreicht ({1}/{1}).", "تم بلوغ حد {0} ({1}/{1}).");
            Add(d, "base_build.fail.limit_single",
                "{0} is already built in this base.", "{0} já foi construído nesta base.", "{0} já foi construído nesta base.", "此基地已建造 {0}。", "{0} est déjà construit dans cette base.", "{0} wurde hier bereits gebaut.", "تم بناء {0} بالفعل في هذه القاعدة.");
            Add(d, "base_build.fail.none",
                "{0}: valid position. Click to confirm.", "{0}: posição livre. Clique para confirmar.", "{0}: posição livre. Clique para confirmar.", "{0}：位置可用，点击确认。", "{0} : position libre. Cliquez pour confirmer.", "{0}: Position frei. Klicken zum Bestätigen.", "{0}: موقع صالح. انقر للتأكيد.");
            Add(d, "base_build.fail.not_revealed",
                "Unrevealed ground: build near the HQ or another structure.", "Terreno não revelado: construa perto do QG ou de outro prédio.", "Terreno não revelado: construa perto do QG ou de outro edifício.", "未探索地面：请在总部或其他建筑旁建造。", "Terrain non révélé : construisez près du QG ou d'un autre bâtiment.", "Unaufgedecktes Gelände: Nahe HQ oder Gebäude bauen.", "أرض غير مكشوفة: ابنِ قرب المقر أو مبنى آخر.");
            Add(d, "base_build.fail.out_of_zone",
                "Outside the buildable colony zone.", "Fora da área construível da base.", "Fora da área construível da base.", "超出基地可建造区域。", "Hors de la zone constructible de la base.", "Außerhalb der bebaubaren Basiszone.", "خارج منطقة البناء الخاصة بالقاعدة.");
            Add(d, "base_build.fail.overlap",
                "Overlaps another structure.", "Sobrepõe outra construção.", "Sobrepõe outra construção.", "与其他建筑重叠。", "Chevauche une autre construction.", "Überschneidet ein anderes Gebäude.", "يتداخل مع مبنى آخر.");
            Add(d, "base_build.fail.unknown",
                "Unknown structure.", "Prédio desconhecido.", "Edifício desconhecido.", "未知建筑。", "Bâtiment inconnu.", "Unbekanntes Gebäude.", "مبنى غير معروف.");
            Add(d, "base_build.free_relocation_fmt",
                "Free relocation\n[{0}] rotate 90", "Realocação grátis\n[{0}] girar 90", "Realocação grátis\n[{0}] rodar 90", "免费移动\n[{0}] 旋转 90°", "Déplacement gratuit\n[{0}] pivoter 90", "Gratis umsetzen\n[{0}] 90° drehen", "نقل مجاني\n[{0}] تدوير 90");
            Add(d, "base_build.hint",
                "[1-6] Select  |  [PageUp/Down] Page  |  LMB: confirm  |  [{0}]/MMB: rotate 90°  |  RMB/[Esc]: cancel", "[1-6] Selecionar  |  [PageUp/Down] Página  |  Clique esq.: confirmar  |  [{0}]/MMB: girar 90°  |  Dir./[Esc]: cancelar", "[1-6] Selecionar  |  [PageUp/Down] Página  |  Clique esq.: confirmar  |  [{0}]/MMB: rodar 90°  |  Dir./[Esc]: cancelar", "[1-6] 选择  |  [PageUp/Down] 翻页  |  左键：确认  |  [{0}]/中键：旋转90°  |  右键/[Esc]：取消", "[1-6] Choisir  |  [PageUp/Down] Page  |  Clic G : confirmer  |  [{0}]/MMB : pivoter 90°  |  D/[Esc] : annuler", "[1-6] Wählen  |  [Bild↑/↓] Seite  |  LMB: bestätigen  |  [{0}]/MMB: 90° drehen  |  RMB/[Esc]: abbrechen", "[1-6] اختيار  |  [PageUp/Down] صفحة  |  يسار: تأكيد  |  [{0}]/وسط: تدوير 90°  |  يمين/[Esc]: إلغاء");
            Add(d, "base_build.hint_controls",
                "[1-6] Select  |  LMB: confirm  |  [{0}]/MMB: rotate 90 deg  |  RMB/[Esc]: cancel", "[1-6] Selecionar  |  Clique esq.: confirmar  |  [{0}]/meio: girar 90 graus  |  Dir./[Esc]: cancelar", "[1-6] Selecionar  |  Clique esq.: confirmar  |  [{0}]/meio: rodar 90 graus  |  Dir./[Esc]: cancelar", "[1-6] 选择  |  左键：确认  |  [{0}]/中键：旋转 90°  |  右键/[Esc]：取消", "[1-6] Choisir  |  Clic G : confirmer  |  [{0}]/molette : pivoter 90°  |  Clic D/[Esc] : annuler", "[1-6] Wählen  |  LMB: bestätigen  |  [{0}]/MMB: 90° drehen  |  RMB/[Esc]: abbrechen", "[1-6] اختيار  |  يسار: تأكيد  |  [{0}]/وسط: تدوير 90°  |  يمين/[Esc]: إلغاء");
            Add(d, "base_build.instance_coords_fmt",
                " @ ({0}, {1})", " @ ({0}, {1})", " @ ({0}, {1})", " @ ({0}, {1})", " @ ({0}, {1})", " @ ({0}, {1})", " @ ({0}, {1})");
            Add(d, "base_build.instance_fmt",
                " [Instance #{0}/{1} @ ({2}, {3})]", " [Instância #{0}/{1} @ ({2}, {3})]", " [Instância #{0}/{1} @ ({2}, {3})]", " [实例 #{0}/{1} @ ({2}, {3})]", " [Instance n°{0}/{1} @ ({2}, {3})]", " [Instanz #{0}/{1} @ ({2}, {3})]", " [نسخة #{0}/{1} @ ({2}, {3})]");
            Add(d, "base_build.key_space",
                "Space", "Espaço", "Espaço", "空格", "Espace", "Leertaste", "مسافة");
            Add(d, "base_build.kicker",
                "COLONIAL ARCHITECTURE | ANU", "ARQUITETURA COLONIAL | ANU", "ARQUITETURA COLONIAL | ANU", "殖民地建筑 | ANU", "ARCHITECTURE COLONIALE | ANU", "KOLONIALARCHITEKTUR | ANU", "العمارة الاستعمارية | ANU");
            Add(d, "base_build.mod.armory_lab.name",
                "Forge & Bio-Tactical Lab", "Forja & Lab Bio-Tático", "Forja & Lab Bio-Tático", "锻造炉与生化战术室", "Forge et labo bio-tactique", "Schmiede & Biotaktik-Labor", "المسبك والمختبر التكتيكي");
            Add(d, "base_build.mod.armory_lab.summary",
                "Unlocks rare recipes and grants +2 ATK/MAG per level to the squad.", "Desbloqueia receitas raras e concede +2 ATK/MAG por nível ao esquadrão.", "Desbloqueia receitas raras e concede +2 ATQ/MAG por nível ao esquadrão.", "解锁稀有配方并为小队每级提供 +2 攻击/魔力。", "Débloque des recettes rares et confère +2 ATQ/MAG par niveau à l'escouade.", "Schaltet seltene Rezepte frei und gewährt +2 ANG/MAG pro Stufe.", "يفتح وصفات نادرة ويمنح الفريق +2 هجوم/سحر لكل مستوى.");
            Add(d, "base_build.mod.barn.name",
                "Automated Barn", "Celeiro Automatizado", "Celeiro Automatizado", "自动化畜棚", "Grange automatisée", "Automatisierte Scheune", "الحظيرة الآلية");
            Add(d, "base_build.mod.barn.summary",
                "Raises livestock cap (+2/level) and unlocks auto-feeder at Lv.2.", "Aumenta limite de animais (+2/nível) e ativa alimentador automático no Nv.2.", "Aumenta limite de animais (+2/nível) e ativa alimentador automático no Nv.2.", "提升牲畜上限（+2/级），2 级解锁自动喂食。", "Augmente la limite d'animaux (+2/niv.) et débloque le distributeur niv.2.", "Erhöht Tierlimit (+2/St.) und schaltet Futterautomat ab St.2 frei.", "ترفع حد الحيوانات (+2/مستوى) وتفتح التغذية الآلية عند المستوى 2.");
            Add(d, "base_build.mod.greenhouse.name",
                "Climate Greenhouse", "Estufa Climática", "Estufa Climática", "恒温温室", "Serre climatique", "Klimagewächshaus", "الدفيئة المناخية");
            Add(d, "base_build.mod.greenhouse.summary",
                "Lv.1 ignores seasons; Lv.2 enables automatic farm sprinklers.", "Nv.1 ignora estação; Nv.2 ativa irrigadores automáticos na fazenda.", "Nv.1 ignora a estação; Nv.2 ativa rega automática na quinta.", "1 级无视季节；2 级启用自动农田喷灌。", "Niv.1 ignore les saisons ; niv.2 active l'arrosage automatique.", "St.1 ignoriert Jahreszeiten; St.2 aktiviert automatische Bewässerung.", "المستوى 1 يتجاهل الفصول؛ المستوى 2 يفعّل الري التلقائي للمزرعة.");
            Add(d, "base_build.mod.planetary_shield.name",
                "Embassy & Galactic Radar", "Embaixada & Radar Galáctico", "Embaixada & Radar Galáctico", "星际大使馆与雷达", "Ambassade et radar galactique", "Botschaft & Galaktisches Radar", "السفارة والرادار المجري");
            Add(d, "base_build.mod.planetary_shield.summary",
                "Ongoing faction diplomacy (+daily Reputation) and planetary invasion alerts.", "Diplomacia contínua com facções (+Reputação diária) e alerta de invasões nos planetas.", "Diplomacia contínua com facções (+Reputação diária) e alerta de invasões nos planetas.", "持续阵营外交（+每日声望）并预警行星入侵。", "Diplomatie continue (+réputation/jour) et alertes d'invasion planétaire.", "Fortlaufende Diplomatie (+Ruf täglich) und Invasionswarnungen.", "دبلوماسية مستمرة (+سمعة يومية) وتنبيهات غزو الكواكب.");
            Add(d, "base_build.mod.silo.name",
                "Cargo Silo & Bay", "Silo & Hangar de Carga", "Silo & Hangar de Carga", "货仓与装载坞", "Silo et baie de fret", "Frachtsilo & Halle", "صومعة وحظيرة الشحن");
            Add(d, "base_build.mod.silo.summary",
                "Increases inventory capacity by +12 slots per level.", "Aumenta em +12 os espaços do inventário por nível.", "Aumenta em +12 os espaços do inventário por nível.", "每级增加 +12 格背包容量。", "Augmente l'inventaire de +12 emplacements par niveau.", "Erhöht das Inventar um +12 Plätze pro Stufe.", "تزيد سعة المخزون بمقدار +12 خانة لكل مستوى.");
            Add(d, "base_build.mod.warp_dock.name",
                "Space Dock & Fleet Command", "Doca Espacial & Comando de Frota", "Doca Espacial & Comando de Frota", "星舰船坞与舰队指挥", "Quai spatial et commandement", "Raumdock & Flottenkommando", "رصيف الفضاء وقيادة الأسطول");
            Add(d, "base_build.mod.warp_dock.summary",
                "Builds Motherships, Troop Transports and Freighters; extends warp range.", "Constrói Naves Mãe, Transporte de Guerreiros e Naves de Recursos; amplia alcance de dobra.", "Constrói Naves-Mãe, Transporte de Guerreiros e Naves de Recursos; amplia alcance de salto.", "建造母舰、运兵舰与货舰；扩展跃迁航程。", "Construit vaisseaux-mères, transports et cargos ; étend la portée de saut.", "Baut Mutterschiffe, Transporter & Frachter; erhöht Sprungreichweite.", "يبني السفن الأم وناقلات الجنود والشحن ويوسّع مدى القفز.");
            Add(d, "base_build.mode_desc_default",
                "Use the tabs above to Build, Move for free, or Demolish (50% refund).", "Use as abas acima para Construir, Mover gratuitamente ou Demolir (50% reembolso).", "Use os separadores acima para Construir, Mover gratuitamente ou Demolir (50% reembolso).", "使用上方标签页进行建造、免费移动或拆除（返还 50%）。", "Utilisez les onglets ci-dessus pour construire, déplacer gratuitement ou démolir (50 % remboursés).", "Nutzen Sie die Reiter oben zum Bauen, kostenlosen Verschieben oder Abreißen (50 % Erstattung).", "استخدم التبويبات أعلاه للبناء أو النقل المجاني أو الهدم (استرداد 50%).");
            Add(d, "base_build.mode_desc_move",
                "Rotate with [{0}] and relocate as often as needed.", "Você pode girar com [{0}] e realocar quantas vezes quiser sem custo.", "Pode rodar com [{0}] e realocar quantas vezes precisar sem custo.", "按 [{0}] 旋转并可免费反复重新布置。", "Pivotez avec [{0}] et déplacez gratuitement autant que nécessaire.", "Mit [{0}] drehen und beliebig oft kostenlos umsetzen.", "دوّر باستخدام [{0}] وأعد التموضع مجانًا متى شئت.");
            Add(d, "base_build.module_insufficient",
                "Insufficient resources to upgrade this module.", "Recursos insuficientes para evoluir este módulo.", "Recursos insuficientes para melhorar este módulo.", "资源不足，无法升级该模块。", "Ressources insuffisantes pour améliorer ce module.", "Nicht genug Ressourcen für dieses Modul.", "الموارد غير كافية لترقية هذه الوحدة.");
            Add(d, "base_build.module_max",
                "Maximum level reached", "Nível máximo atingido", "Nível máximo atingido", "已达到最高等级", "Niveau maximum atteint", "Maximale Stufe erreicht", "تم بلوغ الحد الأقصى للمستوى");
            Add(d, "base_build.module_next_cost",
                "Next level: {0:N0} SOB | {1}M | {2}Min", "Próximo nível: {0:N0} SOB | {1}M | {2}Min", "Próximo nível: {0:N0} SOB | {1}M | {2}Min", "下一级：{0:N0} 主权币 | {1}金属 | {2}矿物", "Niveau suivant : {0:N0} SOB | {1}M | {2}Min", "Nächste Stufe: {0:N0} SOB | {1}M | {2}Min", "المستوى التالي: {0:N0} SOB | {1}M | {2}Min");
            Add(d, "base_build.module_next_cost_org",
                "Next level: {0:N0} SOB | {1}M | {2}Min | {3}Org", "Próximo nível: {0:N0} SOB | {1}M | {2}Min | {3}Org", "Próximo nível: {0:N0} SOB | {1}M | {2}Min | {3}Org", "下一级：{0:N0} 主权币 | {1}金属 | {2}矿物 | {3}有机", "Niveau suivant : {0:N0} SOB | {1}M | {2}Min | {3}Org", "Nächste Stufe: {0:N0} SOB | {1}M | {2}Min | {3}Org", "المستوى التالي: {0:N0} SOB | {1}M | {2}Min | {3}عضوي");
            Add(d, "base_build.module_row_title",
                "Module: {0}  Lv.{1}/{2}", "Módulo: {0}  Nv.{1}/{2}", "Módulo: {0}  Nv.{1}/{2}", "模块：{0}  {1}/{2} 级", "Module : {0}  Niv.{1}/{2}", "Modul: {0}  St.{1}/{2}", "الوحدة: {0}  مستوى {1}/{2}");
            Add(d, "base_build.module_suffix_fmt",
                "  |  Module: {0} Lv.{1}", "  |  Módulo: {0} Nv.{1}", "  |  Módulo: {0} Nv.{1}", "  |  模块：{0} {1} 级", "  |  Module : {0} Niv.{1}", "  |  Modul: {0} St.{1}", "  |  الوحدة: {0} مستوى {1}");
            Add(d, "base_build.next_page",
                "Next", "Próx.", "Seg.", "下一页", "Suiv.", "Wei.", "التالي");
            Add(d, "base_build.not_built",
                "Not built", "Não construído", "Não construído", "未建造", "Non construit", "Nicht gebaut", "غير مبني");
            Add(d, "base_build.page_next_tip",
                "Next page [PageDown / ]]", "Próxima página [PageDown / ]]", "Página seguinte [PageDown / ]]", "下一页 [PageDown / ]]", "Page suivante [PageDown / ]]", "Nächste Seite [Bild↓ / ]]", "الصفحة التالية [PageDown / ]]");
            Add(d, "base_build.page_prev_tip",
                "Previous page [PageUp / []", "Página anterior [PageUp / []", "Página anterior [PageUp / []", "上一页 [PageUp / []", "Page précédente [PageUp / []", "Vorherige Seite [Bild↑ / []", "الصفحة السابقة [PageUp / []");
            Add(d, "base_build.prev_page",
                "Prev", "Ant.", "Ant.", "上一页", "Préc.", "Zur.", "السابق");
            Add(d, "base_build.progress_complete",
                "{0} COMPLETE ({1}/{2} | {3}/{4})", "BASE {0} COMPLETA ({1}/{2} | {3}/{4})", "BASE {0} COMPLETA ({1}/{2} | {3}/{4})", "{0} 竣工 ({1}/{2} | {3}/{4})", "{0} TERMINÉE ({1}/{2} | {3}/{4})", "{0} KOMPLETT ({1}/{2} | {3}/{4})", "اكتملت {0} ({1}/{2} | {3}/{4})");
            Add(d, "base_build.progress_complete_fmt",
                "{0} COMPLETE ({1}/{2})", "BASE {0} COMPLETA ({1}/{2})", "BASE {0} COMPLETA ({1}/{2})", "{0} 已全部竣工（{1}/{2}）", "{0} TERMINÉE ({1}/{2})", "{0} KOMPLETT ({1}/{2})", "اكتملت {0} ({1}/{2})");
            Add(d, "base_build.progress_fmt",
                "CORE {0}/{1} | DEF {2}/{3}", "NÚCLEO {0}/{1} | DEFESAS {2}/{3}", "NÚCLEO {0}/{1} | DEFESAS {2}/{3}", "核心 {0}/{1} | 防御 {2}/{3}", "NOYAU {0}/{1} | DÉF {2}/{3}", "KERN {0}/{1} | VERT {2}/{3}", "النواة {0}/{1} | الدفاع {2}/{3}");
            Add(d, "base_build.reveal_label",
                "Reveal", "Revelação", "Revelação", "视野", "Vision", "Sicht", "الكشف");
            Add(d, "base_build.role.mode_build",
                "New structures expand the revealed area of {0}.", "Prédios novos ampliam a área revelada da colônia em {0}.", "Novos edifícios ampliam a área revelada da colónia em {0}.", "新建筑会扩大 {0} 的已探索区域。", "Les nouveaux bâtiments agrandissent la zone révélée de {0}.", "Neue Gebäude erweitern den sichtbaren Bereich von {0}.", "توسّع المباني الجديدة المنطقة المكشوفة من {0}.");
            Add(d, "base_build.role.mode_demolish",
                "The Headquarters is the colony core and stays protected.", "O Quartel General é o núcleo da colônia e permanece sempre protegido.", "O Quartel-General é o núcleo da colónia e permanece sempre protegido.", "指挥总部是殖民地核心，始终受到保护。", "Le QG est le noyau de la colonie et reste protégé.", "Das Hauptquartier ist der Kern und bleibt geschützt.", "المقر الرئيسي هو نواة المستعمرة ويبقى محميًا دائمًا.");
            Add(d, "base_build.role.mode_move",
                "Rotate with [Space] and relocate as often as needed for free.", "Você pode girar com [Espaço] e realocar quantas vezes quiser sem custo extra.", "Pode rodar com [Espaço] e realocar as vezes que precisar sem custo extra.", "按 [空格] 旋转，可免费反复重新布置。", "Pivotez avec [Espace] et déplacez gratuitement à volonté.", "Mit [Leertaste] drehen und beliebig oft gratis umsetzen.", "دوّر بـ [مسافة] وأعد التموضع مجانًا متى شئت.");
            Add(d, "base_build.role.overview",
                "Use the tabs above to Build, Move for free, or Demolish (50% refund).", "Use as abas acima para Construir, Mover gratuitamente ou Demolir (reembolso de 50%).", "Use os separadores acima para Construir, Mover gratuitamente ou Demolir (reembolso de 50%).", "使用上方标签页进行建造、免费移动或拆除（返还 50%）。", "Utilisez les onglets ci-dessus pour construire, déplacer ou démolir (50 %).", "Nutzen Sie die Reiter oben für Bau, Gratis-Umsetzung oder Abriss (50 %).", "استخدم التبويبات أعلاه للبناء أو النقل المجاني أو الهدم (50%).");
            Add(d, "base_build.role_reveal_cost_fmt",
                "{0}{1}  |  Reveal: {2}t  |  Cost: {3}", "{0}{1}  |  Revelação: {2}t  |  Custo: {3}", "{0}{1}  |  Revelação: {2}t  |  Custo: {3}", "{0}{1}  |  视野：{2}格  |  造价：{3}", "{0}{1}  |  Vision : {2}c  |  Coût : {3}", "{0}{1}  |  Sicht: {2}F  |  Kosten: {3}", "{0}{1}  |  الكشف: {2}  |  التكلفة: {3}");
            Add(d, "base_build.rotate_btn",
                "ROTATE 90 [{0}]", "GIRAR 90 [{0}]", "RODAR 90 [{0}]", "旋转 90° [{0}]", "PIVOTER 90 [{0}]", "DREHEN 90 [{0}]", "تدوير 90 [{0}]");
            Add(d, "base_build.rotate_deg_btn",
                "ROTATE ({0} deg) [{1}]", "GIRAR ({0}°) [{1}]", "RODAR ({0}°) [{1}]", "旋转（{0}°）[{1}]", "PIVOTER ({0}°) [{1}]", "DREHEN ({0}°) [{1}]", "تدوير ({0}°) [{1}]");
            Add(d, "base_build.state_available",
                "AVAILABLE", "DISPONÍVEL", "DISPONÍVEL", "可建造", "DISPONIBLE", "VERFÜGBAR", "متاح");
            Add(d, "base_build.state_available_fmt",
                "AVAIL ({0}/{1})", "DISP. ({0}/{1})", "DISP. ({0}/{1})", "可用 ({0}/{1})", "DISP. ({0}/{1})", "VERF. ({0}/{1})", "متاح ({0}/{1})");
            Add(d, "base_build.state_built",
                "BUILT", "CONSTRUÍDO", "CONSTRUÍDO", "已建造", "CONSTRUIT", "GEBAUT", "مبني");
            Add(d, "base_build.state_click_move",
                "CLICK TO MOVE", "CLIQUE P/ MOVER", "CLIQUE P/ MOVER", "点击移动", "CLIC P/ DÉPL.", "KLICK UMSETZ.", "انقر للنقل");
            Add(d, "base_build.state_demolish_fmt",
                "DEMOLISH ({0}/{1})", "DEMOLIR ({0}/{1})", "DEMOLIR ({0}/{1})", "拆除 ({0}/{1})", "DÉMOLIR ({0}/{1})", "ABRISS ({0}/{1})", "هدم ({0}/{1})");
            Add(d, "base_build.state_low_res",
                "LOW RESOURCES", "SEM RECURSOS", "SEM RECURSOS", "资源不足", "RESSOURCES BAS.", "WENIG RESS.", "موارد غير كافية");
            Add(d, "base_build.state_low_res_fmt",
                "LOW RES ({0}/{1})", "FALTA ({0}/{1})", "FALTA ({0}/{1})", "缺资源 ({0}/{1})", "MANQUE ({0}/{1})", "FEHLT ({0}/{1})", "نقص ({0}/{1})");
            Add(d, "base_build.state_max_fmt",
                "MAX ({0}/{1})", "MÁX ({0}/{1})", "MÁX ({0}/{1})", "上限 ({0}/{1})", "MAX ({0}/{1})", "MAX ({0}/{1})", "الحد ({0}/{1})");
            Add(d, "base_build.state_move_fmt",
                "MOVE ({0}/{1})", "MOVER ({0}/{1})", "MOVER ({0}/{1})", "移动 ({0}/{1})", "DÉPL. ({0}/{1})", "UMSETZ. ({0}/{1})", "نقل ({0}/{1})");
            Add(d, "base_build.state_moving",
                "MOVING", "REALOCANDO", "A MOVER", "移动中", "DÉPLACEMENT", "UMSETZEN", "قيد النقل");
            Add(d, "base_build.state_moving_fmt",
                "MOVING ({0}/{1})", "MOVENDO ({0}/{1})", "A MOVER ({0}/{1})", "移动 ({0}/{1})", "DÉPL. ({0}/{1})", "UMSETZ. ({0}/{1})", "نقل ({0}/{1})");
            Add(d, "base_build.state_placing",
                "PLACING", "POSICIONANDO", "A POSICIONAR", "放置中", "PLACEMENT", "PLATZIEREN", "قيد الوضع");
            Add(d, "base_build.state_placing_fmt",
                "PLACING ({0}/{1})", "POSIC. ({0}/{1})", "POSIC. ({0}/{1})", "放置 ({0}/{1})", "PLACE. ({0}/{1})", "PLATZ. ({0}/{1})", "وضع ({0}/{1})");
            Add(d, "base_build.state_unavailable",
                "UNAVAILABLE", "INDISPONÍVEL", "INDISPONÍVEL", "不可用", "INDISPONIBLE", "NICHT VERF.", "غير متاح");
            Add(d, "base_build.status.hq_protected",
                "The Headquarters is the colony core and cannot be moved or demolished.", "O Quartel General é o núcleo fixo da colônia e não pode ser movido ou demolido.", "O Quartel-General é o núcleo fixo da colónia e não pode ser movido ou demolido.", "指挥总部是固定核心，无法移动或拆除。", "Le QG est fixe et ne peut être déplacé ni démoli.", "Das Hauptquartier ist fest und kann nicht bewegt oder abgerissen werden.", "المقر الرئيسي ثابت ولا يمكن نقله أو هدمه.");
            Add(d, "base_build.status.limit_multi",
                "{0} limit reached ({1}/{2}). Use MOVE or DEMOLISH.", "Limite de {0} atingido ({1}/{2}). Use MOVER ou DEMOLIR.", "Limite de {0} atingido ({1}/{2}). Use MOVER ou DEMOLIR.", "{0} 已达上限 ({1}/{2})。请使用移动或拆除。", "Limite de {0} atteinte ({1}/{2}). Utilisez DÉPLACER ou DÉMOLIR.", "{0}-Limit erreicht ({1}/{2}). Nutzen Sie UMSETZEN oder ABRISS.", "تم بلوغ حد {0} ({1}/{2}). استخدم النقل أو الهدم.");
            Add(d, "base_build.status.limit_single",
                "{0} is already built. Use MOVE to relocate it.", "{0} já está construído. Use a aba MOVER para reposicioná-lo.", "{0} já está construído. Use o separador MOVER para o reposicionar.", "{0} 已建造。使用移动标签重新布置。", "{0} est déjà construit. Utilisez DÉPLACER pour le bouger.", "{0} ist bereits gebaut. Nutzen Sie UMSETZEN.", "تم بناء {0} بالفعل. استخدم النقل لإعادة موضعه.");
            Add(d, "base_build.status.mode_build",
                "BUILD mode: choose an available structure to place.", "Modo CONSTRUIR: selecione uma estrutura disponível para posicionar.", "Modo CONSTRUIR: selecione uma estrutura disponível para posicionar.", "建造模式：选择一座可用建筑进行放置。", "Mode CONSTRUIRE : choisissez un bâtiment disponible.", "BAUMODUS: Verfügbares Gebäude wählen.", "وضع البناء: اختر مبنى متاحًا لوضعه.");
            Add(d, "base_build.status.mode_demolish",
                "DEMOLISH mode: click a built structure to confirm 50% refund.", "Modo DEMOLIR: clique em um prédio construído para confirmar reembolso de 50%.", "Modo DEMOLIR: clique num edifício construído para confirmar reembolso de 50%.", "拆除模式：点击已建建筑确认返还 50%。", "Mode DÉMOLIR : cliquez sur un bâtiment pour rembourser 50 %.", "ABRISSMONDUS: Gebautes Gebäude für 50 % Erstattung anklicken.", "وضع الهدم: انقر على مبنى لتأكيد استرداد 50%.");
            Add(d, "base_build.status.mode_move",
                "MOVE mode: click a built structure (repeat card click to cycle instances).", "Modo MOVER: clique em um prédio construído (repita para alternar instâncias).", "Modo MOVER: clique num edifício construído (repita para alternar instâncias).", "移动模式：点击已建建筑（重复点击卡片可切换实例）。", "Mode DÉPLACER : cliquez sur un bâtiment (répétez pour changer d'instance).", "UMSETZMODUS: Gebäude anklicken (erneuter Klick wechselt Instanz).", "وضع النقل: انقر على مبنى (كرر النقر للتبديل بين النسخ).");
            Add(d, "base_build.status.moving",
                "Moving {0}{1} ({2}x{3}) - click a green tile.", "Realocando {0}{1} ({2}x{3}) - clique em um tile verde.", "A realocar {0}{1} ({2}x{3}) - clique num tile verde.", "正在移动 {0}{1} ({2}x{3})——点击绿色地块。", "Déplacement de {0}{1} ({2}x{3}) - cliquez sur une case verte.", "Verschiebe {0}{1} ({2}x{3}) - grünes Feld anklicken.", "نقل {0}{1} ({2}x{3}) - انقر على مربع أخضر.");
            Add(d, "base_build.status.not_built_demolish",
                "{0} is not built yet.", "{0} ainda não foi construído para demolir.", "{0} ainda não foi construído para demolir.", "{0} 尚未建造，无法拆除。", "{0} n'est pas encore construit.", "{0} ist noch nicht gebaut.", "{0} غير مبني بعد للهدم.");
            Add(d, "base_build.status.not_built_move",
                "{0} is not placed yet. Switch to BUILD.", "{0} ainda não está na base. Mude para CONSTRUIR para erguê-lo.", "{0} ainda não está na base. Mude para CONSTRUIR para o erguer.", "{0} 尚未放置，请切换至建造模式。", "{0} n'est pas encore placé. Passez à CONSTRUIRE.", "{0} ist noch nicht platziert. Zu BAUEN wechseln.", "{0} غير موضوع بعد. انتقل إلى البناء.");
            Add(d, "base_build.status.pick_structure",
                "Pick a structure [1-6] in the palette to project it on the colony.", "Escolha uma estrutura [1-6] no palete para projetar na colônia.", "Escolha uma estrutura [1-6] na paleta para projetar na colónia.", "在面板中选择建筑 [1-6] 投射至殖民地。", "Choisissez un bâtiment [1-6] dans la palette.", "Wählen Sie ein Gebäude [1-6] aus der Palette.", "اختر مبنى [1-6] من اللوحة لإسقاطه على المستعمرة.");
            Add(d, "base_build.status.selected",
                "{0}{1} ({2}x{3}) selected - place inside revealed area.", "{0}{1} ({2}x{3}) selecionado - posicione na área revelada.", "{0}{1} ({2}x{3}) selecionado - posicione na área revelada.", "已选 {0}{1} ({2}x{3})——请置于已探索区域内。", "{0}{1} ({2}x{3}) sélectionné - placez en zone révélée.", "{0}{1} ({2}x{3}) gewählt - im sichtbaren Bereich platzieren.", "تم تحديد {0}{1} ({2}x{3}) - ضعه داخل المنطقة المكشوفة.");
            Add(d, "base_build.tab.build",
                "BUILD", "CONSTRUIR", "CONSTRUIR", "建造", "CONSTRUIRE", "BAUEN", "بناء");
            Add(d, "base_build.tab.demolish",
                "DEMOLISH (50%)", "DEMOLIR (50%)", "DEMOLIR (50%)", "拆除（50%）", "DÉMOLIR (50 %)", "ABREISSEN (50 %)", "هدم (50%)");
            Add(d, "base_build.tab.move",
                "MOVE (FREE)", "MOVER (GRÁTIS)", "MOVER (GRÁTIS)", "移动（免费）", "DÉPLACER (GRATUIT)", "UMSETZEN (FREI)", "نقل (مجاني)");
            Add(d, "base_build.tab_build",
                "BUILD", "CONSTRUIR", "CONSTRUIR", "建造", "CONSTRUIRE", "BAUEN", "بناء");
            Add(d, "base_build.tab_demolish",
                "DEMOLISH (50%)", "DEMOLIR (50%)", "DEMOLIR (50%)", "拆除（50%）", "DÉMOLIR (50 %)", "ABREISSEN (50 %)", "هدم (50%)");
            Add(d, "base_build.tab_move",
                "MOVE (FREE)", "MOVER (GRÁTIS)", "MOVER (GRÁTIS)", "移动（免费）", "DÉPLACER (GRATUIT)", "VERSCHIEBEN (FREI)", "نقل (مجاني)");
            Add(d, "base_build.title_fmt",
                "{0} BASE", "BASE {0}", "BASE {0}", "{0} 基地", "BASE {0}", "BASIS {0}", "قاعدة {0}");
            Add(d, "base_build.tut.back",
                "BACK", "ANTERIOR", "ANTERIOR", "上一步", "PRÉCÉDENT", "ZURÜCK", "السابق");
            Add(d, "base_build.tut.done",
                "FINISH", "CONCLUIR", "CONCLUIR", "完成", "TERMINER", "FERTIG", "إنهاء");
            Add(d, "base_build.tut.next",
                "NEXT", "PRÓXIMO", "SEGUINTE", "下一步", "SUIVANT", "WEITER", "التالي");
            Add(d, "base_build.tut.skip",
                "SKIP", "PULAR", "IGNORAR", "跳过", "PASSER", "ÜBERSPR.", "تخطي");
            Add(d, "base_build.tut.step0.body",
                "Press [B] anytime inside a conquered colony to open or close Build Mode. Use BUILD, MOVE (free), and DEMOLISH (50% refund) tabs.", "Pressione [B] a qualquer momento em uma colônia conquistada para abrir ou fechar o Modo Construção. Use as abas CONSTRUIR, MOVER (grátis) e DEMOLIR (50% reembolso).", "Prima [B] a qualquer momento numa colónia conquistada para abrir ou fechar o Modo Construção. Use os separadores CONSTRUIR, MOVER (grátis) e DEMOLIR (50%).", "在已征服的殖民地中随时按 [B] 开关建造模式，使用建造、移动（免费）与拆除（50%返还）标签页。", "Appuyez sur [B] à tout moment dans une colonie conquise pour ouvrir le mode construction. Utilisez CONSTRUIRE, DÉPLACER et DÉMOLIR (50 %).", "Drücken Sie [B] in jeder eroberten Kolonie für den Baumodus. Nutzen Sie BAUEN, UMSETZEN (frei) und ABREISSEN (50 %).", "اضغط [B] في أي وقت داخل مستعمرة مفتوحة لفتح وضع البناء. استخدم تبويبات البناء والنقل المجاني والهدم (50%).");
            Add(d, "base_build.tut.step0.title",
                "Base Mode & [B] Shortcut", "Modo Base & Atalho [B]", "Modo Base & Atalho [B]", "基地模式与 [B] 快捷键", "Mode base et raccourci [B]", "Basismodus & Taste [B]", "وضع القاعدة واختصار [B]");
            Add(d, "base_build.tut.step1.body",
                "Pick a structure with [1-6] or by clicking its card. Rotate 90 deg with [Space] or middle-click. Left-click confirms on valid green ground.", "Escolha uma estrutura com [1-6] ou clicando no cartão. Gire em 90 graus com [Espaço] ou botão do meio do mouse. Clique esquerdo confirma em terreno verde.", "Escolha uma estrutura com [1-6] ou clicando no cartão. Rode 90 graus com [Espaço] ou botão do meio do rato. Clique esquerdo confirma em terreno verde.", "按 [1-6] 或点击卡片选择建筑，按 [空格] 或中键旋转 90°，左键在绿色合法地面确认。", "Choisissez un bâtiment avec [1-6] ou sa carte. Pivotez de 90° avec [Espace] ou molette. Clic gauche confirme sur case verte.", "Gebäude mit [1-6] oder Karte wählen. Mit [Leertaste] oder MMB um 90° drehen. Linksklick bestätigt auf grünem Grund.", "اختر مبنى بـ [1-6] أو بنقر بطاقته. دوّر 90° بـ [مسافة] أو الزر الأوسط. انقر يسارًا على أرض خضراء للتأكيد.");
            Add(d, "base_build.tut.step1.title",
                "Selection & Rotation [Space]", "Seleção & Rotação [Espaço]", "Seleção & Rotação [Espaço]", "选择与旋转 [空格]", "Sélection et rotation [Espace]", "Auswahl & Drehung [Leertaste]", "الاختيار والتدوير [مسافة]");
            Add(d, "base_build.tut.step2.body",
                "Use [PageUp]/[PageDown], [ ] or the arrows to browse all 6 core buildings and 7 ANU defenses/fortifications. In MOVE or DEMOLISH, repeat clicks cycle instances.", "Use [PageUp]/[PageDown], [ ] ou as setas para navegar entre os 6 prédios principais e as 7 fortificações/defesas ANU. Em MOVER ou DEMOLIR, repita o clique para alternar instâncias.", "Use [PageUp]/[PageDown], [ ] ou as setas para navegar entre os 6 edifícios principais e as 7 fortificações ANU. Em MOVER ou DEMOLIR, repita o clique para alternar instâncias.", "使用 [PageUp]/[PageDown]、[ ] 或箭头浏览 6 座核心建筑和 7 座 ANU 防御设施。在移动或拆除时重复点击可切换实例。", "Utilisez [PageUp]/[PageDown], [ ] ou les flèches pour parcourir les 6 bâtiments clés et 7 défenses ANU. Répétez le clic pour changer d'instance.", "Nutzen Sie [Bild↑]/[Bild↓], [ ] oder Pfeile für alle 6 Kerngebäude und 7 ANU-Verteidigungen. Erneuter Klick wechselt Instanzen.", "استخدم [PageUp]/[PageDown] أو الأسهم لتصفح 6 مبانٍ رئيسية و7 تحصينات ANU. كرر النقر للتبديل بين النسخ.");
            Add(d, "base_build.tut.step2.title",
                "Pagination & Colony Defenses", "Paginação & Defesas da Colônia", "Paginação & Defesas da Colónia", "翻页与殖民地防御", "Pagination et défenses coloniales", "Seitenwechsel & Verteidigung", "الصفحات ودفاعات المستعمرة");
            Add(d, "base_build.tut.step3.body",
                "The holographic ring displays the exact RevealRadiusTiles perimeter each structure opens. Place new buildings inside the lit zone to link resources and relays.", "O anel holográfico mostra exatamente o raio real de revelação que cada estrutura libera. Posicione novos prédios dentro da área iluminada para ligar recursos e relés.", "O anel holográfico mostra exatamente o raio real que cada estrutura liberta. Posicione novos edifícios dentro da área iluminada para ligar recursos e relés.", "全息环精准显示每座建筑解锁的视野范围。请将新建筑放在已照明区域内以连接资源与中继站。", "L'anneau holographique indique exactement le rayon révélé par chaque bâtiment. Placez dans la zone éclairée pour relier ressources et relais.", "Der Hologrammring zeigt den exakten Sichtradius jedes Gebäudes. Im beleuchteten Bereich bauen, um Ressourcen und Relais zu verbinden.", "تعرض الحلقة الهولوغرافية النطاق الدقيق لكل مبنى. ضع المباني الجديدة داخل المنطقة المضاءة لربط الموارد والمرحلات.");
            Add(d, "base_build.tut.step3.title",
                "Reveal Radius & ResourceLinks", "Área Revelada & ResourceLinks", "Área Revelada & ResourceLinks", "探索半径与资源连线", "Rayon révélé et liens de ressources", "Sichtradius & Ressourcenlinks", "نطاق الكشف وروابط الموارد");
            Add(d, "base_build.tut.step4.body",
                "Colony workers and harvesters continuously supply SOB, Metals, and Minerals. Click Upgrade Module in the bottom strip to strengthen your colony.", "Robôs e coletores da colônia abastecem SOB, Metais e Minerais continuamente. Clique em Evoluir Módulo no rodapé para fortalecer sua colônia.", "Robôs e coletores da colónia abastecem SOB, Metais e Minerais continuamente. Clique em Melhorar Módulo no rodapé para fortalecer a sua colónia.", "殖民地工人与采集者持续提供主权币、金属与矿物。点击底部“升级模块”即可强化殖民地。", "Vos ouvriers et récolteurs fournissent SOB, métaux et minéraux en continu. Cliquez sur Améliorer module en bas pour renforcer la colonie.", "Koloniearbeiter liefern dauerhaft SOB, Metalle und Mineralien. Klicken Sie unten auf Modul ausbauen, um die Kolonie zu stärken.", "تزود الحاصدات المستعمرة باستمرار بـ SOB والفلزات والمعادن. انقر على ترقية الوحدة في الأسفل لتقوية مستعمرتك.");
            Add(d, "base_build.tut.step4.title",
                "Harvesters & Module Upgrades", "Coletores & Melhorias de Módulo", "Coletores & Melhorias de Módulo", "采集者与模块升级", "Récolteurs et améliorations de module", "Sammler & Modul-Upgrades", "الحاصدات وترقيات الوحدات");
            Add(d, "base_build.tut_done_body",
                "Your colony operations are unlocked. Keep upgrading modules, defending sieges, and collecting passive tributes.", "As operações da sua colônia estão liberadas. Continue evoluindo módulos, defendendo cercos e coletando tributos passivos.", "As operações da sua colónia estão desbloqueadas. Continue a melhorar módulos, defender cercos e recolher tributos passivos.", "殖民地功能已全部掌握。持续升级模块、抵御围城并收取被动贡品吧。", "Les opérations de votre colonie sont débloquées. Améliorez vos modules, repoussez les sièges et récoltez les tributs.", "Alle Koloniefunktionen sind bereit. Bauen Sie Module aus, wehren Sie Belagerungen ab und sammeln Sie Tribute.", "عمليات مستعمرتك جاهزة. واصل ترقية الوحدات وصد الحصارات وتحصيل الجزية السلبية.");
            Add(d, "base_build.tut_done_title",
                "BASE MODE READY - EXPAND YOUR COLONY", "MODO BASE PRONTO - EXPANDA SUA COLÔNIA", "MODO BASE PRONTO - EXPANDA A SUA COLÓNIA", "基地模式就绪——扩展你的殖民地", "MODE BASE PRÊT - DÉVELOPPEZ VOTRE COLONIE", "BASISMODUS BEREIT - KOLONIE AUSBAUEN", "وضع القاعدة جاهز - وسّع مستعمرتك");
            Add(d, "base_build.tut_skip",
                "Skip Guide", "Pular Guia", "Ignorar Guia", "跳过引导", "Passer le guide", "Guide überspringen", "تخطي الدليل");
            Add(d, "base_build.tut_step1_body",
                "Press [B] or click BUILD on the colony dock to inspect your blueprint palette and resource balance.", "Pressione [B] ou clique em CONSTRUIR no painel da colônia para abrir suas plantas e saldo de recursos.", "Prima [B] ou clique em CONSTRUIR no painel da colónia para ver as plantas e o saldo de recursos.", "按 [B] 或点击殖民地栏上的“建造”，查看蓝图面板与资源余额。", "Appuyez sur [B] ou cliquez sur CONSTRUIRE pour ouvrir la palette de plans et vos ressources.", "Drücken Sie [B] oder klicken Sie auf BAUEN, um Baupläne und Ressourcen zu sehen.", "اضغط [B] أو انقر على بناء لعرض المخططات ورصيد الموارد.");
            Add(d, "base_build.tut_step1_title",
                "STEP 1/5 - OPEN BUILD MODE [B]", "PASSO 1/5 - ABRIR MODO CONSTRUÇÃO [B]", "PASSO 1/5 - ABRIR MODO CONSTRUÇÃO [B]", "步骤 1/5 - 打开建造模式 [B]", "ÉTAPE 1/5 - OUVRIR LE MODE CONSTRUCTION [B]", "SCHRITT 1/5 - BAUMODUS ÖFFNEN [B]", "الخطوة 1/5 - افتح وضع البناء [B]");
            Add(d, "base_build.tut_step2_body",
                "Select a blueprint [1-6], press [Space] to rotate 90 degrees, and left-click a green build slot to confirm placement.", "Escolha uma planta [1-6], pressione [Espaço] para girar 90 graus e clique esquerdo num ponto verde para confirmar.", "Escolha uma planta [1-6], prima [Espaço] para rodar 90 graus e clique esquerdo num ponto verde para confirmar.", "选择蓝图 [1-6]，按 [空格] 旋转 90°，左键点击绿色地块确认放置。", "Choisissez un plan [1-6], appuyez sur [Espace] pour pivoter de 90° et clic gauche sur une case verte.", "Wählen Sie einen Bauplan [1-6], drehen Sie mit [Leertaste] um 90° und bestätigen Sie per Linksklick.", "اختر مخططًا [1-6]، اضغط [مسافة] للتدوير 90°، وانقر يسارًا على موقع أخضر للتأكيد.");
            Add(d, "base_build.tut_step2_title",
                "STEP 2/5 - PLACE YOUR FIRST STRUCTURE", "PASSO 2/5 - POSICIONAR PRIMEIRA ESTRUTURA", "PASSO 2/5 - POSICIONAR PRIMEIRA ESTRUTURA", "步骤 2/5 - 放置第一座建筑", "ÉTAPE 2/5 - PLACER VOTRE PREMIER BÂTIMENT", "SCHRITT 2/5 - ERSTES GEBÄUDE PLATZIEREN", "الخطوة 2/5 - ضع أول مبنى لك");
            Add(d, "base_build.tut_step3_body",
                "Switch to the MOVE (FREE) tab to relocate any constructed building at zero cost and optimize your colony layout.", "Troque para a aba MOVER (GRÁTIS) para realocar qualquer estrutura sem custo e otimizar o traçado da colônia.", "Mude para o separador MOVER (GRÁTIS) para realocar qualquer estrutura sem custo e otimizar a colónia.", "切换到“移动（免费）”标签页，可零成本重新布置任意已建建筑。", "Passez à l'onglet DÉPLACER (GRATUIT) pour replacer vos bâtiments sans coût.", "Wechseln Sie zum Reiter VERSCHIEBEN (FREI), um Gebäude kostenlos umzusetzen.", "انتقل إلى تبويب نقل (مجاني) لإعادة وضع أي مبنى دون تكلفة.");
            Add(d, "base_build.tut_step3_title",
                "STEP 3/5 - MOVE & REORGANIZE FOR FREE", "PASSO 3/5 - MOVER E REORGANIZAR GRÁTIS", "PASSO 3/5 - MOVER E REORGANIZAR GRÁTIS", "步骤 3/5 - 免费移动与重新布局", "ÉTAPE 3/5 - DÉPLACER ET RÉORGANISER GRATUITEMENT", "SCHRITT 3/5 - KOSTENLOS UMSETZEN & ORDNEN", "الخطوة 3/5 - النقل وإعادة التنظيم مجانًا");
            Add(d, "base_build.tut_step4_body",
                "Use UPGRADE MODULE or Colony Upgrade to boost passive SOB, Metals, Minerals, and Empire production bonuses.", "Use EVOLUIR MÓDULO ou Evoluir Colônia para ampliar renda passiva de SOB, Metais, Minerais e bônus de Império.", "Use MELHORAR MÓDULO ou Melhorar Colónia para ampliar o rendimento passivo de SOB, Metais, Minerais e bónus de Império.", "使用“升级模块”或“升级殖民地”来提升主权币、金属、矿物被动收益与帝国加成。", "Utilisez AMÉLIORER MODULE pour accroître vos revenus passifs de SOB, métaux, minéraux et bonus d'empire.", "Nutzen Sie MODUL AUSBAUEN, um passives SOB-, Metall-, Mineralieneinkommen und Imperiumsboni zu steigern.", "استخدم ترقية الوحدة لزيادة الدخل السلبي من SOB والفلزات والمعادن ومكافآت الإمبراطورية.");
            Add(d, "base_build.tut_step4_title",
                "STEP 4/5 - UPGRADE COLONY & MODULES", "PASSO 4/5 - EVOLUIR COLÔNIA E MÓDULOS", "PASSO 4/5 - MELHORAR COLÓNIA E MÓDULOS", "步骤 4/5 - 升级殖民地与模块", "ÉTAPE 4/5 - AMÉLIORER COLONIE ET MODULES", "SCHRITT 4/5 - KOLONIE & MODULE AUSBAUEN", "الخطوة 4/5 - ترقية المستعمرة والوحدات");
            Add(d, "base_build.tut_step5_body",
                "Use DEMOLISH (50%) when you need space and refund resources, then collect tributes and watch for Archon sieges.", "Use DEMOLIR (50%) quando precisar de espaço e reembolso, depois colete tributos e fique atento aos cercos Arcondes.", "Use DEMOLIR (50%) quando precisar de espaço e reembolso, depois recolha tributos e vigie cercos Arcondes.", "需要腾出空间时使用“拆除（50%）”回收资源，记得定期收取贡品并防备执政官围城。", "Utilisez DÉMOLIR (50 %) pour libérer de l'espace et récupérer des ressources, puis récoltez les tributs et surveillez les sièges.", "Nutzen Sie ABREISSEN (50 %) für Platz und Rückerstattung, sammeln Sie Tribute ein und achten Sie auf Belagerungen.", "استخدم هدم (50%) لتوفير المساحة واسترداد الموارد، ثم حصّل الجزية وراقب حصارات الأركون.");
            Add(d, "base_build.tut_step5_title",
                "STEP 5/5 - DEMOLISH & COLLECT TRIBUTES", "PASSO 5/5 - DEMOLIR E COLETAR TRIBUTOS", "PASSO 5/5 - DEMOLIR E RECOLHER TRIBUTOS", "步骤 5/5 - 拆除回收与收取贡品", "ÉTAPE 5/5 - DÉMOLIR ET RÉCOLTER LES TRIBUTS", "SCHRITT 5/5 - ABREISSEN & TRIBUTE SAMMELN", "الخطوة 5/5 - الهدم وتحصيل الجزية");
            Add(d, "base_build.upgrade_module_cta",
                "UPGRADE MODULE", "EVOLUIR MÓDULO", "MELHORAR MÓDULO", "升级模块", "AMÉLIORER MODULE", "MODUL AUSBAUEN", "ترقية الوحدة");
            Add(d, "base_build.upgrade_module_lv_fmt",
                "UPGRADE TO LV.{0}", "EVOLUIR P/ NV.{0}", "MELHORAR P/ NV.{0}", "升至 {0} 级", "PASSER NIV.{0}", "AUF ST.{0}", "ترقية لمستوى {0}");
            Add(d, "base_build.wallet_metals_fmt",
                "{0} Metals", "{0} Metais", "{0} Metais", "{0} 金属", "{0} métaux", "{0} Metalle", "{0} فلزات");
            Add(d, "base_build.wallet_minerals_fmt",
                "{0} Minerals", "{0} Minerais", "{0} Minerais", "{0} 矿物", "{0} minéraux", "{0} Mineralien", "{0} معادن");

            // =========================================================================
            // SERVER & GAMEPLAY ERROR CODES (err.*) (35)
            // =========================================================================
            Add(d, "err.account_mismatch",
                "Account does not match the authenticated session.", "A conta não corresponde à sessão autenticada.", "A conta não corresponde à sessão autenticada.", "账号与当前登录会话不匹配。", "Le compte ne correspond pas à la session authentifiée.", "Das Konto stimmt nicht mit der angemeldeten Sitzung überein.", "الحساب لا يتطابق مع الجلسة المصادق عليها.");
            Add(d, "err.battle_account_mismatch",
                "This battle session does not belong to your account.", "Esta sessão de batalha não pertence à sua conta.", "Esta sessão de batalha não pertence à sua conta.", "该战斗会话不属于你的账号。", "Cette session de bataille n'appartient pas à votre compte.", "Diese Kampfsitzung gehört nicht zu Ihrem Konto.", "جلسة المعركة هذه لا تنتمي إلى حسابك.");
            Add(d, "err.battle_already_reported",
                "This battle result has already been submitted.", "Este resultado de batalha já foi registrado.", "Este resultado de batalha já foi registado.", "此战斗结果已被上报。", "Ce résultat de bataille a déjà été enregistré.", "Dieses Kampfergebnis wurde bereits gemeldet.", "تم إرسال نتيجة هذه المعركة بالفعل.");
            Add(d, "err.battle_id_required",
                "A valid battle session ID is required.", "É obrigatório informar um identificador de batalha válido.", "É obrigatório indicar um identificador de batalha válido.", "需要提供有效的战斗会话编号。", "Un identifiant de session de bataille valide est requis.", "Eine gültige Kampfsitzungs-ID ist erforderlich.", "مطلوب معرّف جلسة معركة صالح.");
            Add(d, "err.battle_kind_mismatch",
                "Battle session does not match the expected battle type.", "A sessão de batalha não corresponde ao tipo de batalha esperado.", "A sessão de batalha não corresponde ao tipo de batalha esperado.", "战斗会话与预期的战斗类型不匹配。", "La session de bataille ne correspond pas au type attendu.", "Die Kampfsitzung entspricht nicht dem erwarteten Kampftyp.", "جلسة المعركة لا تتطابق مع نوع المعركة المتوقع.");
            Add(d, "err.battle_not_found",
                "Battle session invalid or expired.", "Sessão de batalha inválida ou expirada.", "Sessão de batalha inválida ou expirada.", "战斗会话无效或已过期。", "Session de bataille invalide ou expirée.", "Kampfsitzung ungültig oder abgelaufen.", "جلسة المعركة غير صالحة أو منتهية.");
            Add(d, "err.battle_planet_mismatch",
                "Battle session does not match the target planet.", "A sessão de batalha não corresponde ao planeta informado.", "A sessão de batalha não corresponde ao planeta indicado.", "战斗会话与目标星球不匹配。", "La session de bataille ne correspond pas à la planète cible.", "Die Kampfsitzung stimmt nicht mit dem Zielplaneten überein.", "جلسة المعركة لا تتطابق مع الكوكب المستهدف.");
            Add(d, "err.battle_too_fast",
                "Minimum battle duration was not met.", "Duração mínima de batalha não atingida.", "Duração mínima de batalha não atingida.", "未达到最短战斗时长要求。", "La durée minimale de la bataille n'a pas été atteinte.", "Die Mindestkampfdauer wurde nicht erreicht.", "لم يتم بلوغ الحد الأدنى لمدة المعركة.");
            Add(d, "err.cannot_afford",
                "Insufficient resources for this colony upgrade.", "Recursos insuficientes para evoluir a colônia.", "Recursos insuficientes para melhorar a colónia.", "资源不足，无法升级该殖民地。", "Ressources insuffisantes pour améliorer cette colonie.", "Nicht genug Ressourcen für diesen Kolonieausbau.", "الموارد غير كافية لترقية هذه المستعمرة.");
            Add(d, "err.colony_level_too_low",
                "Colony level is too low for a siege.", "O nível da colônia é baixo demais para sofrer cerco.", "O nível da colónia é demasiado baixo para sofrer cerco.", "殖民地等级过低，无法触发围城。", "Le niveau de la colonie est trop bas pour un siège.", "Die Koloniestufe ist zu niedrig für eine Belagerung.", "مستوى المستعمرة منخفض جدًا لحدوث حصار.");
            Add(d, "err.colony_not_founded",
                "Conquer and found this colony first.", "Conquiste e funde esta colônia primeiro.", "Conquiste e funde esta colónia primeiro.", "请先征服并建立此殖民地。", "Conquérez et fondez d'abord cette colonie.", "Erobern und gründen Sie diese Kolonie zuerst.", "افتح هذه المستعمرة وأسسها أولًا.");
            Add(d, "err.conquest_not_ready",
                "Clear orbit and win the conquest battle before founding the colony.", "Limpe a órbita e vença a batalha de conquista antes de fundar a colônia.", "Limpe a órbita e vença a batalha de conquista antes de fundar a colónia.", "建立殖民地前请先肃清轨道并赢得征服战。", "Libérez l'orbite et remportez la conquête avant de fonder la colonie.", "Sichern Sie den Orbit und gewinnen Sie die Eroberung vor der Koloniegründung.", "طهّر المدار واربح معركة الفتح قبل تأسيس المستعمرة.");
            Add(d, "err.forbidden_internal_route",
                "This route is restricted to internal server services.", "Esta rota é restrita a serviços internos do servidor.", "Esta rota está restrita a serviços internos do servidor.", "此接口仅限服务器内部服务调用。", "Cette route est réservée aux services internes du serveur.", "Diese Route ist internen Serverdiensten vorbehalten.", "هذا المسار مقصور على خدمات الخادم الداخلية.");
            Add(d, "err.insufficient_metals",
                "Insufficient metal.", "Metal insuficiente.", "Metal insuficiente.", "金属不足。", "Métal insuffisant.", "Nicht genug Metall.", "الفلزات غير كافية.");
            Add(d, "err.internal_error",
                "Internal server error. Please try again shortly.", "Erro interno do servidor. Tente novamente em instantes.", "Erro interno do servidor. Tente novamente em breve.", "服务器内部错误，请稍后重试。", "Erreur interne du serveur. Veuillez réessayer sous peu.", "Interner Serverfehler. Bitte versuchen Sie es gleich erneut.", "خطأ داخلي في الخادم. يرجى المحاولة بعد قليل.");
            Add(d, "err.invalid_battle_id",
                "Invalid battle identifier.", "Identificador de batalha inválido.", "Identificador de batalha inválido.", "战斗编号无效。", "Identifiant de bataille invalide.", "Ungültige Kampf-ID.", "معرّف المعركة غير صالح.");
            Add(d, "err.invalid_battle_kind",
                "Invalid battle type (use ground or siege).", "Tipo de batalha inválido (use ground ou siege).", "Tipo de batalha inválido (use ground ou siege).", "无效的战斗类型（请使用 ground 或 siege）。", "Type de bataille invalide (utilisez ground ou siege).", "Ungültiger Kampftyp (ground oder siege verwenden).", "نوع معركة غير صالح (استخدم ground أو siege).");
            Add(d, "err.invalid_siege_duration",
                "Siege duration must be between 60 and 604800 seconds.", "A duração do cerco deve estar entre 60 e 604800 segundos.", "A duração do cerco deve estar entre 60 e 604800 segundos.", "围城持续时间须在 60 至 604800 秒之间。", "La durée du siège doit être comprise entre 60 et 604800 secondes.", "Die Belagerungsdauer muss zwischen 60 und 604800 Sekunden liegen.", "يجب أن تتراوح مدة الحصار بين 60 و604800 ثانية.");
            Add(d, "err.invalid_siege_strength",
                "Siege strength must be an integer between 1 and 5.", "A força do cerco deve ser um número inteiro entre 1 e 5.", "A força do cerco deve ser um número inteiro entre 1 e 5.", "围城强度须为 1 至 5 之间的整数。", "La force du siège doit être un entier entre 1 et 5.", "Die Belagerungsstärke muss eine ganze Zahl zwischen 1 und 5 sein.", "يجب أن تكون قوة الحصار عددًا صحيحًا بين 1 و5.");
            Add(d, "err.invalid_tile_coords",
                "Invalid base coordinates. Provide finite numbers.", "Coordenadas inválidas. Informe números finitos.", "Coordenadas inválidas. Indique números finitos.", "基地坐标无效，请提供有效数值。", "Coordonnées invalides. Indiquez des nombres finis.", "Ungültige Basiskoordinaten. Geben Sie endliche Zahlen an.", "إحداثيات القاعدة غير صالحة. أدخل أرقامًا صحيحة.");
            Add(d, "err.invalid_wallet",
                "Invalid wallet values sent in request.", "Valores de carteira inválidos enviados na requisição.", "Valores de carteira inválidos enviados no pedido.", "请求中的钱包数值无效。", "Valeurs de portefeuille invalides dans la requête.", "Ungültige Kontostandswerte in der Anfrage.", "قيم المحفظة المرسلة غير صالحة.");
            Add(d, "err.level_required",
                "Hero level is too low for this planet.", "Nível do herói insuficiente para este planeta.", "Nível do herói insuficiente para este planeta.", "英雄等级不足，无法进入此星球。", "Niveau de héros insuffisant pour cette planète.", "Heldenstufe zu niedrig für diesen Planeten.", "مستوى البطل منخفض جدًا لهذا الكوكب.");
            Add(d, "err.max_level_reached",
                "Colony has already reached the maximum level.", "A colônia já está no nível máximo.", "A colónia já atingiu o nível máximo.", "殖民地已达到最高等级。", "La colonie a déjà atteint le niveau maximum.", "Die Kolonie hat bereits die Maximalstufe erreicht.", "بلغت المستعمرة المستوى الأقصى بالفعل.");
            Add(d, "err.method_not_allowed",
                "HTTP method not allowed for this route.", "Método HTTP não permitido para esta rota.", "Método HTTP não permitido para esta rota.", "此接口不支持该 HTTP 方法。", "Méthode HTTP non autorisée pour cette route.", "HTTP-Methode für diese Route nicht zulässig.", "طريقة HTTP غير مسموح بها لهذا المسار.");
            Add(d, "err.not_found",
                "Conquest route not found.", "Rota de conquista não encontrada.", "Rota de conquista não encontrada.", "未找到该征服接口路径。", "Route de conquête introuvable.", "Eroberungsroute nicht gefunden.", "مسار الفتح غير موجود.");
            Add(d, "err.orbit_not_cleared",
                "Break the orbital blockade before launching the ground battle.", "Rompa o bloqueio orbital antes de iniciar a batalha terrestre.", "Rompa o bloqueio orbital antes de iniciar a batalha terrestre.", "发动地面战前请先突破轨道封锁。", "Brisez le blocus orbital avant de lancer la bataille terrestre.", "Brechen Sie die orbitale Blockade vor der Bodenschlacht.", "اكسر الحصار المداري قبل بدء المعركة البرية.");
            Add(d, "err.origin_planet_locked",
                "Khar-Dûn is your homeworld and cannot be conquered or colonized.", "Khar-Dûn é o planeta de origem e não pode ser conquistado ou colonizado.", "Khar-Dûn é o planeta de origem e não pode ser conquistado ou colonizado.", "哈尔-杜恩是你的母星，无法被征服或殖民。", "Khar-Dûn est votre monde natal et ne peut être conquis ni colonisé.", "Khar-Dûn ist Ihre Heimatwelt und kann nicht erobert oder kolonisiert werden.", "خار-دون هو كوكبك الأم ولا يمكن فتحه أو استعماره.");
            Add(d, "err.planet_not_found",
                "Planet not found in the conquest catalog.", "Planeta não encontrado no catálogo de conquista.", "Planeta não encontrado no catálogo de conquista.", "征服目录中未找到该星球。", "Planète introuvable dans le catalogue de conquête.", "Planet im Eroberungskatalog nicht gefunden.", "لم يُعثر على الكوكب في دليل الفتح.");
            Add(d, "err.rate_limited",
                "Too many conquest requests. Please wait a moment.", "Muitas requisições de conquista. Aguarde um instante.", "Demasiados pedidos de conquista. Aguarde um instante.", "征服请求过于频繁，请稍候再试。", "Trop de requêtes de conquête. Veuillez patienter.", "Zu viele Eroberungsanfragen. Bitte kurz warten.", "طلبات فتح كثيرة جدًا. يرجى الانتظار قليلًا.");
            Add(d, "err.rts_not_supported",
                "This planet does not support planetary RTS conquest battles.", "Este planeta não suporta batalha RTS de conquista planetária.", "Este planeta não suporta batalha RTS de conquista planetária.", "此星球不支持行星 RTS 征服战斗。", "Cette planète ne prend pas en charge la bataille RTS de conquête.", "Dieser Planet unterstützt keine RTS-Eroberungsschlachten.", "هذا الكوكب لا يدعم معارك الفتح الاستراتيجية.");
            Add(d, "err.siege_already_active",
                "A siege is already active on this planet.", "Já existe um cerco ativo neste planeta.", "Já existe um cerco ativo neste planeta.", "该星球当前已存在活跃围城。", "Un siège est déjà actif sur cette planète.", "Auf diesem Planeten läuft bereits eine Belagerung.", "يوجد حصار نشط بالفعل على هذا الكوكب.");
            Add(d, "err.siege_cooldown",
                "Siege cooldown is active for this colony. Please wait.", "Esta colônia está em recarga de cerco. Aguarde.", "Esta colónia está em recarga de cerco. Aguarde.", "此殖民地处于围城冷却期，请稍候。", "Délai de siège actif pour cette colonie. Veuillez patienter.", "Belagerungsabklingzeit für diese Kolonie aktiv. Bitte warten.", "تهدئة الحصار نشطة لهذه المستعمرة. يرجى الانتظار.");
            Add(d, "err.siege_not_active",
                "There is no active siege on this planet.", "Não há cerco ativo neste planeta.", "Não há cerco ativo neste planeta.", "此星球当前没有活跃围城。", "Il n'y a aucun siège actif sur cette planète.", "Auf diesem Planeten läuft keine aktive Belagerung.", "لا يوجد حصار نشط على هذا الكوكب.");
            Add(d, "err.unauthorized",
                "Authentication required. Please sign in again.", "Autenticação obrigatória. Faça login novamente.", "Autenticação obrigatória. Inicie sessão novamente.", "需要身份验证，请重新登录。", "Authentification requise. Veuillez vous reconnecter.", "Authentifizierung erforderlich. Bitte melden Sie sich erneut an.", "يلزم تسجيل الدخول. يرجى المصادقة مجددًا.");
            Add(d, "err.wallet_required",
                "Wallet balances are required to validate this upgrade.", "Informe os saldos atuais da carteira para validar a evolução.", "Indique os saldos atuais da carteira para validar a melhoria.", "需要提供当前钱包余额以校验升级。", "Les soldes du portefeuille sont requis pour valider l'amélioration.", "Kontostände sind zur Prüfung dieses Ausbaus erforderlich.", "أرصدة المحفظة مطلوبة للتحقق من هذه الترقية.");

            // =========================================================================
            // TERRA NOVA HUD & RTS TUTORIAL (tn.*) (75)
            // =========================================================================
            Add(d, "tn.hud.archon_citadel",
                "ARCHON CITADEL", "CIDADELA ARCONDE", "CIDADELA ARCONDE", "执政官堡垒", "CITADELLE ARCHONTE", "ARCHON-ZITADELLE", "قلعة الأركون");
            Add(d, "tn.hud.attack_base",
                "Attack Base", "Atacar Base", "Atacar Base", "攻击基地", "Attaquer base", "Basis angreifen", "مهاجمة القاعدة");
            Add(d, "tn.hud.battle_started",
                "[RTS] BATTLE STARTED!", "[RTS] BATALHA RTS INICIADA!", "[RTS] BATALHA RTS INICIADA!", "[RTS] 战斗开始！", "[RTS] BATAILLE LANCÉE !", "[RTS] SCHLACHT BEGONNEN!", "[RTS] بدأت المعركة!");
            Add(d, "tn.hud.battle_started_body",
                "Your squads are engaged! Move Heroes freely (WASD), build Supply Pylons to expand your cap, use Organic Matter for living troops, and destroy the Archon Citadel to conquer Terra Nova.", "Seus esquadrões entraram em combate! Mova os Heróis livremente (WASD), construa Pilares de Suprimento para ampliar o limite, use Matéria Orgânica em tropas vivas e destrua a Cidadela Arconde para conquistar Terra Nova.", "Os seus esquadrões entraram em combate! Mova os Heróis livremente (WASD), construa Pilares de Suprimento para ampliar o limite, use Matéria Orgânica em tropas vivas e destrua a Cidadela Arconde para conquistar Terra Nova.", "你的小队已投入战斗！自由移动英雄（WASD），建造补给塔提高上限，使用有机质训练生物兵种，并摧毁执政官堡垒以征服新地球。", "Vos escouades sont engagées ! Déplacez vos héros librement (WASD), construisez des pylônes de ravitaillement pour augmenter votre limite, utilisez la matière organique pour les troupes vivantes et détruisez la citadelle Archonte pour conquérir Terra Nova.", "Ihre Trupps kämpfen! Bewegen Sie Helden frei (WASD), bauen Sie Versorgungspylone für ein höheres Limit, nutzen Sie Organik für lebende Truppen und zerstören Sie die Archon-Zitadelle, um Terra Nova zu erobern.", "اشتبكت فرقك! حرّك الأبطال بحرية (WASD)، وابنِ أعمدة الإمداد لتوسيع الحد، واستخدم المادة العضوية للوحدات الحية، ودمّر قلعة الأركون لفتح تيرا نوفا.");
            Add(d, "tn.hud.battle_started_goal",
                "Goal: Destroy the Archon Citadel (NE)", "Objetivo: Destruir a Cidadela Arconde (NE)", "Objetivo: Destruir a Cidadela Arconde (NE)", "目标：摧毁执政官堡垒（东北）", "Objectif : détruire la citadelle Archonte (NE)", "Ziel: Archon-Zitadelle zerstören (NO)", "الهدف: تدمير قلعة الأركون (شمال شرق)");
            Add(d, "tn.hud.build_barracks",
                "Barracks (150)", "Quartel (150)", "Quartel (150)", "兵营 (150)", "Caserne (150)", "Kaserne (150)", "ثكنة (150)");
            Add(d, "tn.hud.build_forge",
                "Forge (150)", "Forja (150)", "Forja (150)", "锻炉 (150)", "Forge (150)", "Schmiede (150)", "مسبك (150)");
            Add(d, "tn.hud.build_main",
                "Base (400)", "Base/Exp. (400)", "Base/Exp. (400)", "基地 (400)", "Base (400)", "Basis (400)", "قاعدة (400)");
            Add(d, "tn.hud.build_refinery",
                "Refinery (160)", "Refinaria (160)", "Refinaria (160)", "精炼厂 (160)", "Raffinerie (160)", "Raffinerie (160)", "مصفاة (160)");
            Add(d, "tn.hud.build_supply",
                "Supply Pylon +8 (100)", "Pilar Supr. +8 (100)", "Pilar Supr. +8 (100)", "补给塔 +8 (100)", "Pylône +8 (100)", "Vers.-Pylon +8 (100)", "عمود إمداد +8 (100)");
            Add(d, "tn.hud.build_tower",
                "Tower (120)", "Torre (120)", "Torre (120)", "防御塔 (120)", "Tour (120)", "Turm (120)", "برج (120)");
            Add(d, "tn.hud.destroyed",
                "DESTROYED!", "DESTRUÍDA!", "DESTRUÍDA!", "已摧毁！", "DÉTRUITE !", "ZERSTÖRT!", "مدمرة!");
            Add(d, "tn.hud.enemy_base_fmt",
                "ENEMY BASE | {0}", "BASE INIMIGA | {0}", "BASE INIMIGA | {0}", "敌方基地 | {0}", "BASE ENNEMIE | {0}", "FEINDBASIS | {0}", "قاعدة العدو | {0}");
            Add(d, "tn.hud.follow_hero",
                "Follow Hero", "Seguir Herói", "Seguir Herói", "跟随英雄", "Suivre héros", "Held folgen", "مرافقة البطل");
            Add(d, "tn.hud.miner",
                "Miner", "Minerador", "Mineiro", "采矿机", "Mineur", "Bergarbeiter", "عامل منجم");
            Add(d, "tn.hud.place_base",
                "Place Base", "Colocar Base", "Colocar Base", "放置基地", "Placer base", "Basis setzen", "وضع القاعدة");
            Add(d, "tn.hud.replay_tut",
                "Replay Tutorial", "Rever Tutorial", "Rever Tutorial", "重看教程", "Revoir tutoriel", "Tutorial neu", "إعادة الشرح");
            Add(d, "tn.hud.skip",
                "Skip", "Pular", "Ignorar", "跳过", "Passer", "Überspr.", "تخطي");
            Add(d, "tn.hud.soldier",
                "Soldier", "Soldado", "Soldado", "士兵", "Soldat", "Soldat", "جندي");
            Add(d, "tn.objective_prefix",
                "[OBJECTIVE] ", "[OBJETIVO] ", "[OBJETIVO] ", "[目标] ", "[OBJECTIF] ", "[ZIEL] ", "[الهدف] ");
            Add(d, "tn.tut.done.instruction",
                "Destroy the Archon Citadel to conquer Terra Nova and unlock Colonization Mode! {0}", "Destrua a Cidadela Arconde para conquistar Terra Nova e liberar o Modo Colonização! {0}", "Destrua a Cidadela Arconde para conquistar Terra Nova e desbloquear o Modo Colonização! {0}", "摧毁执政官堡垒以征服新地球并解锁殖民模式！{0}", "Détruisez la citadelle Archonte pour conquérir Terra Nova et débloquer le mode colonisation ! {0}", "Zerstören Sie die Archon-Zitadelle, um Terra Nova zu erobern und die Kolonisierung freizuschalten! {0}", "دمّر قلعة الأركون لفتح تيرا نوفا وإتاحة وضع الاستعمار! {0}");
            Add(d, "tn.tut.done.tip",
                "Summary: [B] Build, [.] Idle collector, F1-F3 and Q/E/R/F Heroes, [V] WASD, and [G] Guard (+45% DR).", "Resumo: [B] Construir, [.] Coletor ocioso, F1-F3 e Q/E/R/F Heróis, [V] WASD e [G] Defesa (+45% RD).", "Resumo: [B] Construir, [.] Coletor ocioso, F1-F3 e Q/E/R/F Heróis, [V] WASD e [G] Defesa (+45% RD).", "摘要：[B] 建造，[.] 空闲工人，F1-F3 与 Q/E/R/F 英雄，[V] WASD，[G] 防御 (+45% 减伤)。", "Résumé : [B] Construire, [.] Inactif, F1-F3 et Q/E/R/F Héros, [V] WASD, [G] Garde (+45 % RD).", "Kurzinfo: [B] Bauen, [.] Untätig, F1-F3 & Q/E/R/F Helden, [V] WASD, [G] Wache (+45 % SR).", "ملخص: [B] بناء، [.] خامل، F1-F3 وQ/E/R/F للأبطال، [V] WASD، [G] دفاع (+45%).");
            Add(d, "tn.tut.done.title",
                "RTS BATTLE ACTIVE - CONQUER TERRA NOVA", "BATALHA RTS ATIVA - CONQUISTE TERRA NOVA", "BATALHA RTS ATIVA - CONQUISTE TERRA NOVA", "RTS 战斗已开启——征服新地球", "BATAILLE RTS ACTIVE - CONQUÉREZ TERRA NOVA", "RTS-SCHLACHT AKTIV - TERRA NOVA EROBERN", "المعركة نشطة - افتح تيرا نوفا");
            Add(d, "tn.tut.prog.attack_ok",
                "Attack sent [OK]", "Ataque enviado [OK]", "Ataque enviado [OK]", "攻击已下达 [OK]", "Attaque envoyée [OK]", "Angriff gesendet [OK]", "تم إرسال الهجوم [OK]");
            Add(d, "tn.tut.prog.attack_pending",
                "Waiting for Attack Base order", "Aguardando ordem Atacar Base", "A aguardar ordem Atacar Base", "等待“攻击基地”命令", "En attente de l'ordre Attaquer base", "Warte auf Befehl Basis angreifen", "بانتظار أمر مهاجمة القاعدة");
            Add(d, "tn.tut.prog.base_ok",
                "Main Base [OK]", "Base Principal [OK]", "Base Principal [OK]", "主基地 [OK]", "Base principale [OK]", "Hauptbasis [OK]", "القاعدة الرئيسية [OK]");
            Add(d, "tn.tut.prog.base_pending",
                "Main Base: 0/1", "Base Principal: 0/1", "Base Principal: 0/1", "主基地：0/1", "Base principale : 0/1", "Hauptbasis: 0/1", "القاعدة الرئيسية: 0/1");
            Add(d, "tn.tut.prog.crystal_ok",
                "Crystal [OK]", "Cristal [OK]", "Cristal [OK]", "水晶 [OK]", "Cristal [OK]", "Kristall [OK]", "بلور [OK]");
            Add(d, "tn.tut.prog.crystal_pending",
                "Crystal ...", "Cristal ...", "Cristal ...", "水晶 ...", "Cristal ...", "Kristall ...", "بلور ...");
            Add(d, "tn.tut.prog.live_battle",
                "Live RTS battle!", "Batalha RTS ao vivo!", "Batalha RTS ao vivo!", "实时 RTS 战斗！", "Bataille RTS en direct !", "Live-RTS-Schlacht!", "معركة حية الآن!");
            Add(d, "tn.tut.prog.metal_ok",
                "Metal [OK]", "Metal [OK]", "Metal [OK]", "金属 [OK]", "Métal [OK]", "Metall [OK]", "فلز [OK]");
            Add(d, "tn.tut.prog.metal_pending",
                "Metal ...", "Metal ...", "Metal ...", "金属 ...", "Métal ...", "Metall ...", "فلز ...");
            Add(d, "tn.tut.prog.miner_count",
                "Miner {0}/1", "Minerador {0}/1", "Mineiro {0}/1", "采矿机 {0}/1", "Mineur {0}/1", "Bergarbeiter {0}/1", "عامل منجم {0}/1");
            Add(d, "tn.tut.prog.miner_ok",
                "Miner [OK]", "Minerador [OK]", "Mineiro [OK]", "采矿机 [OK]", "Mineur [OK]", "Bergarbeiter [OK]", "عامل منجم [OK]");
            Add(d, "tn.tut.prog.miner_queued",
                "Miner (queued {0})", "Minerador (fila {0})", "Mineiro (fila {0})", "采矿机（队列 {0}）", "Mineur (file {0})", "Bergarbeiter (Schlange {0})", "عامل منجم (صف {0})");
            Add(d, "tn.tut.prog.organic_ok",
                "Organic [OK]", "Orgânica [OK]", "Orgânica [OK]", "有机物 [OK]", "Organique [OK]", "Organik [OK]", "عضوي [OK]");
            Add(d, "tn.tut.prog.organic_pending",
                "Organic ...", "Orgânica ...", "Orgânica ...", "有机物 ...", "Organique ...", "Organik ...", "عضوي ...");
            Add(d, "tn.tut.prog.soldier_count",
                "Soldiers: {0}/1", "Soldados: {0}/1", "Soldados: {0}/1", "士兵：{0}/1", "Soldats : {0}/1", "Soldaten: {0}/1", "الجنود: {0}/1");
            Add(d, "tn.tut.prog.soldier_ok",
                "Soldier ready [OK]", "Soldado pronto [OK]", "Soldado pronto [OK]", "士兵就绪 [OK]", "Soldat prêt [OK]", "Soldat bereit [OK]", "الجندي جاهز [OK]");
            Add(d, "tn.tut.step1.instruction",
                "Click [B] -> Citadel (or the Place Base button) to position your Main Base using the ghost preview; your collector will build it. {0}", "Clique em [B] -> Cidadela (ou no botão Colocar Base) para posicionar sua Base Principal com o fantasma de encaixe; seu coletor construirá a estrutura. {0}", "Clique em [B] -> Cidadela (ou no botão Colocar Base) para posicionar a sua Base Principal; o coletor construirá a estrutura. {0}", "点击 [B] -> 堡垒（或“放置基地”按钮），通过虚影预览放置主基地；工人会自动建造。{0}", "Cliquez sur [B] -> Citadelle (ou Placer base) pour positionner votre base principale ; votre ouvrier la construira. {0}", "Klicken Sie [B] -> Zitadelle (oder Basis setzen), um Ihre Hauptbasis zu platzieren; ein Sammler baut sie. {0}", "انقر [B] -> القلعة (أو زر وضع القاعدة) لوضع قاعدتك الرئيسية؛ سيقوم العامل ببنائها. {0}");
            Add(d, "tn.tut.step1.tip",
                "Tip: non-dropoff structures require at least 2.5 tiles of clearance from resource veins.", "Dica: estruturas que não são depósito exigem pelo menos 2,5 células de distância dos veios.", "Dica: estruturas que não são depósito exigem pelo menos 2,5 células de distância dos veios.", "提示：非仓库建筑与矿脉之间须至少保留 2.5 格间距。", "Astuce : les bâtiments hors dépôt exigent au moins 2,5 cases de distance des filons.", "Tipp: Nicht-Lagergebäude benötigen mindestens 2,5 Felder Abstand zu Rohstoffadern.", "نصيحة: تتطلب المباني غير المخزنية مسافة 2.5 خانة على الأقل عن عروق الموارد.");
            Add(d, "tn.tut.step1.title",
                "STEP 1/4 - PLACE MAIN BASE", "PASSO 1/4 - COLOCAR BASE PRINCIPAL", "PASSO 1/4 - COLOCAR BASE PRINCIPAL", "步骤 1/4 - 放置主基地", "ÉTAPE 1/4 - PLACER LA BASE PRINCIPALE", "SCHRITT 1/4 - HAUPTBASIS PLATZIEREN", "الخطوة 1/4 - ضع القاعدة الرئيسية");
            Add(d, "tn.tut.step2.instruction",
                "Gather Crystal, Metal, and Organic Matter with the 3 collectors (Miner, Drone, and Golem). Right-click veins, press [.] for an idle collector, and click Miner. {0}", "Colete Cristal, Metal e Matéria Orgânica com os 3 coletores (Minerador, Drone e Golem). Clique direito nos veios, use [.] para coletor ocioso e clique em Minerador. {0}", "Recolha Cristal, Metal e Matéria Orgânica com os 3 coletores (Mineiro, Drone e Golem). Clique direito nos veios, use [.] para ocioso e clique em Mineiro. {0}", "使用 3 种采集者（采矿机、无人机、魔像）采集水晶、金属与有机物。右键矿脉，按 [.] 找空闲工人。{0}", "Récoltez cristal, métal et matière organique avec vos 3 récolteurs. Clic droit sur les filons et [.] pour un ouvrier inactif. {0}", "Sammeln Sie Kristall, Metall und Organik mit den 3 Sammlern. Rechtsklick auf Adern und [.] für untätige Sammler. {0}", "اجمع البلورات والفلزات والمادة العضوية بالحاصدات الثلاث. انقر يمينًا على العروق واضغط [.] للعامل الخامل. {0}");
            Add(d, "tn.tut.step2.tip",
                "Tip: above 50 and 80 supply, Upkeep reduces gathering income.", "Dica: acima de 50 e 80 de suprimento a Manutenção reduz a renda de coleta.", "Dica: acima de 50 e 80 de suprimento a Manutenção reduz o rendimento de recolha.", "提示：补给超过 50 和 80 后，维护费会降低采集收益。", "Astuce : au-delà de 50 et 80 de ravitaillement, l'entretien réduit les revenus.", "Tipp: Über 50 und 80 Versorgung senkt der Unterhalt das Sammeleinkommen.", "نصيحة: فوق 50 و80 إمداد، تقلل تكاليف الصيانة دخل الجمع.");
            Add(d, "tn.tut.step2.title",
                "STEP 2/4 - GATHER RESOURCES", "PASSO 2/4 - COLHER RECURSOS", "PASSO 2/4 - RECOLHER RECURSOS", "步骤 2/4 - 采集资源", "ÉTAPE 2/4 - RÉCOLTER DES RESSOURCES", "SCHRITT 2/4 - RESSOURCEN SAMMELN", "الخطوة 2/4 - جمع الموارد");
            Add(d, "tn.tut.step3.instruction",
                "Use Barracks, Sanctum, and Hangar within your Supply cap. Click Soldier (or use the Barracks queue) to recruit troops. {0}", "Use Quartel, Santuário e Hangar respeitando o limite de Suprimento. Clique em Soldado (ou use a fila do Quartel) para recrutar tropas. {0}", "Use Quartel, Santuário e Hangar respeitando o limite de Suprimento. Clique em Soldado (ou use a fila do Quartel) para recrutar tropas. {0}", "在补给上限内使用兵营、圣殿与机库。点击“士兵”（或兵营队列）招募部队。{0}", "Utilisez caserne, sanctuaire et hangar selon votre ravitaillement. Cliquez sur Soldat pour recruter. {0}", "Nutzen Sie Kaserne, Heiligtum und Hangar im Versorgungslimit. Klicken Sie auf Soldat zum Rekrutieren. {0}", "استخدم الثكنة والملاذ والحظيرة ضمن حد الإمداد. انقر على جندي لتجنيد القوات. {0}");
            Add(d, "tn.tut.step3.tip",
                "Tip: combine Ground, Air, and Cosmic layers (Hangar Lv.3+ and Tower Lv.4+) and check [T]/[Y].", "Dica: combine camadas Solo, Aérea e Cósmica (Hangar Nv.3+ e Torre Nv.4+) e use [T]/[Y].", "Dica: combine camadas Solo, Aérea e Cósmica (Hangar Nv.3+ e Torre Nv.4+) e use [T]/[Y].", "提示：搭配地面/空中/宇宙三层兵种（机库3级+、防御塔4级+），善用 [T]/[Y]。", "Astuce : combinez sol, air et cosmos (Hangar niv.3+, Tour niv.4+) et utilisez [T]/[Y].", "Tipp: Kombinieren Sie Boden, Luft und Kosmos (Hangar St.3+, Turm St.4+) mit [T]/[Y].", "نصيحة: ادمج الطبقات الأرضية والجوية والكونية (الحظيرة 3+ والبرج 4+) وتحقق من [T]/[Y].");
            Add(d, "tn.tut.step3.title",
                "STEP 3/4 - TRAIN SOLDIERS", "PASSO 3/4 - CRIAR SOLDADOS", "PASSO 3/4 - TREINAR SOLDADOS", "步骤 3/4 - 训练士兵", "ÉTAPE 3/4 - FORMER DES SOLDATS", "SCHRITT 3/4 - SOLDATEN AUSBILDEN", "الخطوة 3/4 - تدريب الجنود");
            Add(d, "tn.tut.step4.instruction",
                "Use Attack Base, Defend, or Follow Hero for your troops. On Heroes: F1-F3 selects, Q/E/R/F casts skills, [V] toggles free-move + camera follow, and [G] toggles Guard (+45% DR). {0}", "Use Atacar Base, Defender ou Seguir Herói para suas tropas. No Herói: F1-F3 seleciona, Q/E/R/F ativa habilidades, [V] alterna movimento livre + câmera e [G] ativa Defesa (+45% RD). {0}", "Use Atacar Base, Defender ou Seguir Herói para as suas tropas. No Herói: F1-F3 seleciona, Q/E/R/F ativa habilidades, [V] alterna movimento livre + câmara e [G] ativa Defesa (+45% RD). {0}", "使用“攻击基地”“防御”或“跟随英雄”指挥部队。英雄操作：F1-F3 选择，Q/E/R/F 施法，[V] 自由移动+跟随，[G] 防御姿态。{0}", "Utilisez Attaquer base, Défendre ou Suivre héros. Héros : F1-F3 sélection, Q/E/R/F sorts, [V] libre+caméra, [G] Garde (+45 % RD). {0}", "Nutzen Sie Basis angreifen, Verteidigen oder Held folgen. Helden: F1-F3 wählen, Q/E/R/F Zauber, [V] Frei+Kamera, [G] Wache (+45 % SR). {0}", "استخدم مهاجمة القاعدة أو الدفاع أو مرافقة البطل. للأبطال: F1-F3 للتحديد، Q/E/R/F للمهارات، [V] حركة حرة، [G] دفاع (+45%). {0}");
            Add(d, "tn.tut.step4.tip",
                "Tip: right-click unit skills for Autocast and use [O] for Orbital Strike.", "Dica: clique direito nas habilidades para Auto-Conjurar e use [O] para Ataque Orbital.", "Dica: clique direito nas habilidades para Auto-Conjurar e use [O] para Ataque Orbital.", "提示：右键单位技能开启自动施法，按 [O] 发动轨道打击。", "Astuce : clic droit sur les sorts pour le lancement auto et [O] pour la frappe orbitale.", "Tipp: Rechtsklick auf Fähigkeiten für Auto-Wirken und [O] für Orbitalschlag.", "نصيحة: انقر يمينًا على المهارات للإلقاء التلقائي واستخدم [O] للضربة المدارية.");
            Add(d, "tn.tut.step4.title",
                "STEP 4/4 - COMMAND AND FIGHT WITH HERO", "PASSO 4/4 - COMANDAR E LUTAR COM O HERÓI", "PASSO 4/4 - COMANDAR E LUTAR COM O HERÓI", "步骤 4/4 - 指挥部队并操控英雄", "ÉTAPE 4/4 - COMMANDER ET COMBATTRE", "SCHRITT 4/4 - BEFEHLIGEN & MIT HELD KÄMPFEN", "الخطوة 4/4 - القيادة والقتال بالبطل");
            Add(d, "tn.tut_attack_base",
                "Attack Base", "Atacar Base", "Atacar Base", "攻击基地", "Attaquer base", "Basis angreifen", "مهاجمة القاعدة");
            Add(d, "tn.tut_done_body",
                "Destroy the Archon Citadel to conquer Terra Nova and unlock Colonization Mode!", "Destrua a Cidadela Arconde para conquistar Terra Nova e liberar o Modo Colonização!", "Destrua a Cidadela Arconde para conquistar Terra Nova e desbloquear o Modo Colonização!", "摧毁执政官堡垒以征服新地球并解锁殖民模式！", "Détruisez la citadelle Archonte pour conquérir Terra Nova et débloquer le mode colonisation !", "Zerstören Sie die Archon-Zitadelle, um Terra Nova zu erobern und die Kolonisierung freizuschalten!", "دمّر قلعة الأركون لفتح تيرا نوفا وإتاحة وضع الاستعمار!");
            Add(d, "tn.tut_done_title",
                "RTS BATTLE ACTIVE - CONQUER TERRA NOVA", "BATALHA RTS ATIVA - CONQUISTE TERRA NOVA", "BATALHA RTS ATIVA - CONQUISTE TERRA NOVA", "RTS 战斗已开启——征服新地球", "BATAILLE RTS ACTIVE - CONQUÉREZ TERRA NOVA", "RTS-SCHLACHT AKTIV - TERRA NOVA EROBERN", "المعركة نشطة - افتح تيرا نوفا");
            Add(d, "tn.tut_follow_hero",
                "Follow Hero", "Seguir Herói", "Seguir Herói", "跟随英雄", "Suivre héros", "Held folgen", "مرافقة البطل");
            Add(d, "tn.tut_miner",
                "Miner", "Minerador", "Mineiro", "采矿机", "Mineur", "Bergarbeiter", "عامل منجم");
            Add(d, "tn.tut_place_base",
                "Place Base", "Colocar Base", "Colocar Base", "放置基地", "Placer base", "Basis setzen", "وضع القاعدة");
            Add(d, "tn.tut_replay",
                "Replay Tutorial", "Repetir Tutorial", "Repetir Tutorial", "重播教程", "Revoir le tutoriel", "Tutorial wiederholen", "إعادة التدريب");
            Add(d, "tn.tut_skip",
                "Skip", "Pular", "Ignorar", "跳过", "Passer", "Überspr.", "تخطي");
            Add(d, "tn.tut_soldier",
                "Soldier", "Soldado", "Soldado", "士兵", "Soldat", "Soldat", "جندي");
            Add(d, "tn.tut_step1_body",
                "Click [B] -> Citadel (or the Place Base button) to position your Main Base using the ghost preview; your collector will build it.", "Clique em [B] -> Cidadela (ou no botão Colocar Base) para posicionar sua Base Principal com o fantasma de encaixe; seu coletor construirá a estrutura.", "Clique em [B] -> Cidadela (ou no botão Colocar Base) para posicionar a sua Base Principal; o coletor construirá a estrutura.", "点击 [B] -> 堡垒（或“放置基地”按钮），通过虚影预览放置主基地；工人会自动建造。", "Cliquez sur [B] -> Citadelle (ou Placer base) pour positionner votre base principale ; votre ouvrier la construira.", "Klicken Sie [B] -> Zitadelle (oder Basis setzen), um Ihre Hauptbasis zu platzieren; ein Sammler baut sie.", "انقر [B] -> القلعة (أو زر وضع القاعدة) لوضع قاعدتك الرئيسية؛ سيقوم العامل ببنائها.");
            Add(d, "tn.tut_step1_title",
                "STEP 1/4 - PLACE MAIN BASE", "PASSO 1/4 - COLOCAR BASE PRINCIPAL", "PASSO 1/4 - COLOCAR BASE PRINCIPAL", "步骤 1/4 - 放置主基地", "ÉTAPE 1/4 - PLACER LA BASE PRINCIPALE", "SCHRITT 1/4 - HAUPTBASIS PLATZIEREN", "الخطوة 1/4 - ضع القاعدة الرئيسية");
            Add(d, "tn.tut_step2_body",
                "Gather Crystal, Metal, and Organic Matter with the 3 collectors (Miner, Drone, and Golem). Right-click veins, press [.] for an idle collector, and click Miner.", "Colete Cristal, Metal e Matéria Orgânica com os 3 coletores (Minerador, Drone e Golem). Clique direito nos veios, use [.] para coletor ocioso e clique em Minerador.", "Recolha Cristal, Metal e Matéria Orgânica com os 3 coletores (Mineiro, Drone e Golem). Clique direito nos veios, use [.] para ocioso e clique em Mineiro.", "使用 3 种采集者（采矿机、无人机、魔像）采集水晶、金属与有机物。右键矿脉，按 [.] 找空闲工人。", "Récoltez cristal, métal et matière organique avec vos 3 récolteurs. Clic droit sur les filons et [.] pour un ouvrier inactif.", "Sammeln Sie Kristall, Metall und Organik mit den 3 Sammlern. Rechtsklick auf Adern und [.] für untätige Sammler.", "اجمع البلورات والفلزات والمادة العضوية بالحاصدات الثلاث. انقر يمينًا على العروق واضغط [.] للعامل الخامل.");
            Add(d, "tn.tut_step2_title",
                "STEP 2/4 - GATHER RESOURCES", "PASSO 2/4 - COLHER RECURSOS", "PASSO 2/4 - RECOLHER RECURSOS", "步骤 2/4 - 采集资源", "ÉTAPE 2/4 - RÉCOLTER DES RESSOURCES", "SCHRITT 2/4 - RESSOURCEN SAMMELN", "الخطوة 2/4 - جمع الموارد");
            Add(d, "tn.tut_step3_body",
                "Use Barracks, Sanctum, and Hangar within your Supply cap. Click Soldier (or use the Barracks queue) to recruit troops.", "Use Quartel, Santuário e Hangar respeitando o limite de Suprimento. Clique em Soldado (ou use a fila do Quartel) para recrutar tropas.", "Use Quartel, Santuário e Hangar respeitando o limite de Suprimento. Clique em Soldado (ou use a fila do Quartel) para recrutar tropas.", "在补给上限内使用兵营、圣殿与机库。点击“士兵”（或兵营队列）招募部队。", "Utilisez caserne, sanctuaire et hangar selon votre ravitaillement. Cliquez sur Soldat pour recruter.", "Nutzen Sie Kaserne, Heiligtum und Hangar im Versorgungslimit. Klicken Sie auf Soldat zum Rekrutieren.", "استخدم الثكنة والملاذ والحظيرة ضمن حد الإمداد. انقر على جندي لتجنيد القوات.");
            Add(d, "tn.tut_step3_title",
                "STEP 3/4 - TRAIN SOLDIERS", "PASSO 3/4 - CRIAR SOLDADOS", "PASSO 3/4 - TREINAR SOLDADOS", "步骤 3/4 - 训练士兵", "ÉTAPE 3/4 - FORMER DES SOLDATS", "SCHRITT 3/4 - SOLDATEN AUSBILDEN", "الخطوة 3/4 - تدريب الجنود");
            Add(d, "tn.tut_step4_body",
                "Use Attack Base, Defend, or Follow Hero for your troops. On Heroes: F1-F3 selects, Q/E/R/F casts skills, [V] toggles free-move + camera follow, and [G] toggles Guard (+45% DR).", "Use Atacar Base, Defender ou Seguir Herói para suas tropas. No Herói: F1-F3 seleciona, Q/E/R/F ativa habilidades, [V] alterna movimento livre + câmera e [G] ativa Defesa (+45% RD).", "Use Atacar Base, Defender ou Seguir Herói para as suas tropas. No Herói: F1-F3 seleciona, Q/E/R/F ativa habilidades, [V] alterna movimento livre + câmara e [G] ativa Defesa (+45% RD).", "使用“攻击基地”“防御”或“跟随英雄”指挥部队。英雄操作：F1-F3 选择，Q/E/R/F 施法，[V] 自由移动+跟随，[G] 防御姿态。", "Utilisez Attaquer base, Défendre ou Suivre héros. Héros : F1-F3 sélection, Q/E/R/F sorts, [V] libre+caméra, [G] Garde (+45 % RD).", "Nutzen Sie Basis angreifen, Verteidigen oder Held folgen. Helden: F1-F3 wählen, Q/E/R/F Zauber, [V] Frei+Kamera, [G] Wache (+45 % SR).", "استخدم مهاجمة القاعدة أو الدفاع أو مرافقة البطل. للأبطال: F1-F3 للتحديد، Q/E/R/F للمهارات، [V] حركة حرة، [G] دفاع (+45%).");
            Add(d, "tn.tut_step4_title",
                "STEP 4/4 - COMMAND AND FIGHT WITH HERO", "PASSO 4/4 - COMANDAR E LUTAR COM O HERÓI", "PASSO 4/4 - COMANDAR E LUTAR COM O HERÓI", "步骤 4/4 - 指挥部队并操控英雄", "ÉTAPE 4/4 - COMMANDER ET COMBATTRE", "SCHRITT 4/4 - BEFEHLIGEN & MIT HELD KÄMPFEN", "الخطوة 4/4 - القيادة والقتال بالبطل");
            Add(d, "tn.tut_tip_done",
                "Summary: [B] Build, [.] Idle collector, F1-F3 and Q/E/R/F Heroes, [V] WASD, and [G] Guard (+45% DR).", "Resumo: [B] Construir, [.] Coletor ocioso, F1-F3 e Q/E/R/F Heróis, [V] WASD e [G] Defesa (+45% RD).", "Resumo: [B] Construir, [.] Coletor ocioso, F1-F3 e Q/E/R/F Heróis, [V] WASD e [G] Defesa (+45% RD).", "摘要：[B] 建造，[.] 空闲工人，F1-F3 与 Q/E/R/F 英雄，[V] WASD，[G] 防御 (+45% 减伤)。", "Résumé : [B] Construire, [.] Inactif, F1-F3 et Q/E/R/F Héros, [V] WASD, [G] Garde (+45 % RD).", "Kurzinfo: [B] Bauen, [.] Untätig, F1-F3 & Q/E/R/F Helden, [V] WASD, [G] Wache (+45 % SR).", "ملخص: [B] بناء، [.] خامل، F1-F3 وQ/E/R/F للأبطال، [V] WASD، [G] دفاع (+45%).");
            Add(d, "tn.tut_tip_step1",
                "Tip: non-dropoff structures require at least 2.5 tiles of clearance from resource veins.", "Dica: estruturas que não são depósito exigem pelo menos 2,5 células de distância dos veios.", "Dica: estruturas que não são depósito exigem pelo menos 2,5 células de distância dos veios.", "提示：非仓库建筑与矿脉之间须至少保留 2.5 格间距。", "Astuce : les bâtiments hors dépôt exigent au moins 2,5 cases de distance des filons.", "Tipp: Nicht-Lagergebäude benötigen mindestens 2,5 Felder Abstand zu Rohstoffadern.", "نصيحة: تتطلب المباني غير المخزنية مسافة 2.5 خانة على الأقل عن عروق الموارد.");
            Add(d, "tn.tut_tip_step2",
                "Tip: above 50 and 80 supply, Upkeep reduces gathering income.", "Dica: acima de 50 e 80 de suprimento a Manutenção reduz a renda de coleta.", "Dica: acima de 50 e 80 de suprimento a Manutenção reduz o rendimento de recolha.", "提示：补给超过 50 和 80 后，维护费会降低采集收益。", "Astuce : au-delà de 50 et 80 de ravitaillement, l'entretien réduit les revenus.", "Tipp: Über 50 und 80 Versorgung senkt der Unterhalt das Sammeleinkommen.", "نصيحة: فوق 50 و80 إمداد، تقلل تكاليف الصيانة دخل الجمع.");
            Add(d, "tn.tut_tip_step3",
                "Tip: combine Ground, Air, and Cosmic layers (Hangar Lv.3+ and Tower Lv.4+) and check [T]/[Y].", "Dica: combine camadas Solo, Aérea e Cósmica (Hangar Nv.3+ e Torre Nv.4+) e use [T]/[Y].", "Dica: combine camadas Solo, Aérea e Cósmica (Hangar Nv.3+ e Torre Nv.4+) e use [T]/[Y].", "提示：搭配地面/空中/宇宙三层兵种（机库3级+、防御塔4级+），善用 [T]/[Y]。", "Astuce : combinez sol, air et cosmos (Hangar niv.3+, Tour niv.4+) et utilisez [T]/[Y].", "Tipp: Kombinieren Sie Boden, Luft und Kosmos (Hangar St.3+, Turm St.4+) mit [T]/[Y].", "نصيحة: ادمج الطبقات الأرضية والجوية والكونية (الحظيرة 3+ والبرج 4+) وتحقق من [T]/[Y].");
            Add(d, "tn.tut_tip_step4",
                "Tip: right-click unit skills for Autocast and use [O] for Orbital Strike.", "Dica: clique direito nas habilidades para Auto-Conjurar e use [O] para Ataque Orbital.", "Dica: clique direito nas habilidades para Auto-Conjurar e use [O] para Ataque Orbital.", "提示：右键单位技能开启自动施法，按 [O] 发动轨道打击。", "Astuce : clic droit sur les sorts pour le lancement auto et [O] pour la frappe orbitale.", "Tipp: Rechtsklick auf Fähigkeiten für Auto-Wirken und [O] für Orbitalschlag.", "نصيحة: انقر يمينًا على المهارات للإلقاء التلقائي واستخدم [O] للضربة المدارية.");
            Add(d, "tn.tutorial_done",
                "[RTS] TUTORIAL COMPLETE! Live RTS battle - destroy the Enemy Base!", "[RTS] TUTORIAL CONCLUÍDO! Batalha RTS ao vivo - destrua a Base Inimiga!", "[RTS] TUTORIAL CONCLUÍDO! Batalha RTS ao vivo - destrua a Base Inimiga!", "[RTS] 教程完成！即时战略正式打响——摧毁敌方基地！", "[RTS] TUTORIEL TERMINÉ ! Bataille RTS en direct - détruisez la base ennemie !", "[RTS] TUTORIAL ABGESCHLOSSEN! Live-RTS-Schlacht - zerstören Sie die Feindbasis!", "[RTS] اكتمل التدريب! المعركة الحية بدأت - دمّر قاعدة العدو!");
            Add(d, "tn.tutorial_skipped",
                "Tutorial skipped - full RTS battle started!", "Tutorial pulado - Batalha RTS completa iniciada!", "Tutorial ignorado - Batalha RTS completa iniciada!", "已跳过教程——完整即时战略战斗开始！", "Tutoriel passé - bataille RTS complète lancée !", "Tutorial übersprungen - vollständige RTS-Schlacht gestartet!", "تم تخطي التدريب - بدأت المعركة الكاملة!");


            // =========================================================================
            // BASE BUILD ERRORS & MODULE NAMES (Wave 4) (8)
            // =========================================================================
            Add(d, "base_build.err.protected_hq",
                "The Headquarters is the colony core and cannot be moved or demolished.", "O Quartel General é o núcleo fixo da colônia e não pode ser movido ou demolido.", "O Quartel General é o núcleo fixo da colónia e não pode ser movido ou demolido.", "总部是殖民地核心，无法移动或拆除。", "Le quartier général est le noyau de la colonie et ne peut être déplacé ni démoli.", "Das Hauptquartier ist der Koloniekern und kann nicht verschoben oder abgerissen werden.", "المقر الرئيسي هو نواة المستعمرة ولا يمكن نقله أو هدمه.");
            Add(d, "base_build.err.instance_not_found",
                "Building instance not found at the selected position.", "Construção não encontrada na posição selecionada.", "Edifício não encontrado na posição selecionada.", "在所选位置未找到该建筑。", "Bâtiment introuvable à la position sélectionnée.", "Gebäude an der gewählten Position nicht gefunden.", "لم يُعثر على المبنى في الموقع المحدد.");
            Add(d, "base_build.module.Silo",
                "Cargo Silo & Hangar", "Silo & Hangar de Carga", "Silo e Hangar de Carga", "货仓筒仓与机库", "Silo et hangar de fret", "Frachtsilo & Hangar", "صومعة وحظيرة الشحن");
            Add(d, "base_build.module.Barn",
                "Automated Barn", "Celeiro Automatizado", "Celeiro Automatizado", "自动化畜棚", "Grange automatisée", "Automatisierte Scheune", "الحظيرة الآلية");
            Add(d, "base_build.module.Greenhouse",
                "Climate Greenhouse", "Estufa Climatizada", "Estufa Climatizada", "恒温生态温室", "Serre climatisée", "Klimatisiertes Gewächshaus", "الدفيئة المناخية");
            Add(d, "base_build.module.ArmoryLab",
                "Forge & Bio-Tactical Lab", "Forja & Laboratório Biotático", "Forja e Laboratório Biotático", "锻造厂与生物战术实验室", "Forge et laboratoire biotactique", "Schmiede & Biotaktik-Labor", "المسبك والمختبر التكتيكي الحيوي");
            Add(d, "base_build.module.WarpDock",
                "Warp Dock & Fleet Command", "Doca de Dobra & Comando de Frota", "Doca de Salto e Comando de Frota", "跃迁船坞与舰队司令部", "Quai de distorsion et commandement de flotte", "Warp-Dock & Flottenkommando", "رصيف الطي وقيادة الأسطول");
            Add(d, "base_build.module.PlanetaryShield",
                "Embassy & Galactic Radar", "Embaixada & Radar Galáctico", "Embaixada e Radar Galáctico", "大使馆与银河雷达", "Ambassade et radar galactique", "Botschaft & Galaktisches Radar", "السفارة والرادار المجري");

            // =========================================================================
            // SERVER, API & GAMEPLAY ERROR CODES (Wave 4) (17)
            // =========================================================================
            Add(d, "err.insufficient_organic",
                "Insufficient Organic Matter.", "Matéria Orgânica insuficiente.", "Matéria Orgânica insuficiente.", "有机质不足。", "Matière organique insuffisante.", "Nicht genug Organische Materie.", "المادة العضوية غير كافية.");
            Add(d, "err.account_id_required",
                "Account identifier is required.", "Identificador de conta obrigatório.", "Identificador de conta obrigatório.", "需要提供账号编号。", "Identifiant de compte requis.", "Konto-ID ist erforderlich.", "معرّف الحساب مطلوب.");
            Add(d, "err.bad_request",
                "Invalid request sent to the conquest server.", "Requisição inválida enviada ao servidor de conquista.", "Pedido inválido enviado ao servidor de conquista.", "发送到征服服务器的请求无效。", "Requête invalide envoyée au serveur de conquête.", "Ungültige Anfrage an den Eroberungsserver gesendet.", "تم إرسال طلب غير صالح إلى خادم الفتح.");
            Add(d, "err.battle_required",
                "A valid battle session is required to report the result.", "Sessão de batalha obrigatória para reportar o resultado.", "Sessão de batalha obrigatória para registar o resultado.", "需要有效的战斗会话才能上报结果。", "Une session de bataille valide est requise pour enregistrer le résultat.", "Zum Melden des Ergebnisses ist eine gültige Kampfsitzung erforderlich.", "يلزم وجود جلسة معركة صالحة لإرسال النتيجة.");
            Add(d, "err.forbidden",
                "Conquest action is not permitted for this account.", "Ação de conquista não permitida para esta conta.", "Ação de conquista não permitida para esta conta.", "此账号无权执行该征服操作。", "Action de conquête non autorisée pour ce compte.", "Eroberungsaktion ist für dieses Konto nicht zulässig.", "إجراء الفتح غير مسموح به لهذا الحساب.");
            Add(d, "err.http_error",
                "Error on the conquest server.", "Erro no servidor de conquista.", "Erro no servidor de conquista.", "征服服务器发生错误。", "Erreur sur le serveur de conquête.", "Fehler auf dem Eroberungsserver.", "حدث خطأ في خادم الفتح.");
            Add(d, "err.invalid_json",
                "Invalid response from the conquest server.", "Resposta inválida do servidor de conquista.", "Resposta inválida do servidor de conquista.", "征服服务器响应无效。", "Réponse invalide du serveur de conquête.", "Ungültige Antwort vom Eroberungsserver.", "استجابة غير صالحة من خادم الفتح.");
            Add(d, "err.invalid_payload",
                "Payload sent to the conquest server is invalid.", "Dados enviados ao servidor de conquista são inválidos.", "Os dados enviados ao servidor de conquista são inválidos.", "发送到征服服务器的数据无效。", "Les données envoyées au serveur de conquête sont invalides.", "Die an den Eroberungsserver gesendeten Daten sind ungültig.", "البيانات المرسلة إلى خادم الفتح غير صالحة.");
            Add(d, "err.invalid_planet_id",
                "Invalid planet identifier.", "Identificador de planeta inválido.", "Identificador de planeta inválido.", "星球编号无效。", "Identifiant de planète invalide.", "Ungültige Planeten-ID.", "معرّف الكوكب غير صالح.");
            Add(d, "err.invalid_request",
                "Invalid HTTP configuration for conquest request.", "Configuração HTTP inválida para requisição de conquista.", "Configuração HTTP inválida para o pedido de conquista.", "征服请求的 HTTP 配置无效。", "Configuration HTTP invalide pour la requête de conquête.", "Ungültige HTTP-Konfiguration für die Eroberungsanfrage.", "إعداد HTTP غير صالح لطلب الفتح.");
            Add(d, "err.invalid_siege_params",
                "Invalid siege parameters.", "Parâmetros de cerco inválidos.", "Parâmetros de cerco inválidos.", "围城参数无效。", "Paramètres de siège invalides.", "Ungültige Belagerungsparameter.", "معلمات الحصار غير صالحة.");
            Add(d, "err.network_error",
                "No network response from the conquest server.", "Sem resposta de rede do servidor de conquista.", "Sem resposta de rede do servidor de conquista.", "无法通过网络连接到征服服务器。", "Aucune réponse réseau du serveur de conquête.", "Keine Netzwerkantwort vom Eroberungsserver.", "لا توجد استجابة شبكة من خادم الفتح.");
            Add(d, "err.no_response",
                "No response from the conquest server.", "Sem resposta do servidor de conquista.", "Sem resposta do servidor de conquista.", "征服服务器无响应。", "Aucune réponse du serveur de conquête.", "Keine Antwort vom Eroberungsserver.", "لا توجد استجابة من خادم الفتح.");
            Add(d, "err.payload_too_large",
                "Request payload exceeds the allowed limit.", "Dados enviados excedem o limite permitido.", "Os dados enviados excedem o limite permitido.", "请求数据超出允许上限。", "La taille des données dépasse la limite autorisée.", "Die Anfragedaten überschreiten das zulässige Limit.", "البيانات المرسلة تتجاوز الحد المسموح به.");
            Add(d, "err.request_exception",
                "Failed to send conquest request.", "Falha ao enviar requisição de conquista.", "Falha ao enviar o pedido de conquista.", "发送征服请求失败。", "Échec de l'envoi de la requête de conquête.", "Eroberungsanfrage konnte nicht gesendet werden.", "تعذر إرسال طلب الفتح.");
            Add(d, "err.request_failed",
                "Conquest operation failed.", "Falha na operação de conquista.", "Falha na operação de conquista.", "征服操作失败。", "Échec de l'opération de conquête.", "Eroberungsvorgang fehlgeschlagen.", "فشلت عملية الفتح.");
            Add(d, "err.siege_forbidden",
                "Conquest action is not permitted for this account.", "Ação de conquista não permitida para esta conta.", "Ação de conquista não permitida para esta conta.", "此账号无权执行该征服操作。", "Action de conquête non autorisée pour ce compte.", "Eroberungsaktion ist für dieses Konto nicht zulässig.", "إجراء الفتح غير مسموح به لهذا الحساب.");

            // =========================================================================
            // PLACEMENT GHOST FAIL REASONS (ghost.fail.*) (13)
            // =========================================================================
            Add(d, "ghost.fail.invalid_def",
                "Invalid structure for this faction.", "Estrutura inválida para esta facção.", "Estrutura inválida para esta facção.", "该派系无法建造此建筑。", "Structure invalide pour cette faction.", "Ungültige Struktur für diese Fraktion.", "بنية غير صالحة لهذا الفصيل.");
            Add(d, "ghost.fail.missing_req",
                "Technology or structure requirement not met.", "Requisito de tecnologia ou estrutura não cumprido.", "Requisito de tecnologia ou estrutura não cumprido.", "未满足科技或建筑前置条件。", "Prérequis technologique ou de structure non rempli.", "Technologie- oder Gebäudevoraussetzung nicht erfüllt.", "لم يُستوفَ شرط التقنية أو المبنى.");
            Add(d, "ghost.fail.minerals",
                "Not enough Crystals.", "Cristais insuficientes.", "Cristais insuficientes.", "水晶不足。", "Cristaux insuffisants.", "Nicht genug Kristalle.", "البلورات غير كافية.");
            Add(d, "ghost.fail.metals",
                "Not enough Metal.", "Metal insuficiente.", "Metal insuficiente.", "金属不足。", "Métal insuffisant.", "Nicht genug Metall.", "الفلزات غير كافية.");
            Add(d, "ghost.fail.out_of_bounds",
                "Out of map bounds.", "Fora dos limites do mapa.", "Fora dos limites do mapa.", "超出地图边界。", "Hors des limites de la carte.", "Außerhalb der Kartengrenzen.", "خارج حدود الخريطة.");
            Add(d, "ghost.fail.terrain",
                "Blocked or unwalkable terrain.", "Terreno bloqueado ou intransponível.", "Terreno bloqueado ou intransponível.", "地形受阻或无法通行。", "Terrain bloqué ou impraticable.", "Blockiertes oder unpassierbares Gelände.", "تضاريس مسدودة أو غير صالحة للبناء.");
            Add(d, "ghost.fail.fog",
                "Area not yet explored by your faction.", "Área não explorada pela sua facção.", "Área ainda não explorada pela sua facção.", "该区域尚未被你的派系探索。", "Zone non encore explorée par votre faction.", "Bereich von Ihrer Fraktion noch nicht erkundet.", "منطقة لم يستكشفها فصيلك بعد.");
            Add(d, "ghost.fail.building",
                "Space occupied by another structure.", "Espaço ocupado por outra estrutura.", "Espaço ocupado por outra estrutura.", "该位置已被其他建筑占用。", "Emplacement occupé par une autre structure.", "Platz durch ein anderes Gebäude belegt.", "المساحة مشغولة ببنية أخرى.");
            Add(d, "ghost.fail.resource",
                "Space occupied by a resource node.", "Espaço ocupado por depósito de recurso.", "Espaço ocupado por depósito de recurso.", "该位置被资源矿脉占用。", "Emplacement occupé par un gisement.", "Platz durch ein Rohstoffvorkommen belegt.", "المساحة مشغولة بمورد خام.");
            Add(d, "ghost.fail.mineral_line",
                "Too close to the mineral line (minimum 2.5 tiles).", "Muito próximo da linha mineral (mínimo 2,5 células).", "Demasiado próximo da linha mineral (mínimo 2,5 células).", "距离矿脉过近（至少需保留 2.5 格）。", "Trop proche de la ligne de minerai (minimum 2,5 cases).", "Zu nah an der Mineralienlinie (mindestens 2,5 Felder).", "قريب جدًا من خط المعادن (الحد الأدنى 2.5 خانة).");
            Add(d, "ghost.fail.enemy_unit",
                "Blocked by an enemy unit.", "Bloqueado por unidade inimiga.", "Bloqueado por unidade inimiga.", "被敌方单位阻挡。", "Bloqué par une unité ennemie.", "Durch feindliche Einheit blockiert.", "محجوب بوحدة معادية.");
            Add(d, "ghost.fail.neutral_creep",
                "Blocked by a neutral creature.", "Bloqueado por criatura neutra.", "Bloqueado por criatura neutra.", "被中立生物阻挡。", "Bloqué par une créature neutre.", "Durch neutrale Kreatur blockiert.", "محجوب بمخلوق محايد.");
            Add(d, "ghost.fail.default",
                "Cannot build here.", "Não é possível construir aqui.", "Não é possível construir aqui.", "无法在此处建造。", "Impossible de construire ici.", "Hier kann nicht gebaut werden.", "لا يمكن البناء هنا.");

            // =========================================================================
            // ARCHON BASE, CONQUEST GATE, MOTHERSHIP & SECRET PLANETS (Wave 4) (19)
            // =========================================================================
            Add(d, "archon.extractor_colonies_hdr",
                "--- TRIBUTE / EXTRACTION RATES (ALL COLONIES) ---", "--- TAXAS DE TRIBUTO / EXTRAÇÃO (TODAS AS COLÔNIAS) ---", "--- TAXAS DE TRIBUTO / EXTRAÇÃO (TODAS AS COLÓNIAS) ---", "--- 贡品与提取速率（全部殖民地）---", "--- TAUX DE TRIBUT / EXTRACTION (TOUTES COLONIES) ---", "--- TRIBUT- / EXTRAKTIONSRATEN (ALLE KOLONIEN) ---", "--- معدلات الجزية / الاستخراج (جميع المستعمرات) ---");
            Add(d, "archon.portal_prereq_met_fmt",
                "{0}: {1}  |  Prerequisite: {2}/{3} Generals defeated", "{0}: {1}  |  Pré-requisito: {2}/{3} Generais derrotados", "{0}: {1}  |  Pré-requisito: {2}/{3} Generais derrotados", "{0}：{1}  |  前置条件：已击败 {2}/{3} 名将军", "{0} : {1}  |  Prérequis : {2}/{3} généraux vaincus", "{0}: {1}  |  Voraussetzung: {2}/{3} Generäle besiegt", "{0}: {1}  |  المتطلب: {2}/{3} من القادة المهزومين");
            Add(d, "archon.portal_prereq_warn_fmt",
                "{0}: {1}  |  Prerequisite: {2}/{3} Generals - MAX CHALLENGE", "{0}: {1}  |  Pré-requisito: {2}/{3} Generais - DESAFIO MÁXIMO", "{0}: {1}  |  Pré-requisito: {2}/{3} Generais - DESAFIO MÁXIMO", "{0}：{1}  |  前置条件：{2}/{3} 名将军 - 极限挑战", "{0} : {1}  |  Prérequis : {2}/{3} généraux - DÉFI MAXIMAL", "{0}: {1}  |  Voraussetzung: {2}/{3} Generäle - MAXIMALE HERAUSFORDERUNG", "{0}: {1}  |  المتطلب: {2}/{3} قادة - تحدٍ أقصى");
            Add(d, "archon.portal_briefing_ready_fmt",
                "Prerequisite complete ({0}/{1}). Challenging opens the Tactical Briefing so you can pick the difficulty before combat.", "Pré-requisito concluído ({0}/{1}). Ao desafiar, o Briefing Tático será aberto para escolher a dificuldade antes do combate.", "Pré-requisito concluído ({0}/{1}). Ao desafiar, o Resumo Tático será aberto para escolher a dificuldade antes do combate.", "前置条件已达成（{0}/{1}）。发起挑战将打开战术简报以在开战前选择难度。", "Prérequis validé ({0}/{1}). Le défi ouvre le briefing tactique pour choisir la difficulté avant le combat.", "Voraussetzung erfüllt ({0}/{1}). Die Herausforderung öffnet das taktische Briefing zur Schwierigkeitswahl.", "اكتمل المتطلب ({0}/{1}). يفتح التحدي الإحاطة التكتيكية لاختيار الصعوبة قبل المعركة.");
            Add(d, "archon.portal_max_challenge_fmt",
                "MAX CHALLENGE WARNING: Only {0}/{1} preceding generals have been defeated. Malakor fights at full supreme power. Challenging opens the Tactical Briefing so you can pick the difficulty.", "AVISO DE DESAFIO MÁXIMO: Apenas {0}/{1} generais anteriores foram derrotados. Malakor opera em força suprema. Ao desafiar, o Briefing Tático será aberto para escolher a dificuldade.", "AVISO DE DESAFIO MÁXIMO: Apenas {0}/{1} generais anteriores foram derrotados. Malakor luta em força suprema. Ao desafiar, o Resumo Tático será aberto para escolher a dificuldade.", "极限挑战警告：仅击败了 {0}/{1} 名先导将军。马拉科将以巅峰力量迎战。发起挑战将打开战术简报以选择难度。", "AVERTISSEMENT DÉFI MAXIMAL : seuls {0}/{1} généraux précédents ont été vaincus. Malakor combat à pleine puissance. Le défi ouvre le briefing tactique pour choisir la difficulté.", "WARNUNG - MAXIMALE HERAUSFORDERUNG: Nur {0}/{1} vorherige Generäle wurden besiegt. Malakor kämpft mit voller Macht. Das Briefing öffnet sich zur Schwierigkeitswahl.", "تحذير التحدي الأقصى: لم يُهزم سوى {0}/{1} من القادة السابقين. يقاتل مالاكور بكامل قوته. سيفتح التحدي الإحاطة التكتيكية لاختيار الصعوبة.");
            Add(d, "conquest.invalid_planet",
                "Invalid planet for conquest operation.", "Planeta inválido para operação de conquista.", "Planeta inválido para operação de conquista.", "无效的征服目标星球。", "Planète invalide pour l'opération de conquête.", "Ungültiger Planet für Eroberungsoperation.", "كوكب غير صالح لعملية الفتح.");
            Add(d, "conquest.khardun_blocked",
                "Khar-Dûn is the origin planet and does not support planetary conquest.", "Khar-Dûn é o planeta de origem e não suporta conquista planetária.", "Khar-Dûn é o planeta de origem e não suporta conquista planetária.", "哈尔-杜恩是母星，不支持行星征服。", "Khar-Dûn est le monde natal et ne prend pas en charge la conquête planétaire.", "Khar-Dûn ist die Heimatwelt und unterstützt keine Planeteneroberung.", "خار-دون هو الكوكب الأم ولا يدعم فتح الكواكب.");
            Add(d, "conquest.secret_non_rts",
                "{0} is a secret sanctuary and does not support RTS planetary conquest.", "{0} é um santuário secreto e não suporta conquista planetária RTS.", "{0} é um santuário secreto e não suporta conquista planetária RTS.", "{0} 是秘密圣殿，不支持 RTS 行星征服。", "{0} est un sanctuaire secret et ne prend pas en charge la conquête RTS.", "{0} ist ein geheimes Heiligtum und unterstützt keine RTS-Eroberung.", "{0} ملاذ سري ولا يدعم الفتح الكوكبي الاستراتيجي.");
            Add(d, "conquest.already_conquered",
                "{0} is already conquered.", "{0} já foi conquistado.", "{0} já foi conquistado.", "{0} 已被征服。", "{0} est déjà conquise.", "{0} wurde bereits erobert.", "تم فتح {0} بالفعل.");
            Add(d, "conquest.level_required",
                "LEVEL LOCKED: {0} requires Hero Level {1} (current: Lv. {2}).", "BLOQUEADO POR NÍVEL: {0} exige Herói Nível {1} (atual: Nv. {2}).", "BLOQUEADO POR NÍVEL: {0} exige Herói Nível {1} (atual: Nv. {2}).", "等级未达标：{0} 需要英雄 {1} 级（当前：{2} 级）。", "NIVEAU REQUIS : {0} exige le niveau de héros {1} (actuel : Niv. {2}).", "STUFE GESPERRT: {0} erfordert Heldenstufe {1} (aktuell: St. {2}).", "مقفل بالمستوى: يتطلب {0} مستوى البطل {1} (الحالي: {2}).");
            Add(d, "conquest.orbital_blocked",
                "{0}'s orbit is under hostile patrol! Clear the orbital fleet before starting conquest.", "Órbita de {0} sob patrulha hostil! Destrua a frota orbital antes de iniciar a conquista.", "Órbita de {0} sob patrulha hostil! Destrua a frota orbital antes de iniciar a conquista.", "{0} 的轨道正遭敌舰巡逻！请先肃清轨道舰队再发起征服。", "L'orbite de {0} est patrouillée ! Neutralisez la flotte orbitale avant la conquête.", "Der Orbit von {0} wird feindlich patrouilliert! Beseitigen Sie die Flotte vor der Eroberung.", "مدار {0} تحت دورية معادية! دمّر الأسطول المداري قبل بدء الفتح.");
            Add(d, "mothership.comms_btn",
                "Comms", "Comunicações", "Comunicações", "通讯", "Comms", "Funk", "الاتصالات");
            Add(d, "mothership.comms_unavailable",
                "Comms Console is currently unavailable.", "Console de Comunicações indisponível no momento.", "Consola de Comunicações indisponível de momento.", "通讯终端当前不可用。", "Console de communications indisponible pour le moment.", "Kommunikationskonsole derzeit nicht verfügbar.", "وحدة الاتصالات غير متاحة حاليًا.");
            Add(d, "hazard.cryo",
                "CRYO STORM", "TEMPESTADE CRIOGÊNICA", "TEMPESTADE CRIOGÉNICA", "冰霜风暴", "TEMPÊTE CRYO", "KRYOSTURM", "عاصفة جليدية");
            Add(d, "hazard.cryo_storm",
                "[BIOME HAZARD] Cryo Storm incoming! Exit the glacial ring.", "[PERIGO DE BIOMA] Tempestade Criogênica iminente! Saia do círculo glacial.", "[PERIGO DE BIOMA] Tempestade Criogénica iminente! Saia do círculo glacial.", "[生态危险] 冰霜风暴即将来袭！请撤离冰霜区域。", "[DANGER DE BIOME] Tempête cryogénique imminente ! Quittez l'anneau glacial.", "[BIOM-GEFAHR] Kryosturm steht bevor! Verlassen Sie den Eisring.", "[خطر بيئي] عاصفة جليدية قادمة! غادر الحلقة الجليدية.");
            Add(d, "secret.skill.glacial",
                "Cryogenic Blizzard", "Nevasca Criogênica", "Nevasca Criogénica", "极寒暴雪", "Blizzard cryogénique", "Kryogener Blizzard", "عاصفة ثلجية جليدية");
            Add(d, "secret.status_cryo_hit_fmt",
                "Cryo Storm struck you ({0} damage)!", "Tempestade Criogênica atingiu você ({0} dano)!", "Tempestade Criogénica atingiu-o ({0} dano)!", "冰霜风暴击中了你（{0} 点伤害）！", "La tempête cryogénique vous a touché ({0} dégâts) !", "Kryosturm traf Sie ({0} Schaden)!", "أصابتك العاصفة الجليدية ({0} ضرر)!");
            Add(d, "secret.status_cryo_dodged",
                "Dodged the Cryo Storm!", "Esquiva da Tempestade Criogênica!", "Esquivou-se da Tempestade Criogénica!", "闪避了冰霜风暴！", "Tempête cryogénique esquivée !", "Kryosturm ausgewichen!", "تم تفادي العاصفة الجليدية!");
            Add(d, "secret.relic_reward_breakdown_fmt",
                "Relic Reward: +{0:N0} SOB | +{1} Dust | +{2} Metals | +{3} Minerals | +{4} Organic.", "Recompensa da Relíquia: +{0:N0} SOB | +{1} Pó | +{2} Metais | +{3} Minerais | +{4} Orgânicos.", "Recompensa da Relíquia: +{0:N0} SOB | +{1} Pó | +{2} Metais | +{3} Minerais | +{4} Orgânicos.", "圣物奖励：+{0:N0} SOB | +{1} 晶尘 | +{2} 金属 | +{3} 矿物 | +{4} 有机质。", "Récompense de relique : +{0:N0} SOB | +{1} Poussière | +{2} Métaux | +{3} Minéraux | +{4} Organique.", "Reliktbelohnung: +{0:N0} SOB | +{1} Staub | +{2} Metalle | +{3} Mineralien | +{4} Organik.", "مكافأة الأثر: +{0:N0} SOB | +{1} غبار | +{2} فلزات | +{3} معادن | +{4} عضوي.");

            // =========================================================================
            // RTS CONTROLS, END SCREEN, HUD & TACTICAL (Wave 4) (24)
            // =========================================================================
            Add(d, "ctrl.cam_bookmark_saved",
                "Camera [{0}] saved (F{1}).", "Câmera [{0}] salva (F{1}).", "Câmara [{0}] guardada (F{1}).", "视角 [{0}] 已保存 (F{1})。", "Caméra [{0}] enregistrée (F{1}).", "Kamera [{0}] gespeichert (F{1}).", "تم حفظ الكاميرا [{0}] (F{1}).");
            Add(d, "ctrl.gp_cmd_hint",
                "Command {0}/{1}: {2}{3}{4} (Y activates)", "Comando {0}/{1}: {2}{3}{4} (Y ativa)", "Comando {0}/{1}: {2}{3}{4} (Y ativa)", "指令 {0}/{1}：{2}{3}{4}（Y 启用）", "Commande {0}/{1} : {2}{3}{4} (Y active)", "Befehl {0}/{1}: {2}{3}{4} (Y aktiviert)", "الأمر {0}/{1}: {2}{3}{4} (Y للتفعيل)");
            Add(d, "ctrl.move_relay",
                "Moving to {0}.", "Avançando para {0}.", "A avançar para {0}.", "正在前往 {0}。", "Déplacement vers {0}.", "Bewegung nach {0}.", "جارٍ التقدم نحو {0}.");
            Add(d, "ctrl.rally_relay",
                "Rally point at {0}.", "Ponto de encontro em {0}.", "Ponto de reunião em {0}.", "集结点已设于 {0}。", "Point de ralliement sur {0}.", "Sammelpunkt bei {0}.", "نقطة التجمع عند {0}.");
            Add(d, "ctrl.select_worker_gather",
                "Select at least one worker to gather.", "Selecione ao menos um coletor para coletar.", "Selecione pelo menos um trabalhador para recolher.", "请至少选择一名采集者进行采集。", "Sélectionnez au moins un ouvrier pour récolter.", "Wählen Sie mindestens einen Sammler zum Sammeln.", "حدد جامعًا واحدًا على الأقل للجمع.");
            Add(d, "ctrl.unavailable",
                "unavailable", "indisponível", "indisponível", "不可用", "indisponible", "nicht verfügbar", "غير متاح");
            Add(d, "end.draw_title",
                "DRAW", "EMPATE", "EMPATE", "平局", "ÉGALITÉ", "UNENTSCHIEDEN", "تعادل");
            Add(d, "end.draw_headline",
                "DRAW! Both citadels fell simultaneously.", "EMPATE! Ambas as cidadelas caíram simultaneamente.", "EMPATE! Ambas as cidadelas caíram simultaneamente.", "平局！双方堡垒同时陷落。", "ÉGALITÉ ! Les deux citadelles sont tombées simultanément.", "UNENTSCHIEDEN! Beide Zitadellen sind gleichzeitig gefallen.", "تعادل! سقطت القلعتان في آنٍ واحد.");
            Add(d, "end.colony_tributes_active",
                "Colony tributes active (check Colony panel).", "Tributos coloniais ativos (consulte o painel da Colônia).", "Tributos coloniais ativos (consulte o painel da Colónia).", "殖民地贡品已激活（请查看殖民地面板）。", "Tributs coloniaux actifs (consultez le panneau de la colonie).", "Kolonietribute aktiv (siehe Kolonie-Panel).", "جزية المستعمرة نشطة (تحقق من لوحة المستعمرة).");
            Add(d, "end.econ_row",
                "Economy: +{0} {1}   +{2} {3}   +{4} {5}", "Economia: +{0} {1}   +{2} {3}   +{4} {5}", "Economia: +{0} {1}   +{2} {3}   +{4} {5}", "经济：+{0} {1}   +{2} {3}   +{4} {5}", "Économie : +{0} {1}   +{2} {3}   +{4} {5}", "Wirtschaft: +{0} {1}   +{2} {3}   +{4} {5}", "الاقتصاد: +{0} {1}   +{2} {3}   +{4} {5}");
            Add(d, "end.macro_row",
                "Structures built: {0}   Peak supply: {1}   Waves: {2}", "Estruturas construídas: {0}   Supr. máx.: {1}   Ondas: {2}", "Estruturas construídas: {0}   Supr. máx.: {1}   Vagas: {2}", "已建建筑：{0}   峰值补给：{1}   波次：{2}", "Structures bâties : {0}   Ravit. max. : {1}   Vagues : {2}", "Gebäude errichtet: {0}   Max. Versorgung: {1}   Wellen: {2}", "المباني المشيّدة: {0}   أقصى إمداد: {1}   الموجات: {2}");
            Add(d, "settings.ambient",
                "Ambient", "Ambiente", "Ambiente", "环境音", "Ambiance", "Umgebung", "المحيط");
            Add(d, "hud.menu",
                "MENU [ESC]", "MENU [ESC]", "MENU [ESC]", "菜单 [ESC]", "MENU [ESC]", "MENÜ [ESC]", "القائمة [ESC]");
            Add(d, "hud.music",
                "Music", "Música", "Música", "音乐", "Musique", "Musik", "الموسيقى");
            Add(d, "hud.pause_tip",
                "<b>Pause</b>\nClick to pause match.", "<b>Pausar</b>\nClique para pausar a partida.", "<b>Pausar</b>\nClique para pausar a partida.", "<b>暂停</b>\n点击暂停比赛。", "<b>Pause</b>\nCliquer pour mettre en pause.", "<b>Pause</b>\nKlicken zum Pausieren.", "<b>إيقاف مؤقت</b>\nانقر لإيقاف المباراة.");
            Add(d, "hud.resume_tip",
                "<b>Paused</b>\nClick to resume.", "<b>Pausado</b>\nClique para retomar.", "<b>Pausado</b>\nClique para retomar.", "<b>已暂停</b>\n点击继续。", "<b>En pause</b>\nCliquer pour reprendre.", "<b>Pausiert</b>\nKlicken zum Fortsetzen.", "<b>متوقف</b>\nانقر للمتابعة.");
            Add(d, "hud.upkeep_tip",
                "<b>Upkeep ({0})</b>: {1}% [{2}]\n+{3}/m Min  |  +{4}/m Met  |  +{5}/m Org\nMiners: {6}  |  Idle: {7}", "<b>Manutenção ({0})</b>: {1}% [{2}]\n+{3}/m Min  |  +{4}/m Met  |  +{5}/m Org\nColetores: {6}  |  Ociosos: {7}", "<b>Manutenção ({0})</b>: {1}% [{2}]\n+{3}/m Min  |  +{4}/m Met  |  +{5}/m Org\nTrabalhadores: {6}  |  Ociosos: {7}", "<b>维护 ({0})</b>: {1}% [{2}]\n+{3}/m 矿  |  +{4}/m 金  |  +{5}/m 有机\n工人: {6}  |  空闲: {7}", "<b>Entretien ({0})</b>: {1}% [{2}]\n+{3}/m Min  |  +{4}/m Mét  |  +{5}/m Org\nOuvriers : {6}  |  Inactifs : {7}", "<b>Unterhalt ({0})</b>: {1}% [{2}]\n+{3}/m Min  |  +{4}/m Met  |  +{5}/m Org\nSammler: {6}  |  Untätig: {7}", "<b>الصيانة ({0})</b>: {1}% [{2}]\n+{3}/m معادن  |  +{4}/m فلزات  |  +{5}/m عضوي\nالعمال: {6}  |  خاملون: {7}");
            Add(d, "tactical.beta",
                "BETA", "BETA", "BETA", "贝塔", "BÊTA", "BETA", "بيتا");
            Add(d, "tactical.gamma",
                "GAMMA", "GAMA", "GAMA", "伽马", "GAMMA", "GAMMA", "غاما");
            Add(d, "tactical.delta",
                "DELTA", "DELTA", "DELTA", "德尔塔", "DELTA", "DELTA", "دلتا");
            Add(d, "tactical.orbital_ready",
                "READY", "PRONTO", "PRONTO", "就绪", "PRÊT", "BEREIT", "جاهز");
            Add(d, "tn.hud.build_supply_pylon",
                "Supply Pylon +8 (100)", "Pilar Supr. +8 (100)", "Pilar Supr. +8 (100)", "补给塔 +8 (100)", "Pylône +8 (100)", "Vers.-Pylon +8 (100)", "عمود إمداد +8 (100)");
            Add(d, "tn.hud.battle_started_body_tn",
                "Your squads are engaged! Move Heroes freely (WASD), build Supply Pylons to expand your cap, use Organic Matter for living troops, and destroy the Archon Citadel to conquer Terra Nova.", "Suas tropas estão em combate! Mova os Heróis (WASD), construa Pilares de Suprimento para expandir o limite, use Matéria Orgânica em tropas vivas e destrua a Cidadela Arconde para conquistar Terra Nova.", "As suas tropas estão em combate! Mova os Heróis (WASD), construa Pilares de Suprimento para expandir o limite, use Matéria Orgânica em tropas vivas e destrua a Cidadela Arconde para conquistar Terra Nova.", "你的小队已投入战斗！自由移动英雄（WASD），建造补给塔提高上限，使用有机质训练生物兵种，并摧毁执政官堡垒以征服新地球。", "Vos escouades combattent ! Déplacez vos Héros (WASD), construisez des pylônes de ravitaillement, utilisez la matière organique pour les troupes vivantes et détruisez la citadelle Archonte pour conquérir Terra Nova.", "Deine Trupps kämpfen! Bewege Helden frei (WASD), baue Versorgungspylone, nutze Organik für lebende Truppen und zerstöre die Archon-Zitadelle, um Terra Nova zu erobern.", "فرقك تخوض المعركة! حرّك الأبطال (WASD)، وابنِ أعمدة الإمداد، واستخدم المادة العضوية للوحدات الحية، ودمّر قلعة الأركون لفتح تيرا نوفا.");
            Add(d, "tn.hud.battle_started_goal_tn",
                "Goal: Destroy the Archon Citadel on Terra Nova (NE)", "Objetivo: Destruir a Cidadela Arconde em Terra Nova (NE)", "Objetivo: Destruir a Cidadela Arconde em Terra Nova (NE)", "目标：摧毁新地球的执政官堡垒（东北）", "Objectif : Détruire la citadelle Archonte sur Terra Nova (NE)", "Ziel: Archon-Zitadelle auf Terra Nova zerstören (NO)", "الهدف: تدمير قلعة الأركون في تيرا نوفا (شمال شرق)");

            // =========================================================================
            // BRIEFING MODAL ADDITIONS (briefing.* Wave 4) (11)
            // =========================================================================
            Add(d, "briefing.hazard_cryo",
                "Cryo Storm", "Tempestade Criogênica", "Tempestade Criogénica", "冰霜风暴", "Tempête cryogénique", "Kryosturm", "عاصفة جليدية");
            Add(d, "briefing.intel_relays",
                "Relays: {0}", "Relés: {0}", "Relés: {0}", "中继站：{0}", "Relais : {0}", "Relais: {0}", "المرحلات: {0}");
            Add(d, "briefing.intel_boss",
                "Neutral Boss: {0}", "Chefe Neutro: {0}", "Chefe Neutro: {0}", "中立首领：{0}", "Boss neutre : {0}", "Neutraler Boss: {0}", "الزعيم المحايد: {0}");
            Add(d, "briefing.mod_barracks_ground_title",
                "Ground Troops: {0} Classes + {1} Uniques + {2} Tactical", "Tropas Terrenas: {0} Classes + {1} Únicos + {2} Táticas", "Tropas Terrestres: {0} Classes + {1} Únicos + {2} Táticas", "地面部队：{0} 职业 + {1} 独特英雄 + {2} 战术单位", "Troupes au sol : {0} classes + {1} uniques + {2} tactiques", "Bodentruppen: {0} Klassen + {1} Einzigartige + {2} Taktisch", "القوات الأرضية: {0} فئات + {1} فريدون + {2} تكتيكية");
            Add(d, "briefing.mod_barracks_ground_desc",
                "All Arcana Classes, Unique Heroes, stealth infiltrators, and ground anti-air/anti-orbital batteries across 3 lanes!", "Todas as Classes Arcanas, Heróis Únicos, infiltradores furtivos e baterias antiaéreas/antiorbitais terrestres nas 3 rotas (Topo/Meio/Baixo)!", "Todas as Classes Arcanas, Heróis Únicos, infiltradores furtivos e baterias antiaéreas/antiorbitais terrestres nas 3 rotas (Topo/Meio/Baixo)!", "囊括全部奥术职业、独特英雄、潜行渗透者以及覆盖三线的地面防空/反轨道炮台！", "Toutes les classes arcaniques, héros uniques, infiltrateurs furtifs et batteries antiaériennes/antiorbitales sur les 3 voies !", "Alle Arkan-Klassen, einzigartige Helden, Tarninfiltratoren sowie Luft- und Orbitalabwehr auf allen 3 Linien!", "جميع الفئات الغامضة والأبطال الفريدين والمتسللين وبطاريات الدفاع الجوي والمداري عبر المسارات الثلاثة!");
            Add(d, "briefing.mod_monster_desc_counts",
                "{0} base + {1} tactical (Mecha-Raccoon, Sentinel Bee, Marsh Frog, Prism Flamingo, Warden, Carnivore Plant, Wyvern, Hydra, Titan, Heron, EMP Wasp, Purifier & Basalt Hound) with real skills!", "{0} base + {1} táticas (Guaxinim, Vespa, Sapo, Flamingo, Guardião Micélio, Planta de Vyr, Serpe, Hidra, Titã, Garça, Vespa EMP, Purificador e Cão de Basalto) com habilidades reais!", "{0} base + {1} táticas (Guaxinim, Vespa, Sapo, Flamingo, Guardião Micélio, Planta de Vyr, Serpe, Hidra, Titã, Garça, Vespa EMP, Purificador e Cão de Basalto) com habilidades reais!", "{0} 基础 + {1} 战术（机甲浣熊、哨兵蜂、沼泽蛙、棱镜火烈鸟、菌丝守卫、食肉植、飞龙、九头蛇、泰坦、苍鹭、EMP 黄蜂、净化者与玄武岩猎犬），均带真实技能！", "{0} de base + {1} tactiques (Raton méca, Abeille, Grenouille, Flamant prisme, Gardien, Plante carnivore, Wyverne, Hydre, Titan, Héron, Guêpe EMP, Purificateur et Chien de basalte) !", "{0} Basis + {1} taktische Kreaturen (Waschbär, Biene, Frosch, Flamingo, Wächter, Fleischfresser, Wyvern, Hydra, Titan, Reiher, EMP-Wespe, Läuterer & Basalthund) mit echten Fähigkeiten!", "{0} أساسية + {1} تكتيكية (راكون آلي، نحلة، ضفدع، فلامنغو، حارس، نبتة آكلة، وايفرن، هيدرا، عملاق، مالك الحزين، دبور EMP، مطهّر وكلب البازلت) بمهارات حقيقية!");
            Add(d, "briefing.mod_ship_desc_counts",
                "{0} Air + {1} Cosmic ({2} base + {3} tactical/orbital: includes Detector Probe, Drone Carrier, EMP Dart, Seraph Fighter & Gravity Corvette).", "{0} Aéreas + {1} Cósmicas ({2} base + {3} táticas/orbitais: inclui Sonda Detectora, Porta-Drones, Dardo EMP, Caça Serafim e Corveta Gravitacional).", "{0} Aéreas + {1} Cósmicas ({2} base + {3} táticas/orbitais: inclui Sonda Detetora, Porta-Drones, Dardo EMP, Caça Serafim e Corveta Gravitacional).", "{0} 空中 + {1} 宇宙（{2} 基础 + {3} 战术/轨道：含探测信标、无人机母舰、EMP 飞镖、炽天使战机与引力护卫舰）。", "{0} aériennes + {1} cosmiques ({2} de base + {3} tactiques/orbitales : sonde détectrice, porte-drones, dard EMP, chasseur séraphin et corvette gravitationnelle).", "{0} Luft + {1} Kosmos ({2} Basis + {3} taktisch/orbital: Detektorsonde, Drohnenträger, EMP-Pfeil, Seraph-Jäger & Gravitationskorvette).", "{0} جوية + {1} كونية ({2} أساسية + {3} تكتيكية/مدارية: تشمل مسبار الكشف وحاملة الدرونات وسهم EMP ومقاتلة سيراف وفرقاطة الجاذبية).");
            Add(d, "briefing.archon_fortress_desc_counts",
                "Cathedral Citadel, 4 Crimson Spire Towers, Crypt ({0} Ground exclusive/Lot D), Abyss Pit ({1} Monsters), and Orbital Dock ({2} Ships: {3} Air / {4} Cosmic).", "Cidadela Catedral, 4 Torres Espinho Carmesim, Cripta ({0} Terrenas exclusivas/Lote D), Fossa Abissal ({1} Monstros) e Doca Orbital ({2} Naves: {3} Aéreas / {4} Cósmicas).", "Cidadela Catedral, 4 Torres Espinho Carmesim, Cripta ({0} Terrestres exclusivas/Lote D), Fossa Abissal ({1} Monstros) e Doca Orbital ({2} Naves: {3} Aéreas / {4} Cósmicas).", "大教堂堡垒、4 座绯红尖塔、地穴（{0} 地面专属/D 批）、深渊兽坑（{1} 怪物）与轨道船坞（{2} 星舰：{3} 空中 / {4} 宇宙）。", "Citadelle cathédrale, 4 flèches cramoisies, Crypte ({0} unités sol exclusives), Fosse abyssale ({1} monstres) et Quai orbital ({2} vaisseaux : {3} air / {4} cosmos).", "Kathedralzitadelle, 4 Karminspitzen, Gruft ({0} exklusive Bodeneinheiten), Abgrundgrube ({1} Monster) und Orbitaldock ({2} Schiffe: {3} Luft / {4} Kosmos).", "قلعة الكاتدرائية و4 أبراج شوكية قرمزية والسرداب ({0} أرضية حصرية) وحفرة الهاوية ({1} وحوش) والرصيف المداري ({2} سفن: {3} جوية / {4} كونية).");
            Add(d, "briefing.rewards_sub_repeat_founding_first",
                "Repeat skirmish (20%) + Pending 1st Base Founding", "Escaramuça (20%) + 1a Fundação da Base pendente", "Escaramuça (20%) + 1a Fundação da Base pendente", "重复遭遇战（20%）+ 待完成首次基地奠基", "Escarmouche répétée (20 %) + 1re fondation de base en attente", "Wiederholungsgefecht (20 %) + 1. Basisgründung ausstehend", "مناوشة متكررة (20%) + تأسيس القاعدة الأولى معلّق");
            Add(d, "briefing.rewards_sub_repeat_founding",
                "Repeat skirmish (20%) + Pending Colony Founding", "Escaramuça (20%) + Fundação da Colônia pendente", "Escaramuça (20%) + Fundação da Colónia pendente", "重复遭遇战（20%）+ 待完成殖民地建立", "Escarmouche répétée (20 %) + fondation de colonie en attente", "Wiederholungsgefecht (20 %) + Koloniegründung ausstehend", "مناوشة متكررة (20%) + تأسيس المستعمرة معلّق");
            Add(d, "briefing.rewards_sub_battle_only",
                "Battle victory", "Vitória em batalha", "Vitória em batalha", "战斗胜利", "Victoire au combat", "Kampfsieg", "نصر في المعركة");

            // =========================================================================
            // PLANETARY CONQUEST COMMAND MODAL ADDITIONS (pc.* Wave 4) (61)
            // =========================================================================
            Add(d, "pc.anu_citadel_destroyed",
                "ANU CITADEL DESTROYED!", "CIDADELA ANU DESTRUÍDA!", "CIDADELA ANU DESTRUÍDA!", "ANU 堡垒已被摧毁！", "CITADELLE ANU DÉTRUITE !", "ANU-ZITADELLE ZERSTÖRT!", "دُمّرت قلعة ANU!");
            Add(d, "pc.anu_citadel_status",
                "ANU SOVEREIGN CITADEL: {0}/{1} HP (Lv.{2})  |  Solar Towers: {3} (Lv.{4})  |  Waves: #{5}", "CIDADELA SOBERANA ANU: {0}/{1} Vida (Nv.{2})  |  Torres Solares: {3} (Nv.{4})  |  Ondas ANU: #{5}", "CIDADELA SOBERANA ANU: {0}/{1} Vida (Nv.{2})  |  Torres Solares: {3} (Nv.{4})  |  Vagas ANU: #{5}", "ANU 主权堡垒：{0}/{1} 生命（{2} 级） |  太阳塔：{3}（{4} 级） |  ANU 波次：#{5}", "CITADELLE SOUVERAINE ANU : {0}/{1} PV (Niv.{2})  |  Tours solaires : {3} (Niv.{4})  |  Vagues : #{5}", "ANU-ZITADELLE: {0}/{1} LP (St.{2})  |  Solartürme: {3} (St.{4})  |  Wellen: #{5}", "قلعة ANU السيادية: {0}/{1} صحة (م.{2})  |  الأبراج الشمسية: {3} (م.{4})  |  الموجات: #{5}");
            Add(d, "pc.br_forge_desc",
                "Expands sight, accelerates global research and lowers upgrade costs.", "Amplia visão, acelera pesquisas globais e reduz o custo de melhorias.", "Amplia a visão, acelera pesquisas globais e reduz o custo de melhorias.", "扩大视野，加速全局研究并降低升级费用。", "Étend la vision, accélère la recherche globale et réduit les coûts d'amélioration.", "Erweitert die Sicht, beschleunigt Forschung und senkt Ausbaukosten.", "يوسّع الرؤية ويسرّع الأبحاث ويخفض تكاليف الترقية.");
            Add(d, "pc.br_general_altar_desc",
                "Speeds up Archon General revival, raises bonus HP and reinforces the Altar.", "Acelera o retorno dos Generais Arconde, eleva a Vida bônus e reforça o Altar.", "Acelera o retorno dos Generais Arconde, eleva a Vida bónus e reforça o Altar.", "加快执政官将军复活，提升额外生命值并强化祭坛。", "Accélère la réanimation des généraux Archontes, augmente les PV bonus et renforce l'autel.", "Beschleunigt die Wiederbelebung der Archon-Generäle, erhöht Bonus-LP und stärkt den Altar.", "يسرّع عودة قادة الأركون ويرفع الصحة الإضافية ويعزز المذبح.");
            Add(d, "pc.br_sanctum_desc",
                "Expands sight, caster/healing aura potency and unlocks Primordial Core & Uniques.", "Amplia visão, potência da aura/conjuradores e libera Núcleo Primordial e Únicos.", "Amplia a visão, potência da aura/conjuradores e liberta Núcleo Primordial e Únicos.", "扩大视野、强化治疗光环与施法者威力，并解锁原始核心与独特英雄。", "Étend la vision, la puissance des auras/lanceurs et débloque le Cœur primordial et les uniques.", "Erweitert Sicht, Aura-/Heilkraft und schaltet Urkern & Einzigartige frei.", "يوسّع الرؤية ويعزز هالة الشفاء والسحرة ويفتح النواة البدائية والفريدين.");
            Add(d, "pc.br_short_archon_barracks",
                "Crypt", "Cripta", "Cripta", "地穴", "Crypte", "Gruft", "السرداب");
            Add(d, "pc.br_short_archon_citadel",
                "Cathedral Citadel", "Cidadela Catedral", "Cidadela Catedral", "大教堂堡垒", "Citadelle cathédrale", "Kathedralzitadelle", "قلعة الكاتدرائية");
            Add(d, "pc.br_short_archon_forge",
                "Warp Forge", "Forja de Distorção", "Forja de Distorção", "跃迁锻炉", "Forge de distorsion", "Warpschmiede", "مسبك الطي");
            Add(d, "pc.br_short_archon_hangar",
                "Dock", "Doca", "Doca", "船坞", "Quai", "Raumdock", "الرصيف");
            Add(d, "pc.br_short_archon_monster",
                "Abyss Pit", "Fossa", "Fossa", "深渊坑", "Fosse abyssale", "Abgrundgrube", "الحفرة");
            Add(d, "pc.br_short_archon_pylon",
                "Pylon", "Pilar", "Pilar", "晶塔", "Pylône", "Leerenpylon", "العمود");
            Add(d, "pc.br_short_archon_refinery",
                "Extractor", "Extrator", "Extrator", "提取器", "Extracteur", "Extraktor", "المستخرج");
            Add(d, "pc.br_short_archon_sanctum",
                "War Obelisk", "Obelisco", "Obelisco", "战争方尖碑", "Obélisque de guerre", "Kriegsobelisk", "المسلة");
            Add(d, "pc.br_short_archon_tower",
                "Spire", "Espinho", "Espinho", "尖刺塔", "Flèche", "Spitze", "البرج الشوكي");
            Add(d, "pc.br_short_forge",
                "Forge", "Forja", "Forja", "锻炉", "Forge", "Schmiede", "المسبك");
            Add(d, "pc.br_short_general_altar",
                "Altar", "Altar", "Altar", "祭坛", "Autel", "Altar", "المذبح");
            Add(d, "pc.br_short_sanctum",
                "Lyceum", "Liceu", "Liceu", "学院", "Lycée", "Lyzeum", "المعهد");
            Add(d, "pc.br_short_supply_pylon",
                "Obelisk", "Obelisco", "Obelisco", "方尖碑", "Obélisque", "Ätherobelisk", "المسلة");
            Add(d, "pc.br_supply_pylon_desc",
                "Expands ANU supply network with extra supply per Aether Obelisk (Lv.2-5).", "Expande a rede de suprimento ANU com bônus extra por Obelisco de Éter (Nv.2-5).", "Expande a rede de suprimento ANU com bónus extra por Obelisco de Éter (Nv.2-5).", "扩展 ANU 补给网络，每座以太方尖碑提供额外补给（2-5 级）。", "Étend le réseau de ravitaillement ANU avec un bonus par obélisque d'éther (Niv.2-5).", "Erweitert das ANU-Versorgungsnetz mit Bonus pro Ätherobelisk (St.2-5).", "يوسّع شبكة إمداد ANU مع مكافأة إضافية لكل مسلة أثير (م.2-5).");
            Add(d, "pc.br_void_barracks_desc",
                "Unlocks abyssal legions, Phase Wraith, Reaper, Astral Vanguard & Abyssal Flak.", "Desbloqueia legiões abissais, Espectro de Fase, Ceifador, Vanguarda Astral e Flak Abissal.", "Desbloqueia legiões abissais, Espectro de Fase, Ceifador, Vanguarda Astral e Artilharia Abissal.", "解锁深渊军团、相位幽魂、收割者、星界先锋与深渊防空。", "Débloque légions abyssales, Spectre de phase, Faucheur, Avant-garde astrale et DCA abyssale.", "Schaltet Abgrundlegionen, Phasengeist, Schnitter, Astralvorhut & Abgrundflak frei.", "يفتح جحافل الهاوية وشبح الطور والحاصد والطليعة النجمية ومدافع الهاوية.");
            Add(d, "pc.br_void_hangar_desc",
                "Unlocks Scythes, Siphon Frigate, Cosmic ships (Lv.3+) & World Eater.", "Desbloqueia Foices, Fragata Sifão, naves Cósmicas (Nv.3+) e Devorador de Mundos.", "Desbloqueia Foices, Fragata Sifão, naves Cósmicas (Nv.3+) e Devorador de Mundos.", "解锁镰刀战机、虹吸护卫舰、宇宙层星舰（3级+）与吞世者。", "Débloque Faux, Frégate siphon, vaisseaux cosmiques (Niv.3+) et Dévoreur de mondes.", "Schaltet Sensen, Siphonfregatte, kosmische Schiffe (St.3+) & Weltenfresser frei.", "يفتح المناجل وفرقاطة السحب والسفن الكونية (م.3+) وآكل العوالم.");
            Add(d, "pc.br_void_monster_desc",
                "Unlocks corrupted beasts, Cosmic Eye Detector, Anti-Air Webber & Hollow Knight.", "Desbloqueia feras corrompidas, Olho Cósmico Detector, Aracno Antiaéreo e Cavaleiro Oco.", "Desbloqueia feras corrompidas, Olho Cósmico Detetor, Aracno Antiaéreo e Cavaleiro Oco.", "解锁腐化巨兽、宇宙之眼探测器、防空织网者与空洞骑士。", "Débloque bêtes corrompues, Œil cosmique détecteur, Tisseur antiaérien et Chevalier creux.", "Schaltet verderbte Bestien, Kosmisches Auge, Luftabwehr-Weber & Hohlen Ritter frei.", "يفتح الوحوش الفاسدة وعين الكون الكاشفة وناسج الدفاع الجوي والفارس الأجوف.");
            Add(d, "pc.br_void_pylon_desc",
                "Expands Archon supply network with extra supply per Siphon Pylon (Lv.2-5).", "Expande a rede de suprimento Arconde com bônus extra por Pilar de Sifão (Nv.2-5).", "Expande a rede de suprimento Arconde com bónus extra por Pilar de Sifão (Nv.2-5).", "扩展执政官补给网络，每座虹吸晶塔提供额外补给（2-5 级）。", "Étend le réseau de ravitaillement Archonte avec un bonus par pylône siphon (Niv.2-5).", "Erweitert das Archon-Versorgungsnetz mit Bonus pro Siphonpylon (St.2-5).", "يوسّع شبكة إمداد الأركون مع مكافأة إضافية لكل عمود سحب (م.2-5).");
            Add(d, "pc.br_void_refinery_desc",
                "Increases carry capacity and harvest speed for Archon Drones across Crystals, Metals & Organic.", "Aumenta carga e velocidade dos Drones Arconde em Cristais, Metais e Orgânico.", "Aumenta a carga e velocidade dos Drones Arconde em Cristais, Metais e Orgânico.", "提升执政官无人机采集水晶、金属与有机质的载重与速度。", "Augmente capacité et vitesse des drones Archontes sur cristaux, métaux et organique.", "Erhöht Tragkraft & Tempo der Archon-Drohnen bei Kristall, Metall & Organik.", "يزيد سعة وسرعة درونات الأركون في البلورات والفلزات والمادة العضوية.");
            Add(d, "pc.br_void_sanctum_desc",
                "Expands sight, caster/healing aura potency and unlocks mystic Archon troops.", "Amplia visão, potência da aura/conjuradores e libera tropas místicas Arconde.", "Amplia a visão, potência da aura/conjuradores e liberta tropas místicas Arconde.", "扩大视野、强化光环与施法者威力，并解锁神秘执政官部队。", "Étend la vision, la puissance des auras/lanceurs et débloque les troupes mystiques Archontes.", "Erweitert Sicht, Aura-/Heilkraft und schaltet mystische Archon-Truppen frei.", "يوسّع الرؤية ويعزز هالة الشفاء والسحرة ويفتح قوات الأركون الغامضة.");
            Add(d, "pc.econ_army_org",
                "COMBAT ({0} liv. | {1}+{2} org)", "COMBATE ({0} viv. | {1}+{2} org)", "COMBATE ({0} viv. | {1}+{2} org)", "作战 ({0} 生物 | {1}+{2} 有机)", "COMBAT ({0} viv. | {1}+{2} org)", "KAMPF ({0} leb. | {1}+{2} org)", "القتال ({0} حي | {1}+{2} عضوي)");
            Add(d, "pc.econ_miners_org",
                "MINERS ({0} org.)", "COLETORES ({0} org.)", "TRABALH. ({0} org.)", "采集 ({0} 有机)", "OUVRIERS ({0} org.)", "SAMMLER ({0} org.)", "العمال ({0} عضوي)");
            Add(d, "pc.econ_organic_sub",
                "ORGANIC ({0} harv. | {1})", "ORGÂNICO ({0} col. | {1})", "ORGÂNICO ({0} col. | {1})", "有机质 ({0} 采 | {1})", "ORGANIQUE ({0} réc. | {1})", "ORGANIK ({0} Sam. | {1})", "عضوي ({0} جام. | {1})");
            Add(d, "pc.econ_organic_tip",
                "Stored Organic: {0}\nEstimated rate: {1}/min ({2} active harvester(s))\nLiving troops: {3} ({4} org.) | Queued: {5} org.", "Orgânico em estoque: {0}\nTaxa estimada: {1}/min ({2} coletor(es) ativos)\nTropas vivas: {3} ({4} org.) | Na fila: {5} org.", "Orgânico em armazém: {0}\nTaxa estimada: {1}/min ({2} coletor(es) ativos)\nTropas vivas: {3} ({4} org.) | Em fila: {5} org.", "有机质库存：{0}\n预计速率：{1}/分钟（{2} 名活跃采集者）\n存活部队：{3}（{4} 有机）| 队列：{5} 有机。", "Organique stocké : {0}\nTaux estimé : {1}/min ({2} récolteur(s) actif(s))\nTroupes vivantes : {3} ({4} org.) | En file : {5} org.", "Organik-Vorrat: {0}\nGeschätzte Rate: {1}/min ({2} aktive Sammler)\nLebende Truppen: {3} ({4} org.) | Warteschlange: {5} org.", "العضوي المخزن: {0}\nالمعدل المقدر: {1}/د ({2} جامع نشط)\nالقوات الحية: {3} ({4} عضوي) | بالصف: {5} عضوي.");
            Add(d, "pc.econ_upkeep_off",
                "UPKEEP (OFF)", "MANUT. (DESAT.)", "MANUT. (DESAT.)", "维护（关闭）", "ENTRETIEN (DÉSACT.)", "UNTERHALT (AUS)", "الصيانة (معطلة)");
            Add(d, "pc.global_queue_empty_void",
                "No items in Archon production queues.", "Nenhum item em produção nas estruturas Arconde.", "Nenhum item em produção nas estruturas Arconde.", "执政官建筑生产队列为空。", "Aucun élément dans les files de production Archonte.", "Keine Einträge in den Archon-Produktionsschlangen.", "لا توجد عناصر في صفوف إنتاج الأركون.");
            Add(d, "pc.head_anu_intel_ground",
                "ANU ALLIANCE CLASSES & UNIQUE HEROES ({0})", "CLASSES E HERÓIS ÚNICOS DA ALIANÇA ANU ({0})", "CLASSES E HERÓIS ÚNICOS DA ALIANÇA ANU ({0})", "ANU 联盟职业与独特英雄（{0}）", "CLASSES ET HÉROS UNIQUES DE L'ALLIANCE ANU ({0})", "ANU-ALLIANZ-KLASSEN & EINZIGARTIGE HELDEN ({0})", "فئات تحالف ANU والأبطال الفريدون ({0})");
            Add(d, "pc.head_anu_intel_monsters",
                "ANU ALLIED MONSTERS ({0})", "MONSTROS ALIADOS ANU ({0})", "MONSTROS ALIADOS ANU ({0})", "ANU 盟军怪物（{0}）", "MONSTRES ALLIÉS ANU ({0})", "VERBÜNDETE ANU-MONSTER ({0})", "وحوش ANU المتحالفة ({0})");
            Add(d, "pc.head_anu_intel_ships",
                "ANU STARFLEET SHIPS ({0})", "NAVES DA FROTA ESTELAR ANU ({0})", "NAVES DA FROTA ESTELAR ANU ({0})", "ANU 星际舰队（{0}）", "VAISSEAUX DE LA FLOTTE ANU ({0})", "ANU-STERNENFLOTTENSCHIFFE ({0})", "سفن أسطول ANU النجمي ({0})");
            Add(d, "pc.head_void_monsters",
                "ABYSSAL MONSTER PIT ({0} CREATURES & TACTICALS)", "FOSSA ABISSAL DE MONSTROS ({0} CRIATURAS & TÁTICAS)", "FOSSA ABISSAL DE MONSTROS ({0} CRIATURAS & TÁTICAS)", "深渊怪物坑（{0} 生物与战术）", "FOSSE ABYSSALE DE MONSTRES ({0} CRÉATURES & TACTIQUES)", "ABGRUND-MONSTERGRUBE ({0} KREATUREN & TAKTIK)", "حفرة وحوش الهاوية ({0} مخلوقات وتكتيكيات)");
            Add(d, "pc.head_void_ships",
                "ARCHON ORBITAL DOCK ({0} AIR & COSMIC SHIPS)", "DOCA ORBITAL ARCONDE ({0} NAVES AÉREAS & CÓSMICAS)", "DOCA ORBITAL ARCONDE ({0} NAVES AÉREAS & CÓSMICAS)", "执政官轨道船坞（{0} 空中与宇宙星舰）", "QUAI ORBITAL ARCHONTE ({0} VAISSEAUX AIR & COSMOS)", "ARCHON-ORBITALDOCK ({0} LUFT- & KOSMOSSCHIFFE)", "رصيف الأركون المداري ({0} سفن جوية وكونية)");
            Add(d, "pc.head_void_tech_tree",
                "ARCHON TECH TREE (TIER 1 to TIER 5)", "ÁRVORE TECNOLÓGICA ARCONDE (NÍVEL 1 a NÍVEL 5)", "ÁRVORE TECNOLÓGICA ARCONDE (NÍVEL 1 a NÍVEL 5)", "执政官科技树（1 阶至 5 阶）", "ARBRE TECHNOLOGIQUE ARCHONTE (PALIER 1 à 5)", "ARCHON-TECHBAUM (RANG 1 bis 5)", "شجرة تقنية الأركون (رتبة 1 إلى 5)");
            Add(d, "pc.head_void_workers",
                "ARCHON HARVESTER (VOID DRONE)", "COLETOR ARCONDE (DRONE DO VAZIO)", "COLETOR ARCONDE (DRONE DO VAZIO)", "执政官采集者（虚空无人机）", "RÉCOLTEUR ARCHONTE (DRONE DU NÉANT)", "ARCHON-SAMMLER (LEERENDROHNE)", "حاصدة الأركون (درون الفراغ)");
            Add(d, "pc.kicker_archon",
                "ARCHON BASE TACTICAL COMMAND | STARCRAFT + LOL + WARCRAFT", "CENTRAL TÁTICA DA BASE ARCONDE | STARCRAFT + LOL + WARCRAFT", "CENTRAL TÁTICA DA BASE ARCONDE | STARCRAFT + LOL + WARCRAFT", "执政官基地战术指挥 | STARCRAFT + LOL + WARCRAFT", "COMMANDEMENT TACTIQUE ARCHONTE | STARCRAFT + LOL + WARCRAFT", "ARCHON-BASIS TAKTIKZENTRALE | STARCRAFT + LOL + WARCRAFT", "القيادة التكتيكية لقاعدة الأركون | STARCRAFT + LOL + WARCRAFT");
            Add(d, "pc.stat_citadel_v2",
                "HP x{0:0.00} | +{1:0} Arm. | +{2} Sup. | DMG x{3:0.00}", "Vida x{0:0.00} | +{1:0} Arm. | +{2} Sup. | Dano x{3:0.00}", "Vida x{0:0.00} | +{1:0} Arm. | +{2} Sup. | Dano x{3:0.00}", "生命 x{0:0.00} | +{1:0} 护甲 | +{2} 补给 | 伤害 x{3:0.00}", "PV x{0:0.00} | +{1:0} Arm. | +{2} Rav. | Dég. x{3:0.00}", "LP x{0:0.00} | +{1:0} Rüst. | +{2} Vers. | Sch. x{3:0.00}", "صحة x{0:0.00} | +{1:0} درع | +{2} إمد. | ضرر x{3:0.00}");
            Add(d, "pc.stat_cosmic_ready",
                " | Cosmic ACTIVE", " | Cósmica ATIVA", " | Cósmica ATIVA", " | 宇宙层已激活", " | Cosmique ACTIVE", " | Kosmos AKTIV", " | الكونية نشطة");
            Add(d, "pc.stat_default_cosmic",
                "Troops +{0:0}% HP/DMG | Tier {1}{2}", "Tropas +{0:0}% Vida/Dano | Nível {1}{2}", "Tropas +{0:0}% Vida/Dano | Nível {1}{2}", "部队 +{0:0}% 生命/伤害 | {1} 阶{2}", "Troupes +{0:0}% PV/Dég. | Palier {1}{2}", "Truppen +{0:0}% LP/Schaden | Rang {1}{2}", "القوات +{0:0}% صحة/ضرر | رتبة {1}{2}");
            Add(d, "pc.stat_forge",
                "HP x{0:0.00} | +{1:0.#}m Sight | +{2}% spd | -{3}% cost", "Vida x{0:0.00} | +{1:0.#}m Visão | +{2}% vel. | -{3}% custo", "Vida x{0:0.00} | +{1:0.#}m Visão | +{2}% vel. | -{3}% custo", "生命 x{0:0.00} | +{1:0.#}m 视野 | +{2}% 速 | -{3}% 耗", "PV x{0:0.00} | +{1:0.#}m Vision | +{2}% vit. | -{3}% coût", "LP x{0:0.00} | +{1:0.#}m Sicht | +{2}% Tempo | -{3}% Kost.", "صحة x{0:0.00} | +{1:0.#}م رؤية | +{2}% سرعة | -{3}% تكلفة");
            Add(d, "pc.stat_general_altar",
                "HP x{0:0.00} | +{1} Arm. | +{2}% revive | +{3}% Gen. HP", "Vida x{0:0.00} | +{1} Arm. | +{2}% retorno | +{3}% Vida Gen.", "Vida x{0:0.00} | +{1} Arm. | +{2}% retorno | +{3}% Vida Gen.", "生命 x{0:0.00} | +{1} 护甲 | +{2}% 复活 | +{3}% 将军生命", "PV x{0:0.00} | +{1} Arm. | +{2}% résurr. | +{3}% PV Gén.", "LP x{0:0.00} | +{1} Rüst. | +{2}% Wiederb. | +{3}% Gen.-LP", "صحة x{0:0.00} | +{1} درع | +{2}% إحياء | +{3}% صحة القادة");
            Add(d, "pc.stat_refinery_v2",
                "+{0} carry (+{1} met.) | Speed x{2:0.00}", "+{0} carga (+{1} met.) | Vel x{2:0.00}", "+{0} carga (+{1} met.) | Vel x{2:0.00}", "+{0} 载重（+{1} 金属）| 速度 x{2:0.00}", "+{0} charge (+{1} mét.) | Vit. x{2:0.00}", "+{0} Ladung (+{1} Met.) | Tempo x{2:0.00}", "+{0} حمولة (+{1} فلز) | سرعة x{2:0.00}");
            Add(d, "pc.stat_sanctum",
                "HP x{0:0.00} | +{1:0.#}m Sight | +{2}% heal/aura", "Vida x{0:0.00} | +{1:0.#}m Visão | +{2}% cura/aura", "Vida x{0:0.00} | +{1:0.#}m Visão | +{2}% cura/aura", "生命 x{0:0.00} | +{1:0.#}m 视野 | +{2}% 治疗/光环", "PV x{0:0.00} | +{1:0.#}m Vision | +{2}% soin/aura", "LP x{0:0.00} | +{1:0.#}m Sicht | +{2}% Heil./Aura", "صحة x{0:0.00} | +{1:0.#}م رؤية | +{2}% شفاء/هالة");
            Add(d, "pc.stat_supply_pylon",
                "HP x{0:0.00} | +{1} Arm. | +{2} Sup./{3}", "Vida x{0:0.00} | +{1} Arm. | +{2} Sup./{3}", "Vida x{0:0.00} | +{1} Arm. | +{2} Sup./{3}", "生命 x{0:0.00} | +{1} 护甲 | +{2} 补给/{3}", "PV x{0:0.00} | +{1} Arm. | +{2} Rav./{3}", "LP x{0:0.00} | +{1} Rüst. | +{2} Vers./{3}", "صحة x{0:0.00} | +{1} درع | +{2} إمد./{3}");
            Add(d, "pc.stat_tower_v2",
                "DMG x{0:0.00} | +{1:0.#}m rng | CD x{2:0.00} | Splash {3:0.#}m{4}", "Dano x{0:0.00} | +{1:0.#}m alc | Recarga x{2:0.00} | Área {3:0.#}m{4}", "Dano x{0:0.00} | +{1:0.#}m alc | Recarga x{2:0.00} | Área {3:0.#}m{4}", "伤害 x{0:0.00} | +{1:0.#}m 射程 | 冷却 x{2:0.00} | 溅射 {3:0.#}m{4}", "Dég. x{0:0.00} | +{1:0.#}m portée | Rech. x{2:0.00} | Zone {3:0.#}m{4}", "Sch. x{0:0.00} | +{1:0.#}m Rw. | Abkl. x{2:0.00} | Fläche {3:0.#}m{4}", "ضرر x{0:0.00} | +{1:0.#}م مدى | تهدئة x{2:0.00} | نطاق {3:0.#}م{4}");
            Add(d, "pc.tab_anu_intel",
                "ANU INTEL", "INTEL ANU", "INTEL ANU", "ANU 情报", "RENS. ANU", "ANU-INFO", "استخبارات ANU");
            Add(d, "pc.tab_void_troops",
                "TROOPS ({0})", "TROPAS ({0})", "TROPAS ({0})", "部队 ({0})", "TROUPES ({0})", "TRUPPEN ({0})", "القوات ({0})");
            Add(d, "pc.tech_unlocked_units",
                "{0} unlocked", "{0} liberadas", "{0} desbloqueadas", "解锁 {0} 项", "{0} débloquées", "{0} freigeschaltet", "{0} مفتوحة");
            Add(d, "pc.tech_unlocked_units_tip",
                "Unlocked units: {0}", "Unidades liberadas: {0}", "Unidades desbloqueadas: {0}", "已解锁单位：{0}", "Unités débloquées : {0}", "Freigeschaltete Einheiten: {0}", "الوحدات المفتوحة: {0}");
            Add(d, "pc.tip_need_branch_lv",
                "Requires {0} Lv.{1}+ (current: Lv.{2}).", "Requer {0} Nv.{1}+ (atual: Nv.{2}).", "Requer {0} Nv.{1}+ (atual: Nv.{2}).", "需要 {0} 达到 {1}+ 级（当前：{2} 级）。", "Requiert {0} Niv.{1}+ (actuel : Niv.{2}).", "Erfordert {0} St.{1}+ (aktuell: St.{2}).", "يتطلب {0} مستوى {1}+ (الحالي: {2}).");
            Add(d, "pc.tip_need_building",
                "Build first: {0}.", "Construa primeiro: {0}.", "Construa primeiro: {0}.", "请先建造：{0}。", "Construisez d'abord : {0}.", "Zuerst bauen: {0}.", "ابنِ أولًا: {0}.");
            Add(d, "pc.tip_need_citadel",
                "Requires Citadel Lv.{0}+ (current: Lv.{1}).", "Requer Cidadela Nv.{0}+ (atual: Nv.{1}).", "Requer Cidadela Nv.{0}+ (atual: Nv.{1}).", "需要堡垒 {0}+ 级（当前：{1} 级）。", "Requiert Citadelle Niv.{0}+ (actuel : Niv.{1}).", "Erfordert Zitadelle St.{0}+ (aktuell: St.{1}).", "يتطلب القلعة مستوى {0}+ (الحالي: {1}).");
            Add(d, "pc.tip_need_metals",
                "Insufficient metal: {0}/{1}.", "Metal insuficiente: {0}/{1}.", "Metal insuficiente: {0}/{1}.", "金属不足：{0}/{1}。", "Métal insuffisant : {0}/{1}.", "Nicht genug Metall: {0}/{1}.", "الفلزات غير كافية: {0}/{1}.");
            Add(d, "pc.tip_need_minerals",
                "Insufficient crystals: {0}/{1}.", "Cristais insuficientes: {0}/{1}.", "Cristais insuficientes: {0}/{1}.", "水晶不足：{0}/{1}。", "Cristaux insuffisants : {0}/{1}.", "Nicht genug Kristalle: {0}/{1}.", "البلورات غير كافية: {0}/{1}.");
            Add(d, "pc.tip_need_organic",
                "Not enough Organic: {0}/{1}.", "Orgânico insuficiente: {0}/{1}.", "Orgânico insuficiente: {0}/{1}.", "有机质不足：{0}/{1}。", "Organique insuffisant : {0}/{1}.", "Nicht genug Organik: {0}/{1}.", "المادة العضوية غير كافية: {0}/{1}.");
            Add(d, "pc.unit_pylon_anu",
                "Obelisk", "Obelisco", "Obelisco", "方尖碑", "Obélisque", "Ätherobelisk", "المسلة");
            Add(d, "pc.unit_pylon_void",
                "Pylon", "Pilar", "Pilar", "晶塔", "Pylône", "Leerenpylon", "العمود");
            Add(d, "pc.wave_keep_one",
                "At least 1 unit must remain in the auto wave roster ({0} kept).", "Pelo menos 1 unidade deve permanecer na escalação automática ({0} mantido).", "Pelo menos 1 unidade deve permanecer na formação automática ({0} mantido).", "自动波次阵容中必须至少保留 1 个单位（已保留 {0}）。", "Au moins 1 unité doit rester dans la vague automatique ({0} conservé).", "Mindestens 1 Einheit muss in der automatischen Welle bleiben ({0} behalten).", "يجب بقاء وحدة واحدة على الأقل في تشكيلة الموجة التلقائية (تم الاحتفاظ بـ {0}).");

            // =========================================================================
            // CONQUEST HUD OVERHAUL & TOOLTIPS (hud.*) (30)
            // =========================================================================
            Add(d, "hud.gq_scroll_tip",
                "<b>Global Queue</b>\nScroll to view all orders. Right-click to cancel.", "<b>Fila Global</b>\nRole para ver todas as ordens. Botão direito cancela.", "<b>Fila Global</b>\nDesloque para ver todas as ordens. Botão direito cancela.", "<b>全局队列</b>\n滚动查看全部命令。右键取消。", "<b>File globale</b>\nFaites défiler pour voir tous les ordres. Clic droit annule.", "<b>Globale Schlange</b>\nScrollen für alle Befehle. Rechtsklick bricht ab.", "<b>القائمة العامة</b>\nمرّر لعرض كل الأوامر. انقر يمينًا للإلغاء.");
            Add(d, "hud.org_tip",
                "<b>Organic Matter</b>\nUsed for living troops and biological upgrades. Harvested by organic collectors.", "<b>Matéria Orgânica</b>\nUsada em tropas vivas e melhorias biológicas. Coletada por extratores orgânicos.", "<b>Matéria Orgânica</b>\nUsada em tropas vivas e melhorias biológicas. Recolhida por extratores orgânicos.", "<b>有机质</b>\n用于生物兵种与生命科技升级。由有机采集单位采集。", "<b>Matière organique</b>\nUtilisée pour les troupes vivantes et améliorations biologiques. Récoltée par les extracteurs organiques.", "<b>Organische Materie</b>\nFür lebende Truppen und biologische Ausbauten. Von organischen Sammlern geerntet.", "<b>المادة العضوية</b>\nتُستخدم للقوات الحية والترقيات الحيوية. تجمعها حاصدات المادة العضوية.");
            Add(d, "hud.speed_tip",
                "<b>Match Speed</b>\nClick to cycle: 1x / 1.5x / 2x.", "<b>Velocidade da Partida</b>\nClique para alternar: 1x / 1,5x / 2x.", "<b>Velocidade da Partida</b>\nClique para alternar: 1x / 1,5x / 2x.", "<b>比赛速度</b>\n点击切换：1x / 1.5x / 2x。", "<b>Vitesse de la partie</b>\nCliquez pour alterner : 1x / 1,5x / 2x.", "<b>Spieltempo</b>\nKlicken zum Wechseln: 1x / 1,5x / 2x.", "<b>سرعة المباراة</b>\nانقر للتبديل: 1x / 1.5x / 2x.");
            Add(d, "hud.free_move_on",
                "Hero Free Move (WASD): ON", "Movimento do Herói (WASD): ATIVO", "Movimento do Herói (WASD): ATIVO", "英雄自由移动 (WASD)：开", "Dépl. libre héros (WASD) : ACTIVÉ", "Freie Heldenbewegung (WASD): EIN", "حركة البطل الحرة (WASD): تشغيل");
            Add(d, "hud.free_move_off",
                "Hero Free Move (WASD): OFF", "Movimento do Herói (WASD): DESATIVADO", "Movimento do Herói (WASD): DESATIVADO", "英雄自由移动 (WASD)：关", "Dépl. libre héros (WASD) : DÉSACTIVÉ", "Freie Heldenbewegung (WASD): AUS", "حركة البطل الحرة (WASD): إيقاف");
            Add(d, "hud.minimap_ping_tip",
                "<b>Tactical Ping</b>\nClick minimap or terrain to signal an alert.", "<b>Sinal Tático</b>\nClique no minimapa ou no terreno para emitir um alerta.", "<b>Sinal Tático</b>\nClique no minimapa ou no terreno para emitir um alerta.", "<b>战术信号</b>\n点击小地图或地面发出警报标记。", "<b>Signal tactique</b>\nCliquez sur la minicarte ou le terrain pour alerter.", "<b>Taktisches Signal</b>\nAuf Minikarte oder Gelände klicken, um zu markieren.", "<b>إشارة تكتيكية</b>\nانقر على الخريطة المصغرة أو التضاريس لإرسال تنبيه.");
            Add(d, "hud.minimap_home_tip",
                "<b>Center on Base</b>\nJumps the camera back to your main base.", "<b>Centralizar na Base</b>\nRetorna a câmera para sua base principal.", "<b>Centrar na Base</b>\nRetorna a câmara para a sua base principal.", "<b>聚焦基地</b>\n将视角切回你的主基地。", "<b>Centrer sur la base</b>\nRamène la caméra vers votre base principale.", "<b>Auf Basis zentrieren</b>\nSetzt die Kamera auf Ihre Hauptbasis zurück.", "<b>التركيز على القاعدة</b>\nيعيد الكاميرا إلى قاعدتك الرئيسية.");
            Add(d, "hud.minimap_cam_lock_tip",
                "<b>Toggle Camera Follow</b>\nLocks or unlocks camera tracking on your hero.", "<b>Alternar Seguir Câmera</b>\nTrava ou libera o acompanhamento do seu herói.", "<b>Alternar Seguir Câmara</b>\nBloqueia ou liberta o acompanhamento do seu herói.", "<b>切换镜头跟随</b>\n锁定或解除对英雄的镜头追踪。", "<b>Basculer suivi caméra</b>\nVerrouille ou libère le suivi de votre héros.", "<b>Kameraverfolgung umschalten</b>\nSperrt oder löst die Kamerafolge Ihres Helden.", "<b>تبديل تتبع الكاميرا</b>\nيثبّت أو يحرّر تتبع الكاميرا لبطلك.");
            Add(d, "hud.minimap_grid_tip",
                "<b>Toggle Tactical Grid</b>\nShows or hides minimap sector grid lines.", "<b>Alternar Grade Tática</b>\nExibe ou oculta as linhas de setor no minimapa.", "<b>Alternar Grelha Tática</b>\nMostra ou oculta as linhas de setor no minimapa.", "<b>切换战术网格</b>\n显示或隐藏小地图区域网格线。", "<b>Basculer grille tactique</b>\nAffiche ou masque la grille des secteurs sur la minicarte.", "<b>Taktisches Raster umschalten</b>\nZeigt oder verbirgt Sektorlinien auf der Minikarte.", "<b>تبديل الشبكة التكتيكية</b>\nيُظهر أو يُخفي خطوط القطاعات على الخريطة المصغرة.");
            Add(d, "hud.settings_cam_speed",
                "Camera Speed", "Velocidade da Câmera", "Velocidade da Câmara", "镜头速度", "Vitesse de la caméra", "Kamerageschwindigkeit", "سرعة الكاميرا");
            Add(d, "hud.settings_edge_pan",
                "Edge Panning", "Deslize nas Bordas", "Deslocamento nas Bordas", "边缘滚屏", "Défilement aux bords", "Randbewegung", "تحريك عند الحواف");
            Add(d, "hud.settings_confine_cursor",
                "Confine Cursor to Window", "Confinar Cursor à Janela", "Confinar Cursor à Janela", "将光标限制在窗口内", "Confiner le curseur à la fenêtre", "Mauszeiger im Fenster halten", "حصر المؤشر داخل النافذة");
            Add(d, "hud.continue",
                "Continue", "Continuar", "Continuar", "继续", "Continuer", "Weiter", "متابعة");
            Add(d, "hud.difficulty_normal_desc",
                "Balanced enemy economy and pacing for standard planetary assaults.", "Economia e ritmo inimigos equilibrados para ataques planetários padrão.", "Economia e ritmo inimigos equilibrados para ataques planetários padrão.", "均衡的敌军经济与节奏，适合标准行星突袭。", "Économie et rythme ennemis équilibrés pour un assaut standard.", "Ausgewogene Feindwirtschaft und Tempo für Standard-Eroberungen.", "اقتصاد وإيقاع متوازنان للعدو لهجمات الكواكب القياسية.");
            Add(d, "hud.difficulty_hard_desc",
                "Faster Archon waves, tougher garrisons, and stronger tactical pressure.", "Ondas Arcondes mais rápidas, guarnições resistentes e maior pressão tática.", "Vagas Arcondes mais rápidas, guarnições resistentes e maior pressão tática.", "更快的执政官波次、更顽强的守军与更强的战术压迫。", "Vagues Archontes plus rapides, garnisons renforcées et pression tactique accrue.", "Schnellere Archon-Wellen, stärkere Garnisonen und höherer taktischer Druck.", "موجات أركون أسرع وحاميات أقوى وضغط تكتيكي متزايد.");
            Add(d, "hud.difficulty_brutal_desc",
                "Relentless armada assaults, peak enemy economy, and minimal room for error.", "Ataques implacáveis da armada, economia inimiga máxima e margem mínima para erro.", "Ataques implacáveis da armada, economia inimiga máxima e margem mínima para erro.", "无情的舰队猛攻、满额敌方经济，几乎不容失误。", "Assauts acharnés de l'armada, économie ennemie maximale et marge d'erreur réduite.", "Gnadenlose Armada-Angriffe, maximale Feindwirtschaft und kaum Raum für Fehler.", "هجمات أسطول لا ترحم واقتصاد عدو في ذروته وهامش خطأ ضئيل للغاية.");
            Add(d, "hud.tab_all",
                "All", "Todos", "Todos", "全部", "Tous", "Alle", "الكل");
            Add(d, "hud.tab_core",
                "Core", "Núcleo", "Núcleo", "核心", "Noyau", "Kern", "الأساس");
            Add(d, "hud.tab_defenses",
                "Defenses", "Defesas", "Defesas", "防御", "Défenses", "Verteidigung", "الدفاعات");
            Add(d, "hud.tab_built",
                "Built", "Construídos", "Construídos", "已建", "Construits", "Gebaut", "المبنية");
            Add(d, "hud.search_placeholder",
                "Search...", "Buscar...", "Pesquisar...", "搜索...", "Rechercher...", "Suchen...", "بحث...");
            Add(d, "hud.search_count_fmt",
                "{0} / {1}", "{0} / {1}", "{0} / {1}", "{0} / {1}", "{0} / {1}", "{0} / {1}", "{0} / {1}");
            Add(d, "hud.selection_stats_dmg",
                "DMG", "DANO", "DANO", "伤害", "DÉG.", "SCH.", "ضرر");
            Add(d, "hud.selection_stats_arm",
                "ARM", "ARM.", "ARM.", "护甲", "ARM.", "RÜST.", "درع");
            Add(d, "hud.selection_stats_rng",
                "RNG", "ALC.", "ALC.", "射程", "PORT.", "RW.", "مدى");
            Add(d, "hud.selection_stats_spd",
                "SPD", "VEL.", "VEL.", "速度", "VIT.", "TEMPO", "سرعة");
            Add(d, "hud.resource_metals",
                "Metals", "Metais", "Metais", "金属", "Métaux", "Metalle", "فلزات");
            Add(d, "hud.resource_crystals",
                "Crystals", "Cristais", "Cristais", "水晶", "Cristaux", "Kristalle", "بلورات");
            Add(d, "hud.resource_organic",
                "Organic", "Orgânica", "Orgânica", "有机质", "Organique", "Organik", "عضوي");
            Add(d, "hud.resource_sovereigns",
                "Sovereigns", "Soberanos", "Soberanos", "主权币", "Souverains", "Souveräne", "عملة SOB");

            // =========================================================================
            // TIMED CONSTRUCTION & UPGRADES (pc.*, base_build.*, cmd.*) (27)
            // =========================================================================
            Add(d, "pc.upgrade_time_fmt",
                "Time: {0}", "Tempo: {0}", "Tempo: {0}", "耗时: {0}", "Durée : {0}", "Dauer: {0}", "الوقت: {0}");
            Add(d, "pc.upgrading_btn_fmt",
                "Upgrading {0}% ({1})", "Evoluindo {0}% ({1})", "A melhorar {0}% ({1})", "升级中 {0}% ({1})", "Amélioration {0} % ({1})", "Ausbau {0} % ({1})", "جاري الترقية {0}% ({1})");
            Add(d, "pc.upgrading_status_fmt",
                "Upgrading Lv.{0} · {1}% · {2}", "Evoluindo Nv.{0} · {1}% · {2}", "A melhorar Nv.{0} · {1}% · {2}", "正在升至 {0} 级 · {1}% · {2}", "Amélioration Niv.{0} · {1} % · {2}", "Ausbau St.{0} · {1} % · {2}", "جاري الترقية للمستوى {0} · {1}% · {2}");
            Add(d, "pc.upgrade_cancel_btn",
                "Cancel (75%)", "Cancelar (75%)", "Cancelar (75%)", "取消 (75%)", "Annuler (75 %)", "Abbrechen (75 %)", "إلغاء (75%)");
            Add(d, "pc.upgrade_cancel_tip_fmt",
                "Cancel upgrade of {0} (refunds {1} crystals, {2} metals)", "Cancelar evolução de {0} (reembolsa {1} cristais, {2} metais)", "Cancelar melhoria de {0} (reembolsa {1} cristais, {2} metais)", "取消升级 {0}（返还 {1} 水晶、{2} 金属）", "Annuler l'amélioration de {0} (rembourse {1} cristaux, {2} métaux)", "Ausbau von {0} abbrechen (erstattet {1} Kristalle, {2} Metalle)", "إلغاء ترقية {0} (يسترد {1} بلورات، {2} فلزات)");
            Add(d, "pc.upgrade_started_fmt",
                "Upgrading {0} to Lv.{1} ({2})...", "Evoluindo {0} para Nv.{1} ({2})...", "A melhorar {0} para Nv.{1} ({2})...", "正在将 {0} 升级至 {1} 级（{2}）...", "Amélioration de {0} vers Niv.{1} ({2})...", "Ausbau von {0} auf St.{1} ({2})...", "بدء ترقية {0} إلى المستوى {1} ({2})...");
            Add(d, "pc.upgrade_canceled_fmt",
                "Upgrade canceled: {0} (+75% refund)", "Evolução cancelada: {0} (reembolso +75%)", "Melhoria cancelada: {0} (reembolso +75%)", "已取消升级：{0}（返还 +75%）", "Amélioration annulée : {0} (remboursement +75 %)", "Ausbau abgebrochen: {0} (+75 % Erstattung)", "تم إلغاء الترقية: {0} (استرداد +75%)");
            Add(d, "pc.upgrade_completed_fmt",
                "{0} reached Lv.{1}!", "{0} alcançou Nv.{1}!", "{0} atingiu Nv.{1}!", "{0} 已升至 {1} 级！", "{0} atteint le Niv.{1} !", "{0} hat St.{1} erreicht!", "وصل {0} إلى المستوى {1}!");
            Add(d, "pc.err.upgrade_in_progress",
                "Already upgrading this structure.", "Esta estrutura já está em evolução.", "Esta estrutura já está em melhoria.", "该建筑正在升级中。", "Cette structure est déjà en cours d'amélioration.", "Diese Struktur wird bereits ausgebaut.", "هذه البنية قيد الترقية بالفعل.");
            Add(d, "pc.queue_upgrade_tag",
                "UPG", "EVO", "MEL", "升级", "AMÉ", "AUS", "ترقية");
            Add(d, "pc.world_building_badge",
                "BUILDING {0}%", "CONSTRUINDO {0}%", "A CONSTRUIR {0}%", "建造中 {0}%", "CONSTRUCTION {0} %", "BAU {0} %", "بناء {0}%");
            Add(d, "pc.world_upgrading_badge",
                "UPG {0}% · {1}", "EVO {0}% · {1}", "MEL {0}% · {1}", "升级 {0}% · {1}", "AMÉ {0} % · {1}", "AUS {0} % · {1}", "ترقية {0}% · {1}");
            Add(d, "base_build.colony_upgrading_fmt",
                "EVOLVING LV.{0} ({1})", "EVOLUINDO NV.{0} ({1})", "A MELHORAR NV.{0} ({1})", "升级至 {0} 级 ({1})", "AMÉLIORATION NIV.{0} ({1})", "AUSBAU ST.{0} ({1})", "ترقية مستوى {0} ({1})");
            Add(d, "base_build.colony_cancel_btn",
                "CANCEL", "CANCELAR", "CANCELAR", "取消", "ANNULER", "ABBRECHEN", "إلغاء");
            Add(d, "base_build.colony_upgrade_time_fmt",
                "Time: {0}", "Tempo: {0}", "Tempo: {0}", "耗时: {0}", "Durée : {0}", "Dauer: {0}", "الوقت: {0}");
            Add(d, "base_build.colony_upgrade_started_fmt",
                "Colony upgrade to Lv.{0} started ({1}).", "Evolução da colônia para Nv.{0} iniciada ({1}).", "Melhoria da colónia para Nv.{0} iniciada ({1}).", "殖民地升至 {0} 级的升级已开始（{1}）。", "Amélioration de la colonie vers Niv.{0} lancée ({1}).", "Kolonie-Ausbau auf St.{0} gestartet ({1}).", "بدأت ترقية المستعمرة إلى المستوى {0} ({1}).");
            Add(d, "base_build.colony_upgrade_canceled_fmt",
                "Colony upgrade canceled (+75% refund).", "Evolução da colônia cancelada (+75% reembolsado).", "Melhoria da colónia cancelada (+75% reembolsado).", "已取消殖民地升级（返还 +75%）。", "Amélioration de la colonie annulée (remboursement +75 %).", "Kolonie-Ausbau abgebrochen (+75 % Erstattung).", "تم إلغاء ترقية المستعمرة (استرداد +75%).");
            Add(d, "base_build.colony_upgrade_completed_fmt",
                "Colony reached Lv.{0}!", "Colônia alcançou Nv.{0}!", "Colónia atingiu Nv.{0}!", "殖民地已升至 {0} 级！", "La colonie atteint le Niv.{0} !", "Kolonie hat St.{0} erreicht!", "وصلت المستعمرة إلى المستوى {0}!");
            Add(d, "base_build.module_upgrading_fmt",
                "Upgrading Lv.{0} ({1})", "Evoluindo Nv.{0} ({1})", "A melhorar Nv.{0} ({1})", "升级至 {0} 级 ({1})", "Amélioration Niv.{0} ({1})", "Ausbau St.{0} ({1})", "جاري الترقية لمستوى {0} ({1})");
            Add(d, "base_build.module_upgrade_time_fmt",
                "Upgrade time: {0}", "Tempo de evolução: {0}", "Tempo de melhoria: {0}", "升级耗时: {0}", "Temps d'amélioration : {0}", "Ausbauzeit: {0}", "وقت الترقية: {0}");
            Add(d, "base_build.module_cancel_btn",
                "Cancel (75%)", "Cancelar (75%)", "Cancelar (75%)", "取消 (75%)", "Annuler (75 %)", "Abbrechen (75 %)", "إلغاء (75%)");
            Add(d, "base_build.module_upgrade_started_fmt",
                "Upgrading {0} to Lv.{1} ({2}).", "Evoluindo {0} para Nv.{1} ({2}).", "A melhorar {0} para Nv.{1} ({2}).", "正在将 {0} 升级至 {1} 级（{2}）。", "Amélioration de {0} vers Niv.{1} ({2}).", "Ausbau von {0} auf St.{1} ({2}).", "بدء ترقية {0} إلى المستوى {1} ({2}).");
            Add(d, "base_build.module_upgrade_canceled_fmt",
                "Module upgrade canceled (+75% refund).", "Evolução do módulo cancelada (+75% reembolsado).", "Melhoria do módulo cancelada (+75% reembolsado).", "已取消模块升级（返还 +75%）。", "Amélioration du module annulée (remboursement +75 %).", "Modulausbau abgebrochen (+75 % Erstattung).", "تم إلغاء ترقية الوحدة (استرداد +75%).");
            Add(d, "base_build.module_upgrade_completed_fmt",
                "{0} reached Lv.{1}!", "{0} alcançou Nv.{1}!", "{0} atingiu Nv.{1}!", "{0} 已升至 {1} 级！", "{0} atteint le Niv.{1} !", "{0} hat St.{1} erreicht!", "وصل {0} إلى المستوى {1}!");
            Add(d, "base_build.err.upgrade_in_progress",
                "Upgrade already in progress.", "Evolução já em andamento.", "Melhoria já em curso.", "升级已在进行中。", "Amélioration déjà en cours.", "Ausbau läuft bereits.", "الترقية قيد التنفيذ بالفعل.");
            Add(d, "cmd.upgrade_structure_fmt",
                "Upgrade {0} -> Lv.{1} ({2})", "Evoluir {0} -> Nv.{1} ({2})", "Melhorar {0} -> Nv.{1} ({2})", "升级 {0} -> {1} 级 ({2})", "Améliorer {0} -> Niv.{1} ({2})", "{0} ausbauen -> St.{1} ({2})", "ترقية {0} -> المستوى {1} ({2})");
            Add(d, "cmd.cancel_upgrade",
                "Cancel Upgrade (75%)", "Cancelar Evolução (75%)", "Cancelar Melhoria (75%)", "取消升级 (75%)", "Annuler l'amélioration (75 %)", "Ausbau abbrechen (75 %)", "إلغاء الترقية (75%)");

            // =========================================================================
            // MISSING STATIC KEYS & UI HELPERS (84)
            // =========================================================================
            Add(d, "base_build.module_cancel_tip_fmt",
                "Cancel upgrade (75% refund): +{0:N0} SOB | +{1}M | +{2}Min", "Cancelar evolução (reembolso 75%): +{0:N0} SOB | +{1}M | +{2}Min", "Cancelar melhoria (reembolso 75%): +{0:N0} SOB | +{1}M | +{2}Min", "取消升级（返还 75%）：+{0:N0} 主权币 | +{1} 金属 | +{2} 矿物", "Annuler l'amélioration (remb. 75 %) : +{0:N0} SOB | +{1}M | +{2}Min", "Ausbau abbrechen (75 % Erstattung): +{0:N0} SOB | +{1}M | +{2}Min", "إلغاء الترقية (استرداد 75%): +{0:N0} SOB | +{1} فلزات | +{2} معادن");
            Add(d, "base_build.empty_built",
                "No optional structures built yet. Switch to All, Core, or Defenses to build.", "Nenhuma estrutura construída ainda. Selecione Todos, Núcleo ou Defesas para construir.", "Nenhuma estrutura construída ainda. Selecione Todos, Núcleo ou Defesas para construir.", "尚未建造可选建筑。请切换到“全部”、“核心”或“防御”进行建造。", "Aucune structure optionnelle construite. Passez à Tous, Noyau ou Défenses pour bâtir.", "Noch keine optionalen Strukturen gebaut. Wechseln Sie zu Alle, Kern oder Verteidigung.", "لم تُبنَ أي بنى اختيارية بعد. بدّل إلى الكل أو الأساس أو الدفاعات للبناء.");
            Add(d, "conquest.upgrade_cancel_refund_tip",
                "Cancel upgrade (75% refund): +{0:N0} {1} · +{2} {3} · +{4} {5}", "Cancelar evolução (reembolso 75%): +{0:N0} {1} · +{2} {3} · +{4} {5}", "Cancelar melhoria (reembolso 75%): +{0:N0} {1} · +{2} {3} · +{4} {5}", "取消升级（返还 75%）：+{0:N0} {1} · +{2} {3} · +{4} {5}", "Annuler l'amélioration (remb. 75 %) : +{0:N0} {1} · +{2} {3} · +{4} {5}", "Ausbau abbrechen (75 % Erstattung): +{0:N0} {1} · +{2} {3} · +{4} {5}", "إلغاء الترقية (استرداد 75%): +{0:N0} {1} · +{2} {3} · +{4} {5}");
            Add(d, "end.defeat_subtitle_cooldown",
                "Salvage recovery is on cooldown. Wait before claiming defeat spoils again.", "Recuperação de espólios em recarga. Aguarde antes de receber espólios de derrota novamente.", "Recuperação de espólios em recarga. Aguarde antes de receber espólios de derrota novamente.", "战利品回收冷却中。请稍候再领取战败补给。", "Récupération du butin en recharge. Patientez avant de recevoir du butin de défaite.", "Bergung befindet sich in Abklingzeit. Warte vor erneuter Niederlagenbeute.", "استرداد الغنائم في فترة تهدئة. انتظر قبل استلام غنائم الهزيمة مجددًا.");
            Add(d, "end.mode_siege",
                "SIEGE DEFENSE", "DEFESA DE CERCO", "DEFESA DE CERCO", "围城防御", "DÉFENSE DE SIÈGE", "BELAGERUNGSVERTEIDIGUNG", "دفاع الحصار");
            Add(d, "end.mode_skirmish",
                "SKIRMISH", "ESCARAMUÇA", "ESCARAMUÇA", "遭遇战", "ESCARMOUCHE", "SCHARMÜTZEL", "مناوشة");
            Add(d, "end.mode_first_clear",
                "FIRST CLEAR", "PRIMEIRA VITÓRIA", "PRIMEIRA VITÓRIA", "首次征服", "PREMIÈRE VICTOIRE", "ERSTER SIEG", "الانتصار الأول");
            Add(d, "end.mode_repeat",
                "REPEAT SKIRMISH", "REVANCHE", "DESFORRA", "重复遭遇战", "REVANCHE", "WIEDERHOLUNG", "مناوشة متكررة");
            Add(d, "end.mode_conquest",
                "CONQUEST", "CONQUISTA", "CONQUISTA", "星球征服", "CONQUÊTE", "EROBERUNG", "الفتح الكوكبي");
            Add(d, "ctrl.minimap_ping_sent",
                "Tactical ping sent.", "Ping tático enviado.", "Ping tático enviado.", "已发送战术标记。", "Ping tactique envoyé.", "Taktischer Ping gesendet.", "تم إرسال إشارة تكتيكية.");
            Add(d, "ctrl.minimap_grid_on",
                "Minimap grid ON.", "Grade do minimapa ATIVADA.", "Grelha do minimapa ATIVADA.", "小地图网格已开启。", "Grille de la minicarte ACTIVÉE.", "Minimap-Raster EIN.", "شبكة الخريطة المصغرة مفعلة.");
            Add(d, "ctrl.minimap_grid_off",
                "Minimap grid OFF.", "Grade do minimapa DESATIVADA.", "Grelha do minimapa DESATIVADA.", "小地图网格已关闭。", "Grille de la minicarte DÉSACTIVÉE.", "Minimap-Raster AUS.", "شبكة الخريطة المصغرة معطلة.");
            Add(d, "modal.confine_cursor",
                "Confine Cursor", "Confinar Cursor", "Confinar Cursor", "锁定光标于窗口", "Confiner le curseur", "Cursor binden", "حصر المؤشر");
            Add(d, "tn.hud.quick_build",
                "Quick Build", "Constr. Ráp.", "Constr. Ráp.", "快捷建造", "Constr. rap.", "Schnellbau", "بناء سريع");
            Add(d, "tn.hud.quick_build_hdr",
                "QUICK BUILD  |  [B] BUILD MENU", "CONSTR. RÁPIDA  |  [B] MENU CONSTRUIR", "CONSTR. RÁPIDA  |  [B] MENU CONSTRUIR", "快捷建造  |  [B] 建造菜单", "CONSTR. RAPIDE  |  [B] MENU CONSTRUIRE", "SCHNELLBAU  |  [B] BAUMENÜ", "بناء سريع  |  [B] قائمة البناء");
            Add(d, "tn.hud.hero_guard",
                "Guard", "Guarda", "Guarda", "守卫", "Garde", "Wache", "حراسة");
            Add(d, "tn.hud.defend_base",
                "Defend Base", "Def. Base", "Def. Base", "守卫基地", "Déf. base", "Basis vert.", "دفاع القاعدة");
            Add(d, "tn.hud.badge_train",
                "TRAIN", "TREINO", "TREINO", "训练", "FORMER", "TRAIN.", "تدريب");
            Add(d, "archon.station.war_table",
                "Imperial War Table", "Mesa de Guerra Imperial", "Mesa de Guerra Imperial", "帝国战争沙盘", "Table de guerre impériale", "Imperialer Kriegstisch", "طاولة الحرب الإمبراطورية");
            Add(d, "archon.station.orbital_shipyard",
                "Archon Orbital Shipyard", "Doca Orbital Arconde", "Doca Orbital Arconde", "执政官轨道船坞", "Chantier orbital Archonte", "Archon-Orbitalwerft", "حوض السفن المداري للأركون");
            Add(d, "archon.habitat.portao_sul",
                "Crimson Spine Gate", "Portão da Espinha Carmesim", "Portão da Espinha Carmesim", "猩红脊柱之门", "Porte de l'Épine Pourpre", "Tor des Karmesindorns", "بوابة العمود القرمزي");
            Add(d, "archon.habitat.patio_guerra",
                "War Table Courtyard", "Pátio da Mesa de Guerra", "Pátio da Mesa de Guerra", "战争沙盘庭院", "Cour de la Table de Guerre", "Hof des Kriegstisches", "فناء طاولة الحرب");
            Add(d, "archon.habitat.conselho_generais",
                "Council of the Six Generals", "Conselho dos Seis Generais", "Conselho dos Seis Generais", "六将军议会", "Conseil des Six Généraux", "Rat der Sechs Generäle", "مجلس القادة الستة");
            Add(d, "archon.habitat.acropole_cidadela",
                "Cathedral Citadel Acropolis", "Acrópole da Cidadela Catedral", "Acrópole da Cidadela Catedral", "大教堂堡垒卫城", "Acropole de la Citadelle-Cathédrale", "Akropolis der Kathedralzitadelle", "أكروبول القلعة الكاتدرائية");
            Add(d, "archon.habitat.doca_estelar",
                "Imperial Starship Dock", "Doca Estelar Imperial", "Doca Estelar Imperial", "帝国星舰泊位", "Quai spatial impérial", "Imperiales Raumschiffdock", "رصيف السفن الإمبراطوري");
            Add(d, "skill.gen_mal_ora_stasis_prison",
                "Temporal Paradox", "Paradoxo Temporal", "Paradoxo Temporal", "时间悖论", "Paradoxe temporel", "Zeitparadoxon", "المفارقة الزمنية");
            Add(d, "skill.gen_ora_stasis_prison",
                "Stasis Prison", "Prisão de Estase", "Prisão de Estase", "静滞牢笼", "Prison de stase", "Stasegefängnis", "سجن السكون");
            Add(d, "cmd.close",
                "Close (Esc)", "Fechar (Esc)", "Fechar (Esc)", "关闭 (Esc)", "Fermer (Esc)", "Schließen (Esc)", "إغلاق (Esc)");
            Add(d, "cmd.clear",
                "Clear", "Limpar", "Limpar", "清除", "Effacer", "Leeren", "مسح");
            Add(d, "pc.tech_click_focus",
                "Click to focus structure.", "Clique para focar a estrutura.", "Clique para focar a estrutura.", "点击聚焦此建筑。", "Cliquez pour centrer la structure.", "Klicken, um Struktur zu fokussieren.", "انقر للتركيز على البنية.");
            Add(d, "pc.tech_focused_fmt",
                "Focused: {0}", "Focado: {0}", "Focado: {0}", "已聚焦：{0}", "Centré : {0}", "Fokussiert: {0}", "تم التركيز: {0}");
            Add(d, "hud.close",
                "Close", "Fechar", "Fechar", "关闭", "Fermer", "Schließen", "إغلاق");
            Add(d, "briefing.anu_modules_head",
                "ANU BASE MODULES & DIVISIONS (5)", "MÓDULOS E DIVISÕES DA BASE ANU (5)", "MÓDULOS E DIVISÕES DA BASE ANU (5)", "ANU 基地模块与编制 (5)", "MODULES ET DIVISIONS DE LA BASE ANU (5)", "ANU-BASISMODULE & DIVISIONEN (5)", "وحدات وأقسام قاعدة ANU (5)");
            Add(d, "briefing.anu_roster_title",
                "ANU EXPEDITION FORCE COMPOSITION", "COMPOSIÇÃO DA FORÇA EXPEDICIONÁRIA ANU", "COMPOSIÇÃO DA FORÇA EXPEDICIONÁRIA ANU", "ANU 远征军编制", "COMPOSITION DE LA FORCE EXPÉDITIONNAIRE ANU", "ZUSAMMENSETZUNG DER ANU-EXPEDITIONSTRUPPE", "تشكيلة قوة حملة ANU");
            Add(d, "briefing.biome_temperate",
                "Temperate", "Temperado", "Temperado", "温带", "Tempéré", "Gemäßigt", "معتدل");
            Add(d, "briefing.biome_oceanic",
                "Oceanic", "Oceânico", "Oceânico", "海洋", "Océanique", "Ozeanisch", "محيطي");
            Add(d, "briefing.biome_volcanic",
                "Volcanic", "Vulcânico", "Vulcânico", "火山", "Volcanique", "Vulkanisch", "بركاني");
            Add(d, "briefing.biome_crystalline",
                "Crystalline", "Cristalino", "Cristalino", "晶体", "Cristallin", "Kristallin", "بلوري");
            Add(d, "briefing.biome_arid",
                "Arid", "Árido", "Árido", "干旱", "Aride", "Trocken", "قاحل");
            Add(d, "briefing.biome_glacial",
                "Glacial", "Glacial", "Glacial", "冰川", "Glaciaire", "Glazial", "جليدي");
            Add(d, "briefing.chip_towers_l5",
                "Lv.5 Towers", "Torres Nv.5", "Torres Nv.5", "5 级防御塔", "Tours Niv.5", "St.5-Türme", "أبراج م.5");
            Add(d, "briefing.chip_anti_cosmic",
                "Anti-Cosmic", "Anti-Cósmico", "Anti-Cósmico", "反宇宙", "Anti-cosmique", "Anti-Kosmisch", "مضاد للفضاء");
            Add(d, "briefing.chip_core_buildings",
                "Citadel & Hangar", "Cidadela e Hangar", "Cidadela e Hangar", "堡垒与机库", "Citadelle et hangar", "Zitadelle & Hangar", "القلعة والحظيرة");
            Add(d, "briefing.chip_three_lanes",
                "3 Lanes", "3 Rotas", "3 Rotas", "三路兵线", "3 voies", "3 Routen", "3 مسارات");
            Add(d, "briefing.chip_stealth",
                "Stealth", "Furtividade", "Furtividade", "潜行", "Furtivité", "Tarnung", "تخفٍ");
            Add(d, "briefing.chip_anti_air",
                "Anti-Air", "Antiaéreo", "Antiaéreo", "防空", "Anti-aérien", "Flugabwehr", "مضاد للطيران");
            Add(d, "briefing.chip_real_skills",
                "Real Skills", "Skills Reais", "Habilidades Reais", "实战技能", "Compétences réelles", "Echte Fähigkeiten", "مهارات فعلية");
            Add(d, "briefing.chip_frontline",
                "Tanks & AoE", "Tanques e Área", "Tanques e Área", "前排与群攻", "Tanks et zone", "Tanks & Fläche", "دروع ومساحة");
            Add(d, "briefing.chip_emp",
                "EMP / Support", "EMP / Suporte", "EMP / Suporte", "电磁 / 支援", "IEM / Soutien", "EMP / Support", "نبضة / دعم");
            Add(d, "briefing.chip_air_layer",
                "Air Layer", "Camada Aérea", "Camada Aérea", "空战层", "Couche aérienne", "Luftschicht", "الطبقة الجوية");
            Add(d, "briefing.chip_cosmic_layer",
                "Cosmic Layer", "Camada Cósmica", "Camada Cósmica", "宇宙层", "Couche cosmique", "Kosmische Schicht", "الطبقة الكونية");
            Add(d, "briefing.chip_detector",
                "Detector Probe", "Sonda Detectora", "Sonda Detetora", "探测信标", "Sonde détectrice", "Detektorsonde", "مسبار كاشف");
            Add(d, "briefing.chip_auto_harvest",
                "Auto-Harvest", "Auto-Coleta", "Recolha Automática", "自动采集", "Récolte auto", "Auto-Ernte", "حصاد تلقائي");
            Add(d, "briefing.chip_upkeep",
                "Upkeep 50/80", "Upkeep 50/80", "Manutenção 50/80", "维持费 50/80", "Entretien 50/80", "Unterhalt 50/80", "الصيانة 50/80");
            Add(d, "briefing.chip_organic_troops",
                "Organic (Living)", "Orgânico (Vivos)", "Orgânico (Vivos)", "有机（生物兵）", "Organique (Vivants)", "Organisch (Lebend)", "عضوي (حي)");
            Add(d, "briefing.comp_ground",
                "{0} GROUND", "{0} TERRENAS", "{0} TERRESTRES", "{0} 地面单位", "{0} AU SOL", "{0} BODEN", "{0} أرضية");
            Add(d, "briefing.comp_monsters",
                "{0} MONSTERS", "{0} MONSTROS", "{0} MONSTROS", "{0} 异兽", "{0} MONSTRES", "{0} MONSTER", "{0} وحوش");
            Add(d, "briefing.comp_air",
                "{0} AIR", "{0} AÉREAS", "{0} AÉREAS", "{0} 空中单位", "{0} AÉRIENS", "{0} LUFT", "{0} جوية");
            Add(d, "briefing.comp_cosmic",
                "{0} COSMIC", "{0} CÓSMICAS", "{0} CÓSMICAS", "{0} 宇宙单位", "{0} COSMIQUES", "{0} KOSMISCH", "{0} كونية");
            Add(d, "briefing.diff_meta_easy",
                "AI 0.8x  |  Wave 190s  |  12 wrk.  |  Reward 100%", "IA 0.8x  |  1a onda 190s  |  12 trab.  |  Recomp. 100%", "IA 0.8x  |  1a vaga 190s  |  12 trab.  |  Recomp. 100%", "AI 0.8x  |  首波 190秒  |  12 工人  |  奖励 100%", "IA 0,8x  |  1re vague 190s  |  12 ouvr.  |  Récomp. 100 %", "KI 0,8x  |  1. Welle 190s  |  12 Arb.  |  Belohn. 100 %", "الذكاء 0.8x  |  الموجة 190ث  |  12 عامل  |  المكافأة 100%");
            Add(d, "briefing.diff_meta_normal",
                "AI 1.0x  |  Wave 140s  |  16 wrk.  |  Reward 100%", "IA 1.0x  |  1a onda 140s  |  16 trab.  |  Recomp. 100%", "IA 1.0x  |  1a vaga 140s  |  16 trab.  |  Recomp. 100%", "AI 1.0x  |  首波 140秒  |  16 工人  |  奖励 100%", "IA 1,0x  |  1re vague 140s  |  16 ouvr.  |  Récomp. 100 %", "KI 1,0x  |  1. Welle 140s  |  16 Arb.  |  Belohn. 100 %", "الذكاء 1.0x  |  الموجة 140ث  |  16 عامل  |  المكافأة 100%");
            Add(d, "briefing.diff_meta_hard",
                "AI 1.25x  |  Wave 95s  |  22 wrk.  |  Reward 100%", "IA 1.25x  |  1a onda 95s  |  22 trab.  |  Recomp. 100%", "IA 1.25x  |  1a vaga 95s  |  22 trab.  |  Recomp. 100%", "AI 1.25x  |  首波 95秒  |  22 工人  |  奖励 100%", "IA 1,25x  |  1re vague 95s  |  22 ouvr.  |  Récomp. 100 %", "KI 1,25x  |  1. Welle 95s  |  22 Arb.  |  Belohn. 100 %", "الذكاء 1.25x  |  الموجة 95ث  |  22 عامل  |  المكافأة 100%");
            Add(d, "briefing.min_level_pill",
                "MIN LV. {0}", "NV. MÍN. {0}", "NV. MÍN. {0}", "最低 {0} 级", "NIV. MIN. {0}", "MIN. ST. {0}", "أدنى مستوى {0}");
            Add(d, "briefing.mod_citadel_meta",
                "Structures: 6  |  Towers: Lv.1 to Lv.5  |  Anti-Cosmic: Lv.4+", "Estruturas: 6  |  Torres: Nv.1 a Nv.5  |  Anti-Cósmico: Nv.4+", "Estruturas: 6  |  Torres: Nv.1 a Nv.5  |  Anti-Cósmico: Nv.4+", "建筑：6  |  防御塔：1-5 级  |  反宇宙：4 级+", "Structures : 6  |  Tours : Niv.1 à 5  |  Anti-cosmique : Niv.4+", "Strukturen: 6  |  Türme: St.1 bis St.5  |  Anti-Kosmisch: St.4+", "البنى: 6  |  الأبراج: م.1 إلى م.5  |  مضاد للفضاء: م.4+");
            Add(d, "briefing.mod_barracks_meta",
                "Total: {0}  |  Classes: {1}  |  Unique Heroes: {2}  |  Tactical: {3}", "Total: {0}  |  Classes: {1}  |  Heróis Únicos: {2}  |  Táticas: {3}", "Total: {0}  |  Classes: {1}  |  Heróis Únicos: {2}  |  Táticas: {3}", "总计：{0}  |  职业：{1}  |  独特英雄：{2}  |  战术：{3}", "Total : {0}  |  Classes : {1}  |  Héros uniques : {2}  |  Tactiques : {3}", "Gesamt: {0}  |  Klassen: {1}  |  Einzigartige Helden: {2}  |  Taktik: {3}", "الإجمالي: {0}  |  الفئات: {1}  |  الأبطال الفريدون: {2}  |  تكتيكية: {3}");
            Add(d, "briefing.mod_monster_meta",
                "Total: {0}  |  Base: {1}  |  Tactical: {2}", "Total: {0}  |  Base: {1}  |  Táticas: {2}", "Total: {0}  |  Base: {1}  |  Táticas: {2}", "总计：{0}  |  基础：{1}  |  战术：{2}", "Total : {0}  |  Base : {1}  |  Tactiques : {2}", "Gesamt: {0}  |  Basis: {1}  |  Taktik: {2}", "الإجمالي: {0}  |  الأساسي: {1}  |  تكتيكية: {2}");
            Add(d, "briefing.mod_ship_meta",
                "Total: {0}  |  Air: {1}  |  Cosmic: {2}  |  Tactical: {3}", "Total: {0}  |  Aéreas: {1}  |  Cósmicas: {2}  |  Táticas: {3}", "Total: {0}  |  Aéreas: {1}  |  Cósmicas: {2}  |  Táticas: {3}", "总计：{0}  |  空中：{1}  |  宇宙：{2}  |  战术：{3}", "Total : {0}  |  Aériens : {1}  |  Cosmiques : {2}  |  Tactiques : {3}", "Gesamt: {0}  |  Luft: {1}  |  Kosmisch: {2}  |  Taktik: {3}", "الإجمالي: {0}  |  جوية: {1}  |  كونية: {2}  |  تكتيكية: {3}");
            Add(d, "briefing.mod_worker_meta",
                "Resources: Crystal & Metal  |  Upkeep: 50 / 80  |  3 Harvesters", "Recursos: Cristal e Metal  |  Upkeep: 50 / 80  |  3 Coletores", "Recursos: Cristal e Metal  |  Manutenção: 50 / 80  |  3 Coletores", "资源：水晶与金属  |  维持费：50 / 80  |  3 台采集器", "Ressources : Cristal et métal  |  Entretien : 50 / 80  |  3 récolteurs", "Ressourcen: Kristall & Metall  |  Unterhalt: 50 / 80  |  3 Sammler", "الموارد: بلور ومعدن  |  الصيانة: 50 / 80  |  3 حاصدات");
            Add(d, "briefing.rarity_legendary",
                "Legendary", "Lendário", "Lendário", "传说", "Légendaire", "Legendär", "أسطوري");
            Add(d, "briefing.rarity_rare",
                "Rare", "Raro", "Raro", "稀有", "Rare", "Selten", "نادر");
            Add(d, "briefing.rarity_common",
                "Common", "Comum", "Comum", "普通", "Commun", "Gewöhnlich", "شائع");
            Add(d, "briefing.rewards_primary",
                "Primary Reward", "Recompensa Principal", "Recompensa Principal", "主要奖励", "Récompense principale", "Hauptbelohnung", "المكافأة الرئيسية");
            Add(d, "briefing.siege_pill",
                "UNDER SIEGE", "EM CERCO", "EM CERCO", "被围攻", "ASSIÉGÉ", "BELAGERT", "تحت الحصار");
            Add(d, "pc.queue_header_mixed",
                "GLOBAL QUEUE (UNIT: 100% · UPG: 75%)", "FILA GLOBAL (UNIDADE: 100% · EVO: 75%)", "FILA GLOBAL (UNIDADE: 100% · MEL: 75%)", "全局队列（单位：100% · 升级：75%）", "FILE GLOBALE (UNITÉ : 100 % · AMÉ : 75 %)", "GLOBALE SCHLANGE (EINHEIT: 100 % · AUS: 75 %)", "القائمة العامة (وحدة: 100% · ترقية: 75%)");
            Add(d, "pc.hazard_banner_prefix",
                "BIOME HAZARD", "PERIGO DE BIOMA", "PERIGO DE BIOMA", "生态危机", "DANGER DE BIOME", "BIOM-GEFAHR", "خطر حيوي");
            Add(d, "modal.state_on",
                "ON", "ATIVO", "ATIVO", "开", "ACTIVÉ", "EIN", "تشغيل");
            Add(d, "modal.state_off",
                "OFF", "DESATIVADO", "DESATIVADO", "关", "DÉSACTIVÉ", "AUS", "إيقاف");
            Add(d, "end.rarity_common",
                "Common", "Comum", "Comum", "普通", "Commun", "Gewöhnlich", "شائع");
            Add(d, "end.rarity_rare",
                "Rare", "Raro", "Raro", "稀有", "Rare", "Selten", "نادر");
            Add(d, "end.rarity_epic",
                "Epic", "Épico", "Épico", "史诗", "Épique", "Episch", "ملحمي");
            Add(d, "end.rarity_legendary",
                "Legendary", "Lendário", "Lendário", "传说", "Légendaire", "Legendär", "أسطوري");
            Add(d, "end.rarity_mythic",
                "Mythic", "Mítico", "Mítico", "神话", "Mythique", "Mythisch", "خرافي");
            Add(d, "end.rarity_primordial",
                "Primordial", "Primordial", "Primordial", "太初", "Primordial", "Urzeitlich", "أزلي");
            Add(d, "hud.level_short",
                "Lv.", "Nv.", "Nv.", "级", "Niv.", "St.", "م.");
            Add(d, "bp.title_anu",
                "ANU BUILDINGS", "CONSTRUÇÕES ANU", "CONSTRUÇÕES ANU", "ANU 建筑", "BÂTIMENTS ANU", "ANU-GEBÄUDE", "مباني أنو");
            Add(d, "bp.title_archon",
                "ARCHON BUILDINGS", "CONSTRUÇÕES ARCONDE", "CONSTRUÇÕES ARCONDE", "执政官建筑", "BÂTIMENTS ARCHONTE", "ARCHON-GEBÄUDE", "مباني الأركون");
            Add(d, "bp.hint",
                "Click a building or press its hotkey", "Clique em uma construção ou pressione a tecla", "Clique numa construção ou prima a tecla", "点击建筑或按快捷键", "Cliquez un bâtiment ou pressez la touche", "Gebäude klicken oder Taste drücken", "انقر على مبنى أو اضغط مفتاحه");
            Add(d, "bp.sup_fmt",
                "+{0} Sup", "+{0} Sup", "+{0} Sup", "+{0} 补给", "+{0} Sup", "+{0} Vers.", "+{0} إمداد");
            Add(d, "bp.req_fmt",
                "Req: {0}", "Req: {0}", "Req: {0}", "需要: {0}", "Req : {0}", "Ben.: {0}", "يتطلب: {0}");
            Add(d, "bp.back",
                "Back", "Voltar", "Voltar", "返回", "Retour", "Zurück", "رجوع");
        }
    }
}
