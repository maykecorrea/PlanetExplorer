namespace PlanetDiscover.Core.Combat
{
    public static partial class SkillCinematicsAndUxCatalog
    {
        static partial void RegisterAllRemainingArcanaClasses()
        {
            // ==================== 1. SUCATEIRO (6) ====================
            AddCustom5("suc_rush", "Investida Cinética", "Kinetic Rush", "Sucateiro", SkillUiUxStyle.BioAlchemyCentrifuge,
                "#FFB84D", "#E2F4FF", "#FF8838", "stage_kinetic_slash_crescent", "stage_ground_magma_fissure",
                SkillWeatherMode.SeismicDustSquall, SkillGroundMode.KineticCraterSlash,
                "Ignição dos Propulsores de Sucata", "Rastro de Poeira no Solo", "Arrancada Cinética Frontal", "Choque Metálico de Impacto", "Faíscas de Frenagem");
            AddCustom5("suc_focus", "Sobrecarga de Núcleo", "Core Overdrive", "Sucateiro", SkillUiUxStyle.BioAlchemyCentrifuge,
                "#FFE066", "#FF8A28", "#64E8FF", "stage_solar_supernova_corona", "stage_ground_storm_circuit",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.StormConduitGrid,
                "Abertura das Válvulas Térmicas", "Grade de Vapor sob as Botas", "Pressurização de Núcleo", "Explosão de Vapor Dourado", "Sobrecarga Estável");
            AddCustom5("suc_shrapnel", "Disparo de Estilhaço", "Shrapnel Arc", "Sucateiro", SkillUiUxStyle.BioAlchemyCentrifuge,
                "#FFB84D", "#E2F4FF", "#FF6E24", "stage_orbital_reticle_hud", "stage_kinetic_slash_crescent",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.KineticCraterSlash,
                "Compactação de Estilhaços", "Mira em Leque Curto", "Ejeção Balística Giratória", "Estouro Metálico no Alvo", "Chuva de Limalhas Quentes");
            AddCustom5("suc_first_aid", "Sutura de Campo", "Field Suture", "Sucateiro", SkillUiUxStyle.BioAlchemyCentrifuge,
                "#38F2A8", "#F0FFF8", "#FFE066", "stage_ground_bio_spore_pool", "stage_ground_sacred_cathedral",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.BioAcidMandala,
                "Ativação do Spray Biológico", "Névoa Estéril no Piso", "Sutura Térmica Instantânea", "Pulso de Estabilização", "Alívio Cicatrizante");
            AddCustom6("suc_adapt_armor", "Adaptação de Campo", "Adaptive Armor", "Sucateiro", SkillUiUxStyle.BioAlchemyCentrifuge,
                "#B8C8DC", "#52D6FF", "#FFE066", "stage_cyber_phase_glitch", "stage_ground_sacred_cathedral",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.CyberHoloMatrix,
                "Escaneamento de Ameaça", "Projeção Hexagonal no Solo", "Soldagem de Placas de Titânio", "Travamento Modular (-25% Dano)", "Pulso Refrativo de Defesa", "Blindagem Adaptativa Ativa");
            AddCustom7("suc_last_stand", "Instinto do Ponto Zero", "Zero-Point Last Stand", "Sucateiro · ULTIMATE", SkillUiUxStyle.BioAlchemyCentrifuge,
                "#FFF8DC", "#FFD040", "#48F0FF", "stage_solar_supernova_corona", "stage_anu_butterfly_seal",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.AntiGravityLevitatingDebris,
                "Alarme Crítico do Núcleo", "Selo do Ponto Zero no Chão", "Rasgo de Luz nas Nuvens", "Detonação do Motor de Emergência", "Onda Dourada de Sobrevivência", "Reconstrução Reraise + Haste", "Aura de Desafio Invencível",
                MakeTemporal(TemporalDistortionMode.HasteOverclock, 0.75f, 1.55f, 0.064f, 0.020f, 0.55f, 0.10f, 0.55f, 0.16f, "PONTO ZERO · 1.55× ADRENALINA", "ZERO-POINT · 1.55× SURGE"), 10);

            // ==================== 2. BIO-ALQUIMISTA (6) ====================
            AddCustom5("alq_nanosoro", "Cápsula de Nano-Soro", "Nanoserum Capsule", "Bio-Alquimista", SkillUiUxStyle.BioAlchemyCentrifuge,
                "#2EE59D", "#C4FFE8", "#FFE066", "stage_ground_bio_spore_pool", "stage_ground_bio_spore_pool",
                SkillWeatherMode.BioSporeAcidMist, SkillGroundMode.BioAcidMandala,
                "Síntese da Ampola Esmeralda", "Trajetória Parabólica", "Estouro de Nano-Gotículas", "Florescer Celular no Solo", "Névoa Curativa Viva");
            AddCustom5("alq_acid_flask", "Ampola Corrosiva", "Corrosive Acid Flask", "Bio-Alquimista", SkillUiUxStyle.BioAlchemyCentrifuge,
                "#7BFF2E", "#3AE868", "#A84DFF", "stage_ground_bio_spore_pool", "stage_ground_bio_spore_pool",
                SkillWeatherMode.BioSporeAcidMist, SkillGroundMode.BioAcidMandala,
                "Agitação do Catalisador Ácido", "Quebra da Ampola em Cruz", "Ebulição Corrosiva no Piso", "Vapor Tóxico Venenoso", "Corrosão Persistente");
            AddCustom5("alq_antitoxin", "Soro Purificador", "Purifying Antitoxin", "Bio-Alquimista", SkillUiUxStyle.BioAlchemyCentrifuge,
                "#FFFFFF", "#88F8FF", "#3CF2A8", "stage_ground_sacred_cathedral", "stage_ground_bio_spore_pool",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.SacredCathedralRose,
                "Destilação Cristalina", "Anel de Purificação no Chão", "Vaporização de Toxinas", "Limpeza Total de Debuffs", "Brisa Estéril Turquesa");
            AddCustom5("alq_eter_cell", "Injeção de Célula de Éter", "Aether Cell Injection", "Bio-Alquimista", SkillUiUxStyle.BioAlchemyCentrifuge,
                "#38B6FF", "#FFE278", "#92F4FF", "stage_ground_storm_circuit", "stage_ground_bio_spore_pool",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.BioAcidMandala,
                "Pressurização da Célula Azul", "Conduíte de Éter no Solo", "Injeção de Plasma Líquido", "Restauração Rápida de MP", "Luminosidade Safira");
            AddCustom6("alq_defib", "Desfibrilador Quântico", "Quantum Defibrillator", "Bio-Alquimista", SkillUiUxStyle.BioAlchemyCentrifuge,
                "#FFE055", "#64F0FF", "#3CF2A8", "stage_ground_storm_circuit", "stage_solar_supernova_corona",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.StormConduitGrid,
                "Carga dos Eletrodos Quânticos", "Circuito Bio-Voltaico no Piso", "Trovão Curativo Local", "Choque de Reanimação Vital", "Retorno dos Sinais Vitais", "Campo Protetor Pós-Revive");
            AddCustom7("alq_panacea_nova", "Elixir da Convergência", "Convergence Panacea", "Bio-Alquimista · ULTIMATE", SkillUiUxStyle.BioAlchemyCentrifuge,
                "#3CF2A8", "#FFE26B", "#64F4FF", "stage_ground_bio_spore_pool", "stage_ground_sacred_cathedral",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.GenesisCrystalRoots,
                "Fusão dos 4 Frascos Primordiais", "Mandala Alquímica Gigante", "Chuva Esmeralda das Nuvens", "Ebulição da Vida no Solo", "Cúpula Panaceia: Cura Total", "Purificação + Protect + Regen", "Jardim Alquímico Dourado", null, 10);

            // ==================== 3. VANGUARDA (6) ====================
            AddCustom5("van_bastion_taunt", "Chamado do Bastião", "Bastion Taunt", "Vanguarda", SkillUiUxStyle.TectonicSeismograph,
                "#FFD04B", "#3A82FF", "#FFFFFF", "stage_ground_sacred_cathedral", "stage_ground_magma_fissure",
                SkillWeatherMode.SeismicDustSquall, SkillGroundMode.KineticCraterSlash,
                "Batida no Peitoral Blindado", "Onda Gravitacional de Provocação", "Selo de Bastião sob os Pés", "Imposição de Enmity + Protect", "Postura Inabalável");
            AddCustom5("van_break_weapon", "Quebra de Armamento", "Weapon Rend", "Vanguarda", SkillUiUxStyle.TectonicSeismograph,
                "#FF7A32", "#FFE0A8", "#FFD04B", "stage_kinetic_slash_crescent", "stage_ground_magma_fissure",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.KineticCraterSlash,
                "Elevação da Lâmina Incandescente", "Impacto Descendente Cobre", "Estilhaçamento do Fio Inimigo", "Redução de Poder Ofensivo", "Faíscas de Aço Fraturado");
            AddCustom5("van_break_armor", "Ruptura de Couraça", "Armor Shatter", "Vanguarda", SkillUiUxStyle.TectonicSeismograph,
                "#FF9C42", "#C8D4E6", "#FF5824", "stage_ground_magma_fissure", "stage_kinetic_slash_crescent",
                SkillWeatherMode.SeismicDustSquall, SkillGroundMode.MagmaFissureCracks,
                "Foco nas Juntas da Armadura", "Fenda Sísmica Horizontal", "Ruptura Brutal de Placas", "Estilhaços Blindados Voando", "Exposição de Defesa");
            AddCustom5("van_kinetic_brake", "Freio Cinético", "Kinetic Brake", "Vanguarda", SkillUiUxStyle.TectonicSeismograph,
                "#A6B6CC", "#4CD8FF", "#FFD04B", "stage_chrono_astrolabe_ring", "stage_ground_magma_fissure",
                SkillWeatherMode.GravityPressureSquall, SkillGroundMode.KineticCraterSlash,
                "Travamento de Escudo no Chão", "Selo de Ferro Sob os Pés", "Choque de Retenção Cinética", "Aplicação de Slow Pesado", "Âncora Metálica Residual");
            AddCustom6("van_ether_drain", "Corte de Interferência", "Ether Drain Slash", "Vanguarda", SkillUiUxStyle.TectonicSeismograph,
                "#7B42FF", "#38D6FF", "#FF5288", "stage_ground_void_abyss_rift", "stage_kinetic_slash_crescent",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "Magnetização da Lâmina", "Selo Anti-Magia no Piso", "Corte Violeta Silenciador", "Sifão Magnético de Éter", "Ruptura de Conjuração (Silence)", "Absorção para o Conjurador");
            AddCustom7("van_titan_slam", "Esmagamento Titânico", "Titan Seismic Slam", "Vanguarda · ULTIMATE", SkillUiUxStyle.TectonicSeismograph,
                "#FFB833", "#FF6E24", "#FFE89A", "stage_ground_magma_fissure", "stage_solar_supernova_corona",
                SkillWeatherMode.SeismicDustSquall, SkillGroundMode.MagmaFissureCracks,
                "Salto Blindado de Titã", "Sombra Sísmica em Diamante", "Nuvem de Poeira & Rocha Suspensa", "Queda Meteórica da Arma", "CRATERA TITÂNICA 360°", "Onda de Empurrão + Atordoar", "Fissuras Vulcânicas Fumegantes", null, 16);

            // ==================== 4. ATIRADOR DE FÓTONS (6) ====================
            AddCustom5("ati_focused_shot", "Tiro Concentrado", "Focused Photon Shot", "Atirador de Fótons", SkillUiUxStyle.OrbitalBallisticHud,
                "#FFE866", "#24F0FF", "#FFFFFF", "stage_orbital_reticle_hud", "stage_orbital_reticle_hud",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.OrbitalTargetLock,
                "Abertura do Retículo Solar", "Compressão de Fótons na Corda", "Disparo de Anel Concêntrico", "Impacto Luminescente", "Rastro Óptico Desvanecendo");
            AddCustom5("ati_knee_shot", "Tiro no Joelho", "Stasis Knee Shot", "Atirador de Fótons", SkillUiUxStyle.OrbitalBallisticHud,
                "#38E8FF", "#8A6BFF", "#FFFFFF", "stage_orbital_reticle_hud", "stage_cyber_phase_glitch",
                SkillWeatherMode.SubtleAmbientShift, SkillGroundMode.OrbitalTargetLock,
                "Escaneamento das Articulações", "Mira Balística Inferior", "Disparo de Estase Rápido", "Trava Gravitacional nos Pés", "Alvo Imobilizado");
            AddCustom5("ati_recoil_vault", "Salto de Recuo", "Recoil Vault Shot", "Atirador de Fótons", SkillUiUxStyle.OrbitalBallisticHud,
                "#FFFFFF", "#38D6FF", "#FFE266", "stage_kinetic_slash_crescent", "stage_orbital_reticle_hud",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.OrbitalTargetLock,
                "Disparo Duplo de Impulso", "Salto Acrobático para Trás", "Onda de Vento Barométrico", "Aterrissagem com Haste", "Nova Linha de Tiro");
            AddCustom6("ati_armor_pierce", "Disparo Perfurante de Fótons", "Photon Armor Pierce", "Atirador de Fótons", SkillUiUxStyle.OrbitalBallisticHud,
                "#FFFFFF", "#1AF0FF", "#FFE866", "stage_orbital_reticle_hud", "stage_solar_supernova_corona",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.StormConduitGrid,
                "Alinhamento do Feixe Linear", "Marcação em Linha no Solo", "Sobrecarga Óptica Canalizada", "Raio Perfurante Ignorando Blindagem", "Estilhaçamento de Couraça", "Calor Residual no Ar");
            AddCustom6("ati_headshot_aim", "Mira Craniana — Headshot", "Holo Headshot Aim", "Atirador de Fótons", SkillUiUxStyle.OrbitalBallisticHud,
                "#FFD644", "#FF3E4D", "#FFFFFF", "stage_orbital_reticle_hud", "stage_solar_supernova_corona",
                SkillWeatherMode.ChronoRainFreeze, SkillGroundMode.OrbitalTargetLock,
                "Respiração Presa & Zoom Tático", "Travamento Holográfico no Crânio", "Desaceleração do Instante", "Disparo Cirúrgico Letal", "Flash Concussivo (-TP & Blind)", "Cápsula Luminosa Caindo",
                MakeTemporal(TemporalDistortionMode.MicroTimeDilate, 0.85f, 0.45f, 0.048f, 0.016f, 0.35f, 0.18f, 0.55f, 0.14f, "FOCO BALÍSTICO · 0.45×", "BALLISTIC FOCUS · 0.45×"), 0);
            AddCustom7("ati_photon_rain", "Chuva de Fótons Orbitais", "Orbital Photon Rain", "Atirador de Fótons · ULTIMATE", SkillUiUxStyle.OrbitalBallisticHud,
                "#FFF29C", "#38E8FF", "#FFFFFF", "stage_orbital_reticle_hud", "stage_solar_supernova_corona",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.OrbitalTargetLock,
                "Sinalizador para Satélites de ANU", "Retículo Gigante em Diamante", "Abertura das Nuvens Orbitais", "Descida de 24 Lanças de Fótons", "BOMBARDEIO SOLAR TOTAL", "Explosões Fotônicas em Cascata", "Solo Saturado de Luz Pura", null, 10);

            // ==================== 5. CIBERMONGE (8) ====================
            AddCustom5("mon_spin", "Impacto Giratório", "Whirlwind Chi Spin", "Cibermonge", SkillUiUxStyle.KineticComboSlashCard,
                "#FFD84D", "#FF9838", "#FFFFFF", "stage_kinetic_slash_crescent", "stage_kinetic_slash_crescent",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.KineticCraterSlash,
                "Giro de Chi Dourado", "Redemoinho de Poeira 360°", "Chute Ciclônico Circular", "Faíscas Cinéticas Radiais", "Equilíbrio Marcial");
            AddCustom5("mon_aura", "Pulso de Éter", "Compressed Aura Sphere", "Cibermonge", SkillUiUxStyle.KineticComboSlashCard,
                "#FFE266", "#48F0FF", "#FFFFFF", "stage_solar_supernova_corona", "stage_kinetic_slash_crescent",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.KineticCraterSlash,
                "Compressão de Ar entre as Palmas", "Esfera Densa de Chi", "Disparo Retilíneo Supersônico", "Detonação Concussiva", "Ondas de Pressão no Ar");
            AddCustom5("mon_chakra", "Fluxo Interno — Chakra", "Chakra Lotus Flow", "Cibermonge", SkillUiUxStyle.KineticComboSlashCard,
                "#38F2A8", "#FFD84D", "#E8FFF8", "stage_genesis_crystal_roots", "stage_ground_sacred_cathedral",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.SacredCathedralRose,
                "Respiração Profunda de Chi", "Lótus Dourado-Esmeralda no Solo", "Ascensão de Pétalas Vitais", "Restauração de HP e MP", "Harmonia Interior");
            AddCustom5("mon_purif", "Descontaminar", "Pure White Detox", "Cibermonge", SkillUiUxStyle.KineticComboSlashCard,
                "#FFFFFF", "#82F4FF", "#FFD84D", "stage_ground_sacred_cathedral", "stage_ground_sacred_cathedral",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.SacredCathedralRose,
                "Selo Marcial Purificador", "Onda Radial Branca no Chão", "Expulsão de Maldições", "Clarão de Limpeza 360°", "Paz Cristalina");
            AddCustom6("mon_rep", "Sequência Hidráulica", "Hydraulic Flurry", "Cibermonge", SkillUiUxStyle.KineticComboSlashCard,
                "#FF8C28", "#FFE055", "#FFFFFF", "stage_kinetic_slash_crescent", "stage_ground_magma_fissure",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.KineticCraterSlash,
                "Ignição Hidráulica dos Braços", "Base Rachada sob Pressão", "Rajada Veloz de 3 a 9 Golpes", "Superaquecimento dos Punhos", "Finalização Explosiva", "Vapor Quente Ascendente");
            AddCustom6("mon_shock", "Onda de Choque", "Tectonic Shockwave", "Cibermonge", SkillUiUxStyle.TectonicSeismograph,
                "#FF9C38", "#FFE066", "#7A4824", "stage_ground_magma_fissure", "stage_ground_magma_fissure",
                SkillWeatherMode.SeismicDustSquall, SkillGroundMode.MagmaFissureCracks,
                "Soco Cravado no Solo", "Fenda Linear de 8 Metros", "Levantamento de Blocos de Pedra", "Propagação Sísmica Rápida", "Erupção no Fim da Linha", "Poço de Poeira Assentando", null, 12);
            AddCustom6("mon_rev", "Reanimar", "Chi Vitality Revive", "Cibermonge", SkillUiUxStyle.KineticComboSlashCard,
                "#38FFB8", "#FFD84D", "#FFFFFF", "stage_ground_sacred_cathedral", "stage_solar_supernova_corona",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.SacredCathedralRose,
                "Imposição das Palmas de Chi", "3 Anéis Ressuscitadores no Chão", "Raios Solares de Vida", "Pulso Direto no Espírito", "Erguer do Aliado", "Chama Esmeralda-Ouro");
            AddCustom7("mon_doom", "Golpe de Colapso", "Collapse Doom Palm", "Cibermonge · ULTIMATE", SkillUiUxStyle.KineticComboSlashCard,
                "#9B38FF", "#FF4268", "#FFD84D", "stage_gravity_lensing_vortex", "stage_ground_void_abyss_rift",
                SkillWeatherMode.GravityPressureSquall, SkillGroundMode.GravitySingularityWell,
                "Recuo Absoluto do Punho", "Silêncio de Pressão Barométrica", "Esfera de Chi Violeta Comprimida", "Impacto Penetrante de Palma", "ARREMESSO 3.5M+ & ONDA DE COLAPSO", "Selo de Condenação (Doom)", "Cratera de Pressão Residual",
                MakeTemporal(TemporalDistortionMode.MicroTimeDilate, 2.20f, 0.35f, 0.084f, 0.025f, 0.50f, 0.28f, 0.38f, 0.22f, "IMPACTO DE COLAPSO · 2.2G", "COLLAPSE PALM · 2.2G"), 14);

            // ==================== 6. SAQUEADOR (6) ====================
            AddCustom5("saq_backstab", "Corte nas Costas", "Shadow Backstab", "Saqueador", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#E8F4FF", "#24F0FF", "#FF4898", "stage_kinetic_slash_crescent", "stage_cyber_phase_glitch",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.CyberHoloMatrix,
                "Posicionamento de Flanco", "Duplo Arco Prateado", "Corte Cirúrgico (+60% Costas)", "Flash de Crítico Furtivo", "Recuo Ágil");
            AddCustom5("saq_steal_gold", "Sifão de Créditos & EXP", "Credit & EXP Siphon", "Saqueador", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#FFD84D", "#FFF6B8", "#38F0FF", "stage_cyber_phase_glitch", "stage_orbital_reticle_hud",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.CyberHoloMatrix,
                "Varredura de Cofre Alvo", "Cabo Dourado de Extração", "Puxão de Créditos SOB", "Faiscamento Dourado", "Transferência Concluída");
            AddCustom5("saq_smoke_dash", "Passo de Fumaça", "Optical Smoke Dash", "Saqueador", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#BCCAE0", "#64E8FF", "#6C48FF", "stage_cyber_phase_glitch", "stage_cyber_phase_glitch",
                SkillWeatherMode.BioSporeAcidMist, SkillGroundMode.CyberHoloMatrix,
                "Detonação de Cápsula Óptica", "Cortina de Fumaça Prateada", "Camuflagem de Fase", "Deslocamento Fantasma", "Invisibilidade Ativa");
            AddCustom5("saq_steal_gear", "Extração de Equipamento", "Magnetic Gear Extract", "Saqueador", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#DCE8FF", "#FFB842", "#24F0FF", "stage_orbital_reticle_hud", "stage_cyber_phase_glitch",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.StormConduitGrid,
                "Travamento Magnético no Item", "Cabo de Pulso Eletromagnético", "Arrancamento Instantâneo", "Quebra de Bônus Inimigo", "Espólio Capturado");
            AddCustom6("saq_charm", "Sedução Neural", "Neural Stardust Charm", "Saqueador", SkillUiUxStyle.PsionicMindEye,
                "#FF68C8", "#FFD866", "#B86BFF", "stage_harmonic_neon_wave", "stage_psionic_mind_iris",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.HarmonicNeonRings,
                "Lançamento de Poeira Estelar", "Espiral Rosa-Dourada no Chão", "Brilho Hipnótico no Ar", "Reprogramação Neural (Charm)", "Coração Holográfico", "Alvo Encantado");
            AddCustom7("saq_phantom_heist", "Roubo Quântico", "Quantum Phantom Heist", "Saqueador · ULTIMATE", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#1AF0FF", "#FF58C8", "#FFD84D", "stage_cyber_phase_glitch", "stage_kinetic_slash_crescent",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.CyberHoloMatrix,
                "Ativação da Matriz Fantasma", "Grade Holográfica sob o Alvo", "Multiplicação em 4 Sombras", "4 Cortes Quânticos Simultâneos", "EXTRAÇÃO SUPREMA DE ENERGIA", "Explosão Cromática RGB", "Retorno Sem Vestígios",
                MakeTemporal(TemporalDistortionMode.DimensionalPhaseRift, -0.30f, 0.45f, 0.072f, 0.028f, 0.60f, 0.22f, 0.50f, 0.18f, "FASE QUÂNTICA · 4 CORTES", "QUANTUM PHASE · 4 STRIKES"), 8);

            // ==================== 7. LUMINAR (8 — cada skill com UI-UX, solo, clima e paleta exclusivos!) ====================
            AddCustom5("lum_restore", "Luz Restauradora", "Solar Restore", "Luminar", SkillUiUxStyle.SolarCathedralHalo,
                "#FFE47A", "#7CEEFF", "#FFFFFF", "stage_weather_celestial_rays", "stage_ground_sacred_cathedral",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.SacredCathedralRose,
                "Prece do Eclipse Solar", "Rosácea Sagrada no Chão", "Feixes Solares Descendo", "Lótus de Cura em Área", "Pétalas de Luz Curativa");
            AddCustom5("lum_regen", "Campo de Nanoregeneração", "Bio-Nano Regen Field", "Luminar", SkillUiUxStyle.BioAlchemyCentrifuge,
                "#22F288", "#9BFF52", "#00E8A8", "stage_ground_bio_spore_pool", "stage_genesis_crystal_roots",
                SkillWeatherMode.BioSporeAcidMist, SkillGroundMode.GenesisCrystalRoots,
                "Ativação da Centrífuga Nano", "Raízes Esmeralda no Solo", "Nuvem de Esporos Vitais", "Anéis Orbitais de Regen", "Regeneração Celular Contínua");
            AddCustom5("lum_protect", "Égide Física", "Solar Gold Protect", "Luminar", SkillUiUxStyle.AnuSovereignButterfly,
                "#FFB82E", "#FFF0A8", "#FFFFFF", "stage_anu_butterfly_seal", "stage_anu_butterfly_seal",
                SkillWeatherMode.SeismicDustSquall, SkillGroundMode.AnuButterflySeal,
                "Selo Dourado da Égide", "Asas Protetoras no Chão", "Cúpula Dourada Concêntrica", "Blindagem Física Ativa", "Runas Solares Orbitais");
            AddCustom5("lum_shell", "Domo Arcano", "Silver-Violet Shell", "Luminar", SkillUiUxStyle.PsionicMindEye,
                "#DCE6FF", "#A855FF", "#FFFFFF", "stage_psionic_mind_iris", "stage_psionic_mind_iris",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.PsionicSynapseWeb,
                "Convocação Prata-Violeta", "Teia Anti-Magia no Piso", "Véu Prismático Concêntrico", "Barreira Mágica Ativa", "Brilho Lunisolar");
            AddCustom6("lum_purify", "Purgação Estelar", "Pure Light Purify", "Luminar", SkillUiUxStyle.NeonSynthEqualizer,
                "#E8FFFF", "#38E8FF", "#FFF4B8", "stage_harmonic_neon_wave", "stage_weather_celestial_rays",
                SkillWeatherMode.GlacialFrostFlurry, SkillGroundMode.HarmonicNeonRings,
                "Abertura do Prisma Branco", "Ondas Harmônicas no Chão", "Dissipação de Névoas Sombrias", "Pulso Puro Eliminando Debuffs", "Chuva de Cristais Solares", "Santuário Purificado");
            AddCustom6("lum_sol_retrogrado", "Sol Retrógrado", "Retrograde Sun", "Luminar", SkillUiUxStyle.ChronoAstrolabeDial,
                "#FFD04A", "#5A2298", "#FFE89E", "stage_chrono_astrolabe_ring", "stage_solar_supernova_corona",
                SkillWeatherMode.ChronoRainReverseUpward, SkillGroundMode.ChronoAstrolabeDial,
                "Ignição do Sol Negro", "Astrolábio Reverso no Solo", "Luz Caindo Para Cima", "Rebobinamento de Feridas (3s)", "Clarão Invertido Cegante", "Ciclo Solar Restaurado",
                MakeTemporal(TemporalDistortionMode.TimeRewindReverse, -0.45f, -1.0f, 0.082f, 0.024f, 0.92f, 0.25f, 0.72f, 0.26f, "SOL RETRÓGRADO · TEMPO -1.0x", "RETROGRADE SUN · TIME -1.0x"), 6);
            AddCustom6("lum_resurrect", "Despertar Solar", "Celestial Resurrect", "Luminar", SkillUiUxStyle.CelestialSummonGrimoire,
                "#FFF5E4", "#FF9E64", "#88F4FF", "stage_summon_constellation_gate", "stage_weather_celestial_rays",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.ConstellationPortal,
                "Abertura dos Céus em Aurora", "Portal Estelar Sob o Aliado", "Asas Etéreas Descendo", "Ressurreição Completa (100% HP)", "Selo de Reraise Imortal", "Coro de Luz Solar");
            AddCustom7("lum_holy", "Feixe Solar — Holy", "Solar Pillar Holy", "Luminar · ULTIMATE", SkillUiUxStyle.PrimordialGenesisCrown,
                "#FFFDF0", "#FFD84D", "#64F4FF", "stage_solar_supernova_corona", "stage_ground_sacred_cathedral",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.SacredCathedralRose,
                "Manifestação das 5 Esferas Solares", "Coroa Solar Gravada no Solo", "Partição Total das Nuvens", "Convergência das Esferas no Zênite", "PILAR COLOSSAL HOLY!", "Onda Sagrada de Julgamento", "Chuva de Pétalas de Sol", null, 12);

            // ==================== 8. ARCANISTA DE PLASMA (7) ====================
            AddCustom5("arc_fire", "Explosão de Plasma Solar", "Solar Plasma Fire", "Arcanista de Plasma", SkillUiUxStyle.PlasmaReactorOverload,
                "#FF5818", "#FFE055", "#FFFFFF", "stage_solar_supernova_corona", "stage_ground_magma_fissure",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.MagmaFissureCracks,
                "Fusão de Mini-Estrela", "Solo Escaldante em Cruz", "Detonação Termobárica", "Onda de Queimadura", "Brasas Incandescentes");
            AddCustom5("arc_bliz", "Lança Crio-Zero", "Cryo-Zero Glacier", "Arcanista de Plasma", SkillUiUxStyle.PlasmaReactorOverload,
                "#68EEFF", "#E8FCFF", "#4898FF", "stage_ground_cryo_bloom", "stage_ground_cryo_bloom",
                SkillWeatherMode.GlacialFrostFlurry, SkillGroundMode.CryoFrostBloom,
                "Queda Súbita de Temperatura", "Roseta de Gelo no Solo", "Nevasca Local Congelante", "Estalagmites Octogonais", "Geada Desaceleradora");
            AddCustom6("arc_thun", "Arco Voltaico", "Forked Ionic Lightning", "Arcanista de Plasma", SkillUiUxStyle.PlasmaReactorOverload,
                "#42E8FF", "#FFFFFF", "#8C68FF", "stage_ground_storm_circuit", "stage_ground_storm_circuit",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.StormConduitGrid,
                "Carregamento do Céu Iônico", "Selo Condutor em Diamante", "Nuvens Trovejantes Escuras", "4 Raios Ramificados do Céu", "Sobrecarga Elétrica no Solo", "Faiscamento Residual");
            AddCustom5("arc_pois", "Nuvem de Radiação", "Toxic Mutagen Vortex", "Arcanista de Plasma", SkillUiUxStyle.PlasmaReactorOverload,
                "#68FF38", "#A842FF", "#2CE878", "stage_ground_bio_spore_pool", "stage_ground_bio_spore_pool",
                SkillWeatherMode.BioSporeAcidMist, SkillGroundMode.BioAcidMandala,
                "Fissão Radioativa Verde-Roxa", "Poça Mutagênica no Piso", "Vórtice Ácido Tóxico", "Contaminação em Cruz", "Gás Radioativo Pairando");
            AddCustom5("arc_toad", "Transmutação Quântica", "Quantum Transmute", "Arcanista de Plasma", SkillUiUxStyle.PlasmaReactorOverload,
                "#A64DFF", "#36F288", "#FFE066", "stage_ground_bio_spore_pool", "stage_cyber_phase_glitch",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.BioAcidMandala,
                "Reescrita Molecular", "Anel de Transmutação", "Raio Violeta-Esmeralda", "Colapso de Forma (Toad)", "Bolhas Quânticas");
            AddCustom6("arc_death", "Desintegração Molecular", "Crimson Reaper Death", "Arcanista de Plasma", SkillUiUxStyle.VoidSingularityHorizon,
                "#E61C48", "#280624", "#9C38FF", "stage_ground_void_abyss_rift", "stage_kinetic_slash_crescent",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "Abertura do Vórtice Carmesim", "Fenda da Morte Sob o Alvo", "Eclipse Negro Instantâneo", "Corte da Foice Espectral", "Desintegração Molecular (Doom)", "Cinzas Rubi no Ar");
            AddCustom7("arc_flare", "Fulgor Estelar — Flare", "Stellar Flare Supernova", "Arcanista de Plasma · ULTIMATE", SkillUiUxStyle.PlasmaReactorOverload,
                "#FFFFFF", "#48E8FF", "#FF7A28", "stage_solar_supernova_corona", "stage_gravity_lensing_vortex",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.MagmaFissureCracks,
                "Colapso do Reator de Plasma", "Sucção Térmica em 360°", "Implosão Azul-Branca do Ar", "Saturação Estelar Crítica", "SUPERNOVA DUPLA FLARE!", "Derretimento de Escudos (-30% MDEF)", "Solo Vitrificado em Brasa",
                MakeTemporal(TemporalDistortionMode.SingularityCollapse, 2.50f, 0.42f, 0.095f, 0.030f, 0.70f, 0.25f, 0.42f, 0.22f, "IMPLOSÃO FLARE · 2.5G", "FLARE IMPLOSION · 2.5G"), 16);

            // ==================== 9. PSIÔNICO (6) ====================
            AddCustom5("psi_blind", "Blefe Óptico", "Indigo Optical Blind", "Psiônico", SkillUiUxStyle.PsionicMindEye,
                "#4F32B8", "#96B2FF", "#E8D8FF", "stage_psionic_mind_iris", "stage_psionic_mind_iris",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.PsionicSynapseWeb,
                "Abertura do Olho Índigo", "Névoa Óptica no Solo", "Pulso de Cegueira Neural", "Ofuscação Sensorial", "Sombra Índigo Persistente");
            AddCustom5("psi_silence", "Corte Vocal", "Crimson Vocal Seal", "Psiônico", SkillUiUxStyle.PsionicMindEye,
                "#E82852", "#A84DFF", "#FFD8E8", "stage_psionic_mind_iris", "stage_ground_void_abyss_rift",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.PsionicSynapseWeb,
                "Selo Carmesim de Silêncio", "Teia Vocal no Chão", "Cruzamento Neural Bloqueador", "Corte de Conjuração", "Silêncio Absoluto");
            AddCustom5("psi_drain", "Sifão Vital & de Éter", "Siphon Tendril Stream", "Psiônico", SkillUiUxStyle.PsionicMindEye,
                "#E62858", "#38C8FF", "#9C48FF", "stage_psionic_mind_iris", "stage_harmonic_neon_wave",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.PsionicSynapseWeb,
                "Conexão Sináptica no Alvo", "Fios Rubi-Azuis de Dreno", "Sucção de 25% HP e MP", "Refluxo de Energia ao Conjurador", "Vitalidade Absorvida");
            AddCustom6("psi_confuse", "Curto-Circuito Neural", "Neural Short-Circuit", "Psiônico", SkillUiUxStyle.PsionicMindEye,
                "#B84CFF", "#FFD654", "#38F0FF", "stage_psionic_mind_iris", "stage_ground_storm_circuit",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.PsionicSynapseWeb,
                "Invasão da Íris Psiônica", "Espiral Sináptica no Solo", "Estática Mental no Ar", "Sobrecarga Neural (Confuse)", "Anéis Hipnóticos Desordenados", "Eco de Desorientação");
            AddCustom6("psi_atheist", "Corte de Sinal", "Signal Cutoff", "Psiônico", SkillUiUxStyle.PsionicMindEye,
                "#8C98A8", "#3E4A5C", "#B8C8FF", "stage_psionic_mind_iris", "stage_cyber_phase_glitch",
                SkillWeatherMode.ChronoRainFreeze, SkillGroundMode.CyberHoloMatrix,
                "Anulação de Frequência Arcana", "Selo Cinza-Aço no Piso", "Dessaturação do Campo Mágico", "Desconexão Total do Éter (Atheist)", "Silêncio de Sinal", "Vácuo Arcano Residual");
            AddCustom7("psi_petrify", "Cristalização", "Quartz Petrify", "Psiônico · ULTIMATE", SkillUiUxStyle.PsionicMindEye,
                "#7CA8CC", "#B86BFF", "#E8F4FF", "stage_ground_cryo_bloom", "stage_psionic_mind_iris",
                SkillWeatherMode.GlacialFrostFlurry, SkillGroundMode.CryoFrostBloom,
                "Foco Absoluto do 3º Olho", "Veios de Quartzo Brotando no Solo", "Esfriamento Súbito da Atmosfera", "Envolvimento Mineral Ascendente", "ESTÁTUA DE QUARTZO (PETRIFY)", "Onda de Cristalização 360°", "Monólito Silencioso", null, 12);

            // ==================== 10. TERRAFORMADOR (6) ====================
            AddCustom5("ter_tectonic", "Fratura Tectônica", "Tectonic Fracture", "Terraformador", SkillUiUxStyle.TectonicSeismograph,
                "#E68A2E", "#FFD06B", "#7A4824", "stage_ground_magma_fissure", "stage_ground_magma_fissure",
                SkillWeatherMode.SeismicDustSquall, SkillGroundMode.MagmaFissureCracks,
                "Leitura Tectônica do Subsolo", "Rachadura Âmbar em Cruz", "Pilares de Pedra Irrompendo", "Imobilização Sísmica", "Poeira Mineral");
            AddCustom6("ter_tidal", "Maremoto Local", "Local Tidal Wave", "Terraformador", SkillUiUxStyle.TectonicSeismograph,
                "#1ED8E8", "#A8FFFF", "#1478D8", "stage_ground_cryo_bloom", "stage_weather_celestial_rays",
                SkillWeatherMode.TidalRainDownpour, SkillGroundMode.CryoFrostBloom,
                "Condensação Hídrica do Bioma", "Espuma Turquesa no Chão", "Chuva Torrencial Súbita", "Onda de Maremoto Avançando", "Arrasto e Slow Aquático", "Poças Cintilantes");
            AddCustom5("ter_spore_mist", "Névoa de Esporos", "Spore Mist", "Terraformador", SkillUiUxStyle.TectonicSeismograph,
                "#38E888", "#A84DFF", "#B8FF98", "stage_ground_bio_spore_pool", "stage_genesis_crystal_roots",
                SkillWeatherMode.BioSporeAcidMist, SkillGroundMode.BioAcidMandala,
                "Germinação Instantânea", "Tapete de Esporos no Solo", "Nuvem Esmeralda-Violeta", "Envenenamento em Cruz", "Brilho Fúngico");
            AddCustom6("ter_solar_wind", "Vento Solar", "Solar Wind Flare", "Terraformador", SkillUiUxStyle.TectonicSeismograph,
                "#FF841E", "#FFE259", "#FFFFFF", "stage_solar_supernova_corona", "stage_weather_celestial_rays",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.MagmaFissureCracks,
                "Ignição da Corrente Térmica", "Faixa Escaldante em Linha", "Rajada de Ar Incandescente", "Vento Solar com Empurrão", "Rastro de Queimadura", "Miragem Quente");
            AddCustom6("ter_cryo_bloom", "Cristalização Glacial", "Glacial Cryo Bloom", "Terraformador", SkillUiUxStyle.TectonicSeismograph,
                "#68E8FF", "#E6FCFF", "#4888FF", "stage_ground_cryo_bloom", "stage_ground_cryo_bloom",
                SkillWeatherMode.GlacialFrostFlurry, SkillGroundMode.CryoFrostBloom,
                "Zero Absoluto no Bioma", "Florescer Glacial em Diamante", "Nevasca Súbita de Cristais", "Espinhos de Gelo Congelantes", "Paralisia Glacial (Stop)", "Cristais Reluzentes");
            AddCustom7("ter_planet_pulse", "Ressonância Planetária", "Planetary Tri-Biome Pulse", "Terraformador · ULTIMATE", SkillUiUxStyle.TectonicSeismograph,
                "#2EE59D", "#FF7E24", "#48E8FF", "stage_genesis_crystal_roots", "stage_ground_magma_fissure",
                SkillWeatherMode.SeismicDustSquall, SkillGroundMode.GenesisCrystalRoots,
                "Conexão com o Núcleo do Planeta", "Tri-Selo Terra·Mar·Magma no Solo", "Clima Revolto em 3 Biomas", "Erguimento Tectônico de Rochas", "PULSO PLANETÁRIO COLOSSAL!", "Onda Tri-Elemental + Atordoar", "Ecossistema em Ressonância", null, 16);

            // ==================== 11. LANÇADOR ORBITAL (6) ====================
            AddCustom5("lan_thrust", "Estocada Perfurante", "Piercing Lance", "Lançador Orbital", SkillUiUxStyle.OrbitalBallisticHud,
                "#38B6FF", "#EBF6FF", "#FFE066", "stage_kinetic_slash_crescent", "stage_orbital_reticle_hud",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.KineticCraterSlash,
                "Alinhamento da Lança", "Trilho Linear de 2 Casas", "Estocada Dupla Perfurante", "Estouro de Pressão Sônica", "Recuo Controlado");
            AddCustom5("lan_low_jump", "Salto Tático", "Tactical Thruster Jump", "Lançador Orbital", SkillUiUxStyle.OrbitalBallisticHud,
                "#42C2FF", "#A6ECFF", "#FFFFFF", "stage_orbital_reticle_hud", "stage_ground_magma_fissure",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.OrbitalTargetLock,
                "Propulsão Curta de Salto", "Alvo Travado Abaixo", "Mergulho Perfurante", "Cratera de Impacto", "Estabilização Rápida");
            AddCustom5("lan_sky_pierce", "Lança Antiaérea", "Anti-Air Sky Pierce", "Lançador Orbital", SkillUiUxStyle.OrbitalBallisticHud,
                "#24F0FF", "#FFE266", "#FFFFFF", "stage_ground_storm_circuit", "stage_orbital_reticle_hud",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.StormConduitGrid,
                "Rastreio Aéreo de Alvo", "Carga Voltaica na Ponta", "Disparo Ascendente (+50% Aéreo)", "Relâmpago Antiaéreo", "Faiscamento no Solo");
            AddCustom6("lan_mach_sweep", "Varredura Supersônica", "Supersonic Mach Sweep", "Lançador Orbital", SkillUiUxStyle.OrbitalBallisticHud,
                "#F0FAFF", "#48D8FF", "#FFE266", "stage_kinetic_slash_crescent", "stage_kinetic_slash_crescent",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.KineticCraterSlash,
                "Aceleração Rotacional da Lança", "Círculo Sônico de 360°", "Quebra da Barreira do Som", "Varredura Mach com Empurrão", "Anel de Vapor Branco", "Poeira em Espiral");
            AddCustom6("lan_orbital_drop", "Salto Orbital", "Orbital Mach Drop", "Lançador Orbital", SkillUiUxStyle.OrbitalBallisticHud,
                "#42C2FF", "#FFFFFF", "#FFD84D", "stage_orbital_reticle_hud", "stage_ground_magma_fissure",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.OrbitalTargetLock,
                "Decolagem de Alta Altitude", "Alvo Orbital Marcado no Solo", "Reentrada com Cone Mach", "QUEDA ORBITAL 1.8×", "Onda de Cratera + Atordoar", "Vapor de Propulsão", null, 12);
            AddCustom7("lan_meteor_lance", "Lança do Cometa", "Comet Meteor Lance", "Lançador Orbital · ULTIMATE", SkillUiUxStyle.OrbitalBallisticHud,
                "#24F0FF", "#FFD44D", "#FF7828", "stage_orbital_reticle_hud", "stage_solar_supernova_corona",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.MagmaFissureCracks,
                "Salto à Estratosfera", "Selo de Impacto em Diamante", "Nuvens Rasgadas por Cauda Cometa", "Descida Incandescente Mach 10", "IMPACTO DA LANÇA DO COMETA!", "Explosão de Cratera + Queimadura", "Rastro Estelar Fumegante", null, 16);

            // ==================== 12. EMISSÁRIO (6) ====================
            AddCustom5("emi_inspire", "Frequência de Coragem", "Courage Frequency", "Emissário", SkillUiUxStyle.NeonSynthEqualizer,
                "#FFD84D", "#FFF6C2", "#48F0FF", "stage_harmonic_neon_wave", "stage_ground_sacred_cathedral",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.HarmonicNeonRings,
                "Afinação da Voz Estelar", "Anéis Sonoros Dourados", "Ressonância de Coragem", "Inspiração em Área", "Eco Harmônico");
            AddCustom5("emi_intimidate", "Pulso de Pavor", "Dread Shock Pulse", "Emissário", SkillUiUxStyle.NeonSynthEqualizer,
                "#E62848", "#FF8E52", "#280818", "stage_harmonic_neon_wave", "stage_ground_void_abyss_rift",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.HarmonicNeonRings,
                "Grave Sub-Sônico Ameaça", "Ondas Carmesim no Chão", "Pulso de Pavor em Cruz", "Quebra de Moral Inimiga", "Vibração Sombria");
            AddCustom5("emi_attune", "Super-Sintonia", "Crystal Attunement", "Emissário", SkillUiUxStyle.NeonSynthEqualizer,
                "#48D8FF", "#E6FAFF", "#FFD859", "stage_harmonic_neon_wave", "stage_ground_sacred_cathedral",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.HarmonicNeonRings,
                "Toque do Diapasão de Cristal", "Anel de Sintonia Ciano", "Elevação de Fé Arcana", "Amplificação Mágica", "Zumbido Cristalino");
            AddCustom6("emi_alpha_sleep", "Onda Alfa — Hibernação", "Alpha Sleep Wave", "Emissário", SkillUiUxStyle.NeonSynthEqualizer,
                "#6488FF", "#B066FF", "#D8E4FF", "stage_harmonic_neon_wave", "stage_psionic_mind_iris",
                SkillWeatherMode.ChronoRainFreeze, SkillGroundMode.HarmonicNeonRings,
                "Frequência Alfa 8Hz", "Espiral de Sono no Solo", "Silenciamento do Ambiente", "Onda Hipnótica em Cruz", "Indução de Hibernação (Sleep)", "Brisa Noturna Suave");
            AddCustom6("emi_provoke_fury", "Provocação Neural", "Neural Fury Provoke", "Emissário", SkillUiUxStyle.NeonSynthEqualizer,
                "#FF3B2E", "#FFBE3B", "#FFFFFF", "stage_harmonic_neon_wave", "stage_ground_magma_fissure",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.HarmonicNeonRings,
                "Pulso de Dissonância Rubro", "Anel de Fúria no Chão", "Sobrecarga Límbica", "Ativação de Berserk Alvo", "Aura Vermelha Instável", "Eco de Provocação");
            AddCustom7("emi_verdict_doom", "Sentença da Frequência", "Cosmic Bell Verdict", "Emissário · ULTIMATE", SkillUiUxStyle.NeonSynthEqualizer,
                "#FFD04B", "#240A38", "#FF4268", "stage_harmonic_neon_wave", "stage_chrono_astrolabe_ring",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "Badalada do Sino Cósmico", "Anéis Dourado-Abissais no Solo", "Eclipse Acústico Silencioso", "Propagação da Frequência Fatal", "VEREDITO FINAL (DOOM EM ÁREA)", "Onda de Choque Harmônica", "Contagem Regressiva Espectral",
                MakeTemporal(TemporalDistortionMode.MicroTimeDilate, 1.35f, 0.48f, 0.068f, 0.020f, 0.65f, 0.30f, 0.55f, 0.18f, "SENTENÇA ACÚSTICA · 0.48×", "ACOUSTIC VERDICT · 0.48×"), 10);

            // ==================== 13. INVOCADOR CÓSMICO (8) ====================
            AddCustom6("inv_valkyrie_cryo", "Invocar: Valkíria Crio", "Summon Cryo Valkyrie", "Invocador Cósmico", SkillUiUxStyle.CelestialSummonGrimoire,
                "#6CEEFF", "#FFFFFF", "#88B8FF", "stage_summon_constellation_gate", "stage_ground_cryo_bloom",
                SkillWeatherMode.GlacialFrostFlurry, SkillGroundMode.ConstellationPortal,
                "Abertura da Carta Glacial", "Portal Estelar no Solo", "Nevasca Polar Descendo", "Manifestação da Valkíria Crio", "Tempestade de Gelo + Slow", "Cristais Flutuantes");
            AddCustom6("inv_archon_volt", "Invocar: Arquiteto Voltaico", "Summon Voltaic Archon", "Invocador Cósmico", SkillUiUxStyle.CelestialSummonGrimoire,
                "#FFE04B", "#48D8FF", "#FFFFFF", "stage_summon_constellation_gate", "stage_ground_storm_circuit",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.ConstellationPortal,
                "Constelação da Tempestade", "Circuito Celeste no Solo", "Céu Fechado em Relâmpagos", "Descida do Arquiteto Voltaico", "Julgamento de Raios em Área", "Ozônio Dourado-Azul");
            AddCustom6("inv_titan_solar", "Invocar: Titã Solar", "Summon Solar Titan", "Invocador Cósmico", SkillUiUxStyle.CelestialSummonGrimoire,
                "#FF6A1A", "#FFE055", "#FFFFFF", "stage_summon_constellation_gate", "stage_solar_supernova_corona",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.MagmaFissureCracks,
                "Selo da Fornalha Estelar", "Cratera de Invocação", "Onda de Calor Intenso", "Aparição do Titã Solar", "Martelo Incandescente + Burn", "Brasas em Órbita");
            AddCustom6("inv_aegis_prism", "Invocar: Égide Prismática", "Summon Prism Aegis", "Invocador Cósmico", SkillUiUxStyle.CelestialSummonGrimoire,
                "#FFFFFF", "#64F0FF", "#FFD859", "stage_summon_constellation_gate", "stage_ground_sacred_cathedral",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.SacredCathedralRose,
                "Carta do Guardião Cristalino", "Rosácea Prismática no Solo", "Aurora Protetora Celeste", "Manifestação da Égide", "Protect + Shell + Reflect no Grupo", "Escudo Prismático Eterno");
            AddCustom6("inv_colossus_earth", "Invocar: Colosso Tectônico", "Summon Obsidian Colossus", "Invocador Cósmico", SkillUiUxStyle.CelestialSummonGrimoire,
                "#D48A38", "#4C3868", "#FFE078", "stage_summon_constellation_gate", "stage_ground_magma_fissure",
                SkillWeatherMode.SeismicDustSquall, SkillGroundMode.MagmaFissureCracks,
                "Selo de Obsidiana Antiga", "Terremoto na Arena", "Poeira e Pedras Erguidas", "Soco do Colosso Tectônico", "Fissura Sísmica + Stun", "Poeira Mineral Densa", null, 14);
            AddCustom6("inv_leviathan", "Invocar: Leviatã Abissal", "Summon Abyssal Leviathan", "Invocador Cósmico", SkillUiUxStyle.CelestialSummonGrimoire,
                "#14B8E8", "#78FFFF", "#0848A8", "stage_summon_constellation_gate", "stage_ground_cryo_bloom",
                SkillWeatherMode.TidalRainDownpour, SkillGroundMode.ConstellationPortal,
                "Constelação das Profundezas", "Abismo Aquático no Solo", "Dilúvio Torrencial na Arena", "Emergência do Leviatã", "Tsunami Abissal + Slow", "Espuma Luminescente");
            AddCustom7("inv_phoenix", "Invocar: Fênix Estelar", "Summon Stellar Phoenix", "Invocador Cósmico", SkillUiUxStyle.CelestialSummonGrimoire,
                "#FF8C24", "#FFF29C", "#FFFFFF", "stage_summon_constellation_gate", "stage_solar_supernova_corona",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.SacredCathedralRose,
                "Acendimento das Cinzas Astrais", "Selo de Renascimento no Solo", "Céu Incendiado em Ouro", "Voo Circular da Fênix Estelar", "CHAMAS DO RENASCIMENTO!", "Revive Aliados + Dano Solar", "Plumas de Fogo Dourado", null, 10);
            AddCustom7("inv_bahamut", "Invocar: Dragão de Nébulas — Bahamut", "Summon Nebula Bahamut", "Invocador Cósmico · ULTIMATE", SkillUiUxStyle.CelestialSummonGrimoire,
                "#FFD44D", "#7E38FF", "#38F4FF", "stage_summon_constellation_gate", "stage_draconic_breath_crest",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.ConstellationPortal,
                "Abertura do Portal Galáctico", "Constelação Dracônica no Solo", "Eclipse Total & Gravidade Invertida", "Asas de Bahamut Cobrindo o Céu", "MEGA FLARE DE NÉBULAS!", "Implosão Galáctica 360°", "Estrelas Nascendo nos Escombros",
                MakeTemporal(TemporalDistortionMode.SingularityCollapse, 2.85f, 0.30f, 0.112f, 0.034f, 0.90f, 0.35f, 0.32f, 0.28f, "MEGA FLARE · 2.85G · ECLIPSE", "MEGA FLARE · 2.85G · ECLIPSE"), 18);

            // ==================== 14. RONIN DE CRISTAL / SAMURAI (8 — 1 COR DE CHAMA EXCLUSIVA POR MAGIA!) ====================
            AddCustom5("ron_ashura", "Corte Ashura", "Ashura Crystal Crescent", "Ronin de Cristal", SkillUiUxStyle.KineticComboSlashCard,
                "#00C7FF", "#6BF5FF", "#F0FFFF", "stage_kinetic_slash_crescent", "stage_ground_cryo_bloom",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.KineticCraterSlash,
                "Ignição Ciano-Cristal na Lâmina", "Saque Iaijutsu de Quartzo", "Onda Flamejante Crescente 360°", "Estilhaço Ciano Luminoso", "Bainha Silenciosa");
            AddCustom5("ron_murasame", "Lâmina Murasame", "Murasame Rain Blade", "Ronin de Cristal", SkillUiUxStyle.KineticComboSlashCard,
                "#00D96B", "#61FFAD", "#EBFFF2", "stage_kinetic_slash_crescent", "stage_ground_sacred_cathedral",
                SkillWeatherMode.TidalRainDownpour, SkillGroundMode.SacredCathedralRose,
                "Ignição Esmeralda-Jade na Katana", "Orvalho de Chamas Verdes", "Anel Orbital Murasame", "Cura Suave em Área", "Brisa Esmeralda");
            AddCustom5("ron_kiyomori", "Postura Kiyomori", "Kiyomori Quartz Stance", "Ronin de Cristal", SkillUiUxStyle.KineticComboSlashCard,
                "#2447FF", "#739EFF", "#EDF2FF", "stage_ground_sacred_cathedral", "stage_kinetic_slash_crescent",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.SacredCathedralRose,
                "Ignição Safira-Imperial na Guarda", "Coroa de Fogo Azul Cobalto", "Ressonância Protect + Shell", "Barreira Safira", "Serenidade do Samurai");
            AddCustom6("ron_kiku", "Fenda Kiku-Ichimonji", "Kiku-Ichimonji Fissure", "Ronin de Cristal", SkillUiUxStyle.KineticComboSlashCard,
                "#FFA800", "#FFE657", "#FFFCE6", "stage_kinetic_slash_crescent", "stage_ground_magma_fissure",
                SkillWeatherMode.SeismicDustSquall, SkillGroundMode.KineticCraterSlash,
                "Ignição Ouro-Solar na Lâmina", "Empunhadura em Duas Mãos", "Rasgo Flamejante Dourado", "Onda de Corte Perfurante", "Explosão de Fagulhas Solares", "Poeira Dourada");
            AddCustom6("ron_cryo_iaido", "Iaido Glacial", "Glacial Iaido Draw", "Ronin de Cristal", SkillUiUxStyle.KineticComboSlashCard,
                "#8FD9FF", "#DBF7FF", "#FFFFFF", "stage_kinetic_slash_crescent", "stage_ground_cryo_bloom",
                SkillWeatherMode.GlacialFrostFlurry, SkillGroundMode.CryoFrostBloom,
                "Ignição Gelo-Prata na Katana", "Condensação Zero Absoluto", "Saque Relâmpago Glacial", "Crescente de Fogo Prateado", "Cristalização do Alvo", "Névoa Ártica");
            AddCustom6("ron_muramasa", "Sussurro de Muramasa", "Muramasa Crimson Petals", "Ronin de Cristal", SkillUiUxStyle.KineticComboSlashCard,
                "#E80829", "#FF4278", "#FFF0F5", "stage_kinetic_slash_crescent", "stage_ground_void_abyss_rift",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "Ignição Carmesim-Rubi Maldita", "Pétalas de Fogo Escarlate", "Onda Crescente Rubi-Branca", "Corte Sombrio em Área", "Sussurro Confundindo Alvos", "Brasas Carmesim");
            AddCustom6("ron_phantom_zanshin", "Zanshin Espectral", "Phantom Zanshin", "Ronin de Cristal", SkillUiUxStyle.KineticComboSlashCard,
                "#9417FF", "#D973FF", "#FCECFF", "stage_kinetic_slash_crescent", "stage_ground_void_abyss_rift",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "Ignição Violeta-Ametista na Lâmina", "Postura Espectral Zanshin", "Esteira Flamejante Dimensional", "Corte Fantasma em Eco", "Ruptura Ametista", "Silhueta Violeta");
            AddCustom7("ron_masamune", "Ascensão Masamune", "Masamune Thousand Cuts", "Ronin de Cristal · ULTIMATE", SkillUiUxStyle.KineticComboSlashCard,
                "#FF3D00", "#FF9E24", "#FFFCEB", "stage_kinetic_slash_crescent", "stage_solar_supernova_corona",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.SacredCathedralRose,
                "Ignição Fênix-Suprema na Katana", "Selo Flamejante em 360°", "Silêncio & Dilatação do Instante", "Mil Cortes de Fogo Solar", "EXPLOSÃO FÊNIX MASAMUNE!", "Bênção Haste + Regen", "Plumas Incandescentes",
                MakeTemporal(TemporalDistortionMode.MicroTimeDilate, 0.55f, 0.35f, 0.075f, 0.022f, 0.55f, 0.24f, 0.42f, 0.20f, "IAIJUTSU FÊNIX · 0.35×", "PHOENIX IAIJUTSU · 0.35×"), 8);

            // ==================== 15. ESPECTRO DE FASE (6) ====================
            AddCustom5("esp_shuriken", "Disco de Fase", "Phase Neon Shuriken", "Espectro de Fase", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#1AF0FF", "#A8C4FF", "#FFFFFF", "stage_cyber_phase_glitch", "stage_kinetic_slash_crescent",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.CyberHoloMatrix,
                "Materialização do Disco", "Giro em Alta Rotação", "Lançamento Cortante", "Impacto Neon Perfurante", "Eco Holográfico");
            AddCustom5("esp_venom_blade", "Lâmina Neurotóxica", "Neurotoxin Twin Blades", "Espectro de Fase", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#9B38FF", "#52FF48", "#24F0FF", "stage_ground_bio_spore_pool", "stage_kinetic_slash_crescent",
                SkillWeatherMode.BioSporeAcidMist, SkillGroundMode.BioAcidMandala,
                "Revestimento Neurotóxico", "Avanço Sombrio", "Corte Duplo Rápido", "Injeção Poison + Blind", "Névoa Roxa-Verde");
            AddCustom5("esp_grenade", "Granada de Fótons", "Photon Flash Grenade", "Espectro de Fase", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#FFFFFF", "#B86BFF", "#38F4FF", "stage_solar_supernova_corona", "stage_cyber_phase_glitch",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.CyberHoloMatrix,
                "Arremesso em Arco Curto", "Piscar de Armamento", "Clarão Estroboscópico", "Cegueira em Cruz", "Interferência Óptica");
            AddCustom5("esp_utsusemi", "Clone de Fase — Utsusemi", "Utsusemi Triple Clones", "Espectro de Fase", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#38A8FF", "#8CF4FF", "#FFFFFF", "stage_cyber_phase_glitch", "stage_cyber_phase_glitch",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.CyberHoloMatrix,
                "Selo Ninja Holográfico", "Desdobramento em 3 Clones", "Evasão Absoluta (3 Cargas)", "Scanlines de Fase", "Silhuetas Orbitais");
            AddCustom6("esp_shadow_step", "Salto de Sombra", "Lunar Shadow Step", "Espectro de Fase", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#6E48FF", "#1E0C3A", "#38F4FF", "stage_ground_void_abyss_rift", "stage_kinetic_slash_crescent",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "Dissolução na Sombra", "Portal Lunar Sob o Alvo", "Dobra Instantânea às Costas", "Golpe Crítico 100% Garantido", "Estilhaço Violeta-Negro", "Reemergência Furtiva",
                MakeTemporal(TemporalDistortionMode.DimensionalPhaseRift, -0.25f, 0.48f, 0.062f, 0.022f, 0.45f, 0.20f, 0.56f, 0.14f, "PASSO DE FASE · 100% CRIT", "PHASE STEP · 100% CRIT"), 0);
            AddCustom7("esp_phase_barrage", "Tempestade de Lâminas Quânticas", "Quantum Blade Barrage", "Espectro de Fase · ULTIMATE", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#DCE8FF", "#1AF0FF", "#B852FF", "stage_cyber_phase_glitch", "stage_kinetic_slash_crescent",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.CyberHoloMatrix,
                "Abertura da Gaiola Holográfica", "Matriz de Alvo no Solo", "Chuva de 16 Lâminas Quânticas", "Vórtice de Cortes Cruzados", "DETONAÇÃO DE FASE TOTAL!", "Ruptura Cromática RGB", "Silêncio de Fumaça Prateada", null, 10);

            // ==================== 16. SINTETIZADOR (6) ====================
            AddCustom5("sin_vital_pulse", "Pulso Vital Harmônico", "Harmonic Vital Pulse", "Sintetizador", SkillUiUxStyle.NeonSynthEqualizer,
                "#38F2A6", "#FFE066", "#FFFFFF", "stage_harmonic_neon_wave", "stage_ground_sacred_cathedral",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.HarmonicNeonRings,
                "Acorde Inicial Esmeralda", "Fitas Melódicas no Solo", "Ondas de Cura Global", "Regeneração Sincronizada", "Harmonia Sustentada");
            AddCustom5("sin_ether_wave", "Onda de Éter", "Sapphire Ether Wave", "Sintetizador", SkillUiUxStyle.NeonSynthEqualizer,
                "#3896FF", "#5CF0FF", "#E6FAFF", "stage_harmonic_neon_wave", "stage_ground_storm_circuit",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.HarmonicNeonRings,
                "Pulso Safira de Sintetizador", "Anéis de MP no Piso", "Fluxo Azul Restaurador", "Recarga Global de Éter", "Eco Cristalino");
            AddCustom6("sin_tempo_rhythm", "Ritmo Relativístico", "Relativistic Tempo", "Sintetizador", SkillUiUxStyle.NeonSynthEqualizer,
                "#FFD644", "#FFF6B8", "#38F4FF", "stage_harmonic_neon_wave", "stage_chrono_astrolabe_ring",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.ChronoAstrolabeDial,
                "Aceleração do Metrônomo Estelar", "Partitura Dourada no Solo", "Batida 180 BPM no Ar", "Haste Global da Party", "Vento em Compasso Rápido", "Ritmo Contínuo",
                MakeTemporal(TemporalDistortionMode.HasteOverclock, 0.80f, 1.55f, 0.048f, 0.015f, 0.72f, 0.05f, 1.0f, 0f, "RITMO 1.55× · HASTE GLOBAL", "TEMPO 1.55× · GLOBAL HASTE"), 0);
            AddCustom5("sin_resonance_atk", "Ressonância de Poder", "Solar Power Chord", "Sintetizador", SkillUiUxStyle.NeonSynthEqualizer,
                "#FF4242", "#FFD04B", "#FFFFFF", "stage_harmonic_neon_wave", "stage_solar_supernova_corona",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.HarmonicNeonRings,
                "Acorde Rubro-Solar", "Onda de Amplificação", "Pulso +25% ATK e MAG", "Estouro de Energia", "Vibração Bélica");
            AddCustom5("sin_barrier_chord", "Acorde de Escudo", "Triple Barrier Chord", "Sintetizador", SkillUiUxStyle.NeonSynthEqualizer,
                "#FFE066", "#96E8FF", "#FFFFFF", "stage_harmonic_neon_wave", "stage_ground_sacred_cathedral",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.SacredCathedralRose,
                "Tríade Harmônica Protetora", "3 Anéis Melódicos no Chão", "Cúpula Protect + Shell", "Ressonância Defensiva", "Acorde Sustentado");
            AddCustom7("sin_cosmic_symphony", "Sinfonia Cósmica", "Cosmic Sky Symphony", "Sintetizador · ULTIMATE", SkillUiUxStyle.NeonSynthEqualizer,
                "#FFF4B8", "#48E8FF", "#FF52C8", "stage_harmonic_neon_wave", "stage_weather_celestial_rays",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.HarmonicNeonRings,
                "Abertura da Orquestra Estelar", "Anfiteatro de Luz no Solo", "Auroras Musicais Pintando o Céu", "Crescendo de 32 Frequências", "SINFONIA CÓSMICA TOTAL!", "Cura + Haste + Faith + 300 TP", "Aplauso de Estrelas Cadentes", null, 10);

            // ==================== 17. TECELÃ DE NÉON (6) ====================
            AddCustom5("tec_siphon_dance", "Dança do Sifão", "Magenta Siphon Dance", "Tecelã de Néon", SkillUiUxStyle.NeonSynthEqualizer,
                "#FF3AB8", "#24F0FF", "#FFE066", "stage_harmonic_neon_wave", "stage_harmonic_neon_wave",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.HarmonicNeonRings,
                "Primeiro Giro dos Véus Neon", "Trilha Magenta no Chão", "Dreno Global de Vitalidade", "Retorno em Fitas Ciano", "Pose Final Luminosa");
            AddCustom6("tec_slow_waltz", "Valsa da Distorção", "Distortion Slow Waltz", "Tecelã de Néon", SkillUiUxStyle.NeonSynthEqualizer,
                "#6442FF", "#A87BFF", "#FF42C8", "stage_harmonic_neon_wave", "stage_chrono_astrolabe_ring",
                SkillWeatherMode.ChronoRainFreeze, SkillGroundMode.ChronoAstrolabeDial,
                "Passo Lento de Valsa", "Fibras Índigo no Solo", "Desaceleração da Chuva & Ar", "Onda de Slow Global", "Gravidade Viscosa", "Eco de Valsa",
                MakeTemporal(TemporalDistortionMode.MicroTimeDilate, 1.45f, 0.42f, 0.068f, 0.022f, 0.72f, 0.28f, 0.62f, 0.16f, "VALSA TEMPORAL · 0.42×", "TIME WALTZ · 0.42×"), 0);
            AddCustom5("tec_weaken_step", "Passo do Enfraquecimento", "Neon Weaken Step", "Tecelã de Néon", SkillUiUxStyle.NeonSynthEqualizer,
                "#FF52A8", "#FFE055", "#9C48FF", "stage_harmonic_neon_wave", "stage_cyber_phase_glitch",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.HarmonicNeonRings,
                "Cadência Cortante", "Ruptura de Guarda no Solo", "Onda -ATK / -DEF Global", "Estilhaços Neon", "Eco Desestabilizador");
            AddCustom5("tec_chaos_ribbon", "Fitas da Interferência", "Prismatic Chaos Ribbons", "Tecelã de Néon", SkillUiUxStyle.NeonSynthEqualizer,
                "#FF42D8", "#38F0FF", "#FFE055", "stage_harmonic_neon_wave", "stage_psionic_mind_iris",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.HarmonicNeonRings,
                "Lançamento das Fitas Prismáticas", "Enredamento no Chão", "Pulso Caótico de Status", "Confusão Colorida", "Fitas Dissolvendo");
            AddCustom6("tec_cycle_reset", "Reset de Ciclo", "Cycle Reset Vortex", "Tecelã de Néon", SkillUiUxStyle.ChronoAstrolabeDial,
                "#1AF0FF", "#FF36B4", "#FFD859", "stage_chrono_astrolabe_ring", "stage_harmonic_neon_wave",
                SkillWeatherMode.ChronoRainReverseUpward, SkillGroundMode.ChronoAstrolabeDial,
                "Giro Anti-Horário dos Leques", "Vórtice Neon de Reset", "Reversão de Buffs & Tempo", "Zerar CT + Dispel Global", "Estouro Cromático", "Novo Ciclo Iniciado",
                MakeTemporal(TemporalDistortionMode.TimeRewindReverse, -0.55f, -0.75f, 0.085f, 0.028f, 0.85f, 0.32f, 0.52f, 0.18f, "RESET DE CICLO · -0.75×", "CYCLE RESET · -0.75×"), 8);
            AddCustom7("tec_entropy_dance", "Dança da Entropia", "Entropy Star Spiral", "Tecelã de Néon · ULTIMATE", SkillUiUxStyle.NeonSynthEqualizer,
                "#FF2896", "#7038FF", "#24F4FF", "stage_harmonic_neon_wave", "stage_gravity_lensing_vortex",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "Abertura dos Leques Estelares", "Espiral de Entropia no Solo", "Céu em Eclipse Magenta", "Dança Acelerada em 360°", "COLAPSO ENTRÓPICO (DOOM)!", "Onda de Desintegração Neon", "Fagulhas Estelares no Vácuo",
                MakeTemporal(TemporalDistortionMode.SingularityCollapse, 2.25f, 0.36f, 0.090f, 0.030f, 0.78f, 0.34f, 0.44f, 0.22f, "DANÇA DA ENTROPIA · 2.25G", "ENTROPY DANCE · 2.25G"), 12);

            // ==================== 18. HOLOGRÁFICO (6) ====================
            AddCustom5("hol_mimic", "Espelhamento Quântico", "Quantum Mimic", "Holográfico", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#24F4FF", "#C26BFF", "#FFFFFF", "stage_cyber_phase_glitch", "stage_cyber_phase_glitch",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.CyberHoloMatrix,
                "Captura de Assinatura Aliada", "Matriz de Replicação no Solo", "Projeção Prismática", "Execução Espelhada Perfeita", "Eco Scanline");
            AddCustom5("hol_decoy", "Isca Holográfica", "Holo Cyan Decoy", "Holográfico", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#1AF0FF", "#A6F8FF", "#FFFFFF", "stage_cyber_phase_glitch", "stage_orbital_reticle_hud",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.CyberHoloMatrix,
                "Emissão de Feixe de Projeção", "Base do Holograma no Solo", "Silhueta Isca Materializada", "Atração de Foco Inimigo", "Estabilidade Holográfica");
            AddCustom5("hol_prism_beam", "Feixe Refratado", "Refracted Prism Beam", "Holográfico", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#52F2FF", "#FF64D8", "#FFE266", "stage_cyber_phase_glitch", "stage_weather_celestial_rays",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.CyberHoloMatrix,
                "Abertura do Prisma Central", "Decomposição Arco-Íris", "Ricochete em 3 Alvos", "Queima Espectral", "Refração Residual");
            AddCustom5("hol_phase_swap", "Troca de Posição", "Dual Phase Swap", "Holográfico", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#24E8FF", "#B86BFF", "#FFFFFF", "stage_cyber_phase_glitch", "stage_gravity_lensing_vortex",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.CyberHoloMatrix,
                "Link Quântico entre Dois Pontos", "Scanlines Duplas no Chão", "Permuta Instantânea de Espaço", "Onda de Deslocamento", "Reconstrução Limpa");
            AddCustom6("hol_mirror_shield", "Camada Especular", "Specular Mirror Shield", "Holográfico", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#D8F8FF", "#70D8FF", "#FFE47A", "stage_cyber_phase_glitch", "stage_ground_sacred_cathedral",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.CyberHoloMatrix,
                "Facetamento Holográfico", "Polígono Especular no Chão", "Refração de Luz Ambiente", "Domo Reflect para a Party", "Brilho Diamante", "Escudo Ativo");
            AddCustom7("hol_singularity_clone", "Sobreposição Quântica", "Tri-Singularity Clones", "Holográfico · ULTIMATE", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#1AF0FF", "#FFE066", "#B852FF", "stage_cyber_phase_glitch", "stage_gravity_lensing_vortex",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.CyberHoloMatrix,
                "Quebra de Simetria Quântica", "3 Bases Holográficas no Solo", "Distorção de Lente Tripla", "Materialização de 2 Clones Reais", "SALVA TRIPLA SINCRONIZADA!", "Sobrecarga Haste + Reflexo", "Ressonância Tri-Fásica",
                MakeTemporal(TemporalDistortionMode.DimensionalPhaseRift, -0.50f, 0.50f, 0.082f, 0.032f, 0.75f, 0.22f, 0.55f, 0.18f, "SOBREPOSIÇÃO TRIPLA · -0.5G", "TRIPLE SUPERPOSITION · -0.5G"), 10);

            // ==================== 19. CAVALEIRO DO VAZIO (6) ====================
            AddCustom5("cav_sang", "Lâmina Sanguínea", "Sanguine Void Blade", "Cavaleiro do Vazio", SkillUiUxStyle.VoidSingularityHorizon,
                "#E61842", "#280624", "#FF6888", "stage_ground_void_abyss_rift", "stage_kinetic_slash_crescent",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "Infusão Rubi na Espada", "Pilares Sanguíneos no Chão", "Corte Abissal Voraz", "Dreno de 100% HP", "Névoa Escarlate");
            AddCustom5("cav_abis", "Corte Abissal", "Abyssal Mana Slash", "Cavaleiro do Vazio", SkillUiUxStyle.VoidSingularityHorizon,
                "#8A2BFF", "#38D8FF", "#1E0632", "stage_ground_void_abyss_rift", "stage_kinetic_slash_crescent",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "Abertura de Lâmina Violeta", "Fissura de Dreno no Piso", "Corte Arrancando Éter Azul", "Absorção de MP", "Faíscas Abissais");
            AddCustom5("cav_armor_pact", "Pacto de Obsidiana", "Obsidian Crimson Pact", "Cavaleiro do Vazio", SkillUiUxStyle.VoidSingularityHorizon,
                "#D9183B", "#24082E", "#FF7898", "stage_ground_void_abyss_rift", "stage_gravity_lensing_vortex",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "Sacrifício de 15% HP", "Selo de Obsidiana Sob os Pés", "Armadura Envolta em Fogo Rubro", "Poder +40% ATK & Protect", "Aura do Pacto");
            AddCustom6("cav_rupt", "Ruptura do Vazio", "Void Rupture Cross", "Cavaleiro do Vazio", SkillUiUxStyle.VoidSingularityHorizon,
                "#D9183B", "#8A2BFF", "#FFFFFF", "stage_ground_void_abyss_rift", "stage_gravity_lensing_vortex",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "Cravada Sombria no Ar", "Cruz de Sombras no Solo", "Parada do Tempo no Alvo", "Relâmpagos Carmesim", "Congelamento em Stop", "Fenda Vibrando",
                MakeTemporal(TemporalDistortionMode.ChronoFreezeStasis, 1.85f, 0.25f, 0.082f, 0.026f, 0.65f, 0.36f, 0.45f, 0.18f, "RUPTURA ABISSAL · STOP", "ABYSSAL RUPTURE · STOP"), 8);
            AddCustom6("cav_onda", "Onda de Matéria Escura", "Dark Matter Wave", "Cavaleiro do Vazio", SkillUiUxStyle.VoidSingularityHorizon,
                "#7A1AFF", "#E61842", "#140420", "stage_ground_void_abyss_rift", "stage_ground_magma_fissure",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "Tributo Vital (-20% HP)", "Fenda Negra Rasgando o Solo", "Chamas Abissais em Linha", "Avanço de Matéria Escura", "Explosão Linear Devastadora", "Solo Calcinado em Violeta", null, 12);
            AddCustom7("cav_colap", "Colapso Gravitacional", "Gravitational Void Collapse", "Cavaleiro do Vazio · ULTIMATE", SkillUiUxStyle.VoidSingularityHorizon,
                "#D9183B", "#6A1AFF", "#140420", "stage_gravity_lensing_vortex", "stage_ground_void_abyss_rift",
                SkillWeatherMode.GravityPressureSquall, SkillGroundMode.GravitySingularityWell,
                "Sacrifício Supremo (-30% HP)", "Esfera de Matéria Escura no Núcleo", "Eclipse Total & 6 Arcos Rubros", "Levitação de Todo o Solo (-0.9G)", "COLAPSO GRAVITACIONAL 3.5G!", "Explosão 360° + Doom", "Horizonte de Eventos Dissipando",
                MakeTemporal(TemporalDistortionMode.SingularityCollapse, 3.50f, 0.24f, 0.118f, 0.036f, 0.92f, 0.46f, 0.30f, 0.28f, "COLAPSO DO VAZIO · 3.5G", "VOID COLLAPSE · 3.5G"), 18);

            // ==================== 20. NÚCLEO PRIMORDIAL (6) ====================
            AddCustom5("nuc_omni_strike", "Golpe da Origem", "Origin Pearl Strike", "Núcleo Primordial", SkillUiUxStyle.PrimordialGenesisCrown,
                "#FFFFFF", "#64F2FF", "#FFE47A", "stage_anu_butterfly_seal", "stage_kinetic_slash_crescent",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.AnuButterflySeal,
                "Pulso Perolado da Origem", "Trilha Aurora no Piso", "Golpe Híbrido Perfeito", "Estilhaço Prismático", "Brilho Branco-Ouro");
            AddCustom5("nuc_stellar_pulse", "Pulso Primordial", "Primordial Stellar Pulse", "Núcleo Primordial", SkillUiUxStyle.PrimordialGenesisCrown,
                "#FFF8DC", "#FFD84D", "#48F0FF", "stage_solar_supernova_corona", "stage_ground_sacred_cathedral",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.SacredCathedralRose,
                "Convergência Branco-Ouro", "Cruz Estelar no Solo", "Onda que Fere e Cura", "Raios Solares em Área", "Eco de Harmonia");
            AddCustom6("nuc_zero_armor", "Manto do Ponto Zero", "Zero-Point Aurora Mantle", "Núcleo Primordial", SkillUiUxStyle.PrimordialGenesisCrown,
                "#E8FAFF", "#B88CFF", "#FFD859", "stage_anu_butterfly_seal", "stage_gravity_lensing_vortex",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.AntiGravityLevitatingDebris,
                "Campo do Ponto Zero", "Selo da Origem Sob os Pés", "Partículas Suspensas em Zero-G", "Manto Imune + Protect + Shell", "Refração Estelar", "Soberania Absoluta",
                MakeTemporal(TemporalDistortionMode.GravityLiftZeroG, -0.45f, 0.70f, 0.068f, 0.020f, 0.72f, 0.12f, 0.80f, 0.14f, "MANTO ZERO-G · IMUNIDADE", "ZERO-G MANTLE · IMMUNITY"), 8);
            AddCustom6("nuc_equinox", "Equinócio Perfeito", "Perfect Equinox", "Núcleo Primordial", SkillUiUxStyle.PrimordialGenesisCrown,
                "#FFE066", "#7A2BFF", "#FFFFFF", "stage_solar_supernova_corona", "stage_ground_void_abyss_rift",
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.SacredCathedralRose,
                "Balança Cósmica Luz & Sombra", "Selo Yin-Yang no Piso", "Equilíbrio de Grupo", "Impacto Duplo Solar-Abissal", "Onda de Equinócio", "Paz Cósmica");
            AddCustom6("nuc_star_forge", "Forja Estelar", "Seven Crystal Forge", "Núcleo Primordial", SkillUiUxStyle.PrimordialGenesisCrown,
                "#48F2FF", "#FFE266", "#FFFFFF", "stage_summon_constellation_gate", "stage_anu_butterfly_seal",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.ConstellationPortal,
                "Ignição da Coroa de 7 Cristais", "Altar da Forja no Solo", "Céu Estrelado Reluzente", "Buff +35% Todos os Status + Haste", "Amplificação +25% Skillchain", "Coroa Orbital Ativa");
            AddCustom7("nuc_big_bang", "Plenitude Cósmica — Genesis", "Cosmic Genesis Big Bang", "Núcleo Primordial · ULTIMATE", SkillUiUxStyle.PrimordialGenesisCrown,
                "#FFFFFF", "#FFD44D", "#48F4FF", "stage_summon_constellation_gate", "stage_solar_supernova_corona",
                SkillWeatherMode.ChronoRainReverseUpward, SkillGroundMode.GravitySingularityWell,
                "Singularidade da Criação", "Convergência dos 7 Cristais", "Colapso de Todo o Clima & Luz", "Silêncio Absoluto Pré-Big Bang", "PLENITUDE CÓSMICA: BIG BANG!", "Onda Genesis (-50% DEF + Stun)", "Nascimento de Uma Nova Aurora",
                MakeTemporal(TemporalDistortionMode.SingularityCollapse, -1.15f, 0.18f, 0.125f, 0.038f, 1.10f, 0.45f, 0.24f, 0.34f, "GÊNESE BIG BANG · -1.15G → +3.6G", "GENESIS BIG BANG · -1.15G → +3.6G"), 18);
        }

        static partial void RegisterAllLegendaryHeroesAndAliases()
        {
            // ==================== L1. PALADINA SOLAR — ANGELICA SOLIS (5) ====================
            AddCustom6("leg_pal_stasis", "Julgamento de Estase", "Solar Stasis Judgement", "Lendária · Angelica Solis", SkillUiUxStyle.SolarCathedralHalo,
                "#FFE466", "#64F0FF", "#FFFFFF", "stage_ground_cryo_bloom", "stage_ground_sacred_cathedral",
                SkillWeatherMode.ChronoRainFreeze, SkillGroundMode.CryoFrostBloom,
                "Ergue da Lâmina Solar", "5 Pilares de Gelo Solar em Cruz", "Congelamento da Atmosfera", "Selo de Estase Absoluta (Stop)", "Cristais Dourados Reluzentes", "Silêncio Sagrado",
                MakeTemporal(TemporalDistortionMode.ChronoFreezeStasis, 0.10f, 0.20f, 0.086f, 0.026f, 0.90f, 0.44f, 0.38f, 0.22f, "ESTASE SOLAR · 0.20× TEMPO", "SOLAR STASIS · 0.20× TIME"), 10);
            AddCustom5("leg_pal_split", "Fenda Sísmica", "Seismic Gold Fissure", "Lendária · Angelica Solis", SkillUiUxStyle.SolarCathedralHalo,
                "#48C8FF", "#FFD84D", "#FFFFFF", "stage_ground_magma_fissure", "stage_ground_sacred_cathedral",
                SkillWeatherMode.SeismicDustSquall, SkillGroundMode.MagmaFissureCracks,
                "Cravada da Espada Sagrada", "Rachadura Azul-Ouro sob o Alvo", "Erupção Sísmica de Julgamento", "Selo de Condenação (Doom)", "Brasas Celestes");
            AddCustom5("leg_pal_crush", "Corte Aniquilador", "Annihilator Solar Cross", "Lendária · Angelica Solis", SkillUiUxStyle.SolarCathedralHalo,
                "#FFD84D", "#FF8C24", "#FFFFFF", "stage_kinetic_slash_crescent", "stage_solar_supernova_corona",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.KineticCraterSlash,
                "Anel Solar Incandescente", "Duplo Traço em 'X'", "Aniquilação de Guarda", "Onda Dourada", "Brilho de Vitória");
            AddCustom6("leg_pal_light", "Estocada do Relâmpago", "Heavenly Lightning Blade", "Lendária · Angelica Solis", SkillUiUxStyle.SolarCathedralHalo,
                "#FFF088", "#42E8FF", "#FFFFFF", "stage_ground_storm_circuit", "stage_ground_sacred_cathedral",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.StormConduitGrid,
                "Sinal aos Céus", "Cruz Eletrizada no Solo", "Tempestade Dourada Acima", "Espada Colossal de Relâmpago", "Silenciamento Divino (Silence)", "Estática Dourada");
            AddCustom7("leg_pal_nova", "Supernova Sagrada", "Holy Supernova Line", "Lendária · Angelica Solis · ULT", SkillUiUxStyle.SolarCathedralHalo,
                "#FFF8CC", "#FFD048", "#FF7A28", "stage_ground_sacred_cathedral", "stage_solar_supernova_corona",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.SacredCathedralRose,
                "Despertar da Catedral Solar", "Trilha Sagrada de 5 Casas", "Abertura Total do Zênite", "5 Explosões Solares em Cascata", "SUPERNOVA SAGRADA!", "Cura Aliada + Confusão Inimiga", "Aurora Divina Triunfal", null, 12);

            // ==================== L2. GRÃO-ARQUITETO DA LÂMINA — VALERIUS KORR (6) ====================
            AddCustom5("leg_orl_solar_cleave", "Corte Solar Supremo", "Archon Solar Cleave", "Lendário · Valerius Korr", SkillUiUxStyle.KineticComboSlashCard,
                "#E6F2FF", "#FFD84D", "#48E8FF", "stage_kinetic_slash_crescent", "stage_ground_storm_circuit",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.StormConduitGrid,
                "Saque do Grão-Arquiteto", "Cruz de Raios Prateados", "Corte Solar Relâmpago", "Impacto Trovejante", "Guarda Impecável");
            AddCustom5("leg_orl_void_siphon", "Dreno do Arquiteto", "Architect Void Siphon", "Lendário · Valerius Korr", SkillUiUxStyle.VoidSingularityHorizon,
                "#8A38FF", "#D92448", "#E6F2FF", "stage_ground_void_abyss_rift", "stage_kinetic_slash_crescent",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "Reverso de Lâmina Sombria", "Fenda de Sifão no Piso", "Corte Abissal Duplo", "Dreno 100% HP & MP", "Vitalidade Restaurada");
            AddCustom6("leg_orl_phantom_iaido", "Iaido Fantasma", "Phantom Iaido", "Lendário · Valerius Korr", SkillUiUxStyle.KineticComboSlashCard,
                "#48E8FF", "#FFD84D", "#E6F2FF", "stage_kinetic_slash_crescent", "stage_ground_storm_circuit",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.StormConduitGrid,
                "Postura de Saque Relâmpago", "Três Pós-Imagens em Linha", "Avanço em Velocidade Extrema", "Corte Sincronizado de Aço & Raio", "Perfuração Físico-Elétrica", "Eco Trovejante");
            AddCustom6("leg_orl_armor_shatter", "Ruptura de Arquitetura", "Architecture Rupture", "Lendário · Valerius Korr", SkillUiUxStyle.KineticComboSlashCard,
                "#DCE8FF", "#FF9E38", "#FFD84D", "stage_kinetic_slash_crescent", "stage_ground_magma_fissure",
                SkillWeatherMode.SeismicDustSquall, SkillGroundMode.KineticCraterSlash,
                "Leitura Estrutural do Alvo", "Linha de Ruptura no Solo", "Corte Prateado Perfurante", "Demolição (-40% DEF/MDEF)", "Desabilitação (Disable)", "Estilhaços de Blindagem");
            AddCustom6("leg_orl_rift_dominion", "Domínio da Fenda", "Rift Dominion", "Lendário · Valerius Korr", SkillUiUxStyle.VoidSingularityHorizon,
                "#8A38FF", "#FFD84D", "#48E8FF", "stage_ground_void_abyss_rift", "stage_summon_constellation_gate",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "Selo do Portal Dimensional", "Fenda Cósmica em Cone Frontal", "Ruptura do Tecido Espacial", "Corte que Atravessa Escudos", "Silenciamento Dimensional (Silence)", "Estilhaços de Espelho Estelar");
            AddCustom7("leg_orl_trinity_blade", "Trindade da Lâmina", "Trinity Storm Arena", "Lendário · Valerius Korr · ULT", SkillUiUxStyle.KineticComboSlashCard,
                "#FFFFFF", "#FFD04B", "#48E8FF", "stage_kinetic_slash_crescent", "stage_solar_supernova_corona",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.StormConduitGrid,
                "Convergência das 3 Escolas", "Arena Gravada em Prata e Ouro", "Tempestade de Raios & Chamas", "1º & 2º Cortes Relâmpago-Abismo", "3º GOLPE: TRINDADE SUPREMA!", "Onda de Choque + Atordoar", "Silêncio do Grão-Arquiteto", null, 14);

            // ==================== L3. ENGENHEIRO BALÍSTICO — DANTE FERROS (4) ====================
            AddCustom5("leg_mus_leg", "Disparo nos Propulsores", "Thruster Clamp Shot", "Lendário · Dante Ferros", SkillUiUxStyle.OrbitalBallisticHud,
                "#FF3E48", "#38E8FF", "#FFE066", "stage_orbital_reticle_hud", "stage_cyber_phase_glitch",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.OrbitalTargetLock,
                "Mira Laser Vermelha", "Grampo Gravitacional nos Pés", "Tiro de Contenção", "Imobilização Instantânea", "Recuo Mecânico");
            AddCustom5("leg_mus_arm", "Disparo nos Atuadores", "Actuator Shock Snipe", "Lendário · Dante Ferros", SkillUiUxStyle.OrbitalBallisticHud,
                "#FF8C28", "#FFE066", "#38E8FF", "stage_orbital_reticle_hud", "stage_ground_storm_circuit",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.OrbitalTargetLock,
                "Calibração Balística", "Estalo Elétrico no Alvo", "Disparo Desarmador", "Aplicação de Disable", "Fumaça do Cano");
            AddCustom6("leg_mus_seal", "Selo Purificador", "Purifier Silver Shot", "Lendário · Dante Ferros", SkillUiUxStyle.OrbitalBallisticHud,
                "#FFFFFF", "#FFE888", "#88F0FF", "stage_orbital_reticle_hud", "stage_ground_sacred_cathedral",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.SacredCathedralRose,
                "Munição de Prata Solar", "Selo Rúnico sob o Alvo", "Disparo Luminoso", "Petrificação Sagrada", "Onda Purificadora", "Brilho Prateado");
            AddCustom7("leg_mus_head", "Calibração Balística — Headshot", "Supersonic Headshot", "Lendário · Dante Ferros · ULT", SkillUiUxStyle.OrbitalBallisticHud,
                "#FF2E38", "#FFE066", "#FFFFFF", "stage_orbital_reticle_hud", "stage_solar_supernova_corona",
                SkillWeatherMode.ChronoRainFreeze, SkillGroundMode.OrbitalTargetLock,
                "Ativação da Óptica de Precisão", "Retículo Triplo no Crânio", "Dilatação Balística do Tempo", "Cálculo de Vento & Gravidade", "DISPARO SUPERSÔNICO 2×!", "Perfuração (-50% DEF + Stun)", "Cone Mach Dissolvendo",
                MakeTemporal(TemporalDistortionMode.MicroTimeDilate, 0.85f, 0.35f, 0.068f, 0.022f, 0.55f, 0.24f, 0.42f, 0.20f, "CALIBRAÇÃO LETAL · 0.35×", "LETHAL LOCK · 0.35×"), 8);

            // ==================== L4. INQUISIDOR PSIÔNICO — LUCIEN VEY (4) ====================
            AddCustom5("leg_beo_blind_blade", "Lâmina do Eclipse", "Eclipse Indigo Scythe", "Lendário · Lucien Vey", SkillUiUxStyle.PsionicMindEye,
                "#7B38FF", "#240A4E", "#B898FF", "stage_psionic_mind_iris", "stage_kinetic_slash_crescent",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.PsionicSynapseWeb,
                "Névoa Índigo na Lâmina", "Olho Astral no Solo", "Corte de Foice Espectral", "Cegueira + Silêncio", "Eco Sombrio");
            AddCustom5("leg_beo_dispel", "Purificação Total", "Silver Dispel Shatter", "Lendário · Lucien Vey", SkillUiUxStyle.PsionicMindEye,
                "#E8F4FF", "#64F0FF", "#B86BFF", "stage_kinetic_slash_crescent", "stage_ground_sacred_cathedral",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.PsionicSynapseWeb,
                "Selo Inquisidor Prateado", "Estocada Quebra-Escudos", "Estilhaçamento de Buffs", "Dano Bônus Purificador", "Cristais Prateados");
            AddCustom6("leg_beo_shock", "Impacto de Choque", "Crimson Vengeance Beam", "Lendário · Lucien Vey", SkillUiUxStyle.PsionicMindEye,
                "#E81C48", "#FF7898", "#7B38FF", "stage_psionic_mind_iris", "stage_ground_void_abyss_rift",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "Canalização das Feridas", "Circuito Carmesim no Chão", "Pulso Cinético Escarlate", "Feixe de Dano Verdadeiro", "Onda de Vingança", "Brasas Rubras");
            AddCustom7("leg_beo_petrify_blade", "Sentença de Quartzo", "Quartz Spiral Sentence", "Lendário · Lucien Vey · ULT", SkillUiUxStyle.PsionicMindEye,
                "#2EE59D", "#6442FF", "#E8FAFF", "stage_ground_cryo_bloom", "stage_psionic_mind_iris",
                SkillWeatherMode.GlacialFrostFlurry, SkillGroundMode.CryoFrostBloom,
                "Veredito do Inquisidor", "Espiral de Quartzo no Solo", "Congelamento Psiônico do Ar", "Lâmina Mineral Ascendente", "SENTENÇA DE PETRIFICAÇÃO!", "Estilhaços Cristalinos 360°", "Estátua Eterna", null, 12);

            // ==================== L5. HÍBRIDA DRACÔNICA — NYRA ASTRIA (4) ====================
            AddCustom5("leg_rei_cryo_breath", "Sopro Glacial Dracônico", "Draconic Cryo Breath", "Lendária · Nyra Astria", SkillUiUxStyle.DraconicScaleCrest,
                "#6CEEFF", "#E8FCFF", "#4898FF", "stage_draconic_breath_crest", "stage_ground_cryo_bloom",
                SkillWeatherMode.GlacialFrostFlurry, SkillGroundMode.DraconicElementalRing,
                "Abertura das Asas Glaciais", "Leque Congelado no Solo", "Sopro Dracônico Crio", "Geada + Desaceleração", "Cristais de Gelo no Ar");
            AddCustom5("leg_rei_solar_breath", "Sopro Solar Dracônico", "Draconic Solar Breath", "Lendária · Nyra Astria", SkillUiUxStyle.DraconicScaleCrest,
                "#38F2A6", "#FFD84D", "#FF7A28", "stage_draconic_breath_crest", "stage_ground_magma_fissure",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.DraconicElementalRing,
                "Fornalha Esmeralda-Ouro", "Leque Incandescente no Piso", "Sopro Solar Dracônico", "Combustão & Queimadura", "Brasas Dracônicas");
            AddCustom6("leg_rei_volt_breath", "Sopro Voltaico Dracônico", "Draconic Volt Breath", "Lendária · Nyra Astria", SkillUiUxStyle.DraconicScaleCrest,
                "#24F0E0", "#FFE866", "#FFFFFF", "stage_draconic_breath_crest", "stage_ground_storm_circuit",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.StormConduitGrid,
                "Rugido das Tempestades", "Grade Elétrica Dracônica", "Nuvens Trovejantes Súbitas", "Descarga Voltaica Suprema", "Atordoamento Elétrico", "Arcos Turquesa");
            AddCustom7("leg_rei_holy", "Julgamento Estelar", "Falling Stars Judgement", "Lendária · Nyra Astria · ULT", SkillUiUxStyle.DraconicScaleCrest,
                "#FFF4B8", "#FFD84D", "#48F0FF", "stage_draconic_breath_crest", "stage_summon_constellation_gate",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.ConstellationPortal,
                "Ascensão das Asas Celestes", "Carta Estelar no Solo", "Céu Aberto em Chuva de Estrelas", "Queda de 12 Estrelas Cadentes", "JULGAMENTO DRACÔNICO!", "Explosões Douradas em Cascata", "Constelação da Híbrida", null, 12);

            // ==================== L6. QUEBRADORA DE SISTEMAS — RHEA VOSS (4) ====================
            AddCustom5("leg_mel_break_helm", "Demolir Visor", "Visor Shatter", "Lendária · Rhea Voss", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#FF2E5B", "#FFE066", "#FFFFFF", "stage_cyber_phase_glitch", "stage_kinetic_slash_crescent",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.CyberHoloMatrix,
                "Varredura de Óptica Alvo", "Onda Ressonante Carmesim", "Estilhaçamento do Visor", "Queda de Crit/Hit + Blind", "Faíscas de Vidro");
            AddCustom5("leg_mel_break_armor", "Demolir Carapaça", "Carapace Crack", "Lendária · Rhea Voss", SkillUiUxStyle.TectonicSeismograph,
                "#FF5E24", "#FFD04B", "#FFFFFF", "stage_ground_magma_fissure", "stage_kinetic_slash_crescent",
                SkillWeatherMode.SeismicDustSquall, SkillGroundMode.MagmaFissureCracks,
                "Frequência Vulcânica", "Fissuras na Carapaça", "Impacto Desmontador", "Pulverização (-45% Armadura)", "Placas em Brasas");
            AddCustom6("leg_mel_break_weapon", "Demolir Armamento", "Ruby Weapon Disarm", "Lendária · Rhea Voss", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#E61C48", "#FF9E42", "#FFFFFF", "stage_kinetic_slash_crescent", "stage_cyber_phase_glitch",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.CyberHoloMatrix,
                "Trava no Núcleo da Arma", "Pulso Rubi Ressonante", "Colapso de Energia da Arma", "Desarme (-40% ATK + Disable)", "Sobrecarga Térmica", "Faíscas Rubras");
            AddCustom7("leg_mel_system_crash", "Colapso de Sistema", "System Crash Nova 360", "Lendária · Rhea Voss · ULT", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#FF2848", "#FFD84D", "#FF7824", "stage_cyber_phase_glitch", "stage_solar_supernova_corona",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.MagmaFissureCracks,
                "Injeção de Vírus Ressonante", "Grade 360° em Alerta Crítico", "Escurecimento com Glitch Rubro", "Estilhaçamento de Todos os Escudos", "COLAPSO DE SISTEMA 360°!", "Wall Slam + Stun Global", "Escombros Fumegantes", null, 14);

            // ==================== L7. MERCENÁRIO DIMENSIONAL — KIERAN ASHVALE (4) ====================
            AddCustom5("leg_cld_braver", "Corte Valente", "Braver Leap Cleave", "Lendário · Kieran Ashvale", SkillUiUxStyle.KineticComboSlashCard,
                "#1AF0FF", "#38FFB8", "#FFFFFF", "stage_kinetic_slash_crescent", "stage_ground_magma_fissure",
                SkillWeatherMode.SeismicDustSquall, SkillGroundMode.KineticCraterSlash,
                "Salto Vertical com Espada Larga", "Sombra de Impacto no Solo", "Descida Brutal Turquesa", "Fenda Vertical no Chão", "Poeira & Matéria Brilhante");
            AddCustom6("leg_cld_cross", "Corte Cruzado", "Cross-Slash Ideogram", "Lendário · Kieran Ashvale", SkillUiUxStyle.KineticComboSlashCard,
                "#1AF0FF", "#FFE066", "#FFFFFF", "stage_kinetic_slash_crescent", "stage_chrono_astrolabe_ring",
                SkillWeatherMode.ChronoRainFreeze, SkillGroundMode.KineticCraterSlash,
                "1º Traço Diagonal Turquesa", "2º Traço Invertido", "3º Corte: Ideograma Luminoso", "Explosão de Matéria", "Paralisia Total (Stop)", "Glifo Incandescente");
            AddCustom6("leg_cld_meteorain", "Chuva de Cometas", "Matter Meteorain", "Lendário · Kieran Ashvale", SkillUiUxStyle.PlasmaReactorOverload,
                "#24F0FF", "#9A4CFF", "#FFE066", "stage_summon_constellation_gate", "stage_ground_magma_fissure",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.MagmaFissureCracks,
                "Ergue da Lâmina de Matéria", "6 Zonas de Impacto no Solo", "Fenda Turquesa no Céu", "Queda de 6 Cometas de Matéria", "Explosões em Cadeia", "Crateras Fluorescentes", null, 14);
            AddCustom7("leg_cld_omnislash", "Onicorte — Omnislash", "Dimensional Omnislash", "Lendário · Kieran Ashvale · ULT", SkillUiUxStyle.KineticComboSlashCard,
                "#24FFF0", "#FFE878", "#FFFFFF", "stage_kinetic_slash_crescent", "stage_solar_supernova_corona",
                SkillWeatherMode.ChronoRainFreeze, SkillGroundMode.AnuButterflySeal,
                "Liberação Máxima de Overdrive", "Arena Isolada em Luz Turquesa", "Dilatação Extrema do Tempo", "7 Cortes Dimensionais Cruzados", "GOLPE FINAL: EXPLOSÃO PURA 100% CRIT!", "Onda de Choque Dimensional", "Pouso Silencioso da Lâmina",
                MakeTemporal(TemporalDistortionMode.DimensionalPhaseRift, -0.60f, 0.25f, 0.105f, 0.032f, 0.78f, 0.34f, 0.28f, 0.28f, "OVERDRIVE OMNISLASH · 0.25×", "OMNISLASH OVERDRIVE · 0.25×"), 14);

            // ==================== L8. GÊMEOS DA ANOMALIA — SELENE & NOXIAN (4) ====================
            AddCustom6("leg_gem_celeste", "Tempestade Celeste — Selene", "Celestial Aurora Storm", "Lendários · Selene & Noxian", SkillUiUxStyle.SolarCathedralHalo,
                "#48C8FF", "#FFE47A", "#FFFFFF", "stage_ground_sacred_cathedral", "stage_weather_celestial_rays",
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.SacredCathedralRose,
                "Prece de Alta Sintonia", "Selo Celeste em Cruz", "Auroras Dourado-Azuis no Céu", "Pilares Celestes Descendo", "Onda de Luz Pura", "Poeira Estelar");
            AddCustom6("leg_gem_abissal", "Vórtice Abissal — Noxian", "Abyssal Antimatter Rift", "Lendários · Selene & Noxian", SkillUiUxStyle.VoidSingularityHorizon,
                "#8E38FF", "#1E0632", "#FF4288", "stage_ground_void_abyss_rift", "stage_gravity_lensing_vortex",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.VoidAbyssChasm,
                "Queda de Sintonia Abissal", "Fendas Violeta em Cruz", "Eclipse Súbito", "Explosões de Antimatéria (Ignora Shell)", "Distorção Sombria", "Chamas Negras");
            AddCustom6("leg_gem_asura", "Ressonância Asura", "Asura Dual Resonance", "Lendários · Selene & Noxian", SkillUiUxStyle.VoidSingularityHorizon,
                "#FF8C24", "#8A3BFF", "#48F0FF", "stage_solar_supernova_corona", "stage_ground_storm_circuit",
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.StormConduitGrid,
                "Sincronia dos Gêmeos", "Anel Dual Fogo-Raio no Piso", "Tempestade Bipartida", "3 a 6 Impactos Caóticos (2× Burst)", "Sobrecarga Elemental", "Eco Bifásico");
            AddCustom7("leg_gem_eclipse", "Convergência Yin-Yang", "Yin-Yang Eclipse Nova", "Lendários · Selene & Noxian · ULT", SkillUiUxStyle.VoidSingularityHorizon,
                "#FFD84D", "#6E1AFF", "#FFFFFF", "stage_solar_supernova_corona", "stage_gravity_lensing_vortex",
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.GravitySingularityWell,
                "Meia-Lua Dourada de Selene", "Meia-Lua Abissal de Noxian", "Céu Partido ao Meio (Dia/Noite)", "Fusão Gravitacional das Polaridades", "ECLIPSE SUPERNOVA YIN-YANG!", "Onda Dual + Atordoar Total", "Harmonia da Anomalia",
                MakeTemporal(TemporalDistortionMode.SingularityCollapse, 2.90f, 0.30f, 0.110f, 0.034f, 0.90f, 0.38f, 0.34f, 0.26f, "ECLIPSE YIN-YANG · 2.9G", "YIN-YANG ECLIPSE · 2.9G"), 16);

            // ==================== L9. CORSÁRIO ESTELAR — DARIAN LOCKE (4) ====================
            AddCustom5("leg_bal_plunder", "Pilhagem Completa", "Golden Hook Plunder", "Lendário · Darian Locke", SkillUiUxStyle.OrbitalBallisticHud,
                "#FFD84D", "#38D6FF", "#FFFFFF", "stage_orbital_reticle_hud", "stage_kinetic_slash_crescent",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.OrbitalTargetLock,
                "Lançamento do Gancho Dourado", "Giro Pirata Elegante", "Corte + Extração de Espólio", "Faíscas de Ouro", "Pose do Capitão");
            AddCustom5("leg_bal_leg_snipe", "Tiro de Contenção", "Compass Containment Shot", "Lendário · Darian Locke", SkillUiUxStyle.OrbitalBallisticHud,
                "#38B6FF", "#FFD84D", "#FFFFFF", "stage_orbital_reticle_hud", "stage_cyber_phase_glitch",
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.OrbitalTargetLock,
                "Tridente-Bússola Travado", "Disparo Azul-Dourado", "Impacto Preciso", "Immobilize + Disable", "Pólvora Estelar");
            AddCustom6("leg_bal_barrage", "Rajada Orbital — Barrage", "Corsair Quad Barrage", "Lendário · Darian Locke", SkillUiUxStyle.OrbitalBallisticHud,
                "#38D6FF", "#FFE055", "#FFFFFF", "stage_orbital_reticle_hud", "stage_solar_supernova_corona",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.OrbitalTargetLock,
                "Recarga Rápida de Pólvora Azul", "4 Alvos em Retículo Náutico", "Disparos 1 e 2 Paralelos", "Disparos 3 e 4 Críticos", "Explosão Estrela Náutica", "Fumaça Azul-Ouro");
            AddCustom7("leg_bal_star_salvo", "Salva da Fragata", "Frigate Orbital Salvo", "Lendário · Darian Locke · ULT", SkillUiUxStyle.OrbitalBallisticHud,
                "#38D6FF", "#FFE055", "#FF7824", "stage_orbital_reticle_hud", "stage_ground_magma_fissure",
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.MagmaFissureCracks,
                "Transmissão à Fragata em Órbita", "Área Gigante Marcada em Bússola", "Nuvens Cortadas por Canhões Orbitais", "1ª Salva de Plasma Azul-Ouro", "BARRAGEM TOTAL DA FRAGATA!", "Crateras & Queimadura Global", "Saudação do Corsário", null, 16);

            // ==================== 41 LEGACY CHOREOGRAPHY ALIASES + 9 HERITAGE TAGS ====================
            // Mapeia 100% de todos os IDs legados/aliases/heranças para perfis dedicados (zero IDs órfãos!)
            RegisterAlias("suc_stone",     "suc_shrapnel",        "Pedrada Cinética");
            RegisterAlias("suc_salve",     "suc_first_aid",       "Bálsamo de Campo");
            RegisterAlias("alq_soro",      "alq_nanosoro",        "Soro Bio-Alquímico");
            RegisterAlias("alq_eter",      "alq_eter_cell",       "Ampola de Éter");
            RegisterAlias("alq_purif",     "alq_antitoxin",       "Panaceia Purificadora");
            RegisterAlias("alq_desfib",    "alq_defib",           "Desfibrilação Vital");
            RegisterAlias("van_rend_eq",   "van_break_armor",     "Quebra de Armadura");
            RegisterAlias("van_rend_st",   "van_ether_drain",     "Selo de Ferro");
            RegisterAlias("ati_carga",     "ati_focused_shot",    "Carga Óptica Solar");
            RegisterAlias("saq_steal",     "saq_steal_gear",      "Extração Magnética");
            RegisterAlias("lum_cure",      "lum_restore",         "Cura Solar");
            RegisterAlias("lum_raise",     "lum_resurrect",       "Ressurreição Aurora");
            RegisterAlias("lum_reraise",   "lum_resurrect",       "Chama Fênix Reraise");
            RegisterAlias("lum_prot",      "lum_protect",         "Égide Concêntrica");
            RegisterAlias("lum_esuna",     "lum_purify",          "Prisma Esuna");
            RegisterAlias("psi_debuffs",   "psi_confuse",         "Onda Mental Psiônica");
            RegisterAlias("psi_faith",     "emi_attune",          "Selo de Fé Astral");
            RegisterAlias("cro_stop",      "ora_stasis_prison",   "Estase da Ampulheta");
            RegisterAlias("cro_grav_util", "cro_float",           "Prisma Gravitacional");
            RegisterAlias("cro_quick",     "ora_accelerate_pulse","Fenda Dourada Quick");
            RegisterAlias("cro_grav",      "cro_gravity",         "Implosão de Buraco Negro");
            RegisterAlias("ter_biomas",    "ter_planet_pulse",    "Erupção de Bioma");
            RegisterAlias("lan_jump",      "lan_orbital_drop",    "Salto Cone Mach");
            RegisterAlias("emi_rec",       "emi_inspire",         "Anéis Acústicos");
            RegisterAlias("emi_freq",      "emi_intimidate",      "Distorção de Frequência");
            RegisterAlias("inv_elem",      "inv_titan_solar",     "Colosso Elemental");
            RegisterAlias("inv_sup",       "inv_aegis_prism",     "Bênção Luminosa");
            RegisterAlias("inv_ult",       "inv_bahamut",         "Eclipse Dracônico");
            RegisterAlias("ron_atk",       "ron_ashura",          "Iaido de Cristal");
            RegisterAlias("ron_sup",       "ron_kiyomori",        "Santuário de Pétalas");
            RegisterAlias("esp_throw",     "esp_shuriken",        "Arremesso de Plasma");
            RegisterAlias("sin_song",      "sin_vital_pulse",     "Fitas Harmônicas");
            RegisterAlias("tec_dance",     "tec_entropy_dance",   "Véus de Entropia");
            RegisterAlias("leg_orl_all",   "leg_orl_trinity_blade","Tempestade Prateada do Arquiteto");
            RegisterAlias("leg_beo_cuts",  "leg_beo_blind_blade", "Cortes da Foice Índigo");
            RegisterAlias("leg_rei_breath","leg_rei_solar_breath","Sopro Dracônico");
            RegisterAlias("leg_rei_bond",  "leg_rei_holy",        "Rugido do Dragão Ancestral");
            RegisterAlias("leg_mel_crush", "leg_mel_system_crash","Demolição Harmônica");
            RegisterAlias("leg_cld_ult",   "leg_cld_omnislash",   "Omnislash Dimensional");
            RegisterAlias("leg_gem_storm", "leg_gem_eclipse",     "Tempestade da Anomalia");
            RegisterAlias("leg_bal_snipe", "leg_bal_leg_snipe",   "Disparo Railgun Estelar");

            // 9 Legendary Crystal Heritage Skill Tags
            RegisterAlias("skill_leg_supernova_sagrada",  "leg_pal_nova",         "Herança: Supernova Sagrada");
            RegisterAlias("skill_leg_arte_suprema",       "leg_orl_trinity_blade","Herança: Arte Suprema da Lâmina");
            RegisterAlias("skill_leg_tiro_cirurgico",     "leg_mus_head",         "Herança: Tiro Cirúrgico");
            RegisterAlias("skill_leg_lamina_neural",      "leg_beo_petrify_blade","Herança: Lâmina Neural");
            RegisterAlias("skill_leg_sopro_cosmico",      "leg_rei_holy",         "Herança: Sopro Cósmico");
            RegisterAlias("skill_leg_corte_desmontador",  "leg_mel_system_crash", "Herança: Corte Desmontador");
            RegisterAlias("skill_leg_onicorte",           "leg_cld_omnislash",    "Herança: Onicorte");
            RegisterAlias("skill_leg_tempestade_anomalia","leg_gem_eclipse",      "Herança: Tempestade da Anomalia");
            RegisterAlias("skill_leg_pirataria_espacial", "leg_bal_star_salvo",   "Herança: Pirataria Espacial");

            // Raiz de Habilidades do Personagem Principal (Clone): 3 Caminhos × 7 Skills = 21 perfis exclusivos (7 estágios cada!)
            RegisterClonePathProfiles();

            // 50 perfis artesanais únicos para Arcana e Lendários (zero fallback genérico!)
            RegisterExpanded50Profiles();
        }

        private static void RegisterClonePathProfiles()
        {
            // Helper local para perfis bespoke de 7 estágios dos 3 Caminhos do Personagem Principal (Clone)
            void AddClone7(
                string id, string pt, string en, string ownerPt, SkillUiUxStyle style,
                string hex1, string hex2, string hex3, float dur,
                SkillWeatherMode weather, SkillGroundMode ground, string mainArt, string veilArt,
                TemporalDistortionMode tempMode, float gravMul, float localTime, float refr, float chroma,
                float clockAlpha, float desat, float camDil, float camSec, string statusPt, string statusEn,
                int debris, float lift, int slamStage,
                (string pt, string en, SkillStageRole role, string art, float fov, float shake, float light, float gscale)[] stages)
            {
                if (_profiles.ContainsKey(id)) _profiles.Remove(id);
                _profiles[id] = new SkillMasterUxProfile
                {
                    SkillId = id,
                    DisplayNamePt = pt,
                    DisplayNameEn = en,
                    OwnerLabelPt = ownerPt,
                    UiUxStyle = style,
                    PrimaryHex = hex1,
                    SecondaryHex = hex2,
                    TertiaryHex = hex3,
                    TotalDurationSeconds = dur,
                    Environment = MakeEnv(hex1, "#0B1124", 0.16f, 16f, 14f, 0.78f, pt, en, veilArt),
                    Weather = MakeWeather(weather, 0.30f, 0.42f, 0.18f, 1.85f, localTime, statusPt, statusEn),
                    Ground = MakeGround(ground, mainArt, 5.0f, 3.1f, 0.78f, debris, lift, slamStage, pt, en),
                    TemporalGravity = MakeTemporal(tempMode, gravMul, localTime, refr, chroma, clockAlpha, desat, camDil, camSec, statusPt, statusEn),
                    Stages = BuildStages(stages)
                };
            }

            // ---- O CAMINHO DO SOL (7 perfis únicos em 7 estágios) ----
            AddClone7(ClonePathCatalog.SolChamaAurora, "Chama da Aurora", "Aurora Flame", "Caminho do Sol", SkillUiUxStyle.SolarCathedralHalo,
                "#FF9E2C", "#FFE066", "#FFF7D6", 2.05f,
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.SacredCathedralRose, "stage_solar_phoenix_wings", "stage_weather_celestial_rays",
                TemporalDistortionMode.MicroTimeDilate, 0.90f, 0.92f, 0.045f, 0.012f, 0.18f, 0.06f, 0.92f, 0.18f,
                "Alvorada Incandescente", "Incandescent Dawn", 6, 1.4f, 5, new[]
                {
                    ("Centelha da Alvorada", "Dawn Spark", SkillStageRole.Ignition, "stage_solar_supernova_corona", -0.9f, 0.05f, 1.15f, 0.65f),
                    ("Rosácea Solar no Solo", "Solar Rose Seal", SkillStageRole.GroundSeal, "stage_ground_sacred_cathedral", -0.5f, 0.07f, 1.45f, 0.95f),
                    ("Brisa de Brasas Douradas", "Golden Ember Breeze", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", 0.0f, 0.10f, 1.75f, 1.10f),
                    ("Asas de Fênix em Carga", "Charging Phoenix Wings", SkillStageRole.VectorCharge, "stage_solar_phoenix_wings", 0.6f, 0.15f, 2.20f, 1.25f),
                    ("Erupção da Aurora", "Aurora Eruption", SkillStageRole.ClimaxRupture, "stage_solar_supernova_corona", 2.4f, 0.28f, 2.85f, 1.50f),
                    ("Onda de Calor Sagrado", "Sacred Heat Surge", SkillStageRole.AftermathSurge, "stage_solar_phoenix_wings", 1.1f, 0.16f, 1.85f, 1.55f),
                    ("Cinzas Luminosas", "Luminous Ashes", SkillStageRole.HarmonicEcho, "stage_ground_sacred_cathedral", 0f, 0.03f, 0.95f, 1.05f)
                });

            AddClone7(ClonePathCatalog.SolRaioHelio, "Raio de Hélio", "Helium Ray", "Caminho do Sol", SkillUiUxStyle.OrbitalBallisticHud,
                "#FFD859", "#48E8FF", "#FFFFFF", 2.00f,
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.OrbitalTargetLock, "stage_orbital_reticle_hud", "stage_solar_supernova_corona",
                TemporalDistortionMode.HasteOverclock, 1.05f, 1.25f, 0.055f, 0.015f, 0.20f, 0.08f, 0.94f, 0.20f,
                "Feixe de Fusão Estelar", "Stellar Fusion Beam", 7, 1.5f, 5, new[]
                {
                    ("Trava Solar Orbital", "Orbital Solar Lock", SkillStageRole.Ignition, "stage_orbital_reticle_hud", -1.1f, 0.06f, 1.25f, 0.60f),
                    ("Anel de Foco Prismático", "Prism Focus Ring", SkillStageRole.GroundSeal, "stage_harmonic_astral_choir", -0.6f, 0.08f, 1.55f, 0.92f),
                    ("Abertura do Zênite", "Zenith Aperture", SkillStageRole.AtmosphereShift, "stage_legendary_celestial_eclipse", 0.1f, 0.11f, 1.90f, 1.08f),
                    ("Compressão de Hélio", "Helium Compression", SkillStageRole.VectorCharge, "stage_solar_supernova_corona", 0.7f, 0.16f, 2.35f, 1.28f),
                    ("Descarga de Fusão", "Fusion Discharge", SkillStageRole.ClimaxRupture, "stage_orbital_reticle_hud", 2.6f, 0.30f, 3.05f, 1.52f),
                    ("Chicote de Plasma", "Plasma Whip", SkillStageRole.AftermathSurge, "stage_legendary_reality_fracture", 1.2f, 0.18f, 1.95f, 1.60f),
                    ("Cintilação Ionizada", "Ionized Shimmer", SkillStageRole.HarmonicEcho, "stage_weather_celestial_rays", 0f, 0.03f, 0.90f, 1.05f)
                });

            AddClone7(ClonePathCatalog.SolBencaoAlvorada, "Bênção da Alvorada", "Dawn Blessing", "Caminho do Sol", SkillUiUxStyle.SolarCathedralHalo,
                "#FFE285", "#7AE8FF", "#FFFFFF", 2.15f,
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.SacredCathedralRose, "stage_harmonic_astral_choir", "stage_weather_celestial_rays",
                TemporalDistortionMode.GravityLiftZeroG, -0.35f, 0.85f, 0.042f, 0.010f, 0.28f, 0.04f, 0.92f, 0.22f,
                "Cura da Alvorada Celestial", "Celestial Dawn Mend", 6, 1.6f, 0, new[]
                {
                    ("Súplica Luminosa", "Luminous Prayer", SkillStageRole.Ignition, "stage_harmonic_astral_choir", -0.8f, 0.03f, 1.15f, 0.65f),
                    ("Catedral no Solo", "Floor Cathedral", SkillStageRole.GroundSeal, "stage_ground_sacred_cathedral", -0.4f, 0.04f, 1.45f, 0.95f),
                    ("Aurora Restauradora", "Restoring Aurora", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", 0.2f, 0.05f, 1.80f, 1.12f),
                    ("Coro das Asas Douradas", "Golden Wing Choir", SkillStageRole.VectorCharge, "stage_solar_phoenix_wings", 0.6f, 0.08f, 2.25f, 1.30f),
                    ("Pulso de Vida Eterna", "Eternal Life Pulse", SkillStageRole.ClimaxRupture, "stage_legendary_celestial_eclipse", 1.8f, 0.14f, 2.75f, 1.55f),
                    ("Pétalas de Luz", "Petals of Light", SkillStageRole.AftermathSurge, "stage_harmonic_astral_choir", 0.8f, 0.07f, 1.75f, 1.45f),
                    ("Serenidade Solar", "Solar Serenity", SkillStageRole.HarmonicEcho, "stage_ground_sacred_cathedral", 0f, 0.01f, 1.00f, 1.10f)
                });

            AddClone7(ClonePathCatalog.SolPilaresFogo, "Pilares do Sol Nascente", "Pillars of Rising Sun", "Caminho do Sol", SkillUiUxStyle.TectonicSeismograph,
                "#FF7B24", "#FFD859", "#FFF3C4", 2.30f,
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.MagmaFissureCracks, "stage_ground_magma_fissure", "stage_solar_phoenix_wings",
                TemporalDistortionMode.GravityLiftZeroG, -0.65f, 0.88f, 0.060f, 0.016f, 0.20f, 0.08f, 0.88f, 0.26f,
                "Erupção de Pilares Solares", "Solar Pillar Eruption", 12, 2.2f, 5, new[]
                {
                    ("Fissura do Sol Interior", "Inner Sun Fissure", SkillStageRole.Ignition, "stage_ground_magma_fissure", -1.2f, 0.10f, 1.25f, 0.68f),
                    ("Geometria de Brasa", "Ember Geometry", SkillStageRole.GroundSeal, "stage_titan_orbital_bastion", -0.7f, 0.14f, 1.60f, 0.98f),
                    ("Céu em Incandescência", "Incandescent Sky", SkillStageRole.AtmosphereShift, "stage_solar_phoenix_wings", 0.0f, 0.18f, 2.00f, 1.15f),
                    ("Elevação dos Monólitos", "Monolith Elevation", SkillStageRole.VectorCharge, "stage_solar_supernova_corona", 0.8f, 0.24f, 2.45f, 1.32f),
                    ("Colunas do Amanhecer", "Columns of Dawn", SkillStageRole.ClimaxRupture, "stage_legendary_celestial_eclipse", 3.0f, 0.36f, 3.15f, 1.62f),
                    ("Cascata de Chamas", "Flame Cascade", SkillStageRole.AftermathSurge, "stage_ground_magma_fissure", 1.5f, 0.22f, 2.05f, 1.68f),
                    ("Incenso Solar", "Solar Incense", SkillStageRole.HarmonicEcho, "stage_weather_celestial_rays", 0f, 0.04f, 0.95f, 1.10f)
                });

            AddClone7(ClonePathCatalog.SolMantoSolar, "Manto da Coroa Solar", "Solar Fire Crown", "Caminho do Sol", SkillUiUxStyle.SolarCathedralHalo,
                "#E68A1E", "#FFAD33", "#FFF2B2", 2.35f,
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.SacredCathedralRose, "stage_solar_supernova_corona", "stage_solar_phoenix_wings",
                TemporalDistortionMode.GravityLiftZeroG, -0.40f, 0.90f, 0.055f, 0.014f, 0.30f, 0.06f, 0.90f, 0.25f,
                "Coroação das Asas Solares", "Solar Wing Coronation", 9, 1.9f, 0, new[]
                {
                    ("Invocação da Coroa de Fogo", "Fire Crown Invocation", SkillStageRole.Ignition, "stage_solar_supernova_corona", -1.0f, 0.06f, 1.25f, 0.70f),
                    ("Selo da Catedral Solar", "Solar Cathedral Seal", SkillStageRole.GroundSeal, "stage_ground_sacred_cathedral", -0.5f, 0.08f, 1.55f, 1.00f),
                    ("Materialização nos Céus", "Sky Materialization", SkillStageRole.AtmosphereShift, "stage_legendary_celestial_eclipse", 0.2f, 0.12f, 1.95f, 1.16f),
                    ("Abertura das Asas de Fênix", "Phoenix Wings Unfurl", SkillStageRole.VectorCharge, "stage_solar_phoenix_wings", 0.9f, 0.18f, 2.50f, 1.35f),
                    ("Descida da Coroa Flamejante", "Blazing Crown Descent", SkillStageRole.ClimaxRupture, "stage_solar_supernova_corona", 2.6f, 0.28f, 3.05f, 1.58f),
                    ("Coroação da Esquadra", "Squad Coronation", SkillStageRole.AftermathSurge, "stage_harmonic_astral_choir", 1.1f, 0.14f, 1.95f, 1.52f),
                    ("Chama Protetora Contínua", "Persistent Ward Flame", SkillStageRole.HarmonicEcho, "stage_solar_phoenix_wings", 0f, 0.03f, 1.10f, 1.12f)
                });

            AddClone7(ClonePathCatalog.SolJulgamentoRadiante, "Julgamento Radiante", "Radiant Judgment", "Caminho do Sol", SkillUiUxStyle.PrimordialGenesisCrown,
                "#FFE066", "#FF8C32", "#FFFFFF", 2.40f,
                SkillWeatherMode.CelestialCrepuscularRays, SkillGroundMode.SacredCathedralRose, "stage_legendary_celestial_eclipse", "stage_harmonic_astral_choir",
                TemporalDistortionMode.MicroTimeDilate, 1.25f, 0.78f, 0.072f, 0.020f, 0.36f, 0.12f, 0.85f, 0.30f,
                "Tribunal da Luz Absoluta", "Tribunal of Absolute Light", 10, 2.0f, 5, new[]
                {
                    ("Convocação do Tribunal", "Tribunal Summons", SkillStageRole.Ignition, "stage_harmonic_astral_choir", -1.2f, 0.07f, 1.30f, 0.65f),
                    ("Círculo do Veredito", "Verdict Circle", SkillStageRole.GroundSeal, "stage_ground_sacred_cathedral", -0.7f, 0.10f, 1.65f, 0.96f),
                    ("Alinhamento do Eclipse", "Eclipse Alignment", SkillStageRole.AtmosphereShift, "stage_legendary_celestial_eclipse", 0.2f, 0.14f, 2.10f, 1.18f),
                    ("Espadas do Zênite", "Zenith Blades", SkillStageRole.VectorCharge, "stage_astral_blade_tempest", 0.9f, 0.20f, 2.55f, 1.36f),
                    ("Sentença Radiante", "Radiant Sentence", SkillStageRole.ClimaxRupture, "stage_solar_phoenix_wings", 3.1f, 0.35f, 3.25f, 1.65f),
                    ("Fratura de Glória", "Glory Fracture", SkillStageRole.AftermathSurge, "stage_legendary_reality_fracture", 1.5f, 0.22f, 2.15f, 1.68f),
                    ("Eco da Sentença", "Verdict Echo", SkillStageRole.HarmonicEcho, "stage_weather_celestial_rays", 0f, 0.04f, 1.00f, 1.08f)
                });

            AddClone7(ClonePathCatalog.SolSupernovaEterna, "Supernova do Sol Central", "Central Sun Supernova", "Caminho do Sol", SkillUiUxStyle.PlasmaReactorOverload,
                "#FFD859", "#FF5E1A", "#FFF8E1", 2.65f,
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.SacredCathedralRose, "stage_solar_supernova_corona", "stage_legendary_celestial_eclipse",
                TemporalDistortionMode.SingularityCollapse, -1.35f, 0.68f, 0.095f, 0.028f, 0.44f, 0.20f, 0.78f, 0.38f,
                "Colapso e Renascimento Solar", "Solar Collapse & Rebirth", 14, 2.8f, 6, new[]
                {
                    ("Ignição do Núcleo Central", "Central Core Ignition", SkillStageRole.Ignition, "stage_solar_supernova_corona", -1.6f, 0.10f, 1.35f, 0.72f),
                    ("Selo da Coroa Infinita", "Infinite Crown Seal", SkillStageRole.GroundSeal, "stage_legendary_celestial_eclipse", -1.0f, 0.14f, 1.75f, 1.02f),
                    ("Escurecimento Pré-Nova", "Pre-Nova Dimming", SkillStageRole.AtmosphereShift, "stage_abyssal_prism_rift", -0.3f, 0.18f, 0.85f, 1.15f),
                    ("Compressão Estelar", "Stellar Compression", SkillStageRole.VectorCharge, "stage_legendary_cosmic_singularity", 0.5f, 0.26f, 2.65f, 1.38f),
                    ("Detonação da Supernova", "Supernova Detonation", SkillStageRole.ClimaxRupture, "stage_solar_phoenix_wings", 3.8f, 0.45f, 3.45f, 1.75f),
                    ("Ruptura Prismática", "Prismatic Rupture", SkillStageRole.AftermathSurge, "stage_legendary_reality_fracture", 2.0f, 0.30f, 2.35f, 1.78f),
                    ("Alvorada Eterna", "Eternal Dawn", SkillStageRole.HarmonicEcho, "stage_harmonic_astral_choir", 0f, 0.05f, 1.15f, 1.18f)
                });

            // ---- O CAMINHO DO VAZIO (7 perfis únicos em 7 estágios) ----
            AddClone7(ClonePathCatalog.VazToqueEntropia, "Toque da Entropia", "Entropy Touch", "Caminho do Vazio", SkillUiUxStyle.BioAlchemyCentrifuge,
                "#A248FF", "#36E088", "#FF4088", 1.95f,
                SkillWeatherMode.BioSporeAcidMist, SkillGroundMode.BioAcidMandala, "stage_bio_alchemy_helix", "stage_abyssal_prism_rift",
                TemporalDistortionMode.DimensionalPhaseRift, 1.10f, 0.88f, 0.048f, 0.015f, 0.16f, 0.12f, 0.92f, 0.18f,
                "Degradação Molecular", "Molecular Decay", 6, 1.1f, 5, new[]
                {
                    ("Contágio do Vazio", "Void Contagion", SkillStageRole.Ignition, "stage_bio_alchemy_helix", -0.8f, 0.05f, 1.10f, 0.62f),
                    ("Círculo Entrópico", "Entropy Circle", SkillStageRole.GroundSeal, "stage_ground_bio_spore_pool", -0.4f, 0.07f, 1.35f, 0.90f),
                    ("Névoa de Decadência", "Decay Mist", SkillStageRole.AtmosphereShift, "stage_abyssal_prism_rift", 0.0f, 0.10f, 1.65f, 1.06f),
                    ("Corte da Hélice Negra", "Dark Helix Cut", SkillStageRole.VectorCharge, "stage_kinetic_slash_crescent", 0.6f, 0.15f, 2.05f, 1.24f),
                    ("Desintegração Tátil", "Tactile Disintegration", SkillStageRole.ClimaxRupture, "stage_ground_void_abyss_rift", 2.2f, 0.28f, 2.65f, 1.48f),
                    ("Esporos de Corrosão", "Corrosion Spores", SkillStageRole.AftermathSurge, "stage_bio_alchemy_helix", 1.0f, 0.14f, 1.65f, 1.50f),
                    ("Cicatriz Entrópica", "Entropy Scar", SkillStageRole.HarmonicEcho, "stage_ground_bio_spore_pool", 0f, 0.03f, 0.85f, 1.02f)
                });

            AddClone7(ClonePathCatalog.VazNevoaVenenosa, "Névoa Pestilenta do Abismo", "Abyssal Plague Mist", "Caminho do Vazio", SkillUiUxStyle.BioAlchemyCentrifuge,
                "#5CFF78", "#9B48FF", "#0E2018", 2.15f,
                SkillWeatherMode.BioSporeAcidMist, SkillGroundMode.BioAcidMandala, "stage_ground_bio_spore_pool", "stage_bio_alchemy_helix",
                TemporalDistortionMode.MicroTimeDilate, 0.95f, 0.82f, 0.052f, 0.016f, 0.14f, 0.18f, 0.90f, 0.22f,
                "Praga do Abismo", "Abyssal Plague", 8, 1.3f, 0, new[]
                {
                    ("Ruptura de Ampola Abissal", "Abyssal Vial Burst", SkillStageRole.Ignition, "stage_bio_alchemy_helix", -0.9f, 0.05f, 1.05f, 0.68f),
                    ("Poça de Miasma Vivo", "Living Miasma Pool", SkillStageRole.GroundSeal, "stage_ground_bio_spore_pool", -0.5f, 0.08f, 1.30f, 1.02f),
                    ("Nuvem de Esporos", "Spore Cloud", SkillStageRole.AtmosphereShift, "stage_abyssal_prism_rift", 0.0f, 0.11f, 1.55f, 1.18f),
                    ("Espiral de Toxina", "Toxin Spiral", SkillStageRole.VectorCharge, "stage_bio_alchemy_helix", 0.5f, 0.14f, 1.95f, 1.34f),
                    ("Erupção Pestilenta", "Plague Eruption", SkillStageRole.ClimaxRupture, "stage_legendary_cosmic_singularity", 2.3f, 0.26f, 2.55f, 1.56f),
                    ("Saturação Venenosa", "Venom Saturation", SkillStageRole.AftermathSurge, "stage_ground_bio_spore_pool", 1.1f, 0.15f, 1.65f, 1.60f),
                    ("Resíduo Tóxico", "Toxic Residue", SkillStageRole.HarmonicEcho, "stage_ground_void_abyss_rift", 0f, 0.02f, 0.82f, 1.10f)
                });

            AddClone7(ClonePathCatalog.VazInvocarEspectro, "Invocar Espectro do Vazio", "Summon Void Wraith", "Caminho do Vazio", SkillUiUxStyle.CelestialSummonGrimoire,
                "#9B48FF", "#FF2A6E", "#190B2E", 2.25f,
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.ConstellationPortal, "stage_summon_constellation_gate", "stage_abyssal_prism_rift",
                TemporalDistortionMode.DimensionalPhaseRift, -0.55f, 0.76f, 0.068f, 0.020f, 0.24f, 0.22f, 0.88f, 0.26f,
                "Manifestação Espectral", "Spectral Manifestation", 9, 1.8f, 0, new[]
                {
                    ("Traçado do Portal", "Portal Sketch", SkillStageRole.Ignition, "stage_summon_constellation_gate", -1.1f, 0.06f, 1.15f, 0.65f),
                    ("Fenda das Sombras", "Shadow Rift", SkillStageRole.GroundSeal, "stage_ground_void_abyss_rift", -0.7f, 0.09f, 1.45f, 0.96f),
                    ("Eclipse de Invocação", "Summoning Eclipse", SkillStageRole.AtmosphereShift, "stage_abyssal_prism_rift", 0.0f, 0.12f, 1.80f, 1.14f),
                    ("Correntes do Espectro", "Wraith Chains", SkillStageRole.VectorCharge, "stage_legendary_cosmic_singularity", 0.7f, 0.17f, 2.20f, 1.32f),
                    ("Despertar do Espectro", "Wraith Awakening", SkillStageRole.ClimaxRupture, "stage_astral_blade_tempest", 2.7f, 0.30f, 2.85f, 1.56f),
                    ("Sopro do Além", "Breath Beyond", SkillStageRole.AftermathSurge, "stage_abyssal_prism_rift", 1.2f, 0.16f, 1.85f, 1.52f),
                    ("Vínculo Sombrio", "Shadow Tether", SkillStageRole.HarmonicEcho, "stage_summon_constellation_gate", 0f, 0.03f, 0.95f, 1.06f)
                });

            AddClone7(ClonePathCatalog.VazMaldicaoAbissal, "Maldição do Abismo", "Abyssal Curse", "Caminho do Vazio", SkillUiUxStyle.PsionicMindEye,
                "#D91E4B", "#7F2CFF", "#1C0826", 2.10f,
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.PsionicSynapseWeb, "stage_psionic_mind_iris", "stage_abyssal_prism_rift",
                TemporalDistortionMode.ChronoFreezeStasis, 1.35f, 0.62f, 0.064f, 0.022f, 0.30f, 0.28f, 0.88f, 0.25f,
                "Olho da Maldição", "Eye of the Curse", 7, 1.4f, 5, new[]
                {
                    ("Abertura da Íris Negra", "Dark Iris Opening", SkillStageRole.Ignition, "stage_psionic_mind_iris", -1.0f, 0.06f, 1.10f, 0.64f),
                    ("Teia Neural Sombria", "Dark Neural Web", SkillStageRole.GroundSeal, "stage_ground_void_abyss_rift", -0.6f, 0.08f, 1.40f, 0.95f),
                    ("Penumbra Mental", "Mental Penumbra", SkillStageRole.AtmosphereShift, "stage_abyssal_prism_rift", -0.2f, 0.11f, 1.65f, 1.12f),
                    ("Eco da Sentença", "Curse Echo", SkillStageRole.VectorCharge, "stage_legendary_reality_fracture", 0.6f, 0.16f, 2.15f, 1.30f),
                    ("Selo da Perdição", "Seal of Ruin", SkillStageRole.ClimaxRupture, "stage_legendary_celestial_eclipse", 2.5f, 0.29f, 2.75f, 1.54f),
                    ("Colapso Psíquico", "Psychic Collapse", SkillStageRole.AftermathSurge, "stage_psionic_mind_iris", 1.1f, 0.17f, 1.75f, 1.50f),
                    ("Ressonância Maldita", "Cursed Resonance", SkillStageRole.HarmonicEcho, "stage_ground_void_abyss_rift", 0f, 0.03f, 0.88f, 1.04f)
                });

            AddClone7(ClonePathCatalog.VazChuvaMeteoros, "Chuva de Meteoros Sombrios", "Dark Meteor Rain", "Caminho do Vazio", SkillUiUxStyle.VoidSingularityHorizon,
                "#FF4A72", "#FF9A2E", "#4A127A", 2.45f,
                SkillWeatherMode.GravityPressureSquall, SkillGroundMode.VoidAbyssChasm, "stage_ground_magma_fissure", "stage_legendary_cosmic_singularity",
                TemporalDistortionMode.SingularityCollapse, 2.25f, 0.78f, 0.080f, 0.024f, 0.22f, 0.18f, 0.84f, 0.30f,
                "Queda Orbital do Vazio", "Void Orbital Fall", 16, 2.6f, 5, new[]
                {
                    ("Marcação de Impacto", "Impact Marking", SkillStageRole.Ignition, "stage_orbital_reticle_hud", -1.3f, 0.08f, 1.20f, 0.68f),
                    ("Cratera de Acreção", "Accretion Crater", SkillStageRole.GroundSeal, "stage_ground_void_abyss_rift", -0.8f, 0.12f, 1.55f, 1.00f),
                    ("Céu em Fenda Rubra", "Crimson Rift Sky", SkillStageRole.AtmosphereShift, "stage_abyssal_prism_rift", -0.2f, 0.16f, 1.95f, 1.18f),
                    ("Descida da Primeira Rocha", "First Rock Descent", SkillStageRole.VectorCharge, "stage_ground_magma_fissure", 0.7f, 0.24f, 2.45f, 1.38f),
                    ("Barragem de Meteoros", "Meteor Barrage", SkillStageRole.ClimaxRupture, "stage_legendary_cosmic_singularity", 3.4f, 0.42f, 3.20f, 1.68f),
                    ("Estilhaços Orbitais", "Orbital Shrapnel", SkillStageRole.AftermathSurge, "stage_legendary_reality_fracture", 1.8f, 0.28f, 2.15f, 1.72f),
                    ("Poeira Sideral", "Sidereal Dust", SkillStageRole.HarmonicEcho, "stage_ground_void_abyss_rift", 0f, 0.05f, 0.90f, 1.12f)
                });

            AddClone7(ClonePathCatalog.VazBuracoNegro, "Singularidade: Buraco Negro", "Singularity: Black Hole", "Caminho do Vazio", SkillUiUxStyle.VoidSingularityHorizon,
                "#FF3370", "#7E30FF", "#09040F", 2.55f,
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.GravitySingularityWell, "stage_legendary_cosmic_singularity", "stage_gravity_lensing_vortex",
                TemporalDistortionMode.SingularityCollapse, 2.80f, 0.48f, 0.105f, 0.032f, 0.40f, 0.34f, 0.80f, 0.36f,
                "Dobra do Horizonte de Eventos", "Event Horizon Bend", 18, 2.8f, 6, new[]
                {
                    ("Semente Gravitacional", "Gravity Seed", SkillStageRole.Ignition, "stage_gravity_lensing_vortex", -1.6f, 0.10f, 1.10f, 0.60f),
                    ("Poço de Acreção", "Accretion Well", SkillStageRole.GroundSeal, "stage_ground_void_abyss_rift", -1.1f, 0.14f, 1.40f, 0.96f),
                    ("Lenteamento do Céu", "Sky Lensing", SkillStageRole.AtmosphereShift, "stage_abyssal_prism_rift", -0.5f, 0.18f, 0.92f, 1.18f),
                    ("Atração de Matéria", "Matter Infall", SkillStageRole.VectorCharge, "stage_legendary_cosmic_singularity", 0.4f, 0.25f, 2.40f, 1.42f),
                    ("Horizonte Absoluto", "Absolute Horizon", SkillStageRole.ClimaxRupture, "stage_legendary_cosmic_singularity", 3.6f, 0.42f, 3.25f, 1.72f),
                    ("Rasgo Prismático", "Prismatic Tear", SkillStageRole.AftermathSurge, "stage_legendary_reality_fracture", 1.9f, 0.28f, 2.25f, 1.75f),
                    ("Eco de Radiação", "Radiation Echo", SkillStageRole.HarmonicEcho, "stage_gravity_lensing_vortex", 0f, 0.05f, 0.90f, 1.12f)
                });

            AddClone7(ClonePathCatalog.VazColapsoApocalipse, "Eclipse do Buraco Negro Supremo", "Supreme Black Hole Eclipse", "Caminho do Vazio", SkillUiUxStyle.VoidSingularityHorizon,
                "#FF1E56", "#8B2BFF", "#FFD86B", 2.75f,
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.GravitySingularityWell, "stage_legendary_celestial_eclipse", "stage_legendary_cosmic_singularity",
                TemporalDistortionMode.SingularityCollapse, 3.20f, 0.35f, 0.118f, 0.036f, 0.48f, 0.40f, 0.74f, 0.42f,
                "Eclipse do Apocalipse · 3.2G", "Apocalypse Eclipse · 3.2G", 18, 3.1f, 6, new[]
                {
                    ("Apagamento da Luz", "Light Extinction", SkillStageRole.Ignition, "stage_legendary_celestial_eclipse", -1.9f, 0.12f, 0.85f, 0.70f),
                    ("Abismo Sem Fundo", "Bottomless Abyss", SkillStageRole.GroundSeal, "stage_ground_void_abyss_rift", -1.2f, 0.16f, 1.30f, 1.05f),
                    ("Ruptura de Portais", "Portal Fracture", SkillStageRole.AtmosphereShift, "stage_abyssal_prism_rift", -0.6f, 0.22f, 1.80f, 1.24f),
                    ("Vórtice Devorador", "Devouring Vortex", SkillStageRole.VectorCharge, "stage_legendary_cosmic_singularity", 0.5f, 0.28f, 2.70f, 1.48f),
                    ("Colapso do Apocalipse", "Apocalypse Collapse", SkillStageRole.ClimaxRupture, "stage_legendary_reality_fracture", 4.1f, 0.48f, 3.45f, 1.82f),
                    ("Ejeção Relativística", "Relativistic Jet", SkillStageRole.AftermathSurge, "stage_legendary_cosmic_singularity", 2.2f, 0.32f, 2.40f, 1.80f),
                    ("Silêncio Estelar", "Stellar Silence", SkillStageRole.HarmonicEcho, "stage_legendary_celestial_eclipse", 0f, 0.06f, 0.85f, 1.15f)
                });

            // ---- O CAMINHO DO ETERNO (7 perfis únicos em 7 estágios) ----
            AddClone7(ClonePathCatalog.EteLaminaCronos, "Lâmina de Cronos", "Chronos Blade", "Caminho do Eterno", SkillUiUxStyle.ChronoAstrolabeDial,
                "#FFD86B", "#48E8FF", "#FFFFFF", 1.95f,
                SkillWeatherMode.ChronoRainFreeze, SkillGroundMode.ChronoAstrolabeDial, "stage_astral_blade_tempest", "stage_chrono_astrolabe_ring",
                TemporalDistortionMode.MicroTimeDilate, -0.35f, 0.58f, 0.058f, 0.016f, 0.45f, 0.14f, 0.86f, 0.22f,
                "Corte de Cronos · Dilatação", "Chronos Cut · Dilation", 7, 1.5f, 5, new[]
                {
                    ("Calibração do Ponteiro", "Hand Calibration", SkillStageRole.Ignition, "stage_chrono_astrolabe_ring", -0.9f, 0.05f, 1.15f, 0.62f),
                    ("Mostrador no Solo", "Floor Dial", SkillStageRole.GroundSeal, "stage_chrono_astrolabe_ring", -0.5f, 0.07f, 1.45f, 0.92f),
                    ("Pausa das Gotas", "Droplet Pause", SkillStageRole.AtmosphereShift, "stage_legendary_chrono_shatter", 0.0f, 0.09f, 1.75f, 1.10f),
                    ("Saque Temporal", "Temporal Draw", SkillStageRole.VectorCharge, "stage_astral_blade_tempest", 0.6f, 0.14f, 2.20f, 1.26f),
                    ("Fatia da Hora Zero", "Zero-Hour Slice", SkillStageRole.ClimaxRupture, "stage_kinetic_slash_crescent", 2.4f, 0.28f, 2.85f, 1.52f),
                    ("Ecos de Lâminas", "Blade Echoes", SkillStageRole.AftermathSurge, "stage_legendary_reality_fracture", 1.1f, 0.16f, 1.85f, 1.50f),
                    ("Retorno do Fluxo", "Flow Return", SkillStageRole.HarmonicEcho, "stage_chrono_astrolabe_ring", 0f, 0.02f, 0.95f, 1.05f)
                });

            AddClone7(ClonePathCatalog.EtePulsoAceleracao, "Pulso de Aceleração", "Acceleration Pulse", "Caminho do Eterno", SkillUiUxStyle.ChronoAstrolabeDial,
                "#FFD86B", "#3CEEFF", "#FFF7D6", 2.05f,
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.ChronoAstrolabeDial, "stage_legendary_chrono_shatter", "stage_chrono_astrolabe_ring",
                TemporalDistortionMode.HasteOverclock, -0.50f, 1.75f, 0.068f, 0.020f, 0.62f, 0.08f, 0.95f, 0.20f,
                "Overclock Temporal · 1.75x", "Temporal Overclock · 1.75x", 8, 1.7f, 0, new[]
                {
                    ("Destravamento do Relógio", "Clock Unlock", SkillStageRole.Ignition, "stage_chrono_astrolabe_ring", -1.0f, 0.05f, 1.25f, 0.68f),
                    ("Espiral de Aceleração", "Acceleration Spiral", SkillStageRole.GroundSeal, "stage_legendary_chrono_shatter", -0.5f, 0.08f, 1.60f, 0.98f),
                    ("Correntes de Aurora", "Aurora Currents", SkillStageRole.AtmosphereShift, "stage_harmonic_astral_choir", 0.3f, 0.11f, 1.95f, 1.15f),
                    ("Sobrecarga dos Ponteiros", "Hand Overdrive", SkillStageRole.VectorCharge, "stage_legendary_chrono_shatter", 1.0f, 0.15f, 2.35f, 1.32f),
                    ("Pulso de Haste Supremo", "Supreme Haste Pulse", SkillStageRole.ClimaxRupture, "stage_legendary_reality_fracture", 2.6f, 0.24f, 2.95f, 1.58f),
                    ("Trilha de Luz Rápida", "Swift Light Trail", SkillStageRole.AftermathSurge, "stage_solar_supernova_corona", 1.3f, 0.14f, 1.95f, 1.54f),
                    ("Sincronia da Esquadra", "Squad Sync", SkillStageRole.HarmonicEcho, "stage_chrono_astrolabe_ring", 0f, 0.02f, 1.05f, 1.10f)
                });

            AddClone7(ClonePathCatalog.EteCampoEstase, "Campo de Desaceleração", "Deceleration Field", "Caminho do Eterno", SkillUiUxStyle.ChronoAstrolabeDial,
                "#52E8FF", "#FFD86B", "#D9F7FF", 2.25f,
                SkillWeatherMode.ChronoRainFreeze, SkillGroundMode.ChronoAstrolabeDial, "stage_chrono_astrolabe_ring", "stage_legendary_chrono_shatter",
                TemporalDistortionMode.ChronoFreezeStasis, 0.0f, 0.15f, 0.084f, 0.024f, 0.80f, 0.38f, 0.82f, 0.32f,
                "Estase Temporal · 0.15x", "Temporal Stasis · 0.15x", 10, 1.9f, 0, new[]
                {
                    ("Selo da Ampulheta", "Hourglass Seal", SkillStageRole.Ignition, "stage_chrono_astrolabe_ring", -1.2f, 0.04f, 1.15f, 0.68f),
                    ("Trama de Desaceleração", "Deceleration Grid", SkillStageRole.GroundSeal, "stage_legendary_chrono_shatter", -0.7f, 0.06f, 1.45f, 1.02f),
                    ("Congelamento das Gotas", "Droplet Freeze", SkillStageRole.AtmosphereShift, "stage_ground_cryo_bloom", -0.2f, 0.07f, 1.75f, 1.18f),
                    ("Cúpula do Tempo Lento", "Slow-Time Dome", SkillStageRole.VectorCharge, "stage_legendary_chrono_shatter", 0.4f, 0.10f, 2.15f, 1.38f),
                    ("Paralisia do Instante", "Instant Paralysis", SkillStageRole.ClimaxRupture, "stage_legendary_reality_fracture", 2.4f, 0.22f, 2.75f, 1.60f),
                    ("Suspensão de Estilhaços", "Shard Suspension", SkillStageRole.AftermathSurge, "stage_chrono_astrolabe_ring", 1.0f, 0.12f, 1.80f, 1.56f),
                    ("Descongelamento Gradual", "Gradual Thaw", SkillStageRole.HarmonicEcho, "stage_ground_cryo_bloom", 0f, 0.02f, 0.95f, 1.10f)
                });

            AddClone7(ClonePathCatalog.EteDobraRealidade, "Dobra da Realidade", "Reality Fold", "Caminho do Eterno", SkillUiUxStyle.PhaseGlitchHoloGrid,
                "#9B62FF", "#48F0FF", "#FFD86B", 2.15f,
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.CyberHoloMatrix, "stage_abyssal_prism_rift", "stage_legendary_reality_fracture",
                TemporalDistortionMode.DimensionalPhaseRift, -0.95f, 0.72f, 0.088f, 0.028f, 0.36f, 0.18f, 0.86f, 0.24f,
                "Dobra Espacial · Salto", "Spatial Fold · Warp", 9, 1.8f, 5, new[]
                {
                    ("Fissura de Dobra", "Fold Fissure", SkillStageRole.Ignition, "stage_abyssal_prism_rift", -1.1f, 0.06f, 1.20f, 0.65f),
                    ("Grade de Coordenadas", "Coordinate Grid", SkillStageRole.GroundSeal, "stage_cyber_phase_glitch", -0.6f, 0.08f, 1.50f, 0.94f),
                    ("Inversão da Perspectiva", "Perspective Flip", SkillStageRole.AtmosphereShift, "stage_legendary_reality_fracture", 0.2f, 0.14f, 1.95f, 1.15f),
                    ("Espelho Dimensional", "Dimensional Mirror", SkillStageRole.VectorCharge, "stage_abyssal_prism_rift", 0.9f, 0.18f, 2.40f, 1.32f),
                    ("Travessia do Tecido", "Fabric Traversal", SkillStageRole.ClimaxRupture, "stage_legendary_reality_fracture", 3.0f, 0.34f, 3.05f, 1.60f),
                    ("Onda de Refração", "Refraction Wave", SkillStageRole.AftermathSurge, "stage_cyber_phase_glitch", 1.4f, 0.18f, 1.95f, 1.55f),
                    ("Costura Espacial", "Spatial Stitch", SkillStageRole.HarmonicEcho, "stage_chrono_astrolabe_ring", 0f, 0.03f, 0.92f, 1.05f)
                });

            AddClone7(ClonePathCatalog.EteFraturaEspaco, "Fratura do Espaço-Tempo", "Spacetime Fracture", "Caminho do Eterno", SkillUiUxStyle.ChronoAstrolabeDial,
                "#FFD86B", "#B45EFF", "#48F0FF", 2.35f,
                SkillWeatherMode.GravityPressureSquall, SkillGroundMode.ChronoAstrolabeDial, "stage_legendary_reality_fracture", "stage_abyssal_prism_rift",
                TemporalDistortionMode.DimensionalPhaseRift, -1.25f, 0.55f, 0.098f, 0.030f, 0.54f, 0.22f, 0.80f, 0.30f,
                "Fratura de Vidro Cósmico", "Cosmic Glass Fracture", 12, 2.4f, 6, new[]
                {
                    ("Tensão no Continuum", "Continuum Tension", SkillStageRole.Ignition, "stage_chrono_astrolabe_ring", -1.3f, 0.08f, 1.25f, 0.68f),
                    ("Rachaduras no Chão", "Floor Cracks", SkillStageRole.GroundSeal, "stage_legendary_reality_fracture", -0.8f, 0.12f, 1.60f, 0.98f),
                    ("Ruptura Prismática", "Prismatic Breach", SkillStageRole.AtmosphereShift, "stage_abyssal_prism_rift", -0.2f, 0.16f, 2.00f, 1.18f),
                    ("Resonância de Ecos", "Echo Resonance", SkillStageRole.VectorCharge, "stage_legendary_chrono_shatter", 0.7f, 0.22f, 2.50f, 1.38f),
                    ("Estilhaço Dimensional", "Dimensional Shatter", SkillStageRole.ClimaxRupture, "stage_legendary_reality_fracture", 3.4f, 0.40f, 3.25f, 1.68f),
                    ("Cascata de Lâminas de Luz", "Light Shard Cascade", SkillStageRole.AftermathSurge, "stage_astral_blade_tempest", 1.7f, 0.24f, 2.15f, 1.66f),
                    ("Reconstrução do Espaço", "Space Rebuild", SkillStageRole.HarmonicEcho, "stage_chrono_astrolabe_ring", 0f, 0.04f, 0.95f, 1.10f)
                });

            AddClone7(ClonePathCatalog.EteReversaoQuantica, "Reversão Quântica", "Quantum Rewind", "Caminho do Eterno", SkillUiUxStyle.ChronoAstrolabeDial,
                "#48F0FF", "#FFD86B", "#E0F8FF", 2.40f,
                SkillWeatherMode.ChronoRainReverseUpward, SkillGroundMode.ChronoAstrolabeDial, "stage_legendary_chrono_shatter", "stage_chrono_astrolabe_ring",
                TemporalDistortionMode.TimeRewindReverse, -1.10f, -1.0f, 0.092f, 0.026f, 0.88f, 0.26f, 0.84f, 0.34f,
                "Tempo Reverso · -1.0x", "Reverse Time · -1.0x", 10, 2.2f, 0, new[]
                {
                    ("Parada da Entropia", "Entropy Halt", SkillStageRole.Ignition, "stage_chrono_astrolabe_ring", -1.2f, 0.06f, 1.20f, 0.65f),
                    ("Engrenagens Invertidas", "Inverted Gears", SkillStageRole.GroundSeal, "stage_legendary_chrono_shatter", -0.7f, 0.09f, 1.55f, 0.96f),
                    ("Chuva Ascendente", "Upward Rain", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", 0.0f, 0.12f, 1.85f, 1.16f),
                    ("Retorno dos Fragmentos", "Fragment Return", SkillStageRole.VectorCharge, "stage_legendary_reality_fracture", 0.6f, 0.16f, 2.25f, 1.34f),
                    ("Reversão Quântica", "Quantum Rewind", SkillStageRole.ClimaxRupture, "stage_legendary_chrono_shatter", 2.8f, 0.30f, 3.05f, 1.62f),
                    ("Restauração de Origem", "Origin Restore", SkillStageRole.AftermathSurge, "stage_harmonic_astral_choir", 1.2f, 0.16f, 1.95f, 1.52f),
                    ("Reinício do Ciclo", "Cycle Restart", SkillStageRole.HarmonicEcho, "stage_chrono_astrolabe_ring", 0f, 0.03f, 1.00f, 1.08f)
                });

            AddClone7(ClonePathCatalog.EteJuizoEternidade, "Colapso da Realidade Eterna", "Eternal Reality Collapse", "Caminho do Eterno", SkillUiUxStyle.ChronoAstrolabeDial,
                "#FFD95A", "#A26BFF", "#48F0FF", 2.75f,
                SkillWeatherMode.ChronoRainReverseUpward, SkillGroundMode.AntiGravityLevitatingDebris, "stage_legendary_reality_fracture", "stage_legendary_chrono_shatter",
                TemporalDistortionMode.DimensionalPhaseRift, -1.75f, -0.55f, 0.116f, 0.035f, 0.95f, 0.32f, 0.74f, 0.42f,
                "Realidade Reescrita · -1.75G", "Reality Rewritten · -1.75G", 18, 3.2f, 6, new[]
                {
                    ("Ruptura da Ampulheta Suprema", "Supreme Hourglass Break", SkillStageRole.Ignition, "stage_legendary_chrono_shatter", -1.8f, 0.10f, 1.20f, 0.72f),
                    ("Astrolábio da Eternidade", "Astrolabe of Eternity", SkillStageRole.GroundSeal, "stage_chrono_astrolabe_ring", -1.2f, 0.14f, 1.65f, 1.06f),
                    ("Céu Estilhaçado", "Shattered Sky", SkillStageRole.AtmosphereShift, "stage_legendary_reality_fracture", -0.5f, 0.20f, 2.15f, 1.26f),
                    ("Eclipse do Tempo Zero", "Zero-Time Eclipse", SkillStageRole.VectorCharge, "stage_legendary_celestial_eclipse", 0.6f, 0.28f, 2.75f, 1.48f),
                    ("Colapso da Realidade Eterna", "Eternal Reality Collapse", SkillStageRole.ClimaxRupture, "stage_legendary_reality_fracture", 4.2f, 0.48f, 3.45f, 1.82f),
                    ("Singularidade Temporal", "Temporal Singularity", SkillStageRole.AftermathSurge, "stage_legendary_cosmic_singularity", 2.2f, 0.32f, 2.45f, 1.80f),
                    ("Nova Constante Cósmica", "New Cosmic Constant", SkillStageRole.HarmonicEcho, "stage_harmonic_astral_choir", 0f, 0.05f, 1.05f, 1.16f)
                });

            // Sincroniza nomes oficiais com ClonePathCatalog sem sobrescrever nossas paletas exclusivas
            ClonePathCatalog.EnsureInitialized();
            foreach (var sk in ClonePathCatalog.AllSkills)
            {
                if (!_profiles.TryGetValue(sk.SkillId, out var p)) continue;
                var pathDef = ClonePathCatalog.GetPath(sk.PathId);
                p.DisplayNamePt = sk.TitlePt;
                p.DisplayNameEn = sk.TitleEn;
                p.OwnerLabelPt = pathDef != null ? pathDef.TitlePt : "Raiz do Clone";
            }
        }

        private static void RegisterAlias(string aliasId, string targetId, string displayNamePt)
        {
            if (!_profiles.TryGetValue(targetId, out var src) || _profiles.ContainsKey(aliasId)) return;
            _profiles[aliasId] = new SkillMasterUxProfile
            {
                SkillId = aliasId,
                DisplayNamePt = displayNamePt,
                DisplayNameEn = src.DisplayNameEn,
                OwnerLabelPt = src.OwnerLabelPt,
                UiUxStyle = src.UiUxStyle,
                PrimaryHex = src.PrimaryHex,
                SecondaryHex = src.SecondaryHex,
                TertiaryHex = src.TertiaryHex,
                TotalDurationSeconds = src.TotalDurationSeconds,
                Stages = src.Stages,
                Environment = src.Environment,
                Weather = src.Weather,
                Ground = src.Ground,
                TemporalGravity = src.TemporalGravity
            };
        }
    }
}
