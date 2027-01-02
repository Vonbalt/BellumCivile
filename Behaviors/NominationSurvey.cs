using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    // Positions come from the ballot's own ranking, not from the order in which
    // this particular lord is willing to consider candidates.
    internal sealed class NominationSurvey
    {
        private readonly List<Clan> _ballot;
        private readonly Clan _reserved;
        private readonly Dictionary<Clan, SurveySupport> _nominations = new Dictionary<Clan, SurveySupport>();

        internal NominationSurvey(IEnumerable<Clan> ballot, Clan reserved, IEnumerable<Clan> voters,
            Func<Clan, Clan> nominee, Func<Clan, string> pledgeKey)
        {
            _ballot = ballot.Take(3).ToList();
            _reserved = reserved;
            foreach (Clan house in voters)
            {
                var choice = nominee(house);
                if (choice == null) continue;
                if (!_nominations.TryGetValue(choice, out var group))
                    _nominations.Add(choice, group = new SurveySupport());
                group.Add(house, pledgeKey(house));
            }
        }

        internal int Count(Clan candidate) => candidate != null && _nominations.TryGetValue(candidate, out var group) ? group.Count : 0;

        private bool Contested(Clan candidate) => Count(candidate) > 0 && _ballot.Count == 3
            && Count(candidate) == Count(_ballot.Last()) && _nominations.Keys.Any(c => !_ballot.Contains(c) && Count(c) == Count(candidate));

        internal bool Hint(Clan candidate, out TextObject hint)
        {
            hint = null;
            if (candidate?.Leader == null) return false;
            int rank = _ballot.IndexOf(candidate);
            string position = candidate == _reserved ? "{=BC_Preview_Filed}Named in the motion. A place on the ballot is assured."
                : rank < 0 ? "{=BC_Preview_Outside}Currently outside the shortlist."
                : rank == 0 ? "{=BC_Preview_First}Projected shortlist: first"
                : rank == 1 ? "{=BC_Preview_Second}Projected shortlist: second" : "{=BC_Preview_Third}Projected shortlist: third";
            _nominations.TryGetValue(candidate, out var supporters);
            hint = new TextObject("{=!}" + candidate.Leader.Name + "\n" + new TextObject(position)
                + (candidate != _reserved && Contested(candidate) ? "\n" + new TextObject("{=BC_Preview_Tie}Tied in nominations for the last place.") : "")
                + supporters?.Rows()
                + "\n\n" + new TextObject(supporters?.ShortOfInfluence == true
                    ? "{=BC_Preview_NominationOnly}A house may put a name forward even if it cannot spare the influence to vote for it today."
                    : "{=BC_Preview_Shortlist}Up to three names go before the court. Nominations do not decide the final vote."));
            return true;
        }

        internal TextObject Reply(Clan candidate, Clan speaker, Clan preferred, bool appointment)
        {
            bool self = candidate == Clan.PlayerClan;
            string line;
            if (candidate != speaker && _nominations.TryGetValue(candidate, out var backing) && backing.Fragile)
            {
                if (appointment)
                    line = self
                        ? "{=BC_Preview_ThinOfficeSelf}I have heard your name put forward more than once. But some of your friends have little sway left at court. Why should I speak for you when the council meets?"
                        : "{=BC_Preview_ThinOffice}Some of those who speak so highly of {NAME} have little sway left in council. Tell me, what would the realm gain by this appointment?";
                else
                    line = self
                        ? "{=BC_Preview_ThinLandSelf}I have heard your name at more than one table. But some who speak for you have scarcely a favour left to call in. Tell me, why should the land be yours?"
                        : "{=BC_Preview_ThinLand}Several houses would see {NAME} hold these lands. Some have scarcely a favour left to call in. Tell me, why should I lend my voice to theirs?";
            }
            else if (candidate == preferred)
                line = self ? "{=BC_Preview_AlreadySelf}I was already inclined to speak for you. But you ask for my word, and that I do not give lightly."
                    : "{=BC_Preview_Already}We are of one mind about {NAME}. Why should I bind myself before the court has heard the other names?";
            else if (candidate == speaker)
                line = "{=BC_Preview_OfficeSelf}You would have me put my own name forward? Tell me, what makes you think I am the one for the office?";
            else if (candidate == _reserved)
                line = self ? "{=BC_Preview_NamedSelf}Your name is already before the council. What would you do with the office, were it yours?"
                    : "{=BC_Preview_Named}The council must hear the case for {NAME}. It need not grant the office. What do you see in your candidate?";
            else if (Contested(candidate))
                line = self ? "{=BC_Preview_CloseSelf}Your name is on as many lips as your rival's. Mine might well tip the scales. What would you have me say?"
                    : "{=BC_Preview_Close}Another voice might just see {NAME} before the court. Why should it be mine?";
            else if (!_ballot.Contains(candidate))
                line = self ? "{=BC_Preview_FewSelf}I have heard little mention of your house in this matter. Still, you have my ear. Why should I speak for you?"
                    : "{=BC_Preview_Few}Few at court have spoken for {NAME}. What have the rest of us overlooked?";
            else if (speaker.Leader.GetTraitLevel(DefaultTraits.Calculating) > 0)
                line = self ? "{=BC_Preview_BargainSelf}You have friends enough to get a hearing. What would my house gain by standing with them?"
                    : "{=BC_Preview_Bargain}I know who stands behind {NAME}. What I do not know is why my house should join them.";
            else if (appointment)
                line = self ? "{=BC_Preview_OfficeYou}Your name carries weight at court. Tell me how you would serve the realm in this office."
                    : "{=BC_Preview_OfficeOther}There is no want of friends for {NAME} at court. I would sooner hear what fits your candidate for the office.";
            else
                line = self ? "{=BC_Preview_LandYou}A good many lords would see you hold these lands. Tell me why I should add my voice to theirs."
                    : "{=BC_Preview_LandOther}I have heard others speak for {NAME}. What makes you so certain these lands would be in good hands?";
            return new TextObject(line).SetTextVariable("NAME", candidate.Leader.Name);
        }
    }
}
