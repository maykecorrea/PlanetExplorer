# Plano · Luz AAA da Fase 1 (Khar-Dûn A/B/C) — alvo Diablo 4/5

> **Reconciliação (29/11):** este plano descreve o que a `feat/lighting-aaa` acrescenta. A base visual aprovada de fogo, cristais facetados e braseiro do Koor está na `feat/light-sources-pass` (a0d46f9) e **não é refeita**. Um único flicker, um orçamento (12 ativas + teto 7,5 + 1 sombra) e um material de cristal (`PD_KharDunCrystalFaceted`). Daqui ficam: lanternas de mina em B/C, shader de magma, Bloom/ACES por zona.


Branch `feat/lighting-aaa` (base `integ/build-2911` c1d8daa + `feat/zone-a-ash-desert` 23ccd81, fast-forward).
**Nada foi compilado nem rodado no Unity** (regra do Mayke: só o 3d Specialist roda Unity/compila). Sem push.

## 0. Regra de ouro (contra a "luz poluída")
A pasta `PlanetExplorer_CONTEXTO/luz/` **não existe** no box (procurei em /workspace, /var/tmp e no repo). Segui as conclusões que já estavam no código (PROPOSTA_MAPA §2.2/§4.4, QA 29/11 do Ambiente Fase 1) e fechei assim:
1. **Toda luz tem fonte visível** (fogo, lanterna, cristal, lava). Luz colorida "no ar" sem fonte = fraca ou vira lanterna.
2. **Poucas luzes fortes, breu entre elas**: poças de luz espaçadas (≥ 11 m), nada de "fill" colorido.
3. **Brilho = emissão + bloom de limiar alto**, não dezenas de pontuais. Só núcleo/borda passam do limiar.
4. **1 direcional por cena** (já era) + **no máximo 1 pontual com sombra** por vez (a fonte permitida mais perto do herói).

## 1. Orçamento (URP 17 · PC_Renderer = Forward+, Mobile = Forward 4/objeto)
| Item | PC | Modo leve (`PerformanceProfile.IsLowSpec`) |
|---|---|---|
| Pontuais de cenário ligadas (`KharDunEnvLight`) | 12 mais perto do herói (dist/prioridade), reavalia a cada 0,3 s | 3 mais perto da câmera (quem manda é o `PerformanceProfile.LimitLights`) |
| Pontuais com sombra | **1** (`KharDunLightingProfile.MaxShadowedDesktop`), só fogo/lanterna/lava a ≤ 11–30 m | 0 (sombras desligadas) |
| Lanternas novas | B ≤ 7, C ≤ 9 | idem (só 3 acendem) |
| Rebote da lava | ≤ 4 (eram 8) | — |
| Pós (Bloom/ACES) | `KharDunLightingDirector` | Volumes desligados (não roda) |

## 2. Por tipo de luz
| Tipo | Cor | Intens. / alcance | Modo | Sombra | Visual |
|---|---|---|---|---|---|
| Fogueira (nave/acampamento) | `#FF9A4D` | 3,0 / 9,5 m × escala do fogo | Fire: flicker 3 oitavas **0,86–1,12**, alcance 0,97–1,03, cor puxa p/ brasa (`G×0,78 B×0,55`) até 35% | sim, se for a mais perto (≤ 14 m) | + **faíscas** com rajadas (stretch, gravidade 0,55), glow falso α ≤ 0,20 e tamanho ≤ 3 m×escala (antes 0,35 estourava) |
| Brasa da nave `Light_ZA_Nave_Brasa` | mantém `#FF8038` 6,5/24 (aprovado) | — | Fire novo | sim (≤ 30 m) | — |
| Lanterna de mina (B/C) | `#FFA65C`, vidro `#FFB36B`×2,2 | 2,6 / 7,5 m | **Torch** (novo): 0,90–1,06, mais rápido | sim (≤ 11 m) | poste + braço + gaiola de ferro `#2E2925` (metal 0,75), vidro emissivo, chaminha, glow α 0,16 |
| Cristal | `#5CCBFF` | 1,6 / 5,5 m | CrystalPulse ±8% | nunca | shader novo (abaixo) |
| Rebote da lava | `#FF6A2B` | 4,2 / 11 m | Magma | não (só `Light_MagmaRift_Glow` ≤ 6/16, sombra ≤ 20 m) | lava nova (abaixo) |

