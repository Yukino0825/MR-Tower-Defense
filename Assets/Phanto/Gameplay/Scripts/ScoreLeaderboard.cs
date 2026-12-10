using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Phantom
{
    internal sealed class ScoreLeaderboard
    {
        internal const int Capacity = 10;
        private const int FormatVersion = 1;
        private const string KeyPrefix = "PHANTO_POINTS_LEADERBOARD_";

        internal enum SaveStatus { Ranked, BelowCutoff, Ineligible, Unavailable }

        internal readonly struct Entry
        {
            internal readonly Guid MatchId;
            internal readonly int TotalScore;
            internal readonly bool IsVictory;
            internal readonly int CompletedWaves;
            internal readonly int TotalWaves;
            internal readonly float RemainingHP;
            internal readonly float MaxHP;
            internal readonly long CompletedUtcTicks;

            internal Entry(Guid matchId, int score, bool victory, int waves, int totalWaves,
                float remainingHP, float maxHP, long completedUtcTicks)
            {
                MatchId = matchId;
                TotalScore = score;
                IsVictory = victory;
                CompletedWaves = waves;
                TotalWaves = totalWaves;
                RemainingHP = remainingHP;
                MaxHP = maxHP;
                CompletedUtcTicks = completedUtcTicks;
            }

            internal bool IsValid => MatchId != Guid.Empty && TotalScore >= 0 && TotalWaves > 0 &&
                CompletedWaves >= 0 && CompletedWaves <= TotalWaves &&
                float.IsFinite(MaxHP) && MaxHP > 0f && float.IsFinite(RemainingHP) &&
                RemainingHP >= 0f && RemainingHP <= MaxHP &&
                (IsVictory ? CompletedWaves == TotalWaves && RemainingHP > 0f :
                    CompletedWaves < TotalWaves && RemainingHP == 0f) &&
                CompletedUtcTicks > 0 && CompletedUtcTicks <= DateTime.MaxValue.Ticks;

            internal double HealthRatio => MaxHP > 0f ? (double)RemainingHP / MaxHP : 0d;
        }

        internal sealed class Standing
        {
            internal IReadOnlyList<Entry> Entries { get; }
            internal int Rank { get; }
            internal SaveStatus Status { get; }

            internal Standing(List<Entry> entries, int rank, SaveStatus status)
            {
                Entries = entries.AsReadOnly();
                Rank = rank;
                Status = status;
            }
        }

        private readonly Func<string, string> _read;
        private readonly Action<string, string> _write;
        private readonly Action<string> _warning;
        private Standing _standing;

        internal ScoreLeaderboard(Func<string, string> read, Action<string, string> write, Action<string> warning)
        {
            _read = read;
            _write = write;
            _warning = warning;
        }

        internal static string CreateRuleset(float preparation, float combat, int waves, int ground, int flying,
            int[] waveRewards, int healingCost = 0, float healingAmount = 0f)
        {
            var rewards = Array.ConvertAll(waveRewards ?? Array.Empty<int>(),
                value => Math.Max(0, value).ToString(CultureInfo.InvariantCulture));
            var ruleset = FormattableString.Invariant($"v1_p{preparation:R}_c{combat:R}_w{waves}_g{Math.Max(0, ground)}_f{Math.Max(0, flying)}_")
                + string.Join("-", rewards);
            return healingCost > 0 && float.IsFinite(healingAmount) && healingAmount > 0f
                ? ruleset + FormattableString.Invariant($"_heal{healingCost}x{healingAmount:R}")
                : ruleset;
        }

        // One service instance handles one match, including rejected and unranked attempts.
        internal Standing Record(MatchResult match, bool eligible)
        {
            if (_standing != null) return _standing;
            var entries = new List<Entry>(Capacity);
            var key = KeyPrefix + match.RulesetVersion;
            try
            {
                ReadEntries(_read(key), match.RulesetVersion, match.TotalWaves, entries);
            }
            catch (Exception error)
            {
                _warning?.Invoke($"[Leaderboard] Read failed; existing data kept: {error.Message}");
                return _standing = new Standing(entries, 0, SaveStatus.Unavailable);
            }

            if (!eligible) return _standing = new Standing(entries, 0, SaveStatus.Ineligible);
            var result = new Entry(match.MatchId, match.TotalScore, match.IsVictory, match.CompletedWaves,
                match.TotalWaves, match.RemainingDefenseHP, match.MaxDefenseHP, match.CompletedAt.UtcDateTime.Ticks);
            if (!result.IsValid || !match.HasConsistentScore)
            {
                _warning?.Invoke($"[Leaderboard] Invalid result {match.MatchId}; ranking was not changed.");
                return _standing = new Standing(entries, 0, SaveStatus.Unavailable);
            }

            var existing = FindRank(entries, match.MatchId);
            if (existing > 0) return _standing = new Standing(entries, existing, SaveStatus.Ranked);
            var updated = new List<Entry>(entries) { result };
            SortAndTrim(updated);
            var rank = FindRank(updated, match.MatchId);
            if (rank == 0) return _standing = new Standing(entries, 0, SaveStatus.BelowCutoff);

            try
            {
                _write(key, WriteEntries(match.RulesetVersion, updated));
                return _standing = new Standing(updated, rank, SaveStatus.Ranked);
            }
            catch (Exception error)
            {
                _warning?.Invoke($"[Leaderboard] Save failed for {match.MatchId}: {error.Message}");
                return _standing = new Standing(entries, 0, SaveStatus.Unavailable);
            }
        }

        private void ReadEntries(string json, string ruleset, int totalWaves, List<Entry> entries)
        {
            if (string.IsNullOrWhiteSpace(json)) return;
            var data = JObject.Parse(json);
            if (!TryInt(data["version"], out var version) || version != FormatVersion ||
                data["ruleset"]?.Type != JTokenType.String || (string)data["ruleset"] != ruleset ||
                data["entries"] is not JArray rows)
                throw new FormatException("Unsupported leaderboard format or ruleset.");

            foreach (var row in rows)
            {
                if (row is JObject item && TryReadEntry(item, out var entry) && entry.TotalWaves == totalWaves)
                    entries.Add(entry);
                else
                    _warning?.Invoke("[Leaderboard] Skipped an invalid entry.");
            }
            SortAndTrim(entries);
        }

        private static bool TryReadEntry(JObject row, out Entry entry)
        {
            entry = default;
            if (row["matchId"]?.Type != JTokenType.String || !Guid.TryParse((string)row["matchId"], out var id) ||
                !TryInt(row["totalScore"], out var score) || row["victory"]?.Type != JTokenType.Boolean ||
                !TryInt(row["completedWaves"], out var waves) || !TryInt(row["totalWaves"], out var total) ||
                !TryFloat(row["remainingHP"], out var hp) || !TryFloat(row["maxHP"], out var max) ||
                row["completedUtcTicks"]?.Type != JTokenType.Integer ||
                !long.TryParse(row["completedUtcTicks"].ToString(Formatting.None), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out var ticks))
                return false;

            entry = new Entry(id, score, (bool)row["victory"], waves, total, hp, max, ticks);
            return entry.IsValid;
        }

        private static bool TryInt(JToken token, out int value)
        {
            value = 0;
            return token?.Type == JTokenType.Integer && int.TryParse(token.ToString(Formatting.None),
                NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        private static bool TryFloat(JToken token, out float value)
        {
            value = 0f;
            return token?.Type is JTokenType.Float or JTokenType.Integer &&
                float.TryParse(token.ToString(Formatting.None), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private static string WriteEntries(string ruleset, List<Entry> entries)
        {
            var rows = new JArray();
            foreach (var entry in entries)
            {
                rows.Add(new JObject
                {
                    ["matchId"] = entry.MatchId.ToString("N"), ["totalScore"] = entry.TotalScore,
                    ["victory"] = entry.IsVictory, ["completedWaves"] = entry.CompletedWaves,
                    ["totalWaves"] = entry.TotalWaves, ["remainingHP"] = entry.RemainingHP,
                    ["maxHP"] = entry.MaxHP, ["completedUtcTicks"] = entry.CompletedUtcTicks
                });
            }
            return new JObject { ["version"] = FormatVersion, ["ruleset"] = ruleset, ["entries"] = rows }
                .ToString(Formatting.None);
        }

        private static void SortAndTrim(List<Entry> entries)
        {
            entries.Sort(CompareEntries);
            var seen = new HashSet<Guid>();
            entries.RemoveAll(entry => !seen.Add(entry.MatchId));
            if (entries.Count > Capacity) entries.RemoveRange(Capacity, entries.Count - Capacity);
        }

        private static int CompareEntries(Entry a, Entry b)
        {
            var result = b.TotalScore.CompareTo(a.TotalScore);
            if (result != 0) return result;
            result = b.CompletedWaves.CompareTo(a.CompletedWaves);
            if (result != 0) return result;
            result = b.HealthRatio.CompareTo(a.HealthRatio);
            if (result != 0) return result;
            result = a.CompletedUtcTicks.CompareTo(b.CompletedUtcTicks);
            return result != 0 ? result : a.MatchId.CompareTo(b.MatchId);
        }

        private static int FindRank(List<Entry> entries, Guid id)
        {
            for (var i = 0; i < entries.Count; i++)
                if (entries[i].MatchId == id) return i + 1;
            return 0;
        }
    }
}
