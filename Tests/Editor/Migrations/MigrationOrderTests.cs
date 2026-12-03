using System.Collections.Generic;
using BBUnity.Editor.Migrations;
using NUnit.Framework;

namespace BBUnity.Editor.Migrations.Tests {

    public class MigrationOrderTests {

        private static List<string> Sorted(params string[] ids) {
            var list = new List<string>(ids);
            list.Sort(MigrationIdComparer.Default);
            return list;
        }

        [Test]
        public void Item_numbers_are_compared_as_numbers() {
            Assert.That(Sorted("10.1.a", "6.10.graphs", "6.5.movement-profiles", "5.8.melee-delivery", "6.6.movement-abilities"),
                Is.EqualTo(new[] { "5.8.melee-delivery", "6.5.movement-profiles", "6.6.movement-abilities", "6.10.graphs", "10.1.a" }));
        }

        [Test]
        public void Named_migrations_follow_the_numbered_ones() {
            Assert.That(Sorted("game.rename", "6.5.movement-profiles", "game.in-air-sword-slash"),
                Is.EqualTo(new[] { "6.5.movement-profiles", "game.in-air-sword-slash", "game.rename" }));
        }

        [Test]
        public void The_moved_types_rewrite_runs_first() {
            Assert.That(Sorted("game.rename", "5.8.melee-delivery", "bbunity.moved-types.00ff")[0], Is.EqualTo("bbunity.moved-types.00ff"));
        }
    }
}