### Cristais (o "borrão" do Valerius)
Causa: `Mat_ZoneA_CrystalBlue` era URP/Lit com emissão `(0,25; 1,35; 2,4)` no corpo **inteiro** + glow falso de 2,6–4,2 m α 0,32 → mancha chapada sem forma.
Agora `PlanetDiscover/KharDun/Crystal` (`PD_KharDunCrystal.shader`):
- corpo escuro espelhado (smooth 0,88) que reflete sol/luzes;
- normal de **faceta** (derivadas de tela, 70%) + variação de brilho por faceta (±45%);
- **núcleo** sobe da base (22%) à ponta (100%) pela altura do mesh (`_ObjHeightRange` do bounds);
- **borda Fresnel** (pot. 3);
- pulso ±8% na **mesma fase** da luz (semente `|x·12,9898 + z·78,233| mod 97`).
Faixas: sol (A longe da caverna) núcleo 0,90/borda 1,20 · sombra (A, < 48 m do arco) 1,15/1,50 · caverna 1,35/1,70.
Glow falso dos cristais: α ≤ 0,12 (A) / 0,16 (caverna), tamanho ≤ 1,8 m. Materiais em `Assets/Resources/Materials/KharDun/LuzAAA/Mat_LuzAAA_Cristal_<malha>_<matiz>_T<faixa>.mat`.

### Lava do boss (C)
`Mat_Em_MagmaRiftLava` (laranja × 2,65 no chão inteiro) → `PlanetDiscover/KharDun/Magma`: crosta de basalto `#16110F` fosca + rachaduras derretidas (sulcos do albedo + ruído no mundo, fluxo 0,06), núcleo HDR `(4,2; 1,35; 0,25)`, borda morna `(0,9; 0,18; 0,03)`, pulso 12%. A neblina come só 60% da lava.

## 3. Por zona
| Zona | Ambiente / exposição | Bloom (limiar / intens. / scatter / tint) | Tonemap |
|---|---|---|---|
| A nave → trilhas (dia, **aprovado**) | **sem mudança** (chaves v2.2 do `KharDunZoneAtmosphere`) | 1,42 / 0,24 / 0,44 / `#FFFFFF` (= antes) | ACES |
| A entrada da caverna | sem mudança | 1,30 / 0,28 / 0,50 / `#EAF4FF` | ACES |
| B caverna funda → entrada | ambiente ×0,78, "sol" ×0,80, exposição −0,10 (sobre o ganho QA 29/11) | 1,10 / 0,34 / 0,58 / `#E3F0FF` → 1,15 / 0,30 / 0,55 | ACES |
| C corredor / Koor / portal | idem B | 1,10 / 0,34 / 0,56 `#F2EEFF` · 1,08 / 0,34 `#FFF0E0` · 1,10 / 0,34 `#E6EEFF` | ACES |
| C boss / magma | idem B | **1,00 / 0,42 / 0,62 / `#FFE0C4`** | ACES |
Intensidade do bloom × `GameSettingsManager.BloomIntensityScale` (Configurações). Transição suave pelo eixo X (smoothstep, 1,6 s).

### Luzes coloridas sem fonte (B/C)
- `Light_CavernRing_*` (B) e `Light_Loop_*` (C): **quentes** → viram a lanterna da parede mais perto (≤ 7 m); **ciano** → luz de cristal 1,6/5,5 em cima do cristal mais perto (≤ 6 m).
- `Light_EntryStairs` (B, quente) → lanterna.
- `Light_WestWall_AmbientRim` 1,2/8, `Light_CidadeDoKoor_CyanRim` 1,6/6, `Light_Boss_Colosso_VioletRim` 2,0/12, todas 40% dessaturadas.
- Lanternas extras: tiles andáveis encostados no muro, "o ponto mais longe de toda fonte quente" até o teto; nunca na arena do boss (16 m da lava), nem a < 3,2 m de baú/checkpoint/portal.

## 4. Arquivos
- `Scripts/Presentation/Environment/KharDunLightingProfile.cs` (novo): presets, flicker/pulso, orçamento puro, chaves de pós.
- `Scripts/Presentation/Environment/KharDunLightingDirector.cs` (novo): Bloom + ACES por zona em runtime.
- `Scripts/Presentation/Environment/KharDunEnvLight.cs`: modo `Torch`, flicker novo, cor de brasa, sombra por orçamento (`AllowShadows`, `ShadowDistance`).
- `Resources/Shaders/Environment/PD_KharDunCrystal.shader`, `PD_KharDunMagma.shader` (novos).
- `Scripts/Editor/KharDunPhase1EnvironmentPass.LightingAAA.cs` (passe) e `.LightingAAACapture.cs` (menus/batch/capturas).
- `KharDunPhase1EnvironmentPass.cs` e `.ZoneA.cs`: 1 linha cada (o passe roda no fim dos passes de ambiente).
- `Tests/EditMode/KharDunLightingAAATests.cs` (15 testes).
Root novo na cena: `08_LuzAAA` (diretor + lanternas). Idempotente.

