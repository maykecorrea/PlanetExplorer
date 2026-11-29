# Plano de Ambiente · Fase 1 (Khar-Dûn, Cenários A/B/C)

Branch `feat/world-env-phase1` (base `fix/qa-build-2711` @ c64f98b). **Nada foi compilado nem rodado no Unity.** Quem compila e roda é só o 3d Specialist.

## 1. Zonas (caminho do jogador → cena)
| Etapa | Cena | Onde (x do mundo, m) | Clima |
|---|---|---|---|
| 1 Deserto + nave | A | 0–30 (nave 6,16 · spawn 11,21) | sol forte quente, poeira dourada |
| 2 Meio areia / meio pedra | A | 30–62 (a mistura é por ruído, sem linha reta) | sol quente, neblina bege |
| 3 Só rocha | A | 62–92 | sol mais baixo, neblina cinza-quente |
| 4 Entrada da caverna | A | 92–115 (arco 67,10) | sol fraco, ambiente escuro, cristais acendem |
| 5 Caverna | B e C | B inteira; C: entrada/portal → Cidade do Koor → boss/magma | breu frio, cristais são a luz |

O clima muda suave pelo eixo X (`KharDunZoneAtmosphere`: sol, ambiente Trilight, neblina Exp², exposição, saturação, contraste, vinheta), com transição de 1,6 s.

## 2. Paleta (hex)
- Sol: deserto `#FFE0B2` (1,65) → rocha `#FAD6B2` (1,30) → entrada `#E6CCB2` (0,95)
- Neblina: deserto `#CCAB80` (0,0085) → areia/pedra `#A89175` → rocha `#75695C` → entrada `#29292E` (0,013)
- Ambiente deserto: céu `#858078`, chão `#4C3B29`
- Caverna B: luz `#8CADF2` (0,18), céu `#1A2130`, neblina `#090B12` (0,016)
- Caverna C boss/magma: luz `#FF8C4C` (0,16), neblina `#120908`
- Chão areia `#FFDBAD` · penhasco de areia `#FFC78F` · penhasco de rocha `#DBCCBD` · parede da caverna `#8591AB`
- Fogo `#FF9442` · veio ciano `#128094` (HDR, só na caverna) · teto da caverna `#030405`

## 3. Luzes (orçamento URP Forward+, limite 8 por objeto)
- **1 só direcional** com sombra suave por cena. A 2ª "fill" sai (era ela que deixava tudo chapado).
- **Pontuais sem sombra**, com teto de intensidade/alcance:
  - A, x<62: 2,5/9 m, e as `Light_Arena_*` sob sol forte saem.
  - A, 62–92: 3/10.
  - A, entrada: 4,5/13.
  - B: 5/14.
  - C: 5,5/15 (boss/magma 7/18).
  - Portal: no mínimo 8/18.
- **`KharDunEnvLight`** em cada pontual:
  - liga só as **12 mais próximas** do herói dentro de 34–38 m (low-spec: 3), reavaliando a cada 0,3 s;
  - modos: Fire = flicker Perlin na intensidade/alcance e na posição; Magma = flicker lento; CrystalPulse = ±8%; Steady = checkpoint/baú/sockets.
- **Glow falso** (billboard aditivo, 0 luz) em cada cristal. A emissão real fica por faixa: sol 1,3 · sombra 2,0 · caverna 2,8. Só o que passa do bloom brilha.
- **Fogo real:**
  - A: fogueira em `Socket_Camp_Hearth`, com anel de pedras, chamas, brasas, fumaça e luz Fire 3,2/9.
  - C: braseiro na Cidade do Koor.
  - O doc antigo dizia "sem fogo" em Khar-Dûn. Para voltar atrás: `UseRealFireInCamps = false`.

## 4. Materiais e mistura do chão
- **Shader** `PlanetDiscover/KharDun/GroundBiomeBlend` (URP, PBR):
  - 3 camadas: areia `ground_sand`, rocha `mat_slate_armor`, caverna `ground_rock`; a borda do deserto usa `ground_terracotta`.
  - Só texturas que já existem no projeto.
  - Pesos por vértice calculados por uma função contínua do mundo, então não há emenda entre tiles. A mistura usa height blend pela luminância da textura, mais uma variação macro.
