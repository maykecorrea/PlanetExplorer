# CODES DOS EQUIPAMENTOS — PLANET DISCOVER (Catálogo Oficial Backend + 3D)

> **Fonte Única de Verdade sincronizada com o Backend Unity:**
> - `Game/Assets/Scripts/Core/Items/ItemCatalog.cs`
> - `Game/Assets/Scripts/Core/Items/SixTierEquipmentCatalog.cs`
> - `Game/Assets/Scripts/Core/Items/EquipmentAndConsumableSystem.cs`
> - `Game/Assets/Scripts/Core/Combat/FFXI/WeaponTierAndCrystalLootSystem.cs`
> - Modelos 3D otimizados WebGL em `Game/Assets/Resources/Models/Weapons/*.fbx`

---

## 1. Escala Oficial dos 6 Tiers de Raridade (`EquipmentRarityTier`)

| Tier | Nome Oficial | Enum C# | Nível Base | Gemas | Cor / Destaque | Origem Principal |
| :---: | :--- | :--- | :---: | :---: | :--- | :--- |
| **1** | **Normal** | `EquipmentRarityTier.Normal` | Lv. 1 | `0` | Prata / Titânio | Loja inicial / Craft básico |
| **2** | **Raro** | `EquipmentRarityTier.Rare` | Lv. 15 | `1` | Ciano Safira | Monstros comuns / Missões |
| **3** | **Épico** | `EquipmentRarityTier.Epic` | Lv. 35 | `2` | Violeta Quântico | Chefes de zona / Hordas |
| **4** | **Lendário** | `EquipmentRarityTier.Legendary` | Lv. 55 | `2–3` | Ouro Solar | Chefes de planeta / Provas |
| **5** | **Ultra Lendário** | `EquipmentRarityTier.UltraLegendary` | Lv. 75 | `3–4` | Carmesim-Ouro / Prismático | Drops raríssimos / Hordas Brutais 3.0× (**6 Modelos 3D**) |
| **6** | **Únicas** | `EquipmentRarityTier.Unique` | **Dinâmico (`Lv. 1 → 100`)** | **`0 → 5` *(por nível)*** | Branco-Ouro Transcendental | Exclusivas dos **9 Heróis Lendários** — **escalam com o nível do portador** (`UniqueWeaponScalingSystem.cs`) |

---

## 1B. Regras Exclusivas das Armas Únicas (Tier 6), Recrutamento da Party & Progressão por Planeta

> **IMPORTANTE:** O escalonamento dinâmico de status e abertura de slots de gema abaixo é **EXCLUSIVO das Armas Únicas (`Tier 6`)** — não altera a lógica de crescimento base dos personagens nem os equipamentos dos Tiers 1 a 5.

### A) Escalonamento Dinâmico de Status das Armas Únicas (`UniqueWeaponScalingSystem.cs`)
- Toda Arma Única (`EquipSlot == Weapon && RarityTier == Unique`) tem `RequiredLevel = 1` e **calcula seus status em tempo real conforme o nível atual do personagem que a empunha (`1..100`)**, mantendo sempre a sensação de arma lendária poderosa (~`+25% a +35%` acima de armas normais da mesma faixa), mas **100% balanceada para a progressão atual**:
  - **Fórmula de Status (`ATK`, `MAG`, `DEF`, `STR`, `INT`, `DEX`, `STA`, etc.):** `0.18 + 0.82 × ((Nível - 1) / 99)`
  - **Fórmula de Crítico / Acerto (`Crit%`, `Hit%`):** `0.40 + 0.60 × ((Nível - 1) / 99)`

| Nível do Portador | Escala de Status | Escala Crit/Hit | Slots de Gema Abertos *(Exclusivo Únicas)* | Exemplo Real: Excalibur Solar *(Teto 142 ATK / 88 MAG)* |
| :---: | :---: | :---: | :---: | :--- |
| **Lv. 1 – 14** | `18% – 29%` | `40% – 48%` | **`0` Gemas** *(início do game)* | Lv. 1: **26 ATK / 16 MAG** · Crit +7.2% · `0` Gemas |
| **Lv. 15 – 29** | `30% – 41%` | `48% – 57%` | **`1` Gema** | Lv. 20: **48 ATK / 30 MAG** · Crit +9.3% · `1` Gema |
| **Lv. 30 – 49** | `42% – 58%` | `58% – 69%` | **`2` Gemas** | Lv. 40: **71 ATK / 44 MAG** · Crit +11.5% · `2` Gemas |
| **Lv. 50 – 69** | `59% – 74%` | `70% – 81%` | **`3` Gemas** | Lv. 60: **95 ATK / 59 MAG** · Crit +13.6% · `3` Gemas |
| **Lv. 70 – 84** | `75% – 87%` | `82% – 90%` | **`4` Gemas** | Lv. 80: **118 ATK / 73 MAG** · Crit +15.8% · `4` Gemas |
| **Lv. 85 – 100** | `88% – 100%` | `91% – 100%` | **`5` Gemas** *(Despertar Pleno)* | Lv. 100: **142 ATK / 88 MAG** · Crit +18.0% · `5` Gemas |

*(Os valores exibidos nas tabelas da Seção 4 para as 9 Armas Únicas Tier 6 representam o **teto máximo no Lv. 100**; em combate e na ficha, o motor aplica automaticamente a escala do nível atual do portador.)*

### B) Nível de Recrutamento na Party (`MainHeroLevel ± 1`)
- Implementado em `UniqueWeaponScalingSystem.ResolveRecruitedAllyLevel(...)` e `PartyRosterSystem.TryAddMember(...)`:
  - Sempre que um **Herói Lendário** ou novo aliado entra na sua Party, o nível inicial dele é sincronizado automaticamente na **média do seu Personagem Principal**: **`Nível do Principal - 1`**, **`igual`** ou **`Nível do Principal + 1`** (nunca discrepante).
  - Como a Arma Única dele acompanha esse mesmo nível, ele já entra na Party poderoso e imediatamente balanceado para o momento exato da campanha!

### C) Bloqueio de Nível por Planeta (Controle de Progressão Média)
- Implementado em `StarGalaxySystem.cs` (`PlanetNode.RequiredMinLevel` + `CanTravelTo(..., mainHeroLevel, ...)`) e `UniqueWeaponScalingSystem.GetPlanetRequiredMinLevel(...)`:

| Planeta | ID no Backend | Nível Mínimo do Protagonista |
| :--- | :--- | :---: |
| **Terra Nova** *(Base Principal)* | `planet_terra_verde` | **Lv. 1** |
| **Oceania Prime** | `planet_oceania` | **Lv. 12** |
| **Aetherion** *(Cristal)* | `planet_cristal` | **Lv. 25** |
| **Pyros IV** *(Vulcânico)* | `planet_vulcan` | **Lv. 42** |
| **Kharak Duna** *(Árido)* | `planet_duna` | **Lv. 58** |
| **Ferrum-IX** | `planet_ferrum_ix` | **Lv. 68** |
| **Nó-Zero** | `planet_no_zero` | **Lv. 74** |
| **Miragem de Vidro** | `planet_miragem_vidro` | **Lv. 80** |
| **Selva de Vyr** | `planet_selva_vyr` | **Lv. 85** |
| **Santuário do Eclipse / Cidadela Final** | `planet_eclipse` | **Lv. 90** |

