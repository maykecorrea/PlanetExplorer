# PLANET DISCOVER — Prompts Completos dos Amuletos / Colares de Skills (117 Habilidades × 6 Tiers = 702 Amuletos)

> **Direção de Arte Oficial:** *Game Cósmico Hiper-Futurista, Criativo e Transcendental* — alta joalheria cósmica AAA (obsidiana-titânio, ouro solar, cristais quânticos facetados, geometria sagrada, plasma luminescente). **NUNCA** sucata, ferrugem ou fantasia medieval genérica.
>
> **Regra do Jogo (`TieredGearAndJewelrySystem.cs`):**
> - Cada uma das **117 habilidades reais do jogo** possui **6 Colares/Amuletos distintos — 1 para cada Tier (`T1` a `T6`)**:
>   - **Códigos no Backend:** `neck_{skillId}_t1`, `neck_{skillId}_t2`, `neck_{skillId}_t3`, `neck_{skillId}_t4`, `neck_{skillId}_t5`, `neck_{skillId}_t6`.
>   - **Pasta de Upload das Miniaturas PNG (1×1 no Inventário):** `Game/Assets/Resources/Textures/UI/Items/Amulets/neck_{skillId}_t{1..6}.png` *(o jogo já carrega automaticamente qualquer PNG colocado nesta pasta com o código exato!)*.
> - **Bônus por Tier na Habilidade Alvo:**
>   - **T1 (Normal):** `+8%` potência · MDEF +4 · MP +12 · INT +2
>   - **T2 (Raro):** `+16%` potência · MDEF +10 · MP +28 · INT +4
>   - **T3 (Épico):** `+26%` potência · MDEF +18 · MP +55 · INT +6
>   - **T4 (Lendário):** `+38%` potência · MDEF +30 · MP +95 · INT +8
>   - **T5 (Ultra Lendário):** `+52%` potência · MDEF +46 · MP +150 · INT +10
>   - **T6 (Único):** `+70%` potência **+ `-15%` custo de MP da habilidade** · MDEF +68 · MP +230 · INT +12

---

## 1. Como Usar Esta Tabela (Fórmula Oficial 100% Padronizada)

Para gerar o **Amuleto exato de qualquer Habilidade na Tier desejada (T1 a T6)**, basta juntar **3 blocos**:

```text
[BASE FIXA DE ÍCONE AAA] + [NÚCLEO EXCLUSIVO DA SKILL (Seção 4)] + [MODIFICADOR DA TIER T1..T6 (Seção 2)]
```

### Base Fixa de Ícone AAA (início de todo Prompt Positivo — 100% no padrão das 6 artes já aprovadas!)
```text
AAA hyper-futuristic cosmic RPG inventory icon of a luxury transcendental skill amulet necklace, perfectly centered front view, metallic chain entering from top into a detailed geometric medallion pendant, isolated on pure pitch black background #000000, dramatic glowing cosmic rim lighting, ultra-sharp beveled metallic PBR reflections, sacred geometry high-jewelry craftsmanship, radiant volumetric particles and starlight glow, 2D game UI item icon render, 8k clarity,
```

### Prompt Negativo Universal (colar em TODOS os Amuletos)
```text
text, letters, numbers, typography, watermark, logo, signature, human neck, mannequin, bust, hands, skin, body, white background, grey background, busy scenery, rust, scrap metal, dirty, corroded, steampunk gears, low-poly, blurry, out of focus, cut off pendant, asymmetrical distortion, multiple necklaces, collage, grid, frame border, flat 2D vector, cartoon sketch
```

---

## 2. Os 6 Modificadores Visuais de Tier (Evolução T1 → T6)

Cada habilidade mantém o **mesmo símbolo/núcleo central** da magia, mas sua **moldura, metal, lapidação, aura e corrente** evoluem claramente da Tier 1 até a Tier 6 para o jogador reconhecer a raridade no inventário num piscar de olhos:

