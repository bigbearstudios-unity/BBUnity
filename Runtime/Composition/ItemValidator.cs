using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BBUnity.Support.Validation;
using UnityEngine;

namespace BBUnity.Composition {

    /// <summary>
    /// The checks every layer item gets for free, so the author of a new item writes none of them: the shape mistakes that
    /// otherwise show up as an item that silently does not save, or cannot be created from the type picker. The item's own
    /// <see cref="LayerItem.Validate"/> then reports bad settings. The type checks run once per class.
    /// </summary>
    public static class ItemValidator {

        private static readonly Dictionary<Type, List<KeyValuePair<ValidationSeverity, string>>> ShapeProblems = new Dictionary<Type, List<KeyValuePair<ValidationSeverity, string>>>();

        /// <summary>Checks one item held by <paramref name="owner"/>. A null item is skipped (the caller reports a missing type).</summary>
        public static void Validate(LayerItem item, UnityEngine.Object owner, List<ValidationIssue> issues) {
            if (item == null) return;
            var ownerName = owner != null ? owner.name : string.Empty;
            var type = item.GetType();

            foreach (var problem in ShapeOf(type)) {
                var message = "'" + type.Name + "' on '" + ownerName + "': " + problem.Value;
                issues.Add(problem.Key == ValidationSeverity.Error ? ValidationIssue.Error(message, owner) : ValidationIssue.Warning(message, owner));
            }

            if (!item.Id.IsValid) {
                issues.Add(ValidationIssue.Warning("'" + type.Name + "' on '" + ownerName + "' has no id yet, so a child definition cannot override it. Reselect the asset, or run the layering migration.", owner));
            }

            item.Validate(new ItemValidationContext(owner), issues);
        }

        private static List<KeyValuePair<ValidationSeverity, string>> ShapeOf(Type type) {
            lock (ShapeProblems) {
                List<KeyValuePair<ValidationSeverity, string>> found;
                if (!ShapeProblems.TryGetValue(type, out found)) {
                    found = Inspect(type);
                    ShapeProblems[type] = found;
                }
                return found;
            }
        }

        private static List<KeyValuePair<ValidationSeverity, string>> Inspect(Type type) {
            var problems = new List<KeyValuePair<ValidationSeverity, string>>();

            if (!type.IsSerializable) {
                problems.Add(Problem(ValidationSeverity.Error, "it is not marked [Serializable] (each class needs its own mark), so Unity cannot save it."));
            }
            if (type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null) == null) {
                problems.Add(Problem(ValidationSeverity.Error, "it has no constructor without parameters, so the type picker and Unity cannot create it."));
            }

            for (var t = type; t != null && t != typeof(object); t = t.BaseType) {
                foreach (var field in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)) {
                    if (!IsSaved(field)) continue;
                    var fieldType = field.FieldType;
                    if (typeof(IDictionary).IsAssignableFrom(fieldType) || IsGeneric(fieldType, typeof(IDictionary<,>)) || IsGeneric(fieldType, typeof(ISet<>))) {
                        problems.Add(Problem(ValidationSeverity.Warning, "the field '" + field.Name + "' is a " + fieldType.Name + ", which Unity does not save. Use a list."));
                    } else if (fieldType.IsInterface && !field.IsDefined(typeof(SerializeReference), false)) {
                        problems.Add(Problem(ValidationSeverity.Warning, "the field '" + field.Name + "' is an interface without [SerializeReference], so Unity does not save it."));
                    }
                }
            }
            return problems;
        }

        private static bool IsSaved(FieldInfo field) {
            if (field.IsStatic || field.IsNotSerialized || field.IsInitOnly) return false;
            return field.IsPublic ? !field.IsDefined(typeof(NonSerializedAttribute), false) : field.IsDefined(typeof(SerializeField), false) || field.IsDefined(typeof(SerializeReference), false);
        }

        private static bool IsGeneric(Type type, Type definition) {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == definition) return true;
            foreach (var contract in type.GetInterfaces()) {
                if (contract.IsGenericType && contract.GetGenericTypeDefinition() == definition) return true;
            }
            return false;
        }

        private static KeyValuePair<ValidationSeverity, string> Problem(ValidationSeverity severity, string message) {
            return new KeyValuePair<ValidationSeverity, string>(severity, message);
        }
    }
}
