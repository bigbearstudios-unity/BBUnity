namespace BBUnity {
    /// <summary>
    /// Something that runs at its own pace on top of the global time scale (an entity under hit stop or a slow effect).
    /// Core's entity model implements it; <see cref="TimeScaleStack"/> is the ready-made implementation.
    /// </summary>
    public interface ITimeScaled {

        /// <summary>The factor applied to the global delta: 1 is normal, 0 is frozen.</summary>
        float TimeScale { get; }
    }
}
