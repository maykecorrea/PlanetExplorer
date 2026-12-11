# Planet Discover — Pipeline Oficial de Avatar Customizável (14 Corpos) & Equipamentos 3D Modulares

> **Documento Canônico (Single Source of Truth)** · Unity `6000.3.28f1` (URP Desktop Win64) + Blender Python Headless  
> **Travas Invioláveis:** `Core/` 100% C# puro (`ZERO UnityEngine`); `isReadable: 0` em todas as malhas `.fbx` (nunca ler `mesh.vertices` em runtime); preservar `.meta` GUIDs existentes; vitrine sempre desarmada (`ShowWeaponsOnStage = false`, `ClearWeapons()`); gameplay da Fase 1 (`Khar-Dûn`) e 12 Crônicas de ANU 100% preservados.

---

## 1. Arquitetura Narrativa & Separação na Party (PT até 5 Heróis)

Para permitir criação completa de Avatar sem alterar nenhuma linha das 12 Crônicas de ANU (`CODEX_OFICIAL_PLANET_DISCOVER.md`), cutscenes ou falas de Valerius (`"luminoso"`):

| Slot PT | Personagem | Papel em Campo & Progressão | Papel Narrativo & Relíquias |
| :--- | :--- | :--- | :--- |
| **Slot PT 1 (Líder Controlado)** | **Avatar do Jogador** (`M01..M07` ou `F01..F07`) | Controlado pelo jogador em todas as cenas (`Khar-Dûn`, `Nave-Mãe`, `Vael-Mora`). Inicia em **Grau G1** (`Sucateiro` ou `Bio-Alquimista`), evolui pelas **22 Classes Arcanas**, usa os **11 slots de equipamento** com troca visual 3D em tempo real. | Sobrevivente desperto da queda em Khar-Dûn que sela pacto de éter com o herdeiro de ANU. |
| **Slot PT 2 (Aliado Canônico Fixo)** | **Kael** ou **Aelira** *(Príncipe / Princesa de ANU)* | Acompanha o grupo desde o início da campanha como companheiro fixo em campo. | Porta a **Espada do Destino (`0/7`)** e o **Anel Dimensional**; preserva 100% do Codex, cutscenes e diálogos canônicos. |
| **Slots PT 3–5** | Companheiros desbloqueáveis (`Valerius`, `Aurelia`, etc.) | Gerenciáveis na aba `GRUPO` (`SplitCharacterModalPanel.PartyTab.cs`). | Arcos secundários e missões de mundo. |

---

## 2. Pipeline Blender — Corpos Base (`normalize_base_body.py`)

**Script:** `BlenderSource/Scripts/normalize_base_body.py`  
**Dependências reaproveitadas:** `BlenderSource/Scripts/arcana_pipeline/rig_core.py` (esqueleto canônico Mixamo `Hero_TPose_Avatar.fbx`, 22 ossos deformadores `DEFORM_BONES`, braços retos colineares `-4°`, render de verificação em múltiplas vistas).

### Comando CLI
```bash
blender --background --python BlenderSource/Scripts/normalize_base_body.py -- \
  --input <caminho/corpo_ia.glb> \
  --preset <M01..M07|F01..F07> \
  --out <Game/Assets/Resources/Models/Characters/Avatars/Avatar_M01.fbx> \
  [--out-blend <BlenderSource/Characters/Avatars/Avatar_M01_Rigged.blend>] \
  [--render </tmp/verify_M01_4view.png>] \
  [--metrics-out </tmp/verify_M01_metrics.json>]
```

### Regras Técnicas Obrigatórias
1. **Malha Monobloco Intacta (NUNCA fatiar o corpo):** Limpa e decima para `~46k–48k` tris preservando UVs e texturas PBR 2K.
2. **2 Gabaritos Mestres, 14 Identidades:**
   - `M01..M07` → `Master_Male_182` (`1.82 m`), sola em `Z = 0`, simetria `X = 0`, Rest Pose A-Pose com braços colineares `-4°`.
   - `F01..F07` → `Master_Female_172` (`1.72 m`), sola em `Z = 0`, simetria `X = 0`, Rest Pose A-Pose com braços colineares `-4°`.
   - **Head Lock Rígido (`100%`):** Todos os vértices acima da base de `mixamorig:Neck` sofrem apenas transformação rígida (zero distorção facial ou no penteado de cada etnia); somente o corpo abaixo do pescoço é conformado às juntas canônicas.
3. **Rigging & Skinning:**
   - **100% Geodésico nos braços** (Dijkstra sobre a topologia da malha; proibido `euc_arm`).
   - **Barreira sagital nas pernas:** abaixo da virilha, `|X| > 0.015 m` zera pesos da perna oposta.
   - `Limit Total = 4`, `Clean = 0.01`, normalização exata `1.0`.
