# PLANET DISCOVER — CAPÍTULO I: KHAR-DÛN (MAPA 1 & MAPA 2)
# PROMPTS MULTI-ÂNGULO AAA (FLOW / IMAGEM → 3D `.glb` / `.fbx`)

> **Por que Multi-Ângulo (4 Vistas do MESMO Prédio/Objeto)?**
> Quando você envia apenas 1 foto frontal para o gerador 3D (Tripo, Meshy, Hunyuan3D, Rodin), a IA "chuta" as costas e as laterais, criando paredes tortas ou assimétricas.
> Todos os prompts abaixo geram **múltiplos ângulos consistentes do EXATO MESMO objeto** em uma única folha de estúdio limpa — basta **recortar cada quadrante/vista** e subir no modo **Multi-View (Front / Right / Back / Left)** do seu gerador 3D!

---

## REGRAS DE OURO PARA GERAR NO FLOW (E VIRAR 3D PERFEITO)

1. **Prédios, Estruturas e Props (`#1` a `#7`):** gere em **`1:1` (grade 2×2 com 4 ângulos: Frente, Lado Direito, Costas, Lado Esquerdo)** ou **`16:9` (4 vistas lado a lado)**. A grade `2×2` em `1:1` dá **mais resolução por ângulo** na hora de recortar!
2. **Inimigos e Monstros (`#8` a `#10`):** gere em **`16:9` (3 vistas ortográficas lado a lado: Frente, Perfil Lateral, Costas em A-Pose simétrica, mãos vazias)** — ideal para riggar depois no Blender 3.3.21.
3. **Sem fumaça, sem fogo, sem partículas soltas:** no 3D, fumaça e fogo viram bolhas deformadas coladas na malha. Os efeitos de fumaça/faísca/luz são adicionados em tempo real no Unity!
4. **Exportação Plug & Play:** depois de converter para `.fbx`, salve em `D:\Planet Discover\Game\Assets\Resources\Models\Chapter01\` com o nome exato indicado em cada item — o jogo já troca automaticamente no tabuleiro!

### Negative Prompt Master — Estruturas, Prédios & Props (`#1` a `#7`)
```text
text, labels, words, letters, FRONT, BACK, SIDE, LEFT, RIGHT, grid lines, divider borders, frames, watermark, sky, clouds, ground terrain, grass, floor shadow, cast shadow, smoke, fire, flames, sparks, fog, mist, floating detached debris, floating sparkles, lens flare, blinding white bloom, people, characters, monsters, rusty dirty junkyard trash, low poly, blurry, cropped edges, cut off parts
```

### Negative Prompt Master — Inimigos & Monstros (`#8` a `#10`)
```text
text, labels, FRONT SIDE BACK text, weapon in hands, holding sword, holding axe, holding gun, shield, dynamic action pose, crouching, arms touching torso, crossed legs, floor pedestal, cast ground shadow, smoke, fire, floating particles, floating rings, rusty junkyard rags, cartoon anime, low poly, blurry, watermark, cropped feet, cropped head
```

---

## BLOCO A — PRÉDIOS, ESTRUTURAS & PROPS (4 ÂNGULOS DO MESMO OBJETO · GRADE 2×2 EM `1:1`)

### 1. Nave Acidentada / Partida de ANU (`crashed_ship_anu.fbx`)
- **Encaixe:** `Socket_CrashedShip` (Mapa 1 — ponto inicial de queda)
- **Proporção recomendada:** `1:1` (2×2 multi-view)
```text
AAA 3D game asset 4-view orthographic model sheet in a clean 2x2 layout showing the EXACT SAME single damaged futuristic spacecraft from four consistent angles (top-left: front view, top-right: right side profile view, bottom-left: back rear view, bottom-right: left side profile view), centered cleanly in each quadrant with generous spacing on a solid neutral dark slate studio background, NO divider lines, NO text labels, even soft museum studio lighting for multi-view 3D reconstruction. Damaged Anunnaki royal escape drop-ship from Planet ANU: sleek organic teardrop-inspired aerospace fuselage crafted from satin pearl-white titanium hull plates inlaid with sculpted solar-gold filigree trim, dark anodized gunmetal inner skeleton, and cracked sapphire armored cockpit glass. Realistic structural crash damage sculpted as solid watertight geometry: a fractured dorsal hull split revealing solid internal gold-and-obsidian reactor ribs, one cracked swept thruster fin on the left rear, and a hinged open side boarding hatch ramp on the lower hull. Warframe Orokin meets Destiny high-tech elegance, ZERO smoke, ZERO fire flames, ZERO detached floating debris, ZERO ground terrain, Unreal Engine 5 PBR fidelity, 8k.
```