---

## 2. Slots de Equipamento Ativos no Backend (`EquipmentSlot`)

| Slot | Enum C# | Campo em `CombatUnitState` | Regra |
| :--- | :--- | :--- | :--- |
| **Armadura (Peitoral)** | `EquipmentSlot.Armor` | `EquippedArmorId` | 1 peça |
| **Bota** | `EquipmentSlot.Feet` | `EquippedFeetId` | 1 par |
| **Capacete / Cabeça** | `EquipmentSlot.Headpiece` | `EquippedHeadpieceId` | 1 peça |
| **Luvas / Manoplas** | `EquipmentSlot.Gloves` | `EquippedGlovesId` | 1 par |
| **Calças / Grevas** | `EquipmentSlot.LegShinKnee` | `EquippedLegShinKneeId` | 1 par |
| **Anel 1** | `EquipmentSlot.Ring` | `EquippedRingId` | 1 anel (qualquer `anl_*` ou `relic_*`) |
| **Anel 2** | `EquipmentSlot.Ring2` | `EquippedRing2Id` | 2º anel (preenchido automaticamente se Anel 1 já estiver ocupado!) |
| **Colar 1** | `EquipmentSlot.Necklace` | `EquippedNecklaceId` | 1 colar |
| **Arma Principal (1M ou 2M)** | `EquipmentSlot.Weapon` | `EquippedWeaponId` | `OneHandMelee`, `OneHandRanged`, `TwoHandMelee` ou `TwoHandRanged` |
| **Escudo / Mão Secundária** | `EquipmentSlot.Shield` | `EquippedShieldOrOffhandId` | Apenas com **Arma de 1 Mão** (desequipado automaticamente ao equipar Arma 2 Mãos!) |
| **Pet Companheiro** | `EquipmentSlot.Pet` | `EquippedPetId` | Apenas **1 Pet ativo por vez** |

---

## 3. Mapeamento Oficial dos 15 Modelos 3D Exportados (`Resources/Models/Weapons/`)

### A) 9 Armas Únicas (Tier 6) — Exclusivas dos 9 Heróis Lendários
| Herói Lendário | Código Backend | Nome da Arma | Categoria | Modelo 3D `.fbx` | Arquivo Origem |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Angelica Solis** *(Paladina Solar)* | `wpn_leg_paladina_solar` | Excalibur Solar — Lâmina de Pena | 1 Mão Perto | `wpn_leg_paladina_solar.fbx` | `ESPADA DE PENA.glb` |
| **Valerius Korr** *(Grão-Arquiteto)* | `wpn_leg_grao_arquiteto` | Lâmina do Arquiteto Supremo — Asa de ANU | 2 Mãos Perto | `wpn_leg_grao_arquiteto.fbx` | `ESPADA PRINCIPAL.glb` |
| **Dante Ferros** *(Engenheiro Balístico)* | `wpn_leg_engenheiro` | Canhão Gravitacional Singular | 2 Mãos Longe | `wpn_leg_engenheiro.fbx` | `RIFLE DE LONGO ALCANCE.glb` |
| **Lucien Vey** *(Inquisidor Psiônico)* | `wpn_leg_inquisidor` | Rapieira Neural do Inquisidor | 1 Mão Perto | `wpn_leg_inquisidor.fbx` | `agentic_0005_pack_glb_model.glb` |
| **Nyra Astria** *(Híbrida Dracônica)* | `wpn_leg_hibrida` | Chicote Vivo Dracônico Estelar | 1 Mão Longe | `wpn_leg_hibrida.fbx` | `CHICOTE DE MATO.glb` |
| **Rhea Voss** *(Quebradora de Sistemas)* | `wpn_leg_quebradora` | Desmontadora Vulcânica Divina | 2 Mãos Perto | `wpn_leg_quebradora.fbx` | `ESPADA 2 VERMELHA.glb` |
| **Kieran Ashvale** *(Mercenário Dimensional)* | `wpn_leg_mercenario` | Âncora Dimensional de Fenda | 2 Mãos Perto | `wpn_leg_mercenario.fbx` | `amcora com faixa roxa.glb` |
| **Selene & Noxian** *(Gêmeos da Anomalia)* | `wpn_leg_gemeos` | Orbe Astrolábio da Anomalia | 1 Mão Longe | `wpn_leg_gemeos.fbx` | `esperacompapeis.usdz` |
| **Darian Locke** *(Corsário Estelar)* | `wpn_leg_corsario` | Tridente-Bússola do Corsário Estelar | 2 Mãos Longe | `wpn_leg_corsario.fbx` | `triddente.glb` |

### B) 6 Armas & Escudo Ultra Lendários (Tier 5) — Equipáveis por Qualquer Classe Compatível
| Código Backend | Nome | Categoria | Modelo 3D `.fbx` | Arquivo Origem |
| :--- | :--- | :--- | :--- | :--- |
| `wpn_ultra_foice_ampulheta` | Foice da Ampulheta Eterna | 2 Mãos Perto | `wpn_ultra_foice_ampulheta.fbx` | `foiceampulheta/base_basic_pbr.glb` |
| `wpn_ultra_foice_abissal` | Foice do Sétimo Vazio | 2 Mãos Perto | `wpn_ultra_foice_abissal.fbx` | `FOICE - 7.glb` |
| `wpn_ultra_espada_lira` | Espada-Lira Ressonante | 1 Mão Perto | `wpn_ultra_espada_lira.fbx` | `ESPADA LIRA.glb` |
| `wpn_ultra_meialua_runica` | Meia-Lua Rúnica do Eclipse | 1 Mão Longe | `wpn_ultra_meialua_runica.fbx` | `arma do batman.glb` |
| `wpn_ultra_leques_eclipse` | Leques Gêmeos do Eclipse Dourado | 1 Mão Perto | `wpn_ultra_leques_eclipse.fbx` | `leques.glb` |
| `eq_ultra_escudo_nacar` | Égide Espiral de Nácar Cósmico | Escudo (Off-Hand) | `eq_ultra_escudo_nacar.fbx` | `ESCUDO/base_basic_pbr.usdz` *(otimizado `500k→9k` tris + PBR)* |

---

## 4. Lista Completa de Todos os Equipamentos, Tiers (1–6) e Status

