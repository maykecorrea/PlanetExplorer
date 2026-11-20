# PLANET DISCOVER — PROMPTS AAA DE MAPAS & CENÁRIOS (FLOW → 3D `.glb`)

> **Regra de Ouro (1 imagem vs. várias por mapa):**
> - **Arena de Combate Tático (estilo Final Fantasy Tactics):** **1 imagem isométrica `1:1`** de uma ilha/plataforma flutuante limpa vira **1 `.glb` completo** super bonito!
> - **Mapa Aberto de Exploração 360º (onde o herói anda de perto):** **NÃO use 1 imagem do mapa inteiro** (a textura 3D estica e borra no chão). Use o **Kit Modular de 4 peças por planeta** (`1 Chão Seamless Top-Down` + `1 Monumento Central .glb` + `1 Flora/Árvore .glb` + `1 Ruína/Obelisco .glb`) — assim o Unity instancia com nitidez AAA, colisão exata e FPS alto no WebGL!

---

## REGRAS PRO FLOW GERAR IMAGENS PERFEITAS PRO 3D (`.glb`)

1. **Proporção:** sempre **`1:1`** (quadrada) para arenas isométricas e props 3D.
2. **Ângulo de câmera:** **`isometric 3/4 view (35-45 degrees elevation)`** — mostra topo, frente e laterais ao mesmo tempo pro gerador 3D não "chutar" a parte de trás.
3. **Fundo:** **`solid neutral dark slate studio background, NO sky, NO clouds, NO horizon`** — se tiver céu/nuvem na imagem, o gerador 3D transforma as nuvens em pedras flutuantes coladas no mapa!
4. **Sem personagens e sem fumaça:** **`ZERO characters, ZERO people, ZERO monsters, ZERO fog, ZERO floating particles`**.
5. **Iluminação:** **`even neutral studio daylight, soft ambient occlusion, NO harsh black shadows`** — sombra preta forte vira buraco na malha 3D.

---

## NEGATIVE PROMPT MASTER PARA MAPAS & CENÁRIOS 3D (USE EM TODOS)

```text
characters, people, soldiers, animals, monsters, text, UI, labels, grid lines, sky, clouds, horizon, sunset glare, lens flare, fog, mist, smoke, floating dust particles, water reflections with sky, harsh black shadows, night darkness, blurry, low poly, minecraft voxels, modern concrete city, dirty junkyard trash, cropped edges, cut off corners, watermark
```

---

## BLOCO 1 — 6 ARENAS TÁTICAS 3D (1 IMAGEM `1:1` → 1 `.glb` COMPLETO · ESTILO FFT CÓSMICO-MÁGICO)

### 1. Terra Nova — Santuário da Floresta-Ruína Bioluminescente (`map_arena_terra_nova.glb`)
```text
AAA isometric 3D tactical RPG battle arena diorama, single square floating island platform viewed from 40-degree 3/4 isometric angle, centered cleanly with generous margin on a solid neutral dark slate studio background, even soft studio lighting for 3D model generation. Original cosmic-magical sci-fi sanctuary ruins of Terra Nova: terraced ancient pearl-white titanium and mossy basalt stone plaza steps inlaid with delicate solar-gold geometric runes and glowing cyan-turquoise crystal veins. Two symmetrical sculpted alien-cathedral broken archways on the back edges, three stylized bioluminescent celestial trees with pale silver-ivory trunks and lush emerald-cyan glowing canopies positioned neatly on the outer corners (leaving the central stepped battlefield completely open and walkable), a shallow glowing sapphire-teal energy spring pool carved cleanly into one side terrace, carved stone-and-gold low cover pillars. Zero sky, zero clouds, zero characters, zero fog, solid watertight diorama base with clean carved rocky-crystal underside, Unreal Engine 5 PBR stylized realism, 8k.
```

