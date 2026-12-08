using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TagLib.Id3v2;

namespace MusicWrap.Core.Services.Lyrics
{
    public static class LyricsParser
    {
        private const string InitialLineFallback = "♪";
        private static readonly Regex TimeTagRegex = new(@"\[(\d{1,3}):(\d{2})(?:[.:](\d{1,3}))?\]", RegexOptions.Compiled);
        private static readonly Regex WordTagRegex = new(@"<(\d{1,3}):(\d{2})(?:[.:](\d{1,3}))?>", RegexOptions.Compiled);
        private static readonly Regex OffsetRegex = new(@"\[offset:\s*([+-]?\d+)\]", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly HashSet<string> IgnoredHeaders = new(StringComparer.OrdinalIgnoreCase) { "ti", "ar", "al", "by", "ve", "length" };

        public static ParsedLyrics Parse(string? raw, LyricsSource source = LyricsSource.Embedded)
        {
            if (string.IsNullOrWhiteSpace(raw)) return ParsedLyrics.Empty;
            raw = raw.Trim();
            int offsetMs = 0;
            var mOff = OffsetRegex.Match(raw);
            if (mOff.Success) int.TryParse(mOff.Groups[1].Value, out offsetMs);

            var lines = new List<LyricsLine>();
            bool anySync = false;

            foreach (var rawLine in raw.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                var line = rawLine.Trim();

                if (line.Length == 0) continue;

                if (line.StartsWith("[") && line.Contains(':') && !TimeTagRegex.IsMatch(line))
                {
                    var header = line.Trim('[', ']').Split(':')[0];
                    if (IgnoredHeaders.Contains(header) || line.StartsWith("[offset:", StringComparison.OrdinalIgnoreCase))
                        continue;
                }
                
                var lineTags = TimeTagRegex.Matches(line);
                if (lineTags.Count == 0) continue;

                var content = TimeTagRegex.Replace(line, "").Trim();

                foreach (Match m in lineTags)
                {
                    if (!TryGetTime(m, out var rel)) continue;
                    var lineTs = WithOffset(rel, offsetMs);
                    lines.Add(new LyricsLine(lineTs, ParseWords(content, lineTs, offsetMs)));
                    anySync = true;
                }
            }

            if (!anySync) return new ParsedLyrics(false, Array.Empty<LyricsLine>(), raw, source, offsetMs);

            if (lines[0].Timestamp > TimeSpan.Zero)
                lines.Insert(0, new LyricsLine(TimeSpan.Zero, [new LyricsWord(TimeSpan.Zero, InitialLineFallback)]));

            lines = ClearLines(lines);
            return new ParsedLyrics(true, lines, raw, source, offsetMs);
        }
        private static IReadOnlyList<LyricsWord> ParseWords(string content, TimeSpan lineTs, int offsetMs)
        {
            var wordTags = WordTagRegex.Matches(content);

            if (wordTags.Count == 0)
                return [new LyricsWord(lineTs, content)];

            var words = new List<LyricsWord>(wordTags.Count + 1);

            if (wordTags[0].Index > 0)
            {
                var prefix = content[..wordTags[0].Index];
                if (!string.IsNullOrWhiteSpace(prefix))
                    words.Add(new LyricsWord(lineTs, prefix));
            }

            for (int i = 0; i < wordTags.Count; i++)
            {
                var m = wordTags[i];
                int start = m.Index + m.Length;
                int end = i + 1 < wordTags.Count ? wordTags[i + 1].Index : content.Length;
                var text = content[start..end];

                if (!TryGetTime(m, out var rel)) continue;
                words.Add(new LyricsWord(WithOffset(rel, offsetMs), text));
            }

            return words;
        }

        public static int FindActiveIndex(IReadOnlyList<LyricsLine> lines, TimeSpan position)
        {
            int lo = 0, hi = lines.Count - 1, res = -1;
            while (lo <= hi) { int mid = (lo + hi) / 2; if (lines[mid].Timestamp <= position) { res = mid; lo = mid + 1; } else hi = mid - 1; }
            return res;
        }

        public static int FindActiveWordIndex(LyricsLine line, TimeSpan position)
        {
            var words = line.Words;
            int lo = 0, hi = words.Count - 1, res = -1;
            while (lo <= hi) { int mid = (lo + hi) / 2; if (words[mid].Timestamp <= position) { res = mid; lo = mid + 1; } else hi = mid - 1; }
            return res;
        }
        private static bool TryGetTime(Match m, out TimeSpan ts)
        {
            ts = default;
            if (!int.TryParse(m.Groups[1].Value, out var min)) return false;
            if (!int.TryParse(m.Groups[2].Value, out var sec)) return false;

            int ms = 0;
            if (m.Groups[3].Success)
            {
                var frac = m.Groups[3].Value;
                ms = frac.Length switch
                {
                    1 => int.Parse(frac) * 100,
                    2 => int.Parse(frac) * 10,
                    _ => int.Parse(frac)
                };
            }
            ts = new TimeSpan(0, 0, min, sec, ms);
            return true;
        }

        private static TimeSpan WithOffset(TimeSpan ts, int offsetMs)
        {
            var result = ts.Add(TimeSpan.FromMilliseconds(offsetMs));
            return result < TimeSpan.Zero ? TimeSpan.Zero : result;
        }

        private static List<LyricsLine> ClearLines(List<LyricsLine> sorted)
        {
            const int maxIter = 10;
            for (int iter = 0; iter < maxIter; iter++)
            {
                sorted.Sort((a, b) => a.Timestamp.CompareTo(b.Timestamp));
                bool anyGroup = false;
                bool anyStagger = false;
                var next = new List<LyricsLine>(sorted.Count);
                int i = 0;
                while (i < sorted.Count)
                {
                    int j = i + 1;
                    while (j < sorted.Count && sorted[j].Timestamp == sorted[i].Timestamp) j++;
                    int cnt = j - i;
                    if (cnt == 1)
                    {
                        next.Add(sorted[i]);
                    }
                    else
                    {
                        anyGroup = true;
                        var group = sorted.GetRange(i, cnt);
                        var nonEmpty = group.Where(l => !string.IsNullOrWhiteSpace(l.Text)).ToList();
                        int emptyCnt = cnt - nonEmpty.Count;

                        if (nonEmpty.Count > 0 && emptyCnt > 0)
                        {
                            if (nonEmpty.Count == 1)
                            {
                                next.Add(nonEmpty[0]);
                            }
                            else
                            {
                                for (int k = 0; k < nonEmpty.Count; k++)
                                    next.Add(Shift(nonEmpty[k], k));
                                anyStagger = true;
                            }
                        }
                        else if (nonEmpty.Count > 0)
                        {
                            for (int k = 0; k < nonEmpty.Count; k++)
                                next.Add(Shift(nonEmpty[k], k));
                            anyStagger = true;
                        }
                        else
                        {
                            next.Add(group[0]);
                        }
                    }
                    i = j;
                }
                sorted = next;
                if (!anyGroup) break;
                if (!anyStagger) break;
            }
            sorted.Sort((a, b) => a.Timestamp.CompareTo(b.Timestamp));
            return sorted;
        }
        private static LyricsLine Shift(LyricsLine line, int seconds)
        {
            if (seconds == 0) return line;
            var delta = TimeSpan.FromSeconds(seconds);
            return line with
            {
                Timestamp = line.Timestamp.Add(delta),
                Words = line.Words.Select(w => w with { Timestamp = w.Timestamp.Add(delta) }).ToList()
            };
        }
    }
}
