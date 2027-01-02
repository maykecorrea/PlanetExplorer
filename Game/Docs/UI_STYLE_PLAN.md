# Planet Discover — Plano de Estilo da UI (Tema Cósmico)

> Regra do Mayke (t405u/t406u/t407u): **nada quadrado feio, sem aura, sem energia, sem cosmos, sem magia.**
> Toda superfície (painel, botão, selo, chip, slot) tem: forma chanfrada (nunca retângulo reto),
> aura/brilho, energia animada, fundo cósmico e um detalhe mágico (gema, runa, cometa, estrelas).
> Retratos **sem moldura**. Tudo **sob medida** ao conteúdo, padding na escala **8 / 12 / 16**.

## 1. Onde o tema mora

| Peça | Arquivo | O que faz |
|---|---|---|
| Base neon (única) | `Scripts/Presentation/UI/CosmicNeon/CosmicNeonTheme.cs` (veio de `feat/cosmic-neon-frame` 089d5be) | paleta-base ciano/violeta, vidro, textos, padding 8/12/16, chanfro/aura de painel, shader `UI/PD/CosmicNeon`, starfield |
| Tokens estendidos | `Scripts/Presentation/UI/CosmicTheme/CosmicTheme.cs` | **reusa** a base neon (`Cyan = CosmicNeonTheme.NeonCyan`, `Space8 = PadS`…) e só acrescenta ouro/raridade/energia, fontes, tempos e caminhos dos ícones reais |
| Folha global (única) | `Resources/UI/CosmicNeon.uss` | componentes `pd-neon-*` + extensões `pd-cosmic-*` (tipografia com brilho, scroll/slider/toggle/campos/tooltip, hover/press); carregada por último no `UIThemeAndPanelManager` |
| Pele UI Toolkit | `CosmicTheme/CosmicAuraFrame.cs` → `CosmicSkin` | desenha no `generateVisualContent` do próprio elemento (Painter2D), **antes do texto e atrás dos filhos**, sem criar filhos |
| Fábrica UITK | `CosmicTheme/CosmicUi.cs` | `Panel`, `Title`, `Badge`, `ResourceChip`, `ResourceIcon`, `EnergyButton`, `ItemSlot`, `Divider`, `AddHoverAura`, `EnterAnimation` |
| Migração automática | `CosmicTheme/CosmicThemeApplier.cs` | aplicada a todo painel registrado/aberto (exceto `Deferred`); botões → energia/vidro neon; cartões → vidro cósmico; caixas com borda → vidro tingido com a cor da borda |
| Superfície uGUI | `CosmicNeon/CosmicNeonGraphic.cs` + `Resources/Shaders/UI/UI_CosmicNeon.shader` (atalho: `CosmicTheme.AddNeonBehind(t, CosmicNeonStyle.X, nome)`) | um único shader/material neon para todo o HUD (Panel, Card, Tile, Keycap, Button, Tab, TitleUnderline, Scroll) |
| Moldura UITK de janela | `CosmicNeon/CosmicNeonFrameElement.cs` (`Wrap(host)`) | janelas montadas do zero (Atalhos, Bestiário) |
| Cartão do herói | `CompactSceneVitalsAndClassBarHud.cs` + `CosmicTheme/HeroIdentityCardInteraction.cs` | clicável → ficha do herói (tecla C) |

**Um sistema neon só**: não existe mais `CosmicAuraGraphic`, `UI_CosmicAura.shader` nem `CosmicTheme.uss` (removidos na unificação). `CosmicSkin` é a mesma linguagem neon aplicada *no próprio elemento* (sem filhos), para a migração automática de telas legadas.

Nenhuma imagem gerada: tudo é procedural (shader / Painter2D) ou arte que já está no projeto.

## 2. Design tokens

### Cores
| Token | Hex | Uso |
|---|---|---|
| `Void` | `#04060F` | fundo profundo |
| `GlassTop` → `GlassBottom` | `#131632` (90%) → `#060817` (94%) | gradiente do vidro cósmico |
| `Cyan` | `#36E0FF` | neon principal, foco, mana clara |
| `Violet` | `#8A5CFF` | segunda cor do gradiente das bordas / nebulosa |
| `Magenta` | `#E255FF` | destaque raro / mágico |
| `Gold` / `GoldDeep` | `#FFD36B` / `#C98A1E` | ação principal, gemas dos chanfros, títulos de recompensa |
| `Ember` | `#FF7A3D` | Super Baú / ultra lendário |
| `Mana` / `Life` | `#4F9BFF` / `#FF3B5C` | MP / HP, perigo |
| `TextTitle` / `TextBody` / `TextMuted` | `#EAF7FF` / `#C4D2EC` / `#8A97B8` | hierarquia de texto |
| `TextOnGold` | `#1A1004` | texto sobre botão ouro |

