# Armas dos monstros (feat/monster-weapons)

**Decisão do diretor (30/11/2026):** **todos** os monstros humanoides (a partir do **nível 1**, `MinArmedLevel = 1`) empunham as 8 armas de `BlenderSource/weapons/monstros` (`1.glb..7.glb`, `8a.glb` + `8b.glb`), rotacionando entre as 8 armas por instância (`TryGetLoadoutForInstance`) para que todas apareçam nos humanoides já existentes no jogo (repetindo naturalmente). Bestas, caranguejos, olhos e dragões sem mãos continuam sem arma de empunhadura.

A 8ª arma são **duas adagas** (malhas A e B): uma na mão direita, outra na esquerda, com golpes alternados e o finisher cruzado.

Monstro nunca desiste: sem leash e sem timeout de aggro (`EnemyPersistenceRules`).

## Tabela monstro → arma → skills

| Espécie | Nv. no bestiário | Arma (a partir do Nv.4) | Golpes | Skills |
|---|---|---|---|---|
| Batedor Fraco da Horda (`khardun_scout_weak`) | 1–3 | *desarmado* (só se o spawn for Nv.4+: Lança Tribal) | — | — |
| Batedor Pesado da Horda (`khardun_scout_strong`) | 2–5 | Lança Tribal de Cristais Violeta | estocada, estocada, varredura | Estocada Prismática; Rajada de Cristais |
| Soldado Balístico da Ordem (`ferrum_rail_trooper`) | 27–32 | Lança Tribal de Cristais Violeta | idem | idem |
| Monstro de Pedra da Caverna (`cavern_stone_monster`) | 3–5 | Malho Rúnico da Crosta | overhead, smash, tremor | Selo Rúnico; Tremor da Crosta |
| Colosso de Destroços Estelares (`rift_chrono_golem`) | 78–84 | Malho Rúnico da Crosta | idem | idem |
| Titã Fraturado de ANU (`anu_fractured_titan`) | 95–101 | Malho Rúnico da Crosta | idem | idem |
| Colosso de Pedra da Crosta (`monster_colosso_pedra_general`) | 4–6 | Machado Abissal de Veios Ciano | overhead, horizontal, slam | Fenda Ciano; Giro Abissal |
| Cavaleiro Oco do Eclipse (`eclipse_hollow_knight`) | 85–90 | Machado Abissal de Veios Ciano | idem | idem |
| General Blindado Kargos (`ferrum_iron_general`) | 30–34 | Mangual Ósseo de Cristal | wrap, smash, overhead | Órbita Cristalina; Meteoro Encadeado |
| Inquisidor do Véu Sombrio (`eclipse_shadow_inquisitor`) | 88–93 | Mangual Ósseo de Cristal | idem | idem |
| Paladino Abissal Alado (`monster_abyssal_paladin`) | 36–42 | Glaive Óssea de Cristal Abissal | slash, reverse, ceifa | Ceifar Abissal; Chuva de Crânios |
| Guardião Umbral do Santuário (`eclipse_umbral_warden`) | 93–96 | Glaive Óssea de Cristal Abissal | idem | idem |
| Arauto da Ordem Crepuscular (`anu_twilight_herald`) | 98–103 | Glaive Óssea de Cristal Abissal | idem | idem |
| Guardião Micélio Alfa (`shroom_warden_alpha`) | 8–10 | Porrete de Espinhos Violeta | bash, hook, smash | Esporos Espinhosos; Porrete Sísmico |
| Tecelão das Marés (`tide_weaver`) | 12–17 | Cutelo de Quitina da Crosta | slash, upper, chop | Maré Serrilhada; Pinça Cósmica |
| Corsário da Fenda Dimensional (`rift_corsair_raider`) | 75–81 | Adagas-Gancho de Cristal (A+B) | slash D, slash E, cruzado | Dança das Foicezinhas; Gancho Duplo |
| Ceifador da Ampulheta Partida (`rift_dimensional_reaper`) | 81–86 | Adagas-Gancho de Cristal (A+B) | idem | idem |

Cada arma também declara a lista completa de espécies compatíveis no catálogo (uma espécie tem uma arma primária; a mesma arma serve a várias espécies).

Defesa e esquiva: cada arma tem chance própria (adagas esquivam mais; malho bloqueia mais).

VFX: telegraph no chão via `VfxGroundAlign` / `VfxGroundAnchor`; arcos via `SwingFrame` / `ArcMeshRotation` (sem +90°). Hits saem da ponta da arma.

Modelos: `Resources/Models/Weapons/Monsters/`. Texturas 1024: `Resources/Textures/Weapons/wpn_mon_*_{albedo,normal,orm,emissive}`.
