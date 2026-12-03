using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using BBUnity.Identity;

namespace BBUnity.Editor.Identity.Tests {

    public class UniqueBehaviourSerializationTests {

        // Unity cannot serialize a class whose parent has a serialized field of the same name ("The same field name is
        // serialized multiple times"). Every class that derives from UniqueBehaviour must avoid the base field names.
        [Test]
        public void No_subclass_repeats_a_serialized_field_name_of_its_parents() {
            var problems = new List<string>();
            foreach (var type in TypeCache.GetTypesDerivedFrom<UniqueBehaviour>()) {
                var seen = new Dictionary<string, Type>();
                for (var t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType) {
                    foreach (var field in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)) {
                        if (!IsSerialized(field)) continue;
                        Type first;
                        if (seen.TryGetValue(field.Name, out first)) problems.Add(type.Name + ": '" + field.Name + "' is in both " + first.Name + " and " + t.Name);
                        else seen.Add(field.Name, t);
                    }
                }
            }
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        private static bool IsSerialized(FieldInfo field) {
            if (field.IsStatic || field.IsInitOnly || field.IsDefined(typeof(NonSerializedAttribute), false)) return false;
            return field.IsPublic || field.IsDefined(typeof(SerializeField), false);
        }
    }
}
