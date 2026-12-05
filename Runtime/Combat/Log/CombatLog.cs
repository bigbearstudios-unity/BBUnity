using System;
using System.Collections.Generic;
using BBUnity.Conditions;
using BBUnity.Entities;
using BBUnity.Events;
using BBUnity.Identity;
using BBUnity.Statistics;
using BBUnity.StatusEffects;

namespace BBUnity.Combat.Log {

    /// <summary>
    /// What happened in combat, for a UI to show and a developer to debug (a session service, <c>Game.Session.CombatLog</c>). It listens to the bus
    /// and writes a fixed-size <see cref="CombatLogEntry"/> per event into a ring buffer (the oldest are overwritten), keeps counters by
    /// <see cref="CombatScope"/> for the entities it is told to <see cref="Track"/> (the player), runs a combo counter and any
    /// <see cref="CombatStatDefinition"/> a game added, and, in the editor and development builds, keeps a <see cref="HitTrace"/> of each hit.
    /// <para>
    /// No gameplay reads it. The ring buffer and the traces are not saved; counters will be saved in their scope with the persistence work
    /// (the profile scope arrives with it).
    /// </para>
    /// </summary>
    public sealed class CombatLog {

        private static readonly CombatScope[] Scopes = (CombatScope[])Enum.GetValues(typeof(CombatScope));

        private sealed class Tracked {
            public readonly CombatCounters[] ByScope = new CombatCounters[3] { new CombatCounters(), new CombatCounters(), new CombatCounters() };
            public int Combo;
            public double LastLanded;
            public bool EncounterBegun;
        }

        private readonly GameSession _session;
        private readonly EventBus _events;
        private readonly CombatLogEntry[] _ring;
        private readonly Dictionary<UniqueId, Tracked> _tracked = new Dictionary<UniqueId, Tracked>();
        private readonly List<CombatStatDefinition> _stats = new List<CombatStatDefinition>();
        private readonly float _comboWindow;
        private readonly ConditionContext _conditions = new ConditionContext();
        private int _start;
        private int _count;

        private readonly HitTrace[] _traces;
        private int _traceStart;
        private int _traceCount;

        public CombatLog(GameSession session, EventBus events, int capacity = 512, int traceCapacity = 64, float comboWindowSeconds = 2f) {
            _session = session;
            _events = events;
            _ring = new CombatLogEntry[Math.Max(16, capacity)];
            _traces = new HitTrace[Math.Max(0, traceCapacity)];
            _comboWindow = comboWindowSeconds;

            _conditions.Events = events;
            _conditions.Clock = session.Clock;
            _conditions.Identities = session.Identities;
            _conditions.Random = session.Random;

            var lifetime = session.Lifetime;
            events.Subscribe<HitResolved>(lifetime, OnHit);
            events.Subscribe<HitRefused>(lifetime, OnRefused);
            events.Subscribe<StatisticChanged>(lifetime, OnStatistic);
            events.Subscribe<EntityDied>(lifetime, OnDied);
            events.Subscribe<StatusEffectApplied>(lifetime, OnStatus);
            events.Subscribe<ActionUsed>(lifetime, OnActionUsed);
            events.Subscribe<KnockbackApplied>(lifetime, OnKnockback);
            events.Subscribe<CombatStarted>(lifetime, OnCombatStarted);
        }

        /// <summary>A line was written. For a UI that shows the log as it grows.</summary>
        public event Action<CombatLogEntry> Written;

        public int Capacity => _ring.Length;

        /// <summary>How many entries are held (at most <see cref="Capacity"/>).</summary>
        public int Count => _count;

        /// <summary>The entry at an index, 0 being the oldest held.</summary>
        public CombatLogEntry this[int index] {
            get {
                if (index < 0 || index >= _count) throw new ArgumentOutOfRangeException(nameof(index));
                return _ring[(_start + index) % _ring.Length];
            }
        }

        /// <summary>Adds the newest <paramref name="last"/> entries (all by default) to <paramref name="results"/>, oldest first.</summary>
        public void CopyTo(List<CombatLogEntry> results, int last = int.MaxValue) {
            var take = Math.Min(last, _count);
            for (var i = _count - take; i < _count; i++) results.Add(this[i]);
        }

        public void Clear() {
            _start = 0;
            _count = 0;
            _traceStart = 0;
            _traceCount = 0;
        }

        // ---- counters ----

