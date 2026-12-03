using System;
using System.Collections.Generic;
using System.Reflection;
using BBUnity.Combat;
using BBUnity.Composition;
using BBUnity.Editor.Identity;
using BBUnity.Entities.Building;
using BBUnity.Magnitudes;
using BBUnity.Statistics;
using BBUnity.StatusEffects;
using BBUnity.Tags;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Rpg {

    /// <summary>
    /// Fills <c>Assets/BBUnity/Test Assets</c> with a small, connected set of definitions to try the editors and the combat pipeline
    /// on: damage and entity tags (with a parent), resistance statistics, statistic sets (a parent and a child), status effects (damage
    /// over time, blocks, a reflect and a child effect), combat actions (cooldown, costs, damage, tags, requirements, a child
    /// action and one that hits allies), teams with a rules matrix (and charm and fear effects that change them) and entities. The folder is deleted and rebuilt on every run, so edits made in it are lost. Health, Poise and Mana come
    /// from <see cref="DefaultStatisticsInstaller"/>, which only creates what is missing, so they stay where they are.
    /// </summary>
    public static class TestAssetGenerator {

        public const string Folder = "Assets/BBUnity/Test Assets";

        [MenuItem("BBUnity/In Development/Generate Test Assets")]
        private static void GenerateFromMenu() {
            if (AssetDatabase.IsValidFolder(Folder) && !EditorUtility.DisplayDialog("Generate Test Assets",
                    "'" + Folder + "' will be deleted and built again. Anything you changed in it is lost.", "Regenerate", "Cancel")) return;

            var count = Generate(Folder);

            var problems = new List<string>();
            DefinitionRegistryBuilder.Rebuild(null, problems);
            foreach (var problem in problems) Debug.LogWarning("Definition registry: " + problem);

            var hero = AssetDatabase.LoadAssetAtPath<EntityDefinition>(Folder + "/Entities/Skeleton.asset");
            if (hero != null) { Selection.activeObject = hero; EditorGUIUtility.PingObject(hero); }
            Debug.Log("Generated " + count + " test asset(s) in " + Folder + ".");
        }

        /// <summary>Clears <paramref name="root"/> and builds the test assets in it. Returns how many assets it made.</summary>
        public static int Generate(string root) {
            if (string.IsNullOrEmpty(root) || !root.StartsWith("Assets/", StringComparison.Ordinal)) throw new ArgumentException("The folder must be inside Assets.", nameof(root));

            if (AssetDatabase.IsValidFolder(root)) AssetDatabase.DeleteAsset(root);
            EnsureFolder(root);

            var made = new Maker(root);
            var defaults = DefaultStatisticsInstaller.Install(DefaultStatisticsInstaller.SuggestedFolder);

            // ---- tags ----
            var elemental = made.Tag("Elemental", null);
            var fire = made.Tag("Fire", elemental);
            var ice = made.Tag("Ice", elemental);
            var physical = made.Tag("Physical", null);
            var poison = made.Tag("Poison", null);
            var undead = made.Tag("Undead", null);
            var burning = made.Tag("Burning", null);
            var unparryable = made.Tag("Unparryable", null);
            var player = made.Tag("Player", null);

            // ---- teams and their rules ----
            var playerTeam = made.Team("Player");
            var undeadTeam = made.Team("Undead");
            var wolvesTeam = made.Team("Wolves");
            var environmentTeam = made.Team("Environment");
            made.Rules("Team Rules", rules => {
                rules.SetRow(playerTeam, wolvesTeam, Relation.Neutral);
                rules.SetRow(wolvesTeam, undeadTeam, Relation.Hostile);
                rules.SetRow(environmentTeam, playerTeam, Relation.Hostile);
                rules.SetRow(environmentTeam, undeadTeam, Relation.Hostile);
                rules.AddTeam(playerTeam);
                rules.AddTeam(undeadTeam);
                rules.AddTeam(wolvesTeam);
                rules.AddTeam(environmentTeam);
            });

            // ---- statistics ----
            var fireResistance = made.Value("Fire Resistance", 0f, Resists(fire, ResistanceKind.Percentage));
            var iceResistance = made.Value("Ice Resistance", 0f, Resists(ice, ResistanceKind.Percentage));
            var armor = made.Value("Armor", 0f, Resists(physical, ResistanceKind.Flat));

            // ---- statistic sets: Creature, then Undead Creature under it ----
            var creature = made.StatisticSet("Creature", null,
                new StatisticEntry(defaults.Health).WithRange(0f, 100f), new StatisticEntry(defaults.Poise));
            var undeadCreature = made.StatisticSet("Undead Creature", creature,
                new StatisticEntry(fireResistance, -0.5f), new StatisticEntry(iceResistance, 0.5f), new StatisticEntry(armor, 2f));
            var heroSet = made.StatisticSet("Hero", creature,
                new StatisticEntry(defaults.Mana), new StatisticEntry(fireResistance, 0.1f));

            // ---- status effects ----
            var burn = made.Effect("Burn", new StatusEffectSettings().WithDuration(5f).WithStacking(StatusStacking.Refresh).WithTags(TagSet.Of(burning)),
                new PeriodicPart(defaults.Health, PeriodicKind.Damage, 1f, 5f).OfType(fire));
            made.EffectChild("Greater Burn", burn, new StatusEffectSettings().WithDuration(8f).WithTags(TagSet.Of(burning)),
                new PeriodicPart(defaults.Health, PeriodicKind.Damage, 0.5f, 8f).OfType(fire));
            made.Effect("Venom", new StatusEffectSettings().WithDuration(6f),
                new PeriodicPart(defaults.Health, PeriodicKind.Damage, 1f, 3f).OfType(poison).Bypassing());
            made.Effect("Armor Boost", new StatusEffectSettings().WithDuration(10f),
                new ModifierPart(armor, ModifierOperation.Flat, 5f));
            made.Effect("Block Next Hit", new StatusEffectSettings().WithDuration(0f, 1),
                new InterceptorPart(InterceptorMode.Block));
            made.Effect("Fire Ward", new StatusEffectSettings().WithDuration(10f).WithBlockedBy(TagQuery.MustHave(burning)),
                new InterceptorPart(InterceptorMode.Block).OnlyFor(TagQuery.MustHave(fire)).WithoutCharge());
            made.Effect("Charm", new StatusEffectSettings().WithDuration(8f), new TeamPart(TeamChange.JoinApplierTeam));
            made.Effect("Fear", new StatusEffectSettings().WithDuration(6f), new TeamPart(TeamChange.OverrideRelation, playerTeam, Relation.Hostile));
            made.Effect("Thorns", new StatusEffectSettings().WithDuration(10f),
                new InterceptorPart(InterceptorMode.Block).Reflecting(0.5f).WithoutCharge());

            // ---- combat actions ----
            var slash = made.Action("Slash", null,
                new Cooldown(500),
                new DealsDamage(Damage(defaults.Health, 10f)),
                new CarriesTags(TagSet.Of(physical)));
            made.Action("Heavy Slash", slash,
                new Costs(new ResourceCost(defaults.Mana, 10f)));
            made.Action("Fireball", null,
                new Cooldown(1500),
                new Costs(new ResourceCost(defaults.Mana, 20f)),
                new DealsDamage(Damage(defaults.Health, 15f), Damage(defaults.Poise, 20f)),
                new CarriesTags(TagSet.Of(fire, unparryable)));
            made.Action("Cleave", slash,
                new HitPermissions(true, false));
            made.Action("Undead Smite", null,
                new Requirements(TagQuery.MustHave(player)),
                new DealsDamage(Damage(defaults.Health, 25f)),
                new CarriesTags(TagSet.Of(physical)));

            // ---- entities ----
            made.Entity("Skeleton", undeadCreature, TagSet.Of(undead), undeadTeam);
            made.Entity("Hero", heroSet, TagSet.Of(player), playerTeam);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return made.Count;
        }

        private static Resists Resists(TagDefinition damageType, ResistanceKind kind) {
            var resists = new Resists();
            Set(resists, "_damageType", damageType);
            Set(resists, "_kind", kind);
            return resists;
        }

        private static DamageEntry Damage(ResourceStatisticDefinition target, float amount) {
            var magnitude = new FixedMagnitude();
            Set(magnitude, "_amount", amount);
            var entry = new DamageEntry();
            Set(entry, "_target", target);
            Set(entry, "_damageValue", magnitude);
            return entry;
        }

        // The definitions keep their data in private serialized fields, so the generator sets them the way the inspector would.
        private static void Set(object target, string field, object value) {
            for (var type = target.GetType(); type != null; type = type.BaseType) {
                var info = type.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (info == null) continue;
                info.SetValue(target, value);
                return;
            }
            throw new ArgumentException("No field " + field + " on " + target.GetType().Name);
        }

        private static void EnsureFolder(string folder) {
            var parent = "Assets";
            var segments = folder.Split('/');
            for (var i = 1; i < segments.Length; i++) {
                var path = parent + "/" + segments[i];
                if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent, segments[i]);
                parent = path;
            }
        }

        // Creates each asset in its own subfolder, names it (which also gives it its id once imported) and counts what it made.
        private sealed class Maker {

            private readonly string _root;

            public Maker(string root) { _root = root; }

            public int Count { get; private set; }

            public TagDefinition Tag(string name, TagDefinition parent) {
                return Create<TagDefinition>("Tags", name, tag => { if (parent != null) Set(tag, "_parent", parent); });
            }

            public ValueStatisticDefinition Value(string name, float baseValue, params StatisticTrait[] traits) {
                return Create<ValueStatisticDefinition>("Statistics", name, definition => {
                    Set(definition, "_baseValue", baseValue);
                    foreach (var trait in traits) definition.AddTrait(trait);
                });
            }

            public StatisticSetDefinition StatisticSet(string name, StatisticSetDefinition parent, params StatisticEntry[] entries) {
                return Create<StatisticSetDefinition>("Statistic Sets", name, set => {
                    if (parent != null) set.SetParent(parent);
                    foreach (var entry in entries) set.Add(entry);
                });
            }

            public StatusEffectDefinition Effect(string name, StatusEffectSettings settings, params StatusEffectPart[] parts) {
                return Create<StatusEffectDefinition>("Status Effects", name, effect => {
                    effect.SetSettings(settings);
                    foreach (var part in parts) effect.AddPart(part);
                });
            }

            public StatusEffectDefinition EffectChild(string name, StatusEffectDefinition parent, StatusEffectSettings settings, params StatusEffectPart[] parts) {
                return Create<StatusEffectDefinition>("Status Effects", name, effect => {
                    effect.SetParent(parent);
                    effect.SetOverrideSettings(true);
                    effect.SetSettings(settings);
                    foreach (var part in parts) effect.AddPart(part);
                });
            }

            public CombatActionDefinition Action(string name, CombatActionDefinition parent, params ActionTrait[] traits) {
                return Create<CombatActionDefinition>("Actions", name, action => {
                    if (parent != null) action.SetParent(parent);
                    foreach (var trait in traits) action.AddTrait(trait);
                });
            }

            public EntityDefinition Entity(string name, StatisticSetDefinition statistics, TagSet permanentTags, TeamDefinition team = null) {
                return Create<EntityDefinition>("Entities", name, entity => {
                    entity.SetStatisticSet(statistics);
                    Set(entity, "_permanentTags", permanentTags);
                    if (team != null) entity.AddTrait(new Team(team));
                });
            }

            public TeamDefinition Team(string name) {
                return Create<TeamDefinition>("Teams", name, null);
            }

            public TeamRulesDefinition Rules(string name, Action<TeamRulesDefinition> build) {
                return Create<TeamRulesDefinition>("Teams", name, build);
            }

            private T Create<T>(string subfolder, string name, Action<T> build) where T : ScriptableObject {
                var folder = _root + "/" + subfolder;
                EnsureFolder(folder);

                var asset = ScriptableObject.CreateInstance<T>();
                asset.name = name;
                build?.Invoke(asset);
                var path = folder + "/" + name + ".asset";
                AssetDatabase.CreateAsset(asset, path);

                var serialized = new SerializedObject(asset);
                var nameProperty = serialized.FindProperty("_name");
                if (nameProperty != null) nameProperty.stringValue = name;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                EditorUtility.SetDirty(asset);
                AssetDatabase.ImportAsset(path);
                Count++;
                return asset;
            }
        }
    }
}
