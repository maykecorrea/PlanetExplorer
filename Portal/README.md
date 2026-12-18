# Portal Planet Discover (Multi-Jogos + Atualização Diferencial SHA-256)

Instalador único e launcher multi-jogos estilo Level Up! / Riot Client / HoYoPlay para o universo **Planet Discover**.

## Como funciona o fluxo automático de atualização
1. **Você dá `git push` na `main`**:
   - `.github/workflows/build-windows.yml` compila o jogo Unity (`StandaloneWindows64`).
   - `Portal/scripts/publish_delta_manifest.mjs` corta cada arquivo do build em blocos de ~1 MB por **conteúdo** (CDC, `Portal/scripts/cdc.mjs`, igual ao `ContentDefinedChunker.cs` do Portal), compara o `SHA-256` de cada bloco com o `manifest.v2.json` da versão anterior (`game-win64-latest`), **reaproveita todos os blocos que não mudaram** e comprime só os novos num *pack* (`pack_<build>_<n>.bin`, ~1 GB) enviado ao GitHub Releases (`game-win64-v<N>`). O `manifest.v2.json` guarda (pack, offset) de cada bloco. **Nunca apague releases `game-win64-v*` antigas** (o manifesto aponta para packs delas).
2. **Todos os PCs com o Portal instalado**:
   - Ao abrir o **Portal Planet Discover**, o app lê `Portal/catalog.json` e o `manifest.json` de `game-win64-latest`.
   - Reaproveita qualquer bloco que já exista no disco (índice sha256 → arquivo/offset; varre arquivos locais com o mesmo chunker quando necessário), baixa só os blocos que faltam via HTTP Range (6 conexões), valida `SHA-256` de cada bloco e de cada arquivo, monta tudo em `.portal_tmp` e troca os arquivos de uma vez. Teste ponta-a-ponta: `Portal/tests/DeltaE2E`.
3. **Para adicionar novos jogos ao Portal**:
   - Basta adicionar uma nova entrada em `Portal/catalog.json` com `status: "available"` e a `manifestUrl` do novo jogo — todos os Portais instalados exibem o novo jogo automaticamente sem precisar reinstalar o launcher!
4. **Instalador Windows (`PlanetDiscoverPortalSetup.exe`)**:
   - Gerado automaticamente por `.github/workflows/build-portal.yml` e publicado no repositório público de distribuição `https://github.com/maykecorrea/PlanetDiscover-Releases/releases/tag/portal-latest` (mantendo o código-fonte 100% privado em `maykecorrea/PlanetExplorer`).
   - Os workflows `build-windows.yml` e `build-portal.yml` usam o secret `RELEASES_REPO_TOKEN` (Fine-Grained PAT com permissão `Contents: Read and write` restrita apenas a `maykecorrea/PlanetDiscover-Releases`).
