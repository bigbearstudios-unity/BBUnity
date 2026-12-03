using System.Collections.Generic;
using BBUnity.Controllers;
using BBUnity.Events;
using BBUnity.GameFlow;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.GameFlow.Tests {

    public class PauseServiceTests {

        private TimeController _time;
        private EventBus _events;
        private Lifetime _life;
        private PauseService _pause;
        private List<bool> _changes;

        [SetUp]
        public void SetUp() {
            _time = TestUtilities.CreateGameObject(name: "Time").AddComponent<TimeController>();
            _events = new EventBus();
            _life = Lifetime.CreateRoot(LifetimeKind.Game);
            _pause = new PauseService(_time, _events);
            _changes = new List<bool>();
            _events.Subscribe<PauseChanged>(_life, e => _changes.Add(e.Paused));
        }

        [TearDown]
        public void TearDown() {
            TestUtilities.DestroyRootObjectsInScene();
            Time.timeScale = 1f;
        }

        [Test]
        public void A_request_pauses_time_and_releasing_it_resumes() {
            var owner = new object();
            var request = _pause.Request(owner, PauseReason.Menu);

            Assert.That(_pause.IsPaused, Is.True);
            Assert.That(request.IsActive, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(0f));

            request.Release();

            Assert.That(_pause.IsPaused, Is.False);
            Assert.That(request.IsActive, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [Test]
        public void The_game_stays_paused_until_every_owner_has_released() {
            var menu = _pause.Request(new object(), PauseReason.Menu);
            var overlay = _pause.Request(new object(), PauseReason.Overlay);
            Assert.That(_pause.RequestCount, Is.EqualTo(2));

            menu.Release();
            Assert.That(_pause.IsPaused, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(_pause.IsPausedFor(PauseReason.Overlay), Is.True);
            Assert.That(_pause.IsPausedFor(PauseReason.Menu), Is.False);

            overlay.Release();
            Assert.That(_pause.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [Test]
        public void Releasing_twice_does_not_release_someone_elses_request() {
            var a = _pause.Request(new object(), PauseReason.Menu);
            var b = _pause.Request(new object(), PauseReason.Focus);
            a.Release();
            a.Release();
            Assert.That(b.IsActive, Is.True);
            Assert.That(_pause.IsPaused, Is.True);
        }

        [Test]
        public void ReleaseAll_releases_every_request_of_one_owner_only() {
            var owner = new object();
            _pause.Request(owner, PauseReason.Menu);
            _pause.Request(owner, PauseReason.Debug);
            var other = _pause.Request(new object(), PauseReason.Focus);

            Assert.That(_pause.ReleaseAll(owner), Is.EqualTo(2));
            Assert.That(other.IsActive, Is.True);
            Assert.That(_pause.IsPaused, Is.True);
            Assert.That(_pause.ReleaseAll(owner), Is.EqualTo(0));
        }

        [Test]
        public void An_owner_that_is_destroyed_releases_its_pause() {
            var owner = new GameObject("screen");
            _pause.Request(owner, PauseReason.Menu);
            Assert.That(_pause.IsPaused, Is.True);

            Object.DestroyImmediate(owner);
            _pause.Update();

            Assert.That(_pause.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [Test]
        public void A_live_unity_owner_keeps_its_pause_through_updates() {
            var owner = new GameObject("screen");
            _pause.Request(owner, PauseReason.Menu);
            _pause.Update();
            Assert.That(_pause.IsPaused, Is.True);
        }

        [Test]
        public void A_lifetime_owner_releases_when_it_ends() {
            var level = Lifetime.CreateRoot(LifetimeKind.Level);
            _pause.Request(level, PauseReason.Cutscene);
            Assert.That(_pause.IsPaused, Is.True);

            level.End();

            Assert.That(_pause.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [Test]
        public void A_lifetime_request_released_early_is_not_released_again_at_the_end() {
            var level = Lifetime.CreateRoot(LifetimeKind.Level);
            var request = _pause.Request(level, PauseReason.Cutscene);
            var other = _pause.Request(new object(), PauseReason.Menu);
            request.Release();
            level.End();
            Assert.That(other.IsActive, Is.True);
        }

        [Test]
        public void A_hit_stop_never_releases_a_pause_and_a_pause_beats_a_hit_stop() {
            var request = _pause.Request(new object(), PauseReason.Menu);

            _time.RequestTimeScale(0.1f, 500, cumulative: false);
            Assert.That(Time.timeScale, Is.EqualTo(0f));

            _time.Advance(1f);   // the hit stop expires during the pause
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(_pause.IsPaused, Is.True);

            request.Release();
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [Test]
        public void A_hit_stop_started_before_a_pause_resumes_after_it() {
            _time.RequestTimeScale(0.25f, 5000, cumulative: false);
            var request = _pause.Request(new object(), PauseReason.Menu);
            request.Release();
            Assert.That(Time.timeScale, Is.EqualTo(0.25f).Within(0.0001f));
        }

        [Test]
        public void PauseChanged_is_published_only_when_the_state_changes() {
            var a = _pause.Request(new object(), PauseReason.Menu);
            var b = _pause.Request(new object(), PauseReason.Overlay);
            a.Release();
            b.Release();
            Assert.That(_changes, Is.EqualTo(new[] { true, false }));
        }

        [Test]
        public void A_service_with_no_time_controller_still_tracks_requests() {
            var pause = new PauseService(null);
            var request = pause.Request(new object(), PauseReason.Debug);
            Assert.That(pause.IsPaused, Is.True);
            request.Release();
            Assert.That(pause.IsPaused, Is.False);
        }

        [Test]
        public void A_request_needs_an_owner() {
            Assert.Throws<System.ArgumentNullException>(() => _pause.Request((object)null, PauseReason.Menu));
        }
    }
}
