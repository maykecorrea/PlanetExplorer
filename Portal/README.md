# Portal Planet Discover (Multi-Jogos + Atualização Diferencial SHA-256)

Instalador único e launcher multi-jogos estilo Level Up! / Riot Client / HoYoPlay para o universo **Planet Discover**.

## Como funciona o fluxo automático de atualização
1. **Você dá `git push` na `main`**:
   - `.github/workflows/build-windows.yml` compila o jogo Unity (`StandaloneWindows64`).
   - `Portal/scripts/publish_delta_manifest.mjs` divide os arquivos do build em chunks de 8 MB comprimidos (`.gz`), compara o `SHA-256` com a versão anterior (`game-win64-latest`), **reaproveita todos os chunks que não mudaram** e sobe apenas os novos para o GitHub Releases (`game-win64-v<N>`), atualizando `manifest.json` em `game-win64-latest`.
2. **Todos os PCs com o Portal instalado**:
   - Ao abrir o **Portal Planet Discover**, o app lê `Portal/catalog.json` e o `manifest.json` de `game-win64-latest`.
   - Compara os hashes locais chunk por chunk, mostra exatamente quantos MB mudaram (ex.: *"Atualização v0.1.42 — apenas 24 MB para baixar"*), baixa só os chunks alterados em paralelo (6 conexões), valida `SHA-256`, remonta atomicamente e libera o botão **JOGAR**.
3. **Para adicionar novos jogos ao Portal**:
   - Basta adicionar uma nova entrada em `Portal/catalog.json` com `status: "available"` e a `manifestUrl` do novo jogo — todos os Portais instalados exibem o novo jogo automaticamente sem precisar reinstalar o launcher!
4. **Instalador Windows (`PlanetDiscoverPortalSetup.exe`)**:
   - Gerado automaticamente por `.github/workflows/build-portal.yml` e publicado em `https://github.com/maykecorrea/PlanetExplorer/releases/tag/portal-latest`.
