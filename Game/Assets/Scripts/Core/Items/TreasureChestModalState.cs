using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Normalized keyboard input keys supported by <see cref="TreasureChestModalState"/>.
    /// </summary>
    public enum TreasureChestModalKey
    {
        None = 0,
        Escape = 1,
        Enter = 2,
        Space = 3
    }

    /// <summary>
    /// Deterministic pure-Core lifecycle state machine for the treasure chest loot modal.
    /// Handles immediate open, FIFO queue with case-insensitive <c>ChestId</c> deduplication,
    /// scrim dismissal grace period, keyboard/button acknowledgement, and safe teardown.
    /// </summary>
    public sealed class TreasureChestModalState
    {
        /// <summary>
        /// Minimum elapsed open time (in seconds) before a backdrop/scrim click can dismiss the current chest.
        /// Prevents accidental dismissal on the same click that triggered opening.
        /// </summary>
        public const float ScrimDismissGraceSeconds = 0.40f;

        // Absorbs cumulative float32 drift (e.g. 0.2f + 0.19f + 0.01f or 40 * 0.01f) while keeping 0.3999f blocked.
        private const float ScrimGraceEpsilon = 1e-6f;

        private readonly Queue<TreasureChestOpenResult> _queue = new Queue<TreasureChestOpenResult>();

        /// <summary>True while a chest result is currently displayed in the modal.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Currently displayed chest result, or <c>null</c> when closed.</summary>
        public TreasureChestOpenResult Current { get; private set; }

        /// <summary>Number of additional distinct chests waiting in FIFO order behind <see cref="Current"/>.</summary>
        public int QueuedCount => _queue.Count;

        /// <summary>True when at least one additional chest is queued after <see cref="Current"/>.</summary>
        public bool HasQueuedNext => _queue.Count > 0;

        /// <summary>Accumulated unscaled time (in seconds) that <see cref="Current"/> has been displayed.</summary>
        public float TimeOpenSeconds { get; private set; }

        /// <summary>
        /// True when the modal is open and <see cref="ScrimDismissGraceSeconds"/> has elapsed
        /// (with a <c>1e-6f</c> float32 tolerance for summed frame deltas).
        /// </summary>
        public bool CanDismissByScrim => IsOpen && (TimeOpenSeconds + ScrimGraceEpsilon) >= ScrimDismissGraceSeconds;

        /// <summary>
        /// Displays <paramref name="result"/> immediately if the modal is closed, or enqueues it FIFO if already open.
        /// Invalid results (<c>null</c> or <c>!result.Ok</c>) are ignored.
        /// When already open, non-empty <see cref="TreasureChestOpenResult.ChestId"/> values are deduplicated
        /// case-insensitively (<see cref="StringComparison.OrdinalIgnoreCase"/>) against <see cref="Current"/> and queued entries.
        /// </summary>
        /// <returns>
        /// <c>true</c> when the modal transitioned from closed to open and the UI should display <paramref name="result"/> now;
        /// <c>false</c> when the result was invalid, deduplicated, or appended to the FIFO queue (UI should refresh queue badge).
        /// </returns>
        public bool OpenOrEnqueue(TreasureChestOpenResult result)
        {
            if (result == null || !result.Ok || result.IsClaimed)
                return false;

            if (!IsOpen)
            {
                Current = result;
                IsOpen = true;
                TimeOpenSeconds = 0f;
                return true;
            }

            if (ContainsChestId(result.ChestId))
                return false;

            _queue.Enqueue(result);
            return false;
        }

        /// <summary>
        /// Advances <see cref="TimeOpenSeconds"/> while open. Non-positive, <c>NaN</c>, and infinite deltas are ignored.
        /// </summary>
        public void Tick(float deltaSeconds)
        {
            if (!IsOpen || deltaSeconds <= 0f || float.IsNaN(deltaSeconds) || float.IsInfinity(deltaSeconds))
                return;

            float next = TimeOpenSeconds + deltaSeconds;
            TimeOpenSeconds = float.IsInfinity(next) ? float.MaxValue : next;
        }

        /// <summary>
        /// Acknowledges the currently displayed chest, marks <see cref="TreasureChestOpenResult.IsClaimed"/> to <c>true</c>,
        /// and either advances to the next queued chest (resetting <see cref="TimeOpenSeconds"/> to <c>0</c>) or closes the modal.
        /// </summary>
        /// <param name="nextResult">
        /// When returning <c>true</c>: non-null means advance and display <paramref name="nextResult"/>;
        /// <c>null</c> means the last chest was acknowledged and the modal should close cleanly.
        /// </param>
        /// <returns>
        /// <c>true</c> if the modal had an open chest and acknowledged it (even when closing the last chest);
        /// <c>false</c> if the modal was already closed and nothing happened.
        /// </returns>
        public bool TryAcknowledgeCurrent(out TreasureChestOpenResult nextResult)
        {
            nextResult = null;
            if (!IsOpen)
                return false;

            if (Current != null)
                Current.IsClaimed = true;

            if (_queue.Count > 0)
            {
                nextResult = _queue.Dequeue();
                Current = nextResult;
                TimeOpenSeconds = 0f;
                IsOpen = true;
                return true;
            }

            Current = null;
            IsOpen = false;
            TimeOpenSeconds = 0f;
            return true;
        }

        /// <summary>
        /// Handles Escape dismissal using the same acknowledgement semantics as <see cref="TryAcknowledgeCurrent"/>.
        /// </summary>
        /// <param name="nextResult">Non-null to advance to the next queued chest; <c>null</c> to close modal.</param>
        /// <returns><c>true</c> if an open chest was acknowledged; <c>false</c> if the modal was not open.</returns>
        public bool TryHandleEscape(out TreasureChestOpenResult nextResult)
        {
            return TryAcknowledgeCurrent(out nextResult);
        }

        /// <summary>
        /// Handles confirm button / Enter / Space acknowledgement using the same semantics as <see cref="TryAcknowledgeCurrent"/>.
        /// </summary>
        /// <param name="nextResult">Non-null to advance to the next queued chest; <c>null</c> to close modal.</param>
        /// <returns><c>true</c> if an open chest was acknowledged; <c>false</c> if the modal was not open.</returns>
        public bool TryHandleConfirm(out TreasureChestOpenResult nextResult)
        {
            return TryAcknowledgeCurrent(out nextResult);
        }

        /// <summary>
        /// Handles a click on the modal backdrop/scrim.
        /// Ignored when the modal is closed or before <see cref="ScrimDismissGraceSeconds"/> has elapsed.
        /// </summary>
        /// <param name="nextResult">
        /// When returning <c>true</c>: non-null means advance to the next queued chest; <c>null</c> means close modal.
        /// Always <c>null</c> when returning <c>false</c>.
        /// </param>
        /// <returns>
        /// <c>false</c> if ignored (closed or still inside the grace period);
        /// <c>true</c> if acknowledged (<paramref name="nextResult"/> non-null advances, <c>null</c> closes).
        /// </returns>
        public bool TryHandleScrimClick(out TreasureChestOpenResult nextResult)
        {
            if (!CanDismissByScrim)
            {
                nextResult = null;
                return false;
            }

            return TryAcknowledgeCurrent(out nextResult);
        }

        /// <summary>
        /// Marks <see cref="Current"/> and every queued chest result as claimed, clears the queue, and closes the modal.
        /// </summary>
        public void ForceCloseAll()
        {
            if (Current != null)
                Current.IsClaimed = true;

            while (_queue.Count > 0)
            {
                var queued = _queue.Dequeue();
                if (queued != null)
                    queued.IsClaimed = true;
            }

            Current = null;
            IsOpen = false;
            TimeOpenSeconds = 0f;
        }

        /// <summary>
        /// Returns a FIFO snapshot array of the currently queued chests (index 0 is the next chest to display).
        /// </summary>
        public TreasureChestOpenResult[] GetQueuedSnapshot()
        {
            return _queue.Count == 0 ? Array.Empty<TreasureChestOpenResult>() : _queue.ToArray();
        }

        /// <summary>
        /// Clears all modal state and queued entries without mutating <see cref="TreasureChestOpenResult.IsClaimed"/>.
        /// </summary>
        public void Reset()
        {
            _queue.Clear();
            Current = null;
            IsOpen = false;
            TimeOpenSeconds = 0f;
        }

        /// <summary>
        /// Parses a key name (such as Unity/UI Toolkit key strings) into a <see cref="TreasureChestModalKey"/>.
        /// </summary>
        public static TreasureChestModalKey ParseKey(string keyName)
        {
            if (string.IsNullOrEmpty(keyName))
                return TreasureChestModalKey.None;

            if (keyName == " ")
                return TreasureChestModalKey.Space;

            string trimmed = keyName.Trim();
            if (trimmed.Length == 0)
                return TreasureChestModalKey.None;

            if (string.Equals(trimmed, "Escape", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "Esc", StringComparison.OrdinalIgnoreCase))
                return TreasureChestModalKey.Escape;

            if (string.Equals(trimmed, "Enter", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "Return", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "KeypadEnter", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "NumpadEnter", StringComparison.OrdinalIgnoreCase))
                return TreasureChestModalKey.Enter;

            if (string.Equals(trimmed, "Space", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "Spacebar", StringComparison.OrdinalIgnoreCase))
                return TreasureChestModalKey.Space;

            return TreasureChestModalKey.None;
        }

        /// <summary>
        /// Returns <c>true</c> if <paramref name="keyName"/> corresponds to Escape, Enter/Return, or Space.
        /// </summary>
        public static bool ShouldCloseOnKey(string keyName)
        {
            return ParseKey(keyName) != TreasureChestModalKey.None;
        }

        /// <summary>
        /// Routes a normalized <see cref="TreasureChestModalKey"/> press through <paramref name="state"/>.
        /// </summary>
        /// <param name="state">Target modal state instance; safely returns <c>false</c> if <c>null</c>.</param>
        /// <param name="key">Pressed key.</param>
        /// <param name="stayOpen">Set to <c>state.IsOpen</c> after handling (or <c>false</c> if <paramref name="state"/> is <c>null</c>).</param>
        /// <param name="nextResult">Next chest to display when advancing, or <c>null</c> when closing or unhandled.</param>
        /// <returns><c>true</c> if the key press was handled and acknowledged the current chest; <c>false</c> otherwise.</returns>
        public static bool TryAcknowledgeByKey(
            TreasureChestModalState state,
            TreasureChestModalKey key,
            out bool stayOpen,
            out TreasureChestOpenResult nextResult)
        {
            nextResult = null;
            if (state == null)
            {
                stayOpen = false;
                return false;
            }

            bool handled;
            switch (key)
            {
                case TreasureChestModalKey.Escape:
                    handled = state.TryHandleEscape(out nextResult);
                    break;
                case TreasureChestModalKey.Enter:
                case TreasureChestModalKey.Space:
                    handled = state.TryHandleConfirm(out nextResult);
                    break;
                default:
                    handled = false;
                    break;
            }

            stayOpen = state.IsOpen;
            return handled;
        }

        private bool ContainsChestId(string chestId)
        {
            string normalized = NormalizeChestId(chestId);

            if (Current != null &&
                string.Equals(NormalizeChestId(Current.ChestId), normalized, StringComparison.OrdinalIgnoreCase))
                return true;

            foreach (var queued in _queue)
            {
                if (queued != null &&
                    string.Equals(NormalizeChestId(queued.ChestId), normalized, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static string NormalizeChestId(string chestId)
        {
            return string.IsNullOrWhiteSpace(chestId) ? string.Empty : chestId.Trim();
        }
    }
}
