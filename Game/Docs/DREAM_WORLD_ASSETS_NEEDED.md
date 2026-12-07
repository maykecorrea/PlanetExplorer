# Mundo dos Sonhos — assets que o Mayke vai criar

O código monta o mundo inteiro hoje com **placeholders** (kit Blender por script + malhas procedurais).
Cada item abaixo é um **slot**: solte o arquivo no caminho indicado e o jogo usa a sua arte automaticamente
na próxima vez que entrar no sonho; sem o arquivo, continua o placeholder (mesma lógica dos vídeos do loading).
Nada precisa ser ligado em cena ou em código.

## Como funciona
* Pasta raiz: `Game/Assets/Resources/DreamAssets/`.
* **Variante por fase vence a genérica**: `DreamAssets/Models/Pesadelo/Cocoon.fbx` é usado só no Pesadelo;
  `DreamAssets/Models/Cocoon.fbx` vale para as fases sem variante. Pastas de fase: `Errante/`, `Lucido/`, `Pesadelo/`.
* Tipos aceitos: modelo = `.fbx`/`.prefab` (GameObject); material = `.mat`; skybox = `.mat` com shader de skybox;
  VFX = `.prefab` com `ParticleSystem`. O nome do arquivo (sem extensão) = nome do slot.
* Carregamento: `DreamAssetSlots.Preload` (passo "slots" da montagem fatiada, `Resources.LoadAsync`, sem travar o vídeo).
* **Modelos de peça do kit** substituem a peça inteira: o código aplica a mesma posição/rotação/escala que aplica ao
  placeholder, então o modelo tem que ter **o mesmo pivô e as mesmas unidades locais** da tabela. Usa os materiais do próprio
  modelo. Colisor: se o modelo trouxer um `Collider` (ex.: filho `Collider` com MeshCollider simples) ele é usado; senão o
  jogo gera (MeshCollider da LOD0 ou caixa dos limites, conforme o slot).
* **Props** (`Models/Prop_<Nome>`): o placeholder continua lá invisível (colisor e lógica iguais) e o seu modelo entra como filho,
  nas mesmas unidades locais.
* **Materiais** (`Materials/<Slot>`): trocam o material procedural do slot em todos os objetos que o usam (pontes, chão das ilhas…).
  Útil para quem quer só texturizar sem remodelar.
* LOD: se o modelo tiver `LODGroup`, ele é respeitado. Sugerido: LOD0 + LOD1 (~25 %) para peças grandes.
* Unity: depois de copiar, rode **Planet Discover ▸ Dream ▸ Aplicar import padrão na arte do Mundo dos Sonhos**
  (1 unidade = 1 m, Y para cima, Z para frente, Read/Write ligado, sem câmeras/luzes, texturas com mipmaps, `_normal` = normal map,
  `_orm/_mask/_rough/_ao` lineares; limites 2048 props / 4096 céu / 512 VFX) e depois
  **Planet Discover ▸ Dream ▸ Validar arte do Mundo dos Sonhos** (mostra o que foi encontrado por fase e avisa se o
  tamanho foge mais de 35 % do placeholder).
* Eixos: Unity é Y-up. Do Blender, exporte FBX com *Forward −Z, Up Y* e *Apply Transform* (como `Docs/DreamArt/dream_world_assets.py`).
* Orçamento de textura sugerido: PBR URP/Lit (albedo + normal + ORM). Shader livre — se quiser o brilho de aresta/cavidade
  dos placeholders, use `PlanetDiscover/Dream/Iridescent` (lê AO em vertex color RGB e máscara de aresta em A).

Legenda: **Fases** E = Errante, L = Lúcido, P = Pesadelo. "Dim." = tamanho do placeholder **nas unidades locais do slot**
(X largura × Y altura × Z profundidade, metros). "No mundo" = escala que o código aplica.

---

## 1. Peças do kit (`Models/<Slot>`) — placeholder: `Resources/Models/Dream/DreamKit.fbx`

