using System.Collections.Generic;
using BBUnity.Entities;
using BBUnity.Events;
using BBUnity.Identity;
using BBUnity.Tags;

namespace BBUnity.Combat {

    /// <summary>
    /// The rule that puts entities <c>InCombat</c> (a session service). An entity gains the counted tag when it lands, or takes, a hit that the
    /// team rules allowed against an entity it is hostile to: a hit on a crate, between friends or refused does not count, nor does damage over time.
    /// The source of each count is the opponent, so two enemies in one fight need both to let go, and an opponent that dies or despawns releases its
    /// count at once. The exit delay is the rule's: every hit between a pair restarts it, and it runs on game time, so a pause stretches it. Other
    /// things add the same tag with the ordinary tag calls (an arena, a status effect) and keep it for as long as they like.
    /// <para>
    /// Publishes <see cref="CombatStarted"/> and <see cref="CombatEnded"/> when the tag appears on or leaves an entity, whoever added it. This needs the
    /// tag's bus flag, which the installer sets. With no tag configured the rule does nothing.
    /// </para>
    /// </summary>
    public sealed class CombatPresence : ITickable {

        private static readonly BBUnity.Diagnostics.LogChannel Channel = new BBUnity.Diagnostics.LogChannel("Combat");

        // The seconds between checks for pairs that have gone quiet.
        private const float CheckInterval = 0.25f;

        private readonly GameSession _session;
        private readonly EventBus _events;
        private readonly Dictionary<(UniqueId Entity, UniqueId Opponent), double> _expiry = new Dictionary<(UniqueId, UniqueId), double>();
        private readonly List<(UniqueId Entity, UniqueId Opponent)> _scratch = new List<(UniqueId, UniqueId)>();
        private TagDefinition _tag;
        private float _exitSeconds = 5f;

        public CombatPresence(GameSession session, EventBus events) {
            _session = session;
            _events = events;

            var lifetime = session.Lifetime;
            // Before the combat log counts the hit, so a hit that starts a fight is part of that fight.
            events.Subscribe<HitResolved>(lifetime, OnHit, -1);
            events.Subscribe<EntityDied>(lifetime, OnDied);
            events.Subscribe<TagAdded>(lifetime, OnTagAdded);
            events.Subscribe<TagRemoved>(lifetime, OnTagRemoved);

            var every = UnityEngine.Mathf.Max(1, UnityEngine.Mathf.RoundToInt(CheckInterval / UnityEngine.Mathf.Max(session.Clock.FixedDelta, 0.0001f)));
            session.Ticks.Register(this, TickPhase.Late, TickRate.EveryN(every), default, lifetime);
        }

        /// <summary>The tag being held, or null when the rule is off.</summary>
        public TagDefinition Tag => _tag;

        public float ExitSeconds => _exitSeconds;

        /// <summary>How many (entity, opponent) pairs are being held.</summary>
        public int PairCount => _expiry.Count;

        /// <summary>Sets the tag and the delay. A null tag switches the rule off and lets go of what it holds.</summary>
        public void Configure(TagDefinition tag, float exitSeconds) {
            if (_tag != null && tag != _tag) ReleaseAll();
            _tag = tag;
            _exitSeconds = exitSeconds < 0f ? 0f : exitSeconds;
            if (_tag != null && !_tag.PublishOnBus) {
                Game.Log.Warning(Channel, "The in-combat tag '{0}' does not publish on the bus, so CombatStarted and CombatEnded will not be raised. Turn its bus flag on.", _tag.name);
            }
        }

        /// <summary>Whether the entity holds the in-combat tag now, from any source.</summary>
        public bool IsInCombat(EntityModel entity) {
            return _tag != null && entity != null && entity.Tags.Has(_tag);
        }

        private void OnHit(HitResolved e) {
            if (_tag == null || e.Hit.IsIndirect || !e.Attacker.IsValid || e.Attacker.Equals(e.Entity)) return;

            var attacker = _session.Identities.Find<EntityModel>(e.Attacker);
            var receiver = _session.Identities.Find<EntityModel>(e.Entity);
            if (attacker == null || receiver == null || !attacker.IsAlive || !receiver.IsAlive) return;
            if (CombatRelations.For(_session).GetRelation(attacker, receiver) != Relation.Hostile) return;

            var until = _session.Clock.GameTime + _exitSeconds;
            Hold(attacker, receiver.Id, until);
            Hold(receiver, attacker.Id, until);
        }

        private void Hold(EntityModel entity, UniqueId opponent, double until) {
            if (!entity.Tags.Has(_tag)) _session.CombatLog?.BeginEncounter(entity.Id);
            entity.Tags.Add(_tag, opponent);
            _expiry[(entity.Id, opponent)] = until;
        }

        private void OnDied(EntityDied e) {
            if (_tag == null) return;
            _scratch.Clear();
            foreach (var key in _expiry.Keys) if (key.Entity.Equals(e.Entity) || key.Opponent.Equals(e.Entity)) _scratch.Add(key);
            for (var i = 0; i < _scratch.Count; i++) Release(_scratch[i]);
        }

        public void Tick(in TickInfo info) {
            if (_tag == null || _expiry.Count == 0) return;

            var now = _session.Clock.GameTime;
            _scratch.Clear();
            foreach (var pair in _expiry) {
                if (pair.Value <= now || !IsAlive(pair.Key.Entity) || !IsAlive(pair.Key.Opponent)) _scratch.Add(pair.Key);
            }
            for (var i = 0; i < _scratch.Count; i++) Release(_scratch[i]);
        }

        private bool IsAlive(UniqueId id) {
            var model = _session.Identities.Find<EntityModel>(id);
            return model != null && model.IsAlive;
        }

        private void Release((UniqueId Entity, UniqueId Opponent) key) {
            _expiry.Remove(key);
            var model = _session.Identities.Find<EntityModel>(key.Entity);
            if (model != null && model.IsAlive && _tag != null) model.Tags.Remove(_tag, key.Opponent);
        }

        private void ReleaseAll() {
            _scratch.Clear();
            foreach (var key in _expiry.Keys) _scratch.Add(key);
            for (var i = 0; i < _scratch.Count; i++) Release(_scratch[i]);
        }

        private void OnTagAdded(TagAdded e) {
            if (_tag != null && e.Tag == _tag) _events.Publish(new CombatStarted(e.Entity));
        }

        private void OnTagRemoved(TagRemoved e) {
            if (_tag != null && e.Tag == _tag) _events.Publish(new CombatEnded(e.Entity));
        }
    }
}
