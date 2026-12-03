using System.Collections.Generic;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.Input {

    /// <summary>One latched tick of an <see cref="Intent"/>: the move, the aim and the tags pressed, held and released.</summary>
    public sealed class IntentFrame {
        public Vector2 Move;
        public Vector2 Aim;
        public bool HasAim;
        public readonly List<TagDefinition> Pressed = new List<TagDefinition>();
        public readonly List<TagDefinition> Held = new List<TagDefinition>();
        public readonly List<TagDefinition> Released = new List<TagDefinition>();
    }

    /// <summary>
    /// A stream of intents, one frame per fixed tick: recorded from a live <see cref="Intent"/> and played back by a <see cref="ReplayIntentSource"/>
    /// to reproduce a run, a demo or a bug. It lives in memory and refers to intent tags by object; saving one to a file (by tag id, with the seed) comes
    /// with the replay feature.
    /// </summary>
    public sealed class IntentRecording {

        private readonly List<IntentFrame> _frames = new List<IntentFrame>();

        public IReadOnlyList<IntentFrame> Frames => _frames;

        public int Count => _frames.Count;

        /// <summary>Appends what the intent reads in the tick it just latched.</summary>
        public void Capture(Intent intent) {
            var frame = new IntentFrame { Move = intent.Move, Aim = intent.Aim, HasAim = intent.HasAim };
            intent.CollectPressed(frame.Pressed);
            intent.CollectHeld(frame.Held);
            intent.CollectReleased(frame.Released);
            _frames.Add(frame);
        }

        /// <summary>Writes frame <paramref name="index"/> into the intent, ready for its next latch.</summary>
        public void Apply(int index, Intent intent) {
            var frame = _frames[index];
            intent.SetMove(frame.Move);
            if (frame.HasAim) intent.SetAim(frame.Aim); else intent.ClearAim();
            for (var i = 0; i < frame.Pressed.Count; i++) intent.Press(frame.Pressed[i]);
            for (var i = 0; i < frame.Released.Count; i++) intent.Release(frame.Released[i]);
        }
    }
}
