using System;
using System.Collections.Generic;
using BBUnity.Events;
using BBUnity.Identity;
using BBUnity.Statistics;
using BBUnity.Tags;

namespace BBUnity.Combat {

    /// <summary>
    /// The defending half of combat as plain logic (the scene's <see cref="DamageController"/> only builds one and forwards): the
    /// prioritised interceptors, <see cref="Receive"/>, and <see cref="Preview"/>. Given what it needs, so it runs in a test with no scene.
    /// <para>
    /// <see cref="Receive"/>, in order: interceptors (the first to take the hit stops everything and raises <see cref="HitIntercepted"/>);
    /// <see cref="Hit"/>, before any change, for a reaction that needs the source; then the damage per resource
    /// (<see cref="DamageResolver"/>); then <see cref="EntityDamaged"/> on the bus. Poise's flinch and death are the statistics' own
    /// thresholds, which fire from the changes.
    /// </para>
    /// </summary>
    public sealed class DamageReceiver {

        private readonly struct Registered {
            public readonly IDamageInterceptor Interceptor;
            public readonly UniqueId Owner;

            public Registered(IDamageInterceptor interceptor, UniqueId owner) {
                Interceptor = interceptor;
                Owner = owner;
            }
        }

        private readonly UniqueId _owner;
        private readonly StatisticState _statistics;
        private readonly TagState _tags;
        private MitigationDefinition _mitigation;
        private readonly EventBus _events;
        private readonly List<Registered> _interceptors = new List<Registered>();
        private List<TagDefinition> _gained;

        public DamageReceiver(UniqueId owner, StatisticState statistics, TagState tags, MitigationDefinition mitigation, EventBus events = null) {
            _owner = owner;
            _statistics = statistics ?? throw new ArgumentNullException(nameof(statistics));
            _tags = tags;
            _mitigation = mitigation;
            _events = events;
            if (_tags != null) _tags.Added += OnTagAdded;
        }

        private void OnTagAdded(TagDefinition tag) {
            if (_gained != null) _gained.Add(tag);
        }

        /// <summary>Raised once per hit that was not intercepted, before any resource changes: "this entity was hit at all".</summary>
        public event Action<HitInfo> Hit;

        /// <summary>Raised when an interceptor took a hit instead of the normal pipeline.</summary>
        public event Action<HitInfo> HitIntercepted;

        public int InterceptorCount => _interceptors.Count;

        /// <summary>How damage is shrunk. Null (the default) uses the shared default rule.</summary>
        public MitigationDefinition Mitigation {
            get { return _mitigation != null ? _mitigation : MitigationDefinition.Default; }
            set { _mitigation = value; }
        }

        /// <summary>Drops every interceptor, for an entity that is being destroyed.</summary>
        public void Clear() {
            _interceptors.Clear();
        }

        /// <summary>Adds an interceptor under an owner (a status effect's id, a state), so <see cref="RemoveInterceptors"/> takes back everything one owner added.</summary>
        public void AddInterceptor(IDamageInterceptor interceptor, UniqueId owner = default) {
            if (interceptor == null) throw new ArgumentNullException(nameof(interceptor));
            var at = _interceptors.Count;
            while (at > 0 && _interceptors[at - 1].Interceptor.Priority > interceptor.Priority) at--;
            _interceptors.Insert(at, new Registered(interceptor, owner));
        }

        public bool RemoveInterceptor(IDamageInterceptor interceptor) {
            for (var i = 0; i < _interceptors.Count; i++) {
                if (ReferenceEquals(_interceptors[i].Interceptor, interceptor)) { _interceptors.RemoveAt(i); return true; }
            }
            return false;
        }

        /// <summary>Removes every interceptor this owner added. Returns how many.</summary>
        public int RemoveInterceptors(UniqueId owner) {
            return _interceptors.RemoveAll(entry => entry.Owner == owner);
        }

        /// <summary>
        /// What the hit would do, changing nothing and raising nothing. An interceptor that can be previewed and would take the hit gives
        /// <see cref="DamageResult.Intercepted"/> and no damage; one that cannot be previewed sets <see cref="DamageResult.MayBeIntercepted"/> and the numbers stay.
        /// </summary>
        public DamageResult Preview(in HitInfo hit) {
            var mayBeIntercepted = false;
            for (var i = 0; i < _interceptors.Count; i++) {
                var interceptor = _interceptors[i].Interceptor;
                if (!interceptor.CanPreview) { mayBeIntercepted = true; continue; }
                if (interceptor.WouldIntercept(hit)) return new DamageResult { Intercepted = true, MayBeIntercepted = mayBeIntercepted };
            }
            var result = DamageResolver.Plan(hit, _statistics, _tags, Mitigation);
            result.MayBeIntercepted = mayBeIntercepted;
            return result;
        }

        /// <summary>Takes the hit. Returns what it did (an intercepted hit gives <see cref="DamageResult.Intercepted"/> and no entries).</summary>
        public DamageResult Receive(in HitInfo hit) {
            for (var i = 0; i < _interceptors.Count; i++) {
                // Held here because taking its last charge removes the interceptor from the list.
                var interceptor = _interceptors[i].Interceptor;
                if (!interceptor.TryIntercept(hit)) continue;
                HitIntercepted?.Invoke(hit);
                if (_events != null) _events.Publish(new HitBlocked(_owner, hit.Attacker.Id));
                var blocked = new DamageResult { Intercepted = true, InterceptedBy = interceptor.GetType().Name };
                if (_events != null) _events.Publish(new HitResolved(_owner, hit.Attacker.Id, hit, blocked));
                return blocked;
            }

            if (!hit.IsIndirect) Hit?.Invoke(hit);

            var plan = DamageResolver.Plan(hit, _statistics, _tags, Mitigation);
            // The tags the damage gives the entity (poise's Flinched) are noted on the result, for the hit reaction.
            var outer = _gained;
            _gained = plan.TagsAdded;
            try {
                DamageResolver.Apply(plan, hit, _statistics);
            } finally {
                _gained = outer;
            }

            var total = 0f;
            foreach (var entry in plan.Entries) {
                total += entry.Taken;
                foreach (var absorbed in entry.Absorbed) total += absorbed.Amount;
            }
            if (total > 0f && _events != null) _events.Publish(new EntityDamaged(_owner, hit.Attacker.Id, total, hit.IsCritical));
            if (_events != null) _events.Publish(new HitResolved(_owner, hit.Attacker.Id, hit, plan));
            return plan;
        }
    }
}
