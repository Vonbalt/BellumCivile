using System;
using System.Collections.Generic;
using System.Linq;
using BellumCivile.Behaviors;
using BellumCivile.ViewModelMixin;
using Helpers;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.Map.HeirSelectionPopup;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace BellumCivile.Patches
{
    [HarmonyPatch]
    public static class PlayerRegencyDeathPreparationPatch
    {
        [ThreadStatic] private static int _deathSelectionDepth;
        internal static bool IsOpeningDeathSelection => _deathSelectionDepth != 0;

        public static System.Reflection.MethodBase TargetMethod()
        {
            return AccessTools.Method(
                "SandBox.CampaignBehaviors.HeirSelectionCampaignBehavior:OnBeforeMainCharacterDied");
        }

        public static void Prefix(Hero victim, out bool __state)
        {
            __state = victim != null && victim == Hero.MainHero;
            if (!__state) return;
            try
            {
                if (CrownAccessionBehavior.Instance?.IsCaretakerHouse(victim.Clan) != true)
                    RegencyBehavior.Instance?.TryPreparePlayerSuccession(victim);
            }
            catch (Exception ex)
            {
                BellumCivileLogger.Log(
                    $"Player regency preparation failed; victim={victim?.StringId ?? "none"}; error={ex.GetType().Name}:{ex.Message}.");
            }
            _deathSelectionDepth++;
        }

        public static void Finalizer(bool __state)
        {
            if (__state) _deathSelectionDepth--;
        }
    }

    [HarmonyPatch(typeof(Clan), nameof(Clan.GetHeirApparents))]
    public static class PlayerRegencyCandidatePatch
    {
        public static void Prefix()
        {
            if (Campaign.Current?.Models?.HeirSelectionCalculationModel is DynamicSuccessionModel model)
                model.BeginHeirSelection();
        }

        public static void Postfix(Clan __instance, ref Dictionary<Hero, int> __result)
        {
            try
            {
                if (PlayerRegencyDeathPreparationPatch.IsOpeningDeathSelection && __instance == Clan.PlayerClan)
                {
                    var crowns = CrownAccessionBehavior.Instance;
                    if (crowns?.IsCaretakerHouse(__instance) == true)
                    {
                        // No member of the escort inherits the player's dynasty.
                        __result = new Dictionary<Hero, int>();
                        crowns.OfferSurvivingHouses(__instance, __result);
                        return;
                    }
                    if (RegencyBehavior.Instance?.TryInjectPlayerSuccessionCandidates(
                            __instance, out Dictionary<Hero, int> candidates) == true)
                    {
                        __result = candidates;
                        return;
                    }

                    if (BellumCivileOptions.EnforcePlayerSuccessionLaw)
                    {
                        var lawful = new Dictionary<Hero, int>();
                        foreach (Hero heir in SuccessionLawHelper.GetPlayablePlayerHeirs(__instance, Hero.MainHero))
                            lawful.Add(heir, 1000000 - lawful.Count);
                        __result = lawful;
                    }
                }

                if (__result != null)
                {
                    foreach (Hero hero in __result.Keys.Where(BellumIntegrationBehavior.IsBarred).ToList())
                        __result.Remove(hero);
                    if (__result.Count == 0 && PlayerRegencyDeathPreparationPatch.IsOpeningDeathSelection
                        && __instance == Clan.PlayerClan)
                        CrownAccessionBehavior.Instance?.OfferSurvivingHouses(__instance, __result);
                }
            }
            catch (Exception ex)
            {
                BellumCivileLogger.Log(
                    $"Player regency candidate injection failed; clan={__instance?.StringId ?? "none"}; error={ex.GetType().Name}:{ex.Message}.");
            }
        }
    }

    [HarmonyPatch]
    public static class PlayerHeirSelectionLawPatch
    {
        public static System.Reflection.MethodBase TargetMethod()
        {
            return AccessTools.Method("SandBox.CampaignBehaviors.HeirSelectionCampaignBehavior:OnHeirSelectionOver");
        }

        public static bool Prefix(ref Hero selectedHeir)
        {
            var crowns = CrownAccessionBehavior.Instance;
            if (crowns?.ChoosingLastHouse == true)
            {
                crowns.ContinueLastHouse(selectedHeir);
                return false;
            }
            SelectLocalHeir(ref selectedHeir);
            return true;
        }

        private static void SelectLocalHeir(ref Hero selectedHeir)
        {
            if (RegencyBehavior.Instance?.TryCommitApprovedPlayerSuccession(selectedHeir) == true)
                return;

            if (RegencyBehavior.Instance?.ConsumeApprovedPlayerSuccessor(selectedHeir) == true)
                return;

            if (!BellumCivileOptions.EnforcePlayerSuccessionLaw)
                return;

            Hero deadHero = Hero.MainHero;
            if (deadHero == null || selectedHeir == null || Clan.PlayerClan == null)
                return;

            Hero legalHeir = SuccessionLawHelper.GetPlayablePlayerHeirs(Clan.PlayerClan, deadHero).FirstOrDefault();
            if (legalHeir == null) return;

            TracePlayerSuccession(
                $"selection finalizing; selected={selectedHeir.StringId}; legal={legalHeir.StringId}.");

            if (selectedHeir == legalHeir)
                return;

            Hero attemptedHeir = selectedHeir;
            selectedHeir = legalHeir;
            ShowLegalHeirEnforcedMessage(attemptedHeir, legalHeir);
        }

        private static void ShowLegalHeirEnforcedMessage(Hero attemptedHeir, Hero legalHeir)
        {
            TextObject text = new TextObject("{=BC_PlayerSuccession_LegalHeirEnforced}The succession law of your house recognizes {LEGAL_HEIR.NAME} as the lawful heir. {ATTEMPTED_HEIR.NAME} is passed over.");
            if (legalHeir?.CharacterObject != null)
                StringHelpers.SetCharacterProperties("LEGAL_HEIR", legalHeir.CharacterObject, text);
            if (attemptedHeir?.CharacterObject != null)
                StringHelpers.SetCharacterProperties("ATTEMPTED_HEIR", attemptedHeir.CharacterObject, text);

            BellumCivileNotifications.ShowPersonal(text, BellumNotificationColors.InheritanceWarning);
        }

        internal static void TracePlayerSuccession(string message)
        {
            BellumCivileDebug.Trace("player succession", message, requestInGameDisplay: true);
        }
    }

    [HarmonyPatch(typeof(HeirSelectionPopupVM), MethodType.Constructor, typeof(Dictionary<Hero, int>))]
    public static class HeirSelectionPopupDefaultLegalHeirPatch
    {
        public static void Postfix(HeirSelectionPopupVM __instance, Dictionary<Hero, int> heirApparents)
        {
            var crowns = CrownAccessionBehavior.Instance;
            if (crowns?.ChoosingLastHouse == true && __instance != null)
            {
                __instance.TitleText = new TextObject("{=BC_Dynasty_Title}The Future of Your Dynasty").ToString();
                __instance.ButtonOkLabel = crowns.LastHouseAction.ToString();
                HeirSelectionPopupLegalHeirMixinRegistry.Refresh(__instance);
                return;
            }
            RegencyBehavior regency = RegencyBehavior.Instance;
            if (regency?.HasPendingPlayerSuccessionSelection == true && __instance != null)
            {
                regency.OnPlayerSuccessionSelectionScreenOpened();
                __instance.TitleText = regency.GetPlayerSuccessionSelectionTitle().ToString();
                __instance.ButtonOkLabel = regency.GetPlayerSuccessionSelectionButtonText().ToString();

                HeirSelectionPopupHeroVM selected = __instance.HeirApparents?
                    .FirstOrDefault(vm => vm?.Hero != null
                        && regency.CanSelectPendingPlayerSuccessor(vm.Hero));
                if (selected != null)
                {
                    foreach (HeirSelectionPopupHeroVM heirVm in __instance.HeirApparents)
                    {
                        if (heirVm != null)
                            heirVm.IsSelected = heirVm == selected;
                    }
                    __instance.CurrentSelectedHero = selected;
                }

                HeirSelectionPopupLegalHeirMixinRegistry.Refresh(__instance);
                return;
            }

            if (!BellumCivileOptions.EnforcePlayerSuccessionLaw
                || __instance == null || heirApparents == null || Hero.MainHero == null)
                return;

            Hero legalHeir = SuccessionLawHelper.GetPlayablePlayerHeirs(Clan.PlayerClan, Hero.MainHero).FirstOrDefault();
            if (legalHeir == null) return;

            HeirSelectionPopupHeroVM legalVm = __instance.HeirApparents?.FirstOrDefault(vm => vm?.Hero == legalHeir);
            if (legalVm == null)
                return;

            foreach (HeirSelectionPopupHeroVM heirVm in __instance.HeirApparents)
            {
                if (heirVm != null)
                    heirVm.IsSelected = heirVm == legalVm;
            }

            __instance.CurrentSelectedHero = legalVm;
            HeirSelectionPopupLegalHeirMixinRegistry.Refresh(__instance);
            PlayerHeirSelectionLawPatch.TracePlayerSuccession(
                $"popup defaulted to legal heir; legal={legalHeir.StringId}.");
        }
    }

    [HarmonyPatch(typeof(HeirSelectionPopupVM), "ExecuteSelectHeir")]
    public static class HeirSelectionPopupLegalHeirConfirmationPatch
    {
        private static readonly System.Reflection.MethodInfo FinalizeMethod =
            AccessTools.Method(typeof(HeirSelectionPopupVM), "ExecuteFinalizeHeirSelection", new[] { typeof(Hero) });

        public static bool Prefix(HeirSelectionPopupVM __instance)
        {
            var crowns = CrownAccessionBehavior.Instance;
            if (crowns?.ChoosingLastHouse == true)
            {
                var commander = __instance?.CurrentSelectedHero?.Hero;
                if (FinalizeMethod == null || !crowns.CanContinueLastHouse(commander)) return false;
                InformationManager.ShowInquiry(new InquiryData(
                    new TextObject("{=BC_Dynasty_Title}The Future of Your Dynasty").ToString(),
                    crowns.LastHouseConfirmation(commander).ToString(), true, true,
                    crowns.LastHouseAction.ToString(),
                    new TextObject("{=BC_PlayerSuccession_Cancel}Cancel").ToString(),
                    () =>
                    {
                        if (crowns.CanContinueLastHouse(commander))
                            FinalizeMethod.Invoke(__instance, new object[] { commander });
                    }, null), true);
                return false;
            }
            RegencyBehavior regency = RegencyBehavior.Instance;
            if (regency?.HasPendingPlayerSuccessionSelection == true)
            {
                Hero selectedRegent = __instance?.CurrentSelectedHero?.Hero;
                if (__instance == null
                    || selectedRegent == null
                    || FinalizeMethod == null
                    || !regency.CanSelectPendingPlayerSuccessor(selectedRegent))
                {
                    return false;
                }

                Hero successorToFinalize = selectedRegent;
                TextObject regencyDescription = regency.BuildPlayerSuccessionSelectionConfirmation(
                    successorToFinalize);
                InformationManager.ShowInquiry(
                    new InquiryData(
                        new TextObject("{=BC_PlayerRegency_ConfirmTitle}Regency").ToString(),
                        regencyDescription.ToString(),
                        true,
                        true,
                        new TextObject("{=BC_PlayerRegency_Confirm}Confirm").ToString(),
                        new TextObject("{=BC_PlayerSuccession_Cancel}Cancel").ToString(),
                        () =>
                        {
                            if (!regency.TryApprovePreparedPlayerSuccessor(successorToFinalize))
                                return;

                            try
                            {
                                FinalizeMethod.Invoke(__instance, new object[] { successorToFinalize });
                            }
                            catch (Exception ex)
                            {
                                regency.CancelPreparedPlayerSuccessorApproval(successorToFinalize);
                                BellumCivileLogger.Log(
                                    $"Could not finalize player regency selection; successor={successorToFinalize.StringId}; error={ex.GetType().Name}:{ex.Message}.");
                            }
                        },
                        null),
                    true);
                return false;
            }

            if (!BellumCivileOptions.EnforcePlayerSuccessionLaw)
                return true;

            Hero selectedHeir = __instance?.CurrentSelectedHero?.Hero;
            if (__instance == null || selectedHeir == null || FinalizeMethod == null)
                return true;

            Hero legalHeir = SuccessionLawHelper.GetPlayablePlayerHeirs(Clan.PlayerClan, Hero.MainHero).FirstOrDefault();
            if (legalHeir == null) return false;

            int successionType = SuccessionLawHelper.GetSuccessionTypeForClan(Clan.PlayerClan, out SuccessionConfig.SuccessionRuleScope scope);
            if (successionType == 0) return true;
            Hero heirToFinalize = legalHeir;
            TextObject title = new TextObject("{=BC_PlayerSuccession_ConfirmTitle}Succession");
            TextObject description = SuccessionLawHelper.BuildLegalPlayerHeirConfirmation(legalHeir, successionType, scope);

            PlayerHeirSelectionLawPatch.TracePlayerSuccession(
                $"showing legal heir confirmation; selected={selectedHeir.StringId}; legal={legalHeir.StringId}; succession_type={successionType}.");

            InquiryData inquiry = new InquiryData(
                title.ToString(),
                description.ToString(),
                true,
                true,
                new TextObject("{=BC_PlayerSuccession_Acknowledge}Acknowledge").ToString(),
                new TextObject("{=BC_PlayerSuccession_Cancel}Cancel").ToString(),
                () => FinalizeMethod.Invoke(__instance, new object[] { heirToFinalize }),
                null);

            InformationManager.ShowInquiry(inquiry, true);
            return false;
        }
    }

    [HarmonyPatch(typeof(HeirSelectionPopupVM), "set_CurrentSelectedHero")]
    public static class HeirSelectionPopupLegalHeirSelectionChangedPatch
    {
        public static void Postfix(HeirSelectionPopupVM __instance)
        {
            HeirSelectionPopupLegalHeirMixinRegistry.Refresh(__instance);
        }
    }

    [HarmonyPatch(typeof(HeirSelectionPopupVM), "OnFinalize")]
    public static class HeirSelectionPopupLegalHeirFinalizePatch
    {
        public static void Postfix(HeirSelectionPopupVM __instance)
        {
            HeirSelectionPopupLegalHeirMixinRegistry.Unregister(__instance);
        }
    }
}
