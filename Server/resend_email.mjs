// =============================================================================
// Planet Discover — Serviço de E-mail Transacional via Resend API
// Envia e-mails de Recuperação de Senha com template HTML AAA Cosmic Gold/Obsidian.
// A chave RESEND_API_KEY é lida exclusivamente de process.env ou Server/.env (gitignored).
// =============================================================================
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const RESEND_ENDPOINT = 'https://api.resend.com/emails';
const DEFAULT_FROM = 'Planet Discover <onboarding@resend.dev>';

let _envLoaded = false;

export function ensureServerDotEnvLoaded() {
  if (_envLoaded) return;
  _envLoaded = true;
  const envPath = path.join(__dirname, '.env');
  if (!fs.existsSync(envPath)) return;
  try {
    const raw = fs.readFileSync(envPath, 'utf8');
    for (const line of raw.split(/\r?\n/)) {
      const trimmed = line.trim();
      if (!trimmed || trimmed.startsWith('#')) continue;
      const eq = trimmed.indexOf('=');
      if (eq <= 0) continue;
      const key = trimmed.slice(0, eq).trim();
      let val = trimmed.slice(eq + 1).trim();
      if ((val.startsWith('"') && val.endsWith('"')) || (val.startsWith("'") && val.endsWith("'"))) {
        val = val.slice(1, -1);
      }
      if (key && process.env[key] === undefined) {
        process.env[key] = val;
      }
    }
  } catch {
    // Silencioso se .env não puder ser lido
  }
}

