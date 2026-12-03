using System;
using NUnit.Framework;

namespace BBUnity.TestSupport.Tests {
    public class AllocationAssertTests {

        private static object _sink;
        private int _counter;

        [Test]
        public void AssertNoAllocations_Passes_ForCodeThatDoesNotAllocate() {
            AllocationAssert.AssertNoAllocations(() => {
                int sum = 0;
                for (int i = 0; i < 100; i++) sum += i;
                _counter = sum;
            });
        }

        [Test]
        public void AssertNoAllocations_Fails_ForCodeThatAllocates() {
            Assert.Throws<AssertionException>(() =>
                AllocationAssert.AssertNoAllocations(() => { _sink = new byte[1024]; }));
        }

        [Test]
        public void AssertNoAllocations_RunsTheActionOnceBeforeMeasuring() {
            int calls = 0;
            AllocationAssert.AssertNoAllocations(() => { calls++; });
            Assert.AreEqual(2, calls, "one warm-up run and one measured run");
        }

        [Test]
        public void AssertNoAllocations_Ignores_AllocationOnlyOnTheFirstRun() {
            // Lazy setup is a one-off cost, which the warm-up run absorbs.
            bool first = true;
            AllocationAssert.AssertNoAllocations(() => {
                if (first) { first = false; _sink = new byte[1024]; }
            });
        }

        [Test]
        public void AssertNoAllocations_ThrowsOnNullAction() {
            Assert.Throws<ArgumentNullException>(() => AllocationAssert.AssertNoAllocations(null));
        }
    }
}
