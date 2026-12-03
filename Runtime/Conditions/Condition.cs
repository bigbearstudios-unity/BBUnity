using System;
using System.Collections.Generic;
using BBUnity.Localization;
using UnityEngine;

namespace BBUnity.Conditions {

    /// <summary>The answer of a condition: it holds, or it does not and says why (text the UI can show).</summary>
    public readonly struct ConditionResult {

        private ConditionResult(bool passed, LocalizedText whyNot) {
            Passed = passed;
            WhyNot = whyNot;
        }

        public bool Passed { get; }

        /// <summary>Why the condition failed. Empty when it passed or has nothing to say.</summary>
        public LocalizedText WhyNot { get; }

        public static ConditionResult Pass => new ConditionResult(true, default);

        public static ConditionResult Fail(LocalizedText whyNot = default) {
            return new ConditionResult(false, whyNot);
        }

        public static implicit operator bool(ConditionResult result) {
            return result.Passed;
        }
    }

    /// <summary>
    /// A yes/no question about the current situation: AI rules, shop offers, level-up gates, action requirements, interactions
    /// and quests all use it. A condition is a plain serializable class held in a <c>[SerializeReference]</c> list; the editor
    /// offers the concrete types through the type index. System-specific conditions subclass it in their own area.
    /// A condition that asks about a published event is an <see cref="EventCondition"/> instead.
    /// </summary>
    [ExtensionPoint, Serializable]
    public abstract class Condition {

        public abstract ConditionResult Evaluate(ConditionContext context);
    }

    /// <summary>Passes when every condition passes. Fails with the first failing condition's reason. An empty list passes.</summary>
    [Serializable]
    public sealed class All : Condition {

        [SerializeReference] private List<Condition> _conditions = new List<Condition>();

        public All() { }

        public All(params Condition[] conditions) {
            _conditions = new List<Condition>(conditions);
        }

        public override ConditionResult Evaluate(ConditionContext context) {
            for (var i = 0; i < _conditions.Count; i++) {
                var result = _conditions[i].Evaluate(context);
                if (!result.Passed) return result;
            }
            return ConditionResult.Pass;
        }
    }

    /// <summary>Passes when any condition passes. Fails with the first reason when none does. An empty list fails.</summary>
    [Serializable]
    public sealed class Any : Condition {

        [SerializeReference] private List<Condition> _conditions = new List<Condition>();

        public Any() { }

        public Any(params Condition[] conditions) {
            _conditions = new List<Condition>(conditions);
        }

        public override ConditionResult Evaluate(ConditionContext context) {
            var first = default(ConditionResult);
            for (var i = 0; i < _conditions.Count; i++) {
                var result = _conditions[i].Evaluate(context);
                if (result.Passed) return result;
                if (i == 0) first = result;
            }
            return _conditions.Count == 0 ? ConditionResult.Fail() : first;
        }
    }

    /// <summary>Passes when the condition fails, and fails when it passes. It has no reason to give.</summary>
    [Serializable]
    public sealed class Not : Condition {

        [SerializeReference] private Condition _condition;

        public Not() { }

        public Not(Condition condition) {
            _condition = condition;
        }

        public override ConditionResult Evaluate(ConditionContext context) {
            return _condition == null || !_condition.Evaluate(context).Passed ? ConditionResult.Pass : ConditionResult.Fail();
        }
    }

    /// <summary>
    /// Passes with the given probability, rolled on a named seeded stream (never <c>UnityEngine.Random</c>), so a replay
    /// repeats it. With no random service in the context it fails.
    /// </summary>
    [Serializable]
    public sealed class Chance : Condition {

        [SerializeField, Range(0f, 1f)] private float _probability = 0.5f;
        [SerializeField] private string _stream = "Combat";

        public Chance() { }

        public Chance(float probability, string stream = "Combat") {
            _probability = probability;
            _stream = stream;
        }

        public override ConditionResult Evaluate(ConditionContext context) {
            if (context == null || context.Random == null) return ConditionResult.Fail();
            return context.Random.Stream(_stream).Chance(_probability) ? ConditionResult.Pass : ConditionResult.Fail();
        }
    }
}
