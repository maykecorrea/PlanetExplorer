# Ícones de status (efeito → arte)

Fonte única no código: `StatusEffectIconCatalog` (`Assets/Scripts/Presentation/StatusEffects/`). Artes importadas por `build_status_icons.py` (nesta pasta) para `Resources/Textures/UI/StatusEffects/fx_<efeito>.png` (128 px, alpha limpo, mipmaps, crunch).

Pastas-fonte (repo): `BlenderSource/icones DEBUFF/extracted/` (16 debuffs dedicados) e `BlenderSource/ICONESEFEITO BUFF -DEBUFF/` (18 brilhantes: buffs + fallback).

Aro por elemento (paleta de dano): Fogo laranja `#FF6B35`, Gelo ciano `#52D6FF`, Veneno verde `#7AE552`, Raio violeta `#A77BFF`, Cósmico magenta `#E255FF`, Físico branco (único uso de branco), Cura menta `#38E89E`.

| Efeito | Tipo | Arquivo | Arte-fonte | Aro | Motivo |
|---|---|---|---|---|---|
| Doom | debuff | fx_doom.png | Mechanical skull doom countdown | Cosmic | Caveira mecânica com contagem: Sentença (3 turnos até 0 HP). |
| Petrify | debuff | fx_petrify.png | Petrify status effect icon | Ice | Estátua de pedra/cristal: Cristalização. |
| Stop | debuff | fx_stop.png | Frozen clockwork gear | Ice | Engrenagem de relógio congelada: Estase (congela CT/ação/movimento). |
| Stun | debuff | fx_stun.png | Cosmic vortex game status icon | Lightning | Espiral dourada girando: tontura/Atordoamento. |
| Sleep | debuff | fx_sleep.png | Crescent mask in blue spores | Ice | Máscara lunar entre esporos azuis: Hibernação. |
| Charm | debuff | fx_charm.png | Neural charm debuff icon | Cosmic | Coração/cérebro rosa enlaçado: Sedução Neural. |
| Confuse | debuff | fx_confuse.png | Cyber-cranial core sparking | Lightning | Núcleo craniano em curto-circuito: Confusão. |
| Immobilize | debuff | fx_immobilize.png | Immobilized boot gravity | Cosmic | Bota presa por gravidade: Imobilizado. |
| Disable | debuff | fx_disable.png | Cyber gauntlet paralyzed by electricity | Lightning | Manopla paralisada por choque: Travamento Motor. |
| Silence | debuff | fx_silence.png | Silence status effect icon | Cosmic | Cadeados/correntes sobre runa vocal: Silêncio. |
| Blind | debuff | fx_blind.png | Cyber visor status effect icon | Lightning | Visor ciber escurecido: Cegueira Óptica. |
| Berserk | debuff | fx_berserk.png | Berserk neural blood-rage | Physical | Máscara rubra com raios: Fúria Neural (ataque físico). |
| Toad | debuff | fx_toad.png | Toad crystal mutation | Poison | Sapo cristalino: Mutação. |
| Undead | debuff | fx_undead.png | Necro-virus skull | Poison | Caveira necro-viral: Necro-Vírus (curas causam dano). |
| Slow | debuff | fx_slow.png | Hourglass slowed in temporal mire | Ice | Ampulheta pingando no lodo temporal: Desaceleração. |
| Burn | debuff | fx_burn.png | Glowing solar plasma flame emblem | Fire | Emblema de chama de plasma: Queimadura. |
| Poison | debuff | fx_poison.png | Poison biohazard chalice | Poison | Cálice biohazard fumegante: Radiação/Veneno. |
| Pressagio | debuff | fx_pressagio.png | Glowing cosmic skull (zodíaco) | Cosmic | Caveira com relógio zodiacal: Presságio (aura de mau agouro, -25% defesas). |
| Atheist | debuff | fx_atheist.png | Arcane crystal eye nullification | Cosmic | Olho arcano selado: Corte de Sinal (Sintonia = 0). |
| Reraise | buff | fx_reraise.png | Glowing skull rising from chalice | Heal | Caveira ressurgindo do cálice: Backup Vital (revive). |
| Shield | buff | fx_shield.png | Glowing sci-fi vocal rune | Physical | Selo rúnico circular fechado: Escudo Protetor. |
| Protect | buff | fx_protect.png | Glowing horned war-helm crest | Physical | Elmo de guerra: Campo Físico (-33% dano físico). |
| Shell | buff | fx_shell.png | Shattered arcane star sigil | Cosmic | Estrela arcana em aro blindado: Campo Arcano (-33% dano mágico). |
| Reflect | buff | fx_reflect.png | Glowing quantum clock | Cosmic | Relógio quântico brilhante: Espelho de Fase (rebate magia). Buff pequeno com aro magenta; parece com o Stop (engrenagem), por isso Stop é debuff ciano e Reflect fica magenta. |
| Haste | buff | fx_haste.png | Electric shock burst sigil | Lightning | Raio dourado/azul com rastros girando: velocidade/Aceleração (lê como "rápido", nada de relógio). |
| Regen | buff | fx_regen.png | Glowing crystalline heart pierced | Heal | Coração de cristal: Nanoregeneração. |
| Faith | buff | fx_faith.png | Glowing celestial eye | Cosmic | Olho celeste: Super-Sintonia. |
| Float | buff | fx_float.png | Glowing crescent moon | Ice | Lua com cristais flutuando: Antigravidade. |
| Invisible | buff | fx_invisible.png | Glowing cosmic crystal mask | Cosmic | Máscara de cristal: Camuflagem. |

