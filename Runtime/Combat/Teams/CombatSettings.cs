using System;
using BBUnity.Core;
using UnityEngine;

namespace BBUnity.Combat {

    /// <summary>
    /// The combat section of <see cref="BBUnitySettings"/>: the game's team rules and its friendly fire setting. It ships in builds, since
    /// the game reads it at run time (<see cref="CombatRelations.For"/>).
    /// </summary>
    [Serializable, SettingsSection(SettingsSectionScope.Runtime)]
    public sealed class CombatSettings : BBUnitySettingsSection {

        [SerializeField, Tooltip("The relation matrix between teams. Empty uses the built-in rules: different teams are hostile, a team is friendly to itself.")]
        private TeamRulesDefinition _teamRules;

        [SerializeField, Tooltip("What happens when friends hit each other and nothing more specific (the action's Hits Allies, the team pair's row) decides.")]
        private FriendlyFireSetting _friendlyFire = FriendlyFireSetting.Off;

        [Header("In combat")]
        [SerializeField, Tooltip("The counted tag combat adds to both sides of a hostile hit. Empty switches the rule off. Turn on the tag's bus flag so CombatStarted and CombatEnded are published.")]
        private BBUnity.Tags.TagDefinition _inCombatTag;

        [SerializeField, Min(0f), Tooltip("Seconds after the last hit between two entities before the tag is let go. Every hit restarts it.")]
        private float _inCombatExitSeconds = 5f;

        [Header("Combat log")]
        [SerializeField, Min(16), Tooltip("How many entries the combat log keeps. The oldest are overwritten.")]
        private int _logCapacity = 512;

        [SerializeField, Min(0), Tooltip("How many hit traces the debugger keeps, in the editor and development builds. 0 keeps none.")]
        private int _hitTraceCapacity = 64;

        [SerializeField, Min(0f), Tooltip("Seconds between hits for them to count as one combo.")]
        private float _comboWindowSeconds = 2f;

        public TeamRulesDefinition TeamRules => _teamRules;

        public BBUnity.Tags.TagDefinition InCombatTag => _inCombatTag;

        public float InCombatExitSeconds => _inCombatExitSeconds;

        public int LogCapacity => _logCapacity;

        public int HitTraceCapacity => _hitTraceCapacity;

        public float ComboWindowSeconds => _comboWindowSeconds;

        public void SetInCombat(BBUnity.Tags.TagDefinition tag, float exitSeconds = 5f) {
            _inCombatTag = tag;
            _inCombatExitSeconds = exitSeconds;
        }

        public FriendlyFireSetting FriendlyFire => _friendlyFire;

        public void SetTeamRules(TeamRulesDefinition rules) { _teamRules = rules; }

        public void SetFriendlyFire(FriendlyFireSetting setting) { _friendlyFire = setting; }

        /// <summary>The service these settings describe.</summary>
        public CombatRelations CreateRelations() {
            var rules = Combat.TeamRules.Build(new[] { _teamRules });
            return new CombatRelations(rules, _friendlyFire);
        }
    }
}