        /// <summary>Starts counting for an entity (the player). Counting begins from now; an entity already tracked is left as it is.</summary>
        public void Track(UniqueId entity) {
            if (entity.IsValid && !_tracked.ContainsKey(entity)) _tracked[entity] = new Tracked();
        }

        public void Untrack(UniqueId entity) { _tracked.Remove(entity); }

        public bool IsTracked(UniqueId entity) { return _tracked.ContainsKey(entity); }

        /// <summary>The counters of a tracked entity in a scope, or null when it is not tracked.</summary>
        public CombatCounters Of(UniqueId entity, CombatScope scope) {
            Tracked tracked;
            return _tracked.TryGetValue(entity, out tracked) ? tracked.ByScope[(int)scope] : null;
        }

        /// <summary>Zeroes a scope for every tracked entity.</summary>
        public void ResetScope(CombatScope scope) {
            foreach (var tracked in _tracked.Values) tracked.ByScope[(int)scope].Reset();
        }

        /// <summary>A run began: the run counters start again. The run service calls it when it publishes <c>RunStarted</c>.</summary>
        public void ResetRun() { ResetScope(CombatScope.Run); }

        /// <summary>How many hits in a row the entity has landed inside the combo window. Zero once the window has passed or it was hit.</summary>
        public int ComboOf(UniqueId entity) {
            Tracked tracked;
            if (!_tracked.TryGetValue(entity, out tracked) || tracked.Combo == 0) return 0;
            return _session.Clock.GameTime - tracked.LastLanded <= _comboWindow ? tracked.Combo : 0;
        }

        /// <summary>Counts a game-defined stat for tracked entities from now on.</summary>
        public void Add(CombatStatDefinition stat) {
            if (stat != null && !_stats.Contains(stat)) _stats.Add(stat);
        }

        public void Remove(CombatStatDefinition stat) { _stats.Remove(stat); }

        // ---- hit traces (editor and development builds) ----

        /// <summary>How many hit traces are held. Always zero in a release build.</summary>
        public int TraceCount => _traceCount;

        public HitTrace TraceAt(int index) {
            if (index < 0 || index >= _traceCount) throw new ArgumentOutOfRangeException(nameof(index));
            return _traces[(_traceStart + index) % _traces.Length];
        }

        /// <summary>The newest traces of hits on or by an entity, newest first.</summary>
        public void TracesFor(UniqueId entity, List<HitTrace> results, int max = 10) {
            for (var i = _traceCount - 1; i >= 0 && max > 0; i--) {
                var trace = TraceAt(i);
                if (!trace.Receiver.Equals(entity) && !trace.Attacker.Equals(entity)) continue;
                results.Add(trace);
                max--;
            }
        }

        // ---- the bus ----

        private void OnHit(HitResolved e) {
            var result = e.Result;
            float raw = 0f, mitigated = 0f, dealt = 0f, overkill = 0f;
            if (result != null) {
                foreach (var entry in result.Entries) {
                    raw += entry.Raw;
                    mitigated += entry.Mitigated;
                    dealt += entry.Taken;
                    foreach (var absorbed in entry.Absorbed) dealt += absorbed.Amount;
                    overkill += entry.Overkill;
                }
            }
            var action = e.Hit.Action != null ? e.Hit.Action.Id : default;
            var flags = (e.Hit.IsCritical ? CombatLogFlags.Critical : 0) | (e.Hit.IsIndirect ? CombatLogFlags.Indirect : 0) | (overkill > 0f ? CombatLogFlags.Overkill : 0);
            if (RelationOf(e.Attacker, e.Entity) == Relation.Friendly) flags |= CombatLogFlags.FriendlyFire;

            if (e.Intercepted) {
                Write(new CombatLogEntry(Now, CombatLogKind.Blocked, e.Attacker, e.Entity, action, raw, 0f, 0f, 0f, flags));
                Bump(e.Entity, CombatStat.HitsBlocked, 1f);
            } else {
                Write(new CombatLogEntry(Now, CombatLogKind.Hit, e.Attacker, e.Entity, action, raw, mitigated, dealt, overkill, flags));
                if (!e.Hit.IsIndirect) {
                    Bump(e.Attacker, CombatStat.HitsLanded, 1f);
                    Bump(e.Attacker, CombatStat.HighestHit, dealt, true);
                    LandCombo(e.Attacker);
                    BreakCombo(e.Entity);
                    Custom(CombatStatEvent.HitLanded, e.Attacker, e.Entity, dealt, raw, overkill);
                    Custom(CombatStatEvent.HitTaken, e.Entity, e.Attacker, dealt, raw, overkill);
                }
                Bump(e.Attacker, CombatStat.DamageDealt, dealt);
                Bump(e.Entity, CombatStat.DamageTaken, dealt);
            }
            RecordTrace(e);
        }