### 4.1 ARMADURAS (`EquipmentSlot.Armor` — Grade `2×3`)
| Código | Nome | Tier | Lv | Peso | Gemas | Status | Efeito Especial |
| :--- | :--- | :---: | :---: | :---: | :---: | :--- | :--- |
| `arm_t1_traje_orbital` | Traje Orbital de Titânio | **1** | 1 | 5.5 kg | 0 | DEF +10, MDEF +6, HP +30, STA +2 | — |
| `arm_t2_couraca_safira` | Couraça de Liga Safira | **2** | 15 | 7.0 kg | 1 | DEF +22, MDEF +14, HP +75, MP +15, STA +4 | -8% dano de Plasma |
| `arm_t3_exoplaca_quantica` | Exo-Placa Quântica | **3** | 35 | 8.2 kg | 2 | DEF +38, MDEF +26, HP +140, MP +35, STR +3, STA +7 | +10% resistência a Knockback |
| `arm_t4_manto_solar_anu` | Couraça Solar de ANU | **4** | 55 | 9.0 kg | 3 | ATK +8, MAG +8, DEF +58, MDEF +44, HP +240, MP +60, STR +5, STA +10 | Regenera 2% HP por turno |
| `arm_t5_veste_horizonte` | Armadura do Horizonte de Eventos | **5** | 75 | 9.5 kg | 4 | ATK +16, MAG +16, DEF +84, MDEF +68, HP +380, MP +100, STR +8, INT +8, STA +14, Crit +4% | Absorve 15% do dano mágico em MP |
| `arm_t6_regalia_primordial` | Regália Soberana da Borboleta Cósmica | **6** | 90 | 8.0 kg | 5 | ATK +26, MAG +26, DEF +118, MDEF +96, HP +560, MP +160, STR +12, INT +12, DEX +10, STA +18, SPD +3, Crit +6% | Inicia combate com Protect + Shell; -30% dano crítico recebido |

### 4.2 BOTAS (`EquipmentSlot.Feet` — Grade `2×2`)
| Código | Nome | Tier | Lv | Peso | Gemas | Status | Efeito Especial |
| :--- | :--- | :---: | :---: | :---: | :---: | :--- | :--- |
| `bot_t1_grevas_campo` | Botas de Campo Orbital | **1** | 1 | 2.0 kg | 0 | DEF +4, MDEF +3, HP +15, SPD +1 | — |
| `bot_t2_botas_cineticas` | Botas Cinéticas de Propulsão | **2** | 15 | 2.4 kg | 1 | DEF +10, MDEF +7, HP +35, SPD +2, DEX +3, Jump +1 | — |
| `bot_t3_botas_antigrav` | Botas Antigravidade Safira | **3** | 35 | 2.2 kg | 2 | DEF +18, MDEF +14, HP +70, SPD +3, DEX +6, Jump +1 | Ignora penalidade de velocidade na água |
| `bot_t4_passos_estrela` | Botas Passos da Estrela | **4** | 55 | 2.0 kg | 2 | DEF +28, MDEF +22, HP +120, MP +25, SPD +5, DEX +9, Jump +2, Crit +3% | +12% esquiva física |
| `bot_t5_botas_taquion` | Botas Táquion do Vazio | **5** | 75 | 1.8 kg | 3 | ATK +10, DEF +40, MDEF +34, HP +190, MP +45, SPD +7, DEX +14, Jump +3, Crit +5% | Concede Float automático ao saltar de platôs |
| `bot_t6_botas_van_helsing_anu` | Botas Transcendentais de ANU | **6** | 90 | 1.5 kg | 4 | ATK +16, MAG +16, DEF +56, MDEF +48, HP +280, MP +80, SPD +10, DEX +18, STA +10, Jump +4, Crit +8% | Imune a Slow, Stop e Immobilize + Antigravidade permanente |

### 4.3 CAPACETES / ADEREÇOS DE CABEÇA (`EquipmentSlot.Headpiece` — Grade `2×2`)
| Código | Nome | Tier | Lv | Peso | Gemas | Status | Efeito Especial |
| :--- | :--- | :---: | :---: | :---: | :---: | :--- | :--- |
| `elm_t1_visor_explorador` | Visor Tático de Explorador | **1** | 1 | 1.8 kg | 0 | DEF +5, MDEF +4, MP +10, Hit +3% | — |
| `elm_t2_elmo_prismático` | Elmo Prismático de Obsidiana | **2** | 15 | 2.3 kg | 1 | MAG +5, DEF +12, MDEF +10, HP +30, MP +25, INT +3, Hit +5% | — |
| `elm_t3_diadema_astral` | Diadema Astral de Cristal | **3** | 35 | 1.9 kg | 2 | MAG +14, DEF +20, MDEF +22, HP +65, MP +55, INT +6, DEX +4, Hit +7%, Crit +4% | +10% chance de Headshot em terreno alto |
| `elm_t4_coroa_estelar` | Coroa Estelar do Oráculo | **4** | 55 | 1.7 kg | 3 | ATK +6, MAG +24, DEF +30, MDEF +34, HP +115, MP +95, INT +10, DEX +6, Hit +10%, Crit +6% | Imune a Blind e Confuse |
| `elm_t5_mascara_singularidade` | Máscara da Singularidade | **5** | 75 | 1.5 kg | 3 | ATK +14, MAG +38, DEF +44, MDEF +52, HP +185, MP +150, INT +15, DEX +10, Hit +14%, Crit +9% | +20% dano em Magic Burst e Headshots |
| `elm_t6_cocar_divino_anu` | Cocar Cósmico do 3º Olho de ANU | **6** | 90 | 1.2 kg | 4 | ATK +22, MAG +54, DEF +62, MDEF +74, HP +290, MP +240, STR +8, INT +20, DEX +14, STA +10, Hit +18%, Crit +12% | -25% custo de MP em magias + Visão Verdadeira |

### 4.4 LUVAS / MANOPLAS (`EquipmentSlot.Gloves` — Grade `1×2`)
| Código | Nome | Tier | Lv | Peso | Gemas | Status | Efeito Especial |
| :--- | :--- | :---: | :---: | :---: | :---: | :--- | :--- |
| `luv_t1_luvas_taticas` | Luvas Táticas de Aderência | **1** | 1 | 1.2 kg | 0 | ATK +3, DEF +3, DEX +2, Hit +2% | — |
| `luv_t2_manoplas_titanio` | Manoplas de Titânio Ciano | **2** | 15 | 1.6 kg | 1 | ATK +8, DEF +8, MDEF +5, STR +3, DEX +4, Crit +3% | — |
| `luv_t3_luvas_conduite` | Luvas de Conduíte Quântico | **3** | 35 | 1.5 kg | 2 | ATK +16, MAG +12, DEF +14, MDEF +12, STR +5, INT +5, DEX +6, Crit +5% | +10% ganho de TP por ataque |
| `luv_t4_manoplas_ouro_solar` | Manoplas de Ouro Solar | **4** | 55 | 1.8 kg | 2 | ATK +26, MAG +20, DEF +22, MDEF +18, STR +9, DEX +10, SPD +2, Crit +8%, Hit +6% | +0.8m de arremesso em Critical Knockback |
| `luv_t5_luvas_arquiteto` | Manoplas do Tecelão de Realidade | **5** | 75 | 1.6 kg | 3 | ATK +40, MAG +34, DEF +34, MDEF +28, STR +14, INT +12, DEX +14, SPD +3, Crit +11%, Hit +8% | -15% tempo de Precast de magias |
| `luv_t6_manoplas_chi_primordial` | Manoplas do Chi Primordial | **6** | 90 | 1.4 kg | 4 | ATK +58, MAG +48, DEF +46, MDEF +40, STR +20, INT +16, DEX +18, SPD +4, Crit +15%, Hit +12% | Críticos ignoram 35% DEF e dão +150 TP |

