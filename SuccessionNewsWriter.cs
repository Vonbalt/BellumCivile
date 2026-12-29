using System;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Localization;
using Death = TaleWorlds.CampaignSystem.Actions.KillCharacterAction.KillCharacterActionDetail;

namespace BellumCivile
{
    internal static class SuccessionNewsWriter
    {
        internal static void Compose(SuccessionDispatch news)
        {
            Hero ruler = news.Sovereign;
            string former = news.FormerName ?? news.Previous?.Name?.ToString();
            Death cause = (Death)news.DeathDetail;
            bool death = cause != Death.Lost && news.Previous?.IsDead == true && news.Change != CrownChange.Deposition
                && news.Change != CrownChange.Surrender && news.Change != CrownChange.Retirement;
            string headline = death && !string.IsNullOrWhiteSpace(former)
                ? "{=BC_News_DeathTitle}The Death of {FORMER}"
                : news.Change == CrownChange.Conquest ? "{=BC_News_ConquestTitle}A Crown Won by the Sword"
                : ruler.Age < SuccessionLawHelper.GetAgeOfMajority() ? "{=BC_News_ChildTitle}A Child upon the Throne"
                : news.Change == CrownChange.Retirement ? "{=BC_News_RetireTitle}A Crown Laid Down"
                : "{=BC_News_Title}News from {REALM}";
            news.Title = new TextObject(headline).SetTextVariable("FORMER", former ?? "")
                .SetTextVariable("REALM", news.Realm.Name).ToString();
            string arrival = Alternate(news)
                ? "{=BC_News_Rider}A rider stops to water a weary horse and brings word from {REALM}."
                : "{=BC_News_Courier}A messenger bound for the frontier shares the latest tidings from {REALM}.";
            string lead = Opening(news.Change, death, cause, news.Illness, !string.IsNullOrWhiteSpace(former),
                news.Killer != null && news.Killer != news.Previous, !string.IsNullOrEmpty(news.Place));
            string opening = new TextObject(lead).SetTextVariable("FORMER", former ?? "")
                .SetTextVariable("PLACE", news.Place ?? "").SetTextVariable("KILLER", news.Killer?.Name?.ToString() ?? "").ToString();
            news.Body = new TextObject(arrival).SetTextVariable("REALM", news.Realm.Name).ToString()
                + " " + opening + "\n\n" + Accession(news, death) + " " + Aftermath(news);
        }

        // Vary the account without consuming the campaign's random sequence.
        private static bool Alternate(SuccessionDispatch news) =>
            ((news.Sovereign.StringId?.GetHashCode() ?? 0) & 1) == 1;

        internal static string Opening(CrownChange change, bool died, Death cause, bool illness, bool named,
            bool killer, bool place)
        {
            if (!named) return "{=BC_News_Change}The heralds have proclaimed a change of sovereign.";
            if (change == CrownChange.Conquest)
                return "{=BC_News_Fallen}The rebels have carried the day. The banners of {FORMER} have been taken down from the walls.";
            if (change == CrownChange.Surrender)
                return "{=BC_News_Yielded}Rather than see the great houses go to war, {FORMER} has yielded the crown to a rival.";
            if (change == CrownChange.Deposition)
                return "{=BC_News_Deposed}The great houses have had their way. {FORMER} has been forced to give up the throne.";
            if (change == CrownChange.Retirement)
                return "{=BC_News_Retired}Before the assembled court, {FORMER} laid aside the crown and released the lords from their oaths.";
            if (cause == Death.Lost)
                return "{=BC_News_Missing}The disappearance of {FORMER} remains a mystery. The court has at last given up hope of a return.";
            if (!died) return "{=BC_News_Ballot}The electors have gathered once more, and the rule of {FORMER} has come to an end.";
            switch (cause)
            {
                case Death.DiedInBattle:
                    if (killer) return place
                        ? "{=BC_News_SlainNear}{FORMER} fell in battle near {PLACE}. Those who survived say it was {KILLER} who struck the fatal blow."
                        : "{=BC_News_Slain}{FORMER} fell in battle at the hand of {KILLER}.";
                    return place
                        ? "{=BC_News_FellNear}{FORMER} fell in the fighting near {PLACE}. No two men agree on who struck the fatal blow."
                        : "{=BC_News_Fell}{FORMER} fell in battle. In the press of men and horses, none could say whose hand dealt the blow.";
                case Death.WoundedInBattle:
                    return "{=BC_News_Wounds}For a time there was hope of recovery, but {FORMER} has succumbed to wounds suffered in battle.";
                case Death.ExecutionAfterMapEvent:
                case Death.Executed:
                    return killer ? "{=BC_News_Executed}{FORMER} has been put to death by {KILLER}. Word of the execution has spread from hall to hall."
                        : "{=BC_News_Block}{FORMER} has been put to death. The messenger can tell you little more of the execution.";
                case Death.Murdered:
                    return "{=BC_News_Murder}{FORMER} has been murdered. At every inn a different name is whispered, but the messenger will swear to none of them.";
                case Death.DiedInLabor:
                    return "{=BC_News_Labor}The bells that were to greet a royal birth have tolled instead for {FORMER}, who died in childbirth.";
                case Death.DiedOfOldAge:
                    return illness ? "{=BC_News_Illness}The physicians could do no more for {FORMER}. Word has come at last of the sovereign's passing."
                        : "{=BC_News_Passing}{FORMER} has passed away. The royal household is in mourning.";
                default:
                    return "{=BC_News_Unknown}The death of {FORMER} is certain, though accounts of the last hours differ.";
            }
        }