Raridade (`CosmicTheme.RarityColor`): Normal `#B9C9E0` · Raro `#4FC8FF` · Épico `#C27BFF` · Lendário `#FFC44A` · Ultra `#FF8A3C` · Único `#FFD23C`.

### Espaço, forma, aura
- Espaço: **4** (micro) · **8** · **12** · **16**. Nada de 20/24/30 soltos.
- Chanfro: painel 14 · botão 10 · slot 12 (≈14% do lado) · selo 6. Limitado a 35% do menor lado.
- Borda: painel 1,6 px (+ filete interno 1 px a 5 px da borda) · pequenos 1,25 px.
- Aura (vaza para fora sem mexer no layout): painel 18 · botão 14 · slot 14 · selo 8.

### Tipografia (canvas 1920×1080)
Título 20 bold + brilho (text-shadow 8–10 px) · Nome 18 · Valor 14–15 bold + brilho da cor · Corpo 12–13 · Pequeno 10–11. Letter-spacing 1–1,5 px em títulos/botões.

### Movimento
- Bordas: 2 cometas correndo pelo contorno (0,12 volta/s) + gradiente ciano↔violeta respirando; aura pulsa (1,7 rad/s).
- Botão de energia: faixa de brilho diagonal atravessando (0,33/s) + fluxo de ruído; hover: aura +40%, escala 1,03; press: 0,97.
- Estrelas cintilando, nebulosa derivando devagar.
- Entrada de painel: fade + desce 16–28 px + escala 0,96→1 com OutBack, 320 ms; linhas com atraso de 70 ms.
- Repaint UITK a ~30 fps (selos a ~15 fps) só enquanto visível. **Modo leve** (`PD_LOWSPEC`/render por software): tudo estático, sem transições.

## 3. Componentes

| Componente | Como fazer | Estado |
|---|---|---|
| Painel de vidro cósmico | `CosmicUi.Panel(accent)` / `CosmicSkin.Attach(el, Panel, accent)` / uGUI `CosmicTheme.AddNeonBehind(t, CosmicNeonStyle.Panel, nome)` | ✅ |
| Borda neon animada com gradiente correndo | embutida em toda pele (cometas + gradiente) | ✅ |
| Botão (hover/press/brilho) | `CosmicUi.EnergyButton(text, accent, onClick)`; legados migram sozinhos | ✅ |
| Selo / badge de raridade | `CosmicUi.Badge(text, rarityColor, out label)` + `RecolorBadge` | ✅ |
| Chip de recurso com ícone real | `CosmicUi.ResourceChip(iconPath, valor, tooltip, accent, out lbl, 32–40)`; ícones com fundo preto viram medalhão | ✅ |
| Slot de inventário com glow de raridade | `CosmicUi.ItemSlot(tex, tier, size)` (arte `loot_slot_tier*` + brilho radial pulsante) | ✅ (usar na ficha quando a branch dela integrar) |
| Filete neon com losango | `CosmicUi.Divider(accent)` / uGUI `CosmicNeonStyle.TitleUnderline` | ✅ |
| Tooltip | nativo UITK estilizado no USS; uGUI: `CosmicNeonStyle.Card` (ver cartão do herói) | ✅ |
| Scrollbar / slider / toggle / campo | USS global (neon fino, gema no slider, runa no toggle, foco ciano) | ✅ |
| Entrada animada | `CosmicUi.EnterAnimation(el, delayMs, fromY)` | ✅ |
| Barras HP/MP com brilho líquido e trilha de dano | já existem (`LiquidVitalBarView` + `UI_LiquidVitalBar.shader`) — manter, só envolver no dock com a pele | 🔜 dock inferior |
| Abas | botões de aba migram (energia na ativa, vidro neon nas outras) | ✅ automático |
| Toasts de loot | `fix/hud-minimapa-itens` está refazendo → adotar `CosmicNeonGraphic` (Card/Tile) + texto na cor da raridade | ⏳ outra branch |
| Diálogo / modal | `StoryDialogue` migrado automático; modais novos: `CosmicUi.Panel` | ✅ |
| Tela de login | `fix/login-signup` está mexendo → adotar depois (ver §5) | ⏳ outra branch |
| Loading | `MapTransitionLoadingController` (uGUI, arte de loading do Flow): só moldura/legenda com `CosmicNeonGraphic` | 🔜 |
| Partículas de estrelas sutis | dentro do vidro (shader/Painter2D) — sem sistema de partículas extra | ✅ |

## 4. Telas