### 4.5 CALÇAS / GREVAS (`EquipmentSlot.LegShinKnee` — Grade `2×2`)
| Código | Nome | Tier | Lv | Peso | Gemas | Status | Efeito Especial |
| :--- | :--- | :---: | :---: | :---: | :---: | :--- | :--- |
| `cal_t1_calcas_colono` | Calças Reforçadas de Colono | **1** | 1 | 2.6 kg | 0 | DEF +6, MDEF +4, HP +20, STA +2 | — |
| `cal_t2_grevas_obsidiana` | Calças Blindadas de Obsidiana | **2** | 15 | 3.4 kg | 1 | DEF +14, MDEF +9, HP +55, STA +4, DEX +2 | — |
| `cal_t3_calcas_grav_estavel` | Calças Estabilizadoras Gravitacionais | **3** | 35 | 3.8 kg | 2 | DEF +25, MDEF +18, HP +105, MP +20, STA +7, DEX +4, SPD +1 | -30% dano de queda de platô |
| `cal_t4_grevas_guardiao` | Grevas do Guardião Estelar | **4** | 55 | 4.0 kg | 3 | ATK +6, DEF +40, MDEF +30, HP +180, MP +40, STR +4, STA +11, DEX +6, SPD +2 | +15% resistência a dano frontal |
| `cal_t5_calcas_constelacao` | Calças da Constelação Viva | **5** | 75 | 3.6 kg | 3 | ATK +12, MAG +12, DEF +58, MDEF +46, HP +280, MP +75, STR +7, STA +15, DEX +9, SPD +3 | +25% regeneração de MovePoints |
| `cal_t6_calcas_soberano_anu` | Calças Cibernéticas do Soberano | **6** | 90 | 3.2 kg | 4 | ATK +18, MAG +18, DEF +82, MDEF +66, HP +410, MP +110, STR +10, INT +10, STA +20, DEX +12, SPD +4 | Imune a Wall Slam e queda; +10% HP Máximo |

### 4.6 ANEL 1 & ANEL 2 (`EquipmentSlot.Ring` / `EquipmentSlot.Ring2` — Grade `1×1`)
| Código | Nome | Tier | Lv | Peso | Gemas | Status | Efeito Especial |
| :--- | :--- | :---: | :---: | :---: | :---: | :--- | :--- |
| `anl_t1_anel_quartzo` | Anel de Quartzo Orbital | **1** | 1 | 0.2 kg | 0 | ATK +2, MAG +2, HP +15, MP +10 | — |
| `anl_t2_anel_foco_ciano` | Anel de Foco Ciano | **2** | 15 | 0.2 kg | 1 | ATK +6, MAG +6, MP +30, DEX +3, Crit +3%, Hit +3% | — |
| `anl_t3_anel_plasma_vivo` | Anel de Plasma Vivo | **3** | 35 | 0.2 kg | 1 | ATK +14, MAG +14, DEF +6, HP +50, MP +50, STR +4, INT +4, Crit +5% | +8% dano elemental |
| `anl_t4_anel_eclipse` | Anel do Eclipse Dourado | **4** | 55 | 0.2 kg | 2 | ATK +24, MAG +24, DEF +12, MDEF +12, HP +90, MP +85, STR +6, INT +6, DEX +6, Crit +8% | +12% dano pelas costas/flanco |
| `anl_t5_anel_infinito_quantico` | Anel do Infinito Quântico | **5** | 75 | 0.2 kg | 2 | ATK +36, MAG +36, DEF +18, MDEF +18, HP +150, MP +130, STR +10, INT +10, DEX +10, SPD +3, Crit +11% | +15% Haste e +10% dano de Skillchain |
| `anl_t6_anel_conexoes_anu` | Anel Soberano das Dimensões | **6** | 90 | 0.2 kg | 3 | ATK +52, MAG +52, DEF +28, MDEF +28, HP +240, MP +200, STR +15, INT +15, DEX +15, STA +15, SPD +5, Crit +15%, Hit +10% | +20% EXP/JP + 10% chance de eco de magia sem gastar MP |

### 4.7 COLAR 1 (`EquipmentSlot.Necklace` — Grade `1×1`)
| Código | Nome | Tier | Lv | Peso | Gemas | Status | Efeito Especial |
| :--- | :--- | :---: | :---: | :---: | :---: | :--- | :--- |
| `col_t1_pingente_eter` | Pingente de Éter Bruto | **1** | 1 | 0.3 kg | 0 | MAG +3, MDEF +5, MP +15 | — |
| `col_t2_colar_prisma_azul` | Colar Prisma Safira | **2** | 15 | 0.3 kg | 1 | MAG +9, DEF +5, MDEF +12, HP +30, MP +40, INT +4 | — |
| `col_t3_amuleto_constelacao` | Amuleto da Constelação | **3** | 35 | 0.3 kg | 2 | ATK +10, MAG +18, DEF +10, MDEF +22, HP +75, MP +80, INT +7, STA +5 | +12% eficácia de cura |
| `col_t4_colar_coracao_estrela` | Colar Coração da Estrela | **4** | 55 | 0.3 kg | 2 | ATK +18, MAG +30, DEF +18, MDEF +36, HP +140, MP +130, STR +6, INT +11, STA +8, Crit +5% | Imune a Doom e Petrify |
| `col_t5_colar_espiral_tempo` | Colar Espiral do Tempo | **5** | 75 | 0.3 kg | 3 | ATK +30, MAG +46, DEF +28, MDEF +52, HP +220, MP +190, STR +10, INT +16, DEX +10, STA +12, SPD +3, Crit +8% | Auto-Reraise 1× por batalha (40% HP) |
| `col_t6_medalhao_borboleta_anu` | Medalhão da Borboleta Cósmica | **6** | 90 | 0.3 kg | 4 | ATK +44, MAG +68, DEF +42, MDEF +76, HP +340, MP +290, STR +14, INT +22, DEX +14, STA +16, SPD +5, Crit +12% | +20% todas resistências elementais + 4% MP/turno |

