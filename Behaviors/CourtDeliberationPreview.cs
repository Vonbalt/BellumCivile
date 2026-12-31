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

        internal static string Names(IEnumerable<Clan> houses) =>
            string.Join(", ", houses.Select(h => h == Clan.PlayerClan
                ? new TextObject("{=BC_Preview_Own}Your house").ToString() : h.Name.ToString()));

        internal static string Row(string label, IEnumerable<Clan> houses)
        {
            var list = houses.ToList();
            return list.Count == 0 ? "" : "\n" + new TextObject("{=BC_Preview_Group}{LABEL} ({COUNT}): {HOUSES}")
                .SetTextVariable("LABEL", new TextObject(label)).SetTextVariable("COUNT", list.Count)
                .SetTextVariable("HOUSES", Names(list));
        }

        internal static string Count(int count) => new TextObject(count == 1
            ? "{=BC_Preview_Single}1 nomination" : "{=BC_Preview_Count}{COUNT} nominations")
            .SetTextVariable("COUNT", count).ToString();

        internal static TextObject WithCount(TextObject line, int count) =>
            new TextObject("{=BC_Preview_WithCount}{LINE} ({COUNT})")
                .SetTextVariable("LINE", line).SetTextVariable("COUNT", Count(count));
    }

    internal sealed class MotionSurvey
    {
        private readonly TextObject _hint;
        private readonly TextObject _reply;

        internal MotionSurvey(Kingdom realm, string forLabel, string againstLabel,
            Func<Clan, int> leaning, Func<Clan, int> pledge, string forReply, string againstReply)
        {
            var yes = new List<Clan>();
            var no = new List<Clan>();
            var unsure = new List<Clan>();
            var promised = new HashSet<Clan>();
            foreach (Clan house in realm.Clans)
            {
                // Do not invent a position for the player. A captive may vote without being available for talks.
                if (house == Clan.PlayerClan || !VotePledgeService.IsEligible(house, realm)) continue;
                int side = pledge(house);
                if (side != 0) promised.Add(house);
                else side = leaning(house);
                (side > 0 ? yes : side < 0 ? no : unsure).Add(house);
            }

            string sideText(string label, List<Clan> houses) =>
                new TextObject("{=BC_Preview_Side}{SIDE}: {TOTAL}").SetTextVariable("SIDE", new TextObject(label))
                    .SetTextVariable("TOTAL", houses.Count).ToString()
                + CourtDeliberationPreview.Row("{=BC_Preview_Pledged}Pledged", houses.Where(promised.Contains))
                + CourtDeliberationPreview.Row("{=BC_Preview_Inclined}Inclined", houses.Where(h => !promised.Contains(h)));

            _hint = new TextObject("{=!}" + sideText(forLabel, yes) + "\n\n" + sideText(againstLabel, no)
                + CourtDeliberationPreview.Row("{=BC_Preview_Unsettled}Undecided", unsure) + "\n\n"
                + new TextObject("{=BC_Preview_OtherHouses}Other houses only. How much influence they will spend remains to be seen."));
            _reply = new TextObject(yes.Count + no.Count == 0
                ? "{=BC_Preview_Quiet}Few will speak plainly of it yet. I would not take their silence for consent."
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