        private static bool ChildOfPredecessor(SuccessionDispatch news) => news.Previous != null
            && (news.Sovereign.Father == news.Previous || news.Sovereign.Mother == news.Previous);

        private static string Accession(SuccessionDispatch news, bool death)
        {
            string text;
            if (news.Change == CrownChange.Emergency)
                text = "{=BC_News_Emergency}With the succession in doubt, the nobles have chosen {RULER} to bear the crown.";
            else if (news.Elected)
                text = "{=BC_News_Elected}The electors have given their voices to {RULER}, who now rules in their name.";
            else if (news.Change == CrownChange.Conquest)
                text = "{=BC_News_Victory}The victorious houses have acclaimed {RULER} as their sovereign.";
            else if (news.Change == CrownChange.Surrender)
                text = "{=BC_News_Rival}The heralds now proclaim {RULER} throughout the realm.";
            else if (death && ChildOfPredecessor(news))
                text = news.Sovereign.IsFemale
                    ? "{=BC_News_Daughter}The crown has passed by right of succession to the late sovereign's daughter, {RULER}."
                    : "{=BC_News_Son}The crown has passed by right of succession to the late sovereign's son, {RULER}.";
            else text = "{=BC_News_Heir}By right of succession the crown has passed to {RULER}.";
            return new TextObject(text).SetTextVariable("RULER", news.Sovereign.Name).ToString();
        }

        internal static string Aftermath(SuccessionDispatch news)
        {
            var reading = SuccessionReception.Read(news.Realm);
            string voice = Proclamation(news);
            string response = Response(reading.Reception, Alternate(news));
            string report = (string.IsNullOrEmpty(voice) ? "" : voice + "\n\n") + new TextObject(response).ToString();
            if (reading.Family == RoyalDissent.Shock)
                report += " " + new TextObject("{=BC_News_Shock}Even at the royal table there are whispers that the crown has gone to the wrong heir.");
            else if (reading.Family == RoyalDissent.Disloyal)
                report += " " + new TextObject("{=BC_News_Kin}Some say the keenest rival to the new sovereign sits at the family table.");
            else if (reading.Family == RoyalDissent.Wavering)
                report += " " + new TextObject("{=BC_News_Doubts}Among the heirs, at least, the toasts have been rather less hearty.");
            if (news.Feud?.HasBloodFeudWithPlayer == true)
                report += "\n\n" + new TextObject("{=BC_News_Feud}The execution has begun a blood feud between the houses of {HOUSE} and {OTHER}.")
                    .SetTextVariable("HOUSE", Clan.PlayerClan.Name).SetTextVariable("OTHER", news.Feud.Name);
            return report;
        }

        private static string Proclamation(SuccessionDispatch news)
        {
            Hero ruler = news.Sovereign;
            if (ruler.Age < SuccessionLawHelper.GetAgeOfMajority())
            {
                var regent = RegencyBehavior.Instance?.GetRegent(news.Realm.RulingClan);
                return regent?.IsAlive == true && regent != ruler
                    ? new TextObject("{=BC_News_Regent}Until the young sovereign comes of age, {REGENT} will govern as regent.")
                        .SetTextVariable("REGENT", regent.Name).ToString()
                    : new TextObject("{=BC_News_Minor}The new sovereign is still a child. All eyes are on the royal household.").ToString();
            }
            if (ruler == Hero.MainHero)
                return new TextObject("{=BC_News_Player}Already the first petitions of your reign are on their way to you.").ToString();

            var traits = PoliticalContextBehavior.For(ruler);
            int Level(TraitObject trait) => PoliticalContextBehavior.Known(ruler, trait.StringId) ? ruler.GetTraitLevel(trait) : 0;
            bool Known(string id) => PoliticalContextBehavior.Known(ruler, id);
            int mercy = Level(DefaultTraits.Mercy);
            var cause = (Death)news.DeathDetail;
            bool deliberate = cause == Death.Executed || cause == Death.ExecutionAfterMapEvent;
            if ((deliberate || cause == Death.DiedInBattle) && news.Killer?.IsAlive == true
                && news.Killer != ruler && ChildOfPredecessor(news) && traits.Retribution >= 0)
            {
                if (traits.Retribution > 0 && Known("vengeful") || deliberate && mercy < 0)
                    return new TextObject(news.Previous.IsFemale
                        ? "{=BC_News_VowMother}The first oath sworn before the assembled lords was to avenge a mother's death."
                        : "{=BC_News_VowFather}The first oath sworn before the assembled lords was to avenge a father's death.").ToString();
                if (ruler.GetRelation(news.Killer) <= -30)
                    return new TextObject("{=BC_News_Bitter}Those closest to the throne say the name of {KILLER} is spoken there with great bitterness.")
                        .SetTextVariable("KILLER", news.Killer.Name).ToString();
            }
            bool devout = !traits.Excommunicated && (PoliticalContextBehavior.Devotion(ruler) == "devout"
                || traits.Observance == 3 && Known("zealous") || traits.Observance == 1 && Known("pilgrim"));
            return new TextObject(Voice(mercy, Level(DefaultTraits.Honor), Level(DefaultTraits.Generosity),
                Level(DefaultTraits.Valor), Level(DefaultTraits.Calculating), traits.Suspicion > 0 && Known("paranoid"),
                traits.Ambition > 0 && Known("ambitious"), devout, news.Change == CrownChange.Conquest, Alternate(news))).ToString();
        }

