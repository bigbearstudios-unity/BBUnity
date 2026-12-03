using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;

using Is = NUnit.Framework.Is;

namespace BBUnity.TestSupport {
    /// <summary>
    /// Asserts about allocation. Use it on the hot paths that are promised to be allocation free
    /// (hashing, ids, tag checks, event publishing).
    /// </summary>
    public static class AllocationAssert {

        /// <summary>
        /// Fails if <paramref name="action"/> allocates managed memory. The action runs once first, outside
        /// the measurement, so JIT and lazy static setup are not counted; the second run is the one measured.
        /// Capture nothing that has to be created inside the action, because a closure allocated in it counts.
        /// </summary>
        public static void AssertNoAllocations(Action action, string message = null) {
            if (action == null) throw new ArgumentNullException(nameof(action));

            action();
            Assert.That(new TestDelegate(action.Invoke), Is.Not.AllocatingGCMemory(), message);
        }
    }
}
