using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BBUnity.Editor.Migrations {

    /// <summary>
    /// Finds, previews, applies and records migrations. A migration is applied once: it runs, and when it reports no
    /// errors it is recorded, and a later apply is skipped. A dry run changes nothing and records nothing.
    /// Run a dry run first, commit the project, then apply (a migration rewrites assets, so source control is the undo).
    /// </summary>
    public sealed class MigrationService {

        public const string DefaultRecordPath = "Assets/BBUnity/MigrationRecord.asset";

        private readonly MigrationRecordAsset _record;
        private readonly bool _saveRecord;

        /// <param name="record">The record of runs.</param>
        /// <param name="saveRecord">True when the record is a project asset that should be saved after an apply.</param>
        public MigrationService(MigrationRecordAsset record, bool saveRecord = true) {
            _record = record ?? throw new ArgumentNullException(nameof(record));
            _saveRecord = saveRecord;
        }

        public MigrationRecordAsset Record => _record;

        /// <summary>The project's record asset, created at <see cref="DefaultRecordPath"/> if there is none.</summary>
        public static MigrationService ForProject() {
            foreach (var guid in AssetDatabase.FindAssets("t:MigrationRecordAsset")) {
                var existing = AssetDatabase.LoadAssetAtPath<MigrationRecordAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (existing != null) return new MigrationService(existing);
            }
            if (!AssetDatabase.IsValidFolder("Assets/BBUnity")) AssetDatabase.CreateFolder("Assets", "BBUnity");
            var created = ScriptableObject.CreateInstance<MigrationRecordAsset>();
            AssetDatabase.CreateAsset(created, DefaultRecordPath);
            return new MigrationService(created);
        }

        /// <summary>Every migration in the editor assemblies (test assemblies are left out), in the order of <see cref="MigrationIdComparer"/>.</summary>
        public static List<IMigration> FindAll() {
            var result = new List<IMigration>();
            foreach (var type in TypeCache.GetTypesDerivedFrom<IMigration>()) {
                if (type.IsAbstract || type.IsInterface || type.GetConstructor(Type.EmptyTypes) == null) continue;
                var assembly = type.Assembly.GetName().Name;
                if (assembly.EndsWith(".Tests", StringComparison.Ordinal) || assembly.EndsWith(".TestSupport", StringComparison.Ordinal)) continue;
                result.Add((IMigration)Activator.CreateInstance(type));
            }
            result.Sort((a, b) => MigrationIdComparer.Default.Compare(a.Id, b.Id));
            return result;
        }

        public bool HasRun(IMigration migration) {
            return _record.Has(migration.Id);
        }

        /// <summary>The migrations that are not recorded yet.</summary>
        public List<IMigration> Pending(IEnumerable<IMigration> migrations) {
            var pending = new List<IMigration>();
            foreach (var migration in migrations) {
                if (!HasRun(migration)) pending.Add(migration);
            }
            return pending;
        }

        /// <summary>Previews what the migration would change. Changes nothing and records nothing.</summary>
        public MigrationReport DryRun(IMigration migration) {
            return Execute(migration, true);
        }

        /// <summary>Applies the migration and records it if it succeeded. Skipped when it is already recorded.</summary>
        public MigrationReport Apply(IMigration migration) {
            if (migration == null) throw new ArgumentNullException(nameof(migration));
            if (HasRun(migration)) {
                return new MigrationReport(migration.Id, false) { SkippedAlreadyApplied = true };
            }
            var report = Execute(migration, false);
            if (report.Succeeded) {
                _record.Add(migration.Id, migration.Description, report.Changes.Count);
                if (_saveRecord) {
                    EditorUtility.SetDirty(_record);
                    AssetDatabase.SaveAssets();
                }
            }
            return report;
        }

        private static MigrationReport Execute(IMigration migration, bool dryRun) {
            if (migration == null) throw new ArgumentNullException(nameof(migration));
            try {
                return migration.Run(dryRun) ?? new MigrationReport(migration.Id, dryRun);
            } catch (Exception e) {
                var failed = new MigrationReport(migration.Id, dryRun);
                failed.Errors.Add("The migration threw: " + e.Message);
                Debug.LogException(e);
                return failed;
            }
        }

        [MenuItem("BBUnity/Migrations/Preview Pending (Dry Run)")]
        private static void PreviewPending() {
            var service = ForProject();
            var pending = service.Pending(FindAll());
            if (pending.Count == 0) { Debug.Log("No pending migrations."); return; }
            foreach (var migration in pending) Log(migration.Description, service.DryRun(migration));
        }

        [MenuItem("BBUnity/Migrations/Apply Pending...")]
        private static void ApplyPending() {
            var service = ForProject();
            var pending = service.Pending(FindAll());
            if (pending.Count == 0) { Debug.Log("No pending migrations."); return; }
            if (!EditorUtility.DisplayDialog("Apply migrations", pending.Count + " migration(s) will change project assets.\n\nCommit your work first: source control is the undo. Run 'Preview Pending (Dry Run)' to see the changes.", "Apply", "Cancel")) return;
            foreach (var migration in pending) Log(migration.Description, service.Apply(migration));
            AssetDatabase.Refresh();
        }

        private static void Log(string description, MigrationReport report) {
            var lines = new List<string> { report.Summary, description };
            lines.AddRange(report.Changes);
            foreach (var error in report.Errors) lines.Add("ERROR: " + error);
            var text = string.Join("\n", lines);
            if (report.Succeeded) Debug.Log(text); else Debug.LogError(text);
        }
    }
}