### Migradas nesta branch (`feat/ui-cosmic-theme`)
| Tela | Como |
|---|---|
| Cartão do herói (HUD topo-esquerdo) | refeito à mão: vidro cósmico, nome com brilho + selo **Nv.**, classe ouro, filete, chips com **ícones reais** de Soberanos/Metais/Minerais + valor, tooltip com o nome; clique → ficha (C); botão direito → retrato |
| Baú do Tesouro (comum e Super) | refeito à mão: **no topo, compacto, sem escurecer**; título e selo da faixa lado a lado; chips com imagem real de Soberanos e Pó de Cristal (36 px); itens em slot mágico de **100 px** com glow da raridade; COLETAR com energia; entrada animada |
| Anão (hub, loja, ferreiro) | automático (`CosmicThemeApplier`) |
| Party & Trusts, Classes & Divindades, Equipamento | automático |
| Hangar, Mapa Estelar / Comércio, Diálogo de história | automático |
| Combate FFXI / Admin, Base/Fazenda/Mina, PvP, Diário, Inventário&Craft | automático (mesma regra, ao registrar/abrir) |
| Tooltips, scroll, slider, toggle, campos de todas as telas UITK | USS global |

### Adiadas de propósito (outra branch mexendo agora) — `CosmicThemeApplier.Deferred`
| Tela | Branch | O que fazer ao integrar |
|---|---|---|
| Ficha / Inventário (`SplitCharacterModal`) | `fix/ficha-inventario` | ver §5 |
| Bestiário (`BestiaryCodex`) e Atalhos (uGUI) | `feat/cosmic-neon-frame` (**já integrada aqui**) | já usam `CosmicNeonFrameElement`/`CosmicNeonGraphic`; ficam em `Deferred` só para a pele automática não pintar por cima da moldura neon |
| Login / Menu / Criação / Prólogo | `fix/login-signup` | ver §5 |
| Seleção de Idioma (`LanguageSelection`) | nativa (`CosmicUi`/`CosmicSkin`) | mantida em `Deferred` para preservar destaque ativo |
| Vitrine de Montarias (`MountShowcase`) | `MountShowcaseModal.uss` | mantida em `Deferred` (Obsidian puro dedicado) |
| Mercado Global (`GlobalMarket`) | `GlobalMarketModal.uss` | mantida em `Deferred` (Obsidian puro dedicado) |
| Minimapa, barra lateral, feed de loot (uGUI) | `fix/hud-minimapa-itens` | ver §5 |

### Próximas (uGUI do HUD, não pegas por outra branch)
Dock inferior (HP/MP/EXP/skills), rastreador de missões, barra da party, cabeçalho do alvo, banner de checkpoint, prompt de interação, loja Koor (uGUI), seletor de retrato: trocar `HudUiKit.AddFrame(...)` por `CosmicTheme.AddNeonBehind(...)` (Panel/Card/Tile) mantendo as artes do Flow onde elas são o conteúdo (ícones, retratos), não a caixa.

## 5. Como cada branch adota o tema (sem reescrever nada delas)

Regras gerais (valem para todas):
1. Remover o painel da lista `CosmicThemeApplier.Deferred` (uma linha) — a migração automática passa a valer.
2. UITK feito à mão: trocar `backgroundColor + border*` inline por `CosmicSkin.Attach(el, CosmicSurface.Panel|Badge|Slot|Energy, cor)` ou `CosmicUi.*`; janela inteira nova: `CosmicNeonFrameElement.Wrap(host)`. Para manter algo intocado: classe `pd-cosmic-skip`.
3. uGUI: trocar `HudUiKit.AddFrame(rt, Tex...)`/`Image` chapada por `CosmicTheme.AddNeonBehind(rt, CosmicNeonStyle.X, "Nome")`. Nunca criar outro shader/paleta neon.
4. Ícones de recurso: `CosmicTheme.IconSovereigns / IconMetals / IconMinerals / IconCrystalDust` (+ `CosmicUi.ResourceIcon`/`ResourceChip`, 32–40 px). Nada de □ ✦ 🪙.
5. Cores: `CosmicTheme.*` / `CosmicNeonTheme.*` / `CosmicTheme.RarityColor(tier)`; padding só `Space8/12/16`.