## 5. Como rodar (só o 3d Specialist)
**O worktree `/var/tmp/pe_lighting_wt` é esparso** (sem png/fbx/jpg/BlenderSource, por falta de disco): não abre como projeto. Faça merge/sync da branch no projeto de integração (`/var/tmp/pd_integ_proj`) e restaure depois.
Pré-requisitos: `pgrep -f Unity` vazio, `free -g` ≥ 3 GB livres, **sem `-nographics`**.

Aplicar + capturas antes|depois, **uma cena por vez** (cada uma cabe em 900 s):
```
for S in A B C; do
  cd /var/tmp && timeout 900 xvfb-run -a -s "-screen 0 1600x900x24" \
    /home/box/Unity/Hub/Editor/6000.3.28f1/Editor/Unity -batchmode \
    -projectPath /var/tmp/pd_integ_proj \
    -executeMethod PlanetDiscover.EditorTools.KharDunPhase1EnvironmentPass.LightingCaptureApplyBatch$S \
    -logFile /var/tmp/luz_aaa_$S.log || break
done
```
- Capturas (1600×900): `/workspace/games/PlanetExplorer_CONTEXTO/lighting_aaa/{antes,depois}/` — muda com `PD_LIGHTING_CAPTURE_DIR=/outra/pasta`.
  - A: `A_1_fogueira_nave`, `A_2_fogueira_acampamento`, `A_3_cristais_valerius`, `A_4_cristais_valerius_aberta`, `A_5_visao_nave`, `A_6_visao_trilhas`, `A_7_visao_entrada_caverna`
  - B: `B_1_tochas_anel`, `B_2_tochas_escada`, `B_3_cristais`, `B_4_visao_entrada`, `B_5_visao_geral`
  - C: `C_1_tochas_loop`, `C_2_tochas_loop`, `C_3_boss_magma`, `C_4_boss_magma_perto`, `C_5_visao_cidade_koor`, `C_6_visao_geral`
  - Mesmo enquadramento no antes e no depois; a captura emula o orçamento de luz/sombra do jogo no foco.
- Outros: `...LightingCaptureApplyBatch` (A+B+C de uma vez, pode passar de 900 s), `...LightingApplyBatch` (só aplica e salva), `...LightingCaptureOnlyBatch` (pasta `atual`).
- Menu: **Planet Discover → Khar-Dûn → Luz AAA**.
- Depois de rodar, commitar: as 3 cenas + `Assets/Resources/Materials/KharDun/LuzAAA/*`.

Testes EditMode:
```
cd /var/tmp && timeout 900 xvfb-run -a /home/box/Unity/Hub/Editor/6000.3.28f1/Editor/Unity -batchmode \
  -projectPath /var/tmp/pd_integ_proj -runTests -testPlatform EditMode \
  -testFilter "PlanetDiscover.Tests.EditMode.KharDunLightingAAATests" \
  -testResults /var/tmp/luz_aaa_editmode.xml -logFile /var/tmp/luz_aaa_editmode.log
```
(sem `-testFilter` roda a suíte inteira.)

## 6. Riscos
- **Não compilado.** API conferida no URP 17.3 do `pd_integ_proj/Library/PackageCache`; pode sobrar erro de digitação.
- Shaders novos usam `UsePass` do Lit (fora do SRP Batcher, custo pequeno). Se der erro, o passe **não troca** o material (log `[LuzAAA] shader com erro`).
- Faceta por derivadas: em cristal muito pequeno na tela pode "cintilar"; baixar `_Facet` para 0,4.
- Altura do núcleo usa o bounds do mesh: prop com pivô estranho pode acender ao contrário (ajustar `_ObjHeightRange`).
- Lanternas: posição pelo grid (encosta no tile bloqueado); pode entrar um pouco na parede ou ficar atrás de estalagmite. Ver capturas `B_1/B_2/C_1/C_2`.
- Lanterna = fogo nas cavernas: o doc antigo dizia "sem fogo em Khar-Dûn" (pergunta ainda aberta com o Mayke). Para trocar para "lanterna de cristal", mudar `CaveLantern.Color` e o vidro para ciano.
- Caverna mais escura (×0,78): se ficar escura demais, subir `LanternLitAmbientScale`.
- A lanterna HD2D do herói não aparece nas capturas do editor (só em Play).
- A captura "antes" do A monta o pico do Valerius em runtime só para a foto (a cena não é salva com ele).
