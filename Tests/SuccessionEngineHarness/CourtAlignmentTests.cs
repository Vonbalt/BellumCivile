using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BellumCivile;
using BellumCivile.Behaviors;
using BellumCivile.UI;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;

internal static partial class PlayerCourtAffiliationTests
{
    private sealed class AlignmentManager : ICampaignBehaviorManager
    {
        internal readonly IdeologyBehavior Ideology = new IdeologyBehavior();
        private readonly FeudalTitleBehavior _titles = new FeudalTitleBehavior();
        public T GetBehavior<T>() => _manager is T manager ? manager : Ideology is T ideology ? ideology : _titles is T titles ? titles : default;
        public IEnumerable<T> GetBehaviors<T>() => Enumerable.Empty<T>();
        public void LoadBehaviorData() { }
        public void RegisterEvents() { }
        public void AddBehavior(CampaignBehaviorBase behavior) => throw new NotSupportedException();
        public void ClearBehaviors() => throw new NotSupportedException();
        public void InitializeCampaignBehaviors(IEnumerable<CampaignBehaviorBase> behaviors) => throw new NotSupportedException();
        public void RemoveBehavior<T>() where T : CampaignBehaviorBase => throw new NotSupportedException();
    }

    private static int _draws, _relation;
    private static bool PlayerMinor(Clan __instance, ref bool __result) { __result = __instance == _player; return false; }
    private static bool County(Clan __0, bool __1, ref IReadOnlyCollection<FeudalTitleRecord> __result)
    {
        __result = __1 ? new[] { new FeudalTitleRecord("county", "County", FeudalTitleType.County,
            __0.StringId, __0.StringId, "", "fort", "", 0, 0) } : Array.Empty<FeudalTitleRecord>();
        return false;
    }
    private static bool Rank(ref string __result) { __result = "Count"; return false; }
    private static bool TraitLevel(ref int __result) { __result = 1; return false; }
    private static bool Friendship(Hero __0, ref int __result)
    {
        __result = __0 == Leaders[_player] ? _relation : 0;
        return false;
    }
    private static bool Married(Clan __1, ref bool __result)
    {
        __result = __1 == _player && _relation >= 60;
        return false;
    }

