using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Xml;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Diplomacy;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

internal static class DiplomacyOverviewTests
{
    private static T Empty<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static bool RealmName(Kingdom __instance, ref TextObject __result)
    { __result = new TextObject(__instance.StringId); return false; }
    private sealed class PendingActions
    {
        internal KingdomDecision War;
        internal KingdomDecision Peace;
        internal void OpenWar() => Consume(War);
        internal void OpenPeace() => Consume(Peace);
        private static void Consume(KingdomDecision value) { }
    }

    internal static void Run(Action<bool, string> check, string game)
    {
        var assembly = typeof(HostagePactRecord).Assembly;
        DiplomacyActionExecutionTests.Run(check);
        var menu = assembly.GetType("BellumCivile.UI.Diplomacy.BellumDiplomacyActionMenu", true);
        var describeAction = AccessTools.Method(menu, "Describe");
        var actionLabel = AccessTools.Method(menu, "ActionLabel");
        var sameAction = AccessTools.Method(menu, "Matches");
        var buildChoice = AccessTools.Method(menu, "BuildChoice");
        KingdomDiplomacyProposalActionItemVM Action(string explanation, int cost = 0, bool enabled = true,
            string hint = "", Action callback = null) => new KingdomDiplomacyProposalActionItemVM(
                new TextObject("Propose"), new TextObject(explanation), cost, enabled, new TextObject(hint), callback ?? (() => { }));
        object Describe(KingdomDiplomacyProposalActionItemVM value) => describeAction.Invoke(null, new object[] { value });
        string Label(object value) => (string)actionLabel.Invoke(null, new[] { value });
        bool Matches(object first, object second) => (bool)sameAction.Invoke(null, new[] { first, second });
        var warAction = Action("{=PYaUEZzn}Consider declaring war (Low support)", 200, false, "Not enough influence");
        var warSelection = Describe(warAction);
        var warChoice = (InquiryElement)buildChoice.Invoke(null, new object[] { warAction });
        check(Label(warSelection) == "Declare War" && warChoice.Title.Contains("200") && warChoice.Title.Contains("<img")
            && !warChoice.IsEnabled && warChoice.Hint.Contains("Low support") && warChoice.Hint.Contains("Not enough influence"),
            "The action menu retains the native cost, disabled reason and support while using a concise localized label");
        check(Label(Describe(Action("{=MTtrk28a}Consider making an alliance"))) == "Form Alliance"
            && Label(Describe(Action("{=gdUE1h39}Consider a trade agreement"))) == "Sign Trade Agreement"
            && Label(Describe(Action("{=BC_PeaceCouncil_ProposalExplanation}Consider making peace"))) == "Negotiate Peace"
            && Label(Describe(Action("{=BC_DefensivePact_LeaveActionSupport}Leave defensive pact (Good support)"))) == "Leave Defensive Pact",
            "Native and Bellum action identities do not depend on translated display text");
        var custom = Action("A custom diplomatic action");
        var feud = Action("{=BC_Feud_WarSupport}Attack the house and face its liege. Council support: Low.", 120);
        var feudChoice = (InquiryElement)buildChoice.Invoke(null, new object[] { feud });
        check(feudChoice.Title.StartsWith("Declare War") && feudChoice.Title.Contains("120")
            && !feudChoice.Title.Contains("liege") && feudChoice.Hint.Contains("liege")
            && Label(Describe(Action("{=BC_Feud_NoSeparatePeace}Treat only with their liege."))) == "Negotiate Peace",
            "Vassal warnings stay in the hint and keep the short war and peace labels");
        foreach (var type in new[] { "KingdomTruceClientSuzerainPrefabExtension", "KingdomWarClientSuzerainPrefabExtension" })
        {
            var extension = Activator.CreateInstance(assembly.GetType("BellumCivile.ViewModelMixin." + type, true));
            var xml = (XmlDocument)AccessTools.Method(extension.GetType(), "GetPrefabExtension").Invoke(extension, null);
            check(xml.SelectSingleNode("//Widget[@IsVisible='@HasFeudLiege']//HintWidget[@DataSource='{FeudLiegeHint}']") != null,
                type + " binds the feud tooltip only to a protected house");
        }
        check(Label(Describe(custom)) == custom.Explanation && Matches(Describe(custom), Describe(Action("A custom diplomatic action"))),
            "Unrecognized mod actions keep their original text and can be safely matched after refresh");
        var pending = new PendingActions { War = Empty<DeclareWarDecision>(), Peace = Empty<MakePeaceKingdomDecision>() };
        var resolveWar = Describe(Action("{=XgioIHv6}Resolve existing decision", callback: pending.OpenWar));
        var resolvePeace = Describe(Action("{=XgioIHv6}Resolve existing decision", callback: pending.OpenPeace));
        check(Label(resolveWar) == "Resolve War Decision" && Label(resolvePeace) == "Resolve Peace Decision"
            && !Matches(resolveWar, resolvePeace)
            && Matches(resolveWar, Describe(Action("{=XgioIHv6}Resolve existing decision", callback: pending.OpenWar))),
            "Multiple native pending decisions remain distinguishable after actions are rebuilt");
        var unknownResolve = (InquiryElement)buildChoice.Invoke(null, new object[] { Action("{=XgioIHv6}Resolve existing decision") });
        check(!unknownResolve.IsEnabled && unknownResolve.Hint.Contains("cannot be identified safely"),
            "An unidentifiable pending decision is disabled instead of risking the wrong resolution");
        var nativeClosure = typeof(KingdomDiplomacyVM).GetNestedTypes(System.Reflection.BindingFlags.NonPublic)
            .First(type => AccessTools.Field(type, "unresolvedWarDecision") != null);
        var nativeInstance = Activator.CreateInstance(nativeClosure, true);
        var nativeWar = Empty<DeclareWarDecision>();
        var nativeAlliance = Empty<StartAllianceDecision>();
        AccessTools.Field(nativeClosure, "unresolvedWarDecision").SetValue(nativeInstance, nativeWar);
        AccessTools.Field(nativeClosure, "unresolvedAllianceDecision").SetValue(nativeInstance, nativeAlliance);
        Action NativeCallback(string fieldName)
        {
            var method = nativeClosure.GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
                .First(candidate => candidate.ReturnType == typeof(void) && candidate.GetParameters().Length == 0
                    && PatchProcessor.GetOriginalInstructions(candidate).Any(instruction => instruction.operand is System.Reflection.FieldInfo field
                        && field.Name == fieldName));
            return (Action)Delegate.CreateDelegate(typeof(Action), nativeInstance, method);
        }
        var nativeWarAction = Describe(Action("{=XgioIHv6}Resolve existing decision", callback: NativeCallback("unresolvedWarDecision")));
        var nativeAllianceAction = Describe(Action("{=XgioIHv6}Resolve existing decision", callback: NativeCallback("unresolvedAllianceDecision")));
        check(Label(nativeWarAction) == "Resolve War Decision" && Label(nativeAllianceAction) == "Resolve Alliance Decision"
            && !Matches(nativeWarAction, nativeAllianceAction),
            "Actual Bannerlord callbacks identify simultaneous war and alliance decisions separately");
        string repoRoot = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../../../../../"));
        var strings = new XmlDocument(); strings.Load(Path.Combine(repoRoot, "ModuleData/Languages/EN/strings.xml"));
        var localizedIds = strings.SelectNodes("//string[@id]").Cast<XmlElement>().Select(node => node.GetAttribute("id")).ToArray();
        var actionIds = new[] { "UI/Diplomacy/BellumDiplomacyActionMenu.cs", "UI/Diplomacy/KingdomDiplomacyOverviewMixin.cs",
                "Patches/DefensivePactDiplomacyPatch.cs", "DefensivePactJoinDecision.cs", "Behaviors/DefensivePactBehavior.cs" }
            .SelectMany(file => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(Path.Combine(repoRoot, file)), @"\{=(?<id>BC_(?:Diplomacy|DefensivePact)_[A-Za-z0-9_]+)\}")
                .Cast<System.Text.RegularExpressions.Match>().Select(match => match.Groups["id"].Value)).Distinct().ToArray();
        check(actionIds.All(id => localizedIds.Count(existing => existing == id) == 1),
            "Diplomacy menu and defensive-pact vote strings have unique English localization entries");
        var patchType = assembly.GetType("BellumCivile.ViewModelMixin.KingdomDiplomacyOverviewPrefabPatch");
        var patch = Activator.CreateInstance(patchType, true);
        var threatPatchType = assembly.GetType("BellumCivile.ViewModelMixin.KingdomDiplomacyThreatPrefabPatch", true);
        var threatPatch = Activator.CreateInstance(threatPatchType, true);
        void Apply(XmlDocument document) => AccessTools.Method(patchType, "Apply").Invoke(patch, new object[] { document });
        void ApplyThreat(XmlDocument document) => AccessTools.Method(threatPatchType, "Apply").Invoke(threatPatch, new object[] { document });
        void CheckLayout(string file, bool diplomacy)
        {
            var document = new XmlDocument(); document.Load(file);
            var strategy = (XmlElement)document.SelectSingleNode("//*[@Id='DropdownParent']/ancestor::Widget[@IsVisible='@IsAcceptableItemSelected'][1]");
            string originalStrategy = strategy.OuterXml;
            var nativeIcons = (XmlElement)document.SelectSingleNode("//ListPanel[@DataSource='{CurrentSelectedDiplomacyItem}' and @HorizontalAlignment='Right' and @MarginTop='122']");
            string originalIcons = nativeIcons.OuterXml;
            var commandsBefore = document.SelectNodes("//*[@Command.Click]").Cast<XmlElement>()
                .Select(n => n.GetAttribute("Command.Click"))
                .Where(c => c != "ExecuteShowOverview" && c != "ExecuteShowStats").ToArray();
            Apply(document);
            check(document.SelectNodes("//BellumDiplomacyOverview").Count == 1, "Exactly one overview: " + file);
            check(document.SelectNodes("//BellumDiplomacyOverviewButtons").Count == 1, "Exactly one tab pair: " + file);
            var commandsAfter = document.SelectNodes("//*[@Command.Click]").Cast<XmlElement>()
                .Select(n => n.GetAttribute("Command.Click")).ToArray();
            check(commandsBefore.SequenceEqual(commandsAfter), "Existing diplomacy actions remain unchanged: " + file);
            if (diplomacy)
            {
                check(document.SelectNodes("//OverviewTab").Count == 0 && document.SelectNodes("//StatsTab").Count == 1,
                    "Diplomacy overview replaced without removing its statistics");
                check(document.SelectNodes("//*[@Id='ScrollContainer']").Count == 0,
                    "Diplomacy no longer nests statistics in a second fixed-height scroll panel");
                check(document.SelectNodes("//DiplomacyPanelButtons").Count == 1, "Diplomacy peace controls preserved");
            }
            else
            {
                check(document.SelectSingleNode("//Widget[@IsVisible='@BellumStatsSelected']/Children/Widget[@IsVisible='@IsDisplayingWarLogs']") != null,
                    "Native war log remains inside Stats mode");
                check(document.SelectSingleNode("//*[@Id='StatTypes' and @IsVisible='@BellumStatsControlsVisible']") != null,
                    "Native statistics toggle cannot overlay the overview");
            }
            string once = document.OuterXml;
            Apply(document);
            check(document.OuterXml == once, "Overview layout patch is idempotent: " + file);
            ApplyThreat(document);
            foreach (string side in new[] { "First", "Second" })
            {
                var marker = (XmlElement)document.SelectSingleNode("//*[@Id='Bellum" + side + "DiplomacyThreat']");
                var icon = (XmlElement)marker.SelectSingleNode("Children/Widget");
                check(marker.GetAttribute("IsVisible") == "@Bellum" + side + "ThreatVisible"
                    && icon.GetAttribute("DataSource") == "{Bellum" + side + "ThreatHint}"
                    && icon.GetAttribute("Sprite") == @"SPGeneral\Clan\Status\Dead"
                    && icon.GetAttribute("Command.HoverBegin") == "ExecuteBeginHint"
                    && icon.GetAttribute("Command.HoverEnd") == "ExecuteEndHint"
                    && !icon.HasAttribute("Command.Click"), side + " threat skull is a non-actionable, realm-bound hint: " + file);
            }
            var left = (XmlElement)document.SelectSingleNode("//*[@Id='BellumFirstDiplomacyThreat']");
            var right = (XmlElement)document.SelectSingleNode("//*[@Id='BellumSecondDiplomacyThreat']");
            check(int.Parse(left.GetAttribute("MarginLeft")) + int.Parse(left.GetAttribute("SuggestedWidth")) <= int.Parse(strategy.GetAttribute("MarginLeft"))
                && int.Parse(right.GetAttribute("MarginRight")) >= int.Parse(nativeIcons.GetAttribute("MarginRight")) + int.Parse(nativeIcons.GetAttribute("SuggestedWidth"))
                && strategy.OuterXml == originalStrategy && nativeIcons.OuterXml == originalIcons,
                "Threat icons do not overlap or alter the war strategy or existing relationship icons: " + file);
            once = document.OuterXml; ApplyThreat(document);
            check(document.OuterXml == once, "Threat prefab patch is idempotent: " + file);
        }
        CheckLayout(Path.Combine(game, "Modules/SandBox/GUI/Prefabs/KingdomManagement/Diplomacy/DiplomacyPanel.xml"), false);
        var actionPatchType = assembly.GetType("BellumCivile.ViewModelMixin.DiplomacyActionLayoutPatch", true);
        var actionPatch = Activator.CreateInstance(actionPatchType, true);
        void CheckActions(string file)
        {
            var document = new XmlDocument(); document.Load(file);
            var button = document.SelectSingleNode("//ListPanel[@DataSource='{Actions}']/ItemTemplate/ListPanel/Children/Widget[@Id='KingdomDiplomacyAction']") as XmlElement;
            string width = button.GetAttribute("SuggestedWidth");
            string nativeColumn = document.SelectSingleNode("//ListPanel[@DataSource='{Actions}']/ItemTemplate/ListPanel").OuterXml;
            string[] commands = document.SelectNodes("//*[@Command.Click]").Cast<XmlElement>().Select(n => n.GetAttribute("Command.Click")).ToArray();
            AccessTools.Method(actionPatchType, "Apply").Invoke(actionPatch, new object[] { document });
            var column = (XmlElement)document.SelectSingleNode("//ListPanel[@DataSource='{Actions}']/ItemTemplate/ListPanel");
            check(column.OuterXml == nativeColumn && button.GetAttribute("SuggestedWidth") == width,
                "Native diplomacy action columns remain unchanged when the revamp is off: " + file);
            var native = (XmlElement)document.SelectSingleNode("//*[@Id='BellumNativeDiplomacyActions']");
            var central = (XmlElement)document.SelectSingleNode("//*[@Id='BellumDiplomacyActionButton']");
            check(native?.GetAttribute("IsVisible") == "@BellumNativeDiplomacyActionsVisible"
                && central?.GetAttribute("IsVisible") == "@BellumCentralDiplomacyActionVisible"
                && central?.GetAttribute("Command.Click") == "ExecuteBellumDiplomaticAction",
                "The central button and the native action list use opposite visibility bindings: " + file);
            check(central?.GetAttribute("SuggestedWidth") == "227" && central.GetAttribute("SuggestedHeight") == "40"
                && central.GetAttribute("DoNotPassEventsToChildren") == "true",
                "Central button matches Overview and Stats dimensions and receives clicks over its label: " + file);
            foreach (XmlElement external in document.SelectNodes("//ListPanel[@DataSource='{CurrentSelectedDiplomacyItem}' and (@IsVisible='@IsDirectActionVisible' or @IsVisible='@IsNonAggressionPactVisible') ]"))
                check((external.ParentNode?.ParentNode as XmlElement)?.GetAttribute("IsVisible") == "@BellumDiplomacyExternalButtonsVisible",
                    "Diplomacy's optional action remains intact in a reversible visibility wrapper: " + external.GetAttribute("IsVisible"));
            check(commands.All(command => document.SelectNodes("//*[@Command.Click]").Cast<XmlElement>()
                .Any(n => n.GetAttribute("Command.Click") == command)), "Existing action commands are preserved: " + file);
            string once = document.OuterXml;
            AccessTools.Method(actionPatchType, "Apply").Invoke(actionPatch, new object[] { document });
            check(once == document.OuterXml, "Diplomacy action layout patch is idempotent: " + file);
        }
        CheckActions(Path.Combine(game, "Modules/SandBox/GUI/Prefabs/KingdomManagement/Diplomacy/DiplomacyPanel.xml"));
        var formatType = assembly.GetType("BellumCivile.Patches.DiplomacyActionExplanationPatch", true);
        var format = AccessTools.Method(formatType, "Format");
        string Format(string value, params string[] labels) => (string)format.Invoke(null, new object[] { value, labels });
        check(Format("Consider declaring war (Low support)", "Low support") == "Consider declaring war\n(Low support)"
            && Format("Propose non-aggression pact (Good support)", "Good support") == "Propose non-aggression pact\n(Good support)",
            "Recognized native and Bellum support labels occupy their own line");
        check(Format("Considerer une alliance (Soutien faible)", "Soutien faible") == "Considerer une alliance\n(Soutien faible)"
            && Format("Resolve existing decision (urgent)", "Low support") == "Resolve existing decision (urgent)"
            && Format("A\n(Low support)", "Low support") == "A\n(Low support)",
            "Localized support is handled without changing unrelated parentheticals or duplicating line breaks");
        var peaceType = assembly.GetType("BellumCivile.Patches.PeaceDeclarationDiplomacyHintPatch", true);
        var matchesPeace = AccessTools.Method(peaceType, "HasOriginalExplanation");
        var peaceAction = Empty<KingdomDiplomacyProposalActionItemVM>();
        const string vanillaPeace = "Consider making peace, paying 600 tribute/day for 100 days. (Low support)";
        AccessTools.Field(typeof(KingdomDiplomacyProposalActionItemVM), "_explanationText")
            .SetValue(peaceAction, new TextObject("{=!}" + vanillaPeace));
        peaceAction.Explanation = Format(vanillaPeace, "Low support");
        check(peaceAction.Explanation != vanillaPeace
            && (bool)matchesPeace.Invoke(null, new object[] { peaceAction, vanillaPeace })
            && !(bool)matchesPeace.Invoke(null, new object[] { peaceAction, "Resolve existing decision" }),
            "Peace replacement matches the original native explanation after display formatting without targeting other actions");
        AccessTools.Field(typeof(KingdomDiplomacyProposalActionItemVM), "_nameText")
            .SetValue(peaceAction, new TextObject("{=!}Propose"));
        AccessTools.Method(peaceType, "SetNegotiatedPeaceExplanation")
            .Invoke(null, new object[] { peaceAction, new TextObject("{=!}Low support") });
        string negotiated = peaceAction.Explanation;
        peaceAction.RefreshValues();
        check(negotiated.Contains("Consider making peace") && !negotiated.Contains("tribute")
            && negotiated.Contains("Low support") && peaceAction.Explanation == negotiated,
            "Bellum's negotiated peace explanation replaces and survives refresh of the original tribute text");
        string diplomacyDirectory = Path.Combine(game, "Modules/Decompiled mods/Bannerlord.Diplomacy-dev/src/Bannerlord.Diplomacy/_Module/GUI/Prefabs/KingdomManagement/Diplomacy");
        if (Directory.Exists(diplomacyDirectory))
        {
            CheckLayout(Path.Combine(diplomacyDirectory, "DiplomacyPanelCustom.xml"), true);
            CheckActions(Path.Combine(diplomacyDirectory, "DiplomacyPanelButtons.xml"));
            var external = new XmlDocument(); external.Load(Path.Combine(diplomacyDirectory, "DiplomacyPanelButtons.xml"));
            AccessTools.Method(actionPatchType, "Apply").Invoke(actionPatch, new object[] { external });
            check(external.SelectNodes("//Widget[@Id='BellumDiplomacyExternalAction']").Count == 2,
                "Both Diplomacy-specific action panels use the compatibility visibility binding");
            var stats = new XmlDocument(); stats.Load(Path.Combine(diplomacyDirectory, "StatsTab.xml"));
            var type = assembly.GetType("BellumCivile.ViewModelMixin.DiplomacyOverviewStatsVisibilityPatch");
            AccessTools.Method(type, "Apply").Invoke(Activator.CreateInstance(type, true), new object[] { stats });
            check(stats.SelectSingleNode("/Prefab/Window/Widget[@IsVisible='@BellumStatsSelected' and @HeightSizePolicy='StretchToParent']") != null,
                "Diplomacy stats use Bellum selection and a bounded scrollable viewport");
        }
        else Console.WriteLine("SKIP: optional Diplomacy source XML fixtures not installed");

