using System;
using BBUnity.Identity;

namespace BBUnity.Statistics {

    public sealed partial class StatisticState {

        /// <summary>
        /// The entity's statistics as a save: every resource's current value, and the base value of each statistic whose definition is
        /// marked "persist base". Nothing else is saved: modifiers come back when the equipment, status effect or upgrade that
        /// applied them re-applies them, and other base values are rebuilt from the definition and the entity's set.
        /// </summary>
        public StatisticSaveData Capture() {
            var data = new StatisticSaveData();
            foreach (var resource in _resources) {
                var id = SaveId(resource.Definition);
                if (id == null) continue;
                var persistBase = resource.Definition.PersistBase;
                data.Add(new StatisticSaveEntry(id, resource.Current, persistBase, persistBase ? resource.Maximum.Base : 0f));
            }
            foreach (var value in _values) {
                if (!value.Definition.PersistBase) continue;
                var id = SaveId(value.Definition);
                if (id == null) continue;
                data.Add(new StatisticSaveEntry(id, 0f, true, value.Base));
            }
            return data;
        }

        /// <summary>
        /// Puts saved values back on the statistics the entity has now. Build the entity first (its definition and set give every
        /// statistic its base), re-apply the modifiers of its equipment and effects, then call this last, so a current value above the
        /// base maximum is not clamped before the modifier that raised the maximum is back. A saved base is set, not added, so
        /// restoring twice, or after the build, never counts anything twice. A saved id the entity has no statistic for is skipped and
        /// reported; a statistic with no saved value keeps the value the build gave it.
        /// </summary>
        public StatisticRestoreReport Restore(StatisticSaveData data) {
            if (data == null) throw new ArgumentNullException(nameof(data));
            var report = new StatisticRestoreReport();
            if (data.Version > StatisticSaveData.CurrentVersion) {
                report.Unsupported = true;
                return report;
            }

            var byId = new System.Collections.Generic.Dictionary<string, StatisticDefinition>();
            foreach (var definition in _byDefinition.Keys) {
                var id = SaveId(definition);
                if (id != null) byId[id] = definition;
            }

            // Bases first, so a current value is clamped to the restored maximum, not the built one.
            foreach (var entry in data.Entries) {
                StatisticDefinition definition;
                if (!byId.TryGetValue(entry.Id ?? string.Empty, out definition)) continue;
                if (!entry.HasBase || !definition.PersistBase) continue;
                ValueStatistic value;
                ResourceStatistic resource;
                if (TryGetStatistic(definition, out value)) value.Base = entry.Base;
                else if (TryGetStatistic(definition, out resource)) resource.Maximum.Base = entry.Base;
            }

            foreach (var entry in data.Entries) {
                StatisticDefinition definition;
                if (!byId.TryGetValue(entry.Id ?? string.Empty, out definition)) {
                    report.AddUnknown(entry.Id);
                    continue;
                }
                ResourceStatistic resource;
                if (TryGetStatistic(definition, out resource)) {
                    resource.Set(entry.Current);
                    report.Applied++;
                } else if (entry.HasBase && definition.PersistBase) {
                    report.Applied++;
                }
            }
            return report;
        }

        private static string SaveId(StatisticDefinition definition) {
            // A definition with no permanent id (a runtime-only one) cannot be found again after a load.
            return definition.Id.IsPersistent ? definition.Id.ToSaveString() : null;
        }

        private bool TryGetStatistic(StatisticDefinition definition, out ValueStatistic value) {
            object found;
            value = _byDefinition.TryGetValue(definition, out found) ? found as ValueStatistic : null;
            return value != null;
        }

        private bool TryGetStatistic(StatisticDefinition definition, out ResourceStatistic resource) {
            object found;
            resource = _byDefinition.TryGetValue(definition, out found) ? found as ResourceStatistic : null;
            return resource != null;
        }
    }
}