### Ilhas flutuantes (todas as regiões)
| Slot | Fases | Dim. local (X×Y×Z) | Pivô / orientação | No mundo | Tris LOD0 / LOD1 | Texturas | Placeholder |
|---|---|---|---|---|---|---|---|
| `IslandA`, `IslandB`, `IslandC` | E L P | 2.05 × 1.40 × 2.10 (raio 1, topo y = 0, base y ≈ −1.4) | topo-centro; **topo plano e andável em y = 0**, rocha para −Y | escala (R, 0.9·D, R): Fogueira R21 D26 · Ampulhetas R32 D34 (+ satélites R9/R7) · Biblioteca R27 D30 · Salão R36 D32 · Mar R34 D22 · Ilha do céu R13 D12 · Casulo R24 D30; rochas soltas e ilhas invertidas usam a mesma peça | ≤ 8 k / ≤ 2 k | 2048 (rocha tileável/triplanar) | rocha com borda erodida, estratos, estalactites; MeshCollider gerado da LOD0 |
| `IslandA_Roots` … `IslandC_Roots` | E L P | ≈ 1.6 × 1.2 × 1.4, de y −0.22 a −1.45 | mesmo pivô da ilha | idem ilha | ≤ 3 k / ≤ 800 | 1024 | raízes penduradas; **opcional**: se você entregar `IslandA` sem `IslandA_Roots`, o jogo supõe que as raízes já estão no seu modelo |

### Fogueira (ponto de chegada)
| Slot | Fases | Dim. | Pivô | No mundo | Tris | Texturas | Placeholder |
|---|---|---|---|---|---|---|---|
| `Prop_FlameCrystal` | E L P | 1.3 × 2.75 × 1.05 (y −0.55 a 2.2) | base-centro | 1, gira | ≤ 1 k | 512 + emissivo | cristal da "chama que não queima" |
| `Prop_OrbitStone` (×9) | E L P | 0.8 × 0.75 × 0.8 | centro | 1 | ≤ 500 | 512 | pedras que orbitam a fogueira |
| `Prop_BellFlower` (×14) | E L (some no P) | 1.26 × 1.97 × 1.26 | base-centro, haste em +Y, sino aberto para baixo a ~1.5 m | 0.8–1.5 | ≤ 1.5 k | 512 | flor-sino de luz |
| `Prop_BellBud` | E L | 0.32 × 0.32 × 0.32 | base | filho da flor | ≤ 200 | emissivo | botão luminoso dentro do sino |
| VFX `HearthFire` | E L P | raio ~0.7 m, sobe ~2.5 m | no centro da fogueira (+0.8 m) | — | ≤ 200 partículas | 512 flipbook | chamas violetas (partículas) |

### Jardim das Ampulhetas
| Slot | Fases | Dim. | Pivô | No mundo | Tris | Texturas | Placeholder |
|---|---|---|---|---|---|---|---|
| `HourglassFrame` (×3) | E L P | 8.5 × 17.35 × 8.5 (y −0.6 a 16.75) | base-centro, Y-up | 1.25 / 0.95 / 0.75 | ≤ 12 k / ≤ 3 k | 2048 metal | moldura com colunas torcidas, pés e finials |
| `Prop_Glass` | E L P | 7.2 × 15 × 7.2 (bulbos, y 0 a 15) | base-centro (mesmo da moldura) | idem | ≤ 3 k | vidro (transparente) | bulbos de vidro |
| `Prop_SandTop` | E L P | 6 × 4.6 × 6 (y 9 a 13.6) | base-centro da ampulheta | idem | ≤ 1 k | 1024 | areia que cai para cima |
| `Prop_GiantTeacup`, `Prop_TeacupHandle`, `Prop_TeacupLake` | E L (some no P) | xícara 14.4 × 6.4 × 14.4; alça 5.4 × 5.4 × 1 (a +7.4 m em X); lago disco r 6.1 a y 4.6 | base-centro | 1 | ≤ 6 k | 2048 porcelana | xícara gigante com lago de chá |
| `Prop_TalkingVase`, `Prop_VaseEye` | E L | vaso 2.5 × 2.7 × 2.5; olho disco r 0.22 | base-centro | 1.1 | ≤ 3 k | 1024 | vaso falante (leva ao Jardim) |