        var replaced = new XmlDocument(); replaced.LoadXml("<Prefab><Window><DiplomacyPanelCustom /></Window></Prefab>");
        var unchanged = replaced.OuterXml; Apply(replaced);
        check(replaced.OuterXml == unchanged, "Native patch safely defers when Diplomacy has already replaced its panel");
        ApplyThreat(replaced);
        check(replaced.OuterXml == unchanged, "Threat patch also safely defers on a replacement wrapper");

        var threatHint = assembly.GetType("BellumCivile.UI.DefensivePactThreatHint", true);
        var currentHint = AccessTools.Method(threatHint, "Build");
        List<TooltipProperty> CurrentThreatRows(string name, double value, double weekly = 1d) => (List<TooltipProperty>)currentHint
            .Invoke(null, new object[] { new TextObject(name), value, weekly, null });
        List<TooltipProperty> TooltipRows(BasicTooltipViewModel vm) =>
            ((Func<List<TooltipProperty>>)AccessTools.Field(typeof(BasicTooltipViewModel), "_tooltipProperties").GetValue(vm))();
        string Value(IEnumerable<TooltipProperty> rows, string label) => rows.Single(row => row.DefinitionLabel == label).ValueLabel;
        var firstThreat = CurrentThreatRows("First Realm", 10);
        var secondThreat = CurrentThreatRows("Second Realm", 25);
        check(firstThreat[0].DefinitionLabel == "First Realm" && secondThreat[0].DefinitionLabel == "Second Realm"
            && firstThreat[0].PropertyModifier == (int)TooltipProperty.TooltipPropertyFlags.Title
            && Value(firstThreat, "Current threat") == "10" && Value(secondThreat, "Current threat") == "25"
            && !firstThreat.Any(row => row.DefinitionLabel == "After treaty"),
            "Each diplomacy tooltip uses the correct realm as its gold header and omits treaty projections");
        int currentIndex = firstThreat.FindIndex(row => row.DefinitionLabel == "Current threat");
        const string decayLabel = "Decay per 7 days";
        check(firstThreat[currentIndex + 1].DefinitionLabel == decayLabel && firstThreat[currentIndex + 1].ValueLabel == "1"
            && firstThreat[currentIndex + 2].ValueLabel.Contains("larger realms")
            && firstThreat[currentIndex + 2].ValueLabel.Contains("Chancellor")
            && firstThreat[currentIndex + 2].ValueLabel.Contains("setback"),
            "The seven-day rate and its explanation follow current threat");
        var disabled = CurrentThreatRows("First Realm", 10, 0);
        check(Value(disabled, decayLabel) == "0" && disabled[currentIndex + 2].ValueLabel == "Threat decay is disabled."
            && Value(CurrentThreatRows("First Realm", 0, .0025), decayLabel) == .0025.ToString("0.####"),
            "A disabled rate is distinct from a small positive rate even when current threat is zero");
        (string Label, string Value, int Style)[] Explanation(IEnumerable<TooltipProperty> rows) => rows
            .SkipWhile(row => row.DefinitionLabel != "Pact Thresholds")
            .Select(row => (row.DefinitionLabel, row.ValueLabel, row.PropertyModifier)).ToArray();
        var explanation = Explanation(firstThreat);
        check(explanation.SequenceEqual(Explanation(secondThreat))
            && explanation.Where(row => int.TryParse(row.Label, out _)).Select(row => row.Label).SequenceEqual(new[] { "5", "25", "50", "75", "95" })
            && Value(firstThreat, "5") == "Small or same-culture direct neighbors"
            && firstThreat.Any(row => row.ValueLabel.Contains("1-5 towns or castles"))
            && Value(firstThreat, "Relative strength").Contains("80%") && Value(firstThreat, "Ruler relations") == "Negative",
            "The shared structured sections show all bands, the early qualification, and the existing requirements");
        var parleyType = assembly.GetType("BellumCivile.UI.Parley.TreatyThreatIndicatorVM", true);
        var parleyIndicator = Activator.CreateInstance(parleyType, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
            null, new object[] { new TextObject("First Realm"), 10d, .5d, null }, null);
        var parleyHint = TooltipRows((BasicTooltipViewModel)AccessTools.Field(parleyType, "_hint").GetValue(parleyIndicator));
        check(Explanation(parleyHint).SequenceEqual(explanation) && Value(parleyHint, "After treaty") == "10"
            && Value(parleyHint, decayLabel) == .5.ToString("0.##"),
            "Diplomacy and peace parley use the same actual defensive-pact explanation");
        check(new[] { "Current", "WeeklyDecay", "DecayFactors", "DecayDisabled", "Projected", "Bands", "EarlyBand", "Requirements" }
            .All(suffix => localizedIds.Count(id => id == "BC_DefensivePact_Tooltip" + suffix) == 1),
            "Current threat and shared rules have unique English localization entries");