### 4.8 ESCUDOS (`EquipmentSlot.Shield` — Grade `2×2`, Mão Esquerda)
| Código | Nome | Tier | Lv | Peso | Gemas | Status | 3D / Efeito Especial |
| :--- | :--- | :---: | :---: | :---: | :---: | :--- | :--- |
| `esc_t1_broquel_titanio` | Broquel de Titânio | **1** | 1 | 3.2 kg | 0 | DEF +10, MDEF +5, HP +25 | — |
| `esc_t2_escudo_safira` | Escudo Hexagonal Safira | **2** | 15 | 4.0 kg | 1 | DEF +22, MDEF +14, HP +65, STA +4 | — |
| `esc_t3_egide_obsidiana` | Égide de Obsidiana Quântica | **3** | 35 | 4.8 kg | 2 | DEF +38, MDEF +26, HP +130, STA +7 | +15% bloqueio frontal |
| `esc_t4_muralha_solar` | Muralha Solar de ANU | **4** | 55 | 5.2 kg | 3 | ATK +8, DEF +58, MDEF +44, HP +220, MP +40, STA +11 | Reflete 15% dano corpo-a-corpo |
| `eq_ultra_escudo_nacar` | **Égide Espiral de Nácar Cósmico** | **5** | 75 | 4.5 kg | 4 | ATK +14, MAG +20, DEF +86, MDEF +74, HP +360, MP +90, STA +16, INT +8 | **3D: `eq_ultra_escudo_nacar.fbx`** · Bloqueia 30% frontal + cura 5% HP ao bloquear crítico |
| `esc_t6_baluarte_eterno` | Baluarte Eterno do Horizonte | **6** | 90 | 5.0 kg | 5 | ATK +20, MAG +28, DEF +120, MDEF +105, HP +520, MP +140, STR +10, STA +22 | Reflect mágico periódico + -40% dano AoE no grupo |

### 4.9 ARMAS DE 1 MÃO PERTO (`OneHandMelee`)
| Código | Nome | Tier | Lv | Grade / Peso | Gemas | Status | 3D / Efeito Especial |
| :--- | :--- | :---: | :---: | :---: | :---: | :--- | :--- |
| `w1m_t1_lamina_titanio` | Lâmina Cinética de Titânio | **1** | 1 | `1×3` · 2.8 kg | 0 | ATK +14, Hit +4% | — |
| `w1m_t2_sabre_foton` | Sabre de Fótons Safira | **2** | 15 | `1×3` · 3.0 kg | 1 | ATK +28, MAG +8, DEX +3, Crit +5%, Hit +6% | — |
| `w1m_t3_katana_prisma` | Katana de Prisma Cristalino | **3** | 35 | `1×3` · 2.7 kg | 2 | ATK +48, MAG +16, SPD +2, DEX +6, Crit +9%, Hit +8% | +12% dano lateral |
| `w1m_t4_lamina_supernova` | Espada Curta da Supernova | **4** | 55 | `1×3` · 3.1 kg | 3 | ATK +74, MAG +28, STR +7, DEX +8, SPD +2, Crit +12%, Hit +10% | 25% chance de Queimadura |
| `wpn_ultra_espada_lira` | **Espada-Lira Ressonante** | **5** | 75 | `1×3` · 2.9 kg | 4 | ATK +102, MAG +68, INT +12, DEX +12, SPD +3, Crit +14%, Hit +12% | **3D: `wpn_ultra_espada_lira.fbx`** · Onda sonora (+18% dano mágico + 80 TP) |
| `wpn_ultra_leques_eclipse` | **Leques Gêmeos do Eclipse Dourado** | **5** | 75 | `2×2` · 2.2 kg | 4 | ATK +98, MAG +62, DEX +16, SPD +5, Crit +18%, Hit +14% | **3D: `wpn_ultra_leques_eclipse.fbx`** · Ataque duplo + +20% esquiva + cone flamejante |
| `wpn_leg_paladina_solar` | **Excalibur Solar — Lâmina de Pena** *(Angelica Solis)* | **6** | 85 | `1×3` · 3.0 kg | 5 | ATK +142, MAG +88, DEF +22, MDEF +22, STR +14, INT +12, STA +12, Crit +18%, Hit +16% | **3D: `wpn_leg_paladina_solar.fbx`** · Supernova Sagrada (+40% Luz) + cura aliados em 10% do dano |
| `wpn_leg_inquisidor` | **Rapieira Neural do Inquisidor** *(Lucien Vey)* | **6** | 85 | `1×3` · 2.4 kg | 5 | ATK +134, MAG +108, INT +18, DEX +16, SPD +4, Crit +22%, Hit +20% | **3D: `wpn_leg_inquisidor.fbx`** · +30% chance Silence/Petrify/Blind; ignora 25% MDEF |

### 4.10 ARMAS DE 1 MÃO LONGE (`OneHandRanged`)
| Código | Nome | Tier | Lv | Grade / Peso | Gemas | Status | 3D / Efeito Especial |
| :--- | :--- | :---: | :---: | :---: | :---: | :--- | :--- |
| `w1r_t1_pistola_pulso` | Pistola de Pulso Compacta | **1** | 1 | `1×2` · 2.0 kg | 0 | ATK +12, Alcance +3, Hit +6% | — |
| `w1r_t2_orbe_safira` | Orbe Flutuante Safira | **2** | 15 | `1×1` · 1.5 kg | 1 | ATK +10, MAG +28, MP +30, INT +4, Alcance +4, Hit +8% | — |
| `w1r_t3_pistolas_quanticas` | Pistolas Quânticas Gêmeas | **3** | 35 | `2×2` · 2.6 kg | 2 | ATK +44, MAG +18, DEX +7, SPD +2, Alcance +4, Crit +10%, Hit +10% | Dispara 2× por ação |
| `w1r_t4_grimorio_singular` | Grimório da Singularidade | **4** | 55 | `2×2` · 2.0 kg | 3 | ATK +20, MAG +78, MP +85, INT +12, Alcance +5, Crit +11%, Hit +12% | +18% dano Fogo/Gelo/Veneno/Éter |
| `wpn_ultra_meialua_runica` | **Meia-Lua Rúnica do Eclipse** | **5** | 75 | `2×2` · 2.1 kg | 4 | ATK +104, MAG +58, DEX +16, SPD +4, Alcance +5, Crit +19%, Hit +16% | **3D: `wpn_ultra_meialua_runica.fbx`** · Atravessa 3 inimigos e retorna (+60% dano na volta) |
| `wpn_leg_hibrida` | **Chicote Vivo Dracônico Estelar** *(Nyra Astria)* | **6** | 85 | `2×2` · 2.5 kg | 5 | ATK +138, MAG +96, STR +12, DEX +16, STA +12, Alcance +4, Crit +19%, Hit +16% | **3D: `wpn_leg_hibrida.fbx`** · Puxa inimigos + aplica Veneno/Fogo (+35% Sopro Cósmico) |
| `wpn_leg_gemeos` | **Orbe Astrolábio da Anomalia** *(Selene & Noxian)* | **6** | 85 | `2×2` · 1.8 kg | 5 | ATK +54, MAG +152, MP +180, INT +22, DEX +12, Alcance +6, Crit +20%, Hit +18% | **3D: `wpn_leg_gemeos.fbx`** · Alterna Celeste/Abissal dobrando bônus de Magic Burst |

