using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TaleWorlds.Localization;

namespace BellumCivile
{
    // Only recorded components are treated as compounds or territorial suffixes.
    internal static class CadetClanNameBuilder
    {
        private static readonly string[] PrefixFormats = {
            "{=BC_CadetName_Vlandia}dey {ROOT_NAME}",
            "{=BC_CadetName_Battania}fen {ROOT_NAME}",
            "{=BC_CadetName_Aserai}Banu {ROOT_NAME}" };
        private static readonly string[] NativePrefixes = { "dey", "fen", "Banu" };
        private const string Marker = "BCNAMEROOTMARKER";

        internal static CadetNameRecord Territorial(IEnumerable<TextObject> roots, CadetNameRecord family, HashSet<string> occupied)
        {
            family = family ?? TerritorialFamily(null, null);
            CadetNameRecord first = null;
            foreach (var name in roots ?? Enumerable.Empty<TextObject>())
            {
                var root = CleanSettlementName(name);
                if (string.IsNullOrWhiteSpace(root?.ToString())) continue;
                var candidate = Create(family.PrimaryName, family.PrimaryRoot, OtherRoots(family), root);
                if (first == null) first = candidate;
                if (!occupied.Contains(Normalize(candidate.Name.ToString()))) return candidate;
            }
            return MakeUnique(first ?? family, occupied);
        }

        internal static CadetNameRecord TerritorialFamily(TextObject currentName, CadetNameRecord known)
        {
            if (MatchesSavedName(currentName, known))
                return Create(known.PrimaryName, known.PrimaryRoot, OtherRoots(known));

            TextObject name = CleanName(currentName) ?? new TextObject("{=BC_CadetName_Generic}Cadet Branch");
            return Create(name, name, null);
        }

        internal static CadetNameRecord Family(TextObject currentName, CadetNameRecord known)
        {
            if (MatchesSavedName(currentName, known))
            {
                // The preserved family name can still have a prefix that is omitted when
                // this house is the second member of a dynastic compound.
                if (known.SecondaryRoot == null && (known.Territory != null
                    || SameName(known.PrimaryName.ToString(), known.PrimaryRoot.ToString())))
                    return Family(known.PrimaryName, null);
                return Create(known.PrimaryName, known.PrimaryRoot, OtherRoots(known));
            }

            TextObject intact = CleanName(currentName);
            if (intact == null) return TerritorialFamily(null, null);
            string name = intact.ToString();
            var prefixes = GetPrefixes();
            int style = FindPrefix(name, prefixes, out _);
            if (style >= 0)
            {
                string root = StripPrefixes(name, prefixes);
                var rootText = Literal(root);
                return Create(Format(PrefixFormats[style], "ROOT_NAME", rootText), rootText, null);
            }
            return Create(intact, intact, null);
        }

        private static bool MatchesSavedName(TextObject currentName, CadetNameRecord known) =>
            known?.PrimaryName != null && known.PrimaryRoot != null && known.Name != null
            && SameName(known.Name.ToString(), currentName?.ToString());

        internal static CadetNameRecord Dynastic(CadetNameRecord dynasty, CadetNameRecord marital)
        {
            if (dynasty == null) return marital == null ? Family(null, null) : Create(marital.PrimaryName, marital.PrimaryRoot, OtherRoots(marital));
            var incoming = marital == null ? Enumerable.Empty<TextObject>()
                : new[] { marital.PrimaryRoot }.Concat(OtherRoots(marital));
            return Create(dynasty.PrimaryName, dynasty.PrimaryRoot, OtherRoots(dynasty).Concat(incoming));
        }

        internal static CadetNameRecord MakeUnique(CadetNameRecord basis, HashSet<string> occupied)
        {
            var result = Create(basis.PrimaryName, basis.PrimaryRoot, OtherRoots(basis), basis.Territory);
            TextObject baseName = result.Name;
            int number = Math.Max(1, basis.Number);
            do
            {
                result.Number = number;
                result.Name = number == 1 ? baseName : Format("{=BC_CadetName_Numbered}{BASE_NAME} {NUMBER}",
                    "BASE_NAME", baseName, "NUMBER", Literal(ToRoman(number)));
                number++;
            } while (occupied.Contains(Normalize(result.Name.ToString())));
            return result;
        }

        private static IEnumerable<TextObject> OtherRoots(CadetNameRecord name) => new[] { name.SecondaryRoot }
            .Concat(name.AdditionalRoots ?? Enumerable.Empty<TextObject>());

