using BBUnity.Entities;

namespace BBUnity.Combat {

    /// <summary>
    /// The combat side of "who may hit whom": the relation chain, the team rules and the friendly fire settings, and the one question
    /// <see cref="CanHit"/>. Plain logic, given what it needs. In a game it is found with <see cref="For"/>, which builds it from the
    /// <see cref="CombatSettings"/> the first time and keeps it on the session; a test builds its own.
    /// </summary>
    public sealed class CombatRelations {

        public CombatRelations(TeamRules rules = null, FriendlyFireSetting? friendlyFire = null) {
            Rules = rules ?? new TeamRules();
            Chain = RelationChain.Standard(Rules);
            FriendlyFire = friendlyFire ?? FriendlyFireSetting.Off;
        }

        public TeamRules Rules { get; }

        public RelationChain Chain { get; }

        /// <summary>The game's friendly fire setting.</summary>
        public FriendlyFireSetting FriendlyFire { get; set; }

        /// <summary>A setting that replaces the game's (a difficulty level), or null for none.</summary>
        public FriendlyFireSetting? DifficultyOverride { get; set; }

        /// <summary>The setting in force: the difficulty's when there is one, else the game's.</summary>
        public FriendlyFireSetting EffectiveFriendlyFire => DifficultyOverride ?? FriendlyFire;

        /// <summary>The service of the running session, built from the project's <see cref="CombatSettings"/> on first use.</summary>
        public static CombatRelations For(GameSession session) {
            if (session == null) throw new System.ArgumentNullException(nameof(session));
            var existing = session.Get<CombatRelations>();
            if (existing != null) return existing;

            var section = Core.BBUnitySettings.Load()?.GetSection<CombatSettings>();
            var relations = section != null ? section.CreateRelations() : new CombatRelations();
            session.Register(relations);
            return relations;
        }

        public Relation GetRelation(EntityModel a, EntityModel b) { return Chain.Get(a, b); }

        /// <summary>
        /// Whether <paramref name="attacker"/> may hit <paramref name="receiver"/> with <paramref name="action"/>, and how much of the
        /// damage lands. In order: the same entity needs the action's <c>SelfDamage</c>; a hostile one is always allowed; otherwise the team
        /// pair's own row decides if it has an opinion; a neutral one follows the rules; a friend is hit when the action says
        /// <c>HitsAllies</c>, else by the friendly fire setting (off, a share, or full). Healing and buffs do not ask this.
        /// </summary>
        public HitPermission CanHit(EntityModel attacker, EntityModel receiver, CombatActionDefinition action) {
            var relation = Chain.Get(attacker, receiver);

            if (relation == Relation.Self) {
                return action != null && action.SelfDamage ? HitPermission.Allow(relation) : HitPermission.Refuse(relation, HitRefusal.SelfDamageNotAllowed);
            }
            if (relation == Relation.Hostile) return HitPermission.Allow(relation);

            var pair = Rules.PermissionFor(attacker.Teams.Team, receiver.Teams.Team);
            if (pair == PairPermission.Forbid) return HitPermission.Refuse(relation, HitRefusal.PairForbids);
            if (pair == PairPermission.Allow) return HitPermission.Allow(relation);

            if (relation == Relation.Neutral) {
                return Rules.NeutralsCanBeHit ? HitPermission.Allow(relation) : HitPermission.Refuse(relation, HitRefusal.NeutralProtected);
            }

            if (action != null && action.HitsAllies) return HitPermission.Allow(relation);
            var scale = EffectiveFriendlyFire.Scale;
            return scale > 0f ? HitPermission.Allow(relation, scale) : HitPermission.Refuse(relation, HitRefusal.FriendlyFireOff);
        }
    }
}
