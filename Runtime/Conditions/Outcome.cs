using System;
using System.Collections.Generic;
using BBUnity.Localization;
using UnityEngine;

namespace BBUnity.Conditions {

    /// <summary>
    /// The "do something" counterpart of <see cref="Condition"/>: on-hit effects, death rewards, threshold effects, encounter
    /// steps, interaction options and signal receivers all hold lists of these. A plain serializable class in a
    /// <c>[SerializeReference]</c> list; a system's own outcomes live in that system's namespace.
    /// </summary>
    [ExtensionPoint, Serializable]
    public abstract class Outcome {

        /// <summary>Does the thing, at once. A timed outcome (<see cref="Delay"/>) does nothing here and acts through <see cref="Run"/>.</summary>
        public abstract void Execute(OutcomeContext context);

        /// <summary>
        /// The values a tooltip placeholder needs ("Deal {amount} {kind} damage"). It must not execute anything or change any
        /// state. An outcome that cannot describe itself returns an empty set.
        /// </summary>
        public virtual TextArguments Describe(OutcomeContext context) {
            return default;
        }

        /// <summary>
        /// How an <see cref="OutcomeRunner"/> carries the outcome out. The default executes it and moves on. A flow
        /// outcome overrides this to wait, to run a list inline, or to choose one outcome.
        /// </summary>
        public virtual void Run(OutcomeRun run, OutcomeContext context) {
            Execute(context);
        }
    }

    /// <summary>Waits for a number of seconds of game time (so it stands still while the game is paused) before the list continues.</summary>
    [Serializable]
    public sealed class Delay : Outcome {

        [SerializeField, Min(0f)] private float _seconds = 1f;

        public Delay() { }

        public Delay(float seconds) {
            _seconds = seconds;
        }

        public float Seconds => _seconds;

        public override void Execute(OutcomeContext context) { }

        public override void Run(OutcomeRun run, OutcomeContext context) {
            run.WaitFor(_seconds);
        }
    }

    /// <summary>Runs its outcomes in order. A <see cref="Delay"/> inside it holds back the rest of the sequence and the list after it.</summary>
    [Serializable]
    public sealed class Sequence : Outcome {

        [SerializeReference] private List<Outcome> _steps = new List<Outcome>();

        public Sequence() { }

        public Sequence(params Outcome[] steps) {
            _steps = new List<Outcome>(steps);
        }

        public IReadOnlyList<Outcome> Steps => _steps;

        public override void Execute(OutcomeContext context) {
            for (var i = 0; i < _steps.Count; i++) _steps[i].Execute(context);
        }

        public override void Run(OutcomeRun run, OutcomeContext context) {
            run.PushList(_steps);
        }
    }

    /// <summary>
    /// Runs one outcome chosen by weight. The choice comes from the seeded random service: a named stream, or, when keyed,
    /// a roll that depends only on the world seed and the source id, so the same source always chooses the same outcome.
    /// </summary>
    [Serializable]
    public sealed class RandomChoice : Outcome {

        [Serializable]
        public struct Choice {
            [SerializeReference] public Outcome Outcome;
            [Min(0f)] public float Weight;
        }

        [SerializeField] private List<Choice> _choices = new List<Choice>();
        [SerializeField, Tooltip("Roll from the source id instead of a stream, so one source always makes the same choice.")] private bool _keyed;
        [SerializeField] private string _stream = "Combat";

        public RandomChoice() { }

        public RandomChoice(bool keyed, params Choice[] choices) {
            _keyed = keyed;
            _choices = new List<Choice>(choices);
        }

        public IReadOnlyList<Choice> Choices => _choices;

        /// <summary>The outcome the context's random service picks, or null if there is nothing to pick or no random service.</summary>
        public Outcome Pick(OutcomeContext context) {
            if (context == null || context.Random == null) return null;
            var total = 0f;
            for (var i = 0; i < _choices.Count; i++) total += _choices[i].Weight;
            if (total <= 0f) return null;

            var roll = (_keyed ? context.Random.RollFloat(context.Source.Hash, 0) : context.Random.Stream(_stream).NextFloat()) * total;
            for (var i = 0; i < _choices.Count; i++) {
                roll -= _choices[i].Weight;
                if (roll < 0f) return _choices[i].Outcome;
            }
            return _choices[_choices.Count - 1].Outcome;
        }

        public override void Execute(OutcomeContext context) {
            var picked = Pick(context);
            if (picked != null) picked.Execute(context);
        }

        public override void Run(OutcomeRun run, OutcomeContext context) {
            var picked = Pick(context);
            if (picked != null) run.PushOne(picked);
        }
    }
}