        internal static string Voice(int mercy, int honor, int generosity, int valor, int calculating,
            bool suspicious, bool ambitious, bool devout, bool conquest, bool alternate)
        {
            if (conquest && mercy > 0) return "{=BC_News_Pardon}Those who fought under the old banners have been invited to make their peace with the Crown.";
            if (conquest && mercy < 0) return "{=BC_News_Reckoning}The new sovereign has called for the names of every lord who took the field against the claimant host.";
            if (suspicious) return "{=BC_News_Guard}Only the oldest household retainers are now trusted to stand watch outside the royal chambers.";
            if (devout) return "{=BC_News_Piety}Before hearing a single petition, the new sovereign asked the faithful to pray for wisdom and a just reign.";
            if (ambitious) return "{=BC_News_Ambition}There is already talk at court of the lands that once owed allegiance to the crown and might yet do so again.";
            if (mercy < 0) return "{=BC_News_Severity}The first proclamation warns that any lord who breaks faith with the Crown can expect no mercy.";
            if (mercy > 0) return "{=BC_News_Mercy}The new sovereign has promised a hearing even to those who fell from favor in the last reign.";
            if (honor > 0) return "{=BC_News_Honor}Before asking the lords for their oaths, the new sovereign swore to uphold their ancient rights.";
            if (generosity > 0) return "{=BC_News_Gifts}The heralds were charged to proclaim that no faithful service to the Crown would go unrewarded.";
            if (valor > 0) return "{=BC_News_Valor}The new sovereign has vowed to ride at the head of the host whenever the banners are called.";
            if (calculating > 0) return "{=BC_News_Prudent}Many petitions have been heard, but few promises made. Even the oldest courtiers are left guessing.";
            return alternate ? "{=BC_News_Oaths}The great houses have been summoned to renew their oaths."
                : "{=BC_News_Seal}The first writs bearing the new sovereign's seal have gone out to the towns and castles.";
        }

        internal static string Response(CrownReception reception, bool alternate)
        {
            switch (reception)
            {
                case CrownReception.War:
                    return "{=BC_News_War}The change of sovereign has not stilled the fighting. Rebel banners still fly in the realm.";
                case CrownReception.Hostile:
                    return alternate ? "{=BC_News_Hostile}Few at court speak freely. In the halls of the great houses there is already talk of taking up arms."
                        : "{=BC_News_HostileB}The great houses are looking to their walls and counting the men they can muster. The messenger fears what may follow.";
                case CrownReception.Divided:
                    return alternate ? "{=BC_News_Divided}The court is divided. Where some houses have made haste to swear fealty, others seem in no hurry to send word at all."
                        : "{=BC_News_DividedB}There were cheers in the hall, but the messenger saw several of the great lords depart together before the feast was over.";
                case CrownReception.Cautious:
                    return alternate ? "{=BC_News_Cautious}The nobles have received the news with some reserve. Many will wait to see who finds favor at court before declaring themselves."
                        : "{=BC_News_CautiousB}The old oaths are being renewed, though a few of the lords have thought it prudent to send their stewards in their stead.";
                case CrownReception.Welcomed:
                    return alternate ? "{=BC_News_Warm}From all accounts the succession has been warmly received. The roads are busy with lords riding to pay their respects."
                        : "{=BC_News_WarmB}The messenger speaks of a crowded hall and a long line of nobles come to swear their oaths. Few seem inclined to dispute the succession.";
                default:
                    return "{=BC_News_UnknownCourt}As for how the news was received at court, the messenger left too soon to say.";
            }
        }
    }
}
