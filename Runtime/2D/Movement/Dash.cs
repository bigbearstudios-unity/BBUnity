using System;
using System.ComponentModel;
using UnityEngine;

namespace BBUnity.Movement {

    /// <summary>Where a dash may start. Walking off a ledge still counts as the ground while a jump from there would.</summary>
    public enum DashUse {
        GroundAndAir,
        GroundOnly,
        AirOnly
    }

    /// <summary>
    /// A burst of horizontal speed (a dash, a roll, a dodge): it starts at one speed and slows toward another. It lasts its duration, or,
    /// with none, until whoever started it stops it (an animation ending).
    /// </summary>
    [Serializable, DisplayName("Dash")]
    public sealed class Dash : MovementAbilityDefinition {

        [Header("Speed")]
        [SerializeField, Min(0f)] private float _startSpeed = 20f;
        [SerializeField, Min(0f)] private float _endSpeed = 8f;
        [SerializeField, Min(0f), Tooltip("How fast the speed falls from the start speed to the end speed, per second.")]
        private float _deceleration = 30f;

        [Header("Length")]
        [SerializeField, Min(0), Tooltip("0 lasts until it is stopped.")]
        private int _durationMilliseconds;
        [SerializeField, Min(0), Tooltip("With no duration: how long level generation assumes it lasts.")]
        private int _reachMilliseconds = 300;

        [Header("Rules")]
        [SerializeField] private DashUse _use = DashUse.GroundAndAir;
        [SerializeField, Tooltip("The body neither rises nor falls while dashing.")]
        private bool _holdHeight;
        [SerializeField, Range(0f, 1f), Tooltip("The share of the dash's speed kept when it ends.")]
        private float _endMomentum = 1f;

        public Dash() { }

        public Dash(float startSpeed, float endSpeed, float deceleration, int durationMilliseconds = 0, DashUse use = DashUse.GroundAndAir,
                bool holdHeight = false, float endMomentum = 1f) {
            _startSpeed = startSpeed;
            _endSpeed = endSpeed;
            _deceleration = deceleration;
            _durationMilliseconds = durationMilliseconds;
            _use = use;
            _holdHeight = holdHeight;
            _endMomentum = Mathf.Clamp01(endMomentum);
        }

        public float StartSpeed => _startSpeed;
        public float EndSpeed => _endSpeed;
        public float Deceleration => _deceleration;
        public int DurationMilliseconds => _durationMilliseconds;
        public DashUse Use => _use;
        public bool HoldHeight => _holdHeight;
        public float EndMomentum => _endMomentum;

        /// <summary>The length level generation plans with, in seconds.</summary>
        public float ReachSeconds => (_durationMilliseconds > 0 ? _durationMilliseconds : _reachMilliseconds) / 1000f;

        /// <summary>How far the dash carries the body in <see cref="ReachSeconds"/>, in world units, with nothing in the way.</summary>
        public float ReachDistance {
            get {
                float seconds = ReachSeconds;
                float slowing = _deceleration > 0f ? Mathf.Max(0f, _startSpeed - _endSpeed) / _deceleration : 0f;
                float first = Mathf.Min(seconds, slowing);
                float distance = _startSpeed * first - 0.5f * _deceleration * first * first;
                float rest = _deceleration > 0f ? _endSpeed : _startSpeed;
                return distance + rest * (seconds - first);
            }
        }

        public override bool CanStartFrom(bool grounded) {
            return _use == DashUse.GroundAndAir || (_use == DashUse.GroundOnly) == grounded;
        }

        public override MovementAbility CreateRun(Vector2 direction) {
            return new DashRun(this, direction.x < 0f ? -1f : 1f);
        }
    }

    /// <summary>One dash.</summary>
    public sealed class DashRun : MovementAbility {

        private readonly Dash _dash;
        private readonly float _direction;
        private float _speed;
        private float _elapsed;

        public DashRun(Dash dash, float direction) {
            _dash = dash;
            _direction = direction;
            _speed = dash.StartSpeed;
        }

        public override float EndMomentum => _dash.EndMomentum;

        public override AbilityStep Step(float delta) {
            var step = new AbilityStep {
                OwnsHorizontal = true,
                OwnsVertical = _dash.HoldHeight,
                Velocity = new Vector2(_speed * _direction, 0f)
            };

            _speed = Mathf.MoveTowards(_speed, _dash.EndSpeed, _dash.Deceleration * delta);
            _elapsed += delta;
            step.Ended = _dash.DurationMilliseconds > 0 && _elapsed * 1000f >= _dash.DurationMilliseconds - 0.01f;
            return step;
        }
    }
}
