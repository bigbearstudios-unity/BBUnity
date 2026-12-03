using System;
using System.Collections.Generic;

namespace BBUnity {
    /// <summary>
    /// The runtime list of the types that implement each <see cref="ExtensionPointAttribute"/> base. Generated code
    /// fills it (see <see cref="ITypeIndexRegistration"/>); nothing at runtime scans assemblies. Each list is ordered by
    /// full type name, so the order is the same in every run and build.
    /// </summary>
    public static class TypeIndex {

        private static readonly object Gate = new object();
        private static readonly Type[] None = new Type[0];

        // Replaced as a whole on every change, so a reader never sees a list that is being edited.
        private static Dictionary<Type, Type[]> _index = new Dictionary<Type, Type[]>();

        // Type names, current and former ([BBUnityMovedFrom]), to the registered type. Same copy-on-write rule.
        private static Dictionary<string, Type> _names = new Dictionary<string, Type>(StringComparer.Ordinal);

        /// <summary>The concrete types registered under the extension point <typeparamref name="T"/>. Empty if none.</summary>
        public static IReadOnlyList<Type> Get<T>() {
            return Get(typeof(T));
        }

        /// <summary>The concrete types registered under <paramref name="extensionPoint"/>. Empty if none.</summary>
        public static IReadOnlyList<Type> Get(Type extensionPoint) {
            if (extensionPoint == null) throw new ArgumentNullException(nameof(extensionPoint));
            Type[] types;
            return _index.TryGetValue(extensionPoint, out types) ? types : None;
        }

        /// <summary>
        /// Finds a registered type from the name stored in a save: its current full name, or a name it had before it
        /// was renamed or moved (<see cref="BBUnityMovedFromAttribute"/>). <paramref name="assemblyName"/> is optional;
        /// when given it is tried first, then the name alone. Returns null if no registered type has that name.
        /// </summary>
        public static Type Resolve(string typeName, string assemblyName = null) {
            if (string.IsNullOrEmpty(typeName)) return null;
            var names = _names;
            Type found;
            if (!string.IsNullOrEmpty(assemblyName) && names.TryGetValue(typeName + ", " + assemblyName, out found)) return found;
            return names.TryGetValue(typeName, out found) ? found : null;
        }

        /// <summary>Creates one instance of every type registered under <typeparamref name="T"/>, in index order.</summary>
        public static List<T> CreateAll<T>() where T : class {
            IReadOnlyList<Type> types = Get<T>();
            var result = new List<T>(types.Count);
            for (int i = 0; i < types.Count; i++) {
                result.Add((T)Activator.CreateInstance(types[i], true));
            }
            return result;
        }

        /// <summary>
        /// Adds implementations to an extension point. Registering a type again does nothing. Generated code calls
        /// this; so can a dynamically loaded assembly that brings its own index.
        /// </summary>
        public static void Register(Type extensionPoint, params Type[] implementations) {
            if (extensionPoint == null) throw new ArgumentNullException(nameof(extensionPoint));
            if (implementations == null) throw new ArgumentNullException(nameof(implementations));
            if (!Attribute.IsDefined(extensionPoint, typeof(ExtensionPointAttribute), false)) {
                throw new ArgumentException(extensionPoint + " is not marked with [ExtensionPoint].", nameof(extensionPoint));
            }
            foreach (Type type in implementations) {
                if (type == null) throw new ArgumentException("An implementation cannot be null.", nameof(implementations));
                if (type.IsAbstract || type.IsInterface) throw new ArgumentException(type + " is not a concrete type.", nameof(implementations));
                if (!extensionPoint.IsAssignableFrom(type)) throw new ArgumentException(type + " does not implement " + extensionPoint + ".", nameof(implementations));
            }

            lock (Gate) {
                Type[] existing;
                _index.TryGetValue(extensionPoint, out existing);

                var merged = new List<Type>(existing ?? None);
                foreach (Type type in implementations) {
                    if (!merged.Contains(type)) merged.Add(type);
                }
                merged.Sort(CompareByName);

                var next = new Dictionary<Type, Type[]>(_index);
                next[extensionPoint] = merged.ToArray();
                _index = next;

                var names = new Dictionary<string, Type>(_names, StringComparer.Ordinal);
                foreach (Type type in implementations) AddNames(names, type);
                _names = names;
            }
        }

        private static void AddNames(Dictionary<string, Type> names, Type type) {
            names[FullName(type.Namespace, BBUnityMovedFromAttribute.SerializedName(type))] = type;
            foreach (BBUnityMovedFromAttribute moved in type.GetCustomAttributes(typeof(BBUnityMovedFromAttribute), false)) {
                var old = moved.Resolve(type);
                string name = FullName(old.Namespace, old.Name);
                names[name] = type;
                names[name + ", " + old.Assembly] = type;
            }
        }

        private static string FullName(string ns, string name) {
            return string.IsNullOrEmpty(ns) ? name : ns + "." + name;
        }

        private static int CompareByName(Type a, Type b) {
            int byName = string.CompareOrdinal(a.FullName, b.FullName);
            return byName != 0 ? byName : string.CompareOrdinal(a.AssemblyQualifiedName, b.AssemblyQualifiedName);
        }

        /// <summary>Replaces the index with an empty one until the returned scope is disposed. For tests.</summary>
        internal static IDisposable Isolate() {
            return new IsolationScope();
        }

        private sealed class IsolationScope : IDisposable {
            private readonly Dictionary<Type, Type[]> _saved;
            private readonly Dictionary<string, Type> _savedNames;

            public IsolationScope() {
                lock (Gate) {
                    _saved = _index;
                    _savedNames = _names;
                    _index = new Dictionary<Type, Type[]>();
                    _names = new Dictionary<string, Type>(StringComparer.Ordinal);
                }
            }

            public void Dispose() {
                lock (Gate) {
                    _index = _saved;
                    _names = _savedNames;
                }
            }
        }
    }
}
