using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    // A conversation reads the houses' positions, never a simulated KingdomElection.
    internal static class CourtDeliberationPreview
    {
        internal static bool CanDiscuss(Hero speaker, Kingdom realm) =>
            VotePledgeService.IsEligible(Clan.PlayerClan, realm) && speaker?.Clan != Clan.PlayerClan
            && speaker?.IsAlive == true && !speaker.IsPrisoner && VotePledgeService.IsEligible(speaker.Clan, realm);

        private static string HouseName(Clan house, HashSet<Clan> shortPledges)
        {
            var name = house == Clan.PlayerClan ? new TextObject("{=BC_Preview_Own}Your house") : house.Name;
            return shortPledges?.Contains(house) == true
                ? new TextObject("{=BC_Preview_PromiseShort}{HOUSE} (pledged)").SetTextVariable("HOUSE", name).ToString()
                : name.ToString();
        }

        internal static string Row(string label, IEnumerable<Clan> houses, string style = null, HashSet<Clan> shortPledges = null)
        {
            var list = houses.ToList();
            if (list.Count == 0) return "";
            string heading = new TextObject(label).ToString();
            if (style != null) heading = $"<span style=\"{style}\">{heading}</span>";
            return "\n" + new TextObject("{=BC_Preview_Group}{LABEL} ({COUNT}): {HOUSES}")
                .SetTextVariable("LABEL", heading).SetTextVariable("COUNT", list.Count)
                .SetTextVariable("HOUSES", string.Join(", ", list.Select(h => HouseName(h, shortPledges))));
        }

        internal static string Count(int count) => new TextObject(count == 1
            ? "{=BC_Preview_Single}1 nomination" : "{=BC_Preview_Count}{COUNT} nominations")
            .SetTextVariable("COUNT", count).ToString();

        internal static TextObject WithCount(TextObject line, int count) =>
            new TextObject("{=BC_Preview_WithCount}{LINE} ({COUNT})")
                .SetTextVariable("LINE", line).SetTextVariable("COUNT", Count(count));
    }

    // Snapshot each house once per conversation. A paid vote and a free nomination are distinct.
    internal sealed class SurveySupport
    {
        private readonly List<Clan> _pledged = new List<Clan>();
        private readonly List<Clan> _inclined = new List<Clan>();
        private readonly List<Clan> _short = new List<Clan>();
        private readonly HashSet<Clan> _shortPledges = new HashSet<Clan>();

        internal int Ready => _pledged.Count + _inclined.Count;
        internal int Count => Ready + _short.Count;
        internal bool ShortOfInfluence => _short.Count > 0;
        internal bool Fragile => Count >= 2 && _short.Count >= Ready;

        internal void Add(Clan house, string pledgeKey)
        {
            // A promise may draw on the role reserve, but not the influence reserved for other promises.
            if (pledgeKey != null)
            {
                if (VotePledgeService.CanPromise(house, house.Kingdom, pledgeKey, out _))
                    _pledged.Add(house);
                else
                {
                    _short.Add(house);
                    _shortPledges.Add(house);
                }
            }
            else if (NpcInfluenceBudgetService.CanAfford(house, VotePledgeService.MinimumCost(house),
                NpcInfluenceExpenseKind.CouncilCommitment)) _inclined.Add(house);
            else _short.Add(house);
        }

        internal string Rows() =>
            CourtDeliberationPreview.Row("{=BC_Preview_Pledged}Pledged", _pledged, DeliberationHintStyles.Pledged)
            + CourtDeliberationPreview.Row("{=BC_Preview_Inclined}Inclined", _inclined, DeliberationHintStyles.Inclined)
            + CourtDeliberationPreview.Row("{=BC_Preview_Short}Lacking influence", _short, DeliberationHintStyles.Short, _shortPledges);
    }

    internal sealed class MotionSurvey
    {
        private readonly TextObject _hint;
        private readonly TextObject _reply;

        internal MotionSurvey(Kingdom realm, string forLabel, string againstLabel,
            Func<Clan, int> leaning, Func<Clan, int> pledge, Func<Clan, string> pledgeKey,
            string forReply, string againstReply, string weakForReply, string weakAgainstReply)
        {
            var yes = new SurveySupport();
            var no = new SurveySupport();
            var unsure = new List<Clan>();
            foreach (Clan house in realm.Clans)
            {
                // Do not invent a position for the player. A captive may vote without being available for talks.
                if (house == Clan.PlayerClan || !VotePledgeService.IsEligible(house, realm)) continue;
                int promised = pledge(house);
                int side = promised != 0 ? promised : leaning(house);
                if (side == 0) unsure.Add(house);
                else (side > 0 ? yes : no).Add(house, promised != 0 ? pledgeKey(house) : null);
            }

            string sideText(string label, SurveySupport houses) =>
                new TextObject(houses.ShortOfInfluence
                    ? "{=BC_Preview_Affordable}{SIDE}: {READY} of {TOTAL} could vote today"
                    : "{=BC_Preview_Side}{SIDE}: {TOTAL}")
                    .SetTextVariable("SIDE", new TextObject(label)).SetTextVariable("TOTAL", houses.Count)
                    .SetTextVariable("READY", houses.Ready).ToString() + houses.Rows();

            _hint = new TextObject("{=!}" + sideText(forLabel, yes) + "\n\n" + sideText(againstLabel, no)
                + CourtDeliberationPreview.Row("{=BC_Preview_Unsettled}Undecided", unsure) + "\n\n"
                + new TextObject("{=BC_Preview_OtherHouses}Other houses only. How much influence they will spend remains to be seen."));
            _reply = new TextObject(yes.Count + no.Count == 0
                ? "{=BC_Preview_Quiet}Few will speak plainly of it yet. I would not take their silence for consent."
                : yes.Ready + no.Ready == 0
                ? "{=BC_Preview_Spent}Talk comes cheaply over supper. Of those who have spoken, I doubt a single house has any influence to spare."
                : yes.Count > no.Count && (yes.Fragile || yes.Ready <= no.Ready) ? weakForReply
                : no.Count > yes.Count && (no.Fragile || no.Ready <= yes.Ready) ? weakAgainstReply
                : Math.Abs(yes.Count - no.Count) <= 1 && yes.Count > 0 && no.Count > 0
                ? "{=BC_Preview_Divided}I have heard good men argue both sides. A single house with friends enough might yet turn the court."
                : Math.Abs(yes.Count - no.Count) <= unsure.Count
                ? "{=BC_Preview_Uncertain}Some have spoken, but enough hold their tongues that I would hesitate to call it either way."
                : yes.Count > no.Count ? forReply : againstReply);
        }

        internal static int Stance(float score) => score > 10f ? 1 : score < -10f ? -1 : 0;

        internal static void Register(CampaignGameStarter starter, string choices, Func<MotionSurvey> current)
        {
            string key = choices + "_sound_court";
            starter.AddPlayerLine(key, choices, key,
                "{=BC_Preview_Ask}How does the rest of the court stand on this matter?",
                () => current() != null, null, 90,
                (out TextObject hint) => { hint = current()?._hint; return hint != null; });
            starter.AddDialogLine(key + "_answer", key, choices, "{=BC_Preview_Answer}{BC_COURT_REPORT}",
                () =>
                {
                    MBTextManager.SetTextVariable("BC_COURT_REPORT", current()?._reply ??
                        new TextObject("{=BC_Preview_Expired}That matter is no longer before the court."));
                    return true;
                }, null);
        }
    }
}
