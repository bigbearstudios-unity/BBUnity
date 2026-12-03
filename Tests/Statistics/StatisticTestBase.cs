using System.Collections.Generic;
using System.Reflection;
using BBUnity.Entities;
using BBUnity.Entities.Building;
using BBUnity.Identity;
using BBUnity.Tags;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Statistics.Tests {

    /// <summary>Builds definitions and entities for the statistics tests, and throws them away afterwards.</summary>
    public abstract class StatisticTestBase {

        private readonly List<Object> _made = new List<Object>();
        private int _models;

        [TearDown]
        public void TearDownMade() {
            foreach (var made in _made) { if (made != null) Object.DestroyImmediate(made); }
            _made.Clear();
        }

        protected static void Set(object target, string field, object value) {
            for (var type = target.GetType(); type != null; type = type.BaseType) {
                var info = type.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (info != null) { info.SetValue(target, value); return; }
            }
            throw new System.ArgumentException("No field " + field + " on " + target.GetType().Name);
        }

        /// <summary>Keeps an asset made by a test so it is destroyed afterwards, and returns it.</summary>
        protected T Made<T>(T asset) where T : Object {
            _made.Add(asset);
            return asset;
        }

        protected static UniqueId Source(string key) { return UniqueId.FromKey("test.source." + key); }

        protected ValueStatisticDefinition Value(string name, float baseValue = 10f, params StatisticTrait[] traits) {
            var definition = ScriptableObject.CreateInstance<ValueStatisticDefinition>();
            definition.name = name;
            Set(definition, "_uniqueId", UniqueId.FromKey("test.stat." + name));
            Set(definition, "_baseValue", baseValue);
            Set(definition, "_numberKind", NumberKind.Float);
            foreach (var trait in traits) definition.AddTrait(trait);
            _made.Add(definition);
            return definition;
        }

        protected ResourceStatisticDefinition Resource(string name, float max = 100f, params StatisticTrait[] traits) {
            var definition = ScriptableObject.CreateInstance<ResourceStatisticDefinition>();
            definition.name = name;
            Set(definition, "_uniqueId", UniqueId.FromKey("test.stat." + name));
            Set(definition, "_baseMaximum", max);
            Set(definition, "_numberKind", NumberKind.Float);
            foreach (var trait in traits) definition.AddTrait(trait);
            _made.Add(definition);
            return definition;
        }

        protected TagDefinition Tag(string name) {
            var tag = ScriptableObject.CreateInstance<TagDefinition>();
            tag.name = name;
            _made.Add(tag);
            return tag;
        }

        /// <summary>A statistic set listing these entries.</summary>
        protected StatisticSetDefinition SetOf(IEnumerable<StatisticEntry> entries) {
            var set = ScriptableObject.CreateInstance<StatisticSetDefinition>();
            _made.Add(set);
            foreach (var entry in entries) set.Add(entry);
            return set;
        }

        /// <summary>An entity definition with these traits (and no statistics of its own, unless <paramref name="own"/> lists some).</summary>
        protected EntityDefinition Entity(IEnumerable<StatisticEntry> own, params Composition.Trait[] traits) {
            var entity = ScriptableObject.CreateInstance<EntityDefinition>();
            _made.Add(entity);
            if (own != null) entity.SetStatisticSet(SetOf(own));
            foreach (var trait in traits) entity.AddTrait(trait);
            return entity;
        }

        /// <summary>An entity built from <paramref name="entity"/> the way the game builds one.</summary>
        protected EntityModel Build(TestGame game, EntityDefinition entity) {
            return new EntityModel(UniqueId.FromKey("test.hero." + (++_models)), entity, game.Session.Lifetime, game.Session.Clock,
                game.Session.Identities, game.Root.Tags, game.Root.Events, game.Session.Entities, game.Session.Ticks, game.Session.Random);
        }

        /// <summary>An entity with these statistics, built the way the game builds one (with ticks, the bus and the tag numbering).</summary>
        protected EntityModel Model(TestGame game, params StatisticDefinition[] definitions) {
            var entity = ScriptableObject.CreateInstance<EntityDefinition>();
            _made.Add(entity);
            var entries = new List<StatisticEntry>();
            foreach (var definition in definitions) entries.Add(new StatisticEntry(definition));
            entity.SetStatisticSet(SetOf(entries));
            return new EntityModel(UniqueId.FromKey("test.hero." + (++_models)), entity, game.Session.Lifetime, game.Session.Clock,
                game.Session.Identities, game.Root.Tags, game.Root.Events, game.Session.Entities, game.Session.Ticks, game.Session.Random);
        }
    }
}