4. **Vertex Color `RGBA` (Atributo `"Col"`):**
   - `R` = Torso (`Spine`, `Spine1`, `Spine2`)
   - `G` = Braços (`Shoulder`, `Arm`, `ForeArm`)
   - `B` = Pernas (`Hips`, `UpLeg`, `Leg`)
   - `A` = Zonas de descarte (`0.00` cabeça/corpo geral · `0.35` cabelo acima do crânio · `0.70` mãos/dedos · `1.00` pés/dedos)
5. **5 BlendShapes (`Shape Keys`) de Recuo Anti-Clipping:**
   - `Shrink_Torso`, `Shrink_Arms`, `Shrink_Hands`, `Shrink_Legs`, `Shrink_Feet` — recuam `2.5–3.2 cm` rumo ao eixo do osso com limite proporcional ao raio local (`<= 42%`) para zero auto-intersecção.
6. **Exportação:** Sempre em `scene.frame_set(1)` (Rest Pose, `Scale = (1,1,1)`, `Rotation = (0,0,0)`), `use_mesh_modifiers = False` (com Decimate/Weld pré-aplicados para preservar todos os 5 BlendShapes no FBX). Nunca sobrescreve GUIDs em `.fbx.meta` existentes.

---

## 3. Pipeline Blender — Armaduras Modulares IA (`slice_and_fit_ai_armor.py`)

**Script:** `BlenderSource/Scripts/slice_and_fit_ai_armor.py`

### Comando CLI
```bash
blender --background --python BlenderSource/Scripts/slice_and_fit_ai_armor.py -- \
  --input <caminho/armadura_ia.glb> \
  --set-id <set_id> \
  --mode <modular|full_outfit|rigid_socket> \
  [--master-male <caminho/Master_Male_182.fbx>] \
  [--master-female <caminho/Master_Female_172.fbx>] \
  [--out-dir <Game/Assets/Resources/Models/Equipment/Sets/set_id>] \
  [--render </tmp/verify_set_4view.png>]
```

### Regras de Encaixe, Corte Telescópico e Validação
1. **Conformação `_M` + Variante Automática `_F`:** Conforma a armadura monobloco IA sobre `Master_Male_182` garantindo **`+6 mm` de folga radial mínima** sobre a pele e gera `_F` (`Master_Female_172`) via `Surface Deform` / Lattice calibrado.
2. **Transferência Exclusiva do `Master_Body`:**
   - `Data Transfer` (`Nearest Face Interpolated`) exclusivo do corpo mestre.
   - Suavização `0.20 × 2` iterações.
   - **Rigid Island Lock:** placas/fivelas/ombreiras/cristais rígidos recebem 100% do peso do osso dominante para nunca dobrarem como borracha.
   - `Limit Total = 4`, `Clean = 0.01`.
3. **Corte Telescópico Macho/Fêmea (`mode = modular`) + Colarinho Interno `2 cm` `#0D0F14`:**
   - `Helm`: corte em `Neck + 1.0 cm`, tampa inferior escura.
   - `Chest`: `Neck` até `Hips - 3.5 cm`; mangas até `Wrist - 2.0 cm`.
   - `Legs`: `Hips + 3.0 cm` (recuo radial `-1.2 cm` nos `3 cm` superiores do cós para entrar sob o `Chest`) até `Foot + 3.0 cm`.
   - `Gloves`: `Wrist - 5.0 cm` (expansão `+4 mm` sobre a manga do `Chest`) até pontas dos dedos.
   - `Boots`: `Foot + 7.0 cm` (abraçando por fora a barra de `Legs`) até a sola.
   - `full_outfit`: pula o corte horizontal de `Hips` (túnicas/mantos longos sem fenda na cintura).
   - `rigid_socket`: malha rígida sem pesos, pivô alinhado ao socket (`Head`, `Left/RightShoulder`, `Spine2`), escala `1.00` (`_M`) e `0.92` (`_F`).
4. **Metadados Exportados (`<set_id>_metadata.json`):** `soleThickness` (m), `gloveOuterRadiusOffset` (m), flags `BodyCoverageMask` e lista de peças `_M.fbx` / `_F.fbx`.
5. **Teste de Estresse 5 Poses (`BVHTree.overlap`):** Testa **Idle**, **Overhead `145°`**, **Guarda `110°`**, **Passo `85°/95°`** e **Torção `40°`** contra o corpo com `Shrink_* = 1.0`; qualquer vértice colidente é empurrado **`+3 mm`** pela normal externa antes da exportação no `frame 1`.

---

## 4. Arquitetura Unity 6 URP (C# + Shader + UI 14 Corpos)

### 4.1 Core & Save (100% C# Puro)
- `Game/Assets/Scripts/Core/Characters/AvatarCustomizationData.cs`:
  - `AvatarCustomizationData`: `BodyPresetId` (`M01..M07`, `F01..F07`), `GenderArchetype` (`Male` | `Female`), `DisplayName` (3–16 chars Unicode validados), `ArcanaClassId` (`sucateiro` | `bio_alquimista` inicial → 22 classes), `CanonicalAllyId` (`Kael` | `Aelira`), e `EquippedArmorSetVisuals`.
  - `BodyCoverageMask` (`[Flags]`: `None`, `Torso`, `Arms`, `Hands`, `Legs`, `Feet`, `HideHair`, `HideHead`) + agregador puro de slots equipados (`AvatarCoverageRules`).
  - `AvatarPresetCatalog`: registro canônico dos 14 corpos base (`M01..M07` `1.82m`, `F01..F07` `1.72m`) e gerador de nomes cósmicos.