        var overviewType = assembly.GetType("BellumCivile.UI.Diplomacy.BellumDiplomacyOverviewVM", true);
        var pactHintBuilder = AccessTools.Method(overviewType, "BuildDefensivePactHint");
        List<TooltipProperty> PactRows(double? threat, params string[] members) =>
            (List<TooltipProperty>)pactHintBuilder.Invoke(null, new object[] { new TextObject("Vlandia"), threat, members });
        var activePactRows = PactRows(12.345, "Battania", "Sturgia");
        check(activePactRows.Where(row => row.PropertyModifier == (int)TooltipProperty.TooltipPropertyFlags.Title)
                .Select(row => row.DefinitionLabel).SequenceEqual(new[] { "Against Vlandia", "Member Realms (2)" })
            && activePactRows.Count(row => row.PropertyModifier == (int)TooltipProperty.TooltipPropertyFlags.DefaultSeperator) == 2,
            "Pact banners retain native styled sections");
        var threatRow = activePactRows[2];
        check(string.IsNullOrEmpty(threatRow.DefinitionLabel)
            && threatRow.PropertyModifier == (int)TooltipProperty.TooltipPropertyFlags.MultiLine
            && threatRow.ValueLabel == "Current threat: " + Value(CurrentThreatRows("Vlandia", 12.345), "Current threat"),
            "The pact banner uses a left-aligned threat line with the same numeric formatting as the skull tooltip");
        check(activePactRows.Where(row => row.PropertyModifier == (int)TooltipProperty.TooltipPropertyFlags.MultiLine)
                .Skip(1).Select(row => row.ValueLabel).SequenceEqual(new[] { "Battania", "Sturgia" }),
            "Each defensive pact member gets its own tooltip row");
        var untrackedPactRows = PactRows(null, "Battania");
        check(untrackedPactRows.Any(row => row.ValueLabel == "Threat is currently unavailable.")
            && untrackedPactRows.Any(row => row.DefinitionLabel == "Member Realms (1)"),
            "Missing threat data still leaves an active pact's roster visible");
        var endedPactRows = PactRows(null);
        check(endedPactRows.Count == 3 && endedPactRows[2].ValueLabel == "This agreement is no longer in force.",
            "A stale banner shows the agreement ended without an empty roster or a false threat value");
        check(localizedIds.Count(id => id == "BC_Overview_DefensiveRoster") == 1,
            "The counted pact roster heading has a unique English localization entry");

