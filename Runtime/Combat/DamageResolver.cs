using System.Collections.Generic;
using BBUnity.Statistics;
using BBUnity.Tags;
using BBUnity.Identity;

namespace BBUnity.Combat {

    /// <summary>
    /// The damage rules as plain logic over a defender's statistics and tags: <see cref="Plan"/> works out what a hit does to each resource
    /// on a copy of its current values and changes nothing; <see cref="Apply"/> carries the plan out. A preview and a real hit run the same
    /// plan, so they cannot disagree. Per damage entry, in order: skip a resource that ignores damage while a tag is present, sum the
    /// defender's resistances for the damage type, run the mitigation steps, then send the result through the resources in front of the
    /// target (their damage order, overflow carrying on) and subtract what remains from the target.
    /// </summary>
    public static class DamageResolver {

        public static DamageResult Plan(in HitInfo hit, StatisticState statistics, TagState tags, MitigationDefinition mitigation) {
            var result = new DamageResult();
            if (statistics == null || hit.Damages == null) return result;

            // Current values as the plan changes them, so a shield emptied by one entry has nothing left for the next.
            var current = new Dictionary<ResourceStatistic, float>();
            var types = new TagDefinition[1];

            foreach (var damage in hit.Damages) {
                var target = damage.Statistic != null ? TryGetResource(statistics, damage.Statistic) : null;
                if (target == null) continue;

                var entry = new DamageEntryResult { Target = damage.Statistic, Raw = damage.Amount };
                result.Entries.Add(entry);

                if (IgnoresDamage(damage.Statistic, tags)) { entry.Immune = true; continue; }

                IReadOnlyList<TagDefinition> damageTypes = hit.Tags;
                if (damage.DamageType != null) { types[0] = damage.DamageType; damageTypes = types; }

                float percentage, flat;
                SumResistances(statistics, damageTypes, out percentage, out flat);

                entry.ResistancePercentage = percentage;
                entry.ResistanceFlat = flat;
                var input = new MitigationInput(damage.Amount, damage.DamageType, percentage, flat);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                entry.Steps = new List<MitigationStepTrace>();
                entry.Mitigated = mitigation != null ? mitigation.Mitigate(input, entry.Steps) : damage.Amount;
#else
                entry.Mitigated = mitigation != null ? mitigation.Mitigate(input) : damage.Amount;
#endif
                if (entry.Mitigated <= 0f) continue;

                var remaining = entry.Mitigated;
                foreach (var protector in ProtectorsOf(statistics, tags, target, hit, current)) {
                    if (remaining <= 0f) break;
                    var available = Current(current, protector.Resource) - protector.Resource.Minimum;
                    if (available <= 0f) continue;

                    var took = System.Math.Min(remaining * protector.Order.Absorption, available);
                    if (took <= 0f) continue;
                    current[protector.Resource] = Current(current, protector.Resource) - took;
                    remaining -= took;
                    entry.Absorbed.Add(new DamageAbsorption(protector.Resource.Definition, took));
                }

                var left = Current(current, target) - target.Minimum;
                if (left < 0f) left = 0f;
                entry.Taken = System.Math.Min(remaining, left);
                entry.Overkill = remaining - entry.Taken;
                current[target] = Current(current, target) - entry.Taken;
            }
            return result;
        }

        /// <summary>Carries out a plan: each protector and then each target loses what the plan says, with the attacker as the source.</summary>
        public static void Apply(DamageResult plan, in HitInfo hit, StatisticState statistics) {
            var source = hit.Attacker.Id;
            object cause = hit.Cause;
            foreach (var entry in plan.Entries) {
                foreach (var absorbed in entry.Absorbed) {
                    var protector = TryGetResource(statistics, absorbed.Statistic);
                    if (protector != null) protector.Damage(absorbed.Amount, source, cause);
                }
                if (entry.Taken > 0f) {
                    var target = TryGetResource(statistics, entry.Target);
                    if (target != null) target.Damage(entry.Taken, source, cause);
                }
            }
        }

        private static ResourceStatistic TryGetResource(StatisticState statistics, ResourceStatisticDefinition definition) {
            ResourceStatistic found;
            return statistics.TryGet(definition, out found) ? found : null;
        }

        private static float Current(Dictionary<ResourceStatistic, float> current, ResourceStatistic resource) {
            float value;
            return current.TryGetValue(resource, out value) ? value : resource.Current;
        }

        // True while the entity's tags satisfy an IgnoresDamageWhile on the statistic. A trait with no query set is ignored, so an empty one never makes the statistic immune to everything.
        private static bool IgnoresDamage(ResourceStatisticDefinition statistic, TagState tags) {
            if (tags == null) return false;
            foreach (var trait in statistic.GetAll<IgnoresDamageWhile>()) {
                var query = trait.While;
                if (query.IsEmpty) continue;
                if (tags.Matches(query)) return true;
            }
            return false;
        }

        // Every Resists value statistic whose damage type is, or is above, one of the damage's types. Percentages and flats are each summed.
        private static void SumResistances(StatisticState statistics, IReadOnlyList<TagDefinition> damageTypes, out float percentage, out float flat) {
            percentage = 0f;
            flat = 0f;
            var values = statistics.Values;
            for (var i = 0; i < values.Count; i++) {
                var resists = values[i].Definition.Get<Resists>();
                if (resists == null || resists.DamageType == null) continue;
                if (!TagQuery.Has(damageTypes, resists.DamageType)) continue;
                if (resists.Kind == ResistanceKind.Percentage) percentage += values[i].Value; else flat += values[i].Value;
            }
        }

        private struct Protector {
            public ResourceStatistic Resource;
            public DamageOrder Order;
        }

        // The resources standing in front of the target for this hit, lowest order first.
        private static List<Protector> ProtectorsOf(StatisticState statistics, TagState tags, ResourceStatistic target, in HitInfo hit, Dictionary<ResourceStatistic, float> current) {
            var list = new List<Protector>();
            var resources = statistics.Resources;
            for (var i = 0; i < resources.Count; i++) {
                var resource = resources[i];
                if (resource == target) continue;
                var order = resource.Definition.Get<DamageOrder>();
                if (order == null || !Contains(order.InFrontOf, target.Definition)) continue;
                if (!order.OnlyFor.IsEmpty && !order.OnlyFor.Matches(hit.Tags)) continue;
                if (IgnoresDamage(resource.Definition, tags)) continue;

                var protector = new Protector { Resource = resource, Order = order };
                var at = list.Count;
                while (at > 0 && list[at - 1].Order.Order > order.Order) at--;
                list.Insert(at, protector);
            }
            return list;
        }

        private static bool Contains(IReadOnlyList<ResourceStatisticDefinition> list, ResourceStatisticDefinition item) {
            for (var i = 0; i < list.Count; i++) {
                if (list[i] == item) return true;
            }
            return false;
        }
    }
}
