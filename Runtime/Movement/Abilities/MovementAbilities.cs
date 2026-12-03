using System;
using System.Collections.Generic;
using BBUnity.Conditions;
using BBUnity.Entities;
using BBUnity.Events;
using BBUnity.Identity;
using UnityEngine;

namespace BBUnity.Movement {

    /// <summary>Why an ability can or cannot start now. <see cref="Ready"/> is the only yes.</summary>
    public enum AbilityUse {
        Ready,
        /// <summary>The entity has not been granted the ability.</summary>
        NotGranted,
        /// <summary>Not from here: a ground ability in the air, or the other way round.</summary>
        WrongPlace,
        NoCharges,
        Blocked,
        RequirementsNotMet,
        CannotAfford
    }

    /// <summary>
    /// The abilities one body has: who granted each, their charges, and the one running. Plain logic. The entity and events are optional,
    /// so a body with neither still runs abilities; without an entity, tags, costs and requirements are skipped.
    /// </summary>
    public sealed class MovementAbilities {

        private sealed class Entry {
            public MovementAbilityDefinition Definition;
            public readonly List<UniqueId> Sources = new List<UniqueId>();
            public int Used;
            public float Recharge;
        }

        private readonly List<Entry> _entries = new List<Entry>();
        private MovementAbility _run;
        private Entry _running;

        public EntityModel Entity { get; set; }

        public EventBus Events { get; set; }

        /// <summary>The ability running now, or null.</summary>
        public MovementAbilityDefinition Active => _running?.Definition;

        public int Count => _entries.Count;

        public void Grant(MovementAbilityDefinition definition, UniqueId source) {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            var entry = EntryFor(definition);
            if (entry == null) {
                entry = new Entry { Definition = definition };
                _entries.Add(entry);
            }
            if (!entry.Sources.Contains(source)) entry.Sources.Add(source);
        }

        /// <summary>Takes back everything the source granted. An ability another source also granted stays.</summary>
        public void Revoke(UniqueId source) {
            for (var i = _entries.Count - 1; i >= 0; i--) {
                var entry = _entries[i];
                if (!entry.Sources.Remove(source) || entry.Sources.Count > 0) continue;
                if (entry == _running) Stop();
                _entries.RemoveAt(i);
            }
        }

        public bool Has(MovementAbilityDefinition definition) {
            return EntryFor(definition) != null;
        }

        /// <summary>The first granted ability of a kind, or null.</summary>
        public T Find<T>() where T : MovementAbilityDefinition {
            for (var i = 0; i < _entries.Count; i++) {
                if (_entries[i].Definition is T found) return found;
            }
            return null;
        }

        /// <summary>The first granted ability that answers to the intent, or null.</summary>
        public MovementAbilityDefinition FindByIntent(Tags.TagDefinition intent) {
            if (intent == null) return null;
            for (var i = 0; i < _entries.Count; i++) {
                if (_entries[i].Definition.Intent == intent) return _entries[i].Definition;
            }
            return null;
        }

        public bool IsActive(MovementAbilityDefinition definition) {
            return definition != null && Active == definition;
        }

        public int ChargesLeft(MovementAbilityDefinition definition) {
            var entry = EntryFor(definition);
            return entry == null ? 0 : definition.Charges - entry.Used;
        }

        public AbilityUse Check(MovementAbilityDefinition definition, bool grounded) {
            var entry = EntryFor(definition);
            if (entry == null) return AbilityUse.NotGranted;
            if (!definition.CanStartFrom(grounded)) return AbilityUse.WrongPlace;
            if (entry.Used >= definition.Charges) return AbilityUse.NoCharges;

            var blocked = definition.BlockedBy;
            if (!blocked.IsEmpty && Entity?.Tags != null && Entity.Tags.Matches(blocked)) return AbilityUse.Blocked;

            if (definition.Requirement != null && !definition.Requirement.Evaluate(new ConditionContext { Self = Entity, Events = Events })) {
                return AbilityUse.RequirementsNotMet;
            }

            var costs = definition.Costs;
            for (var i = 0; i < costs.Count; i++) {
                if (costs[i] != null && Entity?.Statistics != null && !costs[i].CanAfford(Entity.Statistics)) return AbilityUse.CannotAfford;
            }
            return AbilityUse.Ready;
        }

        /// <summary>Pays for one use: costs and a charge. For a passive ability the body calls this when it acts on it.</summary>
        public void Spend(MovementAbilityDefinition definition) {
            var entry = EntryFor(definition);
            if (entry == null) return;

            var costs = definition.Costs;
            for (var i = 0; i < costs.Count; i++) {
                if (costs[i] != null && Entity?.Statistics != null) costs[i].Spend(Entity.Statistics, definition.Id);
            }

            if (definition.CooldownMilliseconds <= 0 && !definition.RefillOnGround) return;
            if (entry.Used == 0) entry.Recharge = definition.CooldownMilliseconds / 1000f;
            entry.Used++;
        }

        /// <summary>Starts an active ability, ending whatever was running. Returns false, changing nothing, if it is not ready.</summary>
        public bool TryStart(MovementAbilityDefinition definition, Vector2 direction, bool grounded) {
            if (Check(definition, grounded) != AbilityUse.Ready) return false;
            var run = definition.CreateRun(direction);
            if (run == null) return false;

            Stop();
            Spend(definition);
            _running = EntryFor(definition);
            _run = run;

            if (Entity?.Tags != null) {
                var tags = definition.GrantedTags.Tags;
                for (var i = 0; i < tags.Count; i++) {
                    if (tags[i] != null) Entity.Tags.Add(tags[i], definition.Id);
                }
            }
            if (Events != null && Entity != null) Events.Publish(new AbilityStarted(Entity.Id, definition.Id));
            return true;
        }

        /// <summary>Ends the running ability. Returns the share of horizontal speed to keep; 1 when nothing was running.</summary>
        public float Stop() {
            if (_running == null) return 1f;
            var momentum = _run.EndMomentum;
            var definition = _running.Definition;
            _running = null;
            _run = null;
            Entity?.Tags?.RemoveAll(definition.Id);
            if (Events != null && Entity != null) Events.Publish(new AbilityEnded(Entity.Id, definition.Id));
            return momentum;
        }

        /// <summary>One step: charges come back, then the running ability says how the body moves. A last step ends the run.</summary>
        public AbilityStep Step(float delta, bool grounded, out float endMomentum) {
            endMomentum = 1f;
            Recharge(delta, grounded);
            if (_run == null) return default;

            var step = _run.Step(delta);
            if (step.Ended) endMomentum = Stop();
            return step;
        }

        private void Recharge(float delta, bool grounded) {
            for (var i = 0; i < _entries.Count; i++) {
                var entry = _entries[i];
                if (entry.Used == 0) continue;

                // The running ability does not get its charge back while it is still running.
                if (grounded && entry.Definition.RefillOnGround && entry != _running) {
                    entry.Used = 0;
                    continue;
                }

                var cooldown = entry.Definition.CooldownMilliseconds / 1000f;
                if (cooldown <= 0f) continue;
                entry.Recharge -= delta;
                if (entry.Recharge > 0.00001f) continue;
                entry.Used--;
                entry.Recharge = cooldown;
            }
        }

        private Entry EntryFor(MovementAbilityDefinition definition) {
            for (var i = 0; i < _entries.Count; i++) {
                if (_entries[i].Definition == definition) return _entries[i];
            }
            return null;
        }
    }
}