        string root = FindRoot();
        var overview = new XmlDocument(); overview.Load(Path.Combine(root, "GUI/Prefabs/KingdomManagement/Diplomacy/BellumDiplomacyOverview.xml"));
        check(overview.SelectNodes("//ScrollablePanel").Count == 1 && overview.SelectSingleNode("//ScrollbarWidget[@SuggestedWidth='8']") != null,
            "All overview sections share one thin scrollbar");
        check(overview.SelectNodes("//GridWidget[@ColumnCount='4']").Count == 2,
            "Both realm columns wrap banners in bounded grids");
        check(overview.SelectSingleNode("//ListPanel[@HeightSizePolicy='Fixed' and @SuggestedHeight='@BodyHeight']") != null,
            "Overview rows have bounded heights so the stretching divider cannot inflate sections");
        check(overview.SelectSingleNode("//ListPanel[@Id='Sections']/ItemTemplate/ListPanel[@MarginBottom='8']") != null,
            "Overview sections retain only a small gap");
        var sectionType = assembly.GetType("BellumCivile.UI.Diplomacy.DiplomacyOverviewSectionVM");
        int Height(int left, int right) => (int)AccessTools.Method(sectionType, "CalculateBodyHeight")
            .Invoke(null, new object[] { left, right });
        check(Height(0, 0) == 32, "Empty relationship sections keep a compact divider");
        check(Height(1, 1) == 132 && Height(4, 0) == 132, "One banner row uses one cell height");
        check(Height(5, 1) == 264 && Height(1, 9) == 396,
            "Relationship row height follows the taller realm column");
        check(overview.SelectSingleNode("/Prefab/Window/Widget[@HeightSizePolicy='StretchToParent' and @MarginBottom='110']") != null,
            "Overview reserves room for diplomatic action buttons");

