# PLANET DISCOVER — Crônicas do Éter Partido
# DOC 1: PROMPTS DE IMAGENS AAA PARA GOOGLE FLOW (IMAGEN)

> **Direção de Arte Oficial:** *"Reciclagem Futurista com Elegância AAA"* — Fusão de alta-costura sci-fi, relíquias arcanas e engenharia estelar recondicionada.
> **Paleta Mestre:** Titânio Branco-Pérola Acetinado (`#E6F0FA`) + Ouro Solar / Bio-Ouro Metálico (`#F5C747`) + Gunmetal / Obsidiana Anodizada (`#1A2230`) + Vidro Blindado Safira (`#1478CC`) + Tecno-Cristal Ciano Calibrado (`#1AF0FF`) + Basalto com veios cristalinos.
> **Como usar:** Copie o **Prompt Positivo** (em inglês, otimizado para máxima fidelidade no Flow) e cole o **Prompt Negativo** no campo de *Negative Prompt* (ou no final como `Avoid: ...` caso o modo atual não tenha campo separado).

---

## REGRAS DE EXPORTAÇÃO & PASTA DE ENTREGA

Salve as imagens geradas em `D:\Planet Discover\FlowAssets\Images\` usando o **Nome de Arquivo** indicado em cada item para importação automática no Unity / Blender:
- **Retratos (9 Lendários):** Aspect Ratio `3:4` (ou `1:1`), PNG/JPG alta resolução.
- **Cartas dos 22 Arcanos:** Aspect Ratio `2:3` (formato carta de Tarô).
- **Turnarounds 3D (para Blender):** Aspect Ratio `16:9` (Frente, Lado e Costas na mesma prancha).
- **Texturas PBR Seamless:** Aspect Ratio `1:1` (serão convertidas para 1024×1024 Albedo + 512×512 Normal Map).

---

## NEGATIVE PROMPT MASTER (BASE GLOBAL PARA TODAS AS IMAGENS)

Use este bloco como base em **todas** as gerações de imagem (somado aos negativos específicos de cada bloco):

```text
blurry, low resolution, pixelated, 16-bit, voxel, muddy textures, dirty slum, trash heap, rusty junkyard mess, oversaturated neon blowout, blinding white bloom, deformed anatomy, extra fingers, missing fingers, asymmetric eyes, crossed eyes, bad hands, watermark, signature, text overlay, UI frame, cropped head, plastic cheap toy look, flat lighting, anime chibi, cartoon cel-shading
```

---

## BLOCO 1 — TURNAROUNDS 3D PARA MODELAGEM NO BLENDER (16:9)

### 1.1 Protagonista Principal — Divindade Alienígena (Castlevania + Van Helsing Cyberpunk)
- **Arquivo:** `turnaround_hero_protagonist.png` | **Proporção:** `16:9`
- **Prompt Positivo:**
```text
AAA game character model sheet turnaround, three full-body orthographic views side by side (front view, side profile view, back view) in clean A-pose on a neutral dark slate studio background. Transcendental mythical alien deity protagonist, serene symmetrical noble face, realistic anatomical third eye centered on the forehead with spherical orb, delicate eyelids, crisp white eyeliner accents and subtle glowing mystical blue facial markings. Wearing a sculpted cosmic futuristic headdress molded smoothly along the forehead like woven pearl-white titanium and solar-gold fabric with radiant cyan crystal feathers, NO black dangling side tassels. Multi-material Castlevania-meets-Cyberpunk aristocratic armor crafted from satin pearl-white titanium plates, anodized obsidian gunmetal under-mesh, solar gold filigree trims, sapphire armored glass accents, and calibrated cyan techno-crystal core. Tattered flowing dark mantle featuring an embossed radiant Solar Gold diamond symbol (♦) on the back. High-tailored Van Helsing cyberpunk trousers and tall armored knee-high tactical boots with gold buckles and subtle cyan micro-vents. Unreal Engine 5 cinematic PBR material fidelity, studio rim lighting, ultra-crisp fabric weave and brushed metal micro-scratches, 8k concept sheet.
```
- **Prompt Negativo:**
```text
black dangling side tassels on headdress, hanging ear ornaments, grotesque alien monster face, horror gore, dirty rags, messy rust, dynamic action pose, perspective distortion, cropped feet, cropped head, text labels, watermark, blurry, overexposed bloom, anime proportions, extra limbs
```

### 1.2 Armadura Icônica — Cavaleiro do Vazio (Dark Knight — Arcano XIII)
- **Arquivo:** `turnaround_class_cavaleiro_vazio.png` | **Proporção:** `16:9`
- **Prompt Positivo:**
```text
AAA game character turnaround sheet (front, side, back) in clean A-pose, dark slate studio backdrop. Void Knight (Cavaleiro do Vazio), elite futuristic dark paladin clad in sculpted cosmic obsidian armor with fine brushed gunmetal bevels, deep crimson and dark violet energy fissures running along pauldrons and cuirass, restrained gravitational dark smoke wisps rising subtly from collar vents, wielding a sleek obsidian-and-crimson void greatsword shown separately at right. Elegant high-fashion dark sci-fi silhouette, Final Fantasy Tactics meets high-end AAA Unreal Engine 5 PBR rendering, crisp metallic specular highlights, museum-grade armor joints.
```
- **Prompt Negativo:**
```text
messy spikes, World of Warcraft oversized cartoonish pauldrons, dirty rust, blurry smoke obscuring armor, action pose, cropped limbs, text, watermark, overexposed neon pink
```

### 1.3 Armadura Icônica — Ronin de Cristal (Samurai — Arcano XI)
- **Arquivo:** `turnaround_class_ronin_cristal.png` | **Proporção:** `16:9`
- **Prompt Positivo:**
```text
AAA game character turnaround sheet (front, side, back) in clean A-pose, dark slate studio backdrop. Crystal Ronin (Ronin de Cristal), futuristic sci-fi samurai wearing lacquered pearl-white and deep-indigo titanium laminar armor inlaid with translucent faceted cyan-quartz crystal plates and solar-gold cords. Sleek armored hakama trousers, high-tech armored tabi boots, holding a luminous resonant crystal katana with solar-gold tsuba. Ultra-detailed PBR lacquer, faceted crystal refraction, clean studio three-point lighting, 8k game production art.
```
- **Prompt Negativo:**
```text
historical muddy cloth, cartoon anime style, glowing white bloom hiding details, messy cluttered straps, action pose, cropped feet, text, watermark
```

---

## BLOCO 2 — RETRATOS AAA DOS 9 HERÓIS LENDÁRIOS (3:4)

> **Uso no jogo:** Ficha do Personagem (`C`), retratos de diálogo do Modo História e barra de turnos CT.

### 2.1 Paladina Solar (Base: Agrias — Holy Knight)
- **Arquivo:** `portrait_leg_paladina_solar.png` | **Proporção:** `3:4`
- **Prompt Positivo:**
```text
AAA tactical RPG character portrait, upper body three-quarter view, dramatic cinematic lighting against a subtle dark indigo cosmic temple backdrop. Solar Paladin (Paladina Solar), noble female commander of the Order of Dawn, braided golden-blonde hair, resolute serene expression. Wearing immaculate pearl-white titanium and royal-sapphire futuristic knight plate armor with solar-gold filigree, flowing royal blue mantle, resting a radiant white-star energy greatsword over her shoulder with faint golden crystal motes floating in the air. Unreal Engine 5 photorealistic painted concept art, refined metallic sheen, crisp rim light, 8k masterpiece.
```
- **Prompt Negativo:**
```text
sexualized armor, bikini armor, cartoon anime face, messy hair covering eyes, blinding lens flare, dirty rusted metal, text, frame border, watermark
```

### 2.2 Grão-Arquiteto da Lâmina (Base: Orlandeau — Sword Saint)
- **Arquivo:** `portrait_leg_grao_arquiteto.png` | **Proporção:** `3:4`
- **Prompt Positivo:**
```text
AAA tactical RPG character portrait, upper body three-quarter view, dramatic dark storm-lit cosmic citadel background. Grand Archon of the Blade (Grão-Arquiteto da Lâmina), legendary seasoned silver-bearded veteran general with piercing wise eyes and weathered dignity. Wearing a majestic long mantle of brushed gunmetal steel and aged solar gold over sleek futuristic battle-plate, subtle white lightning arcs and controlled dark-matter wisps curling gently along his ancient relic blade. Masterpiece AAA painted realism, chiaroscuro rim lighting, rich fabric and brushed metal textures, 8k.
```
- **Prompt Negativo:**
```text
young boyish face, cartoonish beard, generic wizard hat, oversaturated lightning hiding face, blurry, text, watermark, frame border
```

### 2.3 Engenheiro Balístico (Base: Mustadio — Machinist)
- **Arquivo:** `portrait_leg_engenheiro_balistico.png` | **Proporção:** `3:4`
- **Prompt Positivo:**
```text
AAA tactical RPG character portrait, upper body three-quarter view, atmospheric warm-and-cyan futuristic workshop backdrop. Ballistic Engineer (Engenheiro Balístico), sharp-eyed charismatic young technician-sharpshooter with windswept dark hair, wearing precision brass-and-titanium targeting goggles with a subtle glowing cyan optical lens resting on his forehead, tailored obsidian-and-cedar tactical coat with solar-gold clockwork fasteners, holding a restored high-precision pre-Collapse pulse rifle with a fine red laser sight dot. Refined dieselpunk-meets-sleek-sci-fi AAA art, crisp PBR textures, 8k.
```
- **Prompt Negativo:**
```text
greasy dirty face, messy junkyard trash, steampunk cartoonish giant gears, broken gun, blurry, text, watermark, anime chibi
```

### 2.4 Inquisidor Psiônico (Base: Beowulf — Templar)
- **Arquivo:** `portrait_leg_inquisidor_psionico.png` | **Proporção:** `3:4`
- **Prompt Positivo:**
```text
AAA tactical RPG character portrait, upper body three-quarter view, moody obsidian sanctuary background. Psionic Inquisitor (Inquisidor Psiônico), stoic aristocratic anomaly hunter with sharp features and intense violet-tinted eyes. Wearing tailored dark graphite and deep-indigo futuristic templar armor with a flowing crimson-wine cape, gripping a sleek runic-steel sword emitting controlled translucent violet psychic mist and faint geometric mental waves. High-end AAA RPG concept painting, dramatic rim lighting, 8k.
```
- **Prompt Negativo:**
```text
evil zombie monster, oversaturated neon purple glow, messy cloak, deformed sword hilt, cartoon style, text, watermark
```

### 2.5 Híbrida Dracônica (Base: Reis — Dragonkin)
- **Arquivo:** `portrait_leg_hibrida_draconica.png` | **Proporção:** `3:4`
- **Prompt Positivo:**
```text
AAA tactical RPG character portrait, upper body three-quarter view, starry nebula ruins background. Draconic Hybrid (Híbrida Dracônica), regal ethereal woman with luminous golden reptilian eyes, delicate iridescent pearl-and-gold dragon scales seamlessly blending along her forearms, collarbone, and temples, wearing a celestial pearl-white and solar-gold woven tunic with an ornate starlight diadem, faint translucent golden-cyan ethereal dragon wings shimmering softly behind her shoulders. AAA fantasy-sci-fi concept art, luminous subsurface scattering, 8k.
```
- **Prompt Negativo:**
```text
ugly scaly monster face, furry costume, cheap cosplay wings, overly revealing outfit, blurry, cartoon anime, text, watermark
```

### 2.6 Quebradora de Sistemas (Base: Meliadoul — Divine Knight)
- **Arquivo:** `portrait_leg_quebradora_sistemas.png` | **Proporção:** `3:4`
- **Prompt Positivo:**
```text
AAA tactical RPG character portrait, upper body three-quarter view, dark metallic cathedral backdrop. Systems Breaker (Quebradora de Sistemas), fierce noble female templar-engineer with sharp determined gaze and dark hair pulled back cleanly. Wearing razor-sharp crimson-burgundy and polished silver-titanium futuristic plate armor with precision mechanical resonance conduits, holding a relic blade pulsing with subtle crimson-gold shockwave harmonics. Ultra-crisp AAA PBR metal reflections, dramatic key light, 8k.
```
- **Prompt Negativo:**
```text
bulky clumsy armor, rusty scraps, cartoon anime face, messy background clutter, blurry, text, watermark
```

### 2.7 Mercenário Dimensional (Base: Cloud — Soldier)
- **Arquivo:** `portrait_leg_mercenario_dimensional.png` | **Proporção:** `3:4`
- **Prompt Positivo:**
```text
AAA tactical RPG character portrait, upper body three-quarter view, dramatic shattered-ether night sky backdrop. Dimensional Mercenary (Mercenário Dimensional), brooding agile futuristic swordsman with spiky golden hair and striking luminous emerald-cyan eyes, wearing a sleek dark anodized-obsidian sleeveless combat vest with a single heavy brushed-titanium pauldron bolted to the left shoulder. Resting a colossal high-tech broadsword over his shoulder with two glowing turquoise-emerald Materia crystal spheres slotted into the blade core, faint turquoise energy sparks drifting off the edge. AAA Unreal Engine 5 cinematic realism, 8k.
```
- **Prompt Negativo:**
```text
copyrighted logo, cheap cosplay wig, cartoon cel-shading, bent sword, extra fingers, overexposed green glare, text, watermark
```

### 2.8 Gêmeos da Anomalia (Base: Rapha & Marach — Skyseer & Netherseer)
- **Arquivo:** `portrait_leg_gemeos_anomalia.png` | **Proporção:** `3:4`
- **Prompt Positivo:**
```text
AAA tactical RPG dual character portrait, upper body composition back-to-back in dramatic yin-yang lighting against a split aurora-and-void sky. Anomaly Twins (Gêmeos da Anomalia): on the left, the Skyseer sister in luminous pearl-white and celestial-gold futuristic mystic robes with soft blue-gold aurora light and serene eyes; on the right, the Netherseer brother in sleek obsidian-black and deep-violet garments with restrained dark-void energy wisps and intense gaze. Balanced AAA painterly realism, sharp fabric and crystal details, 8k.
```
- **Prompt Negativo:**
```text
merged limbs, deformed faces, cluttered busy background, oversaturated neon, cartoon style, text, watermark
```

### 2.9 Corsário Estelar (Base: Balthier — Sky Pirate)
- **Arquivo:** `portrait_leg_corsario_estelar.png` | **Proporção:** `3:4`
- **Prompt Positivo:**
```text
AAA tactical RPG character portrait, upper body three-quarter view, sunlit high-altitude solar-sail airship deck backdrop. Star Corsair (Corsário Estelar), suave charismatic sky-pirate captain with confident smirk and groomed chestnut hair, wearing an aristocratic tailored dark-leather and pearl-white technical vest adorned with polished solar-gold brass buckles, celestial navigation rings on his fingers, holding an ornate gold-and-gunmetal high-velocity pulse rifle over his shoulder with faint blue-gold spark trails. AAA cinematic concept art, warm golden hour rim light, 8k.
```
- **Prompt Negativo:**
```text
cliche pirate eyepatch, wooden peg leg, dirty ragged clothes, cartoon face, deformed gun barrel, text, watermark
```

---

## BLOCO 3 — CARTAS DOS 22 ARCANOS (TARÔ CÓSMICO FUTURISTA — 2:3)

> **Uso no jogo:** Menu de Troca de Classes/Jobs e Codex dos 22 Arcanos.
> **Estilo unificado:** Todas as 22 cartas compartilham a mesma linguagem de **Tarô Sci-Fi AAA**: moldura sutil de Ouro Solar e Titânio sobre fundo de Obsidiana Cósmica com constelações finas e o Arquétipo central em destaque (**SEM texto na imagem** — o nome e número romano serão renderizados nítidos pelo Unity para suportar os 7 idiomas!).

**Sufixo Padrão de Estilo (já incluído em cada prompt abaixo):**
`AAA futuristic cosmic tarot illustration, vertical 2:3 composition, sleek Pearl-White Titanium, Solar Gold filigree, Anodized Obsidian, and calibrated Cyan Techno-Crystal aesthetic, dramatic museum-grade painterly 3D concept art, NO text, NO numbers, NO letters.`

| # | Classe (Arcano) | Arquivo | Prompt Positivo Completo |
| :-: | :--- | :--- | :--- |
| 0 | **Sucateiro** *(O Louco)* | `arcana_00_sucateiro.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. A lone resourceful futuristic wanderer standing fearlessly at the edge of a shattered crystal cliff overlooking bioluminescent ruins, wearing tailored recycled technical leather and brushed titanium gear, holding an improvised glowing vibro-blade and a floating cyan ether spark, warm mechanical sparks rising from boots, pearl-white and solar-gold accents against deep obsidian sky.` |
| I | **Bio-Alquimista** *(O Mago)* | `arcana_01_bio_alquimista.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. An elegant sci-fi bio-alchemist in pearl-white and obsidian lab-coat with solar-gold trim, raising a luminous emerald-and-cyan tempered glass phial above a floating holographic molecular transmutation circle, surrounded by glowing botanical crystals and delicate swirling chemical vapor, dramatic studio lighting.` |
| II | **Luminar** *(A Sacerdotisa)* | `arcana_02_luminar.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. A serene celestial priestess clad in flowing pearl-white robes woven with solar-gold thread and sapphire crystal ornaments, holding a radiant starlight staff between two obsidian pillars, volumetric golden god rays and luminous feathers descending softly from a halo of delicate astronomical rings.` |
| III | **Terraformador** *(A Imperatriz)* | `arcana_03_terraformador.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. A regal futuristic geomancer standing barefoot on floating mossy crystal slabs above a glowing bioluminescent river, wearing pearl-titanium and emerald-accented armor, commanding blossoming amethyst crystals, glowing vines, molten gold magma veins, and floating luminous pollen in harmonious elemental balance.` |
| IV | **Vanguarda** *(O Imperador)* | `arcana_04_vanguarda.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. An immovable futuristic heavy knight seated/standing before a geometric fortress gate, clad in sculpted brushed gunmetal and pearl-white meteorite exo-armor with solar-gold crest emblems, gripping a colossal deflector shield and glowing energy greatsword planted into cracked basalt stone.` |
| V | **Emissário** *(O Hierofante)* | `arcana_05_emissario.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. A dignified diplomatic mystic in a long obsidian-and-gold high-collar coat featuring a glowing brass-and-crystal acoustic resonator collar, holding a sleek pulse rifle in one hand while projecting translucent golden harmonic sound-wave rings and runic light seals into the air.` |
| VI | **Sintetizador** *(Os Enamorados)* | `arcana_06_sintetizador.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. A charismatic futuristic male bard in pearl-white and turquoise-gold attire strumming an ornate hovering laser harp with radiant golden-amber light strings, luminous musical staves and warm harmonic light ribbons flowing upward under twin glowing celestial moons.` |
| VII | **Lançador Orbital** *(O Carro)* | `arcana_07_lancador_orbital.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. An aerodynamic futuristic dragoon knight in scaled aerospace-titanium and sapphire armor diving from the upper atmosphere, dorsal blue-white plasma thrusters blazing with a crisp white Mach shockwave cone around a thruster-lance aimed straight downward.` |
| VIII | **Cibermonge** *(A Força)* | `arcana_08_cibermonge.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. A composed cybernetic martial artist in sleek obsidian and solar-gold monastic wraps with precision bronze-gold hydraulic forearm pistons, channeling a calm blazing amber-gold chi sphere between open palms, subtle air pressure ripples and dust lifting off the ground.` |
| IX | **Psiônico** *(O Eremita)* | `arcana_09_psionico.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. A solitary futuristic mystic cloaked in deep indigo and obsidian-silver vestments standing inside an obsidian crystal cavern, holding up a luminous resonance staff that manifests a glowing translucent violet psychic eye and floating ancient light runes in the mist.` |
| X | **Cronomante Estelar** *(A Roda da Fortuna)* | `arcana_10_cronomante.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. A majestic time-mage in midnight-blue and solar-gold robes standing at the center of a giant rotating golden-bronze celestial astrolabe and orbital planetary rings, subtle Einstein gravitational lensing bending starlight around miniature glowing meteors.` |
| XI | **Ronin de Cristal** *(A Justiça)* | `arcana_11_ronin_cristal.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. A poised futuristic samurai in lacquered pearl-white and indigo titanium armor inlaid with glowing cyan-quartz plates, unsheathing a resonant crystal katana in a crisp luminous horizontal arc surrounded by suspended faceted crystal petals.` |
| XII | **Saqueador** *(O Enforcado)* | `arcana_12_saqueador.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. An agile futuristic rogue suspended effortlessly upside-down from a sleek silver electromagnetic grapple cable amidst towering neon-lit metallic ruins, wearing a stylish dark tattered mantle with subtle cyan trim, spinning a gleaming vibro-dagger.` |
| XIII | **Cavaleiro do Vazio** *(A Morte)* | `arcana_13_cavaleiro_vazio.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. A towering dark paladin in sculpted cosmic obsidian armor split by glowing crimson and deep-violet energy fissures, black gravitational smoke drifting from pauldrons, gripping an obsidian void-blade crackling with dark crimson lightning against an eclipsed star.` |
| XIV | **Oráculo Quântico** *(A Temperança)* | `arcana_14_oraculo_quantico.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. A transcendent futuristic scholar in pearl-white and gold ceremonial attire surrounded by floating luminous grimoire pages, golden Fibonacci spirals, translucent Platonic polyhedra, and fine precision light beams balancing cyan plasma and golden starlight.` |
| XV | **Arcanista de Plasma** *(O Diabo)* | `arcana_15_arcanista_plasma.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. An intense futuristic elemental mage in obsidian and molten-gold conductor robes wielding a glowing plasma rod, conjuring swirling solar fire, jagged electric blue lightning, and razor-sharp cosmic ice shards in dramatic high-contrast chiaroscuro.` |
| XVI | **Atirador de Fótons** *(A Torre)* | `arcana_16_atirador_fotons.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. A sharp-eyed futuristic sentinel perched atop a crystalline orbital spire amidst storm clouds, drawing a sleek pearl-titanium photon bow with glowing white-cyan optical focusing rings converging around a razor-sharp arrow of concentrated starlight.` |
| XVII | **Tecelã de Néon** *(A Estrela)* | `arcana_17_tecela_neon.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. A graceful futuristic female dancer in sleek obsidian and iridescent attire twirling long luminous fiber-optic veils glowing in magenta, cyan, and deep indigo, tracing constellation spirals across a starry bioluminescent night sky.` |
| XVIII | **Espectro de Fase** *(A Lua)* | `arcana_18_espectro_fase.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. A sleek midnight-blue and lunar-silver sci-fi ninja emerging silently from a dimensional shadow rift under a giant glowing crescent moon, wielding twin phase-blades leaving crisp cyan and violet light trails.` |
| XIX | **Invocador Cósmico** *(O Sol)* | `arcana_19_invocador_cosmico.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. A radiant futuristic summoner in solar-gold and pearl-white vestments with arms raised beneath a colossal golden celestial portal opening in the sky, revealing the majestic silhouette of a starry nebula dragon made of living constellations and volumetric light.` |
| XX | **Holográfico** *(O Julgamento)* | `arcana_20_holografico.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. A luminous humanoid being composed entirely of structured translucent cyan-iridescent holographic light, crisp Fresnel rim glow, delicate geometric wireframe echoes and subtle prismatic scanlines mirroring floating spectral weapons in mid-air.` |
| XXI | **Núcleo Primordial** *(O Mundo)* | `arcana_21_nucleo_primordial.png` | `AAA futuristic cosmic tarot illustration, 2:3 vertical, NO text or numbers. A transcendent armored champion in immaculate pearl-white and astral-gold plate with a serene prismatic aurora core glowing in the chest, framed by a grand circular laurel of orbiting planets, crystal shards, and balanced cosmic light.` |

- **Prompt Negativo para todas as 22 Cartas:**
```text
text, letters, roman numerals, typography, card title, numbers, ugly border frame, blurry, messy clutter, muddy brown slum, cheap clip-art, deformed hands, extra fingers, watermark, signature, overexposed white bloom
```

---

## BLOCO 4 — TEXTURAS PBR SEAMLESS (1:1) & SKYBOXES CÓSMICAS (16:9)

### 4.1 Textura Seamless — Chão de Ruína Cristalina Bioluminescente
- **Arquivo:** `tex_pbr_ether_ruin_floor.png` | **Proporção:** `1:1`
- **Prompt Positivo:**
```text
Seamless tileable top-down PBR albedo texture, flat even studio lighting with zero harsh shadows. Ancient futuristic basalt stone plaza tiles inlaid with subtle weathered solar-gold trim lines and delicate glowing cyan-turquoise crystal veins growing cleanly through fine seams. Clean AAA stylized realism, crisp micro-detail, 100% orthographic flat view, ready for Unity 3D terrain tiling.
```
- **Prompt Negativo:**
```text
perspective angle, 3D horizon, cast shadows, blurry edges, non-tileable border, dirty trash, muddy mess, text, watermark, pixel art
```

### 4.2 Textura Seamless — Titânio Branco-Pérola Arquitetônico (Prédios & Naves)
- **Arquivo:** `tex_pbr_pearl_titanium_hull.png` | **Proporção:** `1:1`
- **Prompt Positivo:**
```text
Seamless tileable flat orthographic PBR albedo texture, even neutral lighting. Sleek futuristic satin pearl-white aerospace titanium architectural paneling with ultra-clean geometric bevel seams, subtle brushed metal grain, tiny precision recessed solar-gold fasteners and hairline anodized gunmetal grooves. Luxury AAA sci-fi elegance, zero rust, zero grime.
```
- **Prompt Negativo:**
```text
rust, dirt, grime, battle damage holes, perspective view, directional shadows, text, decals, numbers, blurry, watermark
```

### 4.3 Skybox Cósmica — Céu da Convergência (Nebulosa Safira & Ouro)
- **Arquivo:** `skybox_convergence_nebula.png` | **Proporção:** `16:9`
- **Prompt Positivo:**
```text
Ultra-wide panoramic 360-style deep cosmic sky environment, breathtaking sci-fi nebula in deep midnight sapphire, calibrated luminous cyan stardust ribbons, subtle solar-gold cosmic dust clouds, two distant ringed alien moons, and faint shattered orbital ring silhouettes high in the stratosphere. Crisp AAA Unreal Engine 5 space skybox art, zero foreground objects, 8k.
```
- **Prompt Negativo:**
```text
ground, mountains, trees, buildings, spaceships in foreground, lens flare blowout, blurry low-res stars, text, watermark
```
