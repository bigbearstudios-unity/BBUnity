using System;
using System.Collections.Generic;

namespace BBUnity.Movement {

    /// <summary>The order of a movement step: platforms move first, then the bodies, then anything that corrects the result.</summary>
    public enum MovementStage {
        Platforms,
        Entities,
        Resolve
    }

    /// <summary>Something the movement service steps each fixed tick.</summary>
    public interface IMover {
        /// <summary>One fixed step. <paramref name="delta"/> is the global fixed delta; scale it by the entity's own time.</summary>
        void StepMovement(float delta);
    }

    /// <summary>
    /// The one fixed-step loop for movement (<c>Game.Session.Movement</c>). It ticks in <see cref="TickPhase.Movement"/>, after input has
    /// latched and states have decided, and runs the stages in order, so a rider and its platform always agree and the order is the same
    /// every run.
    /// </summary>
    public sealed class MovementService : ITickable {

        private const int StageCount = 3;

        private readonly List<IMover>[] _stages = new List<IMover>[StageCount];
        private readonly List<IMover> _stepping = new List<IMover>();

        public MovementService(TickService ticks, Lifetime lifetime) {
            if (ticks == null) throw new ArgumentNullException(nameof(ticks));
            for (var i = 0; i < StageCount; i++) _stages[i] = new List<IMover>();
            ticks.Register(this, TickPhase.Movement, TickRate.EveryTick, default, lifetime);
        }

        public void Register(IMover mover, MovementStage stage = MovementStage.Entities) {
            if (mover == null) throw new ArgumentNullException(nameof(mover));
            var list = _stages[(int)stage];
            if (!list.Contains(mover)) list.Add(mover);
        }

        public void Unregister(IMover mover) {
            for (var i = 0; i < StageCount; i++) _stages[i].Remove(mover);
        }

        public void Tick(in TickInfo info) {
            for (var stage = 0; stage < StageCount; stage++) {
                // A copy, so a mover can leave (or another arrive) during the step.
                _stepping.Clear();
                _stepping.AddRange(_stages[stage]);
                for (var i = 0; i < _stepping.Count; i++) {
                    if (!_stages[stage].Contains(_stepping[i])) continue;
                    try {
                        _stepping[i].StepMovement(info.Delta);
                    } catch (Exception e) {
                        Diagnostics.FailureHook.Exception(e);
                    }
                }
            }
        }
    }
}
