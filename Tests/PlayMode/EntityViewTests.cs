using BBUnity.Entities;
using BBUnity.Identity;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Entities.Tests {

    public class EntityViewTests {

        private IdentityRegistry _registry;
        private IdentityRegistry _previous;
        private GameClock _clock;
        private Lifetime _session;
        private GameObject _go;

        [SetUp]
        public void SetUp() {
            _previous = IdentityRegistry.Current;
            _registry = new IdentityRegistry();
            IdentityRegistry.Current = _registry;
            _clock = new GameClock(new ManualClockSource(0.1f, 0.02f));
            _session = Lifetime.CreateRoot(LifetimeKind.Session);
            _go = new GameObject("entity");
        }

        [TearDown]
        public void TearDown() {
            IdentityRegistry.Current = _previous;
            if (_go != null) Object.DestroyImmediate(_go);
        }

        private Entity2D MakeEntity(UniqueId id) {
            var entity = _go.AddComponent<Entity2D>();
            entity.AssignId(id);
            return entity;
        }

        [Test]
        public void An_entity_without_a_model_runs_at_the_normal_pace_and_registers_itself() {
            var id = UniqueId.FromKey("base.plain");
            var entity = MakeEntity(id);

            Assert.That(entity.Model, Is.Null);
            Assert.That(entity.TimeScale, Is.EqualTo(1f));
            Assert.That(_registry.Find(id), Is.SameAs(entity));
        }

        [Test]
        public void Creating_a_model_hands_the_id_to_the_model_and_the_view_forwards_its_time_scale() {
            var id = UniqueId.FromKey("base.hosted");
            var entity = MakeEntity(id);

            var model = entity.CreateModel(_session, _clock, _registry);

            Assert.That(entity.Model, Is.SameAs(model));
            Assert.That(model.View, Is.SameAs(entity));
            Assert.That(_registry.Find(id), Is.SameAs(model));
            model.TimeScales.Push(UniqueId.FromKey("test.slow"), 0.25f);
            Assert.That(entity.TimeScale, Is.EqualTo(0.25f));
            Assert.That(_clock.DeltaFor(entity), Is.EqualTo(0.025f).Within(1e-6f));
        }

        [Test]
        public void Destroying_the_model_detaches_the_view_and_the_registry_forgets_the_id() {
            var id = UniqueId.FromKey("base.despawn");
            var entity = MakeEntity(id);
            var model = entity.CreateModel(_session, _clock, _registry);

            model.Destroy();

            Assert.That(entity.Model, Is.Null);
            Assert.That(entity.TimeScale, Is.EqualTo(1f));
            Assert.That(new EntityRef(id).TryGet(_registry, out _), Is.False);
        }

        [Test]
        public void An_entity_ref_finds_the_view_of_a_hosted_entity() {
            var id = UniqueId.FromKey("base.ref");
            var entity = MakeEntity(id);
            entity.CreateModel(_session, _clock, _registry);
            Entity view;
            Assert.That(new EntityRef(id).TryGetView(_registry, out view), Is.True);
            Assert.That(view, Is.SameAs(entity));
        }

        [Test]
        public void A_builder_can_attach_a_model_it_created_to_a_view_with_no_id() {
            var entity = _go.AddComponent<Entity2D>();
            var model = new EntityModel(UniqueId.New(), null, _session, _clock, _registry);

            entity.Attach(model);

            Assert.That(entity.Model, Is.SameAs(model));
            Assert.That(model.View, Is.SameAs(entity));
            Assert.That(_registry.Find(model.Id), Is.SameAs(model));
        }

        [Test]
        public void Detaching_leaves_the_model_alive_with_no_view() {
            var entity = MakeEntity(UniqueId.FromKey("base.detach"));
            var model = entity.CreateModel(_session, _clock, _registry);
            entity.Detach();
            Assert.That(model.IsAlive, Is.True);
            Assert.That(model.View, Is.Null);
            Assert.That(entity.Model, Is.Null);
        }

        [Test]
        public void Creating_a_model_needs_an_id_and_only_one_model_is_allowed() {
            var entity = _go.AddComponent<Entity2D>();
            Assert.Throws<System.InvalidOperationException>(() => entity.CreateModel(_session, _clock, _registry));
            entity.AssignId(UniqueId.New());
            entity.CreateModel(_session, _clock, _registry);
            Assert.Throws<System.InvalidOperationException>(() => entity.CreateModel(_session, _clock, _registry));
        }

        [Test]
        public void Attaching_a_destroyed_model_is_rejected() {
            var entity = _go.AddComponent<Entity2D>();
            var model = new EntityModel(UniqueId.New(), null, _session, _clock, _registry);
            model.Destroy();
            Assert.Throws<System.ArgumentException>(() => entity.Attach(model));
        }

        [Test]
        public void Ending_the_session_destroys_the_hosted_model_and_detaches_the_view() {
            var entity = MakeEntity(UniqueId.FromKey("base.session"));
            entity.CreateModel(_session, _clock, _registry);
            _session.End();
            Assert.That(entity.Model, Is.Null);
            Assert.That(_registry.Count, Is.EqualTo(0));   // the despawned view does not register in the dead entity's place
        }
    }
}
