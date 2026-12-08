using System;
using System.Linq;
using System.Text;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;


namespace MusicWrap.Core.Services.Lyrics
{
    public static class LyricsFileConverter
    {
        private static readonly IDeserializer Deserializer = new DeserializerBuilder()
            .WithNamingConvention(UnderscoredNamingConvention.Instance) // start_ms -> StartMs
            .IgnoreUnmatchedProperties()
            .Build();

        public static string? ToLRC(string? yaml)
        {
            if (string.IsNullOrWhiteSpace(yaml)) return null;

            LyricsfileDocument? doc;
            try
            {
                doc = Deserializer.Deserialize<LyricsfileDocument>(yaml);
            }
            catch
            {
                return null;
            }

            if (doc is null || doc.Metadata?.Instrumental == true) return null;
            if (doc.Lines is null || doc.Lines.Count == 0) return null;

            int offsetMs = doc.Metadata?.OffsetMs is long o ? (int)o : 0;
            var sb = new StringBuilder();

            if (!string.IsNullOrWhiteSpace(doc.Metadata?.Title))
                sb.AppendLine($"[ti:{Sanitize(doc.Metadata.Title)}]");
            if (!string.IsNullOrWhiteSpace(doc.Metadata?.Artist))
                sb.AppendLine($"[ar:{Sanitize(doc.Metadata.Artist)}]");
            if (!string.IsNullOrWhiteSpace(doc.Metadata?.Album))
                sb.AppendLine($"[al:{Sanitize(doc.Metadata.Album)}]");

            if (offsetMs != 0)
                sb.AppendLine($"[offset:{(offsetMs >= 0 ? "+" : string.Empty)}{offsetMs}]");


            foreach (var line in doc.Lines.OrderBy(l => l.StartMs))
            {
                sb.Append(Format(line.StartMs));

                if (line.Words is { Count: > 0 })
                {
                    foreach (var word in line.Words.OrderBy(w => w.StartMs))
                    {
                        sb.Append('<').Append(FormatCore(word.StartMs)).Append('>');
                        sb.Append(Sanitize(word.Text));
                    }
                }
                else
                {
                    sb.Append(Sanitize(line.Text));
                }

                sb.AppendLine();
            }

            return sb.ToString();

        }
        private static string Format(long ms) => $"[{FormatCore(ms)}]";
        private static string FormatCore(long ms)
        {
            if (ms < 0) ms = 0;
            var minutes = ms / 60000;
            var seconds = (ms % 60000) / 1000;
            var millis = ms % 1000;
            return $"{minutes:00}:{seconds:00}.{millis:000}";
        }
        private static string Sanitize(string? text) =>
           (text ?? string.Empty).Replace("\r", " ").Replace("\n", " ");
    }
    #region models
    internal sealed class LyricsfileDocument
    {
        public string? Version { get; set; }
        public LyricsfileMetadata? Metadata { get; set; }
        public System.Collections.Generic.List<LyricsfileLine>? Lines { get; set; }
    }

    internal sealed class LyricsfileMetadata
    {
        public string? Title { get; set; }
        public string? Artist { get; set; }
        public string? Album { get; set; }
        public long? DurationMs { get; set; }
        public long? OffsetMs { get; set; }
        public string? Language { get; set; }
        public bool? Instrumental { get; set; }
    }

    internal sealed class LyricsfileLine
    {
        public string? Text { get; set; }
        public long StartMs { get; set; }
        public long? EndMs { get; set; }
        public System.Collections.Generic.List<LyricsfileWord>? Words { get; set; }
    }

    internal sealed class LyricsfileWord
    {
        public string? Text { get; set; }
        public long StartMs { get; set; }
        public long? EndMs { get; set; }
    }
    #endregion
}
