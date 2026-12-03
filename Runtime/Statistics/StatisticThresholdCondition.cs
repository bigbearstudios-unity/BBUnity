using System;
using System.Collections.Generic;
using BBUnity.Composition;
using BBUnity.Support.Validation;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>
    /// When a threshold fires. A condition is data (shared by every entity that uses the asset): its settings and what it asks
    /// of the game. What it remembers, and the looking itself, live in the <see cref="StatisticThresholdConditionInstance"/> made
    /// for each resource. A level condition (at minimum, below a fraction) holds and stops holding; an accumulating one fires
    /// each time it is reached. A new condition is a new subclass of this and a new subclass of the instance (or, for a
    /// condition that only asks "does it hold now?", an instance derived from <see cref="LevelConditionInstance"/>).
    /// </summary>
    [ExtensionPoint, Serializable]
    public abstract class StatisticThresholdCondition : DataItem<StatisticThresholdConditionInstance, ResourceStatistic> {

        /// <summary>True if the condition needs game time to pass to do its work (a window), so the entity must tick.</summary>
        public virtual bool NeedsTick => false;

        /// <summary>True for a condition that gathers change and fires when a total is reached (it has no "left"), so a reset releases what its reactions gave.</summary>
        public virtual bool IsAccumulating => false;
    }

    /// <summary>One condition looking at one resource: it holds the state the condition needs and says what happened.</summary>
    public abstract class StatisticThresholdConditionInstance {

        protected StatisticThresholdConditionInstance(ResourceStatistic resource) {
            Resource = resource ?? throw new ArgumentNullException(nameof(resource));
        }

        protected ResourceStatistic Resource { get; }

        /// <summary>
        /// Looks at the resource after a change (<paramref name="hasChange"/> true) or as time passes (a tick, with the change
        /// empty). Returns what happened.
        /// </summary>
        public abstract StatisticThresholdSignal Evaluate(in StatisticChange change, bool hasChange, float deltaTime);

        /// <summary>Forgets what an accumulating condition gathered. A level condition ends by itself when the resource moves, so the default does nothing.</summary>
        public virtual void Reset() { }
    }

    /// <summary>
    /// The instance of a condition about where the resource is right now: it is reached when it becomes true and left when it
    /// stops being true. Derive from it and write only the question (<see cref="Holds"/>); this class remembers whether it held, so
    /// it fires once each way. The condition's data class holds the settings and makes the instance in <c>Create</c>.
    /// </summary>
    public abstract class LevelConditionInstance : StatisticThresholdConditionInstance {

        private bool _held;

        protected LevelConditionInstance(ResourceStatistic resource) : base(resource) { }

        /// <summary>Whether the condition is true of the resource right now.</summary>
        protected abstract bool Holds();

        public sealed override StatisticThresholdSignal Evaluate(in StatisticChange change, bool hasChange, float deltaTime) {
            var now = Holds();
            if (now == _held) return StatisticThresholdSignal.None;
            _held = now;
            return now ? StatisticThresholdSignal.Reached : StatisticThresholdSignal.Left;
        }
    }

    /// <summary>The resource is at its minimum (Staggered at zero Poise, Dead at zero Health).</summary>
    [Serializable, System.ComponentModel.DisplayName("At Minimum")]
    public sealed class AtMinimum : StatisticThresholdCondition {

        protected override StatisticThresholdConditionInstance Create(ResourceStatistic resource) { return new Instance(resource); }

        private sealed class Instance : LevelConditionInstance {
            public Instance(ResourceStatistic resource) : base(resource) { }
            protected override bool Holds() { return Resource.IsAtMinimum; }
        }
    }

    /// <summary>The resource is at its maximum (full).</summary>
    [Serializable, System.ComponentModel.DisplayName("At Maximum")]
    public sealed class AtMaximum : StatisticThresholdCondition {

        protected override StatisticThresholdConditionInstance Create(ResourceStatistic resource) { return new Instance(resource); }

        private sealed class Instance : LevelConditionInstance {
            public Instance(ResourceStatistic resource) : base(resource) { }
            protected override bool Holds() { return Resource.IsAtMaximum; }
        }
    }

    /// <summary>The resource is below a fraction of its range (below 25% health).</summary>
    [Serializable, System.ComponentModel.DisplayName("Below Fraction")]
    public sealed class BelowFraction : StatisticThresholdCondition {

        [SerializeField, Range(0f, 1f), Tooltip("0.25 is a quarter of the way from minimum to maximum.")]
        private float _fraction = 0.25f;

        public BelowFraction() { }

        public BelowFraction(float fraction) { _fraction = fraction; }

        public float Fraction => _fraction;

        protected override StatisticThresholdConditionInstance Create(ResourceStatistic resource) { return new Instance(resource, _fraction); }

        private sealed class Instance : LevelConditionInstance {

            private readonly float _fraction;

            public Instance(ResourceStatistic resource, float fraction) : base(resource) { _fraction = fraction; }

            protected override bool Holds() { return Resource.Fraction < _fraction; }
        }
    }

    /// <summary>The resource is at or above a fraction of its range.</summary>
    [Serializable, System.ComponentModel.DisplayName("At Or Above Fraction")]
    public sealed class AboveFraction : StatisticThresholdCondition {

        [SerializeField, Range(0f, 1f)]
        private float _fraction = 0.75f;

        public AboveFraction() { }

        public AboveFraction(float fraction) { _fraction = fraction; }

        public float Fraction => _fraction;

        protected override StatisticThresholdConditionInstance Create(ResourceStatistic resource) { return new Instance(resource, _fraction); }

        private sealed class Instance : LevelConditionInstance {

            private readonly float _fraction;

            public Instance(ResourceStatistic resource, float fraction) : base(resource) { _fraction = fraction; }

            protected override bool Holds() { return Resource.Fraction >= _fraction; }
        }
    }

    /// <summary>How an <see cref="AccumulatedChange"/> measures its window.</summary>
    public enum AccumulationWindow {
        /// <summary>The window opens at the first counted change and, when it closes, everything gathered is forgotten.</summary>
        Fixed,
        /// <summary>Each change counts for the window's length after it is made: "the last 2 seconds", exactly.</summary>
        Sliding,
    }

    /// <summary>
    /// A total of change reached within a window: 100 damage within 2 seconds. It adds up the size of each change of the chosen
    /// kinds. In a <see cref="AccumulationWindow.Fixed"/> window (the default) the window opens at the first one and, when it
    /// closes, what was gathered is forgotten; in a <see cref="AccumulationWindow.Sliding"/> one each change expires on its own
    /// after the window's length. Reaching the amount fires it and starts again from nothing. A window of zero never closes, so
    /// it gathers until it fires (a flinch counter).
    /// </summary>
    [Serializable, System.ComponentModel.DisplayName("Accumulated Change")]
    public sealed class AccumulatedChange : StatisticThresholdCondition {

        [SerializeField, Tooltip("The total size of change that fires the threshold.")]
        private float _amount = 100f;

        [SerializeField, Tooltip("Seconds of game time from the first counted change before what was gathered is forgotten. Zero never forgets.")]
        private float _windowSeconds = 2f;

        [SerializeField, Tooltip("Which kinds of change count.")]
        private StatisticChangeKinds _kinds = StatisticChangeKinds.Damage;

        [SerializeField, Tooltip("Fixed: the window opens at the first change and everything is forgotten when it closes. Sliding: each change counts for the window's length after it is made.")]
        private AccumulationWindow _window = AccumulationWindow.Fixed;

        public AccumulatedChange() { }

        public AccumulatedChange(float amount, float windowSeconds, StatisticChangeKinds kinds = StatisticChangeKinds.Damage, AccumulationWindow window = AccumulationWindow.Fixed) {
            _amount = amount;
            _windowSeconds = windowSeconds;
            _kinds = kinds;
            _window = window;
        }

        public AccumulationWindow Window => _window;

        public float Amount => _amount;

        public float WindowSeconds => _windowSeconds;

        public StatisticChangeKinds Kinds => _kinds;

        public override bool NeedsTick => _windowSeconds > 0f;

        public override bool IsAccumulating => true;

        public override void Validate(ItemValidationContext context, List<ValidationIssue> issues) {
            if (_amount <= 0f) issues.Add(ValidationIssue.Warning("The accumulated change on '" + context.OwnerName + "' has an amount of " + _amount + ", so it fires on every change. Use an amount above zero.", context.Owner));
            if (_windowSeconds < 0f) issues.Add(ValidationIssue.Warning("The accumulated change on '" + context.OwnerName + "' has a negative window. Use zero for no window.", context.Owner));
        }

        protected override StatisticThresholdConditionInstance Create(ResourceStatistic resource) {
            return new Instance(this, resource);
        }

        // What has been gathered and when the window closes. One per resource, so entities sharing the asset never share a total.
        private sealed class Instance : StatisticThresholdConditionInstance {

            private readonly AccumulatedChange _data;

            // What the condition has gathered towards its amount.
            private float _accumulated;

            // Game seconds left before a fixed window closes and forgets what it gathered.
            private float _windowRemaining;

            // Game seconds this instance has been ticked for: the clock the sliding window's entries are dated by.
            private float _clock;

            // The sliding window's recent changes, oldest first from _head. They grow when needed and are reused, so a steady
            // fight allocates nothing once they have reached their working size.
            private float[] _times = new float[8];
            private float[] _sizes = new float[8];
            private int _head;
            private int _count;

            public Instance(AccumulatedChange data, ResourceStatistic resource) : base(resource) { _data = data; }

            public override void Reset() {
                _accumulated = 0f;
                _windowRemaining = 0f;
                _head = 0;
                _count = 0;
            }

            public override StatisticThresholdSignal Evaluate(in StatisticChange change, bool hasChange, float deltaTime) {
                if (_data._window == AccumulationWindow.Sliding) return EvaluateSliding(change, hasChange, deltaTime);

                if (deltaTime > 0f && _windowRemaining > 0f) {
                    _windowRemaining -= deltaTime;
                    if (_windowRemaining <= 0f) Reset();
                }

                if (!hasChange || (_data._kinds & (StatisticChangeKinds)(1 << (int)change.Kind)) == 0) return StatisticThresholdSignal.None;
                var size = Mathf.Abs(change.Delta);
                if (size <= 0f) return StatisticThresholdSignal.None;

                if (_accumulated <= 0f && _data._windowSeconds > 0f) _windowRemaining = _data._windowSeconds;
                _accumulated += size;
                if (_accumulated < _data._amount) return StatisticThresholdSignal.None;

                Reset();
                return StatisticThresholdSignal.Reached;
            }

            private StatisticThresholdSignal EvaluateSliding(in StatisticChange change, bool hasChange, float deltaTime) {
                if (deltaTime > 0f) _clock += deltaTime;
                if (_data._windowSeconds > 0f) Expire(_data._windowSeconds);

                if (!hasChange || (_data._kinds & (StatisticChangeKinds)(1 << (int)change.Kind)) == 0) return StatisticThresholdSignal.None;
                var size = Mathf.Abs(change.Delta);
                if (size <= 0f) return StatisticThresholdSignal.None;

                Record(size);
                if (_accumulated < _data._amount) return StatisticThresholdSignal.None;

                Reset();
                return StatisticThresholdSignal.Reached;
            }

            // Remembers a change of the given size made now, for a sliding window.
            private void Record(float size) {
                if (_head + _count == _times.Length) {
                    if (_head > 0) {
                        Array.Copy(_times, _head, _times, 0, _count);
                        Array.Copy(_sizes, _head, _sizes, 0, _count);
                        _head = 0;
                    } else {
                        Array.Resize(ref _times, _times.Length * 2);
                        Array.Resize(ref _sizes, _sizes.Length * 2);
                    }
                }
                _times[_head + _count] = _clock;
                _sizes[_head + _count] = size;
                _count++;
                _accumulated += size;
            }

            // Forgets the changes older than the window and keeps the total in step.
            private void Expire(float window) {
                while (_count > 0 && _clock - _times[_head] >= window) {
                    _accumulated -= _sizes[_head];
                    _head++;
                    _count--;
                }
                if (_count == 0) { _head = 0; _accumulated = 0f; }
            }
        }
    }
}