---

### 2. Destroços / Escombros de Nave (`wreckage_debris.fbx`)
- **Encaixe:** `Socket_Wreckage_01..08` (Mapa 1 — trilha da nave até a 1ª batalha)
- **Proporção recomendada:** `1:1` (2×2 multi-view)
```text
AAA 3D game prop 4-view orthographic turnaround sheet in a clean 2x2 layout showing the EXACT SAME single clustered spacecraft wreckage chunk from four consistent angles (front view, right side view, back view, left side view), solid neutral dark slate studio background, NO divider lines, NO text labels, even neutral studio lighting for multi-view 3D reconstruction. Compact solid cluster of broken royal Anunnaki starship hull debris fused together as one watertight 3D prop: a bent curved section of satin pearl-white titanium wing plating with engraved solar-gold geometric filigree, bolted onto a sheared dark gunmetal turbine intake ring and exposed armored obsidian conduit ribs with faint recessed cyan crystal power cells. Elegant cosmic-archeology high-tech relic aesthetic (NOT rusty earth junk), solid connected geometry with clean flat resting base, ZERO smoke, ZERO flames, ZERO loose floating pieces, Unreal Engine 5 PBR materials, 8k.
```

---

### 3. Arco / Portal Monumental da Entrada da Caverna de Valerius Korr (`cave_entrance_arch_khardun.fbx`)
- **Encaixe:** `Socket_CaveEntrance_Arch` (Mapa 1 — entrada do mundo subterrâneo)
- **Proporção recomendada:** `1:1` (2×2 multi-view)
```text
AAA 3D game architecture 4-view orthographic model sheet in a clean 2x2 layout showing the EXACT SAME monumental subterranean cave entrance gateway from four consistent angles (front view, right side profile view, back rear view, left side profile view), solid neutral dark slate studio background, NO divider lines, NO text labels, even soft studio lighting for multi-view 3D reconstruction. Imposing sci-fi warrior-monastery gateway carved for Khar-Dun's subterranean citadel (guarded by Grand Blade-Architect Valerius Korr): massive angular dark basalt and matte graphite-obsidian twin monolithic gate pillars leaning slightly inward to support a heavy trapezoidal armored lintel arch. Sculpted laminar iron-titanium armor ribs inlaid with subtle weathered bronze-gold geometric reliefs and narrow recessed glowing amber-cyan energy rune channels framing a wide open arched doorway passage. Heavy stepped obsidian foundation flanks with ancient stylized monolithic blade-totem carvings solidly integrated into the stone. Clean watertight architectural structure on a flat base, completely open hollow archway in the center, ZERO fog, ZERO characters, ZERO sky, Unreal Engine 5 PBR realism, 8k.
```

---

### 4. Pilar de Luz de 4 Lados — Puzzle da Caverna (`cavern_light_pillar_4sides.fbx`)
- **Encaixe:** `Socket_Pillar_01_Right` .. `Socket_Pillar_04_Left` (Mapa 2 — os 4 pilares giratórios)
- **Atenção especial:** Aqui os **4 ângulos são os 4 LADOS REAIS do pilar** (cada lado com 1 dos 4 símbolos do puzzle)!
- **Proporção recomendada:** `1:1` (2×2 multi-view)
```text
AAA 3D game puzzle prop 4-view orthographic model sheet in a clean 2x2 layout showing all FOUR SIDES of the EXACT SAME square ancient cosmic light-pillar monolith (top-left: North Face 1, top-right: East Face 2, bottom-left: South Face 3, bottom-right: West Face 4), solid neutral dark slate studio background, NO divider lines, NO text labels, even studio lighting for multi-view 3D reconstruction. Tall square-section Anunnaki subterranean relic obelisk pillar crafted from dark carved basalt-obsidian stone framed by polished solar-gold corner ribs and satin pearl-titanium collars, crowned at the top by a solid faceted translucent cyan crystal prism anchored inside four gold claws. Each of the four flat vertical stone faces features a deep recessed illuminated cyan-gold carved geometric emblem tablet in the center: Face 1 displays a bold smooth crescent C-arc glyph, Face 2 displays a sharp sacred diamond-prism glyph, Face 3 displays a crisp upward destiny-arrow chevron glyph, and Face 4 displays a jagged fractured serrated C-seal glyph. Solid symmetrical stepped octagonal pedestal base, crisp watertight 3D geometry, ZERO floating parts, ZERO fog, Unreal Engine 5 PBR masterpiece, 8k.
```

---

