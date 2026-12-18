using System;
using UnityEngine;

namespace PlanetDiscover.Presentation.Audio
{
    /// <summary>
    /// Barramento de eventos de som para pontos que não têm evento público (UI, save, baú, toast).
    /// Cada ponto de origem chama UMA linha (Raise*); quem toca é o SfxEventRouter. Sem ouvinte = não faz nada.
    /// </summary>
    public static class SfxBus
    {
        /// <summary>(nome do painel, true = abriu / false = fechou).</summary>
        public static event Action<string, bool> PanelChanged;
        /// <summary>Texto do toast/aviso do HUD.</summary>
        public static event Action<string> Toast;
        /// <summary>Save manual (F5 / SALVAR AQUI): true = gravou.</summary>
        public static event Action<bool> Saved;
        /// <summary>Baú aberto: (posição, super baú).</summary>
        public static event Action<Vector3, bool> ChestOpened;
        /// <summary>Banner de checkpoint apareceu (ativação do disco, save no disco, nave-mãe): texto do banner.</summary>
        public static event Action<string> CheckpointBanner;

        /// <summary>Inimigo imune ao status (popup "Imune"): posição do popup.</summary>
        public static event Action<Vector3> Immune;

        /// <summary>Monstro morto largou item(ns) (vão direto ao inventário): posição do cadáver.</summary>
        public static event Action<Vector3> LootDrop;
        /// <summary>Item(ns) de baú entregue(s) ao inventário (junto do modal de loot).</summary>
        public static event Action Pickup;
        /// <summary>Descanso que curou (cama / cabine / acampamento): rótulo da área (decide bed_rest x cabin_heal).</summary>
        public static event Action<string> Rest;

        /// <summary>Início de conjuração (Casting Time): (skillId, castSchool, posição, castSeconds efetivo).</summary>
        public static event Action<string, string, Vector3, float> CastStart;
        /// <summary>Liberação bem-sucedida ao concluir o cast: (skillId, castSchool, posição).</summary>
        public static event Action<string, string, Vector3> CastRelease;
        /// <summary>Interrupção/cancelamento do cast (movimento, dodge, ESC, Hard-CC, morte): (skillId, castSchool, posição, reason).</summary>
        public static event Action<string, string, Vector3, string> CastInterrupt;

        /// <summary>Nome-dica do painel que vai abrir NESTE frame (o overlay do UI Toolkit não tem nome).</summary>
        public const string InventoryPanelHint = "inventory";

        private static string _panelHint;
        private static int _panelHintFrame = -1;

        /// <summary>Quem sabe qual painel vai abrir (ex.: ficha na aba Inventário) avisa 1 linha ANTES de abrir.</summary>
        public static void HintNextPanel(string hint)
        {
            _panelHint = hint;
            _panelHintFrame = Time.frameCount;
        }

        /// <summary>Nome entregue aos ouvintes: a dica vale só para uma abertura no mesmo frame em que foi dada.</summary>
        public static string ResolvePanelName(string name, bool open, string hint, int hintFrame, int frame) =>
            open && !string.IsNullOrEmpty(hint) && hintFrame == frame ? hint : (name ?? string.Empty);

        public static void RaisePanel(string panelName, bool open)
        {
            string resolved = ResolvePanelName(panelName, open, _panelHint, _panelHintFrame, Time.frameCount);
            if (open) _panelHint = null; // dica consumida
            try { PanelChanged?.Invoke(resolved, open); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        public static void RaiseImmune(Vector3 position)
        {
            try { Immune?.Invoke(position); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        public static void RaiseToast(string message)
        {
            try { Toast?.Invoke(message ?? string.Empty); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        public static void RaiseSaved(bool ok)
        {
            try { Saved?.Invoke(ok); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        public static void RaiseCheckpointBanner(string text)
        {
            try { CheckpointBanner?.Invoke(text ?? string.Empty); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        public static void RaiseLootDrop(Vector3 position)
        {
            try { LootDrop?.Invoke(position); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        public static void RaisePickup()
        {
            try { Pickup?.Invoke(); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        public static void RaiseRest(string areaLabel)
        {
            try { Rest?.Invoke(areaLabel ?? string.Empty); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        public static void RaiseChestOpened(Vector3 position, bool super)
        {
            try { ChestOpened?.Invoke(position, super); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        private static float SanitizeCastSeconds(float castSeconds)
        {
            if (float.IsNaN(castSeconds) || float.IsInfinity(castSeconds) || castSeconds < 0f)
                return 0f;
            return castSeconds;
        }

        private static Vector3 SanitizePosition(Vector3 position)
        {
            float x = float.IsNaN(position.x) || float.IsInfinity(position.x) ? 0f : position.x;
            float y = float.IsNaN(position.y) || float.IsInfinity(position.y) ? 0f : position.y;
            float z = float.IsNaN(position.z) || float.IsInfinity(position.z) ? 0f : position.z;
            return new Vector3(x, y, z);
        }

        public static void RaiseCastStart(string skillId, string castSchool, Vector3 position, float castSeconds)
        {
            float safeSec = SanitizeCastSeconds(castSeconds);
            Vector3 safePos = SanitizePosition(position);
            try { CastStart?.Invoke(skillId ?? string.Empty, castSchool ?? string.Empty, safePos, safeSec); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        public static void RaiseCastStart(string skillId, string castSchool = "", float castSeconds = 0f)
        {
            RaiseCastStart(skillId, castSchool, Vector3.zero, castSeconds);
        }

        public static void RaiseCastRelease(string skillId, string castSchool, Vector3 position)
        {
            Vector3 safePos = SanitizePosition(position);
            try { CastRelease?.Invoke(skillId ?? string.Empty, castSchool ?? string.Empty, safePos); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        public static void RaiseCastRelease(string skillId, string castSchool = "")
        {
            RaiseCastRelease(skillId, castSchool, Vector3.zero);
        }

        public static void RaiseCastInterrupt(string skillId, string castSchool, Vector3 position, string reason = "")
        {
            Vector3 safePos = SanitizePosition(position);
            try { CastInterrupt?.Invoke(skillId ?? string.Empty, castSchool ?? string.Empty, safePos, reason ?? string.Empty); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        public static void RaiseCastInterrupt(string skillId, string castSchool = "", string reason = "")
        {
            RaiseCastInterrupt(skillId, castSchool, Vector3.zero, reason);
        }
    }
}