### Lista por branch
| Branch | Arquivos dela | O que mudar para adotar |
|---|---|---|
| `feat/cosmic-neon-frame` (089d5be) | `CosmicNeon/*`, `UI_CosmicNeon.shader`, `CosmicNeon.uss`, `HudShortcutsMenu`, `BestiaryCodexPanel` | **Já integrada** nesta branch (merge e9cb157). Nada a fazer; é a base única. Commits novos dela devem continuar usando `CosmicNeonTheme` e acrescentar classes em `CosmicNeon.uss` (não criar outra folha). |
| `fix/ficha-inventario` | `SplitCharacterModalPanel`, `InventorySidebarLayout`, `CommonPanels.uss` | (a) tirar `ExclusivePanelId.SplitCharacterModal` de `Deferred`; (b) slots do inventário/equipamento → `CosmicUi.ItemSlot(tex, tier, size)` (glow da raridade); (c) moldura da janela → `CosmicNeonFrameElement.Wrap` ou `CosmicSkin.Attach(...Panel)`; (d) moedas da ficha → `CosmicUi.ResourceChip` com ícones reais; (e) em `CommonPanels.uss`, remover `border-radius`/`background-color` chapados das caixas da ficha (a pele desenha). |
| `fix/hud-minimapa-itens` | `LootFeed*`, `AionStyleGameHudOverlay`, `KharDunHudMinimap`, `HudSideItemsDock`, `HudRightRailStyle` | uGUI: (a) toasts do feed de loot → `CosmicTheme.AddNeonBehind(toast, CosmicNeonStyle.Card, "ToastAura")` + nome na `RarityColor`, ícone do item ≥40 px; (b) moldura do minimapa → `AddNeonBehind(..., Panel)` (retrato/mapa sem moldura extra); (c) slots da doca lateral → `CosmicNeonStyle.Tile`; (d) trocar cores soltas de `HudRightRailStyle` por `CosmicTheme.Cyan/Violet/Gold`. |
| `feat/cursor-mana-aura` | `GameCursorTheme`, `SettingsModalPanel` | (a) cursor continua dela (o cartão do herói não troca cursor; só hover/pop); (b) `ExclusivePanelId.Settings` já saiu de `Deferred` (`CosmicThemeTests.cs:236`); (c) cores da aura do cursor = `CosmicTheme.Mana/Cyan/Violet`. |
| `feat/skill1-mana-hints` | `SettingsModalPanel`, `AionStyleGameHudOverlay` | (a) dica de mana/skill → `CosmicTheme.AddNeonBehind(hint, CosmicNeonStyle.Card, "HintAura")`, texto `TextTitle` + brilho `Mana`; (b) `Settings` já saiu de `Deferred` (`CosmicThemeTests.cs:236`). |
| `fix/login-signup` (5a45f5f) | `LoginAndMainMenuPanel` | (a) tirar `Login`, `MainMenu`, `HeroCreation`, `PrologueIntro` de `Deferred`; (b) botões principais → `CosmicUi.EnergyButton` (ouro para "Entrar/Jogar"); (c) campos de texto já ganham o estilo global (foco ciano, cantos assimétricos); (d) cartão do formulário → `CosmicNeonFrameElement.Wrap(form)`. |
| `modal-input-block` (91c15cf) | `HudShortcutsMenu`, `UIThemeAndPanelManager`, `GameplayTutorialOverlay` | Conflito só de texto em `UIThemeAndPanelManager` (as 2 linhas dela ficam perto de `OpenExclusive`; as minhas são a chamada `CosmicThemeApplier.ApplyToPanel` + carga da folha) — manter as duas. Tutorial overlay: caixa → `CosmicSkin.Attach(box, Panel, Cyan)`. |

### Estado na `integ/build-3011`
Todas as branches da lista acima (menos `feat/cursor-mana-aura`, que entra depois) já estão integradas.
- **Aplicado:** `fix/hud-minimapa-itens` (d): `HudRightRailStyle.NeonCyan/NeonViolet/TextBright` agora são `CosmicTheme.Cyan/Violet/TextTitle` (uma paleta só no trilho direito).
- **Ainda pendente (precisa de captura antes/depois, não entra às cegas):** tirar `SplitCharacterModal`, `Login`, `MainMenu`, `HeroCreation`, `PrologueIntro` de `Deferred` (as duas branches têm arte própria aprovada e o `CosmicThemeTests` trava esse estado); `Settings` já fora de `Deferred` (em `CosmicThemeApplier.Deferred` ficam apenas `SplitCharacterModal`, `BestiaryCodex`, `Login`, `MainMenu`, `HeroCreation`, `PrologueIntro`, `LanguageSelection`, `MountShowcase`, `GlobalMarket`); aura da dica de mana (já tem vidro/glow próprios); caixa do tutorial (moldura ornamentada aprovada); toasts/minimapa/doca com `CosmicNeonGraphic` (o feed já foi refeito chanfrado em f55df57); trocar ✦ decorativos por ícones reais.

## 6. Checklist de revisão (toda tela nova)
- [ ] Nenhuma caixa reta: tudo chanfrado com aura.
- [ ] Há energia (cometa/faixa/pulso) e cosmos (nebulosa/estrelas) visíveis.
- [ ] Ícone real no lugar de símbolo de texto (□ ✦ 🪙) sempre que existir arte.
- [ ] Padding 8/12/16, tamanho sob medida, nada gigante.
- [ ] Retrato sem moldura.
- [ ] Modo leve continua legível (estático).
- [ ] Captura antes/depois revisada.
