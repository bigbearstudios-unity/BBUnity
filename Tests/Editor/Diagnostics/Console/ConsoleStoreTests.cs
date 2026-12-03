using System.IO;
using BBUnity.Diagnostics;
using BBUnity.Diagnostics.Console;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Editor.Diagnostics.Console.Tests {

    public class ConsoleStoreTests {

        private string _path;

        [SetUp]
        public void SetUp() {
            _path = Path.Combine(Path.GetTempPath(), "bbunity-console-" + System.Guid.NewGuid().ToString("N") + ".json");
        }

        [TearDown]
        public void TearDown() {
            if (File.Exists(_path)) File.Delete(_path);
        }

        private Application.LogCallback _callback;

        private ConsoleBuffer NewBuffer() {
            var buffer = new ConsoleBuffer(100, c => _callback += c, c => _callback -= c);
            buffer.Install();
            return buffer;
        }

        [Test]
        public void Saved_lines_come_back_with_their_channel_level_and_stack() {
            var source = NewBuffer();
            source.Add(new LogEntry(1.5, new LogChannel("AI"), LogLevel.Warning, "careful", default), false);
            _callback("broken", "Foo:Bar () (at Assets/Foo.cs:3)", LogType.Exception);

            ConsoleStore.Save(source, _path);
            var loaded = ConsoleStore.Load(_path);

            Assert.That(loaded.Count, Is.EqualTo(2));
            Assert.That(loaded[0].Channel, Is.EqualTo("AI"));
            Assert.That(loaded[0].Level, Is.EqualTo(LogLevel.Warning));
            Assert.That(loaded[0].Time, Is.EqualTo(1.5).Within(0.0001));
            Assert.That(loaded[1].StackTrace, Does.Contain("Assets/Foo.cs:3"));
            Assert.That(loaded[1].IsException, Is.True);
            Assert.That(loaded[1].Source, Is.EqualTo(ConsoleSource.Unity));
        }

        [Test]
        public void Only_the_newest_lines_are_saved() {
            var source = new ConsoleBuffer(ConsoleStore.MaximumSaved + 50, c => { }, c => { });
            for (var i = 0; i < ConsoleStore.MaximumSaved + 10; i++) {
                source.Add(new LogEntry(i, new LogChannel("AI"), LogLevel.Info, "line " + i, default), false);
            }

            ConsoleStore.Save(source, _path);
            var loaded = ConsoleStore.Load(_path);

            Assert.That(loaded.Count, Is.EqualTo(ConsoleStore.MaximumSaved));
            Assert.That(loaded[loaded.Count - 1].Message, Is.EqualTo("line " + (ConsoleStore.MaximumSaved + 9)));
        }

        [Test]
        public void A_missing_file_loads_as_nothing() {
            Assert.That(ConsoleStore.Load(_path), Is.Empty);
        }
    }
}
