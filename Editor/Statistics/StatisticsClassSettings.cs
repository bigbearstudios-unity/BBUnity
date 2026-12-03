using UnityEngine;

namespace BBUnity.Editor.Statistics {

    /// <summary>
    /// How the generated statistics class is written: its name, namespace and file. The name is the developer's, because a
    /// project may already have a type called <c>Statistics</c>; the generator refuses a name that clashes. Created by
    /// <c>BBUnity &gt; Statistics &gt; Statistics Class Settings</c>.
    /// </summary>
    public sealed class StatisticsClassSettings : ScriptableObject {

        public const string DefaultClassName = "Statistics";
        public const string DefaultPath = "Assets/Scripts/Generated/Statistics.g.cs";

        [SerializeField, Tooltip("The name of the generated static class, as it is written in game code (Statistics.Health).")]
        private string _className = DefaultClassName;

        [SerializeField, Tooltip("The namespace of the generated class. Leave blank for none. Use one that is not under BBUnity.")]
        private string _namespace = string.Empty;

        [SerializeField, Tooltip("Where the file is written. It must be under Assets, and in the game's own assembly (next to the game's scripts).")]
        private string _outputPath = DefaultPath;

        public string ClassName {
            get { return _className; }
            set { _className = value; }
        }

        public string Namespace {
            get { return _namespace; }
            set { _namespace = value; }
        }

        public string OutputPath {
            get { return _outputPath; }
            set { _outputPath = value; }
        }
    }
}
