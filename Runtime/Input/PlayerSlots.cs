using System;
using System.Collections.Generic;
using BBUnity.Identity;

namespace BBUnity.Input {

    /// <summary>One local player: its index (0 for single player), the intent source that reads its devices and the entity it controls.</summary>
    public sealed class PlayerSlot {

        public PlayerSlot(int index, IntentSource source, UniqueId entity) {
            Index = index;
            Source = source;
            Entity = entity;
        }

        public int Index { get; }
        public IntentSource Source { get; }
        public UniqueId Entity { get; }
    }

    /// <summary>
    /// The slot-to-entity binding (<c>Game.Session.Players</c>), so nothing assumes one player: the player controller, AI activation and the camera ask
    /// here for who the players are. A player's intent source binds on enable and unbinds on disable.
    /// </summary>
    public sealed class PlayerSlots {

        private readonly List<PlayerSlot> _slots = new List<PlayerSlot>();

        public IReadOnlyList<PlayerSlot> All => _slots;

        public int Count => _slots.Count;

        /// <summary>Binds a slot, replacing whatever was bound to the same index.</summary>
        public PlayerSlot Bind(int index, IntentSource source, UniqueId entity) {
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            Unbind(index);
            var slot = new PlayerSlot(index, source, entity);
            _slots.Add(slot);
            _slots.Sort((a, b) => a.Index.CompareTo(b.Index));
            return slot;
        }

        public bool Unbind(int index) {
            return _slots.RemoveAll(slot => slot.Index == index) > 0;
        }

        /// <summary>Unbinds a slot only if it is still bound to this source (a pooled player that comes back has rebound it already).</summary>
        public bool Unbind(int index, IntentSource source) {
            return _slots.RemoveAll(slot => slot.Index == index && slot.Source == source) > 0;
        }

        public bool TryGet(int index, out PlayerSlot slot) {
            for (var i = 0; i < _slots.Count; i++) {
                if (_slots[i].Index == index) { slot = _slots[i]; return true; }
            }
            slot = null;
            return false;
        }

        /// <summary>The slot that controls this entity, if any.</summary>
        public bool TryGetSlotOf(UniqueId entity, out PlayerSlot slot) {
            for (var i = 0; i < _slots.Count; i++) {
                if (_slots[i].Entity.Equals(entity)) { slot = _slots[i]; return true; }
            }
            slot = null;
            return false;
        }

        public bool IsPlayer(UniqueId entity) {
            PlayerSlot slot;
            return TryGetSlotOf(entity, out slot);
        }
    }
}
