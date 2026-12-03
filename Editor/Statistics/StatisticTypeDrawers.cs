using System;
using System.Collections.Generic;
using System.Linq;

using UnityEditor;
using UnityEngine.UIElements;

using BBUnity.Editor.Toolkit;
using BBUnity.Statistics;

namespace BBUnity.Editor.Statistics {

    /// <summary>
    /// "Pick a concrete type, then edit its fields inline" for the polymorphic references inside statistic traits: effectors,
    /// threshold conditions and reactions, and formulas. A list of them (a trait's effectors, a threshold's reactions) uses the same
    /// drawer for each entry, so the list's own plus button adds an empty entry that the picker then fills.
    /// </summary>
    public abstract class StatisticTypeDrawer : PropertyDrawer {

        private static readonly Dictionary<Type, List<Type>> Cache = new Dictionary<Type, List<Type>>();

        protected abstract Type BaseType { get; }

        protected abstract string PickerTitle { get; }

        public override VisualElement CreatePropertyGUI(SerializedProperty property) {
            return new ManagedReferenceField(property, property.displayName, () => TypesDerivedFrom(BaseType), PickerTitle);
        }

        private static List<Type> TypesDerivedFrom(Type baseType) {
            List<Type> types;
            if (!Cache.TryGetValue(baseType, out types)) {
                types = TypeCache.GetTypesDerivedFrom(baseType)
                    .Where(t => !t.IsAbstract && !t.IsNested && t.GetConstructor(Type.EmptyTypes) != null)
                    .OrderBy(t => t.FullName, StringComparer.Ordinal)
                    .ToList();
                Cache[baseType] = types;
            }
            return types;
        }
    }

    [CustomPropertyDrawer(typeof(ResourceEffector), useForChildren: true)]
    public sealed class ResourceEffectorDrawer : StatisticTypeDrawer {
        protected override Type BaseType => typeof(ResourceEffector);
        protected override string PickerTitle => "Effector";
    }

    [CustomPropertyDrawer(typeof(StatisticThresholdCondition), useForChildren: true)]
    public sealed class ThresholdConditionDrawer : StatisticTypeDrawer {
        protected override Type BaseType => typeof(StatisticThresholdCondition);
        protected override string PickerTitle => "Condition";
    }

    [CustomPropertyDrawer(typeof(StatisticThresholdReaction), useForChildren: true)]
    public sealed class ThresholdReactionDrawer : StatisticTypeDrawer {
        protected override Type BaseType => typeof(StatisticThresholdReaction);
        protected override string PickerTitle => "Reaction";
    }

    [CustomPropertyDrawer(typeof(StatisticFormula), useForChildren: true)]
    public sealed class StatFormulaDrawer : StatisticTypeDrawer {
        protected override Type BaseType => typeof(StatisticFormula);
        protected override string PickerTitle => "Formula";
    }
}
