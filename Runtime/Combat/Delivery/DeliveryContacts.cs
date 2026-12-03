using System.Collections.Generic;
using BBUnity.Entities;
using UnityEngine;

namespace BBUnity.Combat.Delivery {

    /// <summary>
    /// What a ray, a beam or an area makes of what it finds: a hurtbox is a receiver, anything else is the world, and each receiver is hit once
    /// until <see cref="Reset"/> (a beam resets on each pulse). Hits land through <see cref="HitLanding"/>, so the team rules apply as to a swing.
    /// Plain logic over one use's hit; the delivery sets <see cref="Scale"/> (falloff) before each landing.
    /// </summary>
    public sealed class DeliveryContacts : IProjectileContacts {

        private readonly EntityModel _attacker;
        private readonly HitInfo _hit;
        private readonly HashSet<GameObject> _touched = new HashSet<GameObject>();

        public DeliveryContacts(EntityModel attacker, HitInfo hit) {
            _attacker = attacker;
            _hit = hit;
        }

        /// <summary>The share of the damage the next hit does (a distance falloff, cover). 1 is all of it.</summary>
        public float Scale { get; set; } = 1f;

        /// <summary>Where hits are said to land instead of the contact point: an explosion's centre, so a knockback goes away from it.</summary>
        public Vector3? PointOverride { get; set; }

        /// <summary>A ray never hits its own firer. An area that can (an explosion the firer stands in) turns this off and leaves it to the team rules.</summary>
        public bool IgnoreOwner { get; set; } = true;

        /// <summary>The receivers hit since the last <see cref="Reset"/>.</summary>
        public int Landed { get; private set; }

        /// <summary>The model of each receiver that took a hit since the last <see cref="Reset"/> (data-only receivers have none and are skipped).</summary>
        public List<EntityModel> Struck { get; } = new List<EntityModel>();

        public void Reset() {
            _touched.Clear();
            Struck.Clear();
            Landed = 0;
        }

        public ContactKind Classify(in SpatialHit hit) {
            var receiver = hit.Receiver != null ? hit.Receiver.GetComponentInParent<CombatActionReceiver>() : null;
            if (receiver == null) return ContactKind.Surface;
            if (_touched.Contains(receiver.gameObject)) return ContactKind.Ignore;
            if (IgnoreOwner && _attacker != null && receiver.Model == _attacker) return ContactKind.Ignore;
            return ContactKind.Receiver;
        }

        public bool Land(in SpatialHit hit) {
            var receiver = hit.Receiver.GetComponentInParent<CombatActionReceiver>();
            _touched.Add(receiver.gameObject);

            var point = PointOverride ?? hit.Point;
            var landed = HitLanding.TryLand(_attacker, receiver, _hit.WithDamageScale(Scale), point);
            if (landed) {
                Landed++;
                if (receiver.Model != null) Struck.Add(receiver.Model);
            }
            return landed;
        }
    }
}