## Haste × Stop (decisão)
O relógio quântico lia como "tempo parado" = Stop. Revisadas as 34 artes (29 de efeitos + as 5 `fx_spare_*`): nenhuma reserva comunica velocidade (ampulheta = tempo/Slow; as outras são trava, sapo, caveira e espada). A melhor leitura de velocidade é o **raio dourado/azul com rastros** (`Electric shock burst sigil`), que foi para o Haste. Para não confundir com Stop: Stop segue a **engrenagem de relógio congelada**, ciano (aro Gelo, debuff, vem primeiro na fileira, tamanho cheio); Haste é um raio dourado quente (aro Raio violeta, buff, 0,8x). O relógio quântico passou para **Reflect** (buff magenta), e o raio, que era do Stun, foi para o Haste; o Stun ganhou o **vórtice dourado** (tontura), que era do Reflect. Ressalva registrada: o relógio quântico e a engrenagem do Stop ainda têm "tema relógio"; cor (magenta vs ciano), moldura e posição na fileira (buffs à direita, menores) é o que os separa.

## Reservas importadas (sem status ainda)

`fx_spare_hourglass` (Cosmic hourglass), `fx_spare_gravitylock` (gravity lock shackle), `fx_spare_frog` (glowing frog; arquivo se chama war-helm_crest_2a032f0d mas a arte é um sapo), `fx_spare_toxicskull` (toxic skull), `fx_spare_energysword` (shattered energy sword). Úteis para futuros efeitos (Raiz/Entangle, Peste, Ataque↑, Quebra de Arma...).

## Investigação — por que não apareciam ícones na cabeça
1. O sistema antigo (`AetherStatusVfx3DController` → quads "OverheadDebuffSigil") só existia quando o controlador estava ligado na unidade. Inimigos eram ligados (`EnemyStatus`), mas **herói/parceiro só eram ligados em `ApplyPartyStatus`** (buffs de skill). Debuff que o herói recebe (ex.: Queimadura da Rajada de Magma do Lobo de Lava: `ApplyOrRefresh(Burn)` sem `BindStatusVfx`) nunca criava controlador → sem ícone. Corrigido: `EnsureStatusVfxBound` no `TickMapStatuses` + bind no impacto da Rajada.
2. Só os 18 debuffs "clássicos" tinham sigilo (sem buffs, sem `Pressagio`); a arte passava por um shader aditivo de luminância (virava silhueta monocromática, sem aro/duração/stack).
3. Os quads eram filhos do modelo (herdam escala/rotação do FBX), ancorados no 1º `Renderer` encontrado (podia ser VFX/arma) e com ZTest padrão (podiam sumir atrás do modelo/terreno).
4. Ícones divergiam por tela: bandeja do herói usava `status_NN_*.jpg` (192 px, fundo preto), HUD do alvo `sigil_*.png`. Agora tudo vem do catálogo `fx_*`.
5. (Era "fora do escopo", agora corrigido) Golpes de monstro no mapa não aplicavam `InflictsStatus` ao herói e Burn/Poison no herói não causavam dano por tick (`TickPartyStatus` só usava `Heal`). Ver abaixo.