        var first = Empty<Kingdom>(); first.StringId = "first";
        var second = Empty<Kingdom>(); second.StringId = "second";
        var outsider = Empty<Kingdom>(); outsider.StringId = "outsider";
        var clientBehavior = new ClientKingdomBehavior();
        var clientRecords = new System.Collections.Generic.List<ClientKingdomRecord> {
            new ClientKingdomRecord("second", "first", 0, false, 0)
        };
        AccessTools.Field(typeof(ClientKingdomBehavior), "_clients").SetValue(clientBehavior, clientRecords);
        check(clientBehavior.IsProtectedClientPair(first, second)
            && clientBehavior.IsProtectedClientPair(second, first),
            "Overview alliance exclusion recognizes clientage from both realm perspectives");
        check(!clientBehavior.IsProtectedClientPair(first, outsider)
            && !clientBehavior.IsProtectedClientPair(second, outsider),
            "Overview clientage filter leaves unrelated alliances visible");
        clientRecords.Clear();
        check(!clientBehavior.IsProtectedClientPair(first, second),
            "Former clientage no longer excludes a surviving ordinary alliance");
        var pact = new HostagePactRecord { FirstRealm = first, SecondRealm = second, EndDay = 100, Phase = HostagePactPhase.Active };
        var isCurrent = AccessTools.Method(typeof(HostagePactBehavior), "IsCurrentAgreement");
        bool Current(Kingdom realm, double day) => (bool)isCurrent.Invoke(null, new object[] { pact, realm, day });
        check(Current(first, 99) && Current(second, 99), "Active pact is visible from either realm");
        check(!Current(outsider, 99) && !Current(null, 99), "Unrelated realms cannot list a pact");
        check(!Current(first, 100) && !Current(first, double.NaN) && !Current(first, double.NegativeInfinity),
            "Expired and invalid-date pacts do not appear active");
        foreach (var phase in new[] { HostagePactPhase.Preparing, HostagePactPhase.Resolving, HostagePactPhase.Ended })
        {
            pact.Phase = phase;
            check(!Current(first, 50), "Overview excludes " + phase + " hostage agreements");
        }

