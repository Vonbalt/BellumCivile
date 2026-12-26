using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using BellumCivile;
using BellumCivile.Behaviors;
using HarmonyLib;
using TaleWorlds.CampaignSystem;

internal static class TitleCycleTests
{
    // Fail the regression instead of hanging the test process if the old loop returns.
    private sealed class LookupLimit : IEqualityComparer<string>
    {
        public int Remaining = int.MaxValue;
        public bool Equals(string x, string y) => x == y;
        public int GetHashCode(string id)
        {
            if (--Remaining < 0) throw new InvalidOperationException("Unbounded title lookup");
            return id.GetHashCode();
        }
    }

    private sealed class Save : IDataStore
    {
        public bool IsLoading => true;
        public bool IsSaving => false;
        public int Version = 2;
        public Dictionary<string, FeudalTitleRecord> Titles = new Dictionary<string, FeudalTitleRecord>();
        public readonly List<FeudalClaimRecord> Claims = new List<FeudalClaimRecord>();
        public bool SyncData<T>(string key, ref T value)
        {
            switch (key)
            {
                case "BellumCivile_FeudalTitles": value = (T)(object)Titles; break;
                case "BellumCivile_FeudalClaims": value = (T)(object)Claims; break;
                case "BellumCivile_FeudalHierarchySchemaVersion": value = (T)(object)Version; break;
                default: return false;
            }
            return true;
        }
    }

    internal static void Run(Action<bool, string> check)
    {
        const string id = "bc_title_barony_castle_hun_silys";
        const string realm = "hunnic_kingdom_indep_clan_hunnic_5";
        var silys = new FeudalTitleRecord(id, "Silys", FeudalTitleType.Barony, "clan_hunnic_5", "",
            id, "castle_hun_silys", realm, 44910.38f, 46095.34f);
        check(silys.ParentTitleId == "" && silys.DeFactoParentTitleId == "", "New barony cannot be its own parent");
        var legal = AccessTools.Field(typeof(FeudalTitleRecord), "_parentTitleId");
        legal.SetValue(silys, id);
        var limit = new LookupLimit();
        var save = new Save { Titles = new Dictionary<string, FeudalTitleRecord>(limit) { [id] = silys } };
        var behavior = new FeudalTitleBehavior();
        AccessTools.Field(typeof(FeudalTitleBehavior), "_titlesById").SetValue(behavior, save.Titles);
        var candidate = (Clan)FormatterServices.GetUninitializedObject(typeof(Clan));
        candidate.StringId = "inaunxis";
        var score = AccessTools.Method(typeof(FiefNominationHelper), "GetParentClaimBaseScore");
        float ParentScore()
        {
            limit.Remaining = 8;
            var args = new object[] { behavior, candidate, silys, new FiefLegalClaimScore() };
            float value = (float)score.Invoke(null, args);
            limit.Remaining = int.MaxValue;
            return value;
        }
        check(ParentScore() == 0, "Silys self-link cannot trap an unclaimed fief nomination before load repair");

        FeudalTitleRecord Title(string key, FeudalTitleType type, string parent = "") =>
            new FeudalTitleRecord(key, key, type, "owner", "occupier", parent, "", realm, 0, 0);
        var county = save.Titles["county"] = Title("county", FeudalTitleType.County, "duchy");
        var duchy = save.Titles["duchy"] = Title("duchy", FeudalTitleType.Duchy, "county");
        duchy.SetDeFactoParentTitle("");
        legal.SetValue(silys, county.TitleId);
        check(ParentScore() == 0, "A loop above the barony cannot trap a nomination either");
        duchy.SetDeJureHolder(candidate.StringId);
        check(ParentScore() == BellumCivileConstants.FiefClaimDeJureBonus * BellumCivileConstants.FiefClaimParentTitleMultiplier,
            "Valid ancestral rights still score before a damaged link");
        legal.SetValue(silys, id);
        var other = save.Titles["other"] = Title("other", FeudalTitleType.Barony, "duchy");
        county.SetDeFactoParentTitle("other");
        other.SetDeFactoParentTitle("county");
        var claim = new FeudalClaimRecord("claim", candidate.StringId, id, FeudalClaimStrength.Weak,
            "test", "", "", 0, -1);
        save.Claims.Add(claim);
        behavior.SyncData(save);
        check(silys.ParentTitleId == "" && silys.DeFactoParentTitleId == "" && behavior.GetChildTitles(silys).Count == 0,
            "Save load removes the self-link before building child indexes");
        check(silys.DeJureHolderClanId == "clan_hunnic_5" && silys.DeFactoHolderClanId == "" &&
            silys.AssociatedKingdomId == realm && silys.IsActive && behavior.HasActiveClaim(candidate, silys, FeudalClaimStrength.Weak),
            "Repair preserves Silys, its owner, realm and active claim");
        check(duchy.ParentTitleId == "" && county.ParentTitleId == "duchy" && other.ParentTitleId == "duchy" &&
            behavior.GetChildTitles(duchy).Count == 2, "Only the highest legal title in the loop loses its bad link");
        check(county.DeFactoParentTitleId == "" && behavior.GetChildTitles(county, FeudalHierarchyMode.DeFacto).Single() == other,
            "Political loops are repaired separately from legal loops");
        behavior.SyncData(save);
        check(duchy.ParentTitleId == "" && other.ParentTitleId == "duchy" && other.DeFactoParentTitleId == "county",
            "A second load leaves repaired and independently valid links alone");

        silys.SetParentTitle("duchy");
        silys.SetParentTitle(id);
        duchy.SetParentTitle(id);
        county.SetDeFactoParentTitle("duchy");
        county.SetDeFactoParentTitle("other");
        check(silys.ParentTitleId == "duchy" && duchy.ParentTitleId == "" && county.DeFactoParentTitleId == "duchy",
            "Live edits reject self and multi-title loops without clearing valid parents");
        check(ParentScore() > 0, "A barony directly under a duchy still qualifies for the parent bonus");

        var register = AccessTools.Method(typeof(FeudalTitleBehavior), "RegisterTitle");
        var first = Title("first", FeudalTitleType.Barony, "second");
        var second = Title("second", FeudalTitleType.County, "first");
        register.Invoke(behavior, new object[] { first });
        register.Invoke(behavior, new object[] { second });
        second.SetParentTitle("first");
        check(first.ParentTitleId == "second" && second.ParentTitleId == "" && second.DeFactoParentTitleId == "",
            "Registering a forward reference cannot complete a loop");

        var legacy = new Save { Version = 1 };
        var old = legacy.Titles["old"] = Title("old", FeudalTitleType.Barony);
        legal.SetValue(old, "old");
        new FeudalTitleBehavior().SyncData(legacy);
        check(old.ParentTitleId == "" && old.DeFactoParentTitleId == "", "Legacy migration does not copy a bad legal link");
    }
}