## Status de golpe de monstro e DoT no herói/parceiro
**Golpe de monstro aplica status** (`WorldMonsterStatusRules`, puro/testado; chamado em `ApplyDamageToParty` quando o golpe é de um monstro comum/General, e na Rajada de Magma do Lobo):
1. Se a espécie tem perfil em `MonsterBattleCatalog`, sorteia um `InflictsStatus` de debuff dele (duração do skill, 3–8 s).
2. Senão: elemento forte no bestiário Fogo→Queimadura 6 s, Gelo→Lentidão 5 s, Sombra→Silêncio 4 s; nome com venom/toxic/poison/spore→Veneno 6 s; General de Terra→Lentidão 5 s (o Caranguejo de Lava comum passa a queimar; Batedor/Pedra Soldado seguem sem status).
3. Chance por golpe: Soldado 20 %, General 30 % (Lobo: 55 % na Rajada). Controle pesado (Stun/Sleep/Stop/Petrify/Doom/Charm/Confuse/Immobilize/Disable/Toad) sai com metade da chance e no máx. 2,5 s.
4. Resistência reduz a chance (Fogo p/ Burn, Veneno p/ Poison, `Resistances` p/ o resto); poção de imunidade e passiva de equipamento bloqueiam (mesma ordem do `TacticalCombatEngine.ApplyStatus`). Chefe único não passa por aqui (cérebro próprio).
5. Efeito de jogo no herói: Slow = recarga do básico e velocidade de movimento 0,5x; Stop/Petrify/Stun/Sleep/Immobilize = 0x de movimento; Silence/Disable já bloqueavam skills.

**DoT no herói/parceiro** (`MapStatusRules.TickParty` + `TickPartyStatus`): Burn 2,5 % e Poison 3,5 % do HP máx a cada 2 s (mín. 1), reduzido pela resistência, nunca abaixo de 1 HP (só golpe de monstro nocauteia). Número de dano com `DamagePopupKind.Fire` (laranja) / `Poison` (verde); passa a usar a paleta de elemento que a branch de cores de dano definir. Inimigos seguem com o tick de 4 s em % (12,5 % com tetos de General/Boss) inalterado. Um Burn de 6 s tira ~7 % do HP máx; Poison de 8 s, ~14 %.

## Validação (Unity 6000.3.28f1, batchmode, sem player)
- Compilação limpa; shader `PD_StatusHeadIcon` importa sem erro e renderiza sem rosa no URP.
- EditMode completo: 1247 testes, 26 falhas = as 25 conhecidas + `GemSocketRulesTests.ServerCatalogJson_MatchesUnityCatalog` (ambiente: o overlay de validação não tem a pasta `Server/`). Todos os testes `StatusHeadIcon*` e `WorldPartyStatus*` passam.
- Captura offscreen: `Assets/Scripts/Editor/StatusHeadIconCapture.cs` (`-executeMethod PlanetDiscover.Editor.StatusHeadIconCapture.CaptureBatch`), saída em `/var/tmp/debuff_caps/shots/` (5 debuffs, 3 misturados com stack, 4 de perto, de longe, por trás, Stop×Haste). Ícones de 52 px, aro por elemento legível, selo de stack visível, sempre à frente do modelo (ZTest Always), inclusive vendo por trás.