### 5. Ponte de Basalto Cristalino & Luz (`cavern_crystal_bridge.fbx`)
- **Encaixe:** `Socket_LightBridge` (Mapa 2 — aparece sobre o abismo ao resolver o puzzle; proporção `4.2m × 8.8m`)
- **Proporção recomendada:** `1:1` (2×2 multi-view)
```text
AAA 3D game architecture 4-view model sheet in a clean 2x2 layout showing the EXACT SAME straight ancient sci-fi ceremonial bridge segment from four consistent angles (top-left: front end view, top-right: full side elevation profile showing the long span, bottom-left: elevated 3/4 isometric perspective view, bottom-right: top-down plan view), solid neutral dark slate studio background, NO divider lines, NO text labels, even studio lighting for multi-view 3D reconstruction. Modular straight cosmic-relic cavern bridge (twice as long as it is wide) crafted from interlocking hexagonal dark basalt-obsidian deck slabs framed by sleek brushed solar-gold structural side rails and recessed luminous cyan-turquoise crystal energy conduits running cleanly along the walkable surface. Low angular gilded side guardrails with glowing rune inlays along both long edges, sculpted geometric obsidian arch-ribs reinforcing the underside, completely flat unobstructed walkable top deck for RPG characters. Solid watertight geometry, ZERO floating detached fragments, ZERO mist, Unreal Engine 5 PBR realism, 8k.
```

---

### 6. Fragmento 1 — Cristal da Matéria (`fragment01_matter_crystal.fbx`)
- **Encaixe:** `Socket_Fragment1_Altar` (Mapa 2 — prêmio final da 1ª fase girando no altar)
- **Proporção recomendada:** `1:1` (2×2 multi-view)
```text
AAA 3D game hero relic prop 4-view orthographic turnaround sheet in a clean 2x2 layout showing the EXACT SAME legendary cosmic crystal artifact from four consistent angles (front view, right side view, back view, left side view), solid neutral dark slate studio background, NO divider lines, NO text labels, even soft studio lighting for multi-view 3D reconstruction. Legendary Fragment 1 of the Sword of Destiny — The Crystal of Matter: a majestic elongated double-terminated hexagonal prism crystal forged from luminous faceted turquoise-cyan and deep sapphire cosmic quartz, cradled symmetrically inside a delicate sculpted solar-gold Anunnaki reliquary cage with sharp sacred-geometry ribs and fine golden diamond filigree tightly hugging the crystal core. Crisp bevelled crystal facets, solid connected single-piece sculpture with zero detached orbiting rings or loose shards, museum-grade Unreal Engine 5 PBR realism, 8k.
```

---

### 7. Placa de Inscrição Rúnica do Chão da Caverna (`floor_inscription_tablet.fbx`)
- **Encaixe:** `Socket_FloorInscription_Clue` (Mapa 2 — pista no chão da clareira, proporção `7.6m × 2.1m`)
- **Proporção recomendada:** `16:9` (2 vistas: Topo Ortográfico + 3/4 isométrico, para manter o formato retangular largo!)
```text
AAA 3D game prop 2-view model sheet side by side (left: strict top-down orthographic view, right: 35-degree isometric 3/4 view) showing the EXACT SAME wide rectangular ancient carved stone floor inscription tablet on a solid neutral dark slate studio background, NO text words, NO divider lines, even studio lighting for 3D reconstruction. Low-profile bevelled rectangular dark basalt-obsidian floor slab bordered with weathered solar-gold geometric Anunnaki trim. Carved cleanly in a horizontal row across the top surface are four glowing cyan-gold recessed geometric puzzle runes arranged from right to left with a subtle carved directional arrow motif underneath pointing right-to-left: rightmost rune is a smooth crescent C-arc, second-from-right is a sharp diamond prism, third-from-right is an upward arrow chevron, and leftmost rune is a jagged fractured C-seal. Solid flat watertight stone slab geometry, crisp recessed engravings, ZERO mist, ZERO text letters, Unreal Engine 5 PBR fidelity, 8k.
```

---

## BLOCO B — INIMIGOS & MONSTRO DE PEDRA (3 VISTAS ORTOGRÁFICAS A-POSE · `16:9`)

> Estes 3 modelos vão precisar de esqueleto/animação no Blender, então precisam seguir **A-Pose simétrica, braços abertos a 40°, mãos vazias e pés separados** em **`16:9`** (Frente, Lado, Costas)!

