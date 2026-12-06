# Ícones de status (efeito → arte)

Fonte única no código: `StatusEffectIconCatalog` (`Assets/Scripts/Presentation/StatusEffects/`). Artes importadas por `build_status_icons.py` (nesta pasta) para `Resources/Textures/UI/StatusEffects/fx_<efeito>.png` (128 px, alpha limpo, mipmaps, crunch).

Pastas-fonte (repo): `BlenderSource/icones DEBUFF/extracted/` (16 debuffs dedicados) e `BlenderSource/ICONESEFEITO BUFF -DEBUFF/` (18 brilhantes: buffs + fallback).

Aro por elemento (paleta de dano): Fogo laranja `#FF6B35`, Gelo ciano `#52D6FF`, Veneno verde `#7AE552`, Raio violeta `#A77BFF`, Cósmico magenta `#E255FF`, Físico branco (único uso de branco), Cura menta `#38E89E`.

| Efeito | Tipo | Arquivo | Arte-fonte | Aro | Motivo |
|---|---|---|---|---|---|
| Doom | debuff | fx_doom.png | Mechanical skull doom countdown | Cosmic | Caveira mecânica com contagem: Sentença (3 turnos até 0 HP). |
| Petrify | debuff | fx_petrify.png | Petrify status effect icon | Ice | Estátua de pedra/cristal: Cristalização. |
| Stop | debuff | fx_stop.png | Frozen clockwork gear | Ice | Engrenagem de relógio congelada: Estase (congela CT/ação/movimento). |
| Stun | debuff | fx_stun.png | Electric shock burst sigil | Lightning | Explosão elétrica: Atordoamento. |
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
| Reflect | buff | fx_reflect.png | Cosmic vortex game status icon | Cosmic | Portal/vórtice espelhado: Espelho de Fase (rebate magia). |
| Haste | buff | fx_haste.png | Glowing quantum clock | Lightning | Relógio quântico: Aceleração. |
| Regen | buff | fx_regen.png | Glowing crystalline heart pierced | Heal | Coração de cristal: Nanoregeneração. |
| Faith | buff | fx_faith.png | Glowing celestial eye | Cosmic | Olho celeste: Super-Sintonia. |
| Float | buff | fx_float.png | Glowing crescent moon | Ice | Lua com cristais flutuando: Antigravidade. |
| Invisible | buff | fx_invisible.png | Glowing cosmic crystal mask | Cosmic | Máscara de cristal: Camuflagem. |

## Reservas importadas (sem status ainda)

`fx_spare_hourglass` (Cosmic hourglass), `fx_spare_gravitylock` (gravity lock shackle), `fx_spare_frog` (glowing frog; arquivo se chama war-helm_crest_2a032f0d mas a arte é um sapo), `fx_spare_toxicskull` (toxic skull), `fx_spare_energysword` (shattered energy sword). Úteis para futuros efeitos (Raiz/Entangle, Peste, Ataque↑, Quebra de Arma...).

## Investigação — por que não apareciam ícones na cabeça
1. O sistema antigo (`AetherStatusVfx3DController` → quads "OverheadDebuffSigil") só existia quando o controlador estava ligado na unidade. Inimigos eram ligados (`EnemyStatus`), mas **herói/parceiro só eram ligados em `ApplyPartyStatus`** (buffs de skill). Debuff que o herói recebe (ex.: Queimadura da Rajada de Magma do Lobo de Lava: `ApplyOrRefresh(Burn)` sem `BindStatusVfx`) nunca criava controlador → sem ícone. Corrigido: `EnsureStatusVfxBound` no `TickMapStatuses` + bind no impacto da Rajada.
2. Só os 18 debuffs "clássicos" tinham sigilo (sem buffs, sem `Pressagio`); a arte passava por um shader aditivo de luminância (virava silhueta monocromática, sem aro/duração/stack).
3. Os quads eram filhos do modelo (herdam escala/rotação do FBX), ancorados no 1º `Renderer` encontrado (podia ser VFX/arma) e com ZTest padrão (podiam sumir atrás do modelo/terreno).
4. Ícones divergiam por tela: bandeja do herói usava `status_NN_*.jpg` (192 px, fundo preto), HUD do alvo `sigil_*.png`. Agora tudo vem do catálogo `fx_*`.
5. Fora do escopo (apontado): golpes de monstro no mapa não aplicam `InflictsStatus` ao herói (só a Rajada de Magma do Lobo aplica Burn); e Burn no herói não causa dano por tick (`TickPartyStatus` só usa `Heal`). Os ícones aparecerão assim que houver status.