### 4.11 ARMAS DE 2 MÃOS PERTO (`TwoHandMelee` — Desequipa Escudo)
| Código | Nome | Tier | Lv | Grade / Peso | Gemas | Status | 3D / Efeito Especial |
| :--- | :--- | :---: | :---: | :---: | :---: | :--- | :--- |
| `w2m_t1_machado_orbital` | Machado Pesado Orbital | **1** | 1 | `2×3` · 5.5 kg | 0 | ATK +22, STR +3 | — |
| `w2m_t2_espadão_vazio` | Espadão de Obsidiana Bruta | **2** | 15 | `2×3` · 6.4 kg | 1 | ATK +42, STR +6, HP +40, Crit +5% | **3D: `void_greatsword.fbx`** |
| `w2m_t3_machado_plasma` | Machado Gravitacional de Plasma | **3** | 35 | `2×3` · 7.0 kg | 2 | ATK +68, STR +10, STA +6, Crit +8%, Hit +5% | -15% DEF no alvo por 2 turnos |
| `w2m_t4_alabarda_solar` | Alabarda da Coroa Solar | **4** | 55 | `2×3` · 6.8 kg | 3 | ATK +102, MAG +30, STR +14, STA +8, Alcance +1, Crit +11%, Hit +8% | +1.2m Critical Knockback |
| `wpn_ultra_foice_ampulheta` | **Foice da Ampulheta Eterna** | **5** | 75 | `2×3` · 6.2 kg | 4 | ATK +136, MAG +88, STR +14, INT +16, SPD +3, Alcance +1, Crit +16%, Hit +12% | **3D: `wpn_ultra_foice_ampulheta.fbx`** · Rouba 25% CT + Slow/Stop em críticos |
| `wpn_ultra_foice_abissal` | **Foice do Sétimo Vazio** | **5** | 75 | `2×3` · 6.0 kg | 4 | ATK +144, MAG +76, STR +16, DEX +12, Alcance +1, Crit +18%, Hit +12% | **3D: `wpn_ultra_foice_abissal.fbx`** · Rouba 12% HP + +30% dano em alvos `<35% HP` |
| `wpn_leg_grao_arquiteto` | **Lâmina do Arquiteto Supremo — Asa de ANU** *(Valerius Korr)* | **6** | 85 | `2×3` · 5.8 kg | 5 | ATK +178, MAG +95, STR +20, DEX +16, STA +14, SPD +3, Crit +22%, Hit +18% | **3D: `wpn_leg_grao_arquiteto.fbx`** · Arte Suprema (+45% Skillchain Lv.3/4 + corte AoE) |
| `wpn_leg_quebradora` | **Desmontadora Vulcânica Divina** *(Rhea Voss)* | **6** | 85 | `2×3` · 7.8 kg | 5 | ATK +184, DEF +20, STR +24, STA +16, Crit +18%, Hit +14% | **3D: `wpn_leg_quebradora.fbx`** · Quebra 40% DEF/Escudo + explosão ígnea + Wall Slam |
| `wpn_leg_mercenario` | **Âncora Dimensional de Fenda** *(Kieran Ashvale)* | **6** | 85 | `2×3` · 7.4 kg | 5 | ATK +182, MAG +72, STR +22, DEX +14, Jump +2, Crit +24%, Hit +15% | **3D: `wpn_leg_mercenario.fbx`** · Overdrive/Onicorte (+50% dano crítico + teleporte curto) |

### 4.12 ARMAS DE 2 MÃOS LONGE (`TwoHandRanged` — Desequipa Escudo)
| Código | Nome | Tier | Lv | Grade / Peso | Gemas | Status | 3D / Efeito Especial |
| :--- | :--- | :---: | :---: | :---: | :---: | :--- | :--- |
| `w2r_t1_arco_composto` | Arco Composto Estelar | **1** | 1 | `2×3` · 3.2 kg | 0 | ATK +18, DEX +3, Alcance +5, Hit +8% | — |
| `w2r_t2_cajado_eter` | Cajado de Éter Orbital | **2** | 15 | `1×3` · 3.0 kg | 1 | ATK +14, MAG +40, MP +45, INT +6, Alcance +5, Hit +8% | — |
| `w2r_t3_rifle_pulso_pesado` | Rifle Railgun de Pulso | **3** | 35 | `2×3` · 4.8 kg | 2 | ATK +64, DEX +9, Alcance +6, Crit +12%, Hit +14% | +15% Headshot em terreno alto |
| `w2r_t4_arco_foton_soberano` | Arco de Fótons Soberano | **4** | 55 | `2×3` · 3.5 kg | 3 | ATK +94, MAG +34, DEX +14, SPD +2, Alcance +7, Crit +16%, Hit +18% | +25% dano atacando de altura `+1.5m` |
| `w2r_t5_arco_nebula_eterna` | Arco da Nebulosa Eterna | **5** | 75 | `2×3` · 3.2 kg | 4 | ATK +132, MAG +64, DEX +18, INT +10, SPD +4, Alcance +8, Crit +21%, Hit +22% | Ricocheteia em até 2 alvos secundários (55% dano) |
| `wpn_leg_engenheiro` | **Canhão Gravitacional Singular** *(Dante Ferros)* | **6** | 85 | `2×3` · 6.2 kg | 5 | ATK +174, DEX +22, STA +12, Alcance +8, Crit +25%, Hit +25% | **3D: `wpn_leg_engenheiro.fbx`** · Tiro Cirúrgico (Immobilize/Disable + 2× Headshot) |
| `wpn_leg_corsario` | **Tridente-Bússola do Corsário Estelar** *(Darian Locke)* | **6** | 85 | `2×3` · 5.4 kg | 5 | ATK +164, MAG +82, DEX +20, SPD +5, Alcance +6, Crit +23%, Hit +20% | **3D: `wpn_leg_corsario.fbx`** · Rajada Orbital (4 golpes) + +25% drop/roubo de loot |

---

## 5. Equipamentos Base Legados & Pets Companheiros (`ItemCatalog.cs`)