### Biblioteca e escada impossível
| Slot | Fases | Dim. | Pivô | No mundo | Tris | Texturas | Placeholder |
|---|---|---|---|---|---|---|---|
| `BookCover` | E L P | 1.16 × 1.01 × 1.11 (cubo ~1 normalizado; X largura, Y altura, Z espessura) | centro; lombada em +X | escala (largura, altura, espessura): livros soltos (4.2, 5.2, 1.1); pilar de livros empilhados | ≤ 1.2 k | 1024 couro | capa de livro com nervuras e placa |
| `BookPages` | E L P | 0.94 × 0.95 × 0.82 | centro, dentro da capa | idem | ≤ 300 | 512 papel | bloco de páginas |
| `StairStep` (×82) | E L P | 2.66 × 2.26 × 1.33 (y −0.88 a 1.38 com balaústre) | centro do piso do degrau; balaústre/orbe em +X | 1 (espiral) · (0.77, 0.7, 0.8) nos 24 degraus da escada de Escher | ≤ 1.5 k / ≤ 400 | 1024 | degrau com voluta e balaústre (BoxCollider) |
| `AbyssPillar` | E L P | 2.34 × 2.0 × 2.43 (raio 1, altura 2, centro) | centro | patamar (2.7, 0.2, 2.7) · pilares do abismo (1.6, 6, 1.6) · piso do salão (20, 0.15, 20) | ≤ 3 k | 2048 | pilar/disco genérico (MeshCollider) |
| `Beam` | E L P | 1.12³ (cubo unitário chanfrado) | centro | (0.5, 0.5, 10.5): arestas do cubo de Escher | ≤ 300 | 512 | viga |
| `DoorFrame` (arco) | E L P | ver Salão | base-centro | (1.28, 1.08, 1.28) | — | — | arco de entrada da biblioteca |
| `Prop_ArchTop` | E L P | toro r 1.35 | centro | (1, 0.7, 1) | ≤ 1 k | — | topo do arco (fallback antigo) |

### Salão das Portas
| Slot | Fases | Dim. | Pivô | No mundo | Tris | Texturas | Placeholder |
|---|---|---|---|---|---|---|---|
| `WallPanel` | E L P | 6.6 × 4.8 × 0.96 | **centro** (o código põe em y + 2.4) ; face principal ±Z | 1 (labirinto de paredes reais e falsas que giram) | ≤ 4 k / ≤ 1 k | 2048 | painel com rodapé, cornija, pilastras, nichos em arco, medalhão (BoxCollider) |
| `DoorFrame` | E L P | 2.66 × 5.1 × 0.52, vão 1.9 × 3.1 | base-centro; atravessa em Z | 1 (portas soltas: 0.9–1.26) | ≤ 6 k / ≤ 1.5 k | 2048 | batente ornamentado (colunas caneladas, arco, raios de sol, chave, finials) |
| `DoorLeaf` | E L P | 1.9 × 3.05 × 0.29 | **centro** (o código pendura na dobradiça a (0.95, 1.55)) | idem batente | ≤ 2 k | 1024 | folha com painéis, faixas, cravos e argola |

### Mar que cai para cima / Ilha do céu
| Slot | Fases | Dim. | Pivô | No mundo | Tris | Texturas | Placeholder |
|---|---|---|---|---|---|---|---|
| `Prop_MirrorLake` | E L P | disco r 16 (malha no plano XY local; o objeto é girado 90° em X para deitar) | centro | 1 | ≤ 1 k | 2048 água | lago espelho |
| `Prop_HangingStem` (×15) | E L | 0.5 × 5 × 0.5, pende para −Y | topo | 1 | ≤ 300 | 512 | caule pendurado sob ilhas invertidas |
| `Prop_LiftRing` | E L P | toro r 2.52 × 0.24 (plano XY local, girado 90° em X) | centro | 1 | ≤ 800 | emissivo | anel do elevador de luz |
| `Prop_SkyCrystal` (×8) | E L P | até ≈ 11.6 × 32.5 × 10.8 (cristal longo, inclinado) | base | 1 | ≤ 800 | emissivo | cristais flutuantes |

### Coração do Casulo
| Slot | Fases | Dim. | Pivô | No mundo | Tris | Texturas | Placeholder |
|---|---|---|---|---|---|---|---|
| `Cocoon` | E L P | 13.4 × 16.7 × 13.3 (y −0.17 a 16.5) | base-centro | 1, inclinado ~6° | ≤ 15 k / ≤ 4 k | 2048 seda + emissivo | casulo orgânico com fios em espiral e raízes (MeshCollider) |
| `Prop_ButterflyWing` (×6) | E L | disco r 5 (plano XY) | centro da asa | (0.6, 1.4, 1) | ≤ 1 k | 1024 translúcido | asas de borboleta |

