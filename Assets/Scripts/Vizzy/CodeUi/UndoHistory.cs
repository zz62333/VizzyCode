namespace Assets.Scripts.Vizzy.CodeUi
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One editor state in the undo/redo history. Anchor and Focus are TMP selection
    /// positions (character indices) captured together with the text so an undo also
    /// restores the selection the user had before the edit.
    /// </summary>
    internal struct UndoSnapshot
    {
        public string Text;
        public int Anchor;
        public int Focus;

        public UndoSnapshot(string text, int anchor, int focus)
        {
            Text = text ?? string.Empty;
            Anchor = anchor;
            Focus = focus;
        }
    }

    /// <summary>
    /// A detached copy of an undo/redo history. The dialog stores one of these per class so
    /// switching classes does not lose the undo stack of the previous class.
    /// </summary>
    internal sealed class UndoHistoryState
    {
        public readonly List<UndoSnapshot> Undo = new List<UndoSnapshot>();
        public readonly List<UndoSnapshot> Redo = new List<UndoSnapshot>();
        public int UndoCharacters;
        public int RedoCharacters;
    }

    /// <summary>
    /// Snapshot-based undo/redo history for the expression editor. TMP_InputField has no
    /// undo stack of its own, so every text change (typing, paste, auto-indent, completion,
    /// comment toggle, ...) is recorded here as a before/after state pair.
    /// 
    /// Consecutive typing/backspace/delete edits at a continuous caret are coalesced into
    /// one undo step (within a short time window), while paste, completion, auto-indent,
    /// comment toggles, block indent, duplicate line and other programmatic operations are
    /// separate steps. This class is Unity-independent so the grouping and stack rules can
    /// be covered by the offline tests in _scratch/completion_check.
    /// </summary>
    internal sealed class UndoHistory
    {
        public const int DefaultMaxEntries = 200;
        public const int DefaultMaxCharacters = 4 * 1024 * 1024;
        public const float DefaultTypingCoalesceSeconds = 0.9f;

        private readonly List<UndoSnapshot> _undo = new List<UndoSnapshot>();
        private readonly List<UndoSnapshot> _redo = new List<UndoSnapshot>();
        private int _undoCharacters;
        private int _redoCharacters;
        private bool _typingGroupActive;
        private int _lastTypingAfterCaret = -1;
        private float _lastTypingTime;
        private readonly int _maxEntries;
        private readonly int _maxCharacters;
        private readonly float _typingCoalesceSeconds;

        public UndoHistory(
            int maxEntries = DefaultMaxEntries,
            int maxCharacters = DefaultMaxCharacters,
            float typingCoalesceSeconds = DefaultTypingCoalesceSeconds)
        {
            _maxEntries = Math.Max(1, maxEntries);
            _maxCharacters = Math.Max(1, maxCharacters);
            _typingCoalesceSeconds = Math.Max(0f, typingCoalesceSeconds);
        }

        public bool CanUndo
        {
            get { return _undo.Count > 0; }
        }

        public bool CanRedo
        {
            get { return _redo.Count > 0; }
        }

        public int UndoCount
        {
            get { return _undo.Count; }
        }

        public int RedoCount
        {
            get { return _redo.Count; }
        }

        /// <summary>
        /// Clears both stacks and the typing group. Called when the editor loads a new text.
        /// </summary>
        public void Reset()
        {
            _undo.Clear();
            _redo.Clear();
            _undoCharacters = 0;
            _redoCharacters = 0;
            ResetTypingGroup();
        }

        public UndoHistoryState CaptureState()
        {
            UndoHistoryState state = new UndoHistoryState
            {
                UndoCharacters = _undoCharacters,
                RedoCharacters = _redoCharacters
            };
            state.Undo.AddRange(_undo);
            state.Redo.AddRange(_redo);
            return state;
        }

        public void RestoreState(UndoHistoryState state)
        {
            Reset();
            if (state == null)
            {
                return;
            }

            _undo.AddRange(state.Undo);
            _redo.AddRange(state.Redo);
            _undoCharacters = state.UndoCharacters;
            _redoCharacters = state.RedoCharacters;
            Trim(_undo, ref _undoCharacters);
            Trim(_redo, ref _redoCharacters);
        }

        /// <summary>
        /// Records one edit. Returns false when the text did not actually change (no-op
        /// edits must not create empty undo steps or invalidate redo).
        /// </summary>
        public bool Record(
            UndoSnapshot before,
            UndoSnapshot after,
            bool typingLike,
            float time)
        {
            if (string.Equals(
                    before.Text ?? string.Empty,
                    after.Text ?? string.Empty,
                    StringComparison.Ordinal))
            {
                return false;
            }

            bool coalesce = typingLike &&
                            _typingGroupActive &&
                            time >= _lastTypingTime &&
                            time - _lastTypingTime <= _typingCoalesceSeconds &&
                            before.Anchor == before.Focus &&
                            _lastTypingAfterCaret >= 0 &&
                            before.Focus == _lastTypingAfterCaret;

            if (!coalesce)
            {
                PushUndo(before);
            }

            // Any new edit invalidates the redo branch, including an edit that coalesces
            // into the current typing group.
            ClearRedo();

            _typingGroupActive = typingLike;
            _lastTypingAfterCaret = typingLike ? after.Focus : -1;
            _lastTypingTime = time;
            return true;
        }

        /// <summary>
        /// Moves the current state to the redo stack and returns the state to restore.
        /// </summary>
        public bool TryUndo(UndoSnapshot current, out UndoSnapshot target)
        {
            if (_undo.Count == 0)
            {
                target = current;
                return false;
            }

            target = PopUndo();
            PushRedo(current);
            ResetTypingGroup();
            return true;
        }

        /// <summary>
        /// Moves the current state to the undo stack and returns the state to restore.
        /// </summary>
        public bool TryRedo(UndoSnapshot current, out UndoSnapshot target)
        {
            if (_redo.Count == 0)
            {
                target = current;
                return false;
            }

            target = PopRedo();
            PushUndo(current);
            ResetTypingGroup();
            return true;
        }

        private void ResetTypingGroup()
        {
            _typingGroupActive = false;
            _lastTypingAfterCaret = -1;
            _lastTypingTime = 0f;
        }

        private void PushUndo(UndoSnapshot snapshot)
        {
            _undo.Add(snapshot);
            _undoCharacters += (snapshot.Text ?? string.Empty).Length;
            Trim(_undo, ref _undoCharacters);
        }

        private void PushRedo(UndoSnapshot snapshot)
        {
            _redo.Add(snapshot);
            _redoCharacters += (snapshot.Text ?? string.Empty).Length;
            Trim(_redo, ref _redoCharacters);
        }

        private UndoSnapshot PopUndo()
        {
            int index = _undo.Count - 1;
            UndoSnapshot snapshot = _undo[index];
            _undo.RemoveAt(index);
            _undoCharacters -= (snapshot.Text ?? string.Empty).Length;
            return snapshot;
        }

        private UndoSnapshot PopRedo()
        {
            int index = _redo.Count - 1;
            UndoSnapshot snapshot = _redo[index];
            _redo.RemoveAt(index);
            _redoCharacters -= (snapshot.Text ?? string.Empty).Length;
            return snapshot;
        }

        private void ClearRedo()
        {
            _redo.Clear();
            _redoCharacters = 0;
        }

        private void Trim(List<UndoSnapshot> list, ref int characters)
        {
            while (list.Count > _maxEntries ||
                   (characters > _maxCharacters && list.Count > 1))
            {
                characters -= (list[0].Text ?? string.Empty).Length;
                list.RemoveAt(0);
            }
        }
    }
}
