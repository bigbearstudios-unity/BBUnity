using System;
using System.Collections.Generic;
using UnityEngine;

namespace BBUnity.Content {

    /// <summary>
    /// What must be ready before something starts (an encounter, a level, a conversation): a list of asset references
    /// with a priority. Definitions embed one; sets that are composed merge and drop duplicates.
    /// </summary>
    [Serializable]
    public class PreloadSet {

        [SerializeField] private PreloadPriority _priority = PreloadPriority.Required;
        [SerializeField] private AssetRefList<UnityEngine.Object> _assets = new AssetRefList<UnityEngine.Object>();

        public PreloadSet() { }

        public PreloadSet(PreloadPriority priority, IEnumerable<AssetRef<UnityEngine.Object>> assets) {
            _priority = priority;
            _assets = new AssetRefList<UnityEngine.Object>(assets);
        }

        public PreloadPriority Priority => _priority;

        public AssetRefList<UnityEngine.Object> Assets => _assets;

        public int Count => _assets.Count;

        /// <summary>
        /// One set with every asset of the given sets once. It is <see cref="PreloadPriority.Required"/> if any of them is,
        /// because a start that must wait for one part must wait for the whole.
        /// </summary>
        public static PreloadSet Merge(params PreloadSet[] sets) {
            var seen = new HashSet<object>();
            var merged = new List<AssetRef<UnityEngine.Object>>();
            var priority = PreloadPriority.Wanted;

            foreach (PreloadSet set in sets) {
                if (set == null) { continue; }
                if (set._priority == PreloadPriority.Required) { priority = PreloadPriority.Required; }

                foreach (AssetRef<UnityEngine.Object> asset in set._assets) {
                    if (!asset.HasValue) { continue; }
                    if (seen.Add(asset.ToAddress().CacheKey)) { merged.Add(asset); }
                }
            }

            return new PreloadSet(priority, merged);
        }
    }
}
