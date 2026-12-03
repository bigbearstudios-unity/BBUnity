using System;
using BBUnity.Entities;
using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.Combat.Targeting {

    /// <summary>One entity a seeker could target, with the facts selectors rank by.</summary>
    public readonly struct TargetCandidate {

        public TargetCandidate(EntityModel model, Vector2 position, float distance, float angle, Relation relation) {
            Model = model;
            Position = position;
            Distance = distance;
            Angle = angle;
            Relation = relation;
        }

        public EntityModel Model { get; }

        public Vector2 Position { get; }

        /// <summary>From the seeker's origin.</summary>
        public float Distance { get; }

        /// <summary>Degrees between the seeker's aim and the way to the candidate, 0 to 180.</summary>
        public float Angle { get; }

        public Relation Relation { get; }
    }

    /// <summary>What a selector needs to know about the seeker. Plain data, so selection is testable with no scene.</summary>
    public sealed class TargetingContext {

        public EntityModel Self { get; set; }

        public Vector2 Origin { get; set; }

        /// <summary>The raw aim, a unit vector.</summary>
        public Vector2 Aim { get; set; } = Vector2.right;

        /// <summary>New targets are only picked within this distance.</summary>
        public float AcquireRange { get; set; } = float.PositiveInfinity;

        /// <summary>The combat random stream, for <c>RandomPick</c>.</summary>
        public RandomStream Random { get; set; }

        /// <summary>The entity's threat table, if it has one.</summary>
        public IThreatSource Threat { get; set; }

        /// <summary>Scales aim assist (0 off, 1 as authored): an accessibility setting.</summary>
        public float AssistScale { get; set; } = 1f;

        /// <summary>Degrees between the aim and the direction to a point, 0 to 180.</summary>
        public static float AngleBetween(Vector2 aim, Vector2 from, Vector2 to) {
            var along = to - from;
            if (along.sqrMagnitude < 1e-8f || aim.sqrMagnitude < 1e-8f) return 0f;
            return Mathf.Abs(Vector2.Angle(aim, along));
        }

        /// <summary>The order that breaks every tie: nearer, then by the entity's id, so the same inputs always pick the same one.</summary>
        public static bool Precedes(in TargetCandidate a, in TargetCandidate b) {
            if (Math.Abs(a.Distance - b.Distance) > 1e-4f) return a.Distance < b.Distance;
            return a.Model.Id.Hash < b.Model.Id.Hash;
        }
    }
}