| Tier | Raridade | Cor-Tema | Modificador Positivo Oficial (colar no final do Prompt da Skill) |
| :---: | :--- | :--- | :--- |
| **T1** | **Normal** (`_t1`) | Prata / Titânio Fosco | `Tier 1 Normal rarity: sleek matte brushed silver-titanium bezel, subtle frosted quartz crystal core with faint pale-white inner shimmer, minimalist thin silver chain, clean understated futuristic elegance, no outer aura` |
| **T2** | **Raro** (`_t2`) | Ciano / Safira Orbital | `Tier 2 Rare rarity: polished anodized cobalt-titanium frame with glowing cyan micro-circuit inlays, faceted sky-sapphire gemstone setting, subtle cool cyan rim glow, refined dual-link sapphire-steel chain` |
| **T3** | **Épico** (`_t3`) | Violeta / Ametista Quântica | `Tier 3 Epic rarity: sculpted obsidian-titanium and royal amethyst sacred-geometry halo frame, luminous violet-magenta plasma filaments circling the centerpiece, tiny floating arcane runes, ornate articulated dark-silver chain` |
| **T4** | **Lendário** (`_t4`) | Ouro Solar / Âmbar Imperial | `Tier 4 Legendary rarity: mastercrafted radiant solar-gold and obsidian-titanium winged halo frame, intense warm golden-amber stellar glow, diamond-cut radiant energy core, twin celestial crest flourishes, ceremonial sculpted solar-gold chain` |
| **T5** | **Ultra Lendário** (`_t5`) | Carmesim Estelar / Iridescente | `Tier 5 Ultra-Legendary rarity: star-forged iridescent obsidian and rose-crimson gold relic frame, hovering concentric astrolabe rings around a pulsing dark-matter and crimson-gold plasma core, crackling fine lightning arcs, luminous energy-link chain` |
| **T6** | **Único** (`_t6`) | Branco-Pérola / Ouro Transcendental | `Tier 6 Unique Transcendental Relic: divine pearl-white celestial titanium and pure liquid solar-gold sacred halo, multi-layered floating diamond-prism wings, miniature swirling white-gold galaxy inside the crystal centerpiece, sovereign transcendental radiance, ethereal braided white-gold cosmic chain` |

---

## 3. Exemplo Pronto (1 Skill Gerada nas 6 Tiers — Copiar & Colar Direto)

Exemplo com **`Explosão Solar` (`skill_flare_burst`)**:
- **T1 (`neck_skill_flare_burst_t1.png`):**
  > `AAA hyper-futuristic cosmic RPG inventory icon of a luxury transcendental skill amulet necklace, perfectly centered front view, complete delicate metallic chain forming a neat loop above a detailed geometric medallion pendant, isolated on solid pure white background #FFFFFF, crisp studio rim lighting, ultra-sharp beveled PBR reflections, sacred geometry high-jewelry craftsmanship, 2D game UI item icon render, 8k clarity, pendant centerpiece featuring a glowing cross-shaped miniature solar flare crystal with four fiery plasma rays trapped inside a diamond lens, Tier 1 Normal rarity: sleek matte brushed silver-titanium bezel, subtle frosted quartz crystal core with faint pale-white inner shimmer, minimalist thin silver chain, clean understated futuristic elegance, no outer aura`
- **T2 (`neck_skill_flare_burst_t2.png`):** *(mesma base + mesmo núcleo + Modificador **T2**)*
- **T3 (`neck_skill_flare_burst_t3.png`):** *(mesma base + mesmo núcleo + Modificador **T3**)*
- **T4 (`neck_skill_flare_burst_t4.png`):** *(mesma base + mesmo núcleo + Modificador **T4**)*
- **T5 (`neck_skill_flare_burst_t5.png`):** *(mesma base + mesmo núcleo + Modificador **T5**)*
- **T6 (`neck_skill_flare_burst_t6.png`):** *(mesma base + mesmo núcleo + Modificador **T6**)*

---

## 4. Lista Completa dos 117 Núcleos Exclusivos de Prompt Positivo (100% das Skills do Jogo)

> Para cada linha abaixo, gere **6 imagens** (`_t1`, `_t2`, `_t3`, `_t4`, `_t5`, `_t6`) juntando:
> **`[Base Fixa]` + `[Núcleo Exclusivo da Skill]` + `[Modificador da Tier T1..T6]`**

---

### GRUPO A — 17 Habilidades Base & Passivas de Job (`JobCatalog.Skills`)

