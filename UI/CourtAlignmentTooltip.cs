using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using C = BellumCivile.BellumCivileConstants;

namespace BellumCivile.UI
{
    internal static class CourtAlignmentTooltip
    {
        internal static Color NameColor(Clan clan, FactionObject faction)
        {
            if (faction?.IsAwayAtWar(clan) != true || clan.Kingdom == faction.ParentKingdom)
                return Color.ConvertStringToColor("#DDC3A1FF");
            return FeudingVassals.IsShell(clan.Kingdom) ? Color.ConvertStringToColor("#FF8C00FF") : Colors.Red;
        }

        internal static BasicTooltipViewModel Create(Clan clan, FactionObject faction)
        {
            // Gauntlet can request the properties more than once during one hover.
            var rows = Build(clan, faction, faction?.IsAwayAtWar(clan) == true ? null
                : Campaign.Current?.GetCampaignBehavior<IdeologyBehavior>()?.PreviewAlignment(clan, faction));
            return new BasicTooltipViewModel(() => rows);
        }

        internal static List<TooltipProperty> Build(Clan clan, FactionObject faction, CourtAlignment alignment)
        {
            var rows = new List<TooltipProperty>();
            var heading = new TextObject("{=BC_Alignment_Title}Court Alignment");
            Title(rows, clan?.Leader?.Name ?? clan?.Name ?? heading);
            if (faction?.IsAwayAtWar(clan) == true)
            {
                Title(rows, new TextObject("{=BC_Alignment_Absent}Absent from Court"));
                if (FeudingVassals.IsShell(clan.Kingdom))
                    Message(rows, new TextObject("{=BC_Alignment_PrivateWar}This house is away from court fighting a private war{DISPUTE}. It can lend neither troops nor influence to the faction until the dispute is settled.")
                        .SetTextVariable("DISPUTE", FeudingVassals.Dispute(clan)));
                else if (clan.Kingdom != faction.ParentKingdom)
                    Message(rows, new TextObject("{=BC_Alignment_CivilWar}This house has taken up arms against its ruler. While in rebellion, it is absent from court and lends neither troops nor influence to the faction."));
                return rows;
            }
            if (alignment == null || !alignment.Scores.TryGetValue(alignment.Allegiance, out float total))
            {
                Message(rows, new TextObject("{=BC_Alignment_Unknown}The loyalties of this house are uncertain."));
                return rows;
            }

            var names = alignment.Scores.Keys.ToDictionary(t => t, t => FactionObject.GetIdeologyDisplayName(t, faction.ParentKingdom));
            rows.Add(new TooltipProperty(heading.ToString(), names[alignment.Allegiance].ToString(), 0));
            AddReasons(rows, clan, alignment);
            Separator(rows);
            rows.Add(new TooltipProperty(new TextObject("{=BC_Alignment_Total}Total Affinity").ToString(), Number(total), 0));
            Title(rows, new TextObject("{=BC_Alignment_Next}Next Court Term"));
            if (alignment.Appeal != null)
            {
                var appeal = new TextObject(alignment.Appeal.Paid
                    ? "{=BC_CourtAppeal_GiftBonus}Your gift on behalf of the {FACTION}"
                    : "{=BC_CourtAppeal_CharmBonus}Your appeal for the {FACTION}")
                    .SetTextVariable("FACTION", alignment.Appeal.Favoured.GetProseName());
                rows.Add(new TooltipProperty(appeal.ToString(), "+" + C.CourtAppealBonus, 0));
            }
            var ranking = alignment.Scores.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key).ToList();
            foreach (var pair in ranking)
            {
                var name = alignment.Established.Contains(pair.Key) ? names[pair.Key]
                    : new TextObject("{=BC_Alignment_Unformed}{FACTION} (not founded)").SetTextVariable("FACTION", names[pair.Key]);
                rows.Add(new TooltipProperty(name.ToString(), Number(pair.Value), 0));
            }
            Separator(rows);
            var rival = ranking[0].Value > total ? ranking[0].Key : alignment.Allegiance;
            Message(rows, Outlook(clan, faction, alignment, rival, names));
            return rows;
        }

