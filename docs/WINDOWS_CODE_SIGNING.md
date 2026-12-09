# Assinatura Digital Windows (Eliminar Aviso do SmartScreen)

O aviso **"O Windows protegeu o computador / Fornecedor desconhecido"** (Microsoft Defender SmartScreen) acontece porque o instalador `PlanetDiscoverPortalSetup.exe` ainda não está assinado com um certificado Authenticode confiável.

O workflow [`.github/workflows/build-portal.yml`](../.github/workflows/build-portal.yml) **já está 100% configurado** para assinar automaticamente tanto `PlanetDiscoverPortal.exe` quanto `PlanetDiscoverPortalSetup.exe`, validar a assinatura (`Get-AuthenticodeSignature`) e publicar `SHA256SUMS.txt` a cada build na branch `main`.

---

## Opção 1 (Recomendada): Microsoft Artifact Signing (Azure)

É o serviço oficial da Microsoft em nuvem (~US$ 9,99/mês no plano Basic, sem token USB físico) e remove o SmartScreen praticamente na hora por usar raiz confiável da própria Microsoft.

### Passo a passo único (no Portal Azure + GitHub)

1. **Criar conta no Azure** (`https://portal.azure.com`) com assinatura ativa (Pay-As-You-Go).
2. **Criar recurso `Artifact Signing Account`** (região recomendada: **East US** → endpoint `https://eus.codesigning.azure.net/`).
   - Anote o **nome da conta** → será o secret `AZURE_SIGNING_ACCOUNT_NAME`.
   - Anote o **Account URI / Endpoint** → será o secret `AZURE_SIGNING_ENDPOINT`.
3. **Validação de Identidade (`Identity validation`):**
   - No menu esquerdo da conta de Artifact Signing, clique em **Identity validation → New identity validation**.
   - Escolha **Individual** (desenvolvedor solo, com documento oficial / CNH / passaporte) ou **Organization** (CNPJ/empresa).
   - Aguarde a aprovação (costuma levar de minutos a 1–2 dias úteis).
4. **Criar Perfil de Certificado (`Certificate profiles`):**
   - Clique em **Certificate profiles → Create → Public Trust** (vinculado à identidade aprovada).
   - Anote o nome do perfil (ex.: `planet-discover-public`) → será o secret `AZURE_SIGNING_CERT_PROFILE`.
5. **Criar App Registration (Service Principal) para o GitHub Actions:**
   - No Azure, vá em **Microsoft Entra ID → App registrations → New registration** (ex.: `planet-discover-github-signer`).
   - Na tela **Overview**, copie:
     - **Directory (tenant) ID** → `AZURE_TENANT_ID`
     - **Application (client) ID** → `AZURE_CLIENT_ID`
   - Vá em **Certificates & secrets → New client secret** e copie o **Value** → `AZURE_CLIENT_SECRET`.
6. **Dar permissão de assinatura ao App Registration:**
   - Volte à sua conta **Artifact Signing Account → Access control (IAM) → Add role assignment**.
   - Escolha a role **`Artifact Signing Certificate Profile Signer`**.
   - Em **Members**, selecione o App Registration `planet-discover-github-signer` e confirme.
7. **Cadastrar os 6 Secrets no GitHub:**
   - Abra seu repositório no GitHub: **Settings → Secrets and variables → Actions → New repository secret**.
   - Cadastre exatamente estes 6 nomes:

| Secret no GitHub | O que colocar |
|---|---|
| `AZURE_TENANT_ID` | Directory (tenant) ID do Entra ID |
| `AZURE_CLIENT_ID` | Application (client) ID do App Registration |
| `AZURE_CLIENT_SECRET` | Valor do Client Secret gerado |
| `AZURE_SIGNING_ENDPOINT` | Ex.: `https://eus.codesigning.azure.net/` |
| `AZURE_SIGNING_ACCOUNT_NAME` | Nome da sua Artifact Signing Account |
| `AZURE_SIGNING_CERT_PROFILE` | Nome do Certificate Profile Public Trust |

8. **Disparar um build do Portal:**
   - No GitHub, vá em **Actions → Build Portal Installer (Windows) → Run workflow** (ou faça um push em `Portal/**`).
   - A etapa **Verify Authenticode Signature** confirmará `Status=Valid` com seu nome de fornecedor oficial. A partir daí, **todos os próximos builds já saem assinados automaticamente!**

---

## Opção 2 (Alternativa): Certificado Code Signing `.pfx` (Certum, Sectigo, DigiCert)

Se preferir usar um certificado `.pfx` tradicional:

1. Converta o `.pfx` para Base64 no PowerShell:
   ```powershell
   [Convert]::ToBase64String([IO.File]::ReadAllBytes("seu_certificado.pfx")) | Set-Clipboard
   ```
2. Em **GitHub → Settings → Secrets and variables → Actions**, cadastre:
   - `WINDOWS_CERT_PFX_BASE64`: conteúdo Base64 colado
   - `WINDOWS_CERT_PASSWORD`: senha do `.pfx`
3. Rode **Actions → Build Portal Installer (Windows) → Run workflow**.

---

## Dica gratuita complementar (envio à Microsoft)

Enquanto a assinatura ainda não estiver ativa, você pode submeter cada release novo do `PlanetDiscoverPortalSetup.exe` gratuitamente em:
- `https://www.microsoft.com/en-us/wdsi/filesubmission` → **Software developer** → **Incorrectly detected / SmartScreen**
