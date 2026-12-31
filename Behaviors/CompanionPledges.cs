using System;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class CompanionLoyaltyBehavior
    {
        private const int RestraintDays = 30;
        private const int PromisedMorale = 50;

        internal static int Patience(CampIssue word)
        {
            switch (word)
            {
                case CampIssue.Hunger:
                case CampIssue.Pay: return 3;
                case CampIssue.Quarrel: return 7;
                case CampIssue.Spirits: return 14;
                case CampIssue.Raid:
                case CampIssue.Sack:
                case CampIssue.Devastation:
                case CampIssue.Execution:
                case CampIssue.Gamble:
                case CampIssue.Abandon: return RestraintDays;
                default: return 0;
            }
        }

        internal static bool Breaches(CampIssue word, CampIssue act) => Patience(word) == RestraintDays &&
            (word == act || word == CampIssue.Sack && act == CampIssue.Devastation);

        private static bool Kept(CompanionService s, CampIssue issue)
        {
            switch (issue)
            {
                case CampIssue.Pay: return MobileParty.MainParty.HasUnpaidWages <= 0;
                case CampIssue.Hunger: return !PartyBase.MainParty.IsStarving;
                case CampIssue.Spirits: return MobileParty.MainParty.Morale >= PromisedMorale;
                case CampIssue.Quarrel: return !Retainer(s.Rival) || s.Member.PartyBelongedTo == null ||
                    s.Member.PartyBelongedTo != s.Rival.PartyBelongedTo;
                default: return true;
            }
        }

        private static bool MayPromise(CompanionService s) => s.Word == CampIssue.None && s.PromisedAgain <= Now
            && Patience(s.Subject) > 0 && (Patience(s.Subject) == RestraintDays || !Kept(s, s.Subject));

        private void Pledge(CompanionService s)
        {
            if (!MayPromise(s)) return;
            if (s.Notice == ServiceNotice.Warning) s.Warned = Now;
            s.Final = s.Negotiating;
            s.Word = s.Subject;
            s.Deadline = Now + Patience(s.Word);
            s.PromisedAgain = Now + 30;
            Clear(s);
        }

        private void SettleWord(CompanionService s, bool kept)
        {
            bool last = s.Final;
            bool repeated = s.DishonoredUntil > Now;
            s.Word = CampIssue.None;
            s.Final = false;
            s.FollowUp = kept ? 1 : repeated ? -2 : -1;
            if (kept)
            {
                Remember(s.Member, 5, "kept", 1, 10);
                if (last) Stay(s, false);
            }
            else
            {
                Remember(s.Member, repeated ? -15 : -10, "broken", repeated ? 3 : 2, 40);
                s.DishonoredUntil = Now + (repeated ? 3 : 2) * CampaignTime.DaysInYear;
                if (last) Leave(s, Parting.BrokenWord);
            }
            News(s.Member, kept ? "{=BC_CL_Kept}You kept your word to {NAME}."
                : last ? "{=BC_CL_FinalBroken}You broke your last promise to {NAME}. The household is preparing to leave."
                : "{=BC_CL_Broken}{NAME} has seen what your word is worth.");
        }

        private static void News(Hero h, string line) => InformationManager.DisplayMessage(new InformationMessage(
            new TextObject(line).SetTextVariable("NAME", h.Name).ToString()));

        private static void Clear(CompanionService s)
        {
            s.Notice = ServiceNotice.None;
            s.Subject = CampIssue.None;
            PauseSpeaker(s);
        }

        private static void Stay(CompanionService s, bool trust = true)
        {
            if (trust) Remember(s.Member, 15, "trust", Days(30), 15);
            s.Reconsider = Now + 30;
            s.Roll = s.Warned = 0;
            Clear(s);
        }

        private static void Schedule(CompanionService s, ServiceNotice notice, CampIssue subject)
        {
            s.Notice = notice;
            s.Subject = subject;
            s.Due = Now + (InCamp(s.Member) ? 0 : RoyalMessenger.TravelDays(s.Member));
        }

        private static void Warn(CompanionService s)
        {
            s.Warned = Now;
            s.Roll = Opinion(s.Member) <= -40 ? Now + 7 : 0;
            Clear(s);
        }

        internal static int DepartureChance(int opinion, int fidelity, int vengeance, int resolve, bool betrayed,
            bool friend, bool rival, bool landed, int years, int spouse)
        {
            int chance = 40 + (-40 - opinion) - 20 * Math.Sign(fidelity) + 10 * Math.Sign(vengeance)
                + (resolve > 0 ? 10 : 0) + (betrayed ? 15 : 0) - (friend ? 10 : 0) + (rival ? 10 : 0)
                - (landed ? 15 : 0) - Math.Min(15, years * 5) - Math.Max(-10, Math.Min(10, spouse / 4));
            return Math.Max(10, Math.Min(90, chance));
        }

        internal static bool ReadyForRoll(CompanionService s, int opinion, double day)
        {
            if (opinion > -40 || s.Warned == 0 || s.Word != CampIssue.None || day < s.Reconsider)
            {
                s.Roll = 0;
                return false;
            }
            if (s.Roll == 0) s.Roll = day + 7;
            if (day < s.Roll) return false;
            s.Roll = day + 7;
            return true;
        }

        private void Review(CompanionService s, int opinion)
        {
            var h = s.Member;
            if (s.Notice == ServiceNotice.Bound)
            {
                if (Contract(h) == null)
                {
                    if (opinion <= -40) Leave(s, Parting.Peaceful);
                    else Stay(s, false);
                }
                return;
            }
            if (s.Notice == ServiceNotice.Audience)
            {
                if (Now >= s.Due) Leave(s, Parting.Peaceful);
                return;
            }
            if (s.Final || s.Reconsider > Now) return;
            if (opinion > -40)
            {
                s.Roll = 0;
                if (s.Notice == ServiceNotice.Resignation) Clear(s);
            }
            if (opinion > -25)
            {
                s.Warned = 0;
                if (s.Notice == ServiceNotice.Warning) Clear(s);
                return;
            }
            if (s.Negotiating || Pending(h) || ProtectedEstate(h)) return;
            var cause = Now - s.GrudgeDay <= 60 ? s.Grudge : CampIssue.None;
            if (s.Warned == 0)
            {
                if (s.Notice != ServiceNotice.Warning) Schedule(s, ServiceNotice.Warning, cause);
                return;
            }
            if (!ReadyForRoll(s, opinion, Now)) return;
            var traits = PoliticalContextBehavior.For(h);
            double service = Campaign.Current.GetCampaignBehavior<SpecificMarriageProposalBehavior>()?.ServiceDays(h) ?? 0;
            int loyalty = traits.Fidelity != 0 ? traits.Fidelity : Trait(h, DefaultTraits.Honor);
            int chance = DepartureChance(opinion, loyalty, traits.Retribution, traits.Resolve, s.DishonoredUntil > Now,
                Retainer(s.Friend), Retainer(s.Rival), LordshipBehavior.Instance?.GetGrant(h) != null,
                (int)(service / Math.Max(1, CampaignTime.DaysInYear)), Retainer(h.Spouse) ? Opinion(h.Spouse) : 0);
            if (MBRandom.RandomInt(100) < chance) Schedule(s, ServiceNotice.Resignation, cause);
        }

        internal static int SharedExperience(CompanionService a, CompanionService b, double day) =>
            a.LastAct != CampIssue.None && a.LastAct == b.LastAct && a.WitnessDay == b.WitnessDay
            && day - a.WitnessDay <= 30 ? (a.Approved == b.Approved ? 1 : -2) : 0;

        internal static int Outlook(PoliticalTraits x, PoliticalTraits y) =>
            Math.Sign(x.Plunder * y.Plunder) + Math.Sign(x.Fidelity * y.Fidelity)
            + Math.Sign(x.Severity * y.Severity) + Math.Sign(x.WarLean * y.WarLean)
            + Math.Sign(x.Diligence * y.Diligence) + Math.Sign(x.Enterprise * y.Enterprise);

        internal static int FriendshipThreshold(PoliticalTraits x, PoliticalTraits y, int experience)
        {
            // Reserve is not hostility. A shared experience helps a shy companion open up.
            if (x.Shy || y.Shy) return experience > 0 ? 2 : 3;
            return x.Sociable || y.Sociable ? 1 : 2;
        }

        private static int Affinity(Hero a, Hero b, PoliticalTraits x, PoliticalTraits y)
        {
            int Shared(TraitObject trait) => Math.Sign(Trait(a, trait)) * Math.Sign(Trait(b, trait));
            int score = 2 * Shared(DefaultTraits.Mercy) + Shared(DefaultTraits.Honor) + Shared(DefaultTraits.Valor)
                + Shared(DefaultTraits.Generosity) + Shared(DefaultTraits.Calculating) + Outlook(x, y);
            if (x.Observance > 0 || y.Observance > 0)
            {
                var faith = PoliticalContextBehavior.Relationship(a, b);
                if (faith == FaithAffinity.Same) score++;
                if (faith == FaithAffinity.Hostile) score--;
            }
            return score;
        }

        private void Incident()
        {
            _nextIncident = Now + MBRandom.RandomInt(14, 31);
            if (_company.Any(x => x.Notice != ServiceNotice.None)) return;
            var camp = _company.Where(x => InCamp(x.Member) && x.Word == CampIssue.None && x.SocialAgain <= Now).ToList();
            if (camp.Count < 2) return;
            int first = MBRandom.RandomInt(camp.Count);
            for (int i = 0; i < camp.Count; i++)
            {
                var a = camp[(first + i) % camp.Count];
                var x = PoliticalContextBehavior.For(a.Member);
                foreach (var b in camp)
                {
                    if (a == b || a.Member.Spouse == b.Member || HouseholdMembership.IsBloodRelative(a.Member, b.Member)) continue;
                    if (a.Friend == b.Member || a.Rival == b.Member || b.Friend == a.Member || b.Rival == a.Member) continue;
                    var y = PoliticalContextBehavior.For(b.Member);
                    int experience = SharedExperience(a, b, Now);
                    int affinity = Affinity(a.Member, b.Member, x, y) + experience;
                    if (affinity <= -2 && !Retainer(a.Rival) && !Retainer(b.Rival))
                    {
                        a.Rival = b.Member;
                        b.Rival = a.Member;
                        Remember(a.Member, -10, "rival", 3, 20, b.Member);
                        a.Grudge = CampIssue.Quarrel;
                        a.GrudgeDay = Now;
                        if (a.SpeakAgain <= Now && CommentFits(Now, _nextTalk))
                            Schedule(a, ServiceNotice.Objection, CampIssue.Quarrel);
                        return;
                    }
                    if (affinity >= FriendshipThreshold(x, y, experience) && !Retainer(a.Friend) && !Retainer(b.Friend))
                    {
                        a.Friend = b.Member;
                        b.Friend = a.Member;
                        Remember(a.Member, 10, "friend", 3, 20, b.Member);
                        if (a.SpeakAgain <= Now && CommentFits(Now, _nextTalk))
                            Schedule(a, ServiceNotice.Praise, CampIssue.Fellowship);
                        return;
                    }
                }
            }
        }

        private void Mediate(CompanionService s, int side)
        {
            var b = Find(s.Rival);
            if (b == null) { Clear(s); return; }
            if (side == 0)
            {
                Remember(s.Member, 10, "peace", 3, 20, b.Member);
                Remember(s.Member, PoliticalContextBehavior.For(s.Member).Sociable ? 5 : 3, "peace");
                Remember(b.Member, PoliticalContextBehavior.For(b.Member).Sociable ? 5 : 3, "peace");
                s.Rival = b.Rival = null;
                s.Grudge = CampIssue.None;
            }
            else
            {
                Remember(side > 0 ? s.Member : b.Member, 3, "sided");
                Remember(side > 0 ? b.Member : s.Member, -6, "against");
            }
            Clear(s);
        }

        internal void Tooltip(PropertyBasedTooltipVM vm, Hero hero)
        {
            if (!Retainer(hero) || hero.IsChild) return;
            int value = Opinion(hero);
            var s = Find(hero);
            string label = s?.Notice == ServiceNotice.Leaving ? "{=BC_CL_Departing}Leaving your service"
                : s?.Notice == ServiceNotice.Bound ? "{=BC_CL_UnderBond}Staying under protest"
                : value >= 50 ? "{=BC_CL_Devoted}Devoted" : value >= 20 ? "{=BC_CL_Loyal}Loyal"
                : value > -10 ? "{=BC_CL_Content}Content" : value > -25 ? "{=BC_CL_Discontent}Discontented"
                : value > -40 ? "{=BC_CL_Angry}Disgruntled" : "{=BC_CL_Unhappy}Considering leaving";
            vm.AddProperty(new TextObject("{=BC_CL_Loyalty}Loyalty").ToString(), new TextObject(label).ToString());
            if (s == null) return;
            if (Retainer(s.Friend)) vm.AddProperty(new TextObject("{=BC_CL_Friend}Close friend").ToString(), s.Friend.Name.ToString());
            if (Retainer(s.Rival)) vm.AddProperty(new TextObject("{=BC_CL_RivalName}Bitter rival").ToString(), s.Rival.Name.ToString());
            if (s.Word != CampIssue.None)
                vm.AddProperty(new TextObject("{=BC_CL_Oath}Your word until {DATE}").SetTextVariable("DATE", Date(s.Deadline)).ToString(),
                    s.Word == CampIssue.Spirits
                        ? new TextObject("{=BC_CL_OathMorale}Raise party morale to {MORALE}.").SetTextVariable("MORALE", PromisedMorale).ToString()
                        : Promise(s, s.Word).ToString());
            if (s.Notice == ServiceNotice.Audience)
                vm.AddProperty(new TextObject("{=BC_CL_Meet}Meet before").ToString(), Date(s.Due));
        }

        private static string Date(double day) => CampaignTime.Days((float)day).ToString();
    }
}