### 8. Batedor Fraco da Horda de Khar-Dûn (`khardun_scout_weak.fbx`)
- **Encaixe:** `Socket_Battle1_Enemy_01..03` (Mapa 1 — 1ª batalha tutorial, 3 inimigos fracos)
- **Proporção recomendada:** `16:9` (3 vistas: Frente, Lado, Costas)
```text
AAA game enemy character model sheet turnaround, three full-body orthographic views side by side (front view, side profile view, back view) in clean symmetrical A-pose, arms raised 40 degrees, empty open hands, feet shoulder-width apart, solid neutral dark slate studio background, even museum studio lighting for 3D reconstruction, NO text labels. Agile low-rank alien scavenger-scout warrior from the iron-dense planet Khar-Dun: lean athletic humanoid silhouette wearing sleek matte graphite-iron segmented scout plates over dark woven tactical undersuit, asymmetrical angular basalt-steel pauldron, narrow faceless dark obsidian-metal scout visor helmet with a single glowing amber-orange optical slit, compact armored utility belt pouches strapped tightly to the waist, streamlined graphite shin guards and clawed terrain-grip boots. Cohesive with Khar-Dun laminar iron aesthetic (NOT rusty messy trash), 100% solid watertight connected geometry ready for Mixamo rigging, ZERO weapons in hands, Unreal Engine 5 PBR realism, 8k.
```

---

### 9. Batedor Veterano Forte da Horda de Khar-Dûn (`khardun_scout_strong.fbx`)
- **Encaixe:** `Socket_Battle2_Enemy_01..04` (Mapa 1 — 2ª batalha, 4 inimigos bem mais fortes)
- **Proporção recomendada:** `16:9` (3 vistas: Frente, Lado, Costas)
```text
AAA game elite enemy character model sheet turnaround, three full-body orthographic views side by side (front view, side profile view, back view) in clean symmetrical A-pose, arms raised 40 degrees, empty open hands, feet shoulder-width apart, solid neutral dark slate studio background, even museum studio lighting for 3D reconstruction, NO text labels. Intimidating heavy elite vanguard warrior of Valerius Korr's Khar-Dun horde: powerful broad-shouldered muscular armored silhouette clad in thick layered laminar dark graphite-titanium and volcanic-basalt plate armor inlaid with bronze-gold geometric ribs and recessed glowing burnt-orange energy seams. Fierce faceless horned-crest obsidian war helmet with glowing amber eyes, imposing tiered angular pauldrons, heavy interlocking chest cuirass, armored gauntlets, thick segmented battle tassets, and colossal iron-plated war boots. Looks clearly stronger, heavier, and more elite than a light scout while staying 100% solid watertight geometry ready for Mixamo rigging, ZERO weapons in hands, Unreal Engine 5 PBR realism, 8k.
```

---

### 10. Monstro de Pedra do Teto da Caverna (`cavern_stone_monster.fbx`)
- **Encaixe:** `Socket_StoneMonster_Drop_01..03` (Mapa 2 — cai do teto quando o jogador erra o puzzle!)
- **Proporção recomendada:** `16:9` (3 vistas: Frente, Lado, Costas)
```text
AAA game monster creature model sheet turnaround, three full-body orthographic views side by side (front view, side profile view, back view) in clean symmetrical A-pose, arms raised 40 degrees away from torso, empty heavy stone hands, feet firmly planted shoulder-width apart, solid neutral dark slate studio background, even museum studio lighting for 3D reconstruction, NO text labels. Colossal subterranean Cave Stone Golem Sentinel from the depths of Khar-Dun: ancient humanoid rock-beast forged from jagged chiseled dark obsidian-basalt stone blocks bound together by solid glowing molten-orange and cyan crystalline mineral veins running cleanly across the chest, shoulders, spine, and joints (every stone segment solidly fused through glowing crystal cores — ZERO floating disconnected rocks!). Sculpted monolithic stone head with recessed glowing amber crystal eyes and ancient Anunnaki rune engravings across the brow and back, massive rocky shoulders sprouting faceted orange cavern crystals, heavy stone forearms and fists, sturdy columnar rock legs. 100% solid single connected watertight mesh ready for 3D skeletal rigging, ZERO dust, ZERO smoke, Unreal Engine 5 PBR masterpiece, 8k.
```

---

## DICA RÁPIDA DE WORKFLOW (IMAGEM → 3D SEM DEFORMAÇÃO)

1. Gere a imagem no **Flow** usando o prompt acima + o **Negative Prompt Master** correspondente.
2. Recorte os **4 quadrantes** (para os prédios/props `#1` a `#7`) ou as **3 vistas** (para os inimigos `#8` a `#10`).
3. Suba todas as vistas juntas no modo **Multi-View** do seu gerador 3D (Tripo / Meshy / Hunyuan3D / Rodin).
4. Salve os `.glb` gerados em `D:\Planet Discover\BlenderSource\Chapter01\` e me avise — eu otimizo, riggo os 3 inimigos no Blender 3.3.21 LTS e exporto todos os `.fbx` direto para `Game/Assets/Resources/Models/Chapter01/` já encaixados nos sockets!