        var harmony = new Harmony("bellum.tests.overview");
        try
        {
            foreach (var property in new[] { "Name", "FormalName" })
                harmony.Patch(AccessTools.PropertyGetter(typeof(Kingdom), property), prefix: new HarmonyMethod(typeof(DiplomacyOverviewTests), "RealmName"));
            var war = new WarScoreRecord("first|second", "first", "second", 0, null);
            AccessTools.Field(typeof(WarScoreRecord), "_score").SetValue(war, 18f);
            AccessTools.Field(typeof(WarScoreRecord), "_battleScore").SetValue(war, 12f);
            AccessTools.Field(typeof(WarScoreRecord), "_raidScore").SetValue(war, 6f);
            var builder = AccessTools.Method(assembly.GetType("BellumCivile.UI.Map.WarScoreTooltip"), "Build");
            string[] Values(Kingdom viewing, Kingdom other) => ((IEnumerable)builder.Invoke(null, new object[] { war, viewing, other }))
                .Cast<object>().Select(row => (string)AccessTools.Property(row.GetType(), "ValueLabel").GetValue(row)).ToArray();
            check(Values(first, second).Contains("+18") && Values(second, first).Contains("-18"),
                "Overview war totals reverse with the column realm, not the player's realm");
            check(Values(first, second).Any(v => v.StartsWith("+12 /")) && Values(second, first).Any(v => v.StartsWith("-12 /")),
                "Shared map and overview war components reverse with viewing realm");
            check(!((IEnumerable)builder.Invoke(null, new object[] { null, first, second })).Cast<object>().Any(),
                "Shared war tooltip handles missing record without fabricated score");
        }
        finally { harmony.UnpatchAll(harmony.Id); }

