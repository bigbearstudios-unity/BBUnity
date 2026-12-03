using System;
using System.Collections.Generic;
using BBUnity.Events;
using BBUnity.GameFlow;

namespace BBUnity.Input {

    /// <summary>Published when a context is pushed or popped.</summary>
    public readonly struct InputContextChanged : IGameEvent {
        public InputContextChanged(InputContextDefinition top) { Top = top; }
        /// <summary>The context now on top, or null when only the base (Gameplay) context is left.</summary>
        public InputContextDefinition Top { get; }
    }

    /// <summary>
    /// The game-level input service (<c>Game.Input</c>; menus need input too, so it is not a session service). It owns the context stack: what
    /// receives input right now. An owner (a screen, an interaction session, a cutscene) pushes its context and pops it when it closes, so a missed
    /// pop cannot strand another system's input. A context that pauses asks <see cref="PauseService"/> for it and releases it on pop. Every
    /// change bumps <see cref="Version"/>, which sources watch to let go of what is held: a button held through the change must be pressed again
    /// before it counts, so the press that closed a menu does not also make the character jump.
    /// </summary>
    public sealed class InputService {

        private sealed class Entry {
            public InputContextDefinition Context;
            public object Owner;
            public PauseRequest Pause;
        }

        private readonly List<Entry> _stack = new List<Entry>();
        private readonly PauseService _pause;
        private readonly EventBus _events;

        public InputService(PauseService pause, EventBus events = null) {
            _pause = pause;
            _events = events;
        }

        /// <summary>Counts every push and pop.</summary>
        public int Version { get; private set; }

        public int Depth => _stack.Count;

        /// <summary>The context on top, or null when only the base context is left.</summary>
        public InputContextDefinition Top => _stack.Count > 0 ? _stack[_stack.Count - 1].Context : null;

        public void Push(InputContextDefinition context, object owner) {
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (owner == null) throw new ArgumentNullException(nameof(owner));
            var entry = new Entry { Context = context, Owner = owner };
            if (context.PausesGame && _pause != null) entry.Pause = _pause.Request(owner, context.PauseReason);
            _stack.Add(entry);
            Changed();
        }

        /// <summary>Closes every context the owner pushed, releasing their pauses. Returns how many.</summary>
        public int Pop(object owner) {
            var popped = 0;
            for (var i = _stack.Count - 1; i >= 0; i--) {
                if (!ReferenceEquals(_stack[i].Owner, owner)) continue;
                _stack[i].Pause.Release();
                _stack.RemoveAt(i);
                popped++;
            }
            if (popped > 0) Changed();
            return popped;
        }

        /// <summary>
        /// True if a source that belongs to <paramref name="context"/> (null is the base Gameplay context) receives input: nothing above it blocks.
        /// </summary>
        public bool Receives(InputContextDefinition context) {
            for (var i = _stack.Count - 1; i >= 0; i--) {
                var entry = _stack[i].Context;
                if (entry == context) return true;
                if (entry.BlocksBelow) return false;
            }
            return context == null;
        }

        private void Changed() {
            Version++;
            if (_events != null) _events.Publish(new InputContextChanged(Top));
        }
    }
}
