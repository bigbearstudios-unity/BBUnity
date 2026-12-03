using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

using BBUnity.Editor.Indexing;

namespace BBUnity.Editor.Indexing.Tests {
    public class TypeIndexGeneratorTests {

        [ExtensionPoint]
        public interface IGeneratorProbe { }

        [ExtensionPoint(RequiresDefaultConstructor = false)]
        public interface IFactoryProbe { }

        public class ProbeB : IGeneratorProbe { }
        public class ProbeA : IGeneratorProbe { }
        public abstract class AbstractProbe : IGeneratorProbe { }
        public class NoConstructorProbe : IGeneratorProbe, IFactoryProbe {
            public NoConstructorProbe(int value) { }
        }
        private class PrivateProbe : IGeneratorProbe { }

        private static TypeIndexReport CollectFromThisAssembly() {
            return TypeIndexGenerator.Collect(a => a == typeof(TypeIndexGeneratorTests).Assembly);
        }

        private static TypeIndexEntry Entry(TypeIndexReport report, System.Type extensionPoint) {
            return report.ByAssembly[typeof(TypeIndexGeneratorTests).Assembly.GetName().Name]
                .Single(e => e.ExtensionPoint == extensionPoint);
        }

        [Test]
        public void Collect_FindsATypeAddedInATestAssembly() {
            TypeIndexReport report = CollectFromThisAssembly();
            CollectionAssert.Contains(report.ExtensionPoints, typeof(IGeneratorProbe));
            CollectionAssert.Contains(Entry(report, typeof(IGeneratorProbe)).Implementations, typeof(ProbeA));
        }

        [Test]
        public void Collect_ListsConcreteTypesOrderedByName() {
            List<System.Type> found = Entry(CollectFromThisAssembly(), typeof(IGeneratorProbe)).Implementations;
            CollectionAssert.AreEqual(new[] { typeof(ProbeA), typeof(ProbeB) }, found);
        }

        [Test]
        public void Collect_LeavesOutAbstractAndPrivateNestedTypes() {
            List<System.Type> found = Entry(CollectFromThisAssembly(), typeof(IGeneratorProbe)).Implementations;
            CollectionAssert.DoesNotContain(found, typeof(AbstractProbe));
            CollectionAssert.DoesNotContain(found, typeof(PrivateProbe));
        }

        [Test]
        public void Collect_ReportsATypeThatCannotBeCreated() {
            TypeIndexReport report = CollectFromThisAssembly();
            Assert.IsTrue(report.Problems.Any(p => p.Contains(nameof(NoConstructorProbe)) && p.Contains(nameof(IGeneratorProbe))));
            CollectionAssert.DoesNotContain(Entry(report, typeof(IGeneratorProbe)).Implementations, typeof(NoConstructorProbe));
        }

        [Test]
        public void Collect_AllowsNoConstructorWhenTheExtensionPointDoesNotRequireOne() {
            TypeIndexReport report = CollectFromThisAssembly();
            CollectionAssert.Contains(Entry(report, typeof(IFactoryProbe)).Implementations, typeof(NoConstructorProbe));
            Assert.IsFalse(report.Problems.Any(p => p.Contains(nameof(IFactoryProbe))));
        }

        [Test]
        public void Collect_SkipsAssembliesThatAreNotIncluded() {
            TypeIndexReport report = TypeIndexGenerator.Collect(a => false);
            Assert.IsEmpty(report.ByAssembly);
            CollectionAssert.Contains(report.ExtensionPoints, typeof(IGeneratorProbe));
        }

        [Test]
        public void GenerateSource_NamesEveryTypeInOrderAndIsDeterministic() {
            TypeIndexReport report = CollectFromThisAssembly();
            string name = typeof(TypeIndexGeneratorTests).Assembly.GetName().Name;
            string first = TypeIndexGenerator.GenerateSource(name, report.ByAssembly[name]);
            string second = TypeIndexGenerator.GenerateSource(name, report.ByAssembly[name]);

            Assert.AreEqual(first, second);
            StringAssert.Contains("TypeIndexRegistration_Unity_BBUnity_Editor_Tests", first);
            StringAssert.Contains("global::BBUnity.TypeIndex.Register(typeof(global::BBUnity.Editor.Indexing.Tests.TypeIndexGeneratorTests.IGeneratorProbe),\n"
                + "                typeof(global::BBUnity.Editor.Indexing.Tests.TypeIndexGeneratorTests.ProbeA),\n"
                + "                typeof(global::BBUnity.Editor.Indexing.Tests.TypeIndexGeneratorTests.ProbeB));", first);
            StringAssert.Contains("RuntimeInitializeOnLoadMethod", first);
            Assert.IsFalse(first.Contains("+"), "nested type names use dots");
        }

        [Test]
        public void GeneratedFiles_AreUpToDateAndHaveNoProblems() {
            Assert.IsEmpty(TypeIndexUpdater.Plan().Select(c => c.Path), "run BBUnity > Indexing > Regenerate Type Index");
            Assert.IsEmpty(TypeIndexUpdater.Problems);
        }

        [Test]
        public void RuntimeIndex_EqualsTypeCacheForEveryExtensionPoint() {
            TypeIndexReport report = TypeIndexUpdater.CollectForPlayer();
            foreach (System.Type extensionPoint in report.ExtensionPoints) {
                var fromCache = report.ByAssembly.Values
                    .SelectMany(entries => entries)
                    .Where(e => e.ExtensionPoint == extensionPoint)
                    .SelectMany(e => e.Implementations)
                    .OrderBy(t => t.FullName, System.StringComparer.Ordinal)
                    .ToList();
                CollectionAssert.AreEqual(fromCache, TypeIndex.Get(extensionPoint).ToList(), extensionPoint.FullName);
            }
        }
    }
}
