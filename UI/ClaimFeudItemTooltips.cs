using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.Behaviors;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using static BellumCivile.UI.FactionsWindowVM;

namespace BellumCivile.UI
{
    public partial class ClaimFeudItemVM
    {
        private const int SupportTooltipLimit = 5;

        [DataSourceProperty] public BasicTooltipViewModel FeudIntensityHint { get; private set; }
        [DataSourceProperty] public BasicTooltipViewModel BalanceOfPowerHint { get; private set; }
        [DataSourceProperty] public BasicTooltipViewModel ClaimantPowerHint { get; private set; }
        [DataSourceProperty] public BasicTooltipViewModel HolderPowerHint { get; private set; }

        private void RefreshFeudTooltips(Clan claimant, Clan holder, List<Clan> claimantSide, List<Clan> holderSide)
        {
            var behavior = Campaign.Current?.GetCampaignBehavior<ClaimFeudBehavior>();
            // Both side tooltips share the same forecast, evaluated only on hover.
            var expected = new Lazy<(Clan Clan, bool SupportsClaimant, CivilWarSolidarityReason Reason, float Chance)[]>(() =>
                behavior?.ProjectFeudSupport(FeudalTitleBehavior.Instance, _record, claimant, holder).ToArray()
                ?? Array.Empty<(Clan, bool, CivilWarSolidarityReason, float)>());

            FeudIntensityHint = new BasicTooltipViewModel(() => BuildIntensityTooltip(behavior, claimant, holder));
            BalanceOfPowerHint = CreateTextTooltip(new TextObject("{=BC_UI_BalanceOfPowerTooltipTitle}Balance of Power"),
                new TextObject("{=BC_FeudHover_Balance}The claimant's power compared with the title holder's. At 100%, the two sides are evenly matched. Power combines military strength and influence from the leading houses and their pledged supporters. Expected support is not counted."));
            ClaimantPowerHint = new BasicTooltipViewModel(() => BuildSidePowerTooltip(claimant, claimantSide, ClaimantStrength, true, expected));
            HolderPowerHint = new BasicTooltipViewModel(() => BuildSidePowerTooltip(holder, holderSide, HolderStrength, false, expected));
            OnPropertyChanged(nameof(FeudIntensityHint));
            OnPropertyChanged(nameof(BalanceOfPowerHint));
            OnPropertyChanged(nameof(ClaimantPowerHint));
            OnPropertyChanged(nameof(HolderPowerHint));
        }

        private List<TooltipProperty> BuildIntensityTooltip(ClaimFeudBehavior behavior, Clan claimant, Clan holder)
        {
            var rows = CreateTooltipWithTitle(new TextObject("{=BC_FeudHover_IntensityTitle}Feud Intensity"));
            if (HasPendingWarStatus)
            {
                AddTooltipMessage(rows, new TextObject("{=!}" + PendingWarStatusText));
            }
            else if (_record.State == ClaimFeudState.Paused)
            {
                AddTooltipMessage(rows, new TextObject("{=BC_ClaimFeud_PetitionHint_Paused}This dispute is paused while {REASON}.")
                    .SetTextVariable("REASON", string.IsNullOrWhiteSpace(_record.PauseReason)
                        ? new TextObject("{=BC_ClaimFeud_PauseReason_Generic}other conflicts require the parties' attention")
                        : new TextObject("{=!}" + _record.PauseReason)));
            }
            else if (_record.State == ClaimFeudState.WarActive)
                AddTooltipMessage(rows, new TextObject("{=BC_FeudHover_IntensityWar}The dispute has already become a private war."));
            else if (_record.State == ClaimFeudState.Agitating && _record.Pressure < 100f
                && behavior != null && claimant != null && holder != null)
            {
                float rate = behavior.AssessDailyPressure(_record, claimant, holder, out int disposition);
                AddTooltipMessage(rows, new TextObject("{=BC_FeudHover_IntensityRate}Rising by {RATE} points per day.")
                    .SetTextVariable("RATE", rate.ToString("0.##")));
                if (disposition != 0 && PoliticalContextBehavior.Known(claimant.Leader, disposition > 0 ? "vengeful" : "forgiving"))
                    AddTooltipMessage(rows, disposition > 0
                        ? new TextObject("{=BC_FeudHover_Vengeful}The claimant seeks vengeance for past wrongs.")
                        : new TextObject("{=BC_FeudHover_Forgiving}The claimant is inclined to forgive past wrongs."));
            }

            AddTooltipMessage(rows, new TextObject("{=BC_FeudHover_IntensityRule}Strong claims, a claimant's desire for land, and ill will between the houses hasten a feud. A capable chancellor can slow it."));
            AddTooltipSeparator(rows);
            AddTooltipMessage(rows, new TextObject("{=BC_FeudHover_Intensity33}33%: Relations between the houses worsen."));
            AddTooltipMessage(rows, new TextObject("{=BC_FeudHover_Intensity66}66%: Both houses call on their allies."));
            AddTooltipMessage(rows, new TextObject("{=BC_FeudHover_Intensity80}80%: You may petition the ruler early if you lead the claim."));
            AddTooltipMessage(rows, new TextObject("{=BC_FeudHover_Intensity100}100%: The claimant brings the dispute before the ruler. If you lead the claim, you must petition or set the feud aside."));
            return rows;
        }

