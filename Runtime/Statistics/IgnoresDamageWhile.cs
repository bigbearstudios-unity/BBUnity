using System;
using BBUnity.Tags;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>Makes a resource ignore damage while the entity's tags satisfy a query (a shield that ignores damage while <c>Invulnerable</c>). Combat reads it; Statistics only holds it.</summary>
    [Serializable]
    public sealed class IgnoresDamageWhile : StatisticTrait {

        [SerializeField] private TagQuery _while;

        public IgnoresDamageWhile() { }

        public IgnoresDamageWhile(TagQuery @while) { _while = @while; }

        public TagQuery While => _while;
    }
}