| # | Códigos (`t=1..6`) | Habilidade (PT-BR) | Job Dono | Núcleo Exclusivo do Prompt Positivo (`pendant centerpiece featuring...`) |
| :-: | :--- | :--- | :--- | :--- |
| 1 | `neck_skill_basic_strike_t1..t6` | Golpe Tático | Colono | `pendant centerpiece featuring a sharp diagonal kinetic silver-cyan energy slash blade emblem encased in a hexagonal crystal prism` |
| 2 | `neck_skill_first_aid_t1..t6` | Bio-Cura | Colono | `pendant centerpiece featuring a luminous emerald-jade botanical DNA double-helix glowing inside a teardrop glass bio-crystal` |
| 3 | `neck_passive_jp_boost_t1..t6` | Mente Acadêmica | Colono | `pendant centerpiece featuring a floating crystalline sacred-geometry polyhedron mind-core etched with golden neural constellation lines` |
| 4 | `neck_skill_shield_bash_t1..t6` | Impacto de Escudo | Vanguarda | `pendant centerpiece featuring a heavy hexagonal kinetic energy shield emblem emitting concentric shockwave rings in amber-gold` |
| 5 | `neck_skill_aegis_guard_t1..t6` | Barreira Aegis | Vanguarda | `pendant centerpiece featuring a domed multi-layered hexagonal sapphire-gold barrier orb cradling a luminous protective core` |
| 6 | `neck_passive_atk_up_t1..t6` | Força Bruta | Vanguarda | `pendant centerpiece featuring twin crossed obsidian-gold power gauntlets bursting with fiery crimson-amber kinetic sparks` |
| 7 | `neck_skill_flare_burst_t1..t6` | Explosão Solar | Bio-Mago | `pendant centerpiece featuring a glowing cross-shaped miniature solar flare crystal with four fiery orange-gold plasma rays inside a diamond lens` |
| 8 | `neck_skill_volt_chain_t1..t6` | Descarga Cósmica | Bio-Mago | `pendant centerpiece featuring a faceted diamond prism containing branching electric cyan-blue lightning arcs linking four energy nodes` |
| 9 | `neck_passive_mag_up_t1..t6` | Amplificação Arcana | Bio-Mago | `pendant centerpiece featuring an intricate eight-pointed arcane star crystal radiating layered violet-cyan harmonic energy rings` |
| 10 | `neck_skill_sniper_shot_t1..t6` | Tiro Orbital | Atirador Estelar | `pendant centerpiece featuring a precision optical sapphire targeting reticle lens crossed by a pinpoint laser beam of white-cyan light` |
| 11 | `neck_passive_move_plus_t1..t6` | Passo Leve | Atirador Estelar | `pendant centerpiece featuring sleek aerodynamic feathered light-wings made of translucent turquoise plasma ribbons` |
| 12 | `neck_skill_haste_pulse_t1..t6` | Pulso de Aceleração | Engenheiro | `pendant centerpiece featuring three overlapping luminous golden speed chevrons spinning inside a sleek chronometric ring` |
| 13 | `neck_passive_jump_plus_t1..t6` | Propulsor de Salto | Engenheiro | `pendant centerpiece featuring an upward-thrusting azure antigravity jet-ring lifting a glowing crystalline orb` |
| 14 | `neck_skill_holy_nova_t1..t6` | Nova Estelar | Paladino Estelar | `pendant centerpiece featuring a radiant white-gold supernova star exploding in a symmetrical sacred cross inside an angelic halo` |
| 15 | `neck_passive_auto_shield_t1..t6` | Égide Solar | Paladino Estelar | `pendant centerpiece featuring a golden solar sun-crest fused onto a translucent pearl-white hexagonal forcefield medallion` |
| 16 | `neck_skill_meteor_drop_t1..t6` | Meteoro do Vazio | Cronomante Cósmico | `pendant centerpiece featuring a blazing dark-violet and molten-orange cosmic meteor descending through a fractured crystal halo` |
| 17 | `neck_passive_ct_quick_t1..t6` | Fluxo Temporal | Cronomante Cósmico | `pendant centerpiece featuring an infinite glowing cyan-gold Möbius ribbon flowing continuously through an orbital dial` |

---

### GRUPO B — 7 Magias Exclusivas do Oráculo Quântico (Tempo & Rollback)

| # | Códigos (`t=1..6`) | Habilidade (PT-BR) | Classe Dona | Núcleo Exclusivo do Prompt Positivo (`pendant centerpiece featuring...`) |
| :-: | :--- | :--- | :--- | :--- |
| 18 | `neck_ora_chrono_dart_t1..t6` | Lança do Segundo Partido | Oráculo Quântico | `pendant centerpiece featuring a razor-sharp golden clock-hand spear piercing through a suspended turquoise crystal time-dial` |
| 19 | `neck_ora_time_dilation_t1..t6` | Erosão de Segundos | Oráculo Quântico | `pendant centerpiece featuring a cross-shaped translucent temporal bubble warping concentric slow-motion silver-blue clock rings` |
| 20 | `neck_ora_stasis_prison_t1..t6` | Prisão de Estase Absoluta | Oráculo Quântico | `pendant centerpiece featuring a frozen hexagonal ice-glass crystal cube trapping a motionless glowing golden pulsar core inside` |
| 21 | `neck_ora_rollback_t1..t6` | Rollback Quântico | Oráculo Quântico | `pendant centerpiece featuring a luminous counter-clockwise double-helix rewind spiral in gold and turquoise encircling a living crystal heart` |
| 22 | `neck_ora_echo_cast_t1..t6` | Pulso do Futuro Próximo | Oráculo Quântico | `pendant centerpiece featuring twin overlapping ghosted cyan-gold star orbs phased slightly apart in parallel time echo` |
| 23 | `neck_ora_accelerate_pulse_t1..t6` | Salto de Relógio | Oráculo Quântico | `pendant centerpiece featuring radiant golden orbital clockwork rings surging upward with brilliant white-amber acceleration trails` |
| 24 | `neck_ora_temporal_collapse_t1..t6` | Colapso da Ampulheta | Oráculo Quântico | `pendant centerpiece featuring a monumental miniature celestial hourglass imploding in a dazzling gold-and-violet nova shockwave` |