- **Vértice:**
  - R = areia, G = caverna;
  - B = brilho do tipo de tile (herdado do material antigo);
  - A = oclusão falsa (pé de parede e borda de buraco).
- **Veios ciano:** dessaturados fora da caverna. Na caverna ganham emissão leve.
- **Se o shader der erro**, cai automaticamente em URP/Lit com rocha/basalto.

## 5. Bordas
- **Fora (A):**
  - chão contínuo fora do grid, uma tigela de cratera que sobe, então não há mais vazio preto;
  - 3 anéis de penhascos/blocos a 3–6 m, 10–15 m e 22–30 m, com 5–8, 11–17 e 18–28 m de altura, ou seja, acima da câmera tática (24–40 m a 38°);
  - areia no oeste, rocha no meio, basalto/estalagmite perto do arco; o fundo do arco é 35% mais alto.
- **Dentro (B/C):** parede reta `cave_wall_straight_01` colada na borda (9–11 m), mais blocos atrás (13–18 m) e **teto preto** a 30 m.
- **`KharDunEdgeOccluderFader`:** a borda que ficar entre a câmera e o herói vira só sombra.

## 6. Como aplicar e capturar (só o 3d Specialist)
Pré-requisitos: ≥3 GB livres, nenhum outro Unity aberto nesse projeto, e **sem `-nographics`** (a captura precisa de GPU/xvfb).
```
cd /var/tmp && timeout 2400 xvfb-run -a -s "-screen 0 1280x1024x24" \
  /home/box/Unity/Hub/Editor/6000.3.28f1/Editor/Unity -batchmode \
  -projectPath /var/tmp/pe_world_env_wt/Game \
  -executeMethod PlanetDiscover.EditorTools.KharDunPhase1EnvironmentPass.CaptureBeforeApplyAfterBatch \
  -logFile /var/tmp/pe_world_env_wt/env_fase1_unity.log
```
- Capturas em `/var/tmp/pe_world_env_wt/Captures_EnvFase1/{antes,depois}/{A|B|C}_{zona}.png` (1600×900). A pasta muda com `PD_ENV_CAPTURE_DIR=/outra/pasta`.
- Zonas capturadas:
  - A: `1_deserto_nave`, `2_areia_pedra`, `3_rocha`, `4_entrada_caverna`, `borda_oeste_deserto`, `borda_norte_rocha`, `borda_sul_zoom40`.
  - B: `5a_caverna_entrada`, `5b_caverna_pilares`, `borda_norte`, `borda_oeste_portal_zoom40`.
  - C: `5c_caverna_entrada_portal`, `5d_cidade_do_koor`, `5e_corredor`, `5f_boss_magma`, `borda_oeste_zoom40`.
- Outros métodos:
  - `...ApplyAllBatch` (só aplica);
  - `...CaptureOnlyBatch` (só captura, pasta `atual`).
- Menu: **Planet Discover → Khar-Dûn → Ambiente Fase 1**.
- O passe é idempotente e também roda sozinho no fim do `KharDunFullSceneDresser`, antes de salvar cada cena.
- **O que ele altera:** as 3 cenas, os materiais em `Assets/Resources/Materials/KharDun/EnvFase1/`, as malhas `EnvFase1_*` e `fx_env_soft_glow.png` (gradiente radial procedural, não é IA). Tudo isso precisa ser commitado depois de rodar.

## 7. Riscos
- **Nada foi compilado.** API conferida no código-fonte do URP 17.3, mas pode haver erro de digitação.
- **Shader custom:**
  - pode falhar em alguma plataforma (tem fallback);
  - os UsePass do Lit deixam o material fora do SRP Batcher (custo pequeno, só no chão).
- **Modelos de borda:** o eixo e o tamanho reais não são conhecidos. Pode sobrar fresta ou ter bloco virado; ajustar `Advance`/altura no `RingSpec`.
- **Captura "antes":** não mostra o override de runtime antigo de B/C (HD2D), só a cena salva.
- **Lanterna HD2D do herói** continua ligada em B/C (é desejado, mas soma 1–2 luzes).
- **Braseiro em C:** posição chutada (KorrShelter + 1,8/1,4 m).
- **Fogo** contradiz o doc antigo "sem fogo".
