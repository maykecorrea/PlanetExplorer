# Mundo dos Sonhos (Rest do acampamento) — feat/dream-world

> "O casulo não quebra para te destruir — quebra porque você ficou grande demais para a casca."

## Fluxo
1. **[F] Rest** num acampamento de Khar-Dûn (A/B/C): cura 100% como antes (toast + SFX), e então
   `KharDunSceneRuntimeController.TryBeginDreamFromCamp` grava um `DreamReturnTicket` (cena, mapId, socket,
   pés X/Y/Z, yaw) e chama `DreamWorldDirector.BeginDream`.
2. Loading em vídeo `dream_<tier>.mp4` (fallback: nebulosa onírica procedural do tier) → `Scene_DreamWorld`.
3. `DreamWorldSceneRuntimeController` constrói o mundo **procedural** (~500×500 m, nada de arte reaproveitada),
   traz o Portador, **Koor** (se recrutado/na party) e o **pet**.
4. Sono aleatório **20 s – 5 min**; nos últimos **8 s** a vinheta pulsa. Botão **ACORDAR** a qualquer momento.
5. Acordar → loading `dream_wake.mp4` → volta para a **mesma cena, posição e rotação** (`PendingDreamReturn`
   consumido no spawn do herói como um retorno de jornada: parceiro reposicionado junto).

## Progressão por Cristais do Destino (contados em `MainStory.CollectedSwordFragmentNames`)
| Cristais | Tier | O que muda |
|---|---|---|
| 0–2 | **Sonho Errante** | sem combate; paredes falsas (atravessa e é levado a outra região), **porta solta** (frente → Biblioteca, verso → Casulo), **vaso falante** (1 frase absurda 1,5 s → flash branco/roxo → Jardim das Ampulhetas), Baús Oníricos modestos |
| 3–6 | **Sonho Lúcido** | **[Z] Anel Dimensional**: revela as 2 pontes invisíveis (até o Coração do Casulo), estabiliza os 3 portais que saltam (e mostra para onde levam), +30 s de sono por pulso (máx. +120 s) |
| 6 | Lúcido + **fissuras violetas** | fissuras no chão e no ar + céu rasgado avisam o pesadelo |
| 7 | **Pesadelo** | combate ativo: **Ecos de Malakor** (manto da Noite Eterna, meia-máscara dourada, olhos carmesins, golpe telegrafado); Noite Eterna (céu/névoa/luzes carmesins); o Salão das Portas vira **abismo** com pilares e **Baús do Abismo** raros; [Espaço] ataca; morrer **só acorda**, sem penalidade |

## Regiões
Ilha da Fogueira Que Não Queima (spawn; fogo de cristal violeta, pedras em órbita) · Jardim das Ampulhetas ao
Contrário (areia sobe, xícara gigante com lago) · Biblioteca da Escada Sem Fim (58 degraus em espiral; o arco do topo
devolve ao pé; cubo de Escher) · Salão das Portas Soltas (labirinto de paredes, algumas falsas; porta de duas faces;
vaso) · Mar Que Cai Para Cima (cachoeiras invertidas, ilhas de cabeça para baixo, coluna de gravidade até a Ilha do
Céu, campo de queda lenta) · Coração do Casulo (casulo gigante girando, asas de borboleta, citação). No céu: baleia
celeste, chave gigante, lua-olho com anel, rochas orbitando. Cair no vazio = flash e o sonho te devolve.

## Integrações / regras
* **Save:** `SaveRepository.Save` recusa enquanto `DreamWorldState.IsDreaming` (o último save é o do mundo real).
  `SaveRepository.Load` chama `DreamWorldState.ForceAwake()` (o save manda na cena/posição).
* **Morte no Pesadelo:** HP do sonho é separado (200); morrer → `NightmareDeath` → acorda com HP cheio, loot mantido.
* **Pré-carregamento:** perto do acampamento (14 m) o vídeo do sonho fica preparado; no sonho `dream_wake` fica
  preparado o tempo todo e a cena de volta estaciona nos últimos ~25 s de sono (não no Pesadelo/combate).
* Sem menus/HUD de pausa no sonho (HUD próprio `DreamHud`; o mundo nunca pausa).

## Pontos de contato com outros ramos
* **fix/no-pause-menus (fab959e2):** ambos mexem no topo de `KharDunSceneRuntimeController.Update`
  (aqui só `EnsurePreloadRegistration()` na 1ª linha — resolver mantendo as duas). O sonho não abre menus:
  `MenuWorldRules` não é consultado no `Scene_DreamWorld`; o HUD do sonho não pausa nada (coerente com o ramo).