        private List<TooltipProperty> BuildFeudPortraitTooltip(Clan clan, Clan leader, Clan opponent, TextObject titleName)
        {
            var rows = CreateTooltipWithTitle(clan.Leader?.Name ?? clan.Name);
            TextObject story;
            if (clan == leader)
            {
                bool claimant = clan.StringId == _record.ClaimantClanId;
                AddTooltipRow(rows, claimant ? new TextObject("{=BC_FeudHover_Claimant}Claimant")
                    : new TextObject("{=BC_FeudHover_Defender}Defender"), clan.Name.ToString());
                if (!claimant)
                    story = new TextObject("{=BC_FeudHover_Defense}This house defends its hold on the {TITLE} against {RIVAL}.");
                else if (_record.ClaimStrength == FeudalClaimStrength.Strong)
                    story = new TextObject("{=BC_FeudHover_Strong}This house presses a strong claim to the {TITLE}, held by {RIVAL}.");
                else
                    story = new TextObject("{=BC_FeudHover_Weak}This house presses a weak claim to the {TITLE}, held by {RIVAL}.");
                story.SetTextVariable("TITLE", titleName);
                story.SetTextVariable("RIVAL", opponent?.Name ?? new TextObject("{=BC_FeudHover_OtherHouse}another house"));
            }
            else
            {
                AddTooltipRow(rows, new TextObject("{=BC_FeudHover_Supports}Supports"), leader?.Name?.ToString() ?? "?");
                story = SupportStory(_record.GetSupportReason(clan.StringId), _record.EffectiveState == ClaimFeudState.WarActive);
            }
            rows.Add(new TooltipProperty(string.Empty, story.ToString(), 0, false, TooltipProperty.TooltipPropertyFlags.MultiLine));

            var (military, influence) = HouseContribution(clan);
            rows.Add(new TooltipProperty(new TextObject("{=BC_FeudHover_Contribution}Military Contribution").ToString(),
                string.Empty, 0, false, TooltipProperty.TooltipPropertyFlags.Title));
            AddTooltipRow(rows, new TextObject("{=BC_FeudHover_Strength}Clan Strength"), military.ToString("N0"));
            AddTooltipRow(rows, new TextObject("{=BC_ClanSupport_Influence}Influence"), influence.ToString("N0"));
            AddTooltipSeparator(rows);
            AddTooltipRow(rows, new TextObject("{=BC_FeudHover_Total}Total Power"), (military + influence).ToString("N0"));
            return rows;
        }

        private static TextObject SupportStory(CivilWarSolidarityReason? reason, bool atWar)
        {
            switch (reason)
            {
                case CivilWarSolidarityReason.DirectVassal:
                    return atWar
                        ? new TextObject("{=BC_FeudHover_VassalWar}This house has taken up arms in service to its liege.")
                        : new TextObject("{=BC_FeudHover_Vassal}Bound by feudal duty, this house has pledged its support to its liege.");
                case CivilWarSolidarityReason.MarriageAlliance:
                    return atWar
                        ? new TextObject("{=BC_FeudHover_MarriageWar}Bound by marriage, this house has taken up arms alongside its allies.")
                        : new TextObject("{=BC_FeudHover_Marriage}This house has pledged its support in honor of a marriage alliance.");
                case CivilWarSolidarityReason.DynasticKin:
                    return atWar
                        ? new TextObject("{=BC_FeudHover_KinWar}This house has taken up arms alongside its kin.")
                        : new TextObject("{=BC_FeudHover_Kin}This house has pledged its support to its kin.");
                case CivilWarSolidarityReason.Friendship:
                    return atWar
                        ? new TextObject("{=BC_FeudHover_FriendWar}This house has taken up arms for a close friend.")
                        : new TextObject("{=BC_FeudHover_Friend}This house has pledged its support to a close friend.");
                default:
                    return atWar
                        ? new TextObject("{=BC_FeudHover_InArms}This house has taken up arms in the dispute.")
                        : new TextObject("{=BC_FeudHover_Pledged}This house has pledged its support in the dispute.");
            }
        }

        private static (float Military, float Influence) HouseContribution(Clan clan) =>
            clan?.IsEliminated == false ? (RebellionPowerHelper.GetClanMilitaryStrength(clan), clan.Influence) : (0f, 0f);

