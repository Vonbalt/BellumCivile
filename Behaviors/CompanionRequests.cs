using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace BellumCivile.Behaviors
{
    public sealed partial class CompanionLoyaltyBehavior
    {
        private static bool NeedsSite(CampFavor f) => f == CampFavor.Home || f == CampFavor.Faith ||
            f == CampFavor.Repair || f == CampFavor.Relief;

        private static bool OpenRoad(Settlement site) => site != null && !site.IsUnderSiege && !site.IsUnderRaid &&
            site.MapFaction?.IsAtWarWith(MobileParty.MainParty.MapFaction) == false &&
            (!site.IsVillage || site.Village.VillageState == Village.VillageStates.Normal);

        private static bool FitsSite(Hero h, CampFavor f, Settlement place)
        {
            if (place == null || !(place.IsVillage || place.IsTown || place.IsCastle) || !OpenRoad(place)) return false;
            if (f == CampFavor.Home) return h.Culture != null && place.Culture == h.Culture && !place.IsCastle;
            if (f == CampFavor.Faith) return PoliticalContextBehavior.WorshipsAt(h, place.StringId);
            return place.IsVillage;
        }

        private static Settlement Destination(Hero hero, CampFavor type)
        {
            if (!NeedsSite(type) || type == CampFavor.Faith && !PoliticalContextBehavior.HasSites) return null;
            var origin = MobileParty.MainParty.Position.ToVec2();
            Settlement best = null;
            float score = float.MaxValue;
            foreach (var place in Settlement.All)
            {
                if (!(place.IsVillage || place.IsTown || place.IsCastle)) continue;
                float distance = place.GatePosition.ToVec2().DistanceSquared(origin);
                if (distance > 120 * 120 || distance < 1 || distance >= score || !FitsSite(hero, type, place)) continue;
                if (type == CampFavor.Repair || type == CampFavor.Relief)
                {
                    if (place.Village.Hearth > 400) continue;
                    distance += place.Village.Hearth * 4;
                }
                if (distance < score) { score = distance; best = place; }
            }
            return best;
        }

        private static bool CanInvite(CompanionService s, CampFavor type)
        {
            if (NeedsSite(type)) return Destination(s.Member, type) != null;
            if (type == CampFavor.Train)
                return MobileParty.MainParty.MemberRoster.GetTroopRoster().Where(x => !x.Character.IsHero &&
                    x.Character.Tier <= 2 && x.Character.UpgradeTargets?.Length > 0).Sum(x => x.Number) >= 3;
            if (type == CampFavor.Spar) return !Hero.MainHero.IsWounded && !s.Member.IsWounded &&
                Town.AllTowns.Any(t => OpenRoad(t.Settlement) && ArenaScene(t.Settlement) != null);
            return true;
        }

        private CampTalk Invitation(CompanionService s, string action = "request")
        {
            var hero = s.Member;
            CampFavor type;
            if (action == "request")
            {
                var traits = PoliticalContextBehavior.For(hero);
                var options = new List<CampFavor>();
                if (traits.Sociable || Trait(hero, DefaultTraits.Generosity) > 0) options.Add(CampFavor.Meal);
                if (traits.Scholar || Trait(hero, DefaultTraits.Calculating) > 0) options.Add(CampFavor.History);
                if (traits.Commander || hero.GetSkillValue(DefaultSkills.Tactics) >= 60)
                {
                    options.Add(CampFavor.Tactics);
                    options.Add(CampFavor.Train);
                }
                if (traits.Enterprise > 0 || hero.GetSkillValue(DefaultSkills.Trade) >= 60) options.Add(CampFavor.Wager);
                if (Trait(hero, DefaultTraits.Valor) > 0 || hero.GetSkillValue(DefaultSkills.OneHanded) >= 100 ||
                    hero.GetSkillValue(DefaultSkills.TwoHanded) >= 100 || hero.GetSkillValue(DefaultSkills.Polearm) >= 100)
                    options.Add(CampFavor.Spar);
                if (Trait(hero, DefaultTraits.Valor) > 0 || traits.Restless || hero.GetSkillValue(DefaultSkills.Scouting) >= 60)
                    options.Add(CampFavor.Bandits);
                if (traits.Diligence > 0 || hero.GetSkillValue(DefaultSkills.Engineering) >= 60) options.Add(CampFavor.Repair);
                if (Trait(hero, DefaultTraits.Mercy) > 0 || hero.GetSkillValue(DefaultSkills.Medicine) >= 60)
                    options.Add(CampFavor.Relief);
                if (traits.Observance > 0 && PoliticalContextBehavior.HasSites) options.Add(CampFavor.Faith);
                if (traits.Custom > 0 || hero.Culture != Hero.MainHero.Culture) options.Add(CampFavor.Home);
                if (options.Count > 1 && s.LastInvitation > 0) options.Remove((CampFavor)(s.LastInvitation - 1));
                while (options.Count > 0)
                {
                    int index = MBRandom.RandomInt(options.Count);
                    type = options[index];
                    options.RemoveAt(index);
                    var site = Destination(hero, type);
                    if (NeedsSite(type) ? site != null : CanInvite(s, type))
                        return new CampTalk { Member = hero, Text = FavorStory.For(type).Offer, Favor = type, Site = site };
                }
                type = s.LastInvitation == 1 + (int)CampFavor.Meal ? CampFavor.Tactics : CampFavor.Meal;
            }
            else if (!Enum.TryParse(action, true, out type) || !CanInvite(s, type)) return null;
            var place = Destination(hero, type);
            if (NeedsSite(type) && place == null) return null;
            return new CampTalk { Member = hero, Text = FavorStory.For(type).Offer, Favor = type, Site = place };
        }

        private void AcceptRequest(CompanionService s, CampFavor type)
        {
            if (_outing != null || !InCamp(s.Member)) return;
            _outing = new CompanionRequestQuest(s.Member, type, _campTalk.Site);
            _outing.StartQuest();
        }

        private bool Together(CompanionRequestQuest q) => q != null && q.IsOngoing && q.Captain == Hero.MainHero &&
            BellumCivileOptions.EnableCompanionConversations && q.QuestGiver != null && InCamp(q.QuestGiver) &&
            !Hero.MainHero.IsPrisoner && (!NeedsSite(q.Favor) || FitsSite(q.QuestGiver, q.Favor, q.Site));

        internal enum RequestStatus { Pending, Excused, Broken }

        internal static RequestStatus ResolveRequest(CampFavor type, bool valid, bool expired, bool prevented, bool hadArena)
        {
            if (!valid) return RequestStatus.Excused;
            if (!expired) return RequestStatus.Pending;
            return prevented || type == CampFavor.Spar && !hadArena ? RequestStatus.Excused : RequestStatus.Broken;
        }

        private void ReviewRequest()
        {
            var q = _outing;
            if (q == null) return;
            if (!q.IsOngoing) { _outing = null; return; }
            bool valid = Together(q);
            var status = ResolveRequest(q.Favor, valid, q.QuestDueTime.IsPast, valid &&
                (q.QuestGiver.IsWounded || Hero.MainHero.IsWounded || MobileParty.MainParty.SiegeEvent != null ||
                MobileParty.MainParty.MapEvent != null || MobileParty.MainParty.AttachedTo != null), q.VisitedArena);
            if (status == RequestStatus.Pending) return;
            _outing = null;
            if (status == RequestStatus.Broken)
            {
                Remember(q.QuestGiver, -5, "stoodup", 1, 10);
                q.CompleteQuestWithFail(new TextObject("{=BC_Fire_Expired}I let the days slip by without keeping my word to {NAME}.")
                    .SetTextVariable("NAME", q.QuestGiver.Name));
                return;
            }
            q.CompleteQuestWithCancel(new TextObject("{=BC_Fire_Lapse}What we had hoped to do together is no longer possible."));
        }

        private bool ReadyFor(CampFavor f) => _outing?.Favor == f && !_outing.QuestDueTime.IsPast && Together(_outing);

        private void Fulfil(string ending = null)
        {
            var q = _outing;
            if (q == null || !ReadyFor(q.Favor)) return;
            _outing = null;
            var s = Find(q.QuestGiver);
            if (s != null)
            {
                switch (q.Favor)
                {
                    case CampFavor.Train: s.Reminiscence = "drill"; break;
                    case CampFavor.Meal: s.Reminiscence = "supper"; break;
                    case CampFavor.Wager: s.Reminiscence = "wager"; break;
                    case CampFavor.Bandits: s.Reminiscence = "road"; break;
                }
                PauseSpeaker(s, 2);
            }
            Remember(q.QuestGiver, 5, "outing", 1, 10);
            q.Finish(ending);
        }

        private void Tally(CampFavor type, int amount)
        {
            if (amount <= 0 || !ReadyFor(type)) return;
            _outing.Advance(amount);
            if (_outing.Progress >= _outing.Goal) Fulfil();
        }

        private void RequestBattle(MapEvent battle)
        {
            if (_outing?.Favor != CampFavor.Bandits || battle?.IsFieldBattle != true || battle.Winner == null ||
                !battle.Winner.Parties.Any(p => p.Party == PartyBase.MainParty)) return;
            var losers = battle.Winner == battle.AttackerSide ? battle.DefenderSide : battle.AttackerSide;
            if (losers.LeaderParty?.MobileParty?.IsBandit == true) Fulfil();
        }

        private void RegisterRequestEvents()
        {
            CampaignEvents.PlayerUpgradedTroopsEvent.AddNonSerializedListener(this, (before, after, n) =>
            {
                if (_outing?.Favor == CampFavor.Train && before != null && !before.IsHero && before.Tier <= 2)
                    Tally(CampFavor.Train, n);
            });
            CampaignEvents.OnPlayerTradeProfitEvent.AddNonSerializedListener(this, gain => Tally(CampFavor.Wager, gain));
            CampaignEvents.OnMissionEndedEvent.AddNonSerializedListener(this, EndSpar);
        }

        private void RegisterOutings(CampaignGameStarter c)
        {
            foreach (string menu in new[] { "town", "castle", "village", "town_backstreet", "town_arena" })
                c.AddGameMenuOption(menu, "bc_fire_" + menu, "{=!}{BC_CAMP_OUTING}", args =>
                {
                    if (!AtOuting(menu)) return false;
                    var reason = MissingGoods();
                    if (_outing.Favor == CampFavor.Spar && reason == null) _outing.VisitedArena = true;
                    args.IsEnabled = reason == null;
                    if (reason != null) args.Tooltip = reason;
                    MBTextManager.SetTextVariable("BC_CAMP_OUTING", new TextObject(VisitLabel(_outing.Favor))
                        .SetTextVariable("NAME", _outing.QuestGiver.Name));
                    return true;
                }, args => Visit(menu), index: 3);
            RegisterDebate(c);
        }

        private bool AtOuting(string menu)
        {
            var place = Settlement.CurrentSettlement;
            if (_outing == null || !ReadyFor(_outing.Favor) || !OpenRoad(place)) return false;
            if (_outing.Favor == CampFavor.Meal) return menu == "town_backstreet";
            if (_outing.Favor == CampFavor.Spar) return menu == "town_arena" && ArenaScene(place) != null;
            return _outing.Site == place && menu != "town_backstreet" && menu != "town_arena";
        }

        private static string VisitLabel(CampFavor type)
        {
            switch (type)
            {
                case CampFavor.Spar: return "{=BC_Fire_Arena}Spar with {NAME}";
                case CampFavor.Meal: return "{=BC_Fire_Table}Share supper with {NAME} (100 denars)";
                case CampFavor.Relief: return "{=BC_Fire_Visit}Bring grain to the sick with {NAME} (5 grain)";
                case CampFavor.Repair: return "{=BC_Fire_Roof}Mend roofs with {NAME} (3 hardwood)";
                case CampFavor.Faith: return "{=BC_Fire_Pray}Accompany {NAME} to the holy place";
                default: return "{=BC_Fire_VisitHome}Visit the locals with {NAME}";
            }
        }

        private TextObject MissingGoods()
        {
            var stock = MobileParty.MainParty.ItemRoster;
            switch (_outing.Favor)
            {
                case CampFavor.Spar:
                    if (Hero.MainHero.IsWounded || _outing.QuestGiver.IsWounded)
                        return new TextObject("{=BC_Fire_Injury}Wait until you have both recovered from your wounds.");
                    break;
                case CampFavor.Meal:
                    if (Hero.MainHero.Gold < 100) return new TextObject("{=BC_Fire_Short}You need 100 denars to pay for supper.");
                    break;
                case CampFavor.Relief:
                    if (stock.GetItemNumber(DefaultItems.Grain) < 5) return new TextObject("{=BC_Fire_NoGrain}Bring five sacks of grain.");
                    break;
                case CampFavor.Repair:
                    if (stock.GetItemNumber(DefaultItems.HardWood) < 3) return new TextObject("{=BC_Fire_NoWood}Bring three loads of hardwood.");
                    break;
            }
            return null;
        }

        private void Visit(string menu)
        {
            if (!AtOuting(menu) || MissingGoods() != null) return;
            var q = _outing;
            if (q.Favor == CampFavor.Spar) { BeginSpar(q); return; }
            if (q.Favor == CampFavor.Meal)
                GiveGoldAction.ApplyForCharacterToSettlement(Hero.MainHero, Settlement.CurrentSettlement, 100);
            if (q.Favor == CampFavor.Relief || q.Favor == CampFavor.Repair)
            {
                bool grain = q.Favor == CampFavor.Relief;
                var goods = grain ? DefaultItems.Grain : DefaultItems.HardWood;
                MobileParty.MainParty.ItemRoster.AddToCounts(goods, grain ? -5 : -3);
                q.Site.ItemRoster.AddToCounts(goods, grain ? 5 : 3);
            }
            Fulfil();
            GameMenu.SwitchToMenu(menu);
        }
    }
}
