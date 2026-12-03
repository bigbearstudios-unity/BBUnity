using System;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.Conditions {

    /// <summary>Passes when the entity's counted tags satisfy a <see cref="TagQuery"/> (parents count). Fails when there is no such entity.</summary>
    [Serializable]
    public sealed class HasTags : Condition {

        /// <summary>Whose tags are tested.</summary>
        public enum Subject {
            /// <summary>The entity asking.</summary>
            Self,
            /// <summary>The entity it is asking about.</summary>
            Target,
        }

        [SerializeField] private Subject _subject = Subject.Self;
        [SerializeField] private TagQuery _query;

        public HasTags() { }

        public HasTags(TagQuery query, Subject subject = Subject.Self) {
            _query = query;
            _subject = subject;
        }

        public override ConditionResult Evaluate(ConditionContext context) {
            if (context == null) return ConditionResult.Fail();
            var model = _subject == Subject.Self ? context.Self : context.Target;
            if (model == null) return ConditionResult.Fail();
            return model.Tags.Matches(_query) ? ConditionResult.Pass : ConditionResult.Fail();
        }
    }
}
