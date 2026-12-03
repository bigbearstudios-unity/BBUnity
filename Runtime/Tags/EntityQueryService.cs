using System;
using System.Collections.Generic;
using BBUnity.Combat;
using BBUnity.Entities;
using BBUnity.Social;
using UnityEngine;

namespace BBUnity.Tags {

    /// <summary>
    /// Finds entities in the session by tag, by faction or by distance (<c>Game.Session.Entities</c>). It keeps an index of
    /// who has which tag and which faction, updated when a model's <see cref="TagState"/> or <see cref="FactionState"/>
    /// changes (not through the bus, so the bus flag does not matter), so a query does not scan every entity. Models
    /// register when they are created and leave when their lifetime ends, so despawned entities leave the index.
    /// <para>
    /// Geometry goes through <see cref="ISpatialQuery"/>, which has the per-dimension implementation; the service has none of
    /// its own. A <b>data-only entity</b> (no view, no collider) is found by tag and faction and is never returned by a
    /// radius query. Every result list is added to, not cleared, and ordered the same way on every run (by id, or by
    /// distance for a radius query).
    /// </para>
    /// </summary>
    public sealed class EntityQueryService {

        private sealed class Entry {
            public EntityModel Model;
            public Action<TagDefinition> TagAdded;
            public Action<TagDefinition> TagRemoved;
            public Action<FactionDefinition> FactionAdded;
            public Action<FactionDefinition> FactionRemoved;
        }

        private static readonly IComparer<EntityModel> ById = Comparer<EntityModel>.Create((a, b) => a.Id.Hash.CompareTo(b.Id.Hash));
        private static readonly IComparer<SpatialHit> ByDistance = Comparer<SpatialHit>.Create((a, b) => a.Distance.CompareTo(b.Distance));

        private readonly TagRegistry _registry;
        private readonly Func<ISpatialQuery> _spatial;
        private readonly Dictionary<EntityModel, Entry> _entries = new Dictionary<EntityModel, Entry>();
        private readonly Dictionary<TagDefinition, List<EntityModel>> _byTag = new Dictionary<TagDefinition, List<EntityModel>>();
        private readonly Dictionary<FactionDefinition, List<EntityModel>> _byFaction = new Dictionary<FactionDefinition, List<EntityModel>>();
        private readonly HashSet<EntityModel> _seen = new HashSet<EntityModel>();
        private readonly SpatialHit[] _hits = new SpatialHit[128];

        /// <param name="registry">The tag numbering, used to find the tags that sit below a wanted tag.</param>
        /// <param name="spatial">Gives the spatial query when a radius search needs it (the session's), or null for none.</param>
        public EntityQueryService(TagRegistry registry, Func<ISpatialQuery> spatial = null) {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _spatial = spatial;
        }

        /// <summary>How many entities are registered.</summary>
        public int Count => _entries.Count;

        public bool Contains(EntityModel model) {
            return model != null && _entries.ContainsKey(model);
        }

        /// <summary>Indexes the model now and keeps the index current until <see cref="Unregister"/> (or its lifetime ends).</summary>
        public void Register(EntityModel model) {
            if (model == null) throw new ArgumentNullException(nameof(model));
            if (_entries.ContainsKey(model)) return;

            var entry = new Entry { Model = model };
            entry.TagAdded = tag => AddTo(_byTag, tag, model);
            entry.TagRemoved = tag => RemoveFrom(_byTag, tag, model);
            entry.FactionAdded = faction => AddTo(_byFaction, faction, model);
            entry.FactionRemoved = faction => RemoveFrom(_byFaction, faction, model);
            _entries[model] = entry;

            var present = new List<TagDefinition>();
            model.Tags.CopyPresentTo(present);
            foreach (var tag in present) AddTo(_byTag, tag, model);
            foreach (var faction in model.Factions.Factions) AddTo(_byFaction, faction, model);

            model.Tags.Added += entry.TagAdded;
            model.Tags.Removed += entry.TagRemoved;
            model.Factions.Added += entry.FactionAdded;
            model.Factions.Removed += entry.FactionRemoved;
        }

        public void Unregister(EntityModel model) {
            Entry entry;
            if (model == null || !_entries.TryGetValue(model, out entry)) return;
            _entries.Remove(model);

            model.Tags.Added -= entry.TagAdded;
            model.Tags.Removed -= entry.TagRemoved;
            model.Factions.Added -= entry.FactionAdded;
            model.Factions.Removed -= entry.FactionRemoved;
            RemoveEverywhere(_byTag, model);
            RemoveEverywhere(_byFaction, model);
        }