### 2. Oceania Prime — Templo do Arquipélago de Safira (`map_arena_oceania.glb`)
```text
AAA isometric 3D tactical RPG battle arena diorama, single square floating reef-temple island viewed from 40-degree 3/4 isometric angle, centered cleanly on a solid neutral dark slate studio background, even studio lighting for 3D reconstruction. Original cosmic-magical sci-fi oceanic sanctuary of Oceania Prime: multi-tiered sculpted pearl-porcelain and polished marine-basalt temple courtyards connected by two short arched solar-gold bridges over shallow translucent turquoise-sapphire crystal channels (solid sculpted water surface). Monumental sculpted bioluminescent sapphire-and-coral alien spires framing the rear corners, ornate pearl-titanium hydro-obelisks with glowing cyan tide-runes, smooth stepped coral-stone combat platforms wide open in the center for tactical movement, clean solid rocky-coral diorama base underneath. Zero sky, zero horizon, zero characters, zero mist, Unreal Engine 5 AAA PBR fidelity, 8k.
```

### 3. Aetherion — Cidadela dos Cristais Estelares (`map_arena_aetherion.glb`)
```text
AAA isometric 3D tactical RPG battle arena diorama, single square floating crystalline citadel platform viewed from 40-degree 3/4 isometric angle, centered cleanly on a solid neutral dark slate studio background, even studio lighting for 3D reconstruction. Original cosmic-magical sci-fi crystal world of Aetherion: stepped hexagonal obsidian-and-pearl-titanium observatory terraces inlaid with radiant solar-gold astrolabe floor geometry. Towering faceted amethyst and luminous cyan-quartz crystal clusters erupting cleanly along the outer perimeter walls, an ornate fractured celestial-cathedral crystal gate at the back center, low sculpted prism cover monoliths framing a wide walkable central arena floor, faceted dark-basalt and glowing crystal underside. Zero sky, zero floating detached shards, zero characters, zero lens flare, museum-grade Unreal Engine 5 PBR materials, 8k.
```

### 4. Pyros IV — Forja Vulcânica de Obsidiana & Ouro (`map_arena_pyros.glb`)
```text
AAA isometric 3D tactical RPG battle arena diorama, single square floating volcanic forge-fortress platform viewed from 40-degree 3/4 isometric angle, centered cleanly on a solid neutral dark slate studio background, even studio lighting for 3D reconstruction. Original cosmic-magical sci-fi volcanic citadel of Pyros IV: terraced matte volcanic-obsidian and gunmetal-titanium hexagonal battle plates split by narrow recessed channels of solidified glowing molten solar-gold magma veins (clean solid floor geometry, zero smoke). Sculpted basalt-and-bronze alien monolith pylons with glowing amber reactor vents lining the outer edges, a grand angular obsidian forge-altar arch on the elevated rear tier, clean open stepped combat floor in the center, jagged obsidian-and-gold crust base underneath. Zero fire flames, zero smoke, zero sky, zero characters, ultra-crisp Unreal Engine 5 PBR, 8k.
```

### 5. Kharak Duna — Zigurate Soterrado do Oásis de Éter (`map_arena_kharak_duna.glb`)
```text
AAA isometric 3D tactical RPG battle arena diorama, single square floating desert-temple island viewed from 40-degree 3/4 isometric angle, centered cleanly on a solid neutral dark slate studio background, even studio lighting for 3D reconstruction. Original cosmic-magical sci-fi arid relic world of Kharak Duna: wind-sculpted golden-ochre stardust sand dunes partially revealing an ancient stepped Neo-Sumerian pearl-titanium and weathered solar-gold ziggurat courtyard. Intricate cuneiform-engraved sandstone-and-gold obelisks on the outer flanks, a small sunken bioluminescent cyan-turquoise ether oasis basin inlaid with lapis-sapphire mosaic tiles near one edge, wide terraced sandstone-and-titanium walkable arena floor in the center, clean sculpted stratified canyon rock base underneath. Zero sky, zero sandstorm dust, zero characters, Unreal Engine 5 PBR, 8k.
```

### 6. ANU — Corte Celestial Anunnaki (Planeta Natal do Príncipe de ANU · `map_arena_anu_capital.glb`)
```text
AAA isometric 3D tactical RPG battle arena diorama, single square floating imperial celestial palace courtyard viewed from 40-degree 3/4 isometric angle, centered cleanly on a solid neutral dark slate studio background, even studio lighting for 3D reconstruction. Original cosmic-magical sci-fi capital of Planet ANU (homeworld of the primordial Anunnaki): breathtaking Neo-Sumerian celestial architecture crafted from satin pearl-white porcelain titanium, radiant solar-gold filigree, deep royal lapis-sapphire armored glass inlays, and calibrated cyan techno-crystal conduits. Grand stepped ziggurat throne dais at the back center flanked by twin sculpted winged-sun solar-gold obelisk pillars, wide immaculate ceremonial mosaic plaza embossed with an eight-pointed Sumerian star and golden diamond emblem (♦) in the walkable center, low gilded celestial balustrades on the sides, sculpted pearl-and-gold citadel foundation underneath. Peak Warframe Orokin meets ancient Mesopotamian cosmic divinity, zero sky, zero characters, zero floating rings, Unreal Engine 5 PBR masterpiece, 8k.
```