        private static void AddReasons(List<TooltipProperty> rows, Clan clan, CourtAlignment a)
        {
            var leader = clan.Leader;
            void Add(float points, string label, TextObject house = null)
            {
                if (points == 0) return;
                var text = new TextObject(label);
                if (house != null) text.SetTextVariable("HOUSE", house);
                rows.Add(new TooltipProperty(text.ToString(), (points > 0 ? "+" : "") + Number(points), 0));
            }
            int hidden = 0;
            void Trait(string id, int points, int level, string positive, string negative)
            {
                if (points == 0) return;
                if (PoliticalContextBehavior.Known(leader, id)) Add(points, level > 0 ? positive : negative);
                else hidden += points;
            }

            var traits = a.Traits;
            Trait(DefaultTraits.Honor?.StringId, traits.Honor, a.Nature.Honor, "{=BC_Alignment_Honor}Sense of honor", "{=BC_Alignment_Dishonor}Disregard for honor");
            Trait(DefaultTraits.Generosity?.StringId, traits.Generosity, a.Nature.Generosity, "{=BC_Alignment_Generosity}Generosity", "{=BC_Alignment_Greed}Stinginess");
            Trait(DefaultTraits.Mercy?.StringId, traits.Mercy, a.Nature.Mercy, "{=BC_Alignment_Mercy}Merciful nature", "{=BC_Alignment_Cruelty}Cruel nature");
            Trait(DefaultTraits.Valor?.StringId, traits.Valor, a.Nature.Valor, "{=BC_Alignment_Valor}Valor in battle", "{=BC_Alignment_Timid}Fear of battle");
            Trait(DefaultTraits.Calculating?.StringId, traits.Calculating, a.Nature.Calculating, "{=BC_Alignment_Caution}Calculating nature", "{=BC_Alignment_Impulse}Impulsive nature");
            Add(traits.Devotion, traits.Devotion > 0 ? "{=BC_Alignment_Devotion}Religious devotion" : "{=BC_Alignment_Doubt}Doubts about the faith");
            Trait(traits.Observance == 3 ? "zealous" : "pilgrim", traits.Observance, traits.Observance,
                "{=BC_Alignment_Observance}Pious habits", "{=BC_Alignment_Lax}Neglect of religious duties");
            var p = a.Personality;
            Trait(p.WarLean > 0 ? "bellicose" : "pacifist", p.WarAlignment(a.Allegiance), p.WarLean,
                "{=BC_PersonalityGlory}Hunger for battle", "{=BC_PersonalityPeace}Distaste for war");
            Trait(p.Custom > 0 ? "civilized" : "wild", p.CustomAlignment(a.Allegiance), p.Custom,
                "{=BC_PersonalityOrder}Respect for rank", "{=BC_PersonalityFreedom}Love of freedom");
            Add(hidden, PoliticalContextBehavior.PrivateInclinations);
            Add(a.Culture, "{=BC_Alignment_Culture}Ties to the realm's culture");
            Add(a.Faith, a.Faith > 0 ? "{=BC_Alignment_Faith}Shared faith" : "{=BC_Alignment_Difference}Religious differences");
            if (a.Allegiance == FactionType.Glory)
                Add(a.Standing, "{=BC_Alignment_Renown}Renown of the house");
            else if (a.Title == null)
                Add(a.Standing, "{=BC_Alignment_NoRank}Modest standing");
            else if (a.Standing != 0)
            {
                var rank = FeudalTitleDisplayHelper.ResolveDisplayTitle(a.Title, leader.IsFemale, clan);
                var label = new TextObject("{=BC_Alignment_Rank}Rank of {RANK}").SetTextVariable("RANK", rank);
                rows.Add(new TooltipProperty(label.ToString(), "+" + Number(a.Standing), 0));
            }
            Add(a.Training, a.Allegiance == FactionType.Glory ? "{=BC_Alignment_Military}Military experience"
                : a.Allegiance == FactionType.Liberty ? "{=BC_Alignment_Diplomacy}Diplomacy and trade"
                : "{=BC_Alignment_Steward}Stewardship and leadership");

            var ties = a.Ties;
            Add(a.Social.Friendship, "{=BC_Alignment_Friend}Friendship with {HOUSE}", ties.Friend?.Name);
            float marriages = a.Social.Marriage;
            foreach (var ally in ties.Marriages)
            {
                float credit = Math.Min(marriages, C.IdeologyFactionMemberMarriageAllianceBonus);
                Add(credit, "{=BC_Alignment_Marriage}Marriage ties with {HOUSE}", ally.Name);
                marriages -= credit;
            }
            if (ties.LegalLiege == ties.ActualLiege)
                Add(a.Social.Hierarchy, "{=BC_Alignment_Liege}Allegiance to {HOUSE}", ties.LegalLiege?.Name);
            else
            {
                Add(ties.LegalShare, "{=BC_Alignment_Legal}Rightful liege: {HOUSE}", ties.LegalLiege?.Name);
                Add(ties.ActualShare, "{=BC_Alignment_Actual}Present liege: {HOUSE}", ties.ActualLiege?.Name);
            }
        }