        private List<TooltipProperty> BuildSidePowerTooltip(Clan leader, List<Clan> side, int total, bool claimant,
            Lazy<(Clan Clan, bool SupportsClaimant, CivilWarSolidarityReason Reason, float Chance)[]> expected)
        {
            var title = claimant ? new TextObject("{=BC_FeudHover_ClaimantPower}{HOUSE} - Claimant Power")
                : new TextObject("{=BC_FeudHover_HolderPower}{HOUSE} - Holder Power");
            var rows = CreateTooltipWithTitle(title.SetTextVariable("HOUSE", leader?.Name ?? new TextObject("?")));
            var (military, influence) = HouseContribution(leader);
            AddTooltipRow(rows, new TextObject("{=BC_UI_OwnPower}  Own power"), (military + influence).ToString("N0"));
            AddTooltipRow(rows, new TextObject("{=BC_UI_MilitaryStrength}    Military strength"), military.ToString("N0"));
            AddTooltipRow(rows, new TextObject("{=BC_UI_InfluencePower}    Influence"), influence.ToString("N0"));

            var pledged = side.Where(clan => clan != leader && !clan.IsEliminated)
                .Select(clan => (Clan: clan, Power: RebellionPowerHelper.CalculateClanPower(clan)))
                .OrderByDescending(entry => entry.Power).ToArray();
            AddTooltipSeparator(rows);
            AddTooltipRow(rows, new TextObject("{=BC_FeudHover_PledgedSupport}Pledged support"), pledged.Sum(entry => entry.Power).ToString("N0"));
            if (pledged.Length == 0)
                AddTooltipMessage(rows, new TextObject("{=BC_FeudHover_NoPledges}No houses have pledged support."));
            for (int i = 0; i < pledged.Length; i++)
            {
                var entry = pledged[i];
                AddSupportRow(rows, entry.Clan, entry.Power.ToString("N0"), _record.GetSupportReason(entry.Clan.StringId),
                    leader, extended: i >= SupportTooltipLimit);
            }
            if (pledged.Length > SupportTooltipLimit)
            {
                AddPowerTooltipOverflow(rows, pledged.Length - SupportTooltipLimit, pledged.Skip(SupportTooltipLimit).Sum(entry => entry.Power));
                rows[rows.Count - 1].OnlyShowWhenNotExtended = true;
            }

            AddTooltipRow(rows, new TextObject("{=BC_FeudHover_CurrentPower}Current power"), total.ToString("N0"));
            if (!ClaimFeudBehavior.CanProjectFeudSupport(_record)) return rows;

            var projected = expected.Value.Where(entry => entry.SupportsClaimant == claimant && !side.Contains(entry.Clan))
                .Select(entry => (entry.Clan, entry.Reason, entry.Chance, Power: RebellionPowerHelper.CalculateClanPower(entry.Clan)))
                .OrderByDescending(entry => entry.Power * entry.Chance).ToArray();
            AddTooltipSeparator(rows);
            AddTooltipRow(rows, new TextObject("{=BC_UI_ExpectedSupport}  Expected support"), string.Empty);
            if (projected.Length == 0)
                AddTooltipMessage(rows, new TextObject("{=BC_FeudHover_NoExpected}No other houses are expected to answer the call."));
            for (int i = 0; i < projected.Length; i++)
            {
                var entry = projected[i];
                var value = new TextObject("{=BC_FeudHover_ExpectedValue}{POWER} ({CHANCE}% chance)")
                    .SetTextVariable("POWER", entry.Power.ToString("N0"))
                    .SetTextVariable("CHANCE", (entry.Chance * 100f).ToString("0"));
                AddSupportRow(rows, entry.Clan, value.ToString(), entry.Reason, leader, extended: i >= SupportTooltipLimit);
            }
            if (projected.Length > SupportTooltipLimit)
            {
                AddTooltipMessage(rows, new TextObject("{=BC_FeudHover_MoreExpected}Other houses may answer the call ({COUNT}).")
                    .SetTextVariable("COUNT", projected.Length - SupportTooltipLimit));
                rows[rows.Count - 1].OnlyShowWhenNotExtended = true;
            }
            if (projected.Length != 0)
                AddTooltipMessage(rows, new TextObject("{=BC_FeudHover_ExpectedNote}Expected support is not pledged and does not count toward current power."));
            return rows;
        }

        private static void AddSupportRow(List<TooltipProperty> rows, Clan clan, string value, CivilWarSolidarityReason? reason, Clan leader, bool extended)
        {
            rows.Add(new TooltipProperty(clan.Name.ToString(), value, 0, extended));
            string motive = reason.HasValue ? GetSolidarityReasonText(reason.Value, leader?.Name)
                : new TextObject("{=BC_FeudHover_ReasonUnknown}Reason not recorded").ToString();
            rows.Add(new TooltipProperty(string.Empty, motive, 0, extended, TooltipProperty.TooltipPropertyFlags.MultiLine));
        }
    }
}