| Código | Nome | Slot | Tier | Status Base |
| :--- | :--- | :--- | :---: | :--- |
| `eq_sword_iron` | Espada de Titânio | Arma 1M | 1 | ATK +10 |
| `eq_plasmablade` | Lâmina de Plasma | Arma 1M | 2 | ATK +18, Crit +5% |
| `eq_axe_plasma` | Machado de Plasma | Arma 2M | 2 | ATK +24, Crit +4% |
| `eq_shield_aegis` | Escudo Égide | Escudo | 2 | DEF +14, HP +35 |
| `eq_aetherstaff` | Cajado de Éter | Arma 2M Longe | 2 | MAG +20, MP +25, Alcance +3 |
| `eq_bow_cosmic` | Arco Cósmico | Arma 2M Longe | 2 | ATK +16, Alcance +4, Hit +8% |
| `eq_rifle_pulse` | Rifle de Pulso | Arma 2M Longe | 3 | ATK +28, Alcance +5, Crit +8% |
| `eq_dual_pistols` | Pistolas Duplas | Arma 1M Longe | 2 | ATK +18, SPD +2, Alcance +3 |
| `eq_spellbook_void` | Grimório do Vazio | Arma 1M Longe | 3 | MAG +26, MP +35, Alcance +4 |
| `eq_antimatter_orb` | Orbe de Antimatéria | Arma 1M Longe | 3 | MAG +30, Crit +10%, Alcance +4 |
| `eq_hidden_blade` | Lâmina Oculta | Arma Oculta | 2 | ATK +14, Crit +10%, SPD +2 |
| `eq_exoarmor` | Exo-Armadura | Armadura | 2 | DEF +16, HP +50 |
| `eq_head_cocar_tech` | Cocar Cósmico Tech | Cabeça | 3 | MAG +14, DEF +10, MP +30 |
| `eq_necklace_crystal` | Colar de Cristal | Colar 1 | 2 | MAG +10, MP +25 |
| `eq_ring_aether` | Anel de Éter | Anel 1/2 | 2 | ATK +6, MAG +6, Crit +4% |
| `relic_dimensional_ring` | Anel que Conecta as Dimensões | Anel 1/2 | **6** | ATK +12, MAG +12, DEF +10, SPD +3, HP +50, MP +30 |
| `pet_partoralemao` | Pet: Pastor Alemão | Pet (1 ativo) | 3 | ATK +12, DEF +10, HP +45, Crit +5% |
| `pet_pug` | Pet: Pug Cósmico | Pet (1 ativo) | 3 | MAG +12, MP +35, SPD +2, Hit +6% |
| `pet_roundrover` | Pet: RoundRover 4×4 | Pet (1 ativo) | 4 | DEF +18, HP +65, +Farol Noturno |
| `pet_spacesgip` | Pet: Nave-Abelha | Pet (1 ativo) | 4 | ATK +10, MAG +14, SPD +4, Alcance +1 |

---

## 6. Sistema Expandido por Classe de Peso (`TieredGearAndJewelrySystem.cs`)

### 6.1 36 Armaduras (6 por Tier da Tier 1 à 6: 2 Pesadas + 2 Médias + 2 Leves) — Todas com Habilidade Única
- **Pesado (`Heavy`):** `+135%–145%` HP/DEF/MDEF + alto `STA` + passiva defensiva exclusiva.
- **Médio (`Medium`):** balanceado em HP, DEF, ATK, MAG e atributos + passiva tática exclusiva.
- **Leve (`Light`):** `+165%` ATK ou MAG + alto `Crit%`/`SPD`, porém apenas `42%` DEF + passiva ofensiva exclusiva.