---

### GRUPO C — 9 Habilidades Especiais (Reanimação + 3 Formatura + 5 Espécies)

| # | Códigos (`t=1..6`) | Habilidade (PT-BR) | Origem | Núcleo Exclusivo do Prompt Positivo (`pendant centerpiece featuring...`) |
| :-: | :--- | :--- | :--- | :--- |
| 25 | `neck_skill_revive_spark_t1..t6` | Pulso de Reanimação | Reanimação | `pendant centerpiece featuring a rising white-gold minimalist phoenix flame spark igniting inside an emerald-crystal heart vessel` |
| 26 | `neck_skill_grad_tier1_t1..t6` | [★ T1] Golpe Diplomado (24h) | Formatura 24h | `pendant centerpiece featuring a single radiant bronze-gold star crest crossed by a crisp diagonal light-blade` |
| 27 | `neck_skill_grad_tier2_t1..t6` | [★ T2] Ruptura Tática (48h) | Formatura 48h | `pendant centerpiece featuring twin radiant solar-flame chevrons fracturing a crystalline tactical diamond in crimson-gold` |
| 28 | `neck_skill_grad_tier3_t1..t6` | [★ T3] Julgamento Estelar (78h) | Formatura 78h | `pendant centerpiece featuring three crowning cosmic stars descending in a pillar of transcendent white-cyan judgment light` |
| 29 | `neck_skill_species_acid_gel_t1..t6` | [Espécie] Gel Ácido Simbiótico | Espécie Orgânica | `pendant centerpiece featuring a bioluminescent neon-emerald liquid crystal droplet swirling inside a sleek obsidian vial-medallion` |
| 30 | `neck_skill_species_prism_shard_t1..t6` | [Espécie] Estilhaço Prismático | Espécie Cristalina | `pendant centerpiece featuring a cluster of rainbow-refracting diamond crystal shards exploding outward from a luminous white core` |
| 31 | `neck_skill_species_magma_eruption_t1..t6` | [Espécie] Erupção de Magma | Espécie Vulcânica | `pendant centerpiece featuring cracked black volcanic basalt veins glowing with incandescent molten lava-gold inside an octagonal bezel` |
| 32 | `neck_skill_species_tidal_surge_t1..t6` | [Espécie] Maré Abissal | Espécie Oceânica | `pendant centerpiece featuring a sculpted spiral wave of translucent deep-ocean sapphire and bioluminescent turquoise water` |
| 33 | `neck_skill_species_void_rift_t1..t6` | [Espécie] Fenda do Vazio | Espécie do Vazio | `pendant centerpiece featuring a vertical glowing violet-black dimensional tear crackling with electric magenta void lightning` |

---

### GRUPO D — 62 Habilidades Exclusivas das 22 Classes Arcanas (`AetherChroniclesCatalog.AllClasses`)

