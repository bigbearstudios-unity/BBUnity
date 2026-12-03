using System.Collections.Generic;
using BBUnity.Entities;
using BBUnity.Identity;
using BBUnity.Statistics;
using BBUnity.Statistics.Tests;
using BBUnity.StatusEffects;
using BBUnity.TestSupport;
using NUnit.Framework;
using UnityEngine;

namespace BBUnity.Combat.Tests {

    /// <summary>Teams: the merged rules, the relation chain, <c>CanHit</c> at each level, what a status effect changes, and the damage scale.</summary>
    public class TeamTests : StatisticTestBase {

        private TestGame _game;
        private TeamDefinition _player;
        private TeamDefinition _undead;
        private TeamDefinition _wolves;
        private ResourceStatisticDefinition _health;

        [SetUp]
        public void SetUp() {
            _game = TestGame.Create();
            _player = MakeTeam("Player");
            _undead = MakeTeam("Undead");
            _wolves = MakeTeam("Wolves");
            _health = Resource("Health", 100f);
        }

        [TearDown]
        public void TearDown() {
            _game.Dispose();
        }

        private TeamDefinition MakeTeam(string name) {
            var team = Made(ScriptableObject.CreateInstance<TeamDefinition>());
            team.name = name;
            Set(team, "_uniqueId", UniqueId.FromKey("test.team." + name));
            return team;
        }

        private TeamRulesDefinition Rules(params TeamRelationRow[] rows) {
            var rules = Made(ScriptableObject.CreateInstance<TeamRulesDefinition>());
            rules.name = "Rules" + rows.Length;
            foreach (var row in rows) rules.SetRow(row.A, row.B, row.Relation, row.Damage);
            return rules;
        }

        private EntityModel On(TeamDefinition team) {
            var traits = team != null ? new Composition.Trait[] { new Team(team) } : new Composition.Trait[0];
            return Build(_game, Entity(new[] { new StatisticEntry(_health) }, traits));
        }

        private CombatActionDefinition Action(bool hitsAllies = false, bool selfDamage = false) {
            var action = Made(ScriptableObject.CreateInstance<CombatActionDefinition>());
            action.name = "Swing";
            Set(action, "_uniqueId", UniqueId.FromKey("test.action.swing" + hitsAllies + selfDamage));
            if (hitsAllies || selfDamage) action.AddTrait(new HitPermissions(hitsAllies, selfDamage));
            return action;
        }

        private static CombatRelations Relations(TeamRulesDefinition rules, FriendlyFireSetting? friendlyFire = null) {
            return new CombatRelations(TeamRules.Build(new[] { rules }), friendlyFire);
        }

        // ---- the merged rules ----

        [Test]
        public void With_no_row_different_teams_are_hostile_and_a_team_is_friendly_to_itself() {
            var rules = TeamRules.Build(new[] { Rules() });

            Assert.That(rules.Get(_player, _undead), Is.EqualTo(Relation.Hostile));
            Assert.That(rules.Get(_player, _player), Is.EqualTo(Relation.Friendly));
            Assert.That(rules.Get(null, _player), Is.EqualTo(Relation.Neutral));
        }

        [Test]
        public void A_row_applies_to_the_pair_in_either_order() {
            var rules = TeamRules.Build(new[] { Rules(new TeamRelationRow(_player, _wolves, Relation.Friendly)) });

            Assert.That(rules.Get(_player, _wolves), Is.EqualTo(Relation.Friendly));
            Assert.That(rules.Get(_wolves, _player), Is.EqualTo(Relation.Friendly));
        }

        [Test]
        public void Rules_assets_are_merged_and_a_clash_keeps_the_first_and_is_reported() {
            var first = Rules(new TeamRelationRow(_player, _wolves, Relation.Friendly));
            var second = Rules(new TeamRelationRow(_wolves, _player, Relation.Hostile), new TeamRelationRow(_undead, _wolves, Relation.Neutral));

            var rules = TeamRules.Build(new[] { first, second });

            Assert.That(rules.Get(_player, _wolves), Is.EqualTo(Relation.Friendly));
            Assert.That(rules.Get(_undead, _wolves), Is.EqualTo(Relation.Neutral));
            Assert.That(rules.Problems.Count, Is.EqualTo(1));
        }

        [Test]
        public void The_first_rules_asset_gives_the_defaults() {
            var first = Rules();
            first.SetDefaults(Relation.Neutral, Relation.Friendly, Relation.Hostile, false);

            var rules = TeamRules.Build(new[] { first, Rules() });

            Assert.That(rules.Get(_player, _undead), Is.EqualTo(Relation.Neutral));
            Assert.That(rules.Get(null, _player), Is.EqualTo(Relation.Hostile));
            Assert.That(rules.NeutralsCanBeHit, Is.False);
        }

        // ---- the team trait and the chain ----