| Tier | Classe | Código | Nome | Habilidade Única Exclusiva |
| :---: | :---: | :--- | :--- | :--- |
| **1** | Pesado | `eq_t1_hv_bastiao` | Couraça Pesada do Bastião Orbital | **Casco Inabalável I:** -5% dano físico quando HP > 60% |
| **1** | Pesado | `eq_t1_hv_titaneo` | Placa Pesada de Titânio Denso | **Reserva Vital I:** Regenera +4 HP por turno |
| **1** | Médio | `eq_t1_md_explorador` | Traje Médio do Explorador Estelar | **Equilíbrio Tático I:** +4% ATK e +4% DEF ao iniciar combate |
| **1** | Médio | `eq_t1_md_sentinela` | Armadura Média de Sentinela Safira | **Pulso Estabilizador I:** +5% ganho de TP |
| **1** | Leve | `eq_t1_lt_espectro` | Veste Leve do Espectro Fóton | **Corte Relâmpago I:** +6% dano crítico e +3% velocidade |
| **1** | Leve | `eq_t1_lt_arcano` | Manto Leve do Conduíte Etéreo | **Centelha Arcana I:** +6% dano mágico |
| **2** | Pesado | `eq_t2_hv_colosso` | Couraça Pesada do Colosso Safira | **Muralha de Impacto II:** -9% dano físico e +15% resist. Knockback |
| **2** | Pesado | `eq_t2_hv_aegis` | Armadura Pesada Égide Cristalina | **Núcleo Regenerativo II:** Regenera +12 HP/turno + +8% resist. Veneno |
| **2** | Médio | `eq_t2_md_vanguarda` | Exo-Traje Médio da Vanguarda | **Cadência Versátil II:** +8% ATK/MAG no 1º turno |
| **2** | Médio | `eq_t2_md_cronos` | Armadura Média de Fluxo Orbital | **Sincronia de Carga II:** +10% ganho de TP e -8% custo MovePoints |
| **2** | Leve | `eq_t2_lt_falcao` | Traje Leve do Falcão Quântico | **Instinto Predador II:** +12% dano costas/flancos |
| **2** | Leve | `eq_t2_lt_plasma` | Manto Leve de Fissão de Plasma | **Sobrecarga Elemental II:** +12% dano Fogo/Gelo/Veneno/Éter |
| **3** | Pesado | `eq_t3_hv_fortaleza` | Couraça Pesada Fortaleza de ANU | **Escudo Gravitacional III:** Barreira inicial de 10% do HP Máx |
| **3** | Pesado | `eq_t3_hv_basalto` | Placa Pesada de Obsidiana Viva | **Contra-Pulso Cinético III:** Reflete 10% do dano melee recebido |
| **3** | Médio | `eq_t3_md_arconte` | Armadura Média do Arconte Estelar | **Harmonia de Combate III:** +12% dano Skillchain e +10% DEF após skill |
| **3** | Médio | `eq_t3_md_horizonte` | Traje Médio do Horizonte Safira | **Adaptação Quântica III:** +15% resist. ao último elemento recebido (2t) |
| **3** | Leve | `eq_t3_lt_lamina_luz` | Veste Leve da Lâmina de Fóton | **Frenesi Cirúrgico III:** +16% dano crítico e +8% chance Headshot |
| **3** | Leve | `eq_t3_lt_nebulosa` | Manto Leve da Nebulosa Carmesim | **Ressonância de Mana III:** +18% dano mágico + recupera 4% MP ao abater |
| **4** | Pesado | `eq_t4_hv_tita_solar` | Couraça Pesada do Titã Solar | **Bastião Imortal IV:** -14% todo dano recebido + imune a Critical Knockback |
| **4** | Pesado | `eq_t4_hv_santuario` | Armadura Pesada do Santuário Dourado | **Aura Protetora IV:** Aliados a 4m ganham +12% DEF/MDEF e +2% HP/turno |
| **4** | Médio | `eq_t4_md_constelacao` | Armadura Média das Constelações | **Alinhamento Estelar IV:** +15% ATK/MAG e +12% DEF em terreno alto |
| **4** | Médio | `eq_t4_md_equilibrio` | Exo-Couraça Média do Equilíbrio | **Dobra Tática IV:** -1 turno cooldown de skills + +15% ganho TP |
| **4** | Leve | `eq_t4_lt_eclipse` | Traje Leve do Ceifador do Eclipse | **Execução Dimensional IV:** +24% dano físico em alvos <50% HP + 10% esquiva |
| **4** | Leve | `eq_t4_lt_supernova` | Manto Leve da Supernova Arcana | **Explosão de Magic Burst IV:** +26% Magic Burst e -15% Precast |
| **5** | Pesado | `eq_t5_hv_leviata` | Couraça Pesada do Leviatã Cósmico | **Singularidade Defensiva V:** Converte 20% dano fatal em escudo + imune Petrify/Doom |
| **5** | Pesado | `eq_t5_hv_monolito` | Armadura Pesada Monólito de ANU | **Fortaleza Viva V:** +5% HP/turno + reflete 20% dano físico e mágico |
| **5** | Médio | `eq_t5_md_infinito` | Armadura Média do Infinito Quântico | **Superposição Tática V:** +20% todos atributos por 3t ao gerar Skillchain |
| **5** | Médio | `eq_t5_md_espiral` | Exo-Traje Médio da Espiral Temporal | **Eco Cronométrico V:** 18% chance de agir 2× seguidas |
| **5** | Leve | `eq_t5_lt_taquion` | Veste Leve do Assassino Táquion | **Ruptura de Realidade V:** Ignora 30% DEF + +32% dano crítico (+1.2m Knockback) |
| **5** | Leve | `eq_t5_lt_vazio_puro` | Manto Leve do Vazio Transcendental | **Fissão Primordial V:** +36% dano mágico + ignora 30% MDEF |
| **6** | Pesado | `eq_t6_hv_deus_muralha` | Couraça Única do Arquiteto Eterno | **Imunidade Cósmica VI:** Protect + Shell + Auto-Reraise + -25% dano sofrido |
| **6** | Pesado | `eq_t6_hv_coracao_anu` | Armadura Única Coração de ANU | **Égide Soberana VI:** Converte 25% DEF em ATK/MAG + cura 6% HP/turno no grupo |
| **6** | Médio | `eq_t6_md_borboleta` | Regália Única da Borboleta Cósmica | **Harmonia Absoluta VI:** +25% ATK/MAG/DEF/MDEF + 20% Haste + imune Slow/Stop |
| **6** | Médio | `eq_t6_md_soberano` | Armadura Única do Portador do Destino | **Convergência dos 7 Cristais VI:** +35% Skillchain/Magic Burst + 5% HP/MP/turno |
| **6** | Leve | `eq_t6_lt_luz_zero` | Veste Única da Velocidade Zero-G | **Golpe da Singularidade VI:** +45% dano físico/crítico + sangramento cósmico + 200 TP |
| **6** | Leve | `eq_t6_lt_oraculo_sup` | Manto Único da Consciência Estelar | **Onisciência Arcana VI:** +50% dano mágico, -30% MP e 20% duplo cast grátis |

### 6.2 30 Anéis de Tier (5 por Tier · Equipáveis em Anel 1 e Anel 2)
| Tipo | Códigos (`t = 1..6`) | T1 (Normal) | T2 (Raro) | T3 (Épico) | T4 (Lendário) | T5 (Ultra) | T6 (Único) |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| **Anel de Proteção** | `ring_prot_t1..t6` | +5% Elem / +8% Debuff | +10% / +16% | +16% / +26% | +23% / +38% | +32% / +52% | +42% / +70% |
| **Anel de Força (STR)** | `ring_str_t1..t6` | +3 STR / +4% AtkSpd | +6 / +8% | +11 / +13% | +17 / +19% | +24 / +26% | +34 / +35% |
| **Anel de Inteligência (INT)** | `ring_int_t1..t6` | +3 INT / +4% AtkSpd | +6 / +8% | +11 / +13% | +17 / +19% | +24 / +26% | +34 / +35% |
| **Anel de Destreza (DEX)** | `ring_dex_t1..t6` | +3 DEX / +4% AtkSpd | +6 / +8% | +11 / +13% | +17 / +19% | +24 / +26% | +34 / +35% |
| **Anel de Vitalidade (STA)** | `ring_sta_t1..t6` | +3 STA / +4% AtkSpd | +6 / +8% | +11 / +13% | +17 / +19% | +24 / +26% | +34 / +35% |

### 6.3 Colares / Amuletos de Bônus de Habilidade (117 Skills × 6 Tiers = 702 Amuletos Únicos)
- **Código automático para TODAS as 117 habilidades reais do jogo (`SkillTreeSystem`):** `neck_{skillId}_t1` até `neck_{skillId}_t6` (ex.: `neck_skill_flare_burst_t1..t6`, `neck_ora_rollback_t1..t6`, `neck_leg_pal_nova_t1..t6`).
- **Miniatura dedicada por Skill + Tier:** `Game/Assets/Resources/Textures/UI/Items/Amulets/neck_{skillId}_t{1..6}.png` (carregamento automático em `SplitCharacterModalPanel.cs` + `TieredGearAndJewelrySystem.cs`).
- **Prompts Positivos e Negativos completos de todos os 117 Amuletos (T1 a T6):** ver documento dedicado **[Prompts dos Amuletos de Skills.md](Prompts%20dos%20Amuletos%20de%20Skills.md)**.
- **Progressão do Bônus Exclusivo na Habilidade Alvo (`CombatUnitState.GetEquippedSkillPowerMultiplier(skillId)`):**
  - **T1 (Normal):** `+8%` potência · MDEF +4 · MP +12 · INT +2
  - **T2 (Raro):** `+16%` potência · MDEF +10 · MP +28 · INT +4
  - **T3 (Épico):** `+26%` potência · MDEF +18 · MP +55 · INT +6
  - **T4 (Lendário):** `+38%` potência · MDEF +30 · MP +95 · INT +8
  - **T5 (Ultra Lendário):** `+52%` potência · MDEF +46 · MP +150 · INT +10
  - **T6 (Único):** `+70%` potência **+ `-15%` custo de MP da habilidade** · MDEF +68 · MP +230 · INT +12
