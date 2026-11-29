# Planet Discover — Plano de Estilo da UI (Tema Cósmico)

> Regra do Mayke (t405u/t406u/t407u): **nada quadrado feio, sem aura, sem energia, sem cosmos, sem magia.**
> Toda superfície (painel, botão, selo, chip, slot) tem: forma chanfrada (nunca retângulo reto),
> aura/brilho, energia animada, fundo cósmico e um detalhe mágico (gema, runa, cometa, estrelas).
> Retratos **sem moldura**. Tudo **sob medida** ao conteúdo, padding na escala **8 / 12 / 16**.

## 1. Onde o tema mora

| Peça | Arquivo | O que faz |
|---|---|---|
| Tokens | `Scripts/Presentation/UI/CosmicTheme/CosmicTheme.cs` | cores, espaço, chanfros, auras, fontes, tempos, caminhos dos ícones reais, cores de raridade |
| Folha global | `Resources/UI/CosmicTheme.uss` | carregada por último no `UIThemeAndPanelManager`; tipografia com brilho, scroll/slider/toggle/campos/tooltip, hover/press |
| Pele UI Toolkit | `CosmicTheme/CosmicAuraFrame.cs` → `CosmicSkin` | desenha no `generateVisualContent` do próprio elemento (Painter2D), **antes do texto e atrás dos filhos**, sem criar filhos |
| Fábrica UITK | `CosmicTheme/CosmicUi.cs` | `Panel`, `Title`, `Badge`, `ResourceChip`, `ResourceIcon`, `EnergyButton`, `ItemSlot`, `Divider`, `AddHoverAura`, `EnterAnimation` |
| Migração automática | `CosmicTheme/CosmicThemeApplier.cs` | aplicada a todo painel registrado/aberto (exceto `Deferred`); botões → energia/vidro neon; cartões → vidro cósmico; caixas com borda → vidro tingido com a cor da borda |
| Superfície uGUI | `CosmicTheme/CosmicAuraGraphic.cs` + `Resources/Shaders/UI/UI_CosmicAura.shader` | mesma linguagem no HUD (uGUI), via shader procedural (SDF chanfrado) |
| Cartão do herói | `CompactSceneVitalsAndClassBarHud.cs` + `CosmicTheme/HeroIdentityCardInteraction.cs` | clicável → ficha do herói (tecla C) |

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
| Painel de vidro cósmico | `CosmicUi.Panel(accent)` / `CosmicSkin.Attach(el, Panel, accent)` / uGUI `CosmicAuraGraphic.AddBehind(t, Panel, accent)` | ✅ |
| Borda neon animada com gradiente correndo | embutida em toda pele (cometas + gradiente) | ✅ |
| Botão (hover/press/brilho) | `CosmicUi.EnergyButton(text, accent, onClick)`; legados migram sozinhos | ✅ |
| Selo / badge de raridade | `CosmicUi.Badge(text, rarityColor, out label)` + `RecolorBadge` | ✅ |
| Chip de recurso com ícone real | `CosmicUi.ResourceChip(iconPath, valor, tooltip, accent, out lbl, 32–40)`; ícones com fundo preto viram medalhão | ✅ |
| Slot de inventário com glow de raridade | `CosmicUi.ItemSlot(tex, tier, size)` (arte `loot_slot_tier*` + brilho radial pulsante) | ✅ (usar na ficha quando a branch dela integrar) |
| Filete neon com losango | `CosmicUi.Divider(accent)` / uGUI `CosmicSurface.Divider` | ✅ |
| Tooltip | nativo UITK estilizado no USS; uGUI: selo `CosmicSurface.Badge` (ver cartão do herói) | ✅ |
| Scrollbar / slider / toggle / campo | USS global (neon fino, gema no slider, runa no toggle, foco ciano) | ✅ |
| Entrada animada | `CosmicUi.EnterAnimation(el, delayMs, fromY)` | ✅ |
| Barras HP/MP com brilho líquido e trilha de dano | já existem (`LiquidVitalBarView` + `UI_LiquidVitalBar.shader`) — manter, só envolver no dock com a pele | 🔜 dock inferior |
| Abas | botões de aba migram (energia na ativa, vidro neon nas outras) | ✅ automático |
| Toasts de loot | `fix/hud-minimapa-itens` está refazendo → adotar `CosmicAuraGraphic` (Badge, cor da raridade) | ⏳ outra branch |
| Diálogo / modal | `StoryDialogue` migrado automático; modais novos: `CosmicUi.Panel` | ✅ |
| Tela de login | `fix/login-signup` está mexendo → adotar depois (ver §5) | ⏳ outra branch |
| Loading | `MapTransitionLoadingController` (uGUI, arte de loading do Flow): só moldura/legenda com `CosmicAuraGraphic` | 🔜 |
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
| Bestiário (`BestiaryCodex`) e Atalhos (uGUI) | `feat/cosmic-neon-frame` | ver §5 |
| Login / Menu / Criação / Prólogo | `fix/login-signup` | ver §5 |
| Configurações (`Settings`) | `feat/cursor-mana-aura`, `feat/skill1-mana-hints` | ver §5 |
| Minimapa, barra lateral, feed de loot (uGUI) | `fix/hud-minimapa-itens` | ver §5 |

### Próximas (uGUI do HUD, não pegas por outra branch)
Dock inferior (HP/MP/EXP/skills), rastreador de missões, barra da party, cabeçalho do alvo, banner de checkpoint, prompt de interação, loja Koor (uGUI), seletor de retrato: trocar `HudUiKit.AddFrame(...)` por `CosmicAuraGraphic.AddBehind(...)` (Panel/Badge/Slot) mantendo as artes do Flow onde elas são o conteúdo (ícones, retratos), não a caixa.

## 5. Como cada branch adota o tema (sem reescrever nada delas)

1. Remover o painel da lista `CosmicThemeApplier.Deferred` (uma linha) — a migração automática passa a valer.
2. Onde a tela cria caixas à mão: trocar `backgroundColor + border*` inline por `CosmicSkin.Attach(el, CosmicSurface.Panel|Badge|Slot, cor)` (ou `CosmicUi.*`). Para manter algo como está: classe `pd-cosmic-skip`.
3. uGUI: trocar `HudUiKit.AddFrame(rt, Tex...)`/`Image` chapada por `CosmicAuraGraphic.AddBehind(rt, superfície, cor)`.
4. Ícones de recurso: usar `CosmicTheme.IconSovereigns / IconMetals / IconMinerals / IconCrystalDust` (+ `CosmicUi.ResourceIcon`).
5. Cores: usar `CosmicTheme.*` e `CosmicTheme.RarityColor(tier)` no lugar de `new Color(...)` soltos.

## 6. Checklist de revisão (toda tela nova)
- [ ] Nenhuma caixa reta: tudo chanfrado com aura.
- [ ] Há energia (cometa/faixa/pulso) e cosmos (nebulosa/estrelas) visíveis.
- [ ] Ícone real no lugar de símbolo de texto (□ ✦ 🪙) sempre que existir arte.
- [ ] Padding 8/12/16, tamanho sob medida, nada gigante.
- [ ] Retrato sem moldura.
- [ ] Modo leve continua legível (estático).
- [ ] Captura antes/depois revisada.
