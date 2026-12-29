using System;
using BellumCivile.Behaviors;
using BellumCivile.WarPeace;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using TaleWorlds.SaveSystem;

namespace BellumCivile.Behaviors
{
    internal enum SanctuaryOrder { Hold = 0, Recover = 1, Protect = 2, Sack = 3, Profane = 4 }
    internal enum SanctuaryDeed { Overruled = -2, Disobeyed = -1, Pending = 0, Obeyed = 1 }

    internal sealed partial class PoliticalContextBehavior
    {
        internal static TextObject SanctuaryName(string id)
        {
            var info = _api?.SiteInfo(id);
            return info?.Length > 0 && !string.IsNullOrWhiteSpace(info[0]) ? new TextObject("{=!}" + info[0]) : null;
        }

        internal static Settlement CampaignSite(string id, string faith, Kingdom realm, Kingdom enemy)
        {
            if (!HasSites || string.IsNullOrEmpty(id) || string.IsNullOrEmpty(faith)
                || Array.IndexOf(_api.Worshippers(id), faith) < 0) return null;
            var site = Settlement.Find(id);
            return site?.IsFortification == true && (site.MapFaction == realm || site.MapFaction == enemy) ? site : null;
        }

        internal static bool WorshipsAt(Hero hero, string id) =>
            HasSites && Array.IndexOf(_api.Worshippers(id), Faith(hero)) >= 0;

        internal static bool CanDirectTaking(string id, Hero ruler, Hero marshal) =>
            HasSites && _api.HasTaking && Faith(ruler).Length > 0 && Faith(marshal).Length > 0
            && !WorshipsAt(ruler, id) && !WorshipsAt(marshal, id);

        internal static SanctuaryOrder OrdersFor(Settlement site, Kingdom realm, WarTargetMotiveType? motive)
        {
            if (site.MapFaction == realm) return SanctuaryOrder.Hold;
            if (motive == WarTargetMotiveType.HolySiteRecovery) return SanctuaryOrder.Recover;
            var ruler = realm.Leader;
            if (!CanDirectTaking(site.StringId, ruler, Hero.MainHero)) return SanctuaryOrder.Hold;
            var info = _api.SiteInfo(site.StringId);
            if (info == null || info.Length < 6 || info[5] == "fallen") return SanctuaryOrder.Hold;
            foreach (var faith in _api.Worshippers(site.StringId))
                if (Compare(faith, ruler) == FaithAffinity.Communion || Compare(faith, Hero.MainHero) == FaithAffinity.Communion)
                    return SanctuaryOrder.Protect;
            return ChooseTreatment(For(ruler), ruler.GetTraitLevel(DefaultTraits.Mercy),
                ruler.GetTraitLevel(DefaultTraits.Generosity), Devotion(ruler) == "devout", MBRandom.RandomFloat);
        }

        internal static SanctuaryOrder ChooseTreatment(PoliticalTraits traits, int mercy, int generosity, bool devout, float roll)
        {
            if (mercy > 0 || traits.Severity < 0 || traits.Retribution < 0) return SanctuaryOrder.Protect;
            bool harsh = mercy < 0 || traits.Severity > 0;
            bool zealous = traits.Observance == 3;
            if ((zealous && roll < (harsh ? .85f : .4f)) || (harsh && devout && roll < .35f))
                return SanctuaryOrder.Profane;
            if (traits.Plunder > 0 || generosity < 0) return SanctuaryOrder.Sack;
            return SanctuaryOrder.Hold;
        }
    }
}

namespace BellumCivile
{
    public sealed partial class MarshalCampaignQuest
    {
        [SaveableField(32)] private string _siteFaithId;
        [SaveableField(33)] private int _sanctuaryOrder;
        [SaveableField(34)] private double _awaitTakingUntil;

        private SanctuaryOrder Order => (SanctuaryOrder)_sanctuaryOrder;
        private bool NeedsDeed => Order == SanctuaryOrder.Protect || Order == SanctuaryOrder.Sack || Order == SanctuaryOrder.Profane;
        private SanctuaryDeed Deed => (SanctuaryDeed)_credit;
        internal bool Disobeyed => Goal == MarshalGoal.Sanctuary && Deed == SanctuaryDeed.Disobeyed;

        private TextObject SanctuaryText(bool journal)
        {
            var id = _targets[0];
            TextObject text;
            switch (Order)
            {
                case SanctuaryOrder.Recover:
                    text = journal
                        ? new TextObject("{=BC_ShrineGoal_Recover}Recover the sanctuary at {TOWN} and hold the stronghold until peace.")
                        : new TextObject("{=BC_ShrineLetter_Recover}For too long have pilgrims come to {SITE} under foreign banners. March on {TOWN} and see that our standard flies above its walls when peace is made.");
                    break;
                case SanctuaryOrder.Protect:
                    text = journal
                        ? new TextObject("{=BC_ShrineGoal_Protect}Spare the sanctuary at {TOWN} and hold the stronghold until peace.")
                        : new TextObject("{=BC_ShrineLetter_Protect}Our quarrel is with the lords of {ENEMY}, not the pilgrims who come to {SITE}. Take {TOWN} and hold it, but leave the sanctuary and its treasures untouched.");
                    break;
                case SanctuaryOrder.Sack:
                    text = journal
                        ? new TextObject("{=BC_ShrineGoal_Sack}Sack or profane the sanctuary at {TOWN} and hold the stronghold until peace.")
                        : new TextObject("{=BC_ShrineLetter_Sack}They say great riches lie within {SITE}. Let those who fill its coffers pay for this war. Take and hold {TOWN}, and strip the sanctuary of its treasures.");
                    break;
                case SanctuaryOrder.Profane:
                    text = journal
                        ? new TextObject("{=BC_ShrineGoal_Profane}Profane the sanctuary at {TOWN} and hold the stronghold until peace.")
                        : new TextObject("{=BC_ShrineLetter_Profane}At {SITE} our enemies preach contempt for all we hold sacred. Take {TOWN}, cast down their altar and hold the stronghold in my name.");
                    break;
                default:
                    text = journal
                        ? new TextObject("{=BC_ShrineGoal_Hold}Hold {TOWN} until peace is made.")
                        : new TextObject("{=BC_ShrineLetter_Hold}The road to {SITE} lies through {TOWN}. See that the stronghold is in our hands when the time comes to treat for peace.");
                    break;
            }
            var town = Settlement.Find(id)?.Name ?? TextObject.GetEmpty();
            return text.SetTextVariable("TOWN", town).SetTextVariable("SITE", journal ? town : PoliticalContextBehavior.SanctuaryName(id) ?? town)
                .SetTextVariable("ENEMY", Enemy.InformalName ?? Enemy.Name);
        }