        // No native campaign is needed to exercise tab selection and finalization.
        var vmType = Type.GetType("TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Diplomacy.KingdomDiplomacyVM, TaleWorlds.CampaignSystem.ViewModelCollection", true);
        var vm = (ViewModel)FormatterServices.GetUninitializedObject(vmType);
        var mixinType = assembly.GetType("BellumCivile.ViewModelMixin.KingdomDiplomacyOverviewMixin");
        var mixin = Activator.CreateInstance(mixinType, new object[] { vm });
        bool Selected(string name) => (bool)AccessTools.Property(mixinType, name).GetValue(mixin);
        check(!Selected("BellumFirstThreatVisible") && !Selected("BellumSecondThreatVisible"),
            "Threat icons are hidden when no campaign or tracked realm is available");
        var tracker = new DefensivePactThreatBehavior();
        var adjust = AccessTools.Method(typeof(DefensivePactThreatBehavior), "AdjustThreat");
        adjust.Invoke(tracker, new object[] { "first", 0d, 1d, 10d });
        adjust.Invoke(tracker, new object[] { "second", 0d, 2d, 25d });
        var updateThreat = AccessTools.Method(mixinType, "UpdateThreatHint");
        var leftHint = new BasicTooltipViewModel(); var rightHint = new BasicTooltipViewModel();
        var hintHarmony = new Harmony("bellum.tests.overview.threat");
        try
        {
            hintHarmony.Patch(AccessTools.PropertyGetter(typeof(Kingdom), "Name"),
                prefix: new HarmonyMethod(typeof(DiplomacyOverviewTests), nameof(RealmName)));
            bool Update(Kingdom realm, double day, BasicTooltipViewModel hint) => (bool)updateThreat.Invoke(null, new object[] { realm, tracker, day, hint });
            bool Shows(BasicTooltipViewModel hint, string realm, string value, string weekly)
            {
                var rows = TooltipRows(hint);
                return rows[0].DefinitionLabel == realm && Value(rows, "Current threat") == value && Value(rows, decayLabel) == weekly;
            }
            check(Update(first, 0, leftHint) && Update(second, 0, rightHint)
                && Shows(leftHint, "first", "10", "1") && Shows(rightHint, "second", "25", "2"),
                "Diplomacy reads each selected kingdom's actual threat ledger");
            check(Update(second, 7, leftHint) && Update(first, 7, rightHint)
                && Shows(leftHint, "second", "23", "2") && Shows(rightHint, "first", "9", "1")
                && !Update(null, 7, leftHint),
                "Switching realms refreshes the correct hint and reads lazy threat decay; missing realms are hidden");
        }
        finally { hintHarmony.UnpatchAll(hintHarmony.Id); }
        check(Selected("BellumOverviewSelected") && !Selected("BellumStatsSelected"), "Overview is the initial diplomacy view");
        AccessTools.Method(mixinType, "ExecuteBellumStats").Invoke(mixin, null);
        AccessTools.Method(mixinType, "OnRefresh").Invoke(mixin, null);
        check(!Selected("BellumOverviewSelected") && Selected("BellumStatsSelected"), "Refreshing diplomacy preserves selected Stats mode");
        AccessTools.Method(mixinType, "ExecuteBellumOverview").Invoke(mixin, null);
        check(Selected("BellumOverviewSelected") && !Selected("BellumStatsSelected"), "Overview button restores overview mode");
        AccessTools.Method(mixinType, "OnFinalize").Invoke(mixin, null);
        check(true, "Overview finalizes without a campaign or selected kingdom");
    }

    private static string FindRoot()
    {
        foreach (string start in new[] { Environment.CurrentDirectory, AppDomain.CurrentDomain.BaseDirectory })
            for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "BellumCivile.csproj"))) return dir.FullName;
        throw new InvalidOperationException("Bellum source root not found");
    }
}
