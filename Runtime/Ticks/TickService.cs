using System;
using System.Collections.Generic;
using BBUnity.Identity;
using UnityEngine;

namespace BBUnity {

    /// <summary>The phases of a tick, in the order they run (Architecture Decisions §6). Presentation runs every frame; the rest run on the fixed tick.</summary>
    public enum TickPhase {
        /// <summary>The latest input sample is latched into this tick's intents.</summary>
        InputLatch,
        /// <summary>AI behavior selection writes intents.</summary>
        Brains,
        /// <summary>State transitions and state timers read intents.</summary>
        States,
        /// <summary>Movement controllers integrate from their intents, then physics runs.</summary>
        Movement,
        /// <summary>Contacts, hits, status effects and regeneration, and the tag and spatial indexes.</summary>
        Late,
        /// <summary>Animation, camera, UI, audio and effects. Runs every frame and only reads game state.</summary>
        Presentation,
    }

    /// <summary>How often a registered object runs: every tick, every N ticks, or never (asleep).</summary>
    public readonly struct TickRate {

        private TickRate(int every) {
            Every = every;
        }

        /// <summary>The object runs once in this many ticks. 0 means asleep.</summary>
        public int Every { get; }

        public bool IsAsleep => Every <= 0;

        public static TickRate EveryTick => new TickRate(1);

        /// <summary>Runs once every <paramref name="ticks"/> ticks, at an offset that comes from its owner's id, so objects of one tier are spread across ticks.</summary>
        public static TickRate EveryN(int ticks) {
            if (ticks < 1) throw new ArgumentOutOfRangeException(nameof(ticks));
            return new TickRate(ticks);
        }

        /// <summary>In no list at all: it costs nothing until its owner wakes it with <see cref="TickHandle.SetRate"/>.</summary>
        public static TickRate Asleep => new TickRate(0);
    }

    /// <summary>What a ticked object is told when it runs.</summary>
    public readonly struct TickInfo {

        public TickInfo(float delta, long tick, int skipped) {
            Delta = delta;
            Tick = tick;
            Skipped = skipped;
        }

        /// <summary>The global time covered: the delta of every tick (or frame) since the object last ran, so a slow tier loses no time. Scale it with <c>GameClock.DeltaFor</c> for an entity.</summary>
        public float Delta { get; }

        /// <summary>The fixed tick count (the frame count in the presentation phase).</summary>
        public long Tick { get; }

        /// <summary>How many ticks this run covers: 1 for an every-tick object.</summary>
        public int Skipped { get; }
    }

    /// <summary>Something the <see cref="TickService"/> runs. No Core controller has its own Update; they register here.</summary>
    public interface ITickable {
        void Tick(in TickInfo info);
    }

    /// <summary>Controls one registration: change its rate, or remove it. The default handle does nothing.</summary>
    public readonly struct TickHandle {

        private readonly TickService.Registration _registration;

        internal TickHandle(TickService.Registration registration) {
            _registration = registration;
        }

        public bool IsRegistered => _registration != null && _registration.Registered;

        public TickRate Rate => _registration != null ? _registration.Rate : TickRate.Asleep;

        /// <summary>Changes the rate. Waking an asleep object puts it back in its phase's list; putting one to sleep takes it out.</summary>
        public void SetRate(TickRate rate) {
            if (_registration != null) _registration.Owner.SetRate(_registration, rate);
        }

        public void Unregister() {
            if (_registration != null) _registration.Owner.Unregister(_registration);
        }
    }

    /// <summary>
    /// Runs the gameplay phases on the fixed tick and the presentation phase every frame, in a fixed order, for any
    /// number of registered objects (a Core controller has no Update of its own). An object registers for one phase with a
    /// <see cref="TickRate"/> and, if it has an owner id, a stagger offset derived from it with <see cref="StableHash"/>, so the
    /// spread is the same on every run. Whoever hosts the game loop calls <see cref="RunFixedTick"/> from <c>FixedUpdate</c>
    /// and <see cref="RunFrame"/> from <c>Update</c>. Registering or unregistering from inside a tick is allowed and takes
    /// effect after the phase. A tickable that throws is logged and the rest still run. Not thread safe.
    /// </summary>
    public sealed class TickService {

        private const int PhaseCount = 6;

        internal sealed class Registration {
            public TickService Owner;
            public ITickable Tickable;
            public TickPhase Phase;
            public TickRate Rate;
            public ulong Seed;
            public long Order;
            public long LastRun;
            public bool Registered;
            public bool InList;
        }

        private readonly GameClock _clock;
        private readonly List<Registration>[] _lists = new List<Registration>[PhaseCount];
        private readonly List<Registration> _pendingAdds = new List<Registration>();
        private long _nextOrder;
        private bool _running;
        private bool _needsCompact;

        public TickService(GameClock clock) {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            for (var i = 0; i < PhaseCount; i++) _lists[i] = new List<Registration>();
        }

