using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Security;
using UnityEngine;

namespace PlanetDiscover.Backend
{
    /// <summary>
    /// Monta o manifesto de engastes (heróis, itens equipados, gemas engastadas e gemas na bolsa) a partir do
    /// save bruto que vai para a VPS. O save segue cifrado (ENC1/CHK1); o manifesto vai em texto junto dele
    /// para o servidor validar as regras de engaste (Server/gem_sockets.mjs) sem precisar da chave do cliente.
    /// Nunca lança: se não conseguir ler o save, devolve null e o upload segue no formato antigo.
    /// </summary>
    public static class GemSaveManifestBuilder
    {
        /// <summary>Conta usada para abrir envelopes CHK1 (mesma regra do SaveRepository). Padrão: "DEFAULT_ACC".</summary>
        public static Func<string> CheckpointAccountIdProvider;

        [Serializable]
        private sealed class LightSnapshot
        {
            public InventorySystem Inventory;
            public List<CombatUnitState> Squad = new List<CombatUnitState>();
            public List<CombatUnitState> ReserveSquad = new List<CombatUnitState>();
        }

        public static GemLoadoutManifest TryBuildFromRaw(string raw, string slot)
        {
            try
            {
                string json = TryExtractJson(raw, slot);
                if (string.IsNullOrEmpty(json)) return null;
                var snap = JsonUtility.FromJson<LightSnapshot>(json);
                if (snap == null) return null;
                var units = new List<CombatUnitState>();
                if (snap.Squad != null) units.AddRange(snap.Squad);
                if (snap.ReserveSquad != null) units.AddRange(snap.ReserveSquad);
                return GemSocketRules.BuildManifest(units, snap.Inventory);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string TryExtractJson(string raw, string slot)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            if (raw.StartsWith("ENC1:", StringComparison.Ordinal))
                return CryptoVault.VerifyAndDecryptPayload(raw.Substring(5), out string json, slot) ? json : null;
            if (raw.StartsWith("CHK1:", StringComparison.Ordinal))
            {
                string acc = CheckpointAccountIdProvider?.Invoke();
                if (string.IsNullOrWhiteSpace(acc)) acc = "DEFAULT_ACC";
                if (!CryptoVault.VerifyAndDecryptPayload(raw.Substring(5).Trim(), out string unwrapped, acc) || string.IsNullOrEmpty(unwrapped))
                    return null;
                string[] parts = unwrapped.Split(new[] { '|' }, 4);
                return parts.Length == 4 ? parts[3] : null;
            }
            string t = raw.TrimStart();
            return t.StartsWith("{", StringComparison.Ordinal) ? raw : null;
        }
    }
}
