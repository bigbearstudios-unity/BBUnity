using System;
using BBUnity.Content;
using BBUnity.Entities;
using UnityEngine;

namespace BBUnity.Combat.Delivery {

    /// <summary>
    /// A continuous ray from the mount's spawn point that follows the entity and hits again on an interval (a flamethrower, a mining beam, a drain),
    /// until its duration runs out, it is stopped (<see cref="CombatActionController.StopDeliveries"/>) or its owner goes. It can swing toward the
    /// aim at a turn rate. The beam effect is stretched along it each tick; the logic never reads it.
    /// </summary>
    [Serializable]
    public sealed class BeamDelivery : ActionDelivery {

        [SerializeField, Min(0f), Tooltip("Seconds it lasts. 0 lasts until it is stopped.")] private float _duration = 2f;
        [SerializeField, Min(0f), Tooltip("Seconds between hits on what it touches. 0 hits every step.")] private float _tickInterval = 0.25f;
        [SerializeField, Min(0.1f)] private float _range = 8f;
        [SerializeField, Min(0f), Tooltip("0 is a line; more sweeps a circle of this radius (the beam's width).")] private float _radius;
        [SerializeField, Min(0), Tooltip("Receivers it passes through after the first. 0 stops on the first.")] private int _pierce;
        [SerializeField] private Falloff _falloff = new Falloff();
        [SerializeField, Min(0f), Tooltip("Degrees per second it turns toward the aim. 0 snaps to it.")] private float _turnRateDegrees;
        [SerializeField] private LayerMask _layers = ~0;
        [SerializeField] private bool _includeTriggers = true;
        [SerializeField, Tooltip("An effect one unit long along its right, stretched from the muzzle to the end point while the beam is on.")] private AssetRef<GameObject> _beamEffect;

        public BeamDelivery() { }

        public float Duration => _duration;
        public float TickInterval => _tickInterval;
        public float Range => _range;
        public float Radius => _radius;
        public int Pierce => _pierce;
        public Falloff Falloff => _falloff;
        public float TurnRateDegrees => _turnRateDegrees;
        public LayerMask Layers => _layers;
        public bool IncludeTriggers => _includeTriggers;

        protected override void Begin(in DeliveryContext context) {
            if (!Game.HasSession) return;
            // One beam of an action at a time: using it again restarts it.
            context.Controller.StopDeliveries(context.Action);

            GameObject effect = null;
            GameObject prefab;
            if (_beamEffect.HasValue && DeliveryContent.TryLoad(_beamEffect, out prefab)) {
                var from = (Vector2)context.Origin.position;
                effect = DeliveryVisuals.Segment(context.Controller, "Beam " + prefab.name, prefab, from, from + (Vector2)context.Aim * 0.01f);
            }

            var run = new BeamRun(this, Game.Session, context, effect);
            run.Begin();
        }
    }

    /// <summary>One beam switched on: a tickable that follows its origin, traces on its interval and ends itself.</summary>
    public sealed class BeamRun : ITickable, IDeliveryRun {

        private readonly BeamDelivery _beam;
        private readonly GameSession _session;
        private readonly CombatActionController _controller;
        private readonly CombatActionDefinition _action;
        private readonly Transform _origin;
        private readonly EntityModel _model;
        private readonly DeliveryContacts _contacts;
        private readonly GameObject _effect;
        private readonly SpatialHit[] _buffer = new SpatialHit[DeliveryBuffers.Size];
        private TickHandle _handle;
        private float _age;
        private float _sinceHit;
        private float _heading;
        private Vector2 _end;
        // Between hit pulses the beam keeps the length of the last trace, turned with the muzzle.
        private float _length = 0.01f;

        public BeamRun(BeamDelivery beam, GameSession session, in DeliveryContext context, GameObject effect) {
            _beam = beam;
            _session = session;
            _controller = context.Controller;
            _action = context.Action;
            _origin = context.Origin;
            _model = context.Controller.Model;
            _contacts = new DeliveryContacts(_model, context.Controller.CreateHit(context.Action));
            _effect = effect;
            _heading = Angle(context.Aim);
            _sinceHit = beam.TickInterval; // the first hit is at once
        }

        public CombatActionDefinition Action => _action;

        public bool IsRunning { get; private set; }

        /// <summary>The point the beam reaches as of its last trace.</summary>
        public Vector2 End => _end;

        public void Begin() {
            IsRunning = true;
            _end = (Vector2)_origin.position;
            _controller.Track(this);
            _handle = _session.Ticks.Register(this, TickPhase.Movement, TickRate.EveryTick, default, _session.Lifetime);
            Game.Events.Publish(new BeamStarted(_model != null ? _model.Id : default, _action.Id));
            Trace(true);
        }

        public void Tick(in TickInfo info) {
            if (!IsRunning) return;
            if (_controller == null || _origin == null) { Stop(); return; }

            _age += info.Delta;
            if (_beam.Duration > 0f && _age >= _beam.Duration) { Stop(); return; }

            var aim = Angle(new Vector2(_controller.transform.localScale.x < 0f ? -1f : 1f, 0f));
            _heading = _beam.TurnRateDegrees > 0f ? Mathf.MoveTowardsAngle(_heading, aim, _beam.TurnRateDegrees * info.Delta) : aim;

            _sinceHit += info.Delta;
            var due = _sinceHit >= _beam.TickInterval;
            if (due) _sinceHit = _beam.TickInterval > 0f ? _sinceHit - _beam.TickInterval : 0f;
            Trace(due);
        }

        public void Stop() {
            if (!IsRunning) return;
            IsRunning = false;
            _handle.Unregister();
            DeliveryVisuals.Release(_effect);
            if (_controller != null) _controller.Untrack(this);
            Game.Events.Publish(new BeamEnded(_model != null ? _model.Id : default, _action.Id));
        }

        // The ray runs every step so the drawn beam stops at walls; hits land only on the interval.
        private void Trace(bool land) {
            var from = (Vector2)_origin.position;
            var direction = new Vector2(Mathf.Cos(_heading * Mathf.Deg2Rad), Mathf.Sin(_heading * Mathf.Deg2Rad));
            var filter = new QueryFilter(_beam.Layers, _beam.IncludeTriggers, _controller.gameObject);

            if (land) {
                _contacts.Reset();
                var result = RayTrace.Run(_session.Spatial, from, direction, _beam.Range, _beam.Radius, filter, _buffer, _contacts, _beam.Pierce, _beam.Falloff);
                _length = result.Distance;
                _end = result.End;
            } else {
                _end = from + direction * _length;
            }
            if (_effect != null) DeliveryVisuals.PoseSegment(_effect, from, _end);
        }

        private static float Angle(Vector2 v) {
            return Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
        }
    }
}
