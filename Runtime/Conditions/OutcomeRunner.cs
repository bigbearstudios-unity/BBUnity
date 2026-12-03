using System.Collections.Generic;

namespace BBUnity.Conditions {

    /// <summary>
    /// One list of outcomes being carried out. Instant outcomes run in order within the step; a <see cref="Delay"/> holds the
    /// list until the game clock has moved on. A run is owned by its runner and reused, so keep the handle only to
    /// ask <see cref="IsFinished"/> or to cancel it.
    /// </summary>
    public sealed class OutcomeRun {

        private struct Frame {
            public IReadOnlyList<Outcome> List;
            public Outcome Single;
            public int Index;
        }

        private readonly List<Frame> _frames = new List<Frame>(4);
        private double _resumeAt;
        private bool _waiting;

        internal OutcomeContext Context;
        internal int Generation;

        public bool IsFinished { get; private set; } = true;

        public bool WasCancelled { get; private set; }

        internal void Begin(IReadOnlyList<Outcome> list, OutcomeContext context) {
            _frames.Clear();
            _waiting = false;
            Context = context;
            IsFinished = false;
            WasCancelled = false;
            Generation++;
            if (list != null && list.Count > 0) _frames.Add(new Frame { List = list });
        }

        /// <summary>Called by a flow outcome: hold the list for this many seconds of game time.</summary>
        public void WaitFor(float seconds) {
            _resumeAt = _clock.GameTime + seconds;
            _waiting = true;
        }

        /// <summary>Called by a flow outcome: run these outcomes next, then carry on with the list.</summary>
        public void PushList(IReadOnlyList<Outcome> list) {
            if (list != null && list.Count > 0) _frames.Add(new Frame { List = list });
        }

        /// <summary>Called by a flow outcome: run this one outcome next, then carry on with the list.</summary>
        public void PushOne(Outcome outcome) {
            if (outcome != null) _frames.Add(new Frame { Single = outcome });
        }

        internal GameClock _clock;

        internal void Cancel() {
            if (IsFinished) return;
            _frames.Clear();
            IsFinished = true;
            WasCancelled = true;
        }

        /// <summary>Runs outcomes until the list is finished or has to wait. Returns true when the run is finished.</summary>
        internal bool Step() {
            if (IsFinished) return true;
            if (_waiting) {
                if (_clock.GameTime < _resumeAt) return false;
                _waiting = false;
            }

            while (_frames.Count > 0) {
                var last = _frames.Count - 1;
                var frame = _frames[last];
                Outcome next;
                if (frame.Single != null) {
                    next = frame.Single;
                    _frames.RemoveAt(last);
                } else if (frame.Index < frame.List.Count) {
                    next = frame.List[frame.Index];
                    frame.Index++;
                    _frames[last] = frame;
                } else {
                    _frames.RemoveAt(last);
                    continue;
                }

                if (next != null) next.Run(this, Context);
                if (_waiting) return false;
                if (IsFinished) return true;
            }
            IsFinished = true;
            return true;
        }
    }

    /// <summary>
    /// A handle to a started run. Runs are pooled and reused, so the handle remembers which use of the run it belongs to:
    /// once the run has finished it reports <see cref="IsFinished"/>, and a handle to an older use is always finished.
    /// <see cref="WasCancelled"/> is reliable until the runner starts another list.
    /// </summary>
    public readonly struct OutcomeRunHandle {

        private readonly OutcomeRun _run;
        private readonly int _generation;

        internal OutcomeRunHandle(OutcomeRun run) {
            _run = run;
            _generation = run.Generation;
        }

        public bool IsFinished => _run == null || _run.Generation != _generation || _run.IsFinished;

        public bool WasCancelled => _run != null && _run.Generation == _generation && _run.WasCancelled;

        /// <summary>Stops what has not run yet. Does nothing if the run has finished.</summary>
        public void Cancel() {
            if (_run != null && _run.Generation == _generation) _run.Cancel();
        }
    }

    /// <summary>
    /// Runs outcome lists as steps on the game clock (Composable Definitions.md). Each run belongs to its context's
    /// <see cref="Lifetime"/>: when that lifetime ends the run is cancelled, so a delayed outcome never runs after its level
    /// unloads or its entity despawns. Cancelling stops what has not run yet and does not undo what has; effects applied
    /// with a source are cleaned up by that source. Whoever drives the game loop calls <see cref="Tick"/> every
    /// frame (the tick service does, once it exists). Runs are pooled, so starting and running one allocates nothing after warm-up.
    /// </summary>
    public sealed class OutcomeRunner {

        private readonly GameClock _clock;
        private readonly List<OutcomeRun> _active = new List<OutcomeRun>();
        private readonly Stack<OutcomeRun> _pool = new Stack<OutcomeRun>();

        public OutcomeRunner(GameClock clock) {
            _clock = clock ?? throw new System.ArgumentNullException(nameof(clock));
        }

        /// <summary>The runs that have not finished.</summary>
        public int ActiveCount => _active.Count;

        /// <summary>
        /// Starts the list. Instant outcomes at the front run now; the run then waits at its first delay. Returns a handle to the run, or to a
        /// finished run if the context's lifetime has already ended (nothing executes).
        /// </summary>
        public OutcomeRunHandle Start(IReadOnlyList<Outcome> outcomes, OutcomeContext context) {
            if (context == null) throw new System.ArgumentNullException(nameof(context));
            var run = _pool.Count > 0 ? _pool.Pop() : new OutcomeRun();
            run._clock = _clock;
            run.Begin(outcomes, context);

            if (context.Lifetime != null && context.Lifetime.IsEnded) {
                run.Cancel();
                var cancelled = new OutcomeRunHandle(run);
                Release(run);
                return cancelled;
            }
            var handle = new OutcomeRunHandle(run);
            if (run.Step()) {
                Release(run);
            } else {
                _active.Add(run);
            }
            return handle;
        }

        /// <summary>Advances every waiting run, and cancels the runs whose lifetime has ended.</summary>
        public void Tick() {
            for (var i = _active.Count - 1; i >= 0; i--) {
                var run = _active[i];
                var lifetime = run.Context.Lifetime;
                var finished = false;
                if (lifetime != null && lifetime.IsEnded) {
                    run.Cancel();
                    finished = true;
                } else {
                    finished = run.Step();
                }
                if (finished) {
                    _active.RemoveAt(i);
                    Release(run);
                }
            }
        }

        /// <summary>Cancels every run that belongs to the lifetime, without waiting for the next tick.</summary>
        public int Cancel(Lifetime lifetime) {
            var cancelled = 0;
            for (var i = _active.Count - 1; i >= 0; i--) {
                if (_active[i].Context.Lifetime != lifetime) continue;
                var run = _active[i];
                run.Cancel();
                _active.RemoveAt(i);
                Release(run);
                cancelled++;
            }
            return cancelled;
        }

        private void Release(OutcomeRun run) {
            run.Context = null;
            _pool.Push(run);
        }
    }
}