        [Test]
        public void An_entity_starts_on_the_team_of_its_trait_and_one_without_the_trait_is_on_none() {
            Assert.That(On(_player).Teams.Team, Is.SameAs(_player));
            Assert.That(On(null).Teams.Team, Is.Null);
        }

        [Test]
        public void The_chain_gives_self_for_the_same_entity_and_the_team_matrix_for_others() {
            var relations = Relations(Rules());
            var hero = On(_player);

            Assert.That(relations.GetRelation(hero, hero), Is.EqualTo(Relation.Self));
            Assert.That(relations.GetRelation(hero, On(_undead)), Is.EqualTo(Relation.Hostile));
            Assert.That(relations.GetRelation(hero, On(_player)), Is.EqualTo(Relation.Friendly));
        }

        [Test]
        public void A_provider_with_a_lower_order_is_asked_first() {
            var relations = Relations(Rules());
            relations.Chain.Add(new FixedProvider(Relation.Friendly), RelationChain.StandingOrder);

            Assert.That(relations.GetRelation(On(_player), On(_undead)), Is.EqualTo(Relation.Friendly));
        }

        private sealed class FixedProvider : IRelationProvider {
            private readonly Relation _relation;
            public FixedProvider(Relation relation) { _relation = relation; }
            public bool TryGetRelation(EntityModel a, EntityModel b, out Relation relation) { relation = _relation; return true; }
        }

        // ---- the team state ----

        [Test]
        public void A_pushed_team_wins_and_the_original_returns_when_the_last_push_is_removed() {
            var entity = On(_undead);
            var charm = UniqueId.FromKey("test.charm");
            var fear = UniqueId.FromKey("test.fear");
            var changes = 0;
            entity.Teams.Changed += team => changes++;

            entity.Teams.PushTeam(charm, _player);
            entity.Teams.PushTeam(fear, _wolves);
            Assert.That(entity.Teams.Team, Is.SameAs(_wolves));

            entity.Teams.RemoveTeam(fear);
            Assert.That(entity.Teams.Team, Is.SameAs(_player));

            entity.Teams.RemoveTeam(charm);
            Assert.That(entity.Teams.Team, Is.SameAs(_undead));
            Assert.That(changes, Is.EqualTo(4));
        }

        [Test]
        public void An_override_changes_the_relation_for_a_team_or_an_entity_and_goes_with_its_source() {
            var relations = Relations(Rules());
            var hero = On(_player);
            var skeleton = On(_undead);
            var other = On(_undead);
            var source = UniqueId.FromKey("test.charm");

            skeleton.Teams.AddOverride(source, new RelationOverride(Relation.Friendly, _player));
            Assert.That(relations.GetRelation(skeleton, hero), Is.EqualTo(Relation.Friendly), "the charmed one");
            Assert.That(relations.GetRelation(hero, skeleton), Is.EqualTo(Relation.Friendly), "seen from the other side");
            Assert.That(relations.GetRelation(skeleton, other), Is.EqualTo(Relation.Friendly), "its own team is untouched");

            skeleton.Teams.RemoveOverrides(source);
            Assert.That(relations.GetRelation(skeleton, hero), Is.EqualTo(Relation.Hostile));
        }

        // ---- CanHit ----

        [Test]
        public void A_hostile_target_can_always_be_hit() {
            var relations = Relations(Rules(), FriendlyFireSetting.Off);

            var permission = relations.CanHit(On(_player), On(_undead), Action());

            Assert.That(permission.Allowed, Is.True);
            Assert.That(permission.DamageScale, Is.EqualTo(1f));
        }

        [Test]
        public void A_friend_cannot_be_hit_while_friendly_fire_is_off() {
            var relations = Relations(Rules(), FriendlyFireSetting.Off);

            var permission = relations.CanHit(On(_player), On(_player), Action());

            Assert.That(permission.Allowed, Is.False);
            Assert.That(permission.Reason, Is.EqualTo(HitRefusal.FriendlyFireOff));
        }

        [Test]
        public void Reduced_friendly_fire_lets_a_share_of_the_damage_through_and_full_lets_all() {
            var reduced = Relations(Rules(), FriendlyFireSetting.Reduced(0.25f)).CanHit(On(_player), On(_player), Action());
            var full = Relations(Rules(), FriendlyFireSetting.Full).CanHit(On(_player), On(_player), Action());

            Assert.That(reduced.Allowed, Is.True);
            Assert.That(reduced.DamageScale, Is.EqualTo(0.25f));
            Assert.That(full.DamageScale, Is.EqualTo(1f));
        }

        [Test]
        public void An_action_that_hits_allies_hurts_friends_at_full_damage_even_with_friendly_fire_off() {
            var relations = Relations(Rules(), FriendlyFireSetting.Off);

            var permission = relations.CanHit(On(_player), On(_player), Action(hitsAllies: true));

            Assert.That(permission.Allowed, Is.True);
            Assert.That(permission.DamageScale, Is.EqualTo(1f));
        }

