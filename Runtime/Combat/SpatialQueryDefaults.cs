using System;

namespace BBUnity.Combat {

    /// <summary>
    /// How a session finds its spatial query when none was registered: the dimension's assembly sets <see cref="Factory"/>
    /// when it loads (<c>Unity.BBUnity.2D</c> sets the 2D one), so Core never names a dimension.
    /// </summary>
    public static class SpatialQueryDefaults {

        public static Func<ISpatialQuery> Factory { get; set; }
    }
}
