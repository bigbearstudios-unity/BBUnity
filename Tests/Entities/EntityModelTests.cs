using BBUnity.Identity;
using BBUnity.TestSupport;
using NUnit.Framework;

namespace BBUnity.Entities.Tests {

    public class EntityModelTests {

        private IdentityRegistry _registry;
        private GameClock _clock;
        private ManualClockSource _source;
        private Lifetime _session;

        [SetUp]
        public void SetUp() {
            _registry = new IdentityRegistry();
            _source = new ManualClockSource(0.1f, 0.02f);
            _clock = new GameClock(_source);
            _session = Lifetime.CreateRoot(LifetimeKind.Session);
        }

        private EntityModel Make(string key = "base.goblin") {
            return new EntityModel(UniqueId.FromKey(key), null, _session, _clock, _registry);
        }

        [Test]
        public void A_data_only_entity_is_created_found_by_id_and_destroyed_with_no_game_object() {
            var model = Make();

            Assert.That(model.IsAlive, Is.True);
            Assert.That(model.View, Is.Null);
            Assert.That(_registry.Find(model.Id), Is.SameAs(model));
            Assert.That(_registry.Find<EntityModel>(model.Id), Is.SameAs(model));

            model.Destroy();

            Assert.That(model.IsAlive, Is.False);
            Assert.That(_registry.Find(model.Id), Is.Null);
        }

        [Test]
        public void Runtime_only_entities_are_registered_too() {
            var model = new EntityModel(UniqueId.RuntimeOnly(77), null, _session, _clock, _registry);
            Assert.That(_registry.Find(UniqueId.RuntimeOnly(77)), Is.SameAs(model));
        }

        [Test]
        public void Destroying_twice_is_harmless() {
            var model = Make();
            model.Destroy();
            Assert.DoesNotThrow(() => model.Destroy());
        }

        [Test]
        public void Ending_the_owning_lifetime_destroys_every_entity_in_it() {
            var a = Make("base.a");
            var b = Make("base.b");
            _session.End();
            Assert.That(a.IsAlive || b.IsAlive, Is.False);
            Assert.That(_registry.Count, Is.EqualTo(0));
        }

        [Test]
        public void The_entity_lifetime_is_a_child_of_the_owner_and_scopes_its_work() {
            var model = Make();
            var ran = false;
            model.Lifetime.OnEnd(() => ran = true);
            Assert.That(model.Lifetime.Kind, Is.EqualTo(LifetimeKind.Entity));
            Assert.That(model.Lifetime.Parent, Is.SameAs(_session));
            model.Destroy();
            Assert.That(ran, Is.True);
        }

        [Test]
        public void A_model_created_under_an_ended_lifetime_is_dead_and_not_registered() {
            _session.End();
            var model = Make();
            Assert.That(model.IsAlive, Is.False);
            Assert.That(_registry.Find(model.Id), Is.Null);
        }

        [Test]
        public void The_time_scale_stack_scales_the_entity_and_empties_when_it_is_destroyed() {
            var model = Make();
            model.TimeScales.Push(UniqueId.FromKey("test.slow"), 0.5f);
            Assert.That(model.TimeScale, Is.EqualTo(0.5f));
            Assert.That(_clock.DeltaFor(model), Is.EqualTo(0.05f).Within(1e-6f));
            model.Destroy();
            Assert.That(model.TimeScales.Count, Is.EqualTo(0));
        }

        [Test]
        public void A_second_model_with_the_same_id_is_not_registered() {
            var first = Make("base.same");
            EntityModel second;
            using (var failures = new FailureCapture()) {
                second = Make("base.same");
                Assert.That(failures.Messages, Has.Some.Match("Duplicate id"));
            }
            Assert.That(_registry.Find(first.Id), Is.SameAs(first));
            second.Destroy();   // must not remove the first one's entry
            Assert.That(_registry.Find(first.Id), Is.SameAs(first));
        }

        [Test]
        public void A_blank_id_or_missing_dependency_is_rejected() {
            Assert.Throws<System.ArgumentException>(() => new EntityModel(default, null, _session, _clock, _registry));
            Assert.Throws<System.ArgumentNullException>(() => new EntityModel(UniqueId.New(), null, null, _clock, _registry));
            Assert.Throws<System.ArgumentNullException>(() => new EntityModel(UniqueId.New(), null, _session, null, _registry));
            Assert.Throws<System.ArgumentNullException>(() => new EntityModel(UniqueId.New(), null, _session, _clock, null));
        }

        // ---- EntityRef ----

        [Test]
        public void An_entity_ref_resolves_a_live_entity_through_the_registry_or_its_cache() {
            var model = Make();
            EntityModel found;

            Assert.That(new EntityRef(model.Id).TryGet(_registry, out found), Is.True);
            Assert.That(found, Is.SameAs(model));
            Assert.That(new EntityRef(model).TryGet(_registry, out found), Is.True);
            Assert.That(new EntityRef(model).TryGet(null, out found), Is.True);
        }

        [Test]
        public void An_entity_ref_resolves_nothing_after_the_entity_is_destroyed() {
            var model = Make();
            var byId = new EntityRef(model.Id);
            var cached = new EntityRef(model);
            model.Destroy();
            EntityModel found;

            Assert.That(byId.TryGet(_registry, out found), Is.False);
            Assert.That(found, Is.Null);
            Assert.That(cached.TryGet(_registry, out found), Is.False);
        }

        [Test]
        public void An_entity_ref_to_an_unknown_or_blank_id_resolves_nothing_and_does_not_throw() {
            EntityModel found;
            Assert.That(new EntityRef(UniqueId.New()).TryGet(_registry, out found), Is.False);
            Assert.That(default(EntityRef).TryGet(_registry, out found), Is.False);
            Assert.That(default(EntityRef).IsNull, Is.True);
        }

        [Test]
        public void A_ref_to_a_data_only_entity_has_no_view() {
            var model = Make();
            Entity view;
            Assert.That(new EntityRef(model).TryGetView(_registry, out view), Is.False);
            Assert.That(view, Is.Null);
        }

        [Test]
        public void Entity_refs_compare_by_id() {
            var id = UniqueId.FromKey("base.x");
            Assert.That(new EntityRef(id), Is.EqualTo(new EntityRef(id)));
            Assert.That(new EntityRef(id) == new EntityRef(UniqueId.FromKey("base.y")), Is.False);
        }

        [Test]
        public void An_entity_ref_resolves_again_when_the_target_loads_later() {
            var id = UniqueId.FromKey("base.late");
            var reference = new EntityRef(id);
            EntityModel found;
            Assert.That(reference.TryGet(_registry, out found), Is.False);
            var model = new EntityModel(id, null, _session, _clock, _registry);
            Assert.That(reference.TryGet(_registry, out found), Is.True);
            Assert.That(found, Is.SameAs(model));
        }
    }
}