### Baú, chave e Abismo (Pesadelo)
| Slot | Fases | Dim. | Pivô | No mundo | Tris | Texturas | Placeholder |
|---|---|---|---|---|---|---|---|
| `ChestBody` | E L P (baú raro só P) | 1.43 × 0.93 × 1.01 | centro (o código põe em y 0.42) | 1 | ≤ 3 k | 1024 | corpo do baú (BoxCollider) |
| `ChestLid` | E L P | 1.36 × 0.33 × 1.0 | **na linha da dobradiça** (fundo, +Z) | 1 | ≤ 1.5 k | 1024 | tampa que abre |
| `Key` | E L P | 8.7 × 21.65 × 1.75 (y −17.3 a 4.35) | centro do anel (topo), haste para −Y | 1 | ≤ 4 k | 1024 metal | chave gigante |
| `AbyssPillar` | P | ver Biblioteca | — | (1.6, 6, 1.6) | — | — | pilares do abismo |

## 2. Materiais procedurais (`Materials/<Slot>`)
Trocar o material troca em todo lugar que o usa. Placeholder = `PlanetDiscover/Dream/Iridescent` com cores da paleta da fase
(`DreamPalette`). Variante por fase recomendada (as cores mudam muito entre E/L/P).
| Slot | Onde aparece |
|---|---|
| `Isle`, `IsleWarm`, `IsleSea`, `IsleCocoon` | topo/rocha das ilhas (Fogueira/Biblioteca, Ampulhetas, Mar, Casulo/Salão) |
| `Porcelain`, `Metal`, `Bridge`, `Wall`, `Door` | degraus/xícara/piso do salão, molduras e metais dourados, pontes em arco, paredes do salão, folhas de porta |
| `Book1`, `Book2`, `Book3`, `Pages` | capas (3 cores) e páginas |
| `Pearl`, `ShadowStone`, `Roots` | casulo/pedras, pilares do abismo, raízes |
| `Veil_Accent`, `Veil_Cool`, `Veil_Soft`, `Veil_Portal`, `Veil_Water`, `Veil_Fissure`, `Veil_FissureGround`, `Veil_Whale`, `Veil_Jelly` | véus aditivos: brilhos, vidro, portais, água, fissuras do 6º cristal (ar/chão), baleia de névoa, águas-vivas |
| `Mote_Accent`, `Mote_Cool`, `Mote_Soft`, `Mote_Water`, `Mote_Ash` | partículas (poeira, faíscas, gotas, cinzas) |

## 3. Céu (`Sky/<Fase>` ou `Sky/Default`)
| Slot | Tipo | Resolução | Placeholder |
|---|---|---|---|
| `Sky/Errante`, `Sky/Lucido`, `Sky/Pesadelo` (ou `Sky/Default`) | skybox (Material: Cubemap 6 faces ou panorâmico) | 4096 (cubo 2048/face) HDR | `PD_DreamSky` procedural: gradiente, nebulosa, estrelas, lua-olho com íris e anel, aurora, fissuras raras (P / 6 cristais). A lua do placeholder fica na direção (0.35, 0.42, 0.84) — a luz da lua e os god rays seguem essa direção. |

## 4. VFX (`VFX/<Slot>`)
| Slot | Fases | Volume | Orçamento | Placeholder |
|---|---|---|---|---|
| `DreamDust` | E L P | caixa 48 × 18 × 48 m que segue a câmera | ≤ 600 partículas, 512 | poeira de sonho dourada |
| `DreamDustFar` | E L P | caixa 40 × 14 × 40 m | ≤ 250 | poeira fria secundária |
| `HearthFire` | E L P | ver Fogueira | ≤ 200 | chamas da fogueira |

## 5. Gerado por sistema (sem arquivo a criar; ficam como estão)
Névoa em camadas (`PD_DreamFogLayer`, 3 planos de 840 m), god rays (`PD_DreamLightShaft`), pontes em arco e pontes
escondidas (fitas por spline entre regiões), portais instáveis (anel + membrana + rótulo), fissuras do 6º cristal,
baleia de névoa e águas-vivas do céu, ecos do Pesadelo (`DreamNightmare`), luz da lua, rim/fill dos personagens,
probe de ambiente/reflexo. Se quiser trocar algum destes por arte, peça um slot novo — é uma linha em `DreamAssetSlots`.

