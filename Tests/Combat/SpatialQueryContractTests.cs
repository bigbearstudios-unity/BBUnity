using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Combat.Tests {

    /// <summary>What every <see cref="ISpatialQuery"/> must do. The null dimension and the 2D implementation both run it.</summary>
    public abstract class SpatialQueryContractTests {

        private const int Ignored = 0;
        private const int Other = 1;

        protected ISpatialQuery Query;

        /// <summary>Makes a body at a position the query can find (a collider in 2D, a list entry in the stub).</summary>
        protected abstract GameObject MakeBody(string name, Vector3 position, int layer);

        [TearDown]
        public void TearDown() {
            TestUtilities.DestroyRootObjectsInScene();
        }

        private readonly SpatialHit[] _buffer = new SpatialHit[8];

        [Test]
        public void A_circle_finds_what_is_inside_and_not_what_is_outside() {
            GameObject near = MakeBody("near", new Vector3(1f, 0f, 0f), Ignored);
            MakeBody("far", new Vector3(10f, 0f, 0f), Ignored);

            int count = Query.Overlap(SpatialShape.Circle(Vector3.zero, 2f), QueryFilter.Everything, _buffer);

            Assert.That(count, Is.EqualTo(1));
            Assert.That(_buffer[0].Receiver, Is.SameAs(near));
            Assert.That(_buffer[0].Distance, Is.GreaterThanOrEqualTo(0f).And.LessThanOrEqualTo(2f));
        }

        [Test]
        public void A_box_finds_what_is_inside_and_not_what_is_outside() {
            GameObject inside = MakeBody("inside", new Vector3(1f, 1f, 0f), Ignored);
            MakeBody("outside", new Vector3(8f, 0f, 0f), Ignored);

            int count = Query.Overlap(SpatialShape.Box(Vector3.zero, new Vector3(4f, 4f, 1f)), QueryFilter.Everything, _buffer);

            Assert.That(count, Is.EqualTo(1));
            Assert.That(_buffer[0].Receiver, Is.SameAs(inside));
        }

        [Test]
        public void The_filter_leaves_out_other_layers_and_the_ignored_object() {
            GameObject wanted = MakeBody("wanted", new Vector3(0.5f, 0f, 0f), Ignored);
            MakeBody("wrong layer", new Vector3(-0.5f, 0f, 0f), Other);
            GameObject asker = MakeBody("asker", new Vector3(0f, 0.5f, 0f), Ignored);

            int count = Query.Overlap(SpatialShape.Circle(Vector3.zero, 2f), new QueryFilter(1 << Ignored, false, asker), _buffer);

            Assert.That(count, Is.EqualTo(1));
            Assert.That(_buffer[0].Receiver, Is.SameAs(wanted));
        }

        [Test]
        public void A_full_buffer_is_filled_and_not_overrun() {
            for (int i = 0; i < 5; i++) { MakeBody("body " + i, new Vector3(i * 0.1f, 0f, 0f), Ignored); }
            var small = new SpatialHit[3];

            int count = Query.Overlap(SpatialShape.Circle(Vector3.zero, 3f), QueryFilter.Everything, small);

            Assert.That(count, Is.EqualTo(3));
        }

        [Test]
        public void Nearest_returns_the_closest_within_range_and_nothing_beyond_it() {
            MakeBody("farther", new Vector3(4f, 0f, 0f), Ignored);
            GameObject closest = MakeBody("closest", new Vector3(2f, 0f, 0f), Ignored);

            Assert.That(Query.Nearest(Vector3.zero, 10f, QueryFilter.Everything, out SpatialHit hit), Is.True);
            Assert.That(hit.Receiver, Is.SameAs(closest));

            Assert.That(Query.Nearest(Vector3.zero, 0.5f, QueryFilter.Everything, out SpatialHit none), Is.False);
            Assert.That(none.Receiver, Is.Null);
        }

        [Test]
        public void A_ray_finds_what_it_passes_nearest_first_and_not_what_is_beyond_its_length_or_off_its_line() {
            GameObject far = MakeBody("far", new Vector3(6f, 0f, 0f), Ignored);
            GameObject near = MakeBody("near", new Vector3(3f, 0f, 0f), Ignored);
            MakeBody("too far", new Vector3(20f, 0f, 0f), Ignored);
            MakeBody("off the line", new Vector3(4f, 3f, 0f), Ignored);

            int count = Query.Sweep(SpatialShape.Circle(Vector3.zero, 0f), Vector3.right, 10f, QueryFilter.Everything, _buffer);

            Assert.That(count, Is.EqualTo(2));
            Assert.That(_buffer[0].Receiver, Is.SameAs(near));
            Assert.That(_buffer[1].Receiver, Is.SameAs(far));
            Assert.That(_buffer[0].Distance, Is.EqualTo(2.75f).Within(0.05f), "to the near edge of a body of radius 0.25");
            Assert.That(_buffer[0].Normal.x, Is.LessThan(-0.5f), "the surface faces back along the ray");
        }

        [Test]
        public void A_swept_circle_also_touches_what_a_thin_ray_would_miss() {
            GameObject beside = MakeBody("beside", new Vector3(3f, 0.6f, 0f), Ignored);

            int ray = Query.Sweep(SpatialShape.Circle(Vector3.zero, 0f), Vector3.right, 10f, QueryFilter.Everything, _buffer);
            int fat = Query.Sweep(SpatialShape.Circle(Vector3.zero, 0.5f), Vector3.right, 10f, QueryFilter.Everything, _buffer);

            Assert.That(ray, Is.EqualTo(0));
            Assert.That(fat, Is.EqualTo(1));
            Assert.That(_buffer[0].Receiver, Is.SameAs(beside));
        }

        [Test]
        public void A_sweep_leaves_out_other_layers_and_the_ignored_object() {
            GameObject wanted = MakeBody("wanted", new Vector3(5f, 0f, 0f), Ignored);
            MakeBody("wrong layer", new Vector3(3f, 0f, 0f), Other);
            GameObject asker = MakeBody("asker", new Vector3(2f, 0f, 0f), Ignored);

            int count = Query.Sweep(SpatialShape.Circle(Vector3.zero, 0f), Vector3.right, 10f, new QueryFilter(1 << Ignored, false, asker), _buffer);

            Assert.That(count, Is.EqualTo(1));
            Assert.That(_buffer[0].Receiver, Is.SameAs(wanted));
        }

        [Test]
        public void A_sweep_with_a_full_buffer_keeps_the_nearest() {
            for (int i = 0; i < 10; i++) { MakeBody("body" + i, new Vector3(2f + i, 0f, 0f), Ignored); }

            int count = Query.Sweep(SpatialShape.Circle(Vector3.zero, 0f), Vector3.right, 20f, QueryFilter.Everything, _buffer);

            Assert.That(count, Is.EqualTo(_buffer.Length));
            Assert.That(_buffer[0].Distance, Is.LessThan(_buffer[count - 1].Distance));
            Assert.That(_buffer[count - 1].Distance, Is.LessThan(2f + _buffer.Length + 0.1f), "the eight nearest, not the first eight found");
        }

        [Test]
        public void A_query_allocates_nothing() {
            MakeBody("a", new Vector3(1f, 0f, 0f), Ignored);
            MakeBody("b", new Vector3(2f, 0f, 0f), Ignored);
            SpatialShape circle = SpatialShape.Circle(Vector3.zero, 5f);
            QueryFilter everything = QueryFilter.Everything;
            SpatialHit[] buffer = _buffer;
            ISpatialQuery query = Query;

            AllocationAssert.AssertNoAllocations(() => {
                query.Overlap(circle, everything, buffer);
                query.Nearest(Vector3.zero, 5f, everything, out SpatialHit _);
            });
        }
    }

    public class NullSpatialQueryTests : SpatialQueryContractTests {

        [SetUp]
        public void SetUp() {
            Query = new NullSpatialQuery();
        }

        protected override GameObject MakeBody(string name, Vector3 position, int layer) {
            GameObject body = TestUtilities.CreateGameObject(name: name);
            body.layer = layer;
            ((NullSpatialQuery)Query).Add(body, position, 0.25f);
            return body;
        }

        [Test]
        public void The_test_game_session_answers_spatial_questions_from_the_stub() {
            using (var game = TestGame.Create()) {
                GameObject body = TestUtilities.CreateGameObject(name: "body");
                game.Spatial.Add(body, Vector3.one, 0.5f);

                Assert.That(game.Session.Spatial, Is.SameAs(game.Spatial));
                Assert.That(game.Session.Spatial.Nearest(Vector3.zero, 5f, QueryFilter.Everything, out SpatialHit hit), Is.True);
                Assert.That(hit.Receiver, Is.SameAs(body));
            }
        }
    }

    public class SpatialQuery2DTests : SpatialQueryContractTests {

        [SetUp]
        public void SetUp() {
            Query = new SpatialQuery2D();
        }

        protected override GameObject MakeBody(string name, Vector3 position, int layer) {
            GameObject body = TestUtilities.CreateGameObject(name: name);
            body.layer = layer;
            body.transform.position = position;
            body.AddComponent<CircleCollider2D>().radius = 0.25f;
            Physics2D.SyncTransforms();
            return body;
        }

        [Test]
        public void With_no_session_default_the_session_creates_the_2D_query_once() {
            using (var game = TestGame.Create(startSession: false)) {
                GameSession session = game.Root.StartSession(game.ClockSource, 1);

                Assert.That(session.Spatial, Is.TypeOf<SpatialQuery2D>());
                Assert.That(session.Spatial, Is.SameAs(session.Spatial));
            }
        }
    }
}