        /// <summary>Forgets every entity. For the end of a session.</summary>
        public void Clear() {
            foreach (var entry in new List<Entry>(_entries.Values)) Unregister(entry.Model);
        }

        /// <summary>Adds every registered entity whose tags satisfy the query (parents count), in a fixed order.</summary>
        public void FindByTag(TagQuery query, List<EntityModel> results) {
            if (results == null) throw new ArgumentNullException(nameof(results));
            var start = results.Count;
            _seen.Clear();

            var all = query.All.Tags;
            var any = query.Any.Tags;
            var driver = FirstTag(all);
            if (driver != null) {
                AddCarriersOf(driver, query, results);
            } else if (any.Count > 0) {
                for (var i = 0; i < any.Count; i++) {
                    if (any[i] != null) AddCarriersOf(any[i], query, results);
                }
            } else {
                // Nothing to look up by: only "none of" or an empty query, so every entity is a candidate.
                foreach (var model in _entries.Keys) {
                    if (model.Tags.Matches(query) && _seen.Add(model)) results.Add(model);
                }
            }

            Sort(results, start);
        }

        /// <summary>Adds every registered entity on the faction, in a fixed order.</summary>
        public void FindByFaction(FactionDefinition faction, List<EntityModel> results) {
            FindByFaction(faction, default, results);
        }

        /// <summary>Adds every registered entity on the faction whose tags also satisfy the query.</summary>
        public void FindByFaction(FactionDefinition faction, TagQuery query, List<EntityModel> results) {
            if (results == null) throw new ArgumentNullException(nameof(results));
            List<EntityModel> members;
            if (faction == null || !_byFaction.TryGetValue(faction, out members)) return;

            var start = results.Count;
            foreach (var model in members) {
                if (model.Tags.Matches(query)) results.Add(model);
            }
            Sort(results, start);
        }

        /// <summary>
        /// Adds every entity with a body within the radius whose tags satisfy the query, nearest first. The search asks
        /// <see cref="ISpatialQuery"/>, so an entity with no view is never found this way (use <see cref="FindByTag"/>).
        /// </summary>
        public void FindInRadius(Vector3 position, float radius, TagQuery query, List<EntityModel> results) {
            if (results == null) throw new ArgumentNullException(nameof(results));
            var spatial = _spatial != null ? _spatial() : null;
            if (spatial == null) throw new InvalidOperationException("There is no spatial query for a radius search.");

            var count = spatial.Overlap(SpatialShape.Circle(position, radius), QueryFilter.Everything, _hits);
            Array.Sort(_hits, 0, count, ByDistance);

            _seen.Clear();
            for (var i = 0; i < count; i++) {
                var receiver = _hits[i].Receiver;
                var entity = receiver != null ? receiver.GetComponentInParent<Entity>() : null;
                var model = entity != null ? entity.Model : null;
                if (model == null || !_entries.ContainsKey(model) || !model.Tags.Matches(query) || !_seen.Add(model)) continue;
                results.Add(model);
            }
        }

        private void AddCarriersOf(TagDefinition wanted, TagQuery query, List<EntityModel> results) {
            // A wanted tag is also carried by anything holding one of its children, so look at every tag at or below it.
            for (var i = 0; i < _registry.Count; i++) {
                var tag = _registry.TagAt(i);
                List<EntityModel> carriers;
                if (!tag.IsOrDescendsFrom(wanted) || !_byTag.TryGetValue(tag, out carriers)) continue;
                foreach (var model in carriers) {
                    if (model.Tags.Matches(query) && _seen.Add(model)) results.Add(model);
                }
            }
        }

        private static TagDefinition FirstTag(IReadOnlyList<TagDefinition> tags) {
            for (var i = 0; i < tags.Count; i++) {
                if (tags[i] != null) return tags[i];
            }
            return null;
        }

        private static void Sort(List<EntityModel> results, int start) {
            if (results.Count - start > 1) results.Sort(start, results.Count - start, ById);
        }

        private static void AddTo<TKey>(Dictionary<TKey, List<EntityModel>> index, TKey key, EntityModel model) {
            List<EntityModel> list;
            if (!index.TryGetValue(key, out list)) {
                list = new List<EntityModel>();
                index[key] = list;
            }
            if (!list.Contains(model)) list.Add(model);
        }

        private static void RemoveFrom<TKey>(Dictionary<TKey, List<EntityModel>> index, TKey key, EntityModel model) {
            List<EntityModel> list;
            if (index.TryGetValue(key, out list)) list.Remove(model);
        }

        private static void RemoveEverywhere<TKey>(Dictionary<TKey, List<EntityModel>> index, EntityModel model) {
            foreach (var list in index.Values) list.Remove(model);
        }
    }
}
