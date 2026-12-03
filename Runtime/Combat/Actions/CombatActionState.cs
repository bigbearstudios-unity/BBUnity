using System;
using System.Collections.Generic;
using BBUnity.Entities;
using BBUnity.Events;
using BBUnity.Identity;
using BBUnity.Magnitudes;
using BBUnity.StatusEffects;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.Combat {

    /// <summary>Why an action can or cannot be used right now. <see cref="Ready"/> is the only yes.</summary>
    public enum ActionUse {
        Ready,
        /// <summary>The entity has not learned the action.</summary>
        NotKnown,
        OnCooldown,
        CannotAfford,
        OutOfRange,
        /// <summary>The user's tags do not satisfy the action's requirement (Stunned, Silenced, not Armed).</summary>
        RequirementsNotMet
    }

    /// <summary>
    /// What an entity can do in combat, as plain data: the actions it knows (each with the source that granted it, so a piece of
    /// equipment can take its actions back with <see cref="RemoveAll"/>), their cooldowns, and the rules for using one. Cooldowns
    /// run on the entity's own time (through the same <see cref="IEffectClock"/> as status effects), so pause, hit stop and slow
    /// motion hold them. A scene's <c>CombatActionController</c> forwards to it.
    /// </summary>
    public sealed class CombatActionState {

        private sealed class Known {
            public CombatActionDefinition Action;
            public UniqueId Source;
        }

        private sealed class TickAdapter : ITickable {

            private readonly CombatActionState _state;

            public TickAdapter(CombatActionState state) { _state = state; }

            public void Tick(in TickInfo info) {
                _state.Tick(_state.Clock.DeltaFor(_state._entity, info.Delta));
            }
        }

        private readonly EntityModel _entity;
        private readonly EventBus _events;
        private readonly List<Known> _known = new List<Known>();
        private readonly List<CombatActionDefinition> _knownActions = new List<CombatActionDefinition>();
        private readonly Dictionary<CombatActionDefinition, float> _cooldowns = new Dictionary<CombatActionDefinition, float>();
        private readonly List<CombatActionDefinition> _finished = new List<CombatActionDefinition>();
        private readonly List<CombatActionDefinition> _counting = new List<CombatActionDefinition>();
        private TickHandle _tickHandle;

        public CombatActionState(EntityModel entity, EventBus events = null) {
            _entity = entity ?? throw new ArgumentNullException(nameof(entity));
            _events = events;
        }

        /// <summary>What cooldowns count on. Game time scaled by the entity's own pace unless a game supplies another (a turn clock).</summary>
        public IEffectClock Clock { get; set; } = GameTimeEffectClock.Instance;

        /// <summary>The actions the entity knows, each once.</summary>
        public IReadOnlyList<CombatActionDefinition> KnownActions => _knownActions;

        /// <summary>Registers the one tick under the entity's lifetime. It runs only while a cooldown is counting.</summary>
        public void BindTicks(TickService ticks, Lifetime lifetime) {
            if (ticks == null) throw new ArgumentNullException(nameof(ticks));
            _tickHandle.Unregister();
            _tickHandle = ticks.Register(new TickAdapter(this), TickPhase.Late, _cooldowns.Count > 0 ? TickRate.EveryTick : TickRate.Asleep, _entity.Id, lifetime);
        }

        // ---- known actions ----

        public bool Knows(CombatActionDefinition action) {
            return IndexOf(action) >= 0;
        }

        /// <summary>Teaches the entity an action on behalf of <paramref name="source"/> (a class, an item, a quest). The same action from the same source is kept once.</summary>
        public void AddKnownAction(CombatActionDefinition action, UniqueId source = default) {
            if (action == null) throw new ArgumentNullException(nameof(action));
            for (var i = 0; i < _known.Count; i++) {
                if (_known[i].Action == action && _known[i].Source.Equals(source)) return;
            }
            _known.Add(new Known { Action = action, Source = source });
            RebuildKnownList();
        }

        /// <summary>Takes back everything <paramref name="source"/> taught. An action another source also taught stays known.</summary>
        public void RemoveAll(UniqueId source) {
            if (_known.RemoveAll(entry => entry.Source.Equals(source)) > 0) RebuildKnownList();
        }

        private int IndexOf(CombatActionDefinition action) {
            for (var i = 0; i < _known.Count; i++) {
                if (_known[i].Action == action) return i;
            }
            return -1;
        }

        private void RebuildKnownList() {
            _knownActions.Clear();
            foreach (var entry in _known) {
                if (!_knownActions.Contains(entry.Action)) _knownActions.Add(entry.Action);
            }
        }

        // ---- cooldowns ----

        /// <summary>Seconds of cooldown left, 0 when the action is ready.</summary>
        public float Remaining(CombatActionDefinition action) {
            float seconds;
            return action != null && _cooldowns.TryGetValue(action, out seconds) ? seconds : 0f;
        }

        public bool IsReady(CombatActionDefinition action) {
            return Remaining(action) <= 0f;
        }

        private void Tick(float delta) {
            if (_cooldowns.Count == 0) return;
            _finished.Clear();
            _counting.Clear();
            _counting.AddRange(_cooldowns.Keys);
            foreach (var action in _counting) {
                var left = _cooldowns[action] - delta;
                if (left <= 0f) _finished.Add(action);
                else _cooldowns[action] = left;
            }
            foreach (var action in _finished) _cooldowns.Remove(action);
            if (_cooldowns.Count == 0 && _tickHandle.IsRegistered) _tickHandle.SetRate(TickRate.Asleep);
        }

        private void StartCooldown(CombatActionDefinition action) {
            var seconds = action.Cooldown / 1000f;
            if (seconds <= 0f) return;
            _cooldowns[action] = seconds;
            if (_tickHandle.IsRegistered && _tickHandle.Rate.IsAsleep) _tickHandle.SetRate(TickRate.EveryTick);
        }

        // ---- using ----

        /// <summary>
        /// Whether the entity can use the action now, and if not, the first reason: not known, cooling down, too poor, too far or
        /// requirements unmet. <paramref name="distance"/> is how far the target is; leave it out to skip the range check.
        /// </summary>
        public ActionUse Check(CombatActionDefinition action, float? distance = null) {
            if (action == null || !Knows(action)) return ActionUse.NotKnown;
            if (!IsReady(action)) return ActionUse.OnCooldown;

            var costs = action.ActionCosts;
            for (var i = 0; i < costs.Count; i++) {
                if (costs[i] != null && !costs[i].CanAfford(_entity.Statistics)) return ActionUse.CannotAfford;
            }

            if (distance.HasValue && action.Reach.HasValue && distance.Value > action.Reach.Value) return ActionUse.OutOfRange;

            var requirement = action.Requirement;
            if (!requirement.IsEmpty && !_entity.Tags.Matches(requirement)) return ActionUse.RequirementsNotMet;
            return ActionUse.Ready;
        }

        public bool CanUse(CombatActionDefinition action, float? distance = null) {
            return Check(action, distance) == ActionUse.Ready;
        }

        /// <summary>
        /// Uses the action if <see cref="Check"/> says it is ready: spends every cost, starts the cooldown and publishes
        /// <see cref="ActionUsed"/>. Returns false, changing nothing, otherwise.
        /// </summary>
        public bool TryUse(CombatActionDefinition action, float? distance = null) {
            if (Check(action, distance) != ActionUse.Ready) return false;

            var costs = action.ActionCosts;
            for (var i = 0; i < costs.Count; i++) {
                if (costs[i] != null) costs[i].Spend(_entity.Statistics, action.Id);
            }
            StartCooldown(action);
            if (_events != null) _events.Publish(new ActionUsed(_entity.Id, action.Id));
            return true;
        }

        /// <summary>
        /// The hit the action deals if it lands now: its damage resolved against this entity's statistics at this moment (so
        /// stat-scaled damage reflects the attacker's state at impact), its tags, effects and this entity as the attacker. A delivery calls it at contact.
        /// </summary>
        public HitInfo CreateHit(CombatActionDefinition action) {
            if (action == null) throw new ArgumentNullException(nameof(action));

            var context = new MagnitudeContext(null, _entity);
            var entries = action.DamageEntries;
            var damages = new List<StatisticDamage>(entries.Count);
            for (var i = 0; i < entries.Count; i++) {
                var entry = entries[i];
                if (entry == null || entry.Target == null) continue;
                damages.Add(new StatisticDamage(entry.Target, entry.ResolveAmount(context)));
            }
            return new HitInfo(damages, action.Tags.Tags, action.HitEffects, new EntityRef(_entity), action);
        }

        /// <summary>Forgets every known action and cooldown, when the entity's lifetime ends.</summary>
        public void Clear() {
            _known.Clear();
            _knownActions.Clear();
            _cooldowns.Clear();
            _tickHandle.Unregister();
            _tickHandle = default;
        }
    }
}
