using System;
using System.Collections.Generic;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.Input {

    /// <summary>
    /// What an entity wants to do this tick, the same shape whether a player, an AI brain, a cutscene, a replay or a test produced it: a move,
    /// an optional aim, and the intent tags that are pressed, held or released. Intent tags are <see cref="TagDefinition"/>s.
    /// <para>
    /// A source writes into it whenever it likes (a key event in the middle of a frame): <see cref="Press"/>, <see cref="Release"/>,
    /// <see cref="SetMove"/>. Nothing it writes is visible to the entity until <see cref="Latch"/> runs at the start of a fixed tick, which copies it
    /// into the readable side. A press and release that both happen between two ticks still read as pressed and released in the next one, so a
    /// fast tap is never lost. A press can be <b>buffered</b> (<see cref="SetBuffer"/>): it stays available to <see cref="TryConsume"/> for a window of
    /// game time, and the first system to consume it uses it up, so one press cannot trigger two things.
    /// </para>
    /// Plain logic with no Unity objects and no allocation once every tag it uses has been seen.
    /// </summary>
    public sealed class Intent {

        private sealed class Entry {
            public TagDefinition Tag;
            // Written by the source between ticks.
            public bool PendingPress;
            public bool PendingRelease;
            public bool RawHeld;
            // Read by the entity during a tick.
            public bool PressedNow;
            public bool ReleasedNow;
            public bool Held;
            public bool Consumed;
            public float Window;
            public float Buffer;
        }

        private readonly List<Entry> _entries = new List<Entry>();
        private Vector2 _rawMove;
        private Vector2 _rawAim;
        private bool _rawHasAim;

        /// <summary>The move this tick, each axis from -1 to 1.</summary>
        public Vector2 Move { get; private set; }

        /// <summary>The aim as a direction or a point (the source decides which), valid when <see cref="HasAim"/> is true.</summary>
        public Vector2 Aim { get; private set; }

        public bool HasAim { get; private set; }

        /// <summary>The number of fixed ticks this intent has latched.</summary>
        public long Ticks { get; private set; }

        // ---- written by a source, at any time ----

        public void SetMove(Vector2 move) {
            _rawMove = new Vector2(Mathf.Clamp(move.x, -1f, 1f), Mathf.Clamp(move.y, -1f, 1f));
        }

        public void SetAim(Vector2 aim) {
            _rawAim = aim;
            _rawHasAim = true;
        }

        public void ClearAim() {
            _rawHasAim = false;
        }

        /// <summary>The tag goes down: it is pressed in the next tick, and held from then on until <see cref="Release"/>.</summary>
        public void Press(TagDefinition tag) {
            var entry = GetOrAdd(tag);
            entry.PendingPress = true;
            entry.RawHeld = true;
        }

        /// <summary>The tag comes up. Held ends at the next tick, and it reads as released in that tick.</summary>
        public void Release(TagDefinition tag) {
            var entry = GetOrAdd(tag);
            if (!entry.RawHeld && !entry.PendingPress) return;
            entry.PendingRelease = true;
            entry.RawHeld = false;
        }

        /// <summary>How long, in game seconds, a press stays available to <see cref="TryConsume"/> after the tick it was latched in. 0 (the default) is that tick only.</summary>
        public void SetBuffer(TagDefinition tag, float seconds) {
            GetOrAdd(tag).Window = Mathf.Max(0f, seconds);
        }

        // ---- the tick ----

        /// <summary>
        /// Starts a fixed tick: copies what the source wrote into the readable side, and counts every buffer down by <paramref name="delta"/>
        /// (game time for the entity, so hit stop and a pause hold a buffered press).
        /// </summary>
        public void Latch(float delta) {
            Ticks++;
            Move = _rawMove;
            HasAim = _rawHasAim;
            Aim = _rawHasAim ? _rawAim : Vector2.zero;

            for (var i = 0; i < _entries.Count; i++) {
                var entry = _entries[i];
                if (entry.Buffer > 0f) entry.Buffer = Mathf.Max(0f, entry.Buffer - Mathf.Max(0f, delta));

                entry.PressedNow = entry.PendingPress;
                entry.ReleasedNow = entry.PendingRelease;
                entry.Held = entry.RawHeld;
                if (entry.PendingPress) {
                    entry.Consumed = false;
                    entry.Buffer = entry.Window;
                }
                entry.PendingPress = false;
                entry.PendingRelease = false;
            }
        }

        // ---- read by the entity ----

        /// <summary>True in the tick the press was latched, whether or not it has been consumed.</summary>
        public bool Pressed(TagDefinition tag) {
            var entry = Find(tag);
            return entry != null && entry.PressedNow;
        }

        public bool Held(TagDefinition tag) {
            var entry = Find(tag);
            return entry != null && entry.Held;
        }

        /// <summary>True in the tick the tag came up.</summary>
        public bool Released(TagDefinition tag) {
            var entry = Find(tag);
            return entry != null && entry.ReleasedNow;
        }

        /// <summary>True while a press is available: pressed this tick or still inside its buffer window, and not yet consumed.</summary>
        public bool IsAvailable(TagDefinition tag) {
            var entry = Find(tag);
            return entry != null && !entry.Consumed && (entry.PressedNow || entry.Buffer > 0f);
        }

        /// <summary>Uses the press up. True once per press, buffered or not; false after, until the tag is pressed again.</summary>
        public bool TryConsume(TagDefinition tag) {
            var entry = Find(tag);
            if (entry == null || entry.Consumed || !(entry.PressedNow || entry.Buffer > 0f)) return false;
            entry.Consumed = true;
            entry.Buffer = 0f;
            return true;
        }

        /// <summary>Drops every press, hold and move, as when the entity is disabled or the input context changes. Held tags read as released in the next tick.</summary>
        public void Clear() {
            _rawMove = Vector2.zero;
            _rawHasAim = false;
            for (var i = 0; i < _entries.Count; i++) {
                var entry = _entries[i];
                if (entry.RawHeld) entry.PendingRelease = true;
                entry.RawHeld = false;
                entry.PendingPress = false;
                entry.Consumed = true;
                entry.Buffer = 0f;
            }
        }

        /// <summary>Fills a list with the tags that are pressed, held or released in this tick. Used to record a tick.</summary>
        public void CollectPressed(List<TagDefinition> into) { Collect(into, 0); }
        public void CollectHeld(List<TagDefinition> into) { Collect(into, 1); }
        public void CollectReleased(List<TagDefinition> into) { Collect(into, 2); }

        private void Collect(List<TagDefinition> into, int which) {
            if (into == null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            for (var i = 0; i < _entries.Count; i++) {
                var entry = _entries[i];
                if ((which == 0 && entry.PressedNow) || (which == 1 && entry.Held) || (which == 2 && entry.ReleasedNow)) into.Add(entry.Tag);
            }
        }

        private Entry Find(TagDefinition tag) {
            for (var i = 0; i < _entries.Count; i++) {
                if (_entries[i].Tag == tag) return _entries[i];
            }
            return null;
        }

        private Entry GetOrAdd(TagDefinition tag) {
            if (tag == null) throw new ArgumentNullException(nameof(tag));
            var entry = Find(tag);
            if (entry != null) return entry;
            entry = new Entry { Tag = tag, Consumed = true };
            _entries.Add(entry);
            return entry;
        }
    }
}
