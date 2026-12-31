using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace PlanetDiscover.Backend
{
    public sealed class PasswordRecoveryResult
    {
        public bool Ok;
        public string Message;
        public bool UsedDirectResendFallback;
    }

    [Serializable]
    internal sealed class LocalResendConfigDto
    {
        public string apiKey;
        public string fromEmail;
    }

    [Serializable]
    internal sealed class ResendEmailPayloadDto
    {
        public string from;
        public string[] to;
        public string subject;
        public string html;
        public string text;
    }

    /// <summary>
    /// Serviço unificado de Recuperação de Senha do Planet Discover via Resend:
    /// 1) Caminho principal (produção): chama /api/account/forgot-password e /api/account/reset-password na VPS
    ///    (onde o Server/resend_email.mjs dispara o e-mail HTML AAA com a chave segura no servidor).
    /// 2) Fallback local (testes antes do deploy da VPS): se a VPS estiver offline ou ainda sem a rota (404),
    ///    usa RESEND_API_KEY (env) ou PlanetDiscoverDB/resend_config.local.json (gitignored) para disparar
    ///    exatamente o mesmo e-mail HTML AAA via https://api.resend.com/emails e redefinir a senha localmente.
    /// </summary>
    public static class PasswordRecoveryService
    {
        public const string ResendEndpoint = "https://api.resend.com/emails";
        public const string DefaultFromEmail = "Planet Discover <onboarding@resend.dev>";
        public const int CodeExpirationMinutes = 15;
        public const int MaxVerifyAttempts = 5;

        private sealed class PendingLocalReset
        {
            public string Identifier;
            public string TargetEmail;
            public string Code;
            public DateTime ExpiresUtc;
            public int Attempts;
        }

        private static readonly Dictionary<string, PendingLocalReset> PendingLocalResets =
            new Dictionary<string, PendingLocalReset>(StringComparer.OrdinalIgnoreCase);

        public static string BuildRecoveryEmailHtml(string username, string code, int expiresMinutes = CodeExpirationMinutes)
        {
            string safeUser = EscapeHtml(string.IsNullOrWhiteSpace(username) ? "Viajante" : username.Trim());
            string cleanCode = (code ?? string.Empty).Trim();
            string spacedCode = cleanCode.Length == 6
                ? cleanCode.Substring(0, 3) + "&nbsp;&nbsp;" + cleanCode.Substring(3, 3)
                : EscapeHtml(cleanCode);

            return "<!DOCTYPE html>"
                + "<html lang=\"pt-BR\"><head><meta charset=\"UTF-8\" /><meta name=\"viewport\" content=\"width=device-width,initial-scale=1.0\" />"
                + "<meta name=\"color-scheme\" content=\"dark\" /><title>Recuperação de Senha — Planet Discover</title></head>"
                + "<body style=\"margin:0;padding:0;background-color:#040813;font-family:'Segoe UI',Roboto,Helvetica,Arial,sans-serif;color:#E6EEF9;\">"
                + "<table role=\"presentation\" width=\"100%\" cellspacing=\"0\" cellpadding=\"0\" border=\"0\" style=\"background-color:#040813;background-image:radial-gradient(circle at 50% 0%,#122142 0%,#040813 70%);padding:36px 16px;\">"
                + "<tr><td align=\"center\">"
                + "<table role=\"presentation\" width=\"100%\" cellspacing=\"0\" cellpadding=\"0\" border=\"0\" style=\"max-width:580px;background-color:#091124;border:1px solid #3C567C;border-top:3px solid #3AD8FF;border-bottom:2px solid #E2B84F;border-radius:14px;overflow:hidden;box-shadow:0 20px 60px rgba(0,0,0,0.65);\">"
                + "<tr><td align=\"center\" style=\"padding:34px 32px 22px 32px;background:linear-gradient(180deg,#0E1B36 0%,#091124 100%);border-bottom:1px solid rgba(226,184,79,0.28);\">"
                + "<div style=\"font-size:11px;letter-spacing:3.2px;font-weight:700;color:#4BE0FF;text-transform:uppercase;margin-bottom:8px;\">&#10022; CR&Ocirc;NICAS DO &Eacute;TER PARTIDO &#10022;</div>"
                + "<div style=\"font-size:28px;letter-spacing:3.5px;font-weight:800;color:#F6D77B;text-transform:uppercase;line-height:1.15;\">PLANET DISCOVER</div>"
                + "<div style=\"font-size:12px;letter-spacing:1.4px;color:#8FA9CC;margin-top:6px;\">PROTOCOLO DE SEGURAN&Ccedil;A &bull; PORTADOR DE ANU</div>"
                + "</td></tr>"
                + "<tr><td style=\"padding:32px 36px 28px 36px;\">"
                + "<p style=\"margin:0 0 14px 0;font-size:18px;font-weight:700;color:#FFFFFF;\">Ol&aacute;, <span style=\"color:#F6D77B;\">" + safeUser + "</span>!</p>"
                + "<p style=\"margin:0 0 22px 0;font-size:14.5px;line-height:1.65;color:#C4D5EC;\">Recebemos uma solicita&ccedil;&atilde;o para redefinir a senha da sua conta em <strong style=\"color:#FFFFFF;\">Planet Discover</strong>. Use o c&oacute;digo de verifica&ccedil;&atilde;o abaixo na tela de recupera&ccedil;&atilde;o do jogo para cadastrar uma nova senha:</p>"
                + "<table role=\"presentation\" width=\"100%\" cellspacing=\"0\" cellpadding=\"0\" border=\"0\" style=\"margin:8px 0 24px 0;\"><tr>"
                + "<td align=\"center\" style=\"background-color:#050B18;border:1.5px solid #E2B84F;border-radius:12px;padding:24px 18px;box-shadow:inset 0 0 28px rgba(58,216,255,0.12);\">"
                + "<div style=\"font-size:11px;letter-spacing:2.4px;font-weight:700;color:#5CE1FF;text-transform:uppercase;margin-bottom:10px;\">C&Oacute;DIGO DE RECUPERA&Ccedil;&Atilde;O</div>"
                + "<div style=\"font-family:'Consolas','Courier New',monospace;font-size:38px;font-weight:800;letter-spacing:6px;color:#F8DD87;line-height:1.1;\">" + spacedCode + "</div>"
                + "<div style=\"display:inline-block;margin-top:14px;padding:5px 14px;border-radius:999px;background-color:rgba(58,216,255,0.12);border:1px solid rgba(58,216,255,0.38);font-size:11.5px;font-weight:600;color:#9CEBFF;\">V&aacute;lido por " + expiresMinutes + " minutos &bull; Uso &uacute;nico</div>"
                + "</td></tr></table>"
                + "<table role=\"presentation\" width=\"100%\" cellspacing=\"0\" cellpadding=\"0\" border=\"0\" style=\"background-color:rgba(20,34,64,0.65);border-left:3px solid #E2B84F;border-radius:6px;\"><tr>"
                + "<td style=\"padding:14px 16px;font-size:12.5px;line-height:1.6;color:#A8BDD9;\"><strong style=\"color:#F6D77B;\">N&atilde;o foi voc&ecirc;?</strong><br />Se voc&ecirc; n&atilde;o solicitou esta recupera&ccedil;&atilde;o de senha, basta ignorar este e-mail. Nenhuma altera&ccedil;&atilde;o foi feita na sua conta.</td>"
                + "</tr></table></td></tr>"
                + "<tr><td align=\"center\" style=\"padding:20px 32px 26px 32px;background-color:#060B17;border-top:1px solid rgba(92,132,186,0.22);\">"
                + "<div style=\"font-size:11.5px;color:#6D86A8;line-height:1.6;\">Este &eacute; um e-mail autom&aacute;tico do sistema de contas de <strong style=\"color:#9CB3D4;\">Planet Discover</strong>.<br />Que a luz dos Cristais do Destino guie sua jornada pela gal&aacute;xia.</div>"
                + "</td></tr></table></td></tr></table></body></html>";
        }

        public static string BuildRecoveryEmailText(string username, string code, int expiresMinutes = CodeExpirationMinutes)
        {
            string safeUser = string.IsNullOrWhiteSpace(username) ? "Viajante" : username.Trim();
            return $"PLANET DISCOVER — Crônicas do Éter Partido\n\nOlá, {safeUser}!\n\nSeu código de recuperação de senha é: {code}\nVálido por {expiresMinutes} minutos (uso único).\n\nSe você não solicitou esta alteração, ignore este e-mail.";
        }

        public static void RequestRecoveryCodeAsync(
            string emailOrLogin,
            Action<PasswordRecoveryResult> onDone,
            LocalAccountDatabaseService localDb = null)
        {
            string clean = (emailOrLogin ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(clean))
            {
                onDone?.Invoke(new PasswordRecoveryResult { Ok = false, Message = "Informe o e-mail ou login da sua conta." });
                return;
            }

            var api = new VpsAccountApiClient(BackendEndpointConfig.ResolveApiBaseUrl(), new UnityWebRequestVpsTransport());
            api.ForgotPasswordAsync(clean, res =>
            {
                if (res != null && res.Ok && res.Body != null && res.Body.ok)
                {
                    onDone?.Invoke(new PasswordRecoveryResult
                    {
                        Ok = true,
                        Message = !string.IsNullOrEmpty(res.Body.message)
                            ? res.Body.message
                            : "Código enviado! Verifique seu e-mail (e a caixa de spam)."
                    });
                    return;
                }

                // Se a VPS rejeitou com erro explícito (400/429/502) e a rota existe, retorna o erro real ao usuário
                if (res != null && res.Status >= 400 && res.Status != 404 && res.Status < 500)
                {
                    onDone?.Invoke(new PasswordRecoveryResult
                    {
                        Ok = false,
                        Message = !string.IsNullOrEmpty(res.Body?.error)
                            ? res.Body.error
                            : "Não foi possível enviar o código de recuperação."
                    });
                    return;
                }

                // VPS offline ou ainda sem a rota /api/account/forgot-password (404): tenta fallback direto via Resend local!
                TrySendDirectResendFallbackAsync(clean, localDb ?? new LocalAccountDatabaseService(), onDone);
            });
        }

        public static void ConfirmPasswordResetAsync(
            string emailOrLogin,
            string code,
            string newPassword,
            string confirmPassword,
            Action<PasswordRecoveryResult> onDone,
            LocalAccountDatabaseService localDb = null)
        {
            string cleanId = (emailOrLogin ?? string.Empty).Trim();
            string cleanCode = (code ?? string.Empty).Replace(" ", string.Empty).Trim();
            if (string.IsNullOrEmpty(cleanId))
            {
                onDone?.Invoke(new PasswordRecoveryResult { Ok = false, Message = "Informe o e-mail ou login da sua conta." });
                return;
            }
            if (cleanCode.Length != 6)
            {
                onDone?.Invoke(new PasswordRecoveryResult { Ok = false, Message = "Digite o código de 6 dígitos recebido por e-mail." });
                return;
            }
            if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 4)
            {
                onDone?.Invoke(new PasswordRecoveryResult { Ok = false, Message = "A nova senha precisa ter pelo menos 4 caracteres." });
                return;
            }
            if (!string.Equals(newPassword, confirmPassword, StringComparison.Ordinal))
            {
                onDone?.Invoke(new PasswordRecoveryResult { Ok = false, Message = LocalAccountDatabaseService.PasswordMismatchMessage });
                return;
            }

            var db = localDb ?? new LocalAccountDatabaseService();
            string key = NormalizeKey(cleanId);
            if (PendingLocalResets.TryGetValue(key, out var pending))
            {
                CompleteLocalReset(key, pending, cleanId, cleanCode, newPassword, db, onDone);
                return;
            }

            var api = new VpsAccountApiClient(BackendEndpointConfig.ResolveApiBaseUrl(), new UnityWebRequestVpsTransport());
            api.ResetPasswordAsync(cleanId, cleanCode, newPassword, res =>
            {
                if (res != null && res.Ok && res.Body != null && res.Body.ok)
                {
                    // Sincroniza também o espelho local se existir
                    db.ForceResetLocalPassword(cleanId, newPassword, out _);
                    onDone?.Invoke(new PasswordRecoveryResult
                    {
                        Ok = true,
                        Message = !string.IsNullOrEmpty(res.Body.message)
                            ? res.Body.message
                            : "Senha redefinida com sucesso! Você já pode entrar com sua nova senha."
                    });
                    return;
                }

                onDone?.Invoke(new PasswordRecoveryResult
                {
                    Ok = false,
                    Message = !string.IsNullOrEmpty(res?.Body?.error)
                        ? res.Body.error
                        : "Código inválido ou expirado. Solicite um novo código."
                });
            });
        }

        private static void CompleteLocalReset(
            string key,
            PendingLocalReset pending,
            string cleanId,
            string cleanCode,
            string newPassword,
            LocalAccountDatabaseService db,
            Action<PasswordRecoveryResult> onDone)
        {
            if (DateTime.UtcNow > pending.ExpiresUtc || pending.Attempts >= MaxVerifyAttempts)
            {
                PendingLocalResets.Remove(key);
                onDone?.Invoke(new PasswordRecoveryResult { Ok = false, Message = "Código expirado. Solicite um novo código por e-mail." });
                return;
            }
            if (!string.Equals(pending.Code, cleanCode, StringComparison.Ordinal))
            {
                pending.Attempts++;
                onDone?.Invoke(new PasswordRecoveryResult { Ok = false, Message = "Código incorreto. Verifique o e-mail e tente novamente." });
                return;
            }

            PendingLocalResets.Remove(key);
            if (db.ForceResetLocalPassword(cleanId, newPassword, out string msg) ||
                db.ForceResetLocalPassword(pending.TargetEmail, newPassword, out msg))
            {
                onDone?.Invoke(new PasswordRecoveryResult { Ok = true, Message = msg, UsedDirectResendFallback = true });
                return;
            }

            onDone?.Invoke(new PasswordRecoveryResult
            {
                Ok = false,
                Message = "Código confirmado, mas não foi possível atualizar a senha da conta local (ela pode existir apenas na VPS ou o servidor pode estar indisponível). Tente novamente quando o servidor estiver online ou faça login com sua senha atual.",
                UsedDirectResendFallback = true
            });
        }

        private static void TrySendDirectResendFallbackAsync(
            string cleanId,
            LocalAccountDatabaseService db,
            Action<PasswordRecoveryResult> onDone)
        {
            var cfg = TryLoadLocalResendConfig(db);
            if (cfg == null || string.IsNullOrWhiteSpace(cfg.apiKey))
            {
                onDone?.Invoke(new PasswordRecoveryResult
                {
                    Ok = false,
                    Message = "Servidor de recuperação indisponível no momento. Verifique sua conexão ou configure o Resend no servidor."
                });
                return;
            }

            var localAcc = db.FindAccountByEmailOrUsername(cleanId);
            string targetEmail = cleanId.Contains("@") ? cleanId : localAcc?.Email;
            if (string.IsNullOrWhiteSpace(targetEmail) || !targetEmail.Contains("@"))
            {
                onDone?.Invoke(new PasswordRecoveryResult
                {
                    Ok = false,
                    Message = "Informe um e-mail válido cadastrado para receber o código de recuperação."
                });
                return;
            }

            string code = GenerateSixDigitCode();
            string username = localAcc != null && !string.IsNullOrEmpty(localAcc.Username)
                ? localAcc.Username
                : targetEmail.Split('@')[0];

            var payload = new ResendEmailPayloadDto
            {
                from = string.IsNullOrWhiteSpace(cfg.fromEmail) ? DefaultFromEmail : cfg.fromEmail.Trim(),
                to = new[] { targetEmail.Trim() },
                subject = $"Código de Recuperação ({code}) — Planet Discover",
                html = BuildRecoveryEmailHtml(username, code, CodeExpirationMinutes),
                text = BuildRecoveryEmailText(username, code, CodeExpirationMinutes)
            };

            string json = JsonUtility.ToJson(payload);
            var req = new UnityWebRequest(ResendEndpoint, "POST");
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Authorization", "Bearer " + cfg.apiKey.Trim());
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = 15;

            var op = req.SendWebRequest();
            op.completed += _ =>
            {
                long status = req.responseCode;
                string body = req.downloadHandler != null ? req.downloadHandler.text : string.Empty;
                req.Dispose();

                if (status >= 200 && status < 300)
                {
                    var entry = new PendingLocalReset
                    {
                        Identifier = cleanId,
                        TargetEmail = targetEmail.Trim(),
                        Code = code,
                        ExpiresUtc = DateTime.UtcNow.AddMinutes(CodeExpirationMinutes),
                        Attempts = 0
                    };
                    PendingLocalResets[NormalizeKey(cleanId)] = entry;
                    PendingLocalResets[NormalizeKey(targetEmail)] = entry;
                    onDone?.Invoke(new PasswordRecoveryResult
                    {
                        Ok = true,
                        Message = $"Código enviado para {targetEmail.Trim()} via Resend! Verifique sua caixa de entrada.",
                        UsedDirectResendFallback = true
                    });
                }
                else
                {
                    string hint = !string.IsNullOrEmpty(body) && body.Length < 180 ? $" ({body})" : string.Empty;
                    onDone?.Invoke(new PasswordRecoveryResult
                    {
                        Ok = false,
                        Message = $"Falha ao enviar e-mail pelo Resend (HTTP {status}).{hint}",
                        UsedDirectResendFallback = true
                    });
                }
            };
        }

        private static LocalResendConfigDto TryLoadLocalResendConfig(LocalAccountDatabaseService db)
        {
            string envKey = Environment.GetEnvironmentVariable("RESEND_API_KEY");
            string envFrom = Environment.GetEnvironmentVariable("RESEND_FROM_EMAIL");
            if (!string.IsNullOrWhiteSpace(envKey))
                return new LocalResendConfigDto { apiKey = envKey.Trim(), fromEmail = envFrom };

            string dbRoot = db != null ? db.DatabaseRootDirectory : Path.Combine(Application.persistentDataPath, LocalAccountDatabaseService.DbRootFolderName);
            string cfgPath = Path.Combine(dbRoot, "resend_config.local.json");
            if (File.Exists(cfgPath))
            {
                try
                {
                    var loaded = JsonUtility.FromJson<LocalResendConfigDto>(File.ReadAllText(cfgPath, Encoding.UTF8));
                    if (loaded != null && !string.IsNullOrWhiteSpace(loaded.apiKey))
                        return loaded;
                }
                catch { /* ignora json inválido */ }
            }
            return null;
        }

        public static string GenerateSixDigitCode()
        {
            var bytes = new byte[4];
            using (var rng = RandomNumberGenerator.Create())
                rng.GetBytes(bytes);
            uint val = BitConverter.ToUInt32(bytes, 0) % 900000u + 100000u;
            return val.ToString("000000");
        }

        private static string NormalizeKey(string raw) => (raw ?? string.Empty).Trim().ToLowerInvariant();

        private static string EscapeHtml(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            return raw.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;");
        }
    }
}
