using System;
using NUnit.Framework;

namespace BBUnity.Tests {

    public class MovedFromTests {

        [ExtensionPoint]
        public interface IMovedProbe { }

        [BBUnityMovedFrom("Old.Space", "Old.Assembly", "OldProbe")]
        public class RenamedProbe : IMovedProbe { }

        [BBUnityMovedFrom(null, null, "MovedFromTests/FirstName")]
        [BBUnityMovedFrom("Other.Space", null, null)]
        public class MovedTwiceProbe : IMovedProbe { }

        [BBUnityMovedFrom("", "Assembly-CSharp", "GlobalProbe")]
        public class FromGlobalNamespaceProbe : IMovedProbe { }

        public class PlainProbe : IMovedProbe { }

        private IDisposable _isolation;

        [SetUp]
        public void SetUp() {
            _isolation = TypeIndex.Isolate();
            TypeIndex.Register(typeof(IMovedProbe), typeof(RenamedProbe), typeof(MovedTwiceProbe), typeof(FromGlobalNamespaceProbe), typeof(PlainProbe));
        }

        [TearDown]
        public void TearDown() {
            _isolation.Dispose();
        }

        [Test]
        public void An_unchanged_part_takes_its_value_from_the_current_type() {
            var attribute = new BBUnityMovedFromAttribute("Old.Space", null, null);
            var old = attribute.Resolve(typeof(RenamedProbe));
            Assert.That(old.Namespace, Is.EqualTo("Old.Space"));
            Assert.That(old.Assembly, Is.EqualTo(typeof(RenamedProbe).Assembly.GetName().Name));
            Assert.That(old.Name, Is.EqualTo("MovedFromTests/RenamedProbe"));
        }

        [Test]
        public void Nested_types_are_named_outer_slash_inner() {
            Assert.That(BBUnityMovedFromAttribute.SerializedName(typeof(RenamedProbe)), Is.EqualTo("MovedFromTests/RenamedProbe"));
            Assert.That(BBUnityMovedFromAttribute.SerializedName(typeof(MovedFromTests)), Is.EqualTo("MovedFromTests"));
        }

        [Test]
        public void An_old_name_from_a_save_resolves_to_the_current_type() {
            Assert.That(TypeIndex.Resolve("Old.Space.OldProbe"), Is.EqualTo(typeof(RenamedProbe)));
            Assert.That(TypeIndex.Resolve("Old.Space.OldProbe", "Old.Assembly"), Is.EqualTo(typeof(RenamedProbe)));
        }

        [Test]
        public void The_current_name_still_resolves() {
            Assert.That(TypeIndex.Resolve("BBUnity.Tests.MovedFromTests/RenamedProbe"), Is.EqualTo(typeof(RenamedProbe)));
            Assert.That(TypeIndex.Resolve("BBUnity.Tests.MovedFromTests/PlainProbe"), Is.EqualTo(typeof(PlainProbe)));
        }

        [Test]
        public void A_type_that_moved_twice_resolves_from_each_former_name() {
            Assert.That(TypeIndex.Resolve("BBUnity.Tests.MovedFromTests/FirstName"), Is.EqualTo(typeof(MovedTwiceProbe)));
            Assert.That(TypeIndex.Resolve("Other.Space.MovedFromTests/MovedTwiceProbe"), Is.EqualTo(typeof(MovedTwiceProbe)));
        }

        [Test]
        public void A_former_global_namespace_has_no_prefix() {
            Assert.That(TypeIndex.Resolve("GlobalProbe", "Assembly-CSharp"), Is.EqualTo(typeof(FromGlobalNamespaceProbe)));
        }

        [Test]
        public void An_unknown_or_empty_name_resolves_to_null() {
            Assert.That(TypeIndex.Resolve("No.Such.Type"), Is.Null);
            Assert.That(TypeIndex.Resolve(""), Is.Null);
            Assert.That(TypeIndex.Resolve(null), Is.Null);
        }

        [Test]
        public void A_name_with_the_wrong_assembly_still_resolves_by_name_alone() {
            Assert.That(TypeIndex.Resolve("Old.Space.OldProbe", "Some.Other.Assembly"), Is.EqualTo(typeof(RenamedProbe)));
        }
    }
}
