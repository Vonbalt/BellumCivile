using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using TaleWorlds.Localization;
using TaleWorlds.ModuleManager;

namespace BellumCivile
{
    internal sealed class BellumWorldProfile
    {
        internal const string HierarchyFile = "bellum_feudal_titles_patch.xml";
        internal const string RealmNamesFile = "bellum_realm_names.xml";
        internal const string SuccessionFile = "succession_config.xml";
        internal const string HeroNamesFile = "bellum_hero_names.xml";
        internal const string SaveKey = "BellumCivile.WorldProfile";
        private const string DadgModule = "DellarteDellaGuerra";
        private const string DadgPatch = "DadgBellumPatch";

        internal static BellumWorldProfile Current { get; private set; } = new BellumWorldProfile();

        private readonly Dictionary<string, XmlDocument> _data = new Dictionary<string, XmlDocument>();
        private readonly Dictionary<string, (string Original, string Name)> _heroNames =
            new Dictionary<string, (string, string)>(StringComparer.Ordinal);
        private readonly List<OpeningCivilWar> _openingCivilWars = new List<OpeningCivilWar>();
        private readonly List<(string Kingdom, string Title, string Ruler, string LegalKingdom)> _startingIndependentRealms =
            new List<(string, string, string, string)>();
        private readonly List<(string Clan, string Title, FeudalClaimStrength Strength)> _startingClaims =
            new List<(string, string, FeudalClaimStrength)>();
        internal IReadOnlyList<(string Clan, string Title, FeudalClaimStrength Strength)> StartingClaims => _startingClaims;
        internal string LandedHeroNameFormat { get; private set; }
        internal (string NameFormat, string RulerTitle, string FemaleRulerTitle) IndependentRealmNaming { get; private set; }

        internal sealed class OpeningCivilWar
        {
            internal OpeningCivilWar(string crown, string rebels, string leader, FactionType type)
            {
                CrownId = crown;
                RebelId = rebels;
                LeaderId = leader;
                Type = type;
            }

            internal string CrownId { get; }
            internal string RebelId { get; }
            internal string LeaderId { get; }
            internal FactionType Type { get; }
        }

        internal string Id { get; private set; }
        internal string Error { get; private set; }
        internal bool IsActive => Id != null;
        internal bool IsExclusive => IsActive || Error != null;
        internal IReadOnlyList<OpeningCivilWar> OpeningCivilWars => _openingCivilWars;
        internal IReadOnlyList<(string Kingdom, string Title, string Ruler, string LegalKingdom)> StartingIndependentRealms =>
            _startingIndependentRealms;
        internal bool IsConfiguredOpeningSide(string id) =>
            _openingCivilWars.Count != 0 && _openingCivilWars.Any(war => war.RebelId == id);

        internal XmlDocument GetDocument(string file) => _data.TryGetValue(file, out XmlDocument document)
            ? document : null;

        internal string ResolveHeroName(string id, string original) =>
            id != null && _heroNames.TryGetValue(id, out var entry)
                && string.Equals(entry.Original, original, StringComparison.Ordinal) ? entry.Name : original;

        internal static void Initialize()
        {
            Current = Select(ModuleHelper.GetActiveModules()
                .Where(module => module != null)
                .Select(module => (module.Id, module.FolderPath)), IsDadgResetInstalled);
            if (Current.IsActive)
                BellumCivileLogger.Log($"Using exclusive world profile '{Current.Id}'.");
            else if (Current.Error != null)
                BellumCivileLogger.Log($"Bellum world profile rejected: {Current.Error}");
        }

