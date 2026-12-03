using System;
using System.Collections.Generic;
using BBUnity.Composition;
using UnityEngine;

namespace BBUnity.Statistics {

    /// <summary>
    /// One statistic on an entity or in a set: a definition and the numbers that differ from its defaults. For a value
    /// statistic the base value and the range (which clamps the final value) can be overridden; for a resource the range is
    /// its minimum and base maximum, and the base value is not used.
    /// <para>
    /// An entry can also <b>replace an item of the statistic's behaviors</b> for this entity alone (<see cref="ItemOverrides"/>): the
    /// flinch threshold inside the Poise definition, a regeneration effector, or just the condition or one reaction of a threshold.
    /// Each replacement carries the id of the item it replaces, so the definition and every other entity are untouched. Make one
    /// with <see cref="OverrideItem"/> and edit its settings.
    /// </para>
    /// </summary>
    [Serializable]
    public sealed class StatisticEntry {

        [SerializeField] private StatisticDefinition _definition;
        [SerializeField] private bool _overrideBase;
        [SerializeField] private float _baseValue;
        [SerializeField] private bool _overrideRange;
        [SerializeField] private float _minimum;
        [SerializeField] private float _maximum = 100f;
        [SerializeReference] private List<LayerItem> _itemOverrides = new List<LayerItem>();

        public StatisticEntry() { }

        public StatisticEntry(StatisticDefinition definition) {
            _definition = definition;
        }

        public StatisticEntry(StatisticDefinition definition, float baseValue) {
            _definition = definition;
            _overrideBase = true;
            _baseValue = baseValue;
        }

        public StatisticDefinition Definition => _definition;

        public bool OverridesBase => _overrideBase;

        public float BaseValue => _baseValue;

        public bool OverridesRange => _overrideRange;

        public float Minimum => _minimum;

        public float Maximum => _maximum;

        /// <summary>Replacements for items of the statistic's behaviors, each with the id of the item it replaces. Empty for none.</summary>
        public IReadOnlyList<LayerItem> ItemOverrides => _itemOverrides;

        /// <summary>
        /// Replaces <paramref name="original"/> (an item of this statistic's behaviors, nested ones too) with <paramref name="replacement"/>,
        /// which takes its id. Returns the entry. To change only a setting, pass <c>ItemOverrides.ReplacementFor(original)</c> after editing it.
        /// </summary>
        public StatisticEntry OverrideItem(LayerItem original, LayerItem replacement) {
            if (original == null) throw new ArgumentNullException(nameof(original));
            if (replacement == null) throw new ArgumentNullException(nameof(replacement));
            if (!original.Id.IsValid) throw new InvalidOperationException("The item to replace has no id yet; run the layering migration or EnsureItemIds on its definition.");
            replacement.MarkAsOverride(original.Id);
            _itemOverrides.RemoveAll(existing => existing != null && existing.Id == original.Id);
            _itemOverrides.Add(replacement);
            return this;
        }

        // The kinds of item a replacement must match: an effector replaces an effector, a condition a condition.
        private static readonly Type[] Slots = { typeof(ResourceEffector), typeof(StatisticThreshold), typeof(StatisticThresholdCondition), typeof(StatisticThresholdReaction) };

        /// <summary>
        /// What is wrong with the replacements against the statistic: an item the statistic no longer has, a missing class, or a
        /// replacement of another kind than the item it replaces. Each is a sentence for a validation warning.
        /// </summary>
        public void FindOverrideProblems(List<string> problems) {
            if (_itemOverrides.Count == 0) return;
            var name = _definition != null ? _definition.name : "(no statistic)";
            var available = _definition != null ? ItemIds.Flatten(_definition.Traits) : new List<LayerItem>();

            foreach (var replacement in _itemOverrides) {
                if (replacement == null) {
                    problems.Add("The entry for '" + name + "' has a replacement with a missing class.");
                    continue;
                }
                LayerItem target = null;
                foreach (var item in available) {
                    if (item.Id == replacement.Id) { target = item; break; }
                }
                if (target == null) {
                    problems.Add("The entry for '" + name + "' replaces a " + replacement.GetType().Name + " that '" + name + "' does not have, so it has no effect. The definition may have changed.");
                } else if (!SameSlot(target, replacement)) {
                    problems.Add("The entry for '" + name + "' replaces a " + target.GetType().Name + " with a " + replacement.GetType().Name + ", which cannot take its place.");
                }
            }
        }

        private static bool SameSlot(LayerItem target, LayerItem replacement) {
            foreach (var slot in Slots) {
                if (slot.IsInstanceOfType(target)) return slot.IsInstanceOfType(replacement);
            }
            return target.GetType() == replacement.GetType();
        }

        /// <summary>
        /// A copy of this entry with its own list of replacements (each a copy with the same ids), so editing the copy never changes
        /// the original. Used to override a parent set's entry.
        /// </summary>
        public StatisticEntry Clone() {
            var copy = new StatisticEntry(_definition) {
                _overrideBase = _overrideBase,
                _baseValue = _baseValue,
                _overrideRange = _overrideRange,
                _minimum = _minimum,
                _maximum = _maximum
            };
            foreach (var replacement in _itemOverrides) {
                if (replacement != null) copy._itemOverrides.Add(BBUnity.Composition.ItemOverrides.Copy(replacement));
            }
            return copy;
        }

        public StatisticEntry WithRange(float minimum, float maximum) {
            _overrideRange = true;
            _minimum = minimum;
            _maximum = maximum;
            return this;
        }
    }
}
