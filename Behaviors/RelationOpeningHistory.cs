using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace BellumCivile.Behaviors
{
    public partial class DynamicRelationBehavior
    {
        // Distinguish a native score imported on first read from real save migrations.
        private const string NativeOpening = "native_opening";
        private const string MigratedOpening = "migrated_opening";

        private void InitializeOpening(DynamicRelationPairKey pair, Hero first, Hero second, int natural, int stored)
        {
            // Native deletes zero entries. In particular, zero is not evidence that a newly
            // hired companion, spouse or relative should have their natural opinion cancelled.
            if (stored == 0) return;

            // A saved personal ledger outlives its last published score (e.g. between jobs).
            // Never import that possibly stale score a second time as personal history.
            if (_personalMemoriesByPair.ContainsKey(pair)) return;

            int known = CalculateUnclampedRelation(first, second, natural, out _);
            int opening = MBMath.ClampInt(stored, -100, 100);
            if (opening != MBMath.ClampInt(known, -100, 100))
                AddOpeningHistory(pair, opening - known, NativeOpening);
        }

        private void ReconcileStoredValue(DynamicRelationPairKey pair, Hero first, Hero second,
            int natural, int published, int stored)
        {
            // Only a discrepancy observed on a read reaches here. Explicit writes are
            // captured separately, even if a genuine event happens to undo an earlier one.
            int projected = CalculateUnclampedRelation(first, second, natural, out _);
            if (stored == MBMath.ClampInt(projected, -100, 100)) return;
            int change = stored - published;
            if (projected == published && RelationMemoryService.CurrentDescriptor == null
                && _personalMemoriesByPair.TryGetValue(pair, out var memories))
            {
                var imported = memories.Find(m => m.SourceId == RelationMemorySources.PriorPersonalHistory
                    && m.EventId == NativeOpening && m.GetCurrentValue(CurrentDay) == -change);
                if (imported != null)
                {
                    RemoveOpeningRecord(imported);
                    if (BellumCivileDebug.ShowInGameMessages)
                        BellumCivileLogger.Log($"Relation opening reset; pair={pair.ToSerializedKey()}; published={published}; stored={stored}.");
                    return;
                }
            }

            AddMemoryForChange(first, second, change, RelationMemoryService.BuildFallbackDescriptor(change));
        }

        private void RemoveOpeningRecord(RelationMemoryRecord record)
        {
            RemoveMemoryFromIndex(record);
            _relationMemories.Remove(record);
        }

        // Old saves did not record the provenance of opening scores. These patterns
        // are diagnostic candidates only, never grounds for an automatic bulk edit.
        private static RelationMemoryRecord[] FindOpeningConflict(List<RelationMemoryRecord> personal, int natural,
            bool household, float day)
        {
            var openings = personal.Where(m => m.GetCurrentValue(day) != 0
                && (m.SourceId == RelationMemorySources.PriorHistory || m.SourceId == RelationMemorySources.PriorPersonalHistory))
                .ToList();
            if (openings.Count != 1) return null;
            var opening = openings[0];
            if (opening.EventId.Length != 0 || opening.ContextText.Length != 0) return null;

            if (opening.SourceId == RelationMemorySources.PriorPersonalHistory)
            {
                if (!household || opening.Value != -natural || personal.Any(m => m.StartDay < opening.StartDay))
                    return null;
                return new[] { opening };
            }

            string opposite = opening.Value > 0 ? RelationMemorySources.RecentGrievance : RelationMemorySources.RecentFavor;
            var matches = personal.Where(m => m.SourceId == opposite && m.Value == -opening.Value
                && m.GetCurrentValue(day) != 0 && m.StartDay == opening.StartDay
                && m.EventId.Length == 0 && m.ContextText.Length == 0 && m.LegacyWeeklyDecay == 0).ToList();
            return matches.Count == 1 ? new[] { opening, matches[0] } : null;
        }

        internal string RepairRelationHistory(Hero first, Hero second, bool confirm)
        {
            if (!IsCampaignThread || !ManagesPair(first, second))
                return "Relationship memory is not active for this pair.";
            var pair = new DynamicRelationPairKey(first, second);
            if (!_personalMemoriesByPair.TryGetValue(pair, out var records))
                return "No personal history to repair.";
            int natural = GetNaturalRelationRaw(pair, first, second);
            var suspects = FindOpeningConflict(records, natural,
                IsPersonalOnlyPair(first, second) || PersonalKinshipHelper.GetBonus(first, second) > 0, CurrentDay);
            if (suspects == null) return "No matching opening pattern found. No memories changed.";
            int total = CalculateUnclampedRelation(first, second, natural, out _);
            int before = MBMath.ClampInt(total, -100, 100);
            int after = MBMath.ClampInt(total - suspects.Sum(m => m.GetCurrentValue(CurrentDay)), -100, 100);
            string details = $"{pair.ToSerializedKey()}: {before} -> {after}; " + string.Join(", ", suspects.Select(m =>
                $"{m.SourceId} {FormatSigned(m.GetCurrentValue(CurrentDay))} (original {FormatSigned(m.Value)}, day {m.StartDay:0.###})"));
            if (!confirm)
                return $"Possible opening conflict: {details}. No changes. Only if incorrect, repeat with 'confirm' before the first name.";
            if (!_runtimeMaterializedPairValues.TryGetValue(pair, out int published) || GetRawRelation(first, second) != published)
                return "The stored relation has changed. Check the relation breakdown and preview again.";

            foreach (var suspect in suspects) RemoveOpeningRecord(suspect);
            RestoreMaterializedRelation(first, second);
            BellumCivileLogger.Log("Removed player-confirmed relation history: " + details);
            return "Removed " + details;
        }
    }
}