        private void OnRefused(HitRefused e) {
            Write(new CombatLogEntry(Now, CombatLogKind.Refused, e.Attacker, e.Entity, e.Action, 0f, 0f, 0f, 0f,
                e.Relation == Relation.Friendly ? CombatLogFlags.FriendlyFire : CombatLogFlags.None, e.Reason));
            Bump(e.Attacker, CombatStat.HitsRefused, 1f);
            RecordRefusedTrace(e);
        }

        private void OnStatistic(StatisticChanged e) {
            if (e.Change.Kind != StatisticChangeKind.Restore || e.Change.Delta <= 0f) return;
            Write(new CombatLogEntry(Now, CombatLogKind.Healed, e.Change.Source, e.Entity, default, e.Change.Delta, e.Change.Delta, e.Change.Delta, 0f));
            Bump(e.Entity, CombatStat.Healing, e.Change.Delta);
            Custom(CombatStatEvent.Healed, e.Entity, e.Change.Source, e.Change.Delta, e.Change.Delta, 0f);
        }

        private void OnDied(EntityDied e) {
            Write(new CombatLogEntry(Now, CombatLogKind.Died, e.Killer, e.Entity, default, 0f, 0f, 0f, 0f));
            Bump(e.Entity, CombatStat.Deaths, 1f);
            Bump(e.Killer, CombatStat.Kills, 1f);
            Custom(CombatStatEvent.Death, e.Entity, e.Killer, 1f, 1f, 0f);
            Custom(CombatStatEvent.Kill, e.Killer, e.Entity, 1f, 1f, 0f);
        }

        private void OnStatus(StatusEffectApplied e) {
            Write(new CombatLogEntry(Now, CombatLogKind.StatusApplied, e.Applier, e.Entity, default, 0f, 0f, 0f, 0f));
        }

        private void OnActionUsed(ActionUsed e) {
            Write(new CombatLogEntry(Now, CombatLogKind.ActionUsed, e.Entity, default, e.Action, 0f, 0f, 0f, 0f));
            Bump(e.Entity, CombatStat.ActionsUsed, 1f);
            Custom(CombatStatEvent.ActionUsed, e.Entity, default, 1f, 1f, 0f);
        }

        private void OnKnockback(KnockbackApplied e) {
            Write(new CombatLogEntry(Now, CombatLogKind.Knockback, e.Source, e.Target, default, e.Displacement.magnitude, 0f, 0f, 0f));
        }

        // A hit is about to put the entity in combat. Its numbers begin again now, ahead of the CombatStarted event, which
        // is delivered only after the hit has been counted.
        internal void BeginEncounter(UniqueId entity) {
            Tracked tracked;
            if (!_tracked.TryGetValue(entity, out tracked)) return;
            tracked.ByScope[(int)CombatScope.Encounter].Reset();
            tracked.EncounterBegun = true;
        }

        // A new fight starts: the encounter numbers of whoever it started for begin again, unless the hit that started it
        // has already done that.
        private void OnCombatStarted(CombatStarted e) {
            Tracked tracked;
            if (!_tracked.TryGetValue(e.Entity, out tracked)) return;
            if (tracked.EncounterBegun) tracked.EncounterBegun = false;
            else tracked.ByScope[(int)CombatScope.Encounter].Reset();
        }

        // ---- helpers ----

        private double Now => _session.Clock.GameTime;

        private Relation RelationOf(UniqueId attacker, UniqueId receiver) {
            if (!attacker.IsValid) return Relation.Neutral;
            var a = _session.Identities.Find<EntityModel>(attacker);
            var b = _session.Identities.Find<EntityModel>(receiver);
            return a != null && b != null ? CombatRelations.For(_session).GetRelation(a, b) : Relation.Neutral;
        }