- `Game/Assets/Scripts/Backend/GameSession.cs` + `SaveRepository.cs` + `VpsSaveSync.cs`:
  - `PlayerSquad[0]` = **Avatar Customizado do Jogador** (líder ativo).
  - `PlayerSquad[1]` = **Protagonista Canônico (`Kael` ou `Aelira`)** portando `Espada do Destino (0/7)` e `Anel Dimensional`.
  - Persistido nos **4 slots locais** e no payload de sync da **VPS**, com migração retrocompatível automática para saves antigos.

### 4.2 Shader URP (`Game/Assets/Resources/Shaders/PD_ModularBodyPBR.shader`)
- `UniversalPipeline` PBR Lit, 100% compatível com **SRP Batcher** e **`MaterialPropertyBlock`** (`isReadable: 0` seguro).
- Lê `Vertex Color RGBA`:
  - Onde `_CoveredZones` (`R=Torso`, `G=Arms`, `B=Legs`) está ativo, mistura o albedo/roughness para a **Segunda Pele Tática Fosca (`#101218`)**.
  - Aplica `clip()` preciso nas bandas do canal `A` conforme `_DiscardMask` (`x = 0.35` cabelo, `y = 0.70` mãos, `z = 1.00` pés, `w =` cabeça inteira para elmos fechados).

### 4.3 Montador Modular (`Game/Assets/Scripts/Presentation/Characters/ModularAvatarEquipmentAssembler.cs`)
- **1 único `Animator` + `MasterSkeleton`** no root do Avatar (destrói qualquer `Animator` e esqueletos vazios vindos de prefabs de peças).
- Mapeia ossos via `Dictionary<string, Transform>` normalizando prefixos (`"mixamorig:"`, `"Armature|"`).
- Ao equipar qualquer dos 11 slots:
  - Resolve variante `_M` / `_F` pelo `GenderArchetype`.
  - Instancia apenas o `SkinnedMeshRenderer` em `EquippedMeshesRoot`, remapeia `smr.bones` + `rootBone = Hips` e fixa `localBounds = new Bounds(Vector3.zero, new Vector3(3f, 3f, 3f))`.
  - Props rígidos vão diretamente ao osso socket (`Head`, `LeftShoulder`/`RightShoulder`, `Spine2`).
  - Atualiza os 5 `BlendShapes` (`Shrink_*` = `0` ou `100`), o `MaterialPropertyBlock` (`_CoveredZones`, `_DiscardMask`), aplica `soleThickness` no Y do `VisualRoot` e repassa `gloveOuterRadiusOffset` (`Mesh.bounds.extents`) ao `CharacterWeaponAttachmentController.cs` (mantendo a inversão `180° Y` do escudo).
- Integrado no Gameplay, `SplitCharacterModalPanel` e `Hero3DInspectionStage` (sempre desarmado na vitrine: `ShowWeaponsOnStage = false`, `ClearWeapons()`).

### 4.4 Tela de Criação de Avatar (`Game/Assets/Scripts/Presentation/UI/CharacterCreation/`)
- Assets textless em `Game/Assets/Resources/UI/CharacterCreation/` (`9-Slice` com fallback USS/`PDDesignSystem`).
- Textos dinâmicos nos **7 idiomas** (`PT-BR`, `PT-PT`, `EN`, `FR`, `DE`, `ZH`, `AR`) via `LocalizationCatalog` / `MultiLanguageTextCatalog`.
- **Modal Esquerdo:** Toggle M/F, grade `2×7` dos 14 corpos (`Normal` / `Hover` / `Selected`) + seletor do Aliado Canônico (`Kael` / `Aelira`).
- **Centro 3D:** Palco desarmado (`ShowWeaponsOnStage = false`, `ClearWeapons()`) rodando `Idle_Authored_*` da classe G1 focada, rotação `360°` (arraste, slider curvo e `RS.x`) e zoom `Corpo ↔ Rosto` (`Scroll` / `RS.y`).
- **Modal Direito:** Cards G1 (`Sucateiro`, `Bio-Alquimista`), 4 barras de atributos, botão de preview da árvore das **22 Classes** e simulador ao vivo `< Traje Base #1A1D24 | Armadura G1 | Preview G5 >`.
- **Rodapé & Popup:** Input de nome Unicode (`3–16` chars) + gerador de nome cósmico + CTA abrindo modal central de confirmação.
- **Controles completos Teclado/Mouse + Gamepad (`DesktopInputRouter`):** `LB/RB`, `D-Pad/LS`, `RS`, `Y` (alternar traje), `X` (nome), `Start`/`Enter` (confirmar), `B`/`ESC` (voltar).
