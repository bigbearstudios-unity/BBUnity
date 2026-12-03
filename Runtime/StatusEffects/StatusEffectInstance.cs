using System;
using BBUnity.Identity;

namespace BBUnity.StatusEffects {

    /// <summary>
    /// One application of a status effect on one entity: the definition, who applied it, its own id (the source of everything the
    /// effect registers, so removing the instance undoes it all), the stack count, the time and charges left, and the instance of
    /// each part. Made and ended by <see cref="StatusEffectState"/>; code outside only reads it.
    /// </summary>
    public sealed class StatusEffectInstance : IIdentified {

        internal StatusEffectInstance(UniqueId id, StatusEffectDefinition definition, StatusEffectSettings settings, UniqueId applier, float duration, float magnitudeScale) {
            Id = id;
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            Settings = settings;
            Applier = applier;
            Duration = duration;
            Remaining = duration;
            Charges = settings.Charges;
            MagnitudeScale = magnitudeScale;
            Stacks = 1;
        }

        /// <summary>A runtime-only id, the source of every modifier, tag and effector this application registered.</summary>
        public UniqueId Id { get; }

        public StatusEffectDefinition Definition { get; }

        /// <summary>The definition's resolved settings, as they were when applied.</summary>
        public StatusEffectSettings Settings { get; }

        /// <summary>Who applied it, or the default id if nobody (or they are gone). An id, never a reference.</summary>
        public UniqueId Applier { get; }

        /// <summary>How long it lasts, after the resisted-duration scale; 0 lasts until removed.</summary>
        public float Duration { get; }

        /// <summary>Seconds left, when it has a duration.</summary>
        public float Remaining { get; internal set; }

        public int Charges { get; internal set; }

        public int Stacks { get; internal set; } = 1;

        /// <summary>How strong the effect is, after the resisted-magnitude scale (1 is full strength).</summary>
        public float MagnitudeScale { get; }

        public bool HasTimer => Duration > 0f;

        public bool IsRemoved { get; internal set; }

        internal StatusEffectPartInstance[] Parts { get; set; } = Array.Empty<StatusEffectPartInstance>();
    }
}
