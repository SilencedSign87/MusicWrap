using System;
using System.Collections.Generic;
using System.Text;

namespace MusicWrap.Core.Services.Lyrics
{
    public enum LyricsSource
    {
        None,
        Embedded,
        External,
        Remote
    }
    public sealed record LyricsWord(TimeSpan Timestamp, string Text);
    public sealed record LyricsLine(TimeSpan Timestamp, IReadOnlyList<LyricsWord> Words)
    {
        public string Text => string.Concat(Words.Select(w => w.Text));
        public bool HasWordSync => Words.Count > 1;
    }
    public sealed record ParsedLyrics(
        bool IsSynced,
        IReadOnlyList<LyricsLine> Lines,
        string RawText,
        LyricsSource Source,
        int OffsetMs = 0
        )
    {
        public static ParsedLyrics Empty => new(false, Array.Empty<LyricsLine>(), string.Empty, LyricsSource.None);
        public bool HasContent => Lines.Count > 0 || !string.IsNullOrWhiteSpace(RawText);
        public bool HasWordSync => Lines.Any(l => l.HasWordSync);
    }

}
