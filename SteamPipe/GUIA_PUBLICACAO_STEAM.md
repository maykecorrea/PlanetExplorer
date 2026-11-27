# Guia Oficial de Publicação na Steam — Planet Discover (Windows x64 & Linux / Steam Deck)

## Por que publicar pela Steam resolve o bloqueio do Windows?
Quando o jogador baixa e instala **Planet Discover** pelo **Steam Client**:
- O Windows **NÃO** marca os arquivos com `Mark-of-the-Web (MOTW)` — logo **NÃO aparece a tela azul do Windows SmartScreen** ("O Windows protegeu o computador").
- Você **não precisa pagar certificado EV / Microsoft Trusted Signing** para evitar o bloqueio do Windows.
- A Steam fornece automaticamente: **atualizações delta rápidas** (baixa só o que mudou), **Steam Cloud** para os saves, **Steam Deck (Proton/Linux)** e distribuição global com CDN ultrarrápida.

---

## Passo a Passo para Subir na Steam (SteamPipe)

1. **Gerar o Build Nativo AAA no PC:**
   - Na Unity 6 (`6000.3.28f1`): menu **`Planet Discover → Build Desktop → Windows x64 (Steam & Instalador AAA)`**
   - Ou pelo PowerShell: `.\Installer\build_windows_installer.ps1`
   - O build limpo sai em: `Game\Builds\Windows64\Planet Discover.exe` (junto de `Planet Discover_Data\`, `UnityPlayer.dll`, `MonoBleedingEdge\` e `server_config.json`).

2. **Configurar no Painel Steamworks (`partner.steamgames.com`):**
   - **Installation → General Installation:**
     - Executável Windows: `Planet Discover.exe`
     - Sistema Operacional: `Windows`, Arquitetura: `64-bit only`
   - **Installation → Depots:**
     - Crie o Depot **Windows x64** (anote o ID, ex.: `1234561`).
     - *(Opcional)* Crie o Depot **Linux x64** se instalar o módulo *Linux Build Support* no Unity Hub. *(Obs.: mesmo enviando só Windows, o Steam Deck roda nativamente via Proton!)*
   - **Steam Cloud (`Auto-Cloud`):**
     - Root: `WinAppDataLocalLow`
     - Subdirectory: `PlanetDiscoverStudio/Planet Discover`
     - Pattern: `*.json`

3. **Atualizar os IDs nos arquivos `.vdf` desta pasta:**
   - Edite `SteamPipe\app_build_planet_discover.vdf` substituindo `"480"` pelo seu **AppID** real e `"481"` pelo seu **DepotID Windows**.
   - Edite `SteamPipe\depot_win64.vdf` substituindo `"481"` pelo seu **DepotID Windows**.

4. **Enviar o jogo com 1 comando:**
   ```powershell
   .\SteamPipe\upload_to_steam.ps1 -SteamUser SEU_USUARIO_STEAMWORKS -SteamCmdPath "C:\steamworks_sdk\tools\ContentBuilder\builder\steamcmd.exe"
   ```
   - Após o upload, entre no painel Steamworks → **SteamPipe → Builds** e clique em **"Set build live for branch: default"**.