        private void Write(in CombatLogEntry entry) {
            var at = (_start + _count) % _ring.Length;
            if (_count == _ring.Length) {
                _start = (_start + 1) % _ring.Length;
                at = (_start + _count - 1) % _ring.Length;
            } else {
                _count++;
            }
            _ring[at] = entry;
            Written?.Invoke(entry);
        }

        private void Bump(UniqueId entity, CombatStat stat, float amount, bool max = false) {
            Tracked tracked;
            if (!entity.IsValid || !_tracked.TryGetValue(entity, out tracked)) return;
            for (var i = 0; i < Scopes.Length; i++) {
                if (max) tracked.ByScope[i].Max(stat, amount); else tracked.ByScope[i].Add(stat, amount);
            }
        }

        private void LandCombo(UniqueId attacker) {
            Tracked tracked;
            if (!attacker.IsValid || !_tracked.TryGetValue(attacker, out tracked)) return;
            var now = Now;
            tracked.Combo = tracked.Combo > 0 && now - tracked.LastLanded <= _comboWindow ? tracked.Combo + 1 : 1;
            tracked.LastLanded = now;
            for (var i = 0; i < Scopes.Length; i++) tracked.ByScope[i].Max(CombatStat.LongestCombo, tracked.Combo);
        }

        private void BreakCombo(UniqueId receiver) {
            Tracked tracked;
            if (receiver.IsValid && _tracked.TryGetValue(receiver, out tracked)) tracked.Combo = 0;
        }

        // A game-defined stat: counted for the tracked entity the event is about, when its condition passes.
        private void Custom(CombatStatEvent kind, UniqueId subject, UniqueId other, float dealt, float raw, float overkill) {
            Tracked tracked;
            if (_stats.Count == 0 || !subject.IsValid || !_tracked.TryGetValue(subject, out tracked)) return;

            for (var s = 0; s < _stats.Count; s++) {
                var stat = _stats[s];
                if (stat.Event != kind) continue;
                if (stat.Condition != null) {
                    _conditions.Self = _session.Identities.Find<EntityModel>(subject);
                    _conditions.Target = other.IsValid ? _session.Identities.Find<EntityModel>(other) : null;
                    if (!stat.Condition.Evaluate(_conditions).Passed) continue;
                }
                float value;
                switch (stat.Value) {
                    case CombatStatValue.Dealt: value = dealt; break;
                    case CombatStatValue.Raw: value = raw; break;
                    case CombatStatValue.Overkill: value = overkill; break;
                    default: value = 1f; break;
                }
                for (var i = 0; i < Scopes.Length; i++) tracked.ByScope[i].Apply(stat, value);
            }
        }

        // The traces: compiled out of a release build.
        private void RecordTrace(HitResolved e) {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_traces.Length == 0) return;
            var relation = RelationOf(e.Attacker, e.Entity);
            Push(new HitTrace {
                Time = Now,
                Attacker = e.Attacker,
                Receiver = e.Entity,
                Action = e.Hit.Action != null ? e.Hit.Action.Id : default,
                ActionName = e.Hit.Action != null ? e.Hit.Action.name : string.Empty,
                Outcome = e.Intercepted ? HitTraceOutcome.Intercepted : HitTraceOutcome.Landed,
                InterceptedBy = e.Result != null ? e.Result.InterceptedBy : string.Empty,
                Relation = relation,
                Critical = e.Hit.IsCritical,
                Indirect = e.Hit.IsIndirect,
                Tags = e.Hit.Tags,
                Result = e.Result
            });
#endif
        }

        private void RecordRefusedTrace(HitRefused e) {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_traces.Length == 0) return;
            Push(new HitTrace {
                Time = Now,
                Attacker = e.Attacker,
                Receiver = e.Entity,
                Action = e.Action,
                ActionName = ActionName(e.Action),
                Outcome = HitTraceOutcome.Refused,
                Refusal = e.Reason,
                Relation = e.Relation
            });
#endif
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private string ActionName(UniqueId id) {
            var action = id.IsValid ? _session.Identities.Find<CombatActionDefinition>(id) : null;
            return action != null ? action.name : string.Empty;
        }

        private void Push(HitTrace trace) {
            var at = (_traceStart + _traceCount) % _traces.Length;
            if (_traceCount == _traces.Length) {
                _traceStart = (_traceStart + 1) % _traces.Length;
                at = (_traceStart + _traceCount - 1) % _traces.Length;
            } else {
                _traceCount++;
            }
            _traces[at] = trace;
        }
#endif
    }
}
