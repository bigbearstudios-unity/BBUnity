using System;
using BBUnity.Content;
using UnityEngine;

namespace BBUnity.Combat.Delivery {

    /// <summary>
    /// An instant ray from the mount's spawn point along the aim (a rifle shot, a sniper, a laser pointer): resolved in the same step the action is
    /// used, nearest contact first, ending on the world or after the pierce count, with the damage cut by a falloff over the range. A tracer effect is
    /// stretched along it; the logic never reads the tracer.
    /// </summary>
    [Serializable]
    public sealed class HitscanDelivery : ActionDelivery {

        [SerializeField, Min(0.1f), Tooltip("The furthest it reaches, in units.")] private float _range = 20f;
        [SerializeField, Min(0f), Tooltip("0 is a line; more sweeps a circle of this radius.")] private float _radius;
        [SerializeField, Min(0), Tooltip("Receivers it passes through after the first. 0 stops on the first.")] private int _pierce;
        [SerializeField] private Falloff _falloff = new Falloff();
        [SerializeField, Min(0f), Tooltip("A random wobble to the aim, up to this many degrees either way (from the combat random stream).")] private float _spreadDegrees;
        [SerializeField, Tooltip("What it can touch: the hurtboxes and what stops it.")] private LayerMask _layers = ~0;
        [SerializeField] private bool _includeTriggers = true;
        [SerializeField, Tooltip("An effect one unit long along its right, stretched from the muzzle to the end point.")] private AssetRef<GameObject> _tracer;

        public HitscanDelivery() { }

        public float Range => _range;
        public float Radius => _radius;
        public int Pierce => _pierce;
        public Falloff Falloff => _falloff;

        protected override void Begin(in DeliveryContext context) {
            if (!Game.HasSession) return;
            var session = Game.Session;

            var aim = (Vector2)context.Aim;
            if (_spreadDegrees > 0f) {
                var angle = session.Random.Stream("combat").Range(-_spreadDegrees, _spreadDegrees);
                aim = Quaternion.Euler(0f, 0f, angle) * aim;
            }

            var from = (Vector2)context.Origin.position;
            var model = context.Controller.Model;
            var contacts = new DeliveryContacts(model, context.Controller.CreateHit(context.Action));
            var filter = new QueryFilter(_layers, _includeTriggers, context.Controller.gameObject);

            var buffer = DeliveryBuffers.Rent();
            TraceResult result;
            try {
                result = RayTrace.Run(session.Spatial, from, aim, _range, _radius, filter, buffer, contacts, _pierce, _falloff);
            } finally {
                DeliveryBuffers.Return(buffer);
            }

            GameObject prefab;
            if (_tracer.HasValue && DeliveryContent.TryLoad(_tracer, out prefab)) {
                DeliveryVisuals.Segment(context.Controller, "Tracer " + prefab.name, prefab, from, result.End);
            }

            Game.Events.Publish(new HitscanFired(model != null ? model.Id : default, context.Action.Id, from, result.End, result.Landed));
        }
    }
}
