using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace BBUnity.Tests {
    public class TypeIndexTests {

        [ExtensionPoint]
        public interface IProbe { }

        public class ProbeB : IProbe { }
        public class ProbeA : IProbe { }
        public abstract class AbstractProbe : IProbe { }
        public class Unrelated { }

        [ExtensionPoint]
        public class ProbeBase { }
        public class ProbeBaseChild : ProbeBase { }

        public interface IUnmarked { }
        public class UnmarkedImplementation : IUnmarked { }

        public class PrivateConstructorProbe : IProbe {
            private PrivateConstructorProbe() { }
        }

        private IDisposable _isolation;

        [SetUp]
        public void SetUp() {
            _isolation = TypeIndex.Isolate();
        }

        [TearDown]
        public void TearDown() {
            _isolation.Dispose();
        }

        [Test]
        public void Get_IsEmptyForAnExtensionPointWithNothingRegistered() {
            Assert.IsEmpty(TypeIndex.Get<IProbe>());
        }

        [Test]
        public void Register_ThenGet_ReturnsTheTypesOrderedByName() {
            TypeIndex.Register(typeof(IProbe), typeof(ProbeB), typeof(ProbeA));
            CollectionAssert.AreEqual(new[] { typeof(ProbeA), typeof(ProbeB) }, TypeIndex.Get<IProbe>());
        }

        [Test]
        public void Register_IsIdempotentAndAdditive() {
            TypeIndex.Register(typeof(IProbe), typeof(ProbeB));
            TypeIndex.Register(typeof(IProbe), typeof(ProbeB), typeof(ProbeA));
            CollectionAssert.AreEqual(new[] { typeof(ProbeA), typeof(ProbeB) }, TypeIndex.Get<IProbe>());
        }

        [Test]
        public void Get_KeepsExtensionPointsApart() {
            TypeIndex.Register(typeof(IProbe), typeof(ProbeA));
            TypeIndex.Register(typeof(ProbeBase), typeof(ProbeBaseChild));
            CollectionAssert.AreEqual(new[] { typeof(ProbeA) }, TypeIndex.Get<IProbe>());
            CollectionAssert.AreEqual(new[] { typeof(ProbeBaseChild) }, TypeIndex.Get<ProbeBase>());
        }

        [Test]
        public void Get_GenericAndTypeOverloadsAgree() {
            TypeIndex.Register(typeof(IProbe), typeof(ProbeA));
            Assert.AreSame(TypeIndex.Get(typeof(IProbe)), TypeIndex.Get<IProbe>());
        }

        [Test]
        public void Register_RejectsATypeThatIsNotAnExtensionPoint() {
            Assert.Throws<ArgumentException>(() => TypeIndex.Register(typeof(IUnmarked), typeof(UnmarkedImplementation)));
        }

        [Test]
        public void Register_RejectsAbstractUnrelatedAndNullTypes() {
            Assert.Throws<ArgumentException>(() => TypeIndex.Register(typeof(IProbe), typeof(AbstractProbe)));
            Assert.Throws<ArgumentException>(() => TypeIndex.Register(typeof(IProbe), typeof(Unrelated)));
            Assert.Throws<ArgumentException>(() => TypeIndex.Register(typeof(IProbe), new Type[] { null }));
            Assert.Throws<ArgumentNullException>(() => TypeIndex.Register(null, typeof(ProbeA)));
        }

        [Test]
        public void Register_LeavesTheIndexUnchangedWhenOneTypeIsRejected() {
            TypeIndex.Register(typeof(IProbe), typeof(ProbeA));
            Assert.Throws<ArgumentException>(() => TypeIndex.Register(typeof(IProbe), typeof(ProbeB), typeof(Unrelated)));
            CollectionAssert.AreEqual(new[] { typeof(ProbeA) }, TypeIndex.Get<IProbe>());
        }

        [Test]
        public void CreateAll_MakesOneInstanceOfEachTypeEvenWithAPrivateConstructor() {
            TypeIndex.Register(typeof(IProbe), typeof(ProbeA), typeof(PrivateConstructorProbe));
            List<IProbe> all = TypeIndex.CreateAll<IProbe>();
            Assert.AreEqual(2, all.Count);
            // The index is in full-name order.
            Assert.IsInstanceOf<PrivateConstructorProbe>(all[0]);
            Assert.IsInstanceOf<ProbeA>(all[1]);
        }

        [Test]
        public void Get_ReturnsTheSameSnapshotUntilSomethingIsRegistered() {
            TypeIndex.Register(typeof(IProbe), typeof(ProbeA));
            IReadOnlyList<Type> before = TypeIndex.Get<IProbe>();
            TypeIndex.Register(typeof(IProbe), typeof(ProbeB));
            Assert.AreEqual(1, before.Count, "a list already handed out is never edited");
            Assert.AreEqual(2, TypeIndex.Get<IProbe>().Count);
        }

        [Test]
        public void Isolate_RestoresTheIndexAfterwards() {
            TypeIndex.Register(typeof(IProbe), typeof(ProbeA));
            _isolation.Dispose();
            Assert.IsEmpty(TypeIndex.Get<IProbe>(), "the real index was not touched");
            _isolation = TypeIndex.Isolate();
        }

        [Test]
        public void ExtensionPointAttribute_RequiresADefaultConstructorByDefault() {
            Assert.IsTrue(new ExtensionPointAttribute().RequiresDefaultConstructor);
        }
    }
}