        // Faiths resolves NPC choices during the siege transfer and the player's later on the map.
        // An ordinary siege aftermath is never evidence of the sanctuary's fate.
        internal void SanctuaryTransferred(Settlement site, Hero captor)
        {
            if (Goal != MarshalGoal.Sanctuary || !NeedsDeed || Deed != SanctuaryDeed.Pending || site.StringId != _targets[0]
                || site.MapFaction != Realm) return;
            if (PoliticalContextBehavior.WorshipsAt(captor, site.StringId))
                ResolveTaking("respect", false);
            else
                _awaitTakingUntil = CampaignTime.Now.ToDays + 1;
        }

        internal void SanctuaryTaken(string settlement, string by, string choice)
        {
            if (Goal != MarshalGoal.Sanctuary || !NeedsDeed || Deed != SanctuaryDeed.Pending || _targets[0] != settlement) return;
            ResolveTaking(choice, by == Marshal.StringId);
        }

        internal static SanctuaryDeed DeedCredit(SanctuaryOrder order, string choice, bool personal)
        {
            if (choice != "respect" && choice != "sack" && choice != "profane") return SanctuaryDeed.Pending;
            if (order == SanctuaryOrder.Protect && choice == "respect"
                || order == SanctuaryOrder.Sack && choice != "respect"
                || order == SanctuaryOrder.Profane && choice == "profane") return SanctuaryDeed.Obeyed;
            return personal ? SanctuaryDeed.Disobeyed : SanctuaryDeed.Overruled;
        }

        private void ResolveTaking(string choice, bool personal)
        {
            _credit = (int)DeedCredit(Order, choice, personal);
            if (Deed == SanctuaryDeed.Pending) return;
            if (Deed == SanctuaryDeed.Obeyed)
                AddLog(new TextObject("{=BC_Shrine_Obeyed}The Crown's orders concerning the sanctuary have been carried out. We must still hold {TOWN} when peace is made.")
                    .SetTextVariable("TOWN", Settlement.Find(_targets[0])?.Name ?? TextObject.GetEmpty()), true);
            else if (Disobeyed)
                AddLog(new TextObject("{=BC_Shrine_Disobeyed}You defied the Crown's orders at the sanctuary. Your campaign has failed."), true);
            Refresh();
        }

        private Settlement CurrentSite => PoliticalContextBehavior.CampaignSite(_targets[0], _siteFaithId, Realm, Enemy);

        // No opportunity to carry out the revised order before the treaty snapshot.
        internal bool SanctuaryWithdrawn
        {
            get
            {
                if (Goal != MarshalGoal.Sanctuary || Disobeyed) return false;
                var site = CurrentSite;
                return site == null || Deed == SanctuaryDeed.Overruled || (NeedsDeed && Deed == SanctuaryDeed.Pending
                    && (site.MapFaction == Realm || !PoliticalContextBehavior.CanDirectTaking(site.StringId, Realm.Leader, Marshal)));
            }
        }

        private bool ReviewSanctuary(MarshalCampaignBehavior campaigns, WarScoreRecord war)
        {
            if (Disobeyed || (!PoliticalContextBehavior.HasFaith && !PoliticalContextBehavior.FaithUnavailable)) return false;
            var site = CurrentSite;
            if (site == null)
            {
                var delegated = campaigns.HasPersonalCommitment ? MarshalCampaignPlan.Delegable(Enemy, war) : null;
                if (delegated == null) RedirectToBattle();
                else
                {
                    _goal = (int)delegated.Goal;
                    _targets = delegated.Targets;
                    _required = delegated.Required;
                    _credit = 0;
                }
                _sanctuaryOrder = 0;
                _siteFaithId = null;
            }
            else
            {
                if (!NeedsDeed || Deed == SanctuaryDeed.Obeyed) return false;
                if (Deed == SanctuaryDeed.Pending && (site.MapFaction == Realm ? CampaignTime.Now.ToDays < _awaitTakingUntil
                    : PoliticalContextBehavior.CanDirectTaking(site.StringId, Realm.Leader, Marshal))) return false;
                _sanctuaryOrder = (int)SanctuaryOrder.Hold;
                _credit = 0;
            }
            Issued = CampaignTime.Now.ToDays;
            var message = new TextObject("{=BC_Shrine_Change}Word comes from the Crown: \"Set aside my former orders concerning the sanctuary. {ORDERS}\"")
                .SetTextVariable("ORDERS", Instructions());
            LogObjective(message);
            ShowLetter(Title, message, new TextObject("{=BC_MarshalQuest_Accept}It shall be done."));
            return true;
        }
    }
}