        /// <summary>How many objects are in a phase's list. Asleep objects are not counted: they cost nothing.</summary>
        public int ActiveCount(TickPhase phase) {
            var count = 0;
            foreach (var registration in _lists[(int)phase]) {
                if (Wanted(registration)) count++;
            }
            return count;
        }

        // Registered and not asleep: the objects that belong in a phase's list.
        private static bool Wanted(Registration registration) {
            return registration.Registered && !registration.Rate.IsAsleep;
        }

        /// <summary>
        /// Registers an object for a phase. <paramref name="owner"/> is the entity id that fixes the stagger offset (leave it
        /// blank for no offset). Ending <paramref name="lifetime"/> unregisters it.
        /// </summary>
        public TickHandle Register(ITickable tickable, TickPhase phase, TickRate rate, UniqueId owner = default, Lifetime lifetime = null) {
            if (tickable == null) throw new ArgumentNullException(nameof(tickable));
            var registration = new Registration {
                Owner = this, Tickable = tickable, Phase = phase, Rate = rate, Order = _nextOrder++,
                Seed = owner.IsValid ? StableHash.Combine(StableHash.Empty, owner.Hash) : 0UL,
                Registered = true,
            };
            registration.LastRun = Now(phase);
            if (Wanted(registration)) AddToList(registration);
            if (lifetime != null) lifetime.OnEnd(() => Unregister(registration));
            return new TickHandle(registration);
        }

        /// <summary>Runs the fixed-tick phases (input latch, brains, states, movement, late) once, after counting the tick.</summary>
        public void RunFixedTick() {
            _clock.AdvanceTick();
            for (var phase = TickPhase.InputLatch; phase < TickPhase.Presentation; phase++) Run(phase, _clock.TickCount, _clock.FixedDelta);
        }

        /// <summary>Counts the frame and runs the presentation phase.</summary>
        public void RunFrame() {
            _clock.AdvanceFrame();
            Run(TickPhase.Presentation, _clock.FrameCount, _clock.Delta);
        }

        private long Now(TickPhase phase) {
            return phase == TickPhase.Presentation ? _clock.FrameCount : _clock.TickCount;
        }

        private void Run(TickPhase phase, long now, float baseDelta) {
            var list = _lists[(int)phase];
            _running = true;
            try {
                for (var i = 0; i < list.Count; i++) {
                    var registration = list[i];
                    if (!Wanted(registration) || !IsDue(registration, now)) continue;

                    var skipped = (int)(now - registration.LastRun);
                    registration.LastRun = now;
                    try {
                        registration.Tickable.Tick(new TickInfo(baseDelta * skipped, now, skipped));
                    } catch (Exception e) {
                        Diagnostics.FailureHook.Exception(e);
                    }
                }
            } finally {
                _running = false;
            }
            Settle();
        }

        private static bool IsDue(Registration registration, long now) {
            var every = registration.Rate.Every;
            if (every <= 1) return true;
            var offset = (long)(registration.Seed % (ulong)every);
            return (now + offset) % every == 0;
        }

        // Changes made during a phase are applied once it has finished, so no list is edited while it is walked.
        private void Settle() {
            if (_needsCompact) {
                foreach (var list in _lists) list.RemoveAll(RemoveIfUnwanted);
                _needsCompact = false;
            }
            for (var i = 0; i < _pendingAdds.Count; i++) {
                var registration = _pendingAdds[i];
                if (Wanted(registration) && !registration.InList) InsertSorted(registration);
            }
            _pendingAdds.Clear();
        }

        private static bool RemoveIfUnwanted(Registration registration) {
            if (Wanted(registration)) return false;
            registration.InList = false;
            return true;
        }

        private void AddToList(Registration registration) {
            if (registration.InList) return;
            if (_running) _pendingAdds.Add(registration);
            else InsertSorted(registration);
        }

        private void InsertSorted(Registration registration) {
            var list = _lists[(int)registration.Phase];
            var at = list.Count;
            while (at > 0 && list[at - 1].Order > registration.Order) at--;
            list.Insert(at, registration);
            registration.InList = true;
        }

        private void RemoveFromList(Registration registration) {
            if (!registration.InList) return;
            if (_running) {
                _needsCompact = true;
            } else {
                _lists[(int)registration.Phase].Remove(registration);
                registration.InList = false;
            }
        }

        internal void SetRate(Registration registration, TickRate rate) {
            if (!registration.Registered) return;
            var wasAsleep = registration.Rate.IsAsleep;
            registration.Rate = rate;
            if (rate.IsAsleep) {
                RemoveFromList(registration);
            } else if (wasAsleep) {
                registration.LastRun = Now(registration.Phase);
                AddToList(registration);
            }
        }

        internal void Unregister(Registration registration) {
            if (!registration.Registered) return;
            registration.Registered = false;
            RemoveFromList(registration);
        }
    }
}