        private static TextObject Outlook(Clan clan, FactionObject faction, CourtAlignment a, FactionType rival,
            Dictionary<FactionType, TextObject> names)
        {
            if (clan == Clan.PlayerClan)
                return new TextObject("{=BC_Alignment_Player}The allegiance of your house is yours to decide.");

            TextObject Prose(FactionType type) => CourtInstitutionDisplayHelper.FormatCourtFactionReference(names[type]);
            TextObject text;
            if (a.Preferred.HasValue && a.Established.Contains(a.Preferred.Value))
                text = new TextObject("{=BC_Alignment_Switch}{LORD} may leave the {CURRENT} to join the {RIVAL} next term.");
            else if (a.Isolated)
                text = new TextObject("{=BC_Alignment_Isolated}Unless another house rallies to the {CURRENT}, {LORD} may disband it next term.");
            else if (a.Preferred.HasValue)
                text = a.Alternative.HasValue
                    ? new TextObject("{=BC_Alignment_Fallback}{LORD} may seek allies to found the {RIVAL}. Failing that, the {OTHER} may win this house over.")
                        .SetTextVariable("OTHER", Prose(a.Alternative.Value))
                    : new TextObject("{=BC_Alignment_Found}{LORD} would need another house's backing to found the {RIVAL}.");
            else if (rival != a.Allegiance)
                text = faction.Leader == clan
                    ? new TextObject("{=BC_Alignment_Leader}Though drawn to the {RIVAL}, {LORD} is reluctant to forsake those who look to them for leadership.")
                    : new TextObject("{=BC_Alignment_Lean}{LORD} favors the {RIVAL}, yet seems reluctant to leave the {CURRENT}.");
            else
                text = new TextObject("{=BC_Alignment_Stay}{LORD} is likely to stand by the {CURRENT}.");
            return text.SetTextVariable("LORD", clan.Leader.Name).SetTextVariable("CURRENT", Prose(a.Allegiance))
                .SetTextVariable("RIVAL", Prose(a.Preferred ?? rival));
        }

        private static string Number(float value) => value.ToString("0.##");

        private static void Title(List<TooltipProperty> rows, TextObject title)
        {
            rows.Add(new TooltipProperty(title.ToString(), string.Empty, 0, false, TooltipProperty.TooltipPropertyFlags.Title));
            Separator(rows);
        }

        private static void Separator(List<TooltipProperty> rows) =>
            rows.Add(new TooltipProperty(string.Empty, string.Empty, 0, false, TooltipProperty.TooltipPropertyFlags.DefaultSeperator));

        private static void Message(List<TooltipProperty> rows, TextObject message) =>
            rows.Add(new TooltipProperty(string.Empty, message.ToString(), 0, false, TooltipProperty.TooltipPropertyFlags.MultiLine));
    }
}