        [Test]
        public void A_pair_row_beats_the_action_and_the_setting() {
            var truce = Relations(Rules(new TeamRelationRow(_player, _wolves, Relation.Friendly, PairPermission.Forbid)), FriendlyFireSetting.Full);
            var duel = Relations(Rules(new TeamRelationRow(_player, _wolves, Relation.Friendly, PairPermission.Allow)), FriendlyFireSetting.Off);

            var refused = truce.CanHit(On(_player), On(_wolves), Action(hitsAllies: true));
            var allowed = duel.CanHit(On(_player), On(_wolves), Action());

            Assert.That(refused.Allowed, Is.False);
            Assert.That(refused.Reason, Is.EqualTo(HitRefusal.PairForbids));
            Assert.That(allowed.Allowed, Is.True);
        }

        [Test]
        public void A_neutral_target_can_be_hit_unless_the_rules_protect_neutrals() {
            var open = Rules(new TeamRelationRow(_player, _wolves, Relation.Neutral));
            var protectedRules = Rules(new TeamRelationRow(_player, _wolves, Relation.Neutral));
            protectedRules.SetDefaults(Relation.Hostile, Relation.Friendly, Relation.Neutral, false);

            Assert.That(Relations(open).CanHit(On(_player), On(_wolves), Action()).Allowed, Is.True);
            var refused = Relations(protectedRules).CanHit(On(_player), On(_wolves), Action());
            Assert.That(refused.Allowed, Is.False);
            Assert.That(refused.Reason, Is.EqualTo(HitRefusal.NeutralProtected));
        }

        [Test]
        public void Hitting_yourself_needs_the_actions_self_damage_flag() {
            var relations = Relations(Rules());
            var hero = On(_player);

            Assert.That(relations.CanHit(hero, hero, Action()).Reason, Is.EqualTo(HitRefusal.SelfDamageNotAllowed));
            Assert.That(relations.CanHit(hero, hero, Action(selfDamage: true)).Allowed, Is.True);
        }

        [Test]
        public void An_entity_with_no_team_is_neutral_to_everyone_so_it_can_be_hit() {
            var relations = Relations(Rules(), FriendlyFireSetting.Off);

            Assert.That(relations.CanHit(On(_player), On(null), Action()).Allowed, Is.True);
            Assert.That(relations.CanHit(On(null), On(null), Action()).Allowed, Is.True);
        }

        [Test]
        public void A_difficulty_setting_replaces_the_games_friendly_fire_setting() {
            var relations = Relations(Rules(), FriendlyFireSetting.Full);
            relations.DifficultyOverride = FriendlyFireSetting.Off;

            Assert.That(relations.CanHit(On(_player), On(_player), Action()).Allowed, Is.False);

            relations.DifficultyOverride = null;
            Assert.That(relations.CanHit(On(_player), On(_player), Action()).Allowed, Is.True);
        }

        // ---- the damage scale ----

        [Test]
        public void A_scaled_hit_carries_that_share_of_each_damage() {
            var hit = new HitInfo(new[] { new StatisticDamage(_health, 40f), new StatisticDamage(_health, 10f) });

            var scaled = hit.WithDamageScale(0.5f);

            Assert.That(scaled.Damages[0].Amount, Is.EqualTo(20f));
            Assert.That(scaled.Damages[1].Amount, Is.EqualTo(5f));
            Assert.That(hit.Damages[0].Amount, Is.EqualTo(40f), "the original is unchanged");
        }

        // ---- the team status effect ----

        private StatusEffectDefinition Effect(string name, params StatusEffectPart[] parts) {
            var definition = Made(ScriptableObject.CreateInstance<StatusEffectDefinition>());
            definition.name = name;
            Set(definition, "_uniqueId", UniqueId.FromKey("test.effect." + name));
            definition.SetSettings(new StatusEffectSettings().WithDuration(5f));
            foreach (var part in parts) definition.AddPart(part);
            return definition;
        }

        [Test]
        public void A_charm_puts_the_target_on_the_appliers_team_until_the_effect_ends() {
            var hero = On(_player);
            var skeleton = On(_undead);
            var charm = Effect("Charm", new TeamPart(TeamChange.JoinApplierTeam));

            skeleton.StatusEffects.Apply(charm, hero.Id);
            Assert.That(skeleton.Teams.Team, Is.SameAs(_player));

            _game.Advance(5.5f);
            Assert.That(skeleton.Teams.Team, Is.SameAs(_undead));
        }

        [Test]
        public void A_fear_makes_the_target_see_a_team_as_hostile_without_changing_sides() {
            var relations = Relations(Rules());
            var hero = On(_player);
            var friend = On(_player);
            var fear = Effect("Fear", new TeamPart(TeamChange.OverrideRelation, _player, Relation.Hostile));

            hero.StatusEffects.Apply(fear, friend.Id);

            Assert.That(hero.Teams.Team, Is.SameAs(_player));
            Assert.That(relations.GetRelation(hero, friend), Is.EqualTo(Relation.Hostile));
        }
    }
}
