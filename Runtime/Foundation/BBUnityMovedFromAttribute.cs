using System;

namespace BBUnity {
    /// <summary>
    /// Records where a type used to live, after it was renamed or moved to another namespace or assembly. Unity stores
    /// the namespace, assembly and name of every <c>[SerializeReference]</c> type in scenes, prefabs and assets, and
    /// the save system stores type names too, so a rename without this attribute orphans that data.
    /// <c>MigrationService</c> reads it to rewrite old names in project assets, and <see cref="TypeIndex.Resolve"/>
    /// reads it to resolve old names from a save. A part that did not change is left <c>null</c>. A type that has moved
    /// more than once carries one attribute per former home. Keep the attribute for as long as old data can exist.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum | AttributeTargets.Interface, AllowMultiple = true, Inherited = false)]
    public sealed class BBUnityMovedFromAttribute : Attribute {

        public BBUnityMovedFromAttribute(string oldNamespace, string oldAssembly, string oldName) {
            OldNamespace = oldNamespace;
            OldAssembly = oldAssembly;
            OldName = oldName;
        }

        /// <summary>The former namespace, "" for the global namespace, or null if it did not change.</summary>
        public string OldNamespace { get; }

        /// <summary>The former assembly name (without extension), or null if it did not change.</summary>
        public string OldAssembly { get; }

        /// <summary>The former type name (nested types as <c>Outer/Inner</c>), or null if it did not change.</summary>
        public string OldName { get; }

        /// <summary>The former namespace, assembly and name with the unchanged parts taken from <paramref name="current"/>.</summary>
        public (string Namespace, string Assembly, string Name) Resolve(Type current) {
            if (current == null) throw new ArgumentNullException(nameof(current));
            return (OldNamespace ?? current.Namespace ?? string.Empty,
                    OldAssembly ?? current.Assembly.GetName().Name,
                    OldName ?? SerializedName(current));
        }

        /// <summary>The name Unity writes for a type: nested types are <c>Outer/Inner</c>.</summary>
        public static string SerializedName(Type type) {
            if (type == null) throw new ArgumentNullException(nameof(type));
            return type.DeclaringType == null ? type.Name : SerializedName(type.DeclaringType) + "/" + type.Name;
        }
    }
}
