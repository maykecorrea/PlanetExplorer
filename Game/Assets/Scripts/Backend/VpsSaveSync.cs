using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace PlanetDiscover.Backend
{
    /// <summary>
    /// Sincroniza os slots de save locais (cache) com o banco da VPS.
    /// - Ao salvar: envia o slot (PUT com versão otimista).
    /// - Ao logar: reconcilia tudo (baixa o que mudou na nuvem, sobe o que mudou no PC).
    /// - Ao sair do jogo: envia o que ficou pendente (bloqueante, timeout curto).
    /// Conflito (mudou nos dois lados): vence o mais recente por updated_at; o perdedor local vira .bak.
    /// </summary>
    public sealed class VpsSaveSync
    {
        public const string StateFileName = "vps_sync_state.json";
        public const int MaxUploadChars = 8 * 1024 * 1024 - 4096;
        private static readonly Regex SyncableSlotRe =
            new Regex(@"^(save_slot_[1-9]|boss_autocheckpoint|checkpoint_slot_[0-9]{1,2}|cp_[a-z0-9_-]{4,48})$", RegexOptions.CultureInvariant);

        [Serializable]
        private sealed class SlotState
        {
            public string slot;
            public int version;
            public string serverUpdatedAt;
            public string syncedHash;
        }

        [Serializable]
        private sealed class StateFile
        {
            public string accountId;
            public List<SlotState> slots = new List<SlotState>();
        }

        private enum OpKind { Upload, Delete }

        private readonly VpsAccountApiClient _api;
        private readonly Func<string> _token;
        private readonly Action _onUnauthorized;
        private readonly Dictionary<string, OpKind> _pending = new Dictionary<string, OpKind>(StringComparer.Ordinal);
        private readonly HashSet<string> _inFlight = new HashSet<string>(StringComparer.Ordinal);
        private LocalJsonSaveRepository _repo;
        private int _generation;
        private string _repoDirFull;
        private StateFile _state = new StateFile();
        private int _reconcileOutstanding;
        private Action<bool> _reconcileDone;
        private bool _reconcileOk;

        public static event Action AnySyncCompleted;

        public VpsSaveSync(VpsAccountApiClient api, Func<string> tokenProvider, Action onUnauthorized = null)
        {
            _api = api ?? throw new ArgumentNullException(nameof(api));
            _token = tokenProvider ?? throw new ArgumentNullException(nameof(tokenProvider));
            _onUnauthorized = onUnauthorized;
        }

        public LocalJsonSaveRepository Repository => _repo;
        public bool IsReconciling => _reconcileOutstanding > 0;
        public int PendingCount => _pending.Count + _inFlight.Count;
        public string LastStatus { get; private set; } = "";

        public static bool IsSyncableSlot(string slotName) =>
            !string.IsNullOrEmpty(slotName) && SyncableSlotRe.IsMatch(slotName);

        public static bool IsAutoCheckpointSlot(string slotName) =>
            !string.IsNullOrEmpty(slotName) &&
            (slotName.StartsWith("cp_", StringComparison.Ordinal)
             || slotName.StartsWith("checkpoint_slot_", StringComparison.Ordinal)
             || string.Equals(slotName, LocalJsonSaveRepository.BossAutoCheckpointSlotName, StringComparison.Ordinal));

        private static string InferSlotKind(string slotName)
        {
            if (string.IsNullOrEmpty(slotName)) return "manual";
            if (slotName.StartsWith("cp_", StringComparison.Ordinal)) return "campaign_checkpoint";
            if (string.Equals(slotName, LocalJsonSaveRepository.BossAutoCheckpointSlotName, StringComparison.Ordinal)) return "boss_autocheckpoint";
            if (slotName.StartsWith("checkpoint_slot_", StringComparison.Ordinal)) return "disc_checkpoint";
            return "manual";
        }

        private static VpsSaveMetaDto BuildMeta(LocalJsonSaveRepository repo, string slot)
        {
            if (repo == null || string.IsNullOrEmpty(slot)) return null;
            string accId = LocalAccountDatabaseService.ActiveLoggedInAccount?.AccountId ?? "DEFAULT_ACC";
            if (!repo.TryReadSlotMetadata(slot, out var summary, accId) || summary == null)
                return null;

            return new VpsSaveMetaDto
            {
                campaignId = summary.CampaignId ?? string.Empty,
                accountId = summary.AccountId ?? string.Empty,
                heroName = summary.HeroName ?? string.Empty,
                heroLevel = summary.HeroLevel,
                locationLabel = summary.LocationLabel ?? string.Empty,
                sceneName = summary.ActiveSceneName ?? string.Empty,
                slotKind = InferSlotKind(slot),
                savedAtIso = summary.SavedAtIso ?? string.Empty
            };
        }

        private static bool IsCampaignMismatchConflict(VpsResult<VpsSaveResponseDto> r) =>
            r != null && r.Status == 409 && r.Body != null &&
            string.Equals(r.Body.code, "campaign_mismatch", StringComparison.OrdinalIgnoreCase);

        public static string HashRaw(string raw)
        {
            if (raw == null) return null;
            using (var sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
                var sb = new StringBuilder(h.Length * 2);
                for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }

        // ------------------------------------------------------------------
        // Ligação com o repositório do jogador
        // ------------------------------------------------------------------
        public void Attach(LocalJsonSaveRepository repo, bool reconcileNow = true, Action<bool> onReconciled = null)
        {
            if (repo == null) throw new ArgumentNullException(nameof(repo));
            Detach();
            _generation++;
            _repo = repo;
            _repoDirFull = NormalizeDir(repo.BaseDirectory);
            LocalJsonSaveRepository.AnySlotWritten += HandleSlotWritten;
            LocalJsonSaveRepository.AnySlotDeleted += HandleSlotDeleted;
            LoadState();
            if (reconcileNow) Reconcile(onReconciled);
        }

        public void Detach()
        {
            LocalJsonSaveRepository.AnySlotWritten -= HandleSlotWritten;
            LocalJsonSaveRepository.AnySlotDeleted -= HandleSlotDeleted;
            _repo = null;
            _repoDirFull = null;
            _generation++;
            _pending.Clear();
        }

        private string StatePath => Path.Combine(_repo.BaseDirectory, StateFileName);

        private void LoadState()
        {
            _state = new StateFile();
            string activeAccId = LocalAccountDatabaseService.ActiveLoggedInAccount?.AccountId ?? string.Empty;
            try
            {
                if (File.Exists(StatePath))
                {
                    var loaded = JsonUtility.FromJson<StateFile>(File.ReadAllText(StatePath));
                    if (loaded != null && loaded.slots != null)
                    {
                        bool accountSwitched = !string.IsNullOrEmpty(loaded.accountId)
                            && !string.IsNullOrEmpty(activeAccId)
                            && !string.Equals(loaded.accountId, activeAccId, StringComparison.Ordinal);
                        _state = accountSwitched ? new StateFile() : loaded;
                    }
                }
            }
            catch { _state = new StateFile(); }
            if (!string.IsNullOrEmpty(activeAccId))
                _state.accountId = activeAccId;
        }

        private void SaveState()
        {
            if (_repo == null) return;
            try
            {
                Directory.CreateDirectory(_repo.BaseDirectory);
                File.WriteAllText(StatePath, JsonUtility.ToJson(_state, true));
            }
            catch (Exception ex) { Debug.LogWarning("[SaveSync] estado: " + ex.GetType().Name); }
        }

        private SlotState GetState(string slot)
        {
            for (int i = 0; i < _state.slots.Count; i++)
                if (_state.slots[i].slot == slot) return _state.slots[i];
            return null;
        }

        private void SetState(string slot, int version, string updatedAt, string hash)
        {
            var st = GetState(slot);
            if (st == null) { st = new SlotState { slot = slot }; _state.slots.Add(st); }
            st.version = version;
            st.serverUpdatedAt = updatedAt;
            st.syncedHash = hash;
            SaveState();
        }

        private void DropState(string slot)
        {
            _state.slots.RemoveAll(s => s.slot == slot);
            SaveState();
        }

        public int GetSyncedVersion(string slot) => GetState(slot)?.version ?? 0;

        // ------------------------------------------------------------------
        // Ao salvar / apagar
        // ------------------------------------------------------------------
        private static string NormalizeDir(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return string.Empty;
            try { dir = Path.GetFullPath(dir); } catch { /* caminho inválido */ }
            return dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }

        private bool IsMyDirectory(string dir) =>
            _repo != null && string.Equals(NormalizeDir(dir), _repoDirFull, StringComparison.OrdinalIgnoreCase);

        private void HandleSlotWritten(string dir, string slot, string raw)
        {
            if (!IsMyDirectory(dir) || !IsSyncableSlot(slot)) return;
            _pending[slot] = OpKind.Upload;
            Pump(slot);
        }

        private void HandleSlotDeleted(string dir, string slot)
        {
            if (!IsMyDirectory(dir) || !IsSyncableSlot(slot)) return;
            _pending[slot] = OpKind.Delete;
            Pump(slot);
        }

        private void Pump(string slot)
        {
            if (_repo == null || _inFlight.Contains(slot)) return;
            if (!_pending.TryGetValue(slot, out var kind)) return;
            string token = _token();
            if (string.IsNullOrEmpty(token)) { LastStatus = "offline: sem sessão da VPS"; return; }
            _pending.Remove(slot);
            _inFlight.Add(slot);
            if (kind == OpKind.Upload) Upload(slot, token, retryOnConflict: true, done: () => Finish(slot));
            else DeleteRemote(slot, token, () => Finish(slot));
        }

        private void Finish(string slot)
        {
            _inFlight.Remove(slot);
            if (_pending.ContainsKey(slot)) Pump(slot);
        }

        private void Upload(string slot, string token, bool retryOnConflict, Action done, int? forcedBase = null)
        {
            var repo = _repo;
            string raw = repo?.ReadRawSlot(slot);
            if (raw == null) { done?.Invoke(); return; }
            if (raw.Length > MaxUploadChars) { LastStatus = $"save {slot} grande demais para a nuvem"; done?.Invoke(); return; }
            int baseVersion = forcedBase ?? GetSyncedVersion(slot);
            string hash = HashRaw(raw);
            var meta = BuildMeta(repo, slot);
            bool isAutoCp = IsAutoCheckpointSlot(slot);
            _api.PutSaveAsync(token, slot, raw, baseVersion, r =>
            {
                if (repo != _repo) { done?.Invoke(); return; }
                if (r.Ok && r.Body.ok)
                {
                    SetState(slot, r.Body.version, r.Body.updatedAt, hash);
                    LastStatus = $"{slot} salvo na nuvem (v{r.Body.version})";
                    var dashboardProfile = GameProfileSummaryBuilder.TryBuildFromRaw(raw, slot, meta);
                    if (dashboardProfile != null)
                        _api.PostGameProfileAsync(token, dashboardProfile);
                }
                else if (IsCampaignMismatchConflict(r))
                {
                    // Guardrail da VPS: o slot na nuvem pertence a outra campanha — NUNCA forçar sobrescrita automática!
                    LastStatus = $"conflito de campanha em {slot} — protegido contra sobrescrita";
                }
                else if (r.Status == 409 && retryOnConflict && r.Body != null)
                {
                    // O jogador acabou de salvar neste PC: o local é o mais recente → sobrescreve.
                    Upload(slot, token, retryOnConflict: false, done: done, forcedBase: r.Body.serverVersion);
                    return;
                }
                else if (r.Status == 401)
                {
                    LastStatus = "sessão da VPS expirou";
                    _onUnauthorized?.Invoke();
                }
                else
                {
                    // Sem rede/erro: o hash local ≠ último sync, então o próximo save,
                    // o próximo login (Reconcile) ou a saída do jogo (FlushBlocking) reenviam.
                    LastStatus = $"falha ao enviar {slot} (HTTP {r.Status})";
                }
                done?.Invoke();
            }, meta, isAutoCp);
        }

        private void DeleteRemote(string slot, string token, Action done)
        {
            var st = GetState(slot);
            if (st == null) { done?.Invoke(); return; }
            var repo = _repo;
            _api.DeleteSaveAsync(token, slot, st.version, r =>
            {
                if (repo != _repo) { done?.Invoke(); return; }
                if (r.Ok || r.Status == 404 || r.Status == 409) DropState(slot);
                else if (r.Status == 401) _onUnauthorized?.Invoke();
                // Sem rede: o estado continua; no próximo login o Reconcile vê o slot
                // ausente no PC e sem mudança na nuvem, e apaga lá.
                done?.Invoke();
            });
        }

        // ------------------------------------------------------------------
        // Ao logar: reconciliação completa
        // ------------------------------------------------------------------
        public void Reconcile(Action<bool> onDone = null)
        {
            if (_repo == null) { onDone?.Invoke(false); return; }
            string token = _token();
            if (string.IsNullOrEmpty(token)) { LastStatus = "offline: sem sessão da VPS"; onDone?.Invoke(false); return; }
            var repo = _repo;
            _reconcileOutstanding++;
            _reconcileOk = true;
            _reconcileDone = onDone;
            _api.ListSavesAsync(token, r =>
            {
                if (repo != _repo) { CompleteOne(false); return; }
                if (!r.Ok || r.Body == null || !r.Body.ok)
                {
                    if (r.Status == 401) _onUnauthorized?.Invoke();
                    LastStatus = $"nuvem indisponível (HTTP {r.Status}) — usando saves locais";
                    CompleteOne(false);
                    return;
                }
                PlanReconcile(token, r.Body.saves ?? new List<VpsSaveSummaryDto>());
                CompleteOne(true);
            });
        }

        private void CompleteOne(bool ok)
        {
            if (!ok) _reconcileOk = false;
            _reconcileOutstanding--;
            if (_reconcileOutstanding > 0) return;
            _reconcileOutstanding = 0;
            SaveState();
            var cb = _reconcileDone;
            _reconcileDone = null;
            if (_reconcileOk) LastStatus = "saves sincronizados com a VPS";
            cb?.Invoke(_reconcileOk);
            try { AnySyncCompleted?.Invoke(); } catch { /* UI */ }
        }

        private List<string> LocalSlotNames()
        {
            var list = new List<string>();
            try
            {
                if (!Directory.Exists(_repo.BaseDirectory)) return list;
                foreach (var f in Directory.GetFiles(_repo.BaseDirectory, "*.json"))
                {
                    string name = Path.GetFileNameWithoutExtension(f);
                    if (IsSyncableSlot(name)) list.Add(name);
                }
            }
            catch { /* pasta inacessível */ }
            return list;
        }

        private static bool TryParseUtc(string iso, out DateTime utc) =>
            DateTime.TryParse(iso, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out utc);

        private void PlanReconcile(string token, List<VpsSaveSummaryDto> server)
        {
            var serverMap = new Dictionary<string, VpsSaveSummaryDto>(StringComparer.Ordinal);
            foreach (var s in server)
                if (s != null && IsSyncableSlot(s.slot)) serverMap[s.slot] = s;

            var all = new HashSet<string>(serverMap.Keys, StringComparer.Ordinal);
            foreach (var l in LocalSlotNames()) all.Add(l);
            foreach (var st in _state.slots.ToArray()) if (IsSyncableSlot(st.slot)) all.Add(st.slot);

            foreach (string slot in all)
            {
                if (_inFlight.Contains(slot) || _pending.ContainsKey(slot)) continue;
                serverMap.TryGetValue(slot, out var s);
                var st = GetState(slot);
                string raw = _repo.ReadRawSlot(slot);
                string hash = HashRaw(raw);
                bool localChanged = raw != null && (st == null || st.syncedHash != hash);
                bool serverChanged = s != null && (st == null || st.version != s.version);

                if (s == null && raw == null) { if (st != null) DropState(slot); continue; }

                if (s == null)
                {
                    if (st != null && !localChanged)
                    {
                        _repo.DeleteRawSlotFromCloud(slot); // apagado em outro PC
                        DropState(slot);
                        continue;
                    }
                    if (st != null) DropState(slot);
                    StartUpload(slot, token, 0);
                    continue;
                }

                if (raw == null)
                {
                    if (st != null && !serverChanged) StartDelete(slot, token);
                    else StartDownload(slot, token, null);
                    continue;
                }

                if (!localChanged && !serverChanged) continue;
                if (!localChanged) { StartDownload(slot, token, null); continue; }
                if (!serverChanged) { StartUpload(slot, token, st.version); continue; }

                // Conflito: mudou nos dois lados (ou primeiro sync neste PC com save nos dois).
                DateTime localUtc = File.GetLastWriteTimeUtc(_repo.GetSlotFilePath(slot));
                bool serverNewer = TryParseUtc(s.updatedAt, out DateTime serverUtc) && serverUtc > localUtc;
                if (serverNewer) StartDownload(slot, token, raw);
                else StartUpload(slot, token, s.version);
            }
        }

        private void StartUpload(string slot, string token, int baseVersion)
        {
            _reconcileOutstanding++;
            _inFlight.Add(slot);
            Upload(slot, token, retryOnConflict: true, forcedBase: baseVersion, done: () =>
            {
                Finish(slot);
                CompleteOne(true);
            });
        }

        private void StartDelete(string slot, string token)
        {
            _reconcileOutstanding++;
            _inFlight.Add(slot);
            DeleteRemote(slot, token, () => { Finish(slot); CompleteOne(true); });
        }

        private void StartDownload(string slot, string token, string localToBackup)
        {
            _reconcileOutstanding++;
            _inFlight.Add(slot);
            var repo = _repo;
            _api.GetSaveAsync(token, slot, r =>
            {
                bool ok = false;
                if (repo == _repo && r.Ok && r.Body.ok && r.Body.data != null && r.Body.data.content != null)
                {
                    try
                    {
                        if (localToBackup != null)
                        {
                            string bak = repo.GetSlotFilePath(slot) + ".conflict-" +
                                         DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + ".bak";
                            File.WriteAllText(bak, localToBackup);
                        }
                        repo.WriteRawSlotFromCloud(slot, r.Body.data.content);
                        SetState(slot, r.Body.version, r.Body.updatedAt, HashRaw(r.Body.data.content));
                        ok = true;
                    }
                    catch (Exception ex) { Debug.LogWarning("[SaveSync] download " + slot + ": " + ex.GetType().Name); }
                }
                else if (r.Status == 401) _onUnauthorized?.Invoke();
                Finish(slot);
                CompleteOne(ok);
            });
        }

        // ------------------------------------------------------------------
        // Ao sair do jogo
        // ------------------------------------------------------------------
        private List<string> DirtySlots()
        {
            var dirty = new List<string>();
            foreach (string slot in LocalSlotNames())
            {
                string raw = _repo.ReadRawSlot(slot);
                if (raw == null || raw.Length > MaxUploadChars) continue;
                var st = GetState(slot);
                if (st == null || st.syncedHash != HashRaw(raw) || _pending.ContainsKey(slot)) dirty.Add(slot);
            }
            return dirty;
        }

        /// <summary>
        /// Envia, bloqueando, todo slot local diferente do último sync. Só na saída do jogo
        /// (Application.quitting), com orçamento total curto. Retorna quantos subiram.
        /// </summary>
        public int FlushBlocking(int timeoutSecondsPerSlot = 3, int totalBudgetSeconds = 5)
        {
            if (_repo == null) return 0;
            string token = _token();
            if (string.IsNullOrEmpty(token)) return 0;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int sent = 0;
            foreach (string slot in DirtySlots())
            {
                int left = totalBudgetSeconds - (int)(sw.ElapsedMilliseconds / 1000);
                if (left <= 0) break;
                int t = Math.Max(1, Math.Min(timeoutSecondsPerSlot, left));
                string raw = _repo.ReadRawSlot(slot);
                if (raw == null) continue;
                string hash = HashRaw(raw);
                var meta = BuildMeta(_repo, slot);
                bool isAutoCp = IsAutoCheckpointSlot(slot);
                var r = _api.PutSaveBlocking(token, slot, raw, GetState(slot)?.version ?? 0, t, meta, isAutoCp);
                if (r.Status == 409 && r.Body != null && !IsCampaignMismatchConflict(r))
                    r = _api.PutSaveBlocking(token, slot, raw, r.Body.serverVersion, t, meta, isAutoCp);
                if (r.Ok && r.Body.ok)
                {
                    SetState(slot, r.Body.version, r.Body.updatedAt, hash);
                    _pending.Remove(slot);
                    sent++;
                }
                else if (r.IsNetworkFailure) break; // sem rede: não trava a saída
            }
            return sent;
        }

        /// <summary>
        /// Logout sem congelar: sobe em segundo plano os slots pendentes com o token informado
        /// (a sessão de jogo já foi encerrada no backend) e depois desliga a sincronização.
        /// </summary>
        public void FlushAsync(string token, Action<int> done)
        {
            if (_repo == null || string.IsNullOrEmpty(token)) { Detach(); done?.Invoke(0); return; }
            int gen = _generation;
            var queue = new Queue<string>(DirtySlots());
            int sent = 0;
            Action next = null;
            next = () =>
            {
                if (gen != _generation || _repo == null || queue.Count == 0)
                {
                    if (gen == _generation) Detach();
                    done?.Invoke(sent);
                    return;
                }
                string slot = queue.Dequeue();
                string raw = _repo.ReadRawSlot(slot);
                if (raw == null) { next(); return; }
                string hash = HashRaw(raw);
                var meta = BuildMeta(_repo, slot);
                bool isAutoCp = IsAutoCheckpointSlot(slot);
                Action<int> put = null;
                put = baseVersion => _api.PutSaveAsync(token, slot, raw, baseVersion, r =>
                {
                    if (gen != _generation) { next(); return; }
                    if (r.Status == 409 && r.Body != null && !IsCampaignMismatchConflict(r) && baseVersion != r.Body.serverVersion)
                    {
                        put(r.Body.serverVersion);
                        return;
                    }
                    if (r.Ok && r.Body.ok) { SetState(slot, r.Body.version, r.Body.updatedAt, hash); sent++; }
                    else if (r.IsNetworkFailure) queue.Clear();
                    next();
                }, meta, isAutoCp);
                put(GetState(slot)?.version ?? 0);
            };
            next();
        }
    }
}