        internal static BellumWorldProfile Select(IEnumerable<(string Id, string Folder)> modules, Func<bool> dadgResetInstalled)
        {
            var active = modules.ToList();
            bool dadg = active.Any(module => module.Id == DadgModule);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var candidates = new List<(string Id, string Data, XmlDocument Document)>();
            foreach (var module in active)
            {
                if (string.IsNullOrWhiteSpace(module.Folder)) continue;
                string data = Path.Combine(module.Folder, "ModuleData");
                string path = Path.GetFullPath(Path.Combine(data, HierarchyFile));
                if (!File.Exists(path) || !seen.Add(path)) continue;
                XmlDocument document;
                try
                {
                    document = ReadXml(path);
                }
                catch (Exception ex) when (ex is XmlException || ex is IOException || ex is UnauthorizedAccessException)
                {
                    if (module.Id == DadgPatch)
                        return Reject($"Cannot read '{path}': {ex.Message}");
                    // Keep ordinary patch error handling in the legacy loader.
                    continue;
                }

                string marker = document.DocumentElement?.GetAttribute("overhaul_mod").Trim();
                if (string.IsNullOrEmpty(marker) || string.Equals(marker, "no", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!string.Equals(marker, "yes", StringComparison.OrdinalIgnoreCase))
                    return Reject($"'{path}' must use overhaul_mod=\"yes\" or \"no\".");
                candidates.Add((module.Id, data, document));
            }

            if (candidates.Count > 1) return Reject("More than one enabled module declares an exclusive world profile.");
            if (dadg && !active.Any(module => module.Id == DadgPatch))
                return Reject(new TextObject("{=BC_DadgPatchMissing}Enable the DADG Bellum Patch after DADG and Bellum Civile, then restart the game.").ToString());
            if (candidates.Count == 0) return dadg ? Reject(DadgStartupError(active)) : new BellumWorldProfile();

            var candidate = candidates[0];
            XmlElement root = candidate.Document.DocumentElement;
            string id = root.GetAttribute("profileId").Trim();
            string target = root.GetAttribute("targetModule").Trim();
            if (root.Name != "BellumFeudalTitles" || id.Length == 0 || target.Length == 0)
                return Reject("An exclusive profile needs a BellumFeudalTitles root, profileId and targetModule.");
            if (!active.Any(module => module.Id == target))
                return Reject($"World profile '{id}' requires active module '{target}'.");
            if (dadg && (target != DadgModule || candidate.Id != DadgPatch || !dadgResetInstalled()))
                return Reject(DadgStartupError(active));

            var profile = new BellumWorldProfile { Id = id, LandedHeroNameFormat = root.GetAttribute("landedHeroNameFormat") };
            profile._data.Add(HierarchyFile, candidate.Document);
            try
            {
                profile.ReadOpeningCivilWars(root);
                profile.ReadStartingIndependentRealms(root);
                profile.ReadStartingClaims(root);
                profile.ReadIndependentRealmNaming(root);
                profile.AddDocument(candidate.Data, RealmNamesFile, "RealmNames");
                profile.AddDocument(candidate.Data, SuccessionFile, "SuccessionConfig");
                profile.AddDocument(candidate.Data, HeroNamesFile, "HeroNames");
                foreach (XmlElement hero in profile.GetDocument(HeroNamesFile).SelectNodes("/HeroNames/Hero"))
                {
                    string heroId = hero.GetAttribute("id");
                    string original = hero.GetAttribute("nativeName");
                    string name = hero.GetAttribute("name");
                    if (string.IsNullOrWhiteSpace(heroId) || string.IsNullOrWhiteSpace(original)
                        || string.IsNullOrWhiteSpace(name) || profile._heroNames.ContainsKey(heroId))
                        return Reject($"Invalid or duplicate hero name entry '{heroId}' in world profile '{id}'.");
                    profile._heroNames.Add(heroId, (original, name));
                }
            }
            catch (Exception ex) when (ex is XmlException || ex is IOException || ex is UnauthorizedAccessException)
            {
                return Reject($"World profile '{id}': {ex.Message}");
            }

            return profile;
        }

        private void ReadIndependentRealmNaming(XmlElement root)
        {
            var entries = root.SelectNodes("IndependentRealmNaming");
            if (entries.Count == 0) return;
            var entry = (XmlElement)entries[0];
            string format = entry.GetAttribute("nameFormat").Trim();
            string title = entry.GetAttribute("rulerTitle").Trim();
            string femaleTitle = entry.GetAttribute("femaleRulerTitle").Trim();
            if (entries.Count != 1 || !format.Contains("{CLAN_NAME}") || title.Length == 0)
                throw new XmlException("IndependentRealmNaming requires one entry with a nameFormat containing {CLAN_NAME} and a rulerTitle.");
            IndependentRealmNaming = (format, title, femaleTitle.Length > 0 ? femaleTitle : title);
        }

        private void ReadOpeningCivilWars(XmlElement root)
        {
            var involvedRealms = new HashSet<string>(StringComparer.Ordinal);
            foreach (XmlElement node in root.SelectNodes("StartingCivilWar"))
            {
                string crown = node.GetAttribute("crown").Trim();
                string rebels = node.GetAttribute("rebels").Trim();
                string leader = node.GetAttribute("leader").Trim();
                string typeName = node.GetAttribute("type").Trim();
                if (crown.Length == 0 || rebels.Length == 0 || leader.Length == 0
                    || !Enum.TryParse(typeName, false, out FactionType type) || type.ToString() != typeName
                    || (type != FactionType.InstallRuler && type != FactionType.Independence)
                    || !involvedRealms.Add(crown) || !involvedRealms.Add(rebels))
                    throw new XmlException("StartingCivilWar requires distinct crown/rebel realms, a rebel ruling clan, and type InstallRuler or Independence. A realm may appear only once.");

                foreach (XmlElement title in root.SelectNodes("Title"))
                {
                    if (Enum.TryParse(title.GetAttribute("type"), true, out FeudalTitleType tier)
                        && tier >= FeudalTitleType.Kingdom
                        && (title.GetAttribute("kingdom").Trim() == rebels
                            || title.GetAttribute("id").Trim() == "bc_title_kingdom_" + rebels))
                        throw new XmlException($"Starting civil war side '{rebels}' must not define its own sovereign title.");
                }

                _openingCivilWars.Add(new OpeningCivilWar(crown, rebels, leader, type));
            }
        }

        private void ReadStartingIndependentRealms(XmlElement root)
        {
            var realms = new HashSet<string>(StringComparer.Ordinal);
            var sources = new HashSet<string>(StringComparer.Ordinal);
            foreach (XmlElement node in root.SelectNodes("StartingIndependentRealm"))
            {
                string kingdom = node.GetAttribute("kingdom").Trim();
                string sourceId = node.GetAttribute("title").Trim();
                var titles = root.SelectNodes("Title").Cast<XmlElement>();
                var matches = titles.Where(title => title.GetAttribute("id").Trim() == sourceId).ToArray();
                var source = matches.Length == 1 ? matches[0] : null;
                string legalKingdom = source?.GetAttribute("kingdom").Trim() ?? string.Empty;
                string ruler = source?.GetAttribute("deJureClan").Trim() ?? string.Empty;
                string possessor = source?.GetAttribute("deFactoClan").Trim() ?? string.Empty;
                string tier = source?.GetAttribute("type").Trim();
                if (kingdom.Length == 0 || sourceId.Length == 0 || legalKingdom.Length == 0 || legalKingdom == kingdom
                    || (tier != "County" && tier != "Duchy") || ruler.Length == 0 || (possessor.Length > 0 && possessor != ruler)
                    || !realms.Add(kingdom) || !sources.Add(sourceId) || IsConfiguredOpeningSide(kingdom)
                    || titles.Any(title => title.GetAttribute("id").Trim() == "bc_title_kingdom_" + kingdom
                        || (title.GetAttribute("kingdom").Trim() == kingdom
                            && Enum.TryParse(title.GetAttribute("type"), true, out FeudalTitleType rank) && rank >= FeudalTitleType.Kingdom)))
                {
                    throw new XmlException("StartingIndependentRealm requires a unique realm without its own Crown or opening rebel side, and a unique county or duchy held by its ruler and legally under another realm.");
                }

                _startingIndependentRealms.Add((kingdom, sourceId, ruler, legalKingdom));
            }
        }

        private void ReadStartingClaims(XmlElement root)
        {
            var seen = new HashSet<(string, string)>();
            foreach (XmlElement node in root.SelectNodes("StartingClaim"))
            {
                string clan = node.GetAttribute("clan").Trim();
                string title = node.GetAttribute("title").Trim();
                string settlement = node.GetAttribute("settlement").Trim();
                string value = node.GetAttribute("strength").Trim();
                if ((title.Length == 0) == (settlement.Length == 0)
                    || clan.Length == 0 || (value != "Weak" && value != "Strong"))
                    throw new XmlException("StartingClaim requires a clan, one title or settlement, and strength Weak or Strong.");
                string target = title.Length != 0 ? title : "bc_title_barony_" + settlement;
                if (!seen.Add((clan, target)))
                    throw new XmlException($"Duplicate starting claim: {clan} -> {target}.");
                _startingClaims.Add((clan, target, value == "Strong" ? FeudalClaimStrength.Strong : FeudalClaimStrength.Weak));
            }
        }

        private void AddDocument(string folder, string file, string root)
        {
            XmlDocument document = ReadXml(Path.Combine(folder, file));
            if (document.DocumentElement?.Name != root)
                throw new XmlException($"'{file}' must have a '{root}' root.");
            _data.Add(file, document);
        }

        private static XmlDocument ReadXml(string path)
        {
            var document = new XmlDocument { XmlResolver = null };
            document.Load(path);
            return document;
        }

        private static BellumWorldProfile Reject(string error) => new BellumWorldProfile { Error = error };

        private static Type DadgResetType() => AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(candidate => candidate.GetName().Name == DadgPatch)?.GetType(DadgPatch + ".PoliticalReset");

        private static string DadgStartupError(List<(string Id, string Folder)> active)
        {
            // Read the patch's own requirement only on failure, including for older patch versions.
            string Version(string moduleId, string xpath)
            {
                string folder = active.First(module => module.Id == moduleId).Folder;
                if (string.IsNullOrWhiteSpace(folder)) return null;
                string path = Path.Combine(folder, "SubModule.xml");
                return File.Exists(path) ? ReadXml(path).SelectSingleNode(xpath)?.Value?.Trim() : null;
            }
            try
            {
                string found = Version(DadgModule, "/Module/Version/@value");
                string expected = Version(DadgPatch, $"/Module/DependedModules/DependedModule[@Id='{DadgModule}']/@DependentVersion");
                if (!string.IsNullOrEmpty(found) && !string.IsNullOrEmpty(expected)
                    && !string.Equals(found, expected, StringComparison.OrdinalIgnoreCase))
                    return new TextObject("{=BC_DadgPatchVersion}You have DADG {FOUND}, but this patch requires DADG {EXPECTED}. Install the matching DADG Bellum Patch and restart the game.")
                        .SetTextVariable("FOUND", found).SetTextVariable("EXPECTED", expected).ToString();
                if (DadgResetType()?.GetProperty("BuildMismatch")?.GetValue(null) is true)
                    return new TextObject("{=BC_DadgPatchBuild}Your DADG files do not match this DADG Bellum Patch. Reinstall matching versions and restart the game.").ToString();
            }
            catch (Exception ex)
            {
                BellumCivileLogger.Log($"Cannot check DADG compatibility: {ex.Message}");
            }
            return new TextObject("{=BC_DadgPatchFailed}The DADG Bellum Patch could not start. Check that it matches your DADG version and loads after both mods, then restart the game.").ToString();
        }

        private static bool IsDadgResetInstalled()
        {
            try
            {
                return DadgResetType()?.GetProperty("IsInstalled")?.GetValue(null) is true;
            }
            catch (Exception ex)
            {
                BellumCivileLogger.Log($"Cannot read DADG Political Reset status: {ex.Message}");
                return false;
            }
        }
    }
}