| # | Códigos (`t=1..6`) | Habilidade (PT-BR) | Classe Arcana | Núcleo Exclusivo do Prompt Positivo (`pendant centerpiece featuring...`) |
| :-: | :--- | :--- | :--- | :--- |
| 34 | `neck_suc_focus_t1..t6` | Sobrecarga | 00. Sucateiro | `pendant centerpiece featuring an overcharged amber-white fusion capacitor core radiating rising thermal plasma sparks` |
| 35 | `neck_suc_rush_t1..t6` | Investida | 00. Sucateiro | `pendant centerpiece featuring a sleek metallic forward-arrow kinetic wedge trailing white-silver sonic streaks` |
| 36 | `neck_suc_stone_t1..t6` | Arremessar Sucata | 00. Sucateiro | `pendant centerpiece featuring a spinning crystalline meteorite disc surrounded by a curved glowing trajectory arc` |
| 37 | `neck_suc_salve_t1..t6` | Primeiros Socorros | 00. Sucateiro | `pendant centerpiece featuring a clean glowing white-mint medical cross sealed inside a crystalline mist capsule` |
| 38 | `neck_alq_soro_t1..t6` | Nano-Soro I/II/III | 01. Bio-Alquimista | `pendant centerpiece featuring a delicate futuristic crystal ampoule filled with luminous swirling emerald healing nanites` |
| 39 | `neck_alq_eter_t1..t6` | Células de Éter & Elixir | 01. Bio-Alquimista | `pendant centerpiece featuring twin interlocking sapphire-and-gold crystalline energy phials radiating pure liquid mana glow` |
| 40 | `neck_alq_purif_t1..t6` | Antitoxina / Panaceia | 01. Bio-Alquimista | `pendant centerpiece featuring a pure iridescent pearl lotus crystal dissolving dark droplets into bright silver mist` |
| 41 | `neck_alq_desfib_t1..t6` | Desfibrilador Rúnico | 01. Bio-Alquimista | `pendant centerpiece featuring a golden cardiac pulse wave crackling inside a crystalline star-shaped bio-resonator` |
| 42 | `neck_van_rend_eq_t1..t6` | Romper Equipamentos | 04. Vanguarda | `pendant centerpiece featuring an incandescent copper-gold energy blade cleaving cleanly through an armored metallic crest` |
| 43 | `neck_van_rend_st_t1..t6` | Drenar Potência / Freio | 04. Vanguarda | `pendant centerpiece featuring a cracked obsidian-iron geometric seal siphoning luminous amber energy streams inward` |
| 44 | `neck_ati_carga_t1..t6` | Carga +1 a +20 | 16. Atirador de Fótons | `pendant centerpiece featuring concentric white-cyan optical lens rings compressing a blinding solar-photon arrow tip` |
| 45 | `neck_mon_spin_t1..t6` | Impacto Giratório | 08. Cibermonge | `pendant centerpiece featuring a swirling 360-degree golden chi cyclone ring with four sharp kinetic wind blades` |
| 46 | `neck_mon_rep_t1..t6` | Sequência Hidráulica | 08. Cibermonge | `pendant centerpiece featuring cascading orange-gold glowing impact rings echoing a rapid flurry of kinetic strikes` |
| 47 | `neck_mon_aura_t1..t6` | Pulso de Éter | 08. Cibermonge | `pendant centerpiece featuring a dense compressed golden-amber chi sphere levitating inside a brass-titanium mandala` |
| 48 | `neck_mon_shock_t1..t6` | Onda de Choque | 08. Cibermonge | `pendant centerpiece featuring a blazing straight golden tectonic fissure beam splitting a faceted crystal slab` |
| 49 | `neck_mon_doom_t1..t6` | Golpe de Colapso | 08. Cibermonge | `pendant centerpiece featuring a menacing violet-black pressure-wave palm seal with a glowing crimson countdown glyph` |
| 50 | `neck_mon_purif_t1..t6` | Descontaminar | 08. Cibermonge | `pendant centerpiece featuring a serene concentric ripple of pure radiant white light cleansing a lotus crystal` |
| 51 | `neck_mon_chakra_t1..t6` | Fluxo Interno | 08. Cibermonge | `pendant centerpiece featuring a blooming sacred lotus made of luminous gold and jade-emerald energy petals` |
| 52 | `neck_mon_rev_t1..t6` | Reanimar | 08. Cibermonge | `pendant centerpiece featuring a warm golden vital spark lightning-bolt awakening a glowing crystalline heartbeat core` |
| 53 | `neck_saq_steal_t1..t6` | Sifão & Extrair Itens | 12. Saqueador | `pendant centerpiece featuring a sleek silver magnetic grapple-hook coil pulling a glittering turquoise crystal shard` |
| 54 | `neck_saq_charm_t1..t6` | Sedução Neural | 12. Saqueador | `pendant centerpiece featuring hypnotic rose-pink and gold stardust spirals orbiting a heart-faceted crystal prism` |
| 55 | `neck_lum_cure_t1..t6` | Restaurar I–IV | 02. Luminar | `pendant centerpiece featuring a descending pillar of warm pearl-white and solar-gold healing light inside an astronomical circle` |
| 56 | `neck_lum_raise_t1..t6` | Ressuscitar Total | 02. Luminar | `pendant centerpiece featuring ethereal translucent wings of aurora light cradling a rising radiant sun-pearl` |
| 57 | `neck_lum_reraise_t1..t6` | Backup Vital | 02. Luminar | `pendant centerpiece featuring a luminous white-gold miniature star-phoenix perched atop a protective crystal ring` |
| 58 | `neck_lum_regen_t1..t6` | Nanoregeneração | 02. Luminar | `pendant centerpiece featuring floating luminous jade-gold starlight pollen motes spiraling around a clear crystal leaf` |
| 59 | `neck_lum_prot_t1..t6` | Campo Físico / Arcano | 02. Luminar | `pendant centerpiece featuring twin nested geometric domes of radiant solar gold and luminous silver-violet light` |
| 60 | `neck_lum_esuna_t1..t6` | Purgar | 02. Luminar | `pendant centerpiece featuring a pristine starburst of pure diamond-white light evaporating dark shadow wisps` |
| 61 | `neck_lum_holy_t1..t6` | Feixe Solar (Holy) | 02. Luminar | `pendant centerpiece featuring five miniature golden solar orbs converging into a blinding celestial beam centerpiece` |
| 62 | `neck_arc_fire_t1..t6` | Plasma I–IV | 15. Arcanista de Plasma | `pendant centerpiece featuring an unstable miniature blazing orange-white star core erupting inside an obsidian cage` |
| 63 | `neck_arc_thun_t1..t6` | Arco Voltaico I–IV | 15. Arcanista de Plasma | `pendant centerpiece featuring violent branching electric violet-cyan lightning bolts encased in a storm-crystal diamond` |
| 64 | `neck_arc_bliz_t1..t6` | Crio-Zero I–IV | 15. Arcanista de Plasma | `pendant centerpiece featuring razor-sharp geometric glacial snowflake stalagmites frozen inside clear ice-sapphire crystal` |
| 65 | `neck_arc_pois_t1..t6` | Radiação & Mutação | 15. Arcanista de Plasma | `pendant centerpiece featuring a glowing toxic-emerald and royal-purple chemical helix swirling inside a triangular bio-prism` |
| 66 | `neck_arc_death_t1..t6` | Desintegração | 15. Arcanista de Plasma | `pendant centerpiece featuring a miniature black-crimson vortex encircled by a razor-thin obsidian spectral scythe crescent` |
| 67 | `neck_arc_flare_t1..t6` | Fulgor Estelar (Flare) | 15. Arcanista de Plasma | `pendant centerpiece featuring a breathtaking blue-white nuclear star implosion core radiating sharp geometric light spikes` |
| 68 | `neck_psi_debuffs_t1..t6` | Cortes & Debuffs Psiônicos | 09. Psiônico | `pendant centerpiece featuring a mystical floating all-seeing indigo-magenta crystal eye radiating concentric psychic waves` |
| 69 | `neck_psi_drain_t1..t6` | Dreno de Éter & Sifão Vital | 09. Psiônico | `pendant centerpiece featuring intertwined glowing ruby-red and sapphire-blue siphon threads spiraling into a central black gem` |
| 70 | `neck_psi_faith_t1..t6` | Super-Sintonia / Corte | 09. Psiônico | `pendant centerpiece featuring a split Yin-Yang sacred star seal half radiant sky-blue and half matte obsidian-silver` |
| 71 | `neck_psi_petrify_t1..t6` | Cristalização | 09. Psiônico | `pendant centerpiece featuring jagged silver-blue fractured quartz crystal spikes encasing an immobile geometric core` |
| 72 | `neck_cro_haste_t1..t6` | Aceleração / Desaceleração | 10. Cronomante Estelar | `pendant centerpiece featuring an intricate golden miniature astrolabe with dual opposing gold and indigo planetary rings` |
| 73 | `neck_cro_stop_t1..t6` | Estase (Stop) | 10. Cronomante Estelar | `pendant centerpiece featuring a crystalline hourglass suspended mid-fall with glowing cyan sand particles frozen in space` |
| 74 | `neck_cro_grav_util_t1..t6` | Âncora / Antigrav / Espelho | 10. Cronomante Estelar | `pendant centerpiece featuring three floating prismatic crystal mirrors levitating around a miniature blue gravity well` |
| 75 | `neck_cro_quick_t1..t6` | Dobra Instantânea (Quick) | 10. Cronomante Estelar | `pendant centerpiece featuring a gleaming golden circular warp-portal ring emitting bright forward velocity light-streaks` |
| 76 | `neck_cro_grav_t1..t6` | Singularidade / Buraco Negro | 10. Cronomante Estelar | `pendant centerpiece featuring a pitch-black miniature event-horizon black hole ringed by a bent golden Einstein accretion halo` |
| 77 | `neck_cro_meteor_t1..t6` | Chuva de Meteoros | 10. Cronomante Estelar | `pendant centerpiece featuring three flaming purple-and-orange cosmic meteors raining across a deep starry crystal medallion` |
| 78 | `neck_ter_biomas_t1..t6` | 12 Ressonâncias de Bioma | 03. Terraformador | `pendant centerpiece featuring a faceted living crystal planetoid blending glowing emerald roots, molten magma veins, and azure water` |
| 79 | `neck_lan_jump_t1..t6` | Salto Orbital | 07. Lançador Orbital | `pendant centerpiece featuring a gleaming aerodynamic spearhead plunging downward through a luminous blue-white Mach sonic cone` |
| 80 | `neck_emi_rec_t1..t6` | Recrutar / Inspirar / Sintonizar | 05. Emissário | `pendant centerpiece featuring concentric golden-brass acoustic resonance wave rings emanating from a glowing crystal tuning fork` |
| 81 | `neck_emi_freq_t1..t6` | Frequência Neural | 05. Emissário | `pendant centerpiece featuring intersecting crimson and sapphire sonic waveform arcs vibrating across a polished crystal resonator` |
| 82 | `neck_inv_elem_t1..t6` | Invocações Elementais | 19. Invocador Cósmico | `pendant centerpiece featuring a radiant multi-elemental celestial portal archway glowing with fire, ice, lightning, and emerald starlight` |
| 83 | `neck_inv_sup_t1..t6` | Invocações de Suporte | 19. Invocador Cósmico | `pendant centerpiece featuring a protective halo of luminous white-cyan constellation wings embracing a floating prism core` |
| 84 | `neck_inv_ult_t1..t6` | Dragão de Nébulas / Ômega | 19. Invocador Cósmico | `pendant centerpiece featuring a majestic coiled constellation dragon forged from glowing golden-violet nebula stardust inside an eclipse ring` |
| 85 | `neck_ron_atk_t1..t6` | Descarga de Katana (Iaido) | 11. Ronin de Cristal | `pendant centerpiece featuring a sweeping luminous quartz-crystal katana crescent slash surrounded by floating crimson-cyan crystal petals` |
| 86 | `neck_ron_sup_t1..t6` | Murasame / Masamune | 11. Ronin de Cristal | `pendant centerpiece featuring a serene turquoise crystalline raindrop falling through a sacred golden-white samurai crest ring` |
| 87 | `neck_esp_throw_t1..t6` | Arremesso Tático | 18. Espectro de Fase | `pendant centerpiece featuring a razor-edged four-bladed neon cyan-violet plasma shuriken spinning inside a silver shadow-smoke ring` |
| 88 | `neck_sin_song_t1..t6` | Sinfonia Cósmica | 06. Sintetizador | `pendant centerpiece featuring a graceful miniature laser-harp frame strung with glowing golden-turquoise light strings and floating starlight notes` |
| 89 | `neck_tec_dance_t1..t6` | Dança da Entropia | 17. Tecelã de Néon | `pendant centerpiece featuring flowing holographic ribbons of luminous magenta, cyan, and indigo optical fiber twirling in a graceful spiral` |
| 90 | `neck_hol_mimic_t1..t6` | Espelhamento (Mimic) | 20. Holográfico | `pendant centerpiece featuring a translucent iridescent cyan holographic reflection prism duplicating a glowing geometric silhouette` |
| 91 | `neck_cav_sang_t1..t6` | Lâmina Sanguínea | 13. Cavaleiro do Vazio | `pendant centerpiece featuring an obsidian-black greatsword shard entwined with glowing ruby-crimson energy drain tendrils` |
| 92 | `neck_cav_abis_t1..t6` | Corte Abissal | 13. Cavaleiro do Vazio | `pendant centerpiece featuring a dark violet-black abyssal blade slicing through floating sapphire-blue ether sparks` |
| 93 | `neck_cav_rupt_t1..t6` | Ruptura | 13. Cavaleiro do Vazio | `pendant centerpiece featuring a jagged X-shaped crimson lightning cross locking a fractured obsidian crystal core` |
| 94 | `neck_cav_onda_t1..t6` | Onda de Matéria Escura | 13. Cavaleiro do Vazio | `pendant centerpiece featuring a surging dark-matter obsidian flame wave edged with incandescent violet-crimson fire` |
| 95 | `neck_cav_colap_t1..t6` | Colapso Gravitacional | 13. Cavaleiro do Vazio | `pendant centerpiece featuring a devouring sphere of pure void dark-matter surrounded by collapsing purple-crimson gravitational rings` |

