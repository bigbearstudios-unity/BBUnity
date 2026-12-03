using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.TestSupport.Tests {
    public class GoldenTraceTests {

        private string _tempPath;

        [SetUp]
        public void SetUp() {
            _tempPath = Path.Combine(Path.GetTempPath(), "golden_" + Guid.NewGuid().ToString("N") + ".txt");
        }

        [TearDown]
        public void TearDown() {
            if (File.Exists(_tempPath)) File.Delete(_tempPath);
        }

        private static GoldenTrace SampleTrace() {
            var trace = new GoldenTrace();
            trace.Record("position.x", 1.5f);
            trace.Record("health", 10);
            trace.Advance();
            trace.Record("position.x", 2.5f);
            trace.Record("health", 9);
            trace.Record("grounded", true);
            return trace;
        }

        [Test]
        public void ToText_WritesOneLinePerValueWithTickAndChannel() {
            Assert.AreEqual(
                "# GoldenTrace v1\n0\tposition.x\t1.5\n0\thealth\t10\n1\tposition.x\t2.5\n1\thealth\t9\n1\tgrounded\ttrue\n",
                SampleTrace().ToText());
        }

        [Test]
        public void Advance_MovesTheTick() {
            var trace = new GoldenTrace();
            Assert.AreEqual(0, trace.Tick);
            trace.Advance();
            trace.Advance();
            Assert.AreEqual(2, trace.Tick);
        }

        [Test]
        public void Record_Vector3_WritesThreeChannels() {
            var trace = new GoldenTrace();
            trace.Record("v", new Vector3(1f, 2f, 3f));
            Assert.AreEqual("# GoldenTrace v1\n0\tv.x\t1\n0\tv.y\t2\n0\tv.z\t3\n", trace.ToText());
        }

        [Test]
        public void Record_Float_RoundTripsExactly() {
            var trace = new GoldenTrace();
            trace.Record("f", 0.1f);
            Assert.IsTrue(trace.ToText().Contains("\t0.1\n"));
            Assert.AreEqual(0.1f, float.Parse("0.1", System.Globalization.CultureInfo.InvariantCulture));
        }

        [Test]
        public void AssertMatches_Passes_AgainstTheCheckedInFile() {
            SampleTrace().AssertMatches(GoldenTrace.PathFor("GoldenTraceSelfTest.txt"), update: false);
        }

        [Test]
        public void AssertMatches_Fails_NamingTheTickAndChannelThatDiffer() {
            var trace = new GoldenTrace();
            trace.Record("position.x", 1.5f);
            trace.Record("health", 10);
            trace.Advance();
            trace.Record("position.x", 2.75f);
            trace.Record("health", 9);
            trace.Record("grounded", true);

            var exception = Assert.Throws<AssertionException>(
                () => trace.AssertMatches(GoldenTrace.PathFor("GoldenTraceSelfTest.txt"), update: false));
            StringAssert.Contains("1\tposition.x\t2.5", exception.Message);
            StringAssert.Contains("1\tposition.x\t2.75", exception.Message);
        }

        [Test]
        public void AssertMatches_Fails_WhenTheTraceIsShorter() {
            var trace = new GoldenTrace();
            trace.Record("position.x", 1.5f);
            Assert.Throws<AssertionException>(
                () => trace.AssertMatches(GoldenTrace.PathFor("GoldenTraceSelfTest.txt"), update: false));
        }

        [Test]
        public void AssertMatches_Fails_WhenTheFileIsMissing() {
            var exception = Assert.Throws<AssertionException>(() => SampleTrace().AssertMatches(_tempPath, update: false));
            StringAssert.Contains(GoldenTrace.UpdateEnvironmentVariable, exception.Message);
        }

        [Test]
        public void AssertMatches_WithUpdate_WritesTheFileThenMatches() {
            SampleTrace().AssertMatches(_tempPath, update: true);
            Assert.IsTrue(File.Exists(_tempPath));
            SampleTrace().AssertMatches(_tempPath, update: false);
        }

        [Test]
        public void AssertMatches_IgnoresLineEndingDifferences() {
            File.WriteAllText(_tempPath, SampleTrace().ToText().Replace("\n", "\r\n"));
            SampleTrace().AssertMatches(_tempPath, update: false);
        }

        [Test]
        public void PathFor_IsInAGoldenFolderNextToThisSourceFile() {
            string path = GoldenTrace.PathFor("x.txt");
            Assert.AreEqual("Golden", Path.GetFileName(Path.GetDirectoryName(path)));
            Assert.AreEqual("TestSupport", Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(path))));
        }
    }
}