function escapeHtml(raw) {
  return String(raw ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

export function formatVerificationCodeSpaced(code) {
  const clean = String(code ?? '').replace(/\s+/g, '');
  if (clean.length === 6) {
    return `${clean.slice(0, 3)}&nbsp;&nbsp;${clean.slice(3)}`;
  }
  return escapeHtml(clean);
}

/**
 * Corpo HTML AAA do e-mail de Recuperação de Senha (compatível com Gmail, Outlook, Apple Mail e Mobile).
 */
export function buildPasswordRecoveryEmailHtml({ username, code, expiresMinutes = 15 }) {
  const safeUser = escapeHtml(username || 'Viajante');
  const spacedCode = formatVerificationCodeSpaced(code);
  const ttl = Number(expiresMinutes) || 15;

  return `<!DOCTYPE html>
<html lang="pt-BR">
<head>
  <meta charset="UTF-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1.0" />
  <meta name="color-scheme" content="dark" />
  <title>Recuperação de Senha — Planet Discover</title>
</head>
<body style="margin:0;padding:0;background-color:#040813;font-family:'Segoe UI',Roboto,Helvetica,Arial,sans-serif;color:#E6EEF9;-webkit-font-smoothing:antialiased;">
  <table role="presentation" width="100%" cellspacing="0" cellpadding="0" border="0" style="background-color:#040813;background-image:radial-gradient(circle at 50% 0%,#122142 0%,#040813 70%);padding:36px 16px;">
    <tr>
      <td align="center">
        <!-- Moldura Externa Dourada/Ciano -->
        <table role="presentation" width="100%" cellspacing="0" cellpadding="0" border="0" style="max-width:580px;background-color:#091124;border:1px solid #3C567C;border-top:3px solid #3AD8FF;border-bottom:2px solid #E2B84F;border-radius:14px;overflow:hidden;box-shadow:0 20px 60px rgba(0,0,0,0.65);">
          <!-- Cabeçalho Celestial -->
          <tr>
            <td align="center" style="padding:34px 32px 22px 32px;background:linear-gradient(180deg,#0E1B36 0%,#091124 100%);border-bottom:1px solid rgba(226,184,79,0.28);">
              <div style="font-size:11px;letter-spacing:3.2px;font-weight:700;color:#4BE0FF;text-transform:uppercase;margin-bottom:8px;">
                &#10022; CR&Ocirc;NICAS DO &Eacute;TER PARTIDO &#10022;
              </div>
              <div style="font-size:28px;letter-spacing:3.5px;font-weight:800;color:#F6D77B;text-transform:uppercase;line-height:1.15;">
                PLANET DISCOVER
              </div>
              <div style="font-size:12px;letter-spacing:1.4px;color:#8FA9CC;margin-top:6px;">
                PROTOCOLO DE SEGURAN&Ccedil;A &bull; PORTADOR DE ANU
              </div>
            </td>
          </tr>

          <!-- Conteúdo Principal -->
          <tr>
            <td style="padding:32px 36px 28px 36px;">
              <p style="margin:0 0 14px 0;font-size:18px;font-weight:700;color:#FFFFFF;">
                Ol&aacute;, <span style="color:#F6D77B;">${safeUser}</span>!
              </p>
              <p style="margin:0 0 22px 0;font-size:14.5px;line-height:1.65;color:#C4D5EC;">
                Recebemos uma solicita&ccedil;&atilde;o para redefinir a senha da sua conta em <strong style="color:#FFFFFF;">Planet Discover</strong>.
                Use o c&oacute;digo de verifica&ccedil;&atilde;o abaixo na tela de recupera&ccedil;&atilde;o do jogo para cadastrar uma nova senha:
              </p>

              <!-- Cofre do Código de 6 Dígitos -->
              <table role="presentation" width="100%" cellspacing="0" cellpadding="0" border="0" style="margin:8px 0 24px 0;">
                <tr>
                  <td align="center" style="background-color:#050B18;border:1.5px solid #E2B84F;border-radius:12px;padding:24px 18px;box-shadow:inset 0 0 28px rgba(58,216,255,0.12);">
                    <div style="font-size:11px;letter-spacing:2.4px;font-weight:700;color:#5CE1FF;text-transform:uppercase;margin-bottom:10px;">
                      C&Oacute;DIGO DE RECUPERA&Ccedil;&Atilde;O
                    </div>
                    <div style="font-family:'Consolas','Courier New',monospace;font-size:38px;font-weight:800;letter-spacing:6px;color:#F8DD87;line-height:1.1;">
                      ${spacedCode}
                    </div>
                    <div style="display:inline-block;margin-top:14px;padding:5px 14px;border-radius:999px;background-color:rgba(58,216,255,0.12);border:1px solid rgba(58,216,255,0.38);font-size:11.5px;font-weight:600;color:#9CEBFF;">
                      V&aacute;lido por ${ttl} minutos &bull; Uso &uacute;nico
                    </div>
                  </td>
                </tr>
              </table>

              <!-- Aviso de Segurança -->
              <table role="presentation" width="100%" cellspacing="0" cellpadding="0" border="0" style="background-color:rgba(20,34,64,0.65);border-left:3px solid #E2B84F;border-radius:6px;">
                <tr>
                  <td style="padding:14px 16px;font-size:12.5px;line-height:1.6;color:#A8BDD9;">
                    <strong style="color:#F6D77B;">N&atilde;o foi voc&ecirc;?</strong><br />
                    Se voc&ecirc; n&atilde;o solicitou esta recupera&ccedil;&atilde;o de senha, basta ignorar este e-mail.
                    Nenhuma altera&ccedil;&atilde;o foi feita na sua conta e nunca compartilhe este c&oacute;digo com terceiros.
                  </td>
                </tr>
              </table>
            </td>
          </tr>

          <!-- Rodapé -->
          <tr>
            <td align="center" style="padding:20px 32px 26px 32px;background-color:#060B17;border-top:1px solid rgba(92,132,186,0.22);">
              <div style="font-size:11.5px;color:#6D86A8;line-height:1.6;">
                Este &eacute; um e-mail autom&aacute;tico do sistema de contas de <strong style="color:#9CB3D4;">Planet Discover</strong>.<br />
                Que a luz dos Cristais do Destino guie sua jornada pela gal&aacute;xia.
              </div>
            </td>
          </tr>
        </table>
      </td>
    </tr>
  </table>
</body>
</html>`;
}

export function buildPasswordRecoveryEmailText({ username, code, expiresMinutes = 15 }) {
  const safeUser = username || 'Viajante';
  const ttl = Number(expiresMinutes) || 15;
  return [
    'PLANET DISCOVER — Crônicas do Éter Partido',
    '==========================================',
    '',
    `Olá, ${safeUser}!`,
    '',
    'Recebemos uma solicitação para redefinir a senha da sua conta.',
    `Seu código de recuperação é: ${code}`,
    '',
    `Este código é válido por ${ttl} minutos e pode ser usado apenas uma vez.`,
    'Se você não solicitou esta alteração, ignore este e-mail.',
  ].join('\n');
}

/**
 * Envia o e-mail de recuperação de senha via Resend API (https://api.resend.com/emails).
 */
export async function sendPasswordRecoveryEmail({ to, username, code, expiresMinutes = 15, fetchImpl = globalThis.fetch }) {
  ensureServerDotEnvLoaded();
  const apiKey = String(process.env.RESEND_API_KEY || '').trim();
  const from = String(process.env.RESEND_FROM_EMAIL || DEFAULT_FROM).trim();

  if (!apiKey) {
    return { ok: false, error: 'RESEND_API_KEY não configurada no servidor.' };
  }
  if (!to || !String(to).includes('@')) {
    return { ok: false, error: 'Destinatário de e-mail inválido.' };
  }
  if (typeof fetchImpl !== 'function') {
    return { ok: false, error: 'Fetch HTTP indisponível neste runtime Node.' };
  }

  const subject = `🔑 Código de Recuperação (${code}) — Planet Discover`;
  const html = buildPasswordRecoveryEmailHtml({ username, code, expiresMinutes });
  const text = buildPasswordRecoveryEmailText({ username, code, expiresMinutes });

  try {
    const resp = await fetchImpl(RESEND_ENDPOINT, {
      method: 'POST',
      headers: {
        Authorization: `Bearer ${apiKey}`,
        'Content-Type': 'application/json',
      },
      body: JSON.stringify({
        from,
        to: [to],
        subject,
        html,
        text,
      }),
    });

    const raw = await resp.text();
    let parsed = null;
    try { parsed = raw ? JSON.parse(raw) : null; } catch { parsed = null; }

    if (!resp.ok) {
      const msg = parsed?.message || parsed?.error || `Falha no Resend (HTTP ${resp.status}).`;
      return { ok: false, status: resp.status, error: msg };
    }
    return { ok: true, id: parsed?.id || null };
  } catch (err) {
    return { ok: false, error: err?.message || 'Erro de rede ao contatar o Resend.' };
  }
}