        private static CadetNameRecord Create(TextObject primary, TextObject root, IEnumerable<TextObject> otherRoots,
            TextObject territory = null)
        {
            var result = new CadetNameRecord { PrimaryName = primary.CopyTextObject(), PrimaryRoot = root.CopyTextObject() };
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Normalize(root.ToString()) };
            result.Name = result.PrimaryName.CopyTextObject();
            foreach (var candidate in otherRoots ?? Enumerable.Empty<TextObject>())
            {
                string key = Normalize(candidate?.ToString());
                if (key.Length == 0 || !seen.Add(key)) continue;
                TextObject component = candidate.CopyTextObject();
                if (result.SecondaryRoot == null) result.SecondaryRoot = component;
                else
                {
                    if (result.AdditionalRoots == null) result.AdditionalRoots = new List<TextObject>();
                    result.AdditionalRoots.Add(component);
                }
                var combined = new TextObject("{=BC_DynasticHeiress_CadetName}{DYNASTY_NAME}-{BRANCH_NAME}");
                combined.SetTextVariable("DYNASTY_NAME", result.Name);
                combined.SetTextVariable("BRANCH_NAME", component);
                result.Name = combined;
            }
            if (territory != null)
            {
                result.Territory = territory.CopyTextObject();
                result.Name = Format("{=BC_CadetName_Territorial}{HOUSE_NAME} of {SETTLEMENT_NAME}",
                    "HOUSE_NAME", result.Name, "SETTLEMENT_NAME", result.Territory);
            }
            return result;
        }

        internal static TextObject CleanSettlementName(TextObject name)
        {
            string value = Clean(name?.ToString());
            // Some maps decorate settlement labels with matching middle dots.
            if (value.Length > 2 && value[0] == '\u00b7' && value[value.Length - 1] == '\u00b7')
                value = value.Substring(1, value.Length - 2).Trim();
            if (value.Length == 0) return null;
            string localized = Format("{=BC_CadetName_CastlePattern}{ROOT_NAME} Castle", "ROOT_NAME", Literal(Marker)).ToString();
            foreach (string pattern in new[] { localized, Marker + " Castle" }.Distinct())
            {
                int index = pattern.IndexOf(Marker, StringComparison.Ordinal);
                if (index < 0 || pattern.IndexOf(Marker, index + Marker.Length, StringComparison.Ordinal) >= 0) continue;
                string before = pattern.Substring(0, index), after = pattern.Substring(index + Marker.Length);
                if (before.Length + after.Length == 0 || value.Length <= before.Length + after.Length) continue;
                if (value.StartsWith(before, StringComparison.OrdinalIgnoreCase) && value.EndsWith(after, StringComparison.OrdinalIgnoreCase))
                    return Literal(value.Substring(before.Length, value.Length - before.Length - after.Length).Trim());
            }
            return value == name.ToString() ? name.CopyTextObject() : Literal(value);
        }

        private static List<Tuple<string, int>> GetPrefixes()
        {
            var result = new List<Tuple<string, int>>();
            for (int i = 0; i < PrefixFormats.Length; i++)
            {
                result.Add(Tuple.Create(NativePrefixes[i], i));
                string rendered = Format(PrefixFormats[i], "ROOT_NAME", Literal(Marker)).ToString();
                if (rendered.EndsWith(Marker, StringComparison.Ordinal))
                {
                    string prefix = rendered.Substring(0, rendered.Length - Marker.Length).Trim();
                    if (prefix.Length > 0) result.Add(Tuple.Create(prefix, i));
                }
            }
            return result.OrderByDescending(p => p.Item1.Length).ToList();
        }

        private static int FindPrefix(string name, List<Tuple<string, int>> prefixes, out string prefix)
        {
            foreach (var entry in prefixes)
                // A localized prefix that already ends in punctuation (such as a middle dot) needs no space after it.
                if (name.Length > entry.Item1.Length && name.StartsWith(entry.Item1, StringComparison.OrdinalIgnoreCase)
                    && (char.IsWhiteSpace(name[entry.Item1.Length]) || !char.IsLetterOrDigit(entry.Item1[entry.Item1.Length - 1])))
                { prefix = entry.Item1; return entry.Item2; }
            prefix = null;
            return -1;
        }

        private static string StripPrefixes(string name, List<Tuple<string, int>> prefixes)
        {
            while (FindPrefix(name, prefixes, out string prefix) >= 0)
                name = name.Substring(prefix.Length).Trim();
            return name;
        }

        internal static string Normalize(string name) => Clean(name).Normalize(NormalizationForm.FormC);
        private static bool SameName(string first, string second) => string.Equals(Normalize(first), Normalize(second), StringComparison.OrdinalIgnoreCase);
        private static string Clean(string name) => string.IsNullOrWhiteSpace(name) ? string.Empty
            : string.Join(" ", name.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
        private static TextObject CleanName(TextObject name)
        {
            string original = name?.ToString();
            string cleaned = Clean(original);
            return cleaned.Length == 0 ? null : cleaned == original ? name : Literal(cleaned);
        }
        private static TextObject Literal(string value) => new TextObject("{=!}" + value);
        private static TextObject Format(string format, string key, TextObject value, string otherKey = null, TextObject other = null)
        {
            var text = new TextObject(format);
            text.SetTextVariable(key, value.CopyTextObject());
            if (otherKey != null) text.SetTextVariable(otherKey, other.CopyTextObject());
            return text;
        }

        internal static string ToRoman(int number)
        {
            if (number < 1) throw new ArgumentOutOfRangeException(nameof(number));
            int[] values = { 1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1 };
            string[] symbols = { "M", "CM", "D", "CD", "C", "XC", "L", "XL", "X", "IX", "V", "IV", "I" };
            var result = new StringBuilder();
            for (int i = 0; i < values.Length; i++)
                while (number >= values[i]) { result.Append(symbols[i]); number -= values[i]; }
            return result.ToString();
        }
    }
}
