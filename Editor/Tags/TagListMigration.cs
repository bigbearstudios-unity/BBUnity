using System;
using System.Collections.Generic;
using BBUnity.Editor.Migrations;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Tags {

    /// <summary>
    /// Moves the old tag lists into the new <c>TagSet</c> and <c>TagQuery</c> fields (Tags.md): an attack's and an action's
    /// tags, a combatant's and a controller's surface tags, a parry action's unparryable tags, and the attack and receiver
    /// tags of every hit effect row. The tags are the same assets, so nothing is lost; each old list is emptied after its
    /// tags are copied. It reads prefabs and assets (it does not open scenes, so a scene object with its own overrides is
    /// not changed). Safe to run twice: the second run finds every old list empty.
    /// </summary>
    public sealed class TagListMigration : IMigration {

        private readonly struct Move {
            public readonly string Owner;
            public readonly string Legacy;
            public readonly string Target;

            public Move(string owner, string legacy, string target) {
                Owner = owner;
                Legacy = legacy;
                Target = target;
            }
        }

        // The owner is the class that declares the field (matched by name, so game classes need no reference here).
        private static readonly Move[] Moves = {
            new Move("CombatActionDefinition", "_tags", "_tagSet._tags"),
            new Move("ParryActionDefinition", "_unparryableTags", "_unparryable._tags"),
            new Move("HitEffectRule", "_attackTags", "_attack._all._tags"),
            new Move("HitEffectRule", "_receiverTags", "_receiver._all._tags"),
        };

        private readonly Func<IEnumerable<UnityEngine.Object>> _objects;

        public TagListMigration() : this(FindProjectObjects) { }

        public TagListMigration(Func<IEnumerable<UnityEngine.Object>> objects) {
            _objects = objects;
        }

        public string Id => "4.2.tag-lists-to-tag-sets";

        public string Description => "Move the old tag lists on attacks, actions, combatants, controllers, parry actions and hit effect rows into TagSet and TagQuery fields.";

        public MigrationReport Run(bool dryRun) {
            var report = new MigrationReport(Id, dryRun);
            var changed = false;
            foreach (var target in _objects()) {
                if (target == null) continue;
                if (MigrateObject(target, dryRun, report)) changed = true;
            }
            if (!dryRun && changed) AssetDatabase.SaveAssets();
            return report;
        }

        private static bool MigrateObject(UnityEngine.Object target, bool dryRun, MigrationReport report) {
            var so = new SerializedObject(target);
            var found = new List<(string Path, string ParentPath, Move Move)>();

            var iterator = so.GetIterator();
            while (iterator.Next(true)) {
                if (!iterator.isArray || iterator.propertyType != SerializedPropertyType.Generic || iterator.arraySize == 0) continue;
                foreach (var move in Moves) {
                    if (iterator.name != move.Legacy) continue;
                    var path = iterator.propertyPath;
                    var dot = path.LastIndexOf('.');
                    var parentPath = dot < 0 ? string.Empty : path.Substring(0, dot);
                    if (OwnerIs(so, target, parentPath, move.Owner)) found.Add((path, parentPath, move));
                }
            }
            if (found.Count == 0) return false;

            foreach (var item in found) {
                var legacy = so.FindProperty(item.Path);
                var destination = so.FindProperty(item.ParentPath.Length == 0 ? item.Move.Target : item.ParentPath + "." + item.Move.Target);
                if (destination == null || !destination.isArray) {
                    report.Errors.Add(target.name + " (" + item.Path + "): the new field " + item.Move.Target + " was not found.");
                    continue;
                }

                var moved = legacy.arraySize;
                report.Changes.Add(target.name + " (" + item.Path + "): " + moved + " tag(s) to " + item.Move.Target);
                if (dryRun) continue;

                var existing = new HashSet<UnityEngine.Object>();
                for (var i = 0; i < destination.arraySize; i++) existing.Add(destination.GetArrayElementAtIndex(i).objectReferenceValue);
                for (var i = 0; i < legacy.arraySize; i++) {
                    var tag = legacy.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (tag == null || !existing.Add(tag)) continue;
                    destination.arraySize++;
                    destination.GetArrayElementAtIndex(destination.arraySize - 1).objectReferenceValue = tag;
                }
                legacy.arraySize = 0;
            }

            if (dryRun) return false;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
            return true;
        }

        // A field in the object's own class (or a base class) belongs to that class; one inside a serialized struct or class
        // belongs to that nested type, which Unity reports by name.
        private static bool OwnerIs(SerializedObject so, UnityEngine.Object target, string parentPath, string owner) {
            if (parentPath.Length == 0) {
                for (var type = target.GetType(); type != null; type = type.BaseType) {
                    if (type.Name == owner) return true;
                }
                return false;
            }
            var parent = so.FindProperty(parentPath);
            return parent != null && parent.type == owner;
        }

        private static IEnumerable<UnityEngine.Object> FindProjectObjects() {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab")) {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (prefab == null) continue;
                foreach (var component in prefab.GetComponentsInChildren<Component>(true)) {
                    if (component != null) yield return component;
                }
            }
            foreach (var guid in AssetDatabase.FindAssets("t:ScriptableObject")) {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.StartsWith("Assets/", StringComparison.Ordinal) && !path.StartsWith("Packages/BBUnity/", StringComparison.Ordinal)) continue;
                var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
                if (asset != null) yield return asset;
            }
        }
    }
}
