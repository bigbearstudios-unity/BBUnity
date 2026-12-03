namespace BBUnity.Combat {

    /// <summary>
    /// Something that may take a hit instead of the defender's normal damage: a block, a parry, a reflect, an absorb. Interceptors sit
    /// in a list ordered by <see cref="Priority"/>, and the first that takes a hit stops the rest. A status effect supplies one (an
    /// <c>InterceptorPart</c>), so a reflect or an absorbing ward is data.
    /// </summary>
    public interface IDamageInterceptor {

        /// <summary>Lower runs first.</summary>
        int Priority { get; }

        /// <summary>
        /// True if <see cref="WouldIntercept"/> can answer without side effects, so a preview can use it: a fixed absorb can, a
        /// timing-based parry cannot. A preview then reports "may be intercepted" instead of a number.
        /// </summary>
        bool CanPreview { get; }

        /// <summary>Whether this would take the hit, with no side effects. Only meaningful when <see cref="CanPreview"/> is true.</summary>
        bool WouldIntercept(in HitInfo hit);

        /// <summary>Takes the hit if it can, doing whatever the interceptor does (reflecting, spending its charge). True stops the pipeline.</summary>
        bool TryIntercept(in HitInfo hit);
    }
}
