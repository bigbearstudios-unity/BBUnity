using System.Collections.Generic;

namespace BBUnity.Combat.Delivery {

    /// <summary>
    /// Query buffers a delivery borrows for one resolve and gives back, so a shot or a blast allocates nothing. A buffer is lent to one caller at
    /// a time (a hit that triggers another delivery gets its own).
    /// </summary>
    public static class DeliveryBuffers {

        public const int Size = 32;

        private static readonly Stack<SpatialHit[]> Free = new Stack<SpatialHit[]>();

        public static SpatialHit[] Rent() {
            return Free.Count > 0 ? Free.Pop() : new SpatialHit[Size];
        }

        public static void Return(SpatialHit[] buffer) {
            if (buffer != null && buffer.Length == Size) Free.Push(buffer);
        }
    }
}