* **fix/companion-follow (/var/tmp/pe_companion, 66e30962):** o retorno do sonho entra pelo caminho
  `spawnedFromReturnJourney` do spawn do herói (~l.1396 aqui; o ramo reescreve ~l.1423) e o
  `NotifyCompanionsHeroRelocated(SceneInit)` desse ramo já reposiciona Koor/pet. No sonho, Koor é instanciado de
  `Models/Characters/Legendaries/Legendary_02_ValeriusKorr` com follow próprio (reaparece se > 25 m, como o escort);
  após o merge pode trocar por `HeroRuntimeSpawnAndLocomotion.SpawnRuntimePartnerActor` + `CompanionEscortService`.

## Decisões (escolhidas pelo que mais combina com o lore)
* 0 cristais também sonha (Errante) — o jogo começa com 0.
* Só o Rest dos acampamentos de Khar-Dûn sonha; descanso da Nave-Mãe inalterado.
* O Anel Dimensional usa **[Z]** (mesma tecla de Vael-Mora); fora do Lúcido ele só "pisca" com uma fala.
* 6 cristais = Lúcido com fissuras (o aviso); o Pesadelo só com os 7.
* Vaso leva sempre ao Jardim das Ampulhetas; paredes falsas giram entre 5 regiões; portais instáveis saltam 5–9 s.
* Recompensas: Errante 12–37 Soberanos + 3–9 Pó + 1 poção; Lúcido 25–55 + 6–14 + 1 poção; Baú do Abismo (só Pesadelo)
  150–260 + 40–70 + 2 poções raras.

## Testes
`Assets/Tests/EditMode/DreamWorldAndLoadingVideoTests.cs` (tiers/clipe por cristais, timer 20–300, extensão lúcida,
vinheta, retorno exato, save/ForceAwake, fallback sem vídeo, ordem de candidatos, ativação mínima, regras de
predição/cancelamento/orçamento, teleportes, construção do mundo).
Capturas: `-executeMethod PlanetDiscover.Editor.DreamWorldCapture.Run` → `/var/tmp/dream_caps/`.
Impacto do pré-load: `-executeMethod PlanetDiscover.Editor.DreamWorldCapture.RunPreloadImpact` → `preload_impact.txt`.

## Passe de arte (dez/2026)
Detalhes vivos em `Docs/DreamArt/ART_PASS_NOTES.md`.
* **Kit Blender próprio** — `Docs/DreamArt/dream_world_assets.py` (Blender 5.3, por script, sem arte reaproveitada) →
  `Resources/Models/Dream/DreamKit.fbx` (39 peças `Nome_LOD0/LOD1`): portas ornamentadas soltas (DoorFrame/DoorLeaf),
  WallPanel (salão das portas), StairStep (escada espiral impossível), HourglassFrame, Cocoon orgânico, IslandA/B/C
  erodidas + raízes, livros, baú, chave, viga, pilar. Bevels; AO e máscara de aresta convexa assados em vertex color; LOD1 por decimate.
  `DreamKit` carrega com `LoadAsync`; `DreamWorldBuilder.Kit()` monta LODGroup (0.12 / 0.0015) e colisores.
* **Material** `PD_DreamIridescent`: relevo fbm triplanar, rachaduras Voronoi de domínio torcido só em manchas, cavidade escura
  (AO assado), rim emissivo fino na aresta ponderado por fresnel, rebote (`_DreamBounce`) nas faces de baixo, light layers.
* **Atores**: rim + fill que seguem o herói na light layer 5 (só herói/Koor/pet a recebem), cubemap de reflexo gerado da paleta,
  ambiente trilight por fase.
* **Paleta** `DreamPalette` (Errante violeta/azul + ouro · Lúcido ciano/turquesa + prata · Pesadelo carmesim escuro/preto +
  verde-doentio/âmbar), com pós (split toning, SMH, exposição) por fase; fissuras do céu raras e finas.
* **Atmosfera**: 3 camadas de névoa `PD_DreamFogLayer` (soft-depth), god rays `PD_DreamLightShaft` a partir da lua, 2 sistemas de poeira.

## Performance da entrada no sonho
* Cena via `LoadSceneAsync` (`LoadingPreloadDirector`/`MapTransitionLoadingController`); `LoadScene` síncrono só em fallbacks.
* Mundo montado por `DreamBudget.Run(rotina, 4 ms/frame)`; `LoadingSceneReadyGate` segura o fade do loading (máx. 25 s) até terminar.
* Sem `Resources.Load`/`Shader.Find` síncronos no início: shaders do sonho, kit, modelos, clipes do herói, espada e o shader
  da nebulosa do loading vêm por `LoadAsync`/warm-up espalhado (`shadersSync=0`).
* Atores fatiados: herói / Koor (instância, clipes, perfil, texturas da Lâmina de Lava, espada, pé) — cada etapa num frame.
  A textura procedural da Lâmina de Lava (`LavaBladeLook`) custava ~1,6 s num frame só no editor: busca Voronoi 5×5 + geração fatiada.
* Medições e o que é só do editor: ver `Docs/DreamArt/ART_PASS_NOTES.md`.
