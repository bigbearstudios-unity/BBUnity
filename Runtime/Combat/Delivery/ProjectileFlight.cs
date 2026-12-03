using UnityEngine;

namespace BBUnity.Combat.Delivery {

    /// <summary>What a swept contact is to a projectile.</summary>
    public enum ContactKind {
        /// <summary>Not a contact at all: the firer's own body, a receiver already hit.</summary>
        Ignore,
        /// <summary>A hurtbox: the projectile tries to land a hit on it.</summary>
        Receiver,
        /// <summary>The world: it bounces, sticks or ends.</summary>
        Surface
    }

    /// <summary>What a flight asks about its contacts. The scene's <see cref="ProjectileBody"/> answers; a test answers from a list.</summary>
    public interface IProjectileContacts {

        ContactKind Classify(in SpatialHit hit);

        /// <summary>Lands a hit on a receiver. False when the rules refused it: the projectile passes through and the receiver does not count against its pierce.</summary>
        bool Land(in SpatialHit hit);
    }

    /// <summary>Where a homing flight is heading: the projectile's body says, as the target moves.</summary>
    public interface IProjectileSeeker {
        /// <summary>The point to turn toward, or false when it has no target now.</summary>
        bool TryGetPoint(out Vector2 point);
    }

    /// <summary>Why a flight ended.</summary>
    public enum ProjectileEnd {
        None,
        Lifetime,
        Range,
        /// <summary>It landed on a receiver and had no pierce left.</summary>
        Struck,
        /// <summary>It ended against a surface.</summary>
        Surface
    }

    /// <summary>
    /// One projectile's path as plain logic: speed, acceleration, gravity, drag and the sideways motion, swept each step against the world
    /// through <see cref="ISpatialQuery"/> (so a fast one never skips a thin wall), with pierce, bounce and stick. It knows nothing of scene
    /// objects: <see cref="IProjectileContacts"/> says what a contact is. Same inputs, same path.
    /// </summary>
    public sealed class ProjectileFlight {

        private readonly ProjectileDefinition _definition;
        private Vector2 _velocity;
        private float _stuckAt;
        private float _lateral;

        public ProjectileFlight(ProjectileDefinition definition, Vector2 position, Vector2 heading) {
            _definition = definition;
            Position = position;
            Heading = heading.sqrMagnitude > 0f ? heading.normalized : Vector2.right;
            _velocity = Heading * definition.Speed;
            BouncesLeft = definition.Bounces;
        }

        public Vector2 Position { get; private set; }

        /// <summary>The way it is going (a unit vector; its last way once it has stopped).</summary>
        public Vector2 Heading { get; private set; } = Vector2.right;

        public float Age { get; private set; }

        public float Travelled { get; private set; }

        public int Landed { get; private set; }

        public int BouncesLeft { get; private set; }

        public bool Stuck { get; private set; }

        public ProjectileEnd End { get; private set; }

        public bool IsFinished => End != ProjectileEnd.None;

        /// <summary>Who tells a homing flight where to go. With none (or a definition that does not home) the path is not steered.</summary>
        public IProjectileSeeker Seeker { get; set; }

        public void Step(float delta, ISpatialQuery spatial, in QueryFilter filter, SpatialHit[] buffer, IProjectileContacts contacts) {
            if (IsFinished || delta <= 0f) return;

            Age += delta;
            if (Stuck) {
                if (Age - _stuckAt >= _definition.StickSeconds) End = ProjectileEnd.Lifetime;
                return;
            }
            if (_definition.Lifetime > 0f && Age >= _definition.Lifetime) { End = ProjectileEnd.Lifetime; return; }

            var displacement = Integrate(delta);
            var length = displacement.magnitude;
            var rangeEnds = false;
            if (_definition.MaximumRange > 0f && Travelled + length >= _definition.MaximumRange) {
                length = Mathf.Max(0f, _definition.MaximumRange - Travelled);
                displacement = length > 0f && displacement.sqrMagnitude > 0f ? displacement.normalized * length : Vector2.zero;
                rangeEnds = true;
            }

            if (length > 1e-6f) {
                var heading = displacement / length;
                Heading = heading;
                var count = spatial.Sweep(SpatialShape.Circle(Position, _definition.Radius), heading, length, filter, buffer);
                for (var i = 0; i < count; i++) {
                    var hit = buffer[i];
                    switch (contacts.Classify(hit)) {
                        case ContactKind.Receiver:
                            if (!contacts.Land(hit)) continue;
                            Landed++;
                            if (Landed > _definition.Pierce) {
                                Position += heading * hit.Distance;
                                Travelled += hit.Distance;
                                End = ProjectileEnd.Struck;
                                return;
                            }
                            break;
                        case ContactKind.Surface:
                            MeetSurface(hit, heading);
                            return;
                    }
                }
            }

            Position += displacement;
            Travelled += length;
            if (rangeEnds) End = ProjectileEnd.Range;
        }

        // Speed up, fall, slow, and sway: the step's displacement from where it is now.
        private Vector2 Integrate(float delta) {
            Steer(delta);
            var direction = _velocity.sqrMagnitude > 0f ? _velocity.normalized : Heading;
            _velocity += direction * _definition.Acceleration * delta + _definition.Gravity * delta;
            if (_definition.Drag > 0f) _velocity *= Mathf.Max(0f, 1f - _definition.Drag * delta);

            var displacement = _velocity * delta;
            if (_definition.Motion != null && _velocity.sqrMagnitude > 0f) {
                var now = _definition.Motion.Lateral(Age);
                var side = new Vector2(-_velocity.normalized.y, _velocity.normalized.x);
                displacement += side * (now - _lateral);
                _lateral = now;
            }
            return displacement;
        }

        // Turns the velocity toward the target by at most the turn rate; the speed is kept.
        private void Steer(float delta) {
            var homing = _definition.Homing;
            Vector2 point;
            if (!homing.Enabled || Seeker == null || _velocity.sqrMagnitude < 1e-8f || !Seeker.TryGetPoint(out point)) return;

            var wanted = point - Position;
            if (wanted.sqrMagnitude < 1e-8f) return;
            var turn = Mathf.Clamp(Vector2.SignedAngle(_velocity, wanted), -homing.TurnRateDegrees * delta, homing.TurnRateDegrees * delta);
            _velocity = (Vector2)(Quaternion.Euler(0f, 0f, turn) * _velocity);
        }

        private void MeetSurface(in SpatialHit hit, Vector2 heading) {
            Position += heading * hit.Distance;
            Travelled += hit.Distance;

            Vector2 normal = hit.Normal;
            if (normal.sqrMagnitude < 1e-6f) normal = -heading;
            normal.Normalize();

            if (BouncesLeft > 0) {
                BouncesLeft--;
                _velocity = Vector2.Reflect(_velocity, normal) * _definition.Bounciness;
                Heading = _velocity.sqrMagnitude > 0f ? _velocity.normalized : Heading;
                Position += normal * 0.001f;
                _lateral = _definition.Motion != null ? _definition.Motion.Lateral(Age) : 0f;
                return;
            }
            if (_definition.Sticks) {
                Stuck = true;
                _stuckAt = Age;
                _velocity = Vector2.zero;
                return;
            }
            End = ProjectileEnd.Surface;
        }
    }
}