## 6. Personagens
Herói, Koor e pet vêm dos modelos do jogo (não são assets do sonho). O sonho só acrescenta luz: rim + fill que seguem o
herói numa light layer exclusiva dos atores (layer 5) e reflexo/ambiente por fase.

## Apêndice — placeholders medidos (gerado por `DreamAssetsImporter.DumpPlaceholderReport`)
Instâncias no mundo e triângulos da LOD0 do placeholder atual (todas as fases montam as mesmas peças; o controlador esconde
o que não pertence à fase — ex.: flores, xícara e vaso somem no Pesadelo; pilares e baús raros só no Pesadelo).
| Slot | Instâncias | Tris placeholder | Bounds locais (min → max) | Escala no mundo |
|---|---|---|---|---|
| `AbyssPillar` | 6 | 334 | (-1.17, -1.00, -1.21) → (1.17, 1.00, 1.21) | (1.60, 0.15, 1.60)..(20.00, 6.00, 20.00) |
| `Beam` | 12 | 1368 | (-0.56, -0.50, -0.56) → (0.56, 0.50, 0.56) | (0.50, 0.50, 10.50)..(0.50, 0.50, 10.50) |
| `BookCover` | 30 | 2978 | (-0.60, -0.51, -0.56) → (0.55, 0.51, 0.56) | (4.20, 4.70, 1.10)..(5.20, 5.20, 1.50) |
| `BookPages` | 30 | 3128 | (-0.49, -0.47, -0.41) → (0.45, 0.47, 0.41) | (4.20, 4.70, 1.10)..(5.20, 5.20, 1.50) |
| `ChestBody` | 8 | 3022 | (-0.71, -0.51, -0.49) → (0.71, 0.42, 0.53) | (1.00, 1.00, 1.00)..(1.00, 1.00, 1.00) |
| `ChestLid` | 8 | 488 | (-0.68, -0.08, -0.50) → (0.68, 0.25, 0.50) | (1.00, 1.00, 1.00)..(1.00, 1.00, 1.00) |
| `Cocoon` | 1 | 9126 | (-6.82, -0.17, -6.70) → (6.53, 16.00, 6.56) | (1.00, 1.00, 1.00)..(1.00, 1.00, 1.00) |
| `DoorFrame` | 6 | 10016 | (-1.33, 0.00, -0.26) → (1.33, 5.10, 0.26) | (0.90, 0.90, 0.90)..(1.28, 1.26, 1.28) |
| `DoorLeaf` | 5 | 11656 | (-0.95, -1.53, -0.14) → (0.95, 1.53, 0.14) | (0.90, 0.90, 0.90)..(1.26, 1.26, 1.26) |
| `HourglassFrame` | 3 | 11992 | (-4.25, -0.60, -4.25) → (4.25, 16.75, 4.25) | (0.75, 0.75, 0.75)..(1.25, 1.25, 1.25) |
| `IslandA` | 15 | 4380 | (-1.01, -1.39, -1.05) → (1.04, 0.00, 1.05) | (2.00, 2.40, 2.00)..(34.00, 19.80, 34.00) |
| `IslandA_Roots` | 3 | 2420 | (-0.80, -1.42, -0.66) → (0.83, -0.22, 0.60) | (9.00, 10.80, 9.00)..(34.00, 19.80, 34.00) |
| `IslandB` | 14 | 4380 | (-1.07, -1.25, -1.05) → (1.06, 0.00, 1.07) | (2.00, 2.40, 2.00)..(27.00, 27.00, 27.00) |
| `IslandB_Roots` | 2 | 2552 | (-0.71, -1.45, -0.64) → (0.71, -0.22, 0.80) | (7.00, 9.90, 7.00)..(27.00, 27.00, 27.00) |
| `IslandC` | 16 | 4380 | (-1.02, -1.26, -1.07) → (1.05, 0.01, 1.03) | (2.00, 2.40, 2.00)..(36.00, 30.60, 36.00) |
| `IslandC_Roots` | 4 | 2464 | (-0.64, -1.41, -0.71) → (0.71, -0.24, 0.78) | (21.00, 23.40, 21.00)..(36.00, 30.60, 36.00) |
| `Key` | 1 | 4218 | (-4.35, -17.30, -0.88) → (4.35, 4.35, 0.88) | (1.00, 1.00, 1.00)..(1.00, 1.00, 1.00) |
| `Prop_BellBud` | 14 | 12 | (-0.12, -0.08, -0.15) → (0.14, 0.32, 0.15) | (0.80, 0.80, 0.80)..(1.50, 1.50, 1.50) |
| `Prop_BellFlower` | 14 | 5376 | (-0.63, 0.00, -0.63) → (0.63, 1.97, 0.63) | (0.80, 0.80, 0.80)..(1.50, 1.50, 1.50) |
| `Prop_ButterflyWing` | 6 | 24 | (-5.00, -5.00, 0.00) → (5.00, 5.00, 0.00) | (0.60, 1.40, 1.00)..(0.60, 1.40, 1.00) |
| `Prop_FlameCrystal` | 1 | 14 | (-0.65, -0.55, -0.51) → (0.63, 2.20, 0.54) | (1.00, 1.00, 1.00)..(1.00, 1.00, 1.00) |
| `Prop_GiantTeacup` | 1 | 864 | (-7.20, 0.00, -7.20) → (7.20, 6.40, 7.20) | (1.00, 1.00, 1.00)..(1.00, 1.00, 1.00) |
| `Prop_Glass` | 3 | 720 | (-3.60, 0.00, -3.60) → (3.60, 15.00, 3.60) | (0.75, 0.75, 0.75)..(1.25, 1.25, 1.25) |
| `Prop_HangingStem` | 15 | 32 | (-0.25, -5.00, -0.25) → (0.25, 0.00, 0.25) | (1.00, 1.00, 1.00)..(1.00, 1.00, 1.00) |
| `Prop_LiftRing` | 1 | 576 | (-2.52, -2.52, -0.12) → (2.52, 2.52, 0.12) | (1.00, 1.00, 1.00)..(1.00, 1.00, 1.00) |
| `Prop_MirrorLake` | 1 | 56 | (-16.00, -16.00, 0.00) → (16.00, 16.00, 0.00) | (1.00, 1.00, 1.00)..(1.00, 1.00, 1.00) |
| `Prop_OrbitStone` | 9 | 12 | (-0.33, -0.15, -0.42) → (0.46, 0.60, 0.38) | (1.00, 1.00, 1.00)..(1.00, 1.00, 1.00) |
| `Prop_SandTop` | 3 | 144 | (-3.00, 9.00, -3.00) → (3.00, 13.60, 3.00) | (0.75, 0.75, 0.75)..(1.25, 1.25, 1.25) |
| `Prop_SkyCrystal` | 8 | 12 | (-6.88, -6.50, -5.03) → (4.69, 26.00, 5.72) | (1.00, 1.00, 1.00)..(1.00, 1.00, 1.00) |
| `Prop_TalkingVase` | 1 | 448 | (-1.25, 0.00, -1.24) → (1.26, 2.70, 1.26) | (1.10, 1.10, 1.10)..(1.10, 1.10, 1.10) |
| `Prop_TeacupHandle` | 1 | 672 | (-2.70, -2.70, -0.50) → (2.70, 2.70, 0.50) | (1.00, 1.00, 1.00)..(1.00, 1.00, 1.00) |
| `Prop_TeacupLake` | 1 | 40 | (-6.10, -6.10, 0.00) → (6.10, 6.10, 0.00) | (1.00, 1.00, 1.00)..(1.00, 1.00, 1.00) |
| `Prop_VaseEye` | 1 | 20 | (-0.22, -0.22, 0.00) → (0.22, 0.22, 0.00) | (1.10, 1.10, 1.10)..(1.10, 1.10, 1.10) |
| `StairStep` | 82 | 2500 | (-1.33, -0.88, -0.67) → (1.33, 1.38, 0.67) | (0.77, 0.70, 0.80)..(1.00, 1.00, 1.00) |
| `WallPanel` | 18 | 13854 | (-3.30, -2.40, -0.48) → (3.30, 2.40, 0.48) | (1.00, 1.00, 1.00)..(1.00, 1.00, 1.00) |
