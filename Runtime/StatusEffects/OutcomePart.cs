using System;
using System.Collections.Generic;
using BBUnity.Combat;
using BBUnity.Combat.Reactions;
using BBUnity.Conditions;
using BBUnity.Entities;
using BBUnity.Support.Validation;
using UnityEngine;

namespace BBUnity.StatusEffects {

    /// <summary>When an <see cref="OutcomePart"/> runs.</summary>
    [Flags]
    public enum OutcomeWhen {
        None = 0,
        /// <summary>When the effect is applied.</summary>
        Applied = 1,
        /// <summary>Every interval while it lasts.</summary>
        Tick = 2,
        /// <summary>When it ends, for any reason (it ran out, was dispelled, or its entity went), so a bomb effect explodes when it ends.</summary>
        Removed = 4
    }

    /// <summary>
    /// Runs outcomes while a status effect lasts: when it is applied, every interval, and/or when it ends. A combat action is one of the outcomes
    /// (<see cref="PerformAction"/>): "when this ends, the entity explodes". The effect's entity is the outcome's target and the entity that applied it
    /// is its actor, so a drain can give what it took to whoever cast it. The outcomes run on the session's outcome runner under the effect's id, and
    /// stop if the entity's lifetime ends.
    /// </summary>
    [Serializable, System.ComponentModel.DisplayName("Outcome")]
    public sealed class OutcomePart : StatusEffectPart {

        private const int MaximumStepsPerTick = 100;

        [SerializeField] private OutcomeWhen _when = OutcomeWhen.Applied;
        [SerializeField, Min(0.01f), Tooltip("Seconds between runs when the part runs on a tick.")] private float _interval = 1f;
        [SerializeReference] private List<Outcome> _outcomes = new List<Outcome>();

        public OutcomePart() { }

        public OutcomePart(OutcomeWhen when, params Outcome[] outcomes) {
            _when = when;
            _outcomes = new List<Outcome>(outcomes);
        }

        public OutcomePart(float interval, params Outcome[] outcomes) {
            _when = OutcomeWhen.Tick;
            _interval = interval;
            _outcomes = new List<Outcome>(outcomes);
        }

        public OutcomeWhen When => _when;

        public float Interval => _interval;

        public IReadOnlyList<Outcome> Outcomes => _outcomes;

        public override void Validate(Composition.ItemValidationContext context, List<ValidationIssue> issues) {
            if (_outcomes.Count == 0 || _when == OutcomeWhen.None) issues.Add(ValidationIssue.Warning("An outcome part on '" + context.OwnerName + "' runs nothing.", context.Owner));
            if ((_when & OutcomeWhen.Tick) != 0 && _interval <= 0f) issues.Add(ValidationIssue.Error("An outcome part on '" + context.OwnerName + "' needs an interval above zero to run on a tick.", context.Owner));
        }

        protected override StatusEffectPartInstance Create(StatusEffectContext context) { return new Instance(context, this); }

        private sealed class Instance : StatusEffectPartInstance {

            private readonly OutcomePart _data;
            private float _elapsed;

            public Instance(StatusEffectContext context, OutcomePart data) : base(context) { _data = data; }

            public override void OnApplied() {
                if ((_data._when & OutcomeWhen.Applied) != 0) Run();
            }

            public override void OnTick(float delta) {
                if ((_data._when & OutcomeWhen.Tick) == 0 || _data._interval <= 0f) return;
                _elapsed += delta;
                var steps = 0;
                while (_elapsed >= _data._interval && steps < MaximumStepsPerTick) {
                    _elapsed -= _data._interval;
                    steps++;
                    Run();
                }
                if (steps == MaximumStepsPerTick) _elapsed = 0f;
            }

            public override void OnRemoved() {
                if ((_data._when & OutcomeWhen.Removed) != 0) Run();
            }

            private void Run() {
                if (_data._outcomes.Count == 0 || !Game.HasSession) return;

                var session = Game.Session;
                var entity = Context.Entity;
                var applier = Context.Applier.IsValid ? session.Identities.Find<EntityModel>(Context.Applier) : null;
                var context = new OutcomeContext {
                    Self = applier,
                    Target = entity,
                    Source = Context.Source,
                    Lifetime = entity.Lifetime,
                    Events = Game.Events,
                    Random = session.Random,
                    Clock = session.Clock,
                    Identities = session.Identities
                };
                HitOutcomes.RunnerFor(session).Start(_data._outcomes, context);
            }
        }
    }
}
