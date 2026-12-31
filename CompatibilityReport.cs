using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using Context = BellumCivile.Behaviors.PoliticalContextBehavior;
using Settings = BellumCivile.BellumCivileSettings;

namespace BellumCivile
{
    internal static class CompatibilityReport
    {
        internal const string TraitsHint = "{=BC_MCM_CompatTraits_Hint}Personality shapes politics, marriage and war, as well as companions' loyalties, friendships and quarrels.";
        internal const string ReligionHint = "{=BC_MCM_CompatReligion_Hint}Faiths of Calradia adds the Tradition faction, a Chaplain and religious ties and rivalries between houses.";
        internal const string HapHint = "{=BC_MCM_CompatHap_Hint}The Seneschal can draw provisions from local markets. Village production reflects council work.";
        internal const string DiplomacyHint = "{=BC_MCM_CompatDiplomacy_Hint}Bellum recognises Diplomacy's rebels, pacts and first right to captured fiefs.";
        internal const string WanderersHint = "{=BC_MCM_CompatWanderers_Hint}Companions who leave may find another captain. Couples and their young children travel together.";
        internal const string ReportHint = "{=BC_MCM_CompatReport_Hint}Bellum recognises compatible mods automatically. Check which ones are loaded.";

        // Module detection is safe on the main menu. Do not call a provider's campaign API here.
        internal static Dictionary<string, (string Name, string Hint)> Detected()
        {
            var rows = new Dictionary<string, (string Name, string Hint)>();
            if (Context.FindApi(CalradiaPolitics.TraitsApi) != null)
                rows.Add(nameof(Settings.BellumCompatTraits), ("{=BC_MCM_CompatTraits}Traits of Calradia", TraitsHint));
            if (Context.FindApi(CalradiaPolitics.FaithApi) != null)
                rows.Add(nameof(Settings.BellumCompatReligion), ("{=BC_MCM_CompatReligion}Religion mod", ReligionHint));
            if (CouncilAssignmentHapIntegration.IsDetected)
                rows.Add(nameof(Settings.BellumCompatHap), ("{=BC_MCM_CompatHap}Harvest and Production", HapHint));
            if (ModIntegrationHelper.IsDiplomacyLoaded)
                rows.Add(nameof(Settings.BellumCompatDiplomacy), ("{=BC_MCM_CompatDiplomacy}Diplomacy", DiplomacyHint));
            if (WandererEmployment.FindApi() != null)
                rows.Add(nameof(Settings.BellumCompatWanderers), ("{=BC_MCM_CompatWanderers}Nobles and Wanderers in AI Parties", WanderersHint));
            return rows;
        }

        private static string Status(string id)
        {
            if (!Context.Started) return "{=BC_CompatLoaded}Detected. Campaign features are checked after loading a game.";
            if (id == nameof(Settings.BellumCompatTraits) && !Context.HasTraits
                || id == nameof(Settings.BellumCompatWanderers) && Behaviors.CompanionLoyaltyBehavior.Current?.EmploymentActive != true
                || id == nameof(Settings.BellumCompatReligion) && !Context.HasFaith)
                return "{=BC_CompatWaiting}Detected, but not ready in this campaign.";
            if (id == nameof(Settings.BellumCompatWanderers) && !Behaviors.CompanionLoyaltyBehavior.Enabled)
                return "{=BC_CompatWandererLoyaltyOff}Companion Loyalty is off. Nobles and Wanderers decides when companions leave over poor relations.";
            if (id == nameof(Settings.BellumCompatReligion) && !Chaplaincy.Enabled)
                return "{=BC_CompatChaplainOff}Tradition is available. This version of Faiths cannot support a Chaplain.";
            if (id == nameof(Settings.BellumCompatReligion) && !BellumCivileOptions.EnableDynamicRelationDrift)
                return "{=BC_CompatNoMemory}Tradition is available. Turn on Relationship Memory for religious ties and rivalries.";
            if (id == nameof(Settings.BellumCompatHap))
            {
                bool food = CouncilAssignmentHapIntegration.IsExternalRequisitionApiActive;
                bool production = CouncilAssignmentHapIntegration.IsProductionApiActive;
                if (!food && !production) return "{=BC_CompatWaiting}Detected, but not ready in this campaign.";
                if (!food || !production) return "{=BC_CompatPartial}Only some of this mod's features are available.";
            }
            return "{=BC_CompatReady}Active in this campaign.";
        }

        private static string Localize(string value) => new TextObject(value).ToString();

        internal static void Show(string id)
        {
            var found = Detected();
            string title = Settings.Compatibility;
            string message;
            if (id == nameof(Settings.BellumCompatReport))
                message = found.Count == 0 ? Localize("{=BC_CompatNone}No supported mods detected.")
                    : string.Join("\n", found.Select(row => Localize(row.Value.Name) + ": " + Localize(Status(row.Key))));
            else if (found.TryGetValue(id, out var row))
            {
                title = row.Name;
                message = Localize(Status(id)) + "\n\n" + Localize(row.Hint);
            }
            else message = Localize("{=BC_CompatMissing}Not detected.");
            InformationManager.ShowInquiry(new InquiryData(Localize(title), message, true, false,
                Localize("{=BC_CallResponse_Done}Done"), "", null, null));
        }
    }
}