---

### GRUPO E — 22 Habilidades Exclusivas dos 9 Heróis Lendários (`AetherChroniclesCatalog.AllLegendaries`)

| # | Códigos (`t=1..6`) | Habilidade Lendária (PT-BR) | Herói Lendário | Núcleo Exclusivo do Prompt Positivo (`pendant centerpiece featuring...`) |
| :-: | :--- | :--- | :--- | :--- |
| 96 | `neck_leg_pal_stasis_t1..t6` | Julgamento de Estase | L1. Angelica Solis | `pendant centerpiece featuring five crystalline golden-ice judgment pillars standing in sacred symmetry inside a feathered solar halo` |
| 97 | `neck_leg_pal_split_t1..t6` | Fenda Sísmica | L1. Angelica Solis | `pendant centerpiece featuring a blazing royal-blue and solar-gold tectonic light fissure splitting an angelic shield crest` |
| 98 | `neck_leg_pal_crush_t1..t6` | Corte Aniquilador | L1. Angelica Solis | `pendant centerpiece featuring twin incandescent white-gold cross-beams slicing through a blazing solar ring` |
| 99 | `neck_leg_pal_light_t1..t6` | Estocada do Relâmpago | L1. Angelica Solis | `pendant centerpiece featuring a descending celestial sword forged of pure golden lightning striking a sapphire seal` |
| 100 | `neck_leg_pal_nova_t1..t6` | Supernova Sagrada | L1. Angelica Solis | `pendant centerpiece featuring five aligned radiant white-gold mini-supernovas blazing along a feathered angelic blade` |
| 101 | `neck_leg_orl_all_t1..t6` | Arte Suprema da Lâmina | L2. Valerius Korr | `pendant centerpiece featuring a sovereign winged golden-white star-sword crackling with silver thunder and controlled dark-void lightning` |
| 102 | `neck_leg_mus_leg_t1..t6` | Disparo nos Propulsores | L3. Dante Ferros | `pendant centerpiece featuring a red precision sniper laser lock snapping a heavy violet gravitational clamp onto a target ring` |
| 103 | `neck_leg_mus_arm_t1..t6` | Disparo nos Atuadores | L3. Dante Ferros | `pendant centerpiece featuring a crisp ballistic energy dart sparking bright orange paralyzing arcs across a mechanical crosshair` |
| 104 | `neck_leg_mus_seal_t1..t6` | Selo Purificador | L3. Dante Ferros | `pendant centerpiece featuring a gleaming solar-silver precision round exploding into a sacred white hexagonal sealing rune` |
| 105 | `neck_leg_beo_cuts_t1..t6` | Cortes Neurais | L4. Lucien Vey | `pendant centerpiece featuring a slender emerald-and-indigo psychic rapier edge weaving misty violet neural filaments` |
| 106 | `neck_leg_beo_shock_t1..t6` | Impacto de Choque | L4. Lucien Vey | `pendant centerpiece featuring a surging crimson-red kinetic laser lance erupting from a cracked dark-graphite heart gem` |
| 107 | `neck_leg_beo_dispel_t1..t6` | Purificação Total | L4. Lucien Vey | `pendant centerpiece featuring a piercing silver-white light thrust shattering a translucent glass barrier into glittering shards` |
| 108 | `neck_leg_rei_breath_t1..t6` | Sopro Crio / Solar / Voltaico | L5. Nyra Astria | `pendant centerpiece featuring iridescent dragon wings breathing a tri-colored cone of solar fire, glacial ice, and golden lightning` |
| 109 | `neck_leg_rei_bond_t1..t6` | Vínculo / Despertar Ancestral | L5. Nyra Astria | `pendant centerpiece featuring a glowing golden dragon-eye crystal encircled by an ancestral crown of living amber-emerald flames` |
| 110 | `neck_leg_rei_holy_t1..t6` | Julgamento Estelar | L5. Nyra Astria | `pendant centerpiece featuring a breathtaking shower of glowing golden shooting stars cascading across an iridescent draconic medallion` |
| 111 | `neck_leg_mel_crush_t1..t6` | Corte Desmontador | L6. Rhea Voss | `pendant centerpiece featuring a crimson-gold resonance shockwave shattering heavy dark-titanium armor plates into glowing fragments` |
| 112 | `neck_leg_cld_braver_t1..t6` | Corte Valente / Cruzado | L7. Kieran Ashvale | `pendant centerpiece featuring a bold turquoise-cyan dimensional blade arc cleaving cleanly across a glowing fractured space-time ring` |
| 113 | `neck_leg_cld_ult_t1..t6` | Onicorte / Chuva de Cometas | L7. Kieran Ashvale | `pendant centerpiece featuring a whirlwind of intersecting blinding cyan-gold omni-slash light streaks exploding around a turquoise materia orb` |
| 114 | `neck_leg_gem_storm_t1..t6` | Tempestades da Anomalia | L8. Selene & Noxian | `pendant centerpiece featuring a dual-polarity celestial astrolabe sphere half radiant sky-gold aurora and half swirling deep violet-black antimatter` |
| 115 | `neck_leg_bal_plunder_t1..t6` | Pilhagem Completa | L9. Darian Locke | `pendant centerpiece featuring a gleaming golden celestial compass hook seizing a radiant multifaceted star-gem` |
| 116 | `neck_leg_bal_snipe_t1..t6` | Tiro Balístico Corsário | L9. Darian Locke | `pendant centerpiece featuring an ornate brass-gold nautical scope crosshair framing a blazing blue-gold cosmic bullet streak` |
| 117 | `neck_leg_bal_barrage_t1..t6` | Rajada Orbital (Barrage) | L9. Darian Locke | `pendant centerpiece featuring four parallel blue-and-gold plasma trajectories converging into a dramatic starburst detonation` |

---

## 5. Resumo Rápido Para Upload no Projeto Unity

1. **Formato recomendado:** PNG `512×512` (ou `1024×1024`), fundo branco puro `#FFFFFF` (removemos o fundo automaticamente em lote para transparência RGBA igual fizemos nos 108 ícones 2D!).
2. **Nomeação exata dos arquivos:**
   - Exemplo: `neck_skill_flare_burst_t1.png` até `neck_skill_flare_burst_t6.png`
   - Exemplo: `neck_ora_rollback_t1.png` até `neck_ora_rollback_t6.png`
   - Exemplo: `neck_leg_pal_nova_t1.png` até `neck_leg_pal_nova_t6.png`
3. **Destino na Unity:** `Game/Assets/Resources/Textures/UI/Items/Amulets/` — **`SplitCharacterModalPanel.cs`** e **`TieredGearAndJewelrySystem.cs`** já estão 100% configurados para ler esse diretório automaticamente!