---

## BLOCO 2 — KIT MODULAR AAA PARA MAPAS ABERTOS 360º (PEÇAS ISOLADAS → `.glb` ULTRA-NÍTIDO)

> Para o mapa aberto onde o herói corre livremente, gere **estas 4 peças isoladas** para cada planeta (aqui já prontas para **Terra Nova** e **ANU**, e você pode trocar apenas o bioma para os outros planetas!):

### M1. Monumento Central — Zigurate-Santuário Anunnaki (`prop_monument_anu_ziggurat.glb`)
```text
AAA 3D game asset model, single isolated monumental Neo-Sumerian cosmic-sci-fi Ziggurat Sanctuary Temple viewed from 35-degree 3/4 isometric front angle, centered on a solid neutral dark slate studio background, even studio lighting for 3D reconstruction. Three stepped architectural tiers crafted from satin pearl-white titanium, sculpted solar-gold cuneiform trim, royal lapis-sapphire glass colonnades, and a grand winged-sun ceremonial archway entrance glowing softly with cyan crystal conduits. Clean watertight solid architecture, zero ground plane, zero sky, zero people, zero smoke, Unreal Engine 5 PBR, 8k.
```

### M2. Flora Alienígena — Árvore Cristalina Bioluminescente (`prop_flora_celestial_tree.glb`)
```text
AAA 3D game asset model, single isolated alien cosmic-magical celestial tree viewed from 35-degree 3/4 angle, centered on a solid neutral dark slate studio background, even studio lighting for 3D reconstruction. Sculptural twisted pearl-silver and dark-obsidian metallic-organic trunk threaded with faint solar-gold sap veins, blooming into thick solid-sculpted layered canopies of lush emerald-teal and luminous cyan-crystal foliage clusters (solid chunky foliage volumes safe for 3D meshing, NOT hair-thin individual leaves). Clean rooted base, zero ground plane, zero floating petals, Unreal Engine 5 PBR, 8k.
```

### M3. Ruína / Cobertura Tática — Arco-Obelisco de Éter (`prop_ruin_ether_arch.glb`)
```text
AAA 3D game asset model, single isolated ancient futuristic alien-cathedral stone-and-titanium ruined archway flanked by a carved solar-gold obelisk, viewed from 35-degree 3/4 angle, centered on a solid neutral dark slate studio background, even studio lighting for 3D reconstruction. Weathered dark basalt and satin pearl-titanium architectural blocks inlaid with glowing cyan crystal veins and subtle golden cuneiform engravings, solid grounded base, zero floating debris, zero ground plane, zero sky, Unreal Engine 5 PBR, 8k.
```

### M4. Fonte de Recurso — Aglomerado de Cristais de Éter (`prop_resource_ether_cluster.glb`)
```text
AAA 3D game asset model, single isolated monumental cosmic crystal formation viewed from 35-degree 3/4 angle, centered on a solid neutral dark slate studio background, even studio lighting for 3D reconstruction. Dramatic cluster of large faceted hexagonal cyan-turquoise and deep-sapphire translucent energy crystals erupting from a sculpted dark basalt and solar-gold veined mineral rock base. Crisp geometric crystal facets, zero floating shards, zero ground plane, zero smoke, Unreal Engine 5 PBR, 8k.
```

---

## ONDE SALVAR OS `.glb` DOS MAPAS
- Arenas Táticas: `D:\Planet Discover\BlenderSource\Environments\Arenas\`
- Props Modulares: `D:\Planet Discover\BlenderSource\Environments\Props\`
- Assim que você jogar lá, eu otimizo automaticamente no Blender 3.3.21 (Solda + Decimate limpo + Texturas WebGL 1024px/512px + MeshCollider exato pro chão caminhável) e coloco direto no jogo!
