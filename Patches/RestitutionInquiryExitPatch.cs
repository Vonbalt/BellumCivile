using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade.ViewModelCollection.Inquiries;

namespace BellumCivile.Patches
{
    internal sealed class RestitutionInquiryData : InquiryData
    {
        internal readonly Action OnExit;

        internal RestitutionInquiryData(string title, string body, string accept, string refuse,
            Action returnHoldings, Action refuseDemand, Action onExit)
            : base(title, body, true, refuseDemand != null, accept, refuse, returnHoldings, refuseDemand)
        {
            OnExit = onExit;
        }
    }

    internal static class RestitutionInquiryExitPatch
    {
        internal static bool IsAvailable { get; private set; }

        internal static void Initialize()
        {
            if (IsAvailable) return;
            var manager = AccessTools.TypeByName("TaleWorlds.MountAndBlade.GauntletUI.GauntletQueryManager");
            if (manager == null) return;
            var tick = AccessTools.DeclaredMethod(manager, "OnEarlyTick");
            if (tick == null) return;

            var harmony = new Harmony("com.bellumcivile.restitution_inquiry_exit");
            try
            {
                harmony.Patch(tick, transpiler: new HarmonyMethod(typeof(RestitutionInquiryExitPatch), nameof(Transpiler)));
            }
            catch (Exception ex)
            {
                IsAvailable = false;
                BellumCivileLogger.Log("Compact restitution inquiry unavailable; using the choice list: " + ex);
            }
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            var code = instructions.ToList();
            var data = AccessTools.DeclaredField(original.DeclaringType, "_activeQueryData");
            var execute = AccessTools.Method(typeof(PopUpBaseVM), nameof(PopUpBaseVM.ExecuteNegativeAction));
            var shown = AccessTools.PropertyGetter(typeof(PopUpBaseVM), nameof(PopUpBaseVM.IsButtonCancelShown));
            IsAvailable = data?.IsStatic == true && data.FieldType == typeof(object)
                && code.Count(i => i.Calls(execute)) == 1 && code.Count(i => i.Calls(shown)) == 1;
            if (!IsAvailable) return code;

            // Only the native hotkey route is redirected. Clicks still use the normal popup callbacks.
            var patched = new List<CodeInstruction>();
            foreach (var instruction in code)
            {
                bool checkExit = instruction.Calls(shown);
                bool handleExit = instruction.Calls(execute);
                if (checkExit || handleExit)
                {
                    var load = new CodeInstruction(OpCodes.Ldsfld, data).MoveLabelsFrom(instruction).MoveBlocksFrom(instruction);
                    patched.Add(load);
                    patched.Add(CodeInstruction.Call(typeof(RestitutionInquiryExitPatch), checkExit ? nameof(CanExit) : nameof(HandleExit)));
                }
                else patched.Add(instruction);
            }
            return patched;
        }

        private static bool CanExit(PopUpBaseVM popup, object activeData) => activeData is RestitutionInquiryData demand
            ? demand.OnExit != null : popup.IsButtonCancelShown;

        private static void HandleExit(PopUpBaseVM popup, object activeData)
        {
            if (!(activeData is RestitutionInquiryData demand))
            {
                popup.ExecuteNegativeAction();
                return;
            }

            if (demand.OnExit == null) return;
            try { demand.OnExit(); }
            finally { InformationManager.HideInquiry(); }
        }
    }
}
