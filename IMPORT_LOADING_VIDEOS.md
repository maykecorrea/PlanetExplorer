# Vídeos de loading — Planet Discover (feat/dream-world)

Toda tela de loading agora é **vídeo em loop** enquanto a cena carrega em segundo plano
(`LoadSceneAsync`, `allowSceneActivation=false`, mínimo **3 s** de exibição, fade em tempo *unscaled*).
O gerenciador persistente é `LoadingVideoBackdrop` (VideoPlayer → RenderTexture) + `LoadingPreloadDirector`.

* Pasta: `Game/Assets/StreamingAssets/Videos/Loading/` (carregado por URL — não passa pelo importador de vídeo do Unity).
* Formato: **H.264 High, yuv420p, 1920×1080, 30 fps, 6–10 Mbps, `+faststart`, SEM áudio**, loop limpo de 6–12 s
  (primeiro e último frame iguais). O `import_videos.sh` faz tudo isso.
* Sem o arquivo, nada quebra: a tela mostra a **arte estática atual** com zoom lento (Ken Burns) e um véu de 35% da
  **nebulosa cósmica procedural** (`PD_LoadingCosmicNebula`, shader próprio). As telas do sonho, que não têm arte,
  mostram a nebulosa onírica cheia (modo por tier). Quando o vídeo existe, ele faz crossfade por cima (0,45 s).
* O jogo nunca espera o vídeo: a cena ativa quando `progress ≥ 0.9` **e** 3 s passaram; um vídeo travado/corrompido
  (erro ou 20 s sem `Prepare`) cai no fallback.

## Como importar

```bash
cd /var/tmp/pe_dream            # (ou a raiz do repositório)
./import_videos.sh --list       # mostra o que falta
./import_videos.sh ~/Downloads/cratera.mov loading_khardun_surface
./import_videos.sh --dir ~/Downloads/loadings     # arquivos já nomeados (ex.: dream_lucido.mov)
BITRATE=10M FORCE=1 ./import_videos.sh in.mp4 dream_pesadelo
```

O script valida a entrada com `ffprobe` (tem vídeo, ≥ 2 s), transcodifica com `ffmpeg`
(escala/corta para 1920×1080, 30 fps, libx264 High 4.1, 6–10 Mbps, GOP 2 s, sem áudio, faststart), valida a saída
(h264 + yuv420p + sem áudio + moov antes do mdat) e cria o `.meta`. Depois é só commitar o `.mp4` + `.meta`.
> Observação: o VideoPlayer do Unity no **Linux** não decodifica H.264 — os vídeos são para Windows/macOS (alvo do jogo).
> No Linux o jogo simplesmente usa o fallback procedural.

## Ordem de busca (por tela)

1. `loading_<mapId>.mp4` (substitui só aquela tela)
2. `<arte atual>.mp4` (nome da textura de loading de hoje — **o nome recomendado**, cobre os aliases)
3. `loading_<cena>.mp4` (nome da cena em minúsculas)
4. `loading_default.mp4`
5. nada → arte estática + nebulosa procedural

Telas do sonho (`dream_*`) só procuram o próprio arquivo (sem cair no genérico) → nebulosa onírica.

## Todas as telas de loading encontradas e o arquivo esperado