    private static void CheckAlignment(Action<bool, string> check)
    {
        var hooks = new Harmony("bellum.tests.alignment");
        void Patch(MethodBase method, string name) =>
            hooks.Patch(method, prefix: new HarmonyMethod(typeof(PlayerCourtAffiliationTests), name));
        var previous = Campaign.Current;
        var current = AccessTools.PropertySetter(typeof(Campaign), "Current");
        var manager = new AlignmentManager();
        var campaign = Blank<Campaign>();
        campaign.AddCampaignBehaviorManager(manager);
        var party = Setup("test");
        var member = Clan("member", _home);
        party.AddMember(member);
        var rival = new FactionObject("Liberty", _home, Clan("rival", _home), FactionType.Liberty);
        var tradition = new FactionObject("Tradition", _home, Clan("faithful", _home), FactionType.Tradition);
        Factions.Add(tradition);
        var property = AccessTools.Field(typeof(BasicTooltipViewModel), "_tooltipProperties");
        List<TooltipProperty> Rows(Clan house, FactionObject faction)
        {
            var vm = CourtAlignmentTooltip.Create(house, faction);
            var read = (Func<List<TooltipProperty>>)property.GetValue(vm);
            var rows = read();
            check(ReferenceEquals(rows, read()), "Redrawing a tooltip reuses one hover's results");
            return rows;
        }
        string Forecast(Clan house) => Rows(house, party).Last().ValueLabel;
        try
        {
            foreach (var trait in new[] { "Honor", "Mercy", "Valor", "Calculating", "Generosity" })
                Patch(AccessTools.PropertyGetter(typeof(DefaultTraits), trait), nameof(Skip));
            foreach (var skill in typeof(DefaultSkills).GetProperties(BindingFlags.Static | BindingFlags.Public)
                .Where(p => p.PropertyType == typeof(SkillObject)))
                Patch(skill.GetGetMethod(), nameof(Skip));
            Patch(AccessTools.Method(typeof(Hero), "GetTraitLevel"), nameof(TraitLevel));
            Patch(AccessTools.Method(typeof(Hero), "GetSkillValue"), nameof(Skip));
            Patch(AccessTools.Method(typeof(FeudalTitleBehavior), "GetTitlesHeldByClan"), nameof(County));
            Patch(AccessTools.Method(typeof(FeudalTitleBehavior), "GetParentTitle"), nameof(Skip));
            Patch(AccessTools.Method(typeof(FeudalTitleDisplayHelper), "ResolveDisplayTitle"), nameof(Rank));
            Patch(AccessTools.Method(typeof(Hero), "GetRelation", new[] { typeof(Hero) }), nameof(Friendship));
            Patch(AccessTools.Method(typeof(MarriageAllianceHelper), "HasMarriageAlliance"), nameof(Married));
            Patch(AccessTools.PropertyGetter(typeof(Clan), "IsMinorFaction"), nameof(PlayerMinor));
            current.Invoke(null, new object[] { campaign });
            int before = _draws;
            _relation = 0;
            var faith = Rows(tradition.Leader, tradition);
            check(faith.Any(r => r.DefinitionLabel == "Shared faith" && r.ValueLabel == "+1")
                && faith.All(r => r.DefinitionLabel != "Stewardship and leadership"), "Tradition explains its own faith, not standard training");
            Patch(AccessTools.PropertyGetter(typeof(PoliticalContextBehavior), "HasFaith"), nameof(NotNoble));
            var rows = Rows(member, party);
            check(rows.Any(r => r.DefinitionLabel == "Court Alignment" && r.ValueLabel == "Nobility")
                && rows.Any(r => r.DefinitionLabel == "Generosity" && r.ValueLabel == "-4")
                && rows.Any(r => r.DefinitionLabel == "Rank of Count" && r.ValueLabel == "+4")
                && rows.Any(r => r.DefinitionLabel == "Total Affinity" && r.ValueLabel == "14")
                && rows.All(r => !r.DefinitionLabel.Contains("Tradition")), "Signed personality breakdown and no Tradition without a provider");
            check(rows.Last().ValueLabel.Contains("another house") && rows.Any(r => r.DefinitionLabel.Contains("Liberty (not founded)")),
                "A missing favorite requires support from another founder");
            Factions.Add(rival);
            check(Forecast(_player).Contains("yours to decide"), "Player allegiance is voluntary");
            // With a county and all traits at +1, Nobility scores 14 and Liberty 22 before ties.
            check(Forecast(_peer).Contains("join the Liberty faction"), "Eight points suffice to draw away a leader");
            _relation = 21;
            rows = Rows(_peer, party);
            check(rows.Last().ValueLabel.Contains("leadership"), "A 7.95 point lead does not draw away a leader");
            _relation = 60;
            rows = Rows(member, party);
            check(rows.Last().ValueLabel.Contains("join the Liberty faction")
                && rows.Any(r => r.DefinitionLabel == "Marriage ties with player" && r.ValueLabel == "+2")
                && rows.Any(r => r.DefinitionLabel == "Friendship with player" && r.ValueLabel == "+2"),
                "A minor-flagged player vassal attracts other members through marriage and friendship");
            _relation = 61;
            check(Forecast(member).Contains("reluctant to leave"), "A lead of 3.95 does not suffice");
            var preview = manager.Ideology.PreviewAlignment(member, party);
            using (var context = new CourtPoliticalPositionContext(_home, true))
            {
                var actual = (Dictionary<FactionType, float>)AccessTools.Method(typeof(IdeologyBehavior), "CalculateRawIdeologyScores")
                    .Invoke(manager.Ideology, new object[] { member, Factions, context, null });
                check(actual.SequenceEqual(preview.Scores), "UI and term scores match for every faction");
            }
            check(_draws == before && party.Members.Count == 3 && party.Leader == _peer && rival.Members.Count == 1,
                "Hovering does not draw random numbers or transfer houses");
            var appeal = new CourtAppealRecord { Realm = _home, House = member, Speaker = Leaders[member], Favoured = rival };
            var pending = new List<CourtAppealRecord> { appeal };
            AccessTools.Field(typeof(IdeologyBehavior), "_courtAppeals").SetValue(manager.Ideology, pending);
            rows = Rows(member, party);
            check(rows.Any(r => r.DefinitionLabel.Contains("Your appeal") && r.ValueLabel == "+8")
                && rows.Last().ValueLabel.Contains("join the Liberty faction")
                && rows.Any(r => r.DefinitionLabel == "Liberty" && r.ValueLabel == "30")
                && rows.Any(r => r.DefinitionLabel == "Total Affinity" && r.ValueLabel == preview.Scores[party.Type].ToString("0.##")),
                "Next term includes the appeal once without rewriting current affinity");
            appeal.Paid = true;
            check(Rows(member, party).Any(r => r.DefinitionLabel.Contains("Your gift")), "A gift has its own explanation");
            appeal.Speaker = Leaders[_peer];
            check(Forecast(member).Contains("reluctant to leave"), "A new head inherits no personal understanding");
            pending.Clear();
            party.RemoveMember(member);
            check(Forecast(member).Contains("uncertain"), "A stale portrait never predicts another house's allegiance");
            party.RemoveMember(_player);
            check(!party.BeginSingleHouseTerm() && !party.BeginSingleHouseTerm() && !party.HasSpentThreeTermsAlone,
                "Two terms alone do not exhaust the grace period");
            Factions.Remove(rival);
            Factions.Remove(tradition);
            check(!manager.Ideology.PreviewAlignment(_peer, party).Isolated && !party.BeginSingleHouseTerm(),
                "Preview does not advance the isolation clock");
            Factions.Add(new FactionObject("Glory", _home, Clan("other", _home), FactionType.Glory));
            check(Forecast(_peer).Contains("disband") && party.Members.Single() == _peer,
                "An isolated leader receives a conditional warning, not an actual disbandment");
        }
        finally
        {
            current.Invoke(null, new object[] { previous });
            hooks.UnpatchAll(hooks.Id);
        }
    }
}
