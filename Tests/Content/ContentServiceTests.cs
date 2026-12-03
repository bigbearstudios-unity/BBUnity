using System;
using System.Collections.Generic;
using BBUnity.Diagnostics;
using BBUnity.Events;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BBUnity.Content.Tests {

    public class ContentServiceTests {

        /// <summary>A provider with keys and controllable latency: loads wait in <see cref="Waiting"/> until the test finishes them.</summary>
        private sealed class FakeProvider : IContentProvider {

            public readonly Dictionary<string, UnityEngine.Object> Assets = new Dictionary<string, UnityEngine.Object>();
            public readonly List<(ContentAddress Address, Action<UnityEngine.Object, string> Done)> Waiting = new List<(ContentAddress, Action<UnityEngine.Object, string>)>();
            public bool Manual;
            public int Loads;
            public int Releases;

            public string Name => "Fake";

            public void Load(ContentAddress address, Action<UnityEngine.Object, string> completed) {
                Loads++;
                if (Manual) { Waiting.Add((address, completed)); }
                else { Answer(address, completed); }
            }

            public void Release(ContentAddress address, UnityEngine.Object asset) {
                Releases++;
            }

            public void FinishAll() {
                var waiting = Waiting.ToArray();
                Waiting.Clear();
                foreach (var load in waiting) { Answer(load.Address, load.Done); }
            }

            private void Answer(ContentAddress address, Action<UnityEngine.Object, string> completed) {
                if (Assets.TryGetValue(address.Key, out UnityEngine.Object asset)) { completed(asset, null); }
                else { completed(null, "no such key"); }
            }
        }

        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private Lifetime _lifetime;
        private FakeProvider _provider;
        private EventBus _bus;
        private ContentService _content;
        private ContentOwner _owner;
        private BBLog _log;
        private RingBufferSink _logged;

        // The service logs to this instead of the console; a test asserts on _logged.
        private ContentService Direct() {
            return new ContentService(new DirectContentProvider(), null, _log);
        }

        private void AssertLogged(string pattern) {
            Assert.That(_logged.Snapshot().ConvertAll(e => e.Message), Has.Some.Match(pattern));
        }

        [SetUp]
        public void SetUp() {
            _lifetime = Lifetime.CreateRoot(LifetimeKind.Level);
            _provider = new FakeProvider();
            _bus = new EventBus();
            _logged = new RingBufferSink();
            _log = new BBLog(LogLevel.Warning);
            _log.AddSink(_logged);
            _content = new ContentService(_provider, _bus, _log);
            _owner = _content.CreateOwner("test", _lifetime);
        }

        [TearDown]
        public void TearDown() {
            _lifetime.End();
            foreach (var made in _made) { if (made != null) UnityEngine.Object.DestroyImmediate(made); }
            _made.Clear();
        }

        private Texture2D Texture(string key = null) {
            var texture = new Texture2D(1, 1);
            _made.Add(texture);
            if (key != null) { _provider.Assets[key] = texture; }
            return texture;
        }

        [Test]
        public void The_direct_provider_loads_at_once_and_returns_the_referenced_object() {
            var content = Direct();
            var texture = Texture();

            var handle = content.LoadAsync(new AssetRef<Texture2D>(texture), _owner);

            Assert.That(handle.Status, Is.EqualTo(ContentStatus.Loaded));
            Assert.That(handle.Asset, Is.SameAs(texture));
        }

        [Test]
        public void An_empty_reference_gives_a_failed_handle_that_holds_nothing() {
            var handle = _content.LoadAsync(default(AssetRef<Texture2D>), _owner);

            Assert.That(handle.Status, Is.EqualTo(ContentStatus.Failed));
            Assert.That(_provider.Loads, Is.EqualTo(0));
            Assert.That(_content.AssetCount, Is.EqualTo(0));
            handle.Release();
        }

        [Test]
        public void Two_loads_of_one_key_share_one_provider_load_and_the_last_release_frees_it() {
            Texture("a");
            var reference = AssetRef<Texture2D>.FromKey("a");
            var other = _content.CreateOwner("other", _lifetime);

            var first = _content.LoadAsync(reference, _owner);
            var second = _content.LoadAsync(reference, other);

            Assert.That(_provider.Loads, Is.EqualTo(1));
            Assert.That(_content.ReferenceCount(reference), Is.EqualTo(2));
            Assert.That(second.Asset, Is.SameAs(first.Asset));

            first.Release();
            Assert.That(_provider.Releases, Is.EqualTo(0));
            Assert.That(_content.ReferenceCount(reference), Is.EqualTo(1));

            second.Release();
            Assert.That(_provider.Releases, Is.EqualTo(1));
            Assert.That(_content.AssetCount, Is.EqualTo(0));
        }

        [Test]
        public void Releasing_a_handle_twice_counts_once() {
            Texture("a");
            var reference = AssetRef<Texture2D>.FromKey("a");
            var first = _content.LoadAsync(reference, _owner);
            var second = _content.LoadAsync(reference, _owner);

            first.Release();
            first.Release();

            Assert.That(_content.ReferenceCount(reference), Is.EqualTo(1));
            Assert.That(_provider.Releases, Is.EqualTo(0));
            Assert.That(second.Status, Is.EqualTo(ContentStatus.Loaded));
        }

        [Test]
        public void A_slow_load_is_pending_until_the_provider_finishes_and_then_calls_back_once() {
            Texture("a");
            _provider.Manual = true;
            var calls = 0;

            var handle = _content.LoadAsync(AssetRef<Texture2D>.FromKey("a"), _owner);
            handle.OnCompleted(h => calls++);
            Assert.That(handle.Status, Is.EqualTo(ContentStatus.Pending));
            Assert.That(handle.Asset, Is.Null);

            _provider.FinishAll();

            Assert.That(handle.Status, Is.EqualTo(ContentStatus.Loaded));
            Assert.That(handle.Asset, Is.Not.Null);
            Assert.That(calls, Is.EqualTo(1));

            handle.OnCompleted(h => calls++);
            Assert.That(calls, Is.EqualTo(2), "a callback added after completion runs at once");
        }

        [Test]
        public void Releasing_while_pending_cancels_the_load_and_gives_the_result_back_when_it_arrives() {
            Texture("a");
            _provider.Manual = true;
            var calls = 0;
            var handle = _content.LoadAsync(AssetRef<Texture2D>.FromKey("a"), _owner);
            handle.OnCompleted(h => calls++);

            handle.Release();
            _provider.FinishAll();

            Assert.That(calls, Is.EqualTo(0));
            Assert.That(handle.Status, Is.EqualTo(ContentStatus.Released));
            Assert.That(_provider.Releases, Is.EqualTo(1));
            Assert.That(_content.AssetCount, Is.EqualTo(0));
        }

        [Test]
        public void An_owner_whose_lifetime_ends_releases_everything_it_holds_and_cancels_pending_loads() {
            Texture("a");
            Texture("b");
            var loaded = _content.LoadAsync(AssetRef<Texture2D>.FromKey("a"), _owner);
            _provider.Manual = true;
            var pending = _content.LoadAsync(AssetRef<Texture2D>.FromKey("b"), _owner);

            _lifetime.End();
            _provider.FinishAll();

            Assert.That(loaded.Status, Is.EqualTo(ContentStatus.Released));
            Assert.That(pending.Status, Is.EqualTo(ContentStatus.Released));
            Assert.That(_provider.Releases, Is.EqualTo(2));
            Assert.That(_content.AssetCount, Is.EqualTo(0));
            Assert.That(_content.DescribeHeldLoads(), Is.Empty);
        }

        [Test]
        public void An_owner_that_has_already_ended_gets_a_released_handle_and_starts_no_load() {
            Texture("a");
            _lifetime.End();

            var handle = _content.LoadAsync(AssetRef<Texture2D>.FromKey("a"), _owner);

            Assert.That(handle.Status, Is.EqualTo(ContentStatus.Released));
            Assert.That(_provider.Loads, Is.EqualTo(0));
        }

        [Test]
        public void ReleaseAll_gives_back_only_that_owners_loads() {
            Texture("a");
            var reference = AssetRef<Texture2D>.FromKey("a");
            var other = _content.CreateOwner("other", _lifetime);
            var mine = _content.LoadAsync(reference, _owner);
            var theirs = _content.LoadAsync(reference, other);

            _owner.ReleaseAll();

            Assert.That(mine.Status, Is.EqualTo(ContentStatus.Released));
            Assert.That(theirs.Status, Is.EqualTo(ContentStatus.Loaded));
            Assert.That(_provider.Releases, Is.EqualTo(0));
        }

        [Test]
        public void A_failed_load_reports_once_keeps_nothing_and_is_tried_again_on_the_next_request() {
            var failures = new List<ContentLoadFailed>();
            _bus.Subscribe<ContentLoadFailed>(_lifetime, failures.Add);
            var reference = AssetRef<Texture2D>.FromKey("missing");

            var first = _content.LoadAsync(reference, _owner);
            AssertLogged("could not load 'missing'");

            Assert.That(first.Status, Is.EqualTo(ContentStatus.Failed));
            Assert.That(first.Error, Is.EqualTo("no such key"));
            Assert.That(first.Asset, Is.Null);
            Assert.That(failures.Count, Is.EqualTo(1));
            Assert.That(_content.AssetCount, Is.EqualTo(0));

            Texture("missing");
            var second = _content.LoadAsync(reference, _owner);

            Assert.That(second.Status, Is.EqualTo(ContentStatus.Loaded));
            Assert.That(_provider.Loads, Is.EqualTo(2));
        }

        [Test]
        public void The_direct_provider_fails_a_key_it_cannot_load() {
            var content = Direct();

            var handle = content.LoadAsync(AssetRef<Texture2D>.FromKey("nokey"), _owner);
            AssertLogged("could not load 'nokey'");

            Assert.That(handle.Status, Is.EqualTo(ContentStatus.Failed));
        }

        [Test]
        public void An_asset_of_the_wrong_type_fails_that_handle_only() {
            Texture("a");

            var wrong = _content.LoadAsync(AssetRef<Material>.FromKey("a"), _owner);
            var right = _content.LoadAsync(AssetRef<Texture2D>.FromKey("a"), _owner);

            Assert.That(wrong.Status, Is.EqualTo(ContentStatus.Failed));
            StringAssert.Contains("not a Material", wrong.Error);
            Assert.That(right.Status, Is.EqualTo(ContentStatus.Loaded));
        }

        [Test]
        public void TryGet_answers_only_for_an_asset_that_is_already_loaded() {
            var texture = Texture("a");
            var reference = AssetRef<Texture2D>.FromKey("a");

            Assert.That(_content.TryGet(reference, out Texture2D none), Is.False);
            Assert.That(_provider.Loads, Is.EqualTo(0), "TryGet never loads");

            _content.LoadAsync(reference, _owner);

            Assert.That(_content.TryGet(reference, out Texture2D found), Is.True);
            Assert.That(found, Is.SameAs(texture));
        }

        [Test]
        public void A_handle_can_be_awaited_through_its_awaiter() {
            Texture("a");
            _provider.Manual = true;
            var handle = _content.LoadAsync(AssetRef<Texture2D>.FromKey("a"), _owner);
            var awaiter = handle.GetAwaiter();
            var resumed = false;

            Assert.That(awaiter.IsCompleted, Is.False);
            awaiter.OnCompleted(() => resumed = true);
            _provider.FinishAll();

            Assert.That(resumed, Is.True);
            Assert.That(awaiter.IsCompleted, Is.True);
            Assert.That(awaiter.GetResult(), Is.Not.Null);
        }

        // ---- preload sets ----

        private static PreloadSet SetOf(PreloadPriority priority, params string[] keys) {
            var refs = new List<AssetRef<UnityEngine.Object>>();
            foreach (var key in keys) { refs.Add(AssetRef<UnityEngine.Object>.FromKey(key)); }
            return new PreloadSet(priority, refs);
        }

        [Test]
        public void An_empty_preload_set_is_done_at_once() {
            var preload = _content.PreloadAsync(new PreloadSet(), _owner);

            Assert.That(preload.IsDone, Is.True);
            Assert.That(preload.Progress, Is.EqualTo(1f));
        }

        [Test]
        public void A_preload_reports_progress_and_completes_when_every_load_has_finished() {
            Texture("a");
            Texture("b");
            _provider.Manual = true;
            var done = 0;

            var preload = _content.PreloadAsync(SetOf(PreloadPriority.Required, "a", "b"), _owner);
            preload.OnCompleted(() => done++);

            Assert.That(preload.Total, Is.EqualTo(2));
            Assert.That(preload.Progress, Is.EqualTo(0f));

            var first = _provider.Waiting[0];
            _provider.Waiting.RemoveAt(0);
            first.Done(_provider.Assets[first.Address.Key], null);
            Assert.That(preload.Progress, Is.EqualTo(0.5f));
            Assert.That(done, Is.EqualTo(0));

            _provider.FinishAll();
            Assert.That(preload.IsDone, Is.True);
            Assert.That(done, Is.EqualTo(1));
            Assert.That(preload.Failed, Is.EqualTo(0));
        }

        [Test]
        public void A_direct_preload_is_done_when_it_returns_and_releasing_it_gives_every_load_back() {
            var content = Direct();
            var refs = new List<AssetRef<UnityEngine.Object>> { new AssetRef<UnityEngine.Object>(Texture()), new AssetRef<UnityEngine.Object>(Texture()) };

            var preload = content.PreloadAsync(new PreloadSet(PreloadPriority.Wanted, refs), _owner);

            Assert.That(preload.IsDone, Is.True);
            Assert.That(content.AssetCount, Is.EqualTo(2));

            preload.Release();
            Assert.That(content.AssetCount, Is.EqualTo(0));
        }

        [Test]
        public void A_preload_counts_a_failed_load_as_finished_and_reports_it() {
            Texture("a");

            var preload = _content.PreloadAsync(SetOf(PreloadPriority.Required, "a", "nope"), _owner);
            AssertLogged("could not load 'nope'");

            Assert.That(preload.IsDone, Is.True);
            Assert.That(preload.Failed, Is.EqualTo(1));
        }

        [Test]
        public void Merging_sets_drops_duplicates_and_is_required_if_any_part_is() {
            var merged = PreloadSet.Merge(
                SetOf(PreloadPriority.Wanted, "a", "b"),
                SetOf(PreloadPriority.Required, "b", "c"),
                null);

            Assert.That(merged.Count, Is.EqualTo(3));
            Assert.That(merged.Priority, Is.EqualTo(PreloadPriority.Required));
            Assert.That(PreloadSet.Merge(SetOf(PreloadPriority.Wanted, "a")).Priority, Is.EqualTo(PreloadPriority.Wanted));
        }

        // ---- the facade ----

        [Test]
        public void The_game_root_has_a_direct_content_service_reached_through_the_facade() {
            using (var game = BBUnity.TestSupport.TestGame.Create()) {
                Assert.That(Game.Content, Is.SameAs(game.Root.Content));
                Assert.That(Game.Content.Provider, Is.TypeOf<DirectContentProvider>());

                var owner = Game.Content.CreateOwner("session", game.Session.Lifetime);
                var texture = Texture();
                var handle = new AssetRef<Texture2D>(texture).LoadAsync(owner);

                Assert.That(handle.Asset, Is.SameAs(texture));

                game.Session.End();
                Assert.That(handle.Status, Is.EqualTo(ContentStatus.Released));
            }
        }

        [Test]
        public void A_reference_holds_a_direct_object_or_a_key_and_knows_which() {
            var texture = Texture();

            Assert.That(new AssetRef<Texture2D>(texture).IsDirect, Is.True);
            Assert.That(AssetRef<Texture2D>.FromKey("k").IsDirect, Is.False);
            Assert.That(AssetRef<Texture2D>.FromKey("k").HasValue, Is.True);
            Assert.That(default(AssetRef<Texture2D>).HasValue, Is.False);
            Assert.That(AssetRef<Texture2D>.FromKey("k").Version, Is.EqualTo(1));
        }
    }
}