| Tela (mapId) | Onde aparece | Título PT | Arquivo esperado |
|---|---|---|---|
| *(qualquer)* | fallback geral de toda tela | — | `loading_default.mp4` |
| `planet_terra_verde`, `planet_terra_nova` | voltar ao menu/colônia (`PlanetDiscover`), viagem para Terra Nova, fallback de mapa desconhecido | COLÔNIA SOBERANA · TERRA NOVA — BASE DE ANU | `loading_terra_nova.mp4` |
| `chapter01_khardun_surface` | Prólogo → Cap. I (cena A), continuar Cap. I | CAPÍTULO I · MAPA 1 · KHAR-DÛN — SUPERFÍCIE DE FERRO | `loading_khardun_surface.mp4` |
| `chapter01_khardun_crater` *(nova entrada; antes caía na tela genérica)* | volta B → A (escadas) | idem Mapa 1 | `loading_khardun_surface.mp4` (ou `loading_chapter01_khardun_crater.mp4`) |
| `planet_khardun` | viagem estelar para Khar-Dûn | CAPÍTULO I · PLANETA | `loading_khardun_surface.mp4` |
| `chapter01_khardun_cavern` | A → B (caverna dos 4 pilares), C → B, continuar save | CAPÍTULO I · MAPA 2 | `loading_khardun_cavern.mp4` |
| `chapter01_khardun_cenarioC` | B → C (portal oculto) | CAPÍTULO I · MAPA 3 | `loading_khardun_cavern.mp4` (ou `loading_chapter01_khardun_cenarioc.mp4` para separar) |
| `planet_vael_mora`, `planet_oceania` | entrada em Vael-Mora (`VaelMoraFeature`, agora com loading) e viagem estelar | CAPÍTULO II · VAEL-MORA | `loading_vael_mora.mp4` |
| `planet_ferrum_ix`, `planet_ferrum`, `planet_vulcan` | viagem estelar | CAPÍTULO III / SETOR VULCÂNICO | `loading_ferrum_ix.mp4` (Pyros: `loading_planet_vulcan.mp4` para separar) |
| `planet_no_zero`, `planet_cristal` | viagem estelar | CAPÍTULO IV | `loading_no_zero.mp4` |
| `planet_miragem_vidro`, `planet_duna` | viagem estelar | CAPÍTULO V | `loading_miragem_vidro.mp4` |
| `planet_selva_vyr`, `planet_vyr` | viagem estelar | CAPÍTULO VI | `loading_selva_vyr.mp4` |
| `planet_fenda_destrocos`, `planet_fenda` | viagem estelar | CAPÍTULO VII | `loading_fenda_destrocos.mp4` |
| `planet_santuario_eclipse`, `planet_eclipse` | viagem estelar | CAPÍTULO VIII | `loading_santuario_eclipse.mp4` |
| `planet_mar_nevoa_omega` | viagem estelar | CAPÍTULO IX | `loading_mar_nevoa_omega.mp4` |
| `planet_coracao_anu`, `planet_anu_core` | viagem estelar | CAPÍTULO X · CLÍMAX | `loading_coracao_anu.mp4` |
| `cosmic_universe_map` | abrir Mapa Cósmico (Nave-Mãe → PlanetDiscover, modo StarMap) | NAVEGAÇÃO ESTELAR | `loading_cosmic_map.mp4` |
| `mothership_hub` | entrar na Nave-Mãe (nave caída, menu, Cap. I) | NAVE-MÃE · HUB DE COMANDO | `loading_cosmic_map.mp4` (ou `loading_mothership_hub.mp4` para separar) |
| `arena_whitebox_combat` | Arena de teste | SIMULAÇÃO TÁTICA | `loading_arena_combat.mp4` |
| `prologue_anu_citadel` | Prólogo | PRÓLOGO | `loading_prologue_anu.mp4` |
| `dream_errante` | Rest no acampamento com 0–2 Cristais | MUNDO DOS SONHOS · SONHO ERRANTE | `dream_errante.mp4` |
| `dream_lucido` | Rest com 3–6 Cristais | MUNDO DOS SONHOS · SONHO LÚCIDO | `dream_lucido.mp4` |
| `dream_pesadelo` | Rest com 7 Cristais | MUNDO DOS SONHOS · PESADELO | `dream_pesadelo.mp4` |
| `dream_wake` | Acordar (botão ACORDAR, timer, morte no pesadelo) | DESPERTAR | `dream_wake.mp4` |

Os dois caminhos de UI usam o mesmo vídeo: a tela global uGUI (`TransitionToScene`, troca de cena) e a tela
UI Toolkit da cena `PlanetDiscover` (`TransitionToMap`, troca de mapa/planeta dentro da cena).

**Mínimo para cobrir tudo:** 15 arquivos `loading_*` (linhas com arte) + `loading_default.mp4` + 4 `dream_*.mp4`.

## Pré-carregamento (para o loading ficar instantâneo)

* O vídeo do **próximo loading provável** fica `Prepare()`-ado e pausado no 1º frame (até 2 preparados, LRU,
  1 `Prepare` em voo por vez, assíncrono). Gatilhos: entradas de Khar-Dûn a ≤ 1,75 × raio, acampamento (vídeo do
  sonho, raio 14 m) e, dentro do sonho, `dream_wake` o tempo todo.
* **Cena preditiva:** a ≤ 25–40 m de uma entrada liberada e se aproximando (≥ 0,6 s; 1,2 s se só passando),
  `LoadSceneAsync(Single)` com `allowSceneActivation=false`, `Application.backgroundLoadingPriority=Low`,
  `op.priority=-10`. Ao cruzar, a transição "reivindica" a operação (prioridade High só aí), toca o vídeo na hora e
  ativa quando ≥ 0,9 e 3 s passaram.
* Nunca trava: nada novo começa se a média do frame > alvo×1,15, se houve hitch > 50 ms na janela de 60 frames
  ou em combate pesado/cutscene. Só 1 cena estacionada; orçamento de memória de 1,5 GB livre.
* Afastou-se: Unity não aborta um `LoadSceneAsync` estacionado. A cena fica marcada como *stale* (custa a memória de
  uma cena, sem vazar). Se outra transição for pedida, a estacionada é ativada **por baixo do loading** com o init
  dos controladores suprimido e em seguida a cena certa carrega em modo Single (descartando-a).
