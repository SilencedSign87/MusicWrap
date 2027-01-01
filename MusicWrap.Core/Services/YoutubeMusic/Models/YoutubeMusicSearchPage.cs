using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MusicWrap.Core.Services.YoutubeMusic.Models
{
    internal static class YoutubeMusicSearchPage
    {
        private static readonly Regex ViewCountRegex = new(
            @"([\d.,]+)\s*([KMB]?)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex TimecodeRegex = new(
            @"(?:\d+:)?\d{1,2}:\d{2}",
            RegexOptions.CultureInvariant);

        public static YoutubeMusicSearchResult ParseResult(YoutubeMusicSearchResponse response)
        {
            var items = new List<SearchItem>();
            string? continuation = null;

            var sections = response.Contents?
                .TabbedSearchResultsRenderer?.Tabs?.FirstOrDefault()?
                .TabRenderer?.Content?.SectionListRenderer?.Contents;

            if (sections is not null)
            {
                var shelves = new List<MusicShelfRenderer>();
                var inlineRenderers = new List<MusicResponsiveListItemRenderer>();

                foreach (var section in sections)
                {
                    if (section.MusicShelfRenderer is { } shelf)
                        shelves.Add(shelf);

                    if (section.ItemSectionRenderer?.Contents is not { } contents) continue;

                    foreach (var content in contents)
                    {
                        if (content.MusicShelfRenderer is { } nestedShelf)
                            shelves.Add(nestedShelf);
                        if (content.MusicResponsiveListItemRenderer is { } inlineRenderer)
                            inlineRenderers.Add(inlineRenderer);
                    }
                }

                foreach (var shelf in shelves)
                {
                    if (shelf.Contents is not { } contents) continue;

                    foreach (var content in contents)
                    {
                        if (content.MusicResponsiveListItemRenderer is { } renderer
                            && ToSearchItem(renderer) is { } item)
                            items.Add(item);
                    }
                }

                foreach (var renderer in inlineRenderers)
                {
                    if (ToSearchItem(renderer) is { } item)
                        items.Add(item);
                }

                continuation = shelves
                    .Select(shelf => shelf.Continuations.GetContinuation() ?? shelf.Contents.GetContinuation())
                    .FirstOrDefault(token => token is not null);
            }

            return new YoutubeMusicSearchResult(items.DistinctBy(item => item.Id).ToList(), continuation);
        }

        public static YoutubeMusicSearchResult ParseContinuation(YoutubeMusicSearchResponse response)
        {
            var shelf = response.ContinuationContents?.MusicShelfContinuation;
            var items = new List<SearchItem>();

            if (shelf?.Contents is { } contents)
            {
                foreach (var content in contents)
                {
                    if (content.MusicResponsiveListItemRenderer is { } renderer
                        && ToSearchItem(renderer) is { } item)
                        items.Add(item);
                }
            }

            if (items.Count == 0)
                return new YoutubeMusicSearchResult(items, null);

            var continuation = shelf?.Continuations.GetContinuation() ?? shelf?.Contents.GetContinuation();
            return new YoutubeMusicSearchResult(items, continuation);
        }

        #region Internal
        internal static SearchItem? ToSearchItem(MusicResponsiveListItemRenderer renderer)
        {
            var title = TitleText(renderer);
            if (title is null) return null;

            var thumbnail = renderer.Thumbnail?.GetBestThumbnail();
            var metadata = MetadataGroups(renderer);


            if (renderer.IsEpisode)
            {
                var endpoint = renderer.ResolvedWatchEndpoint;
                if (endpoint is null || thumbnail is null) return null;
                var id = renderer.PlaylistItemData?.VideoId ?? endpoint.VideoId;
                if (id is null) return null;

                return new Episode
                {
                    Id = id,
                    Title = title,
                    Thumbnail = thumbnail,
                    BrowseId = EpisodeBrowseId(renderer),
                    Podcast = PodcastArtist(metadata),
                    DateText = FirstTextExcludingDuration(metadata),
                    DurationSeconds = Duration(metadata),
                };
            }

            if (renderer.IsPodcast)
            {
                var browseId = renderer.NavigationEndpoint?.BrowseEndpoint?.BrowseId;
                if (browseId is null) return null;
                var stripped = RemovePrefix(browseId, PodcastBrowseId.ShowPrefix);

                return new Podcast
                {
                    Id = browseId,
                    Title = title,
                    Thumbnail = thumbnail,
                    PlaylistId = renderer.ResolvedWatchEndpoint?.PlaylistId
                        ?? (string.IsNullOrWhiteSpace(stripped) ? null : stripped),
                    Author = PodcastArtist(metadata),
                };
            }

            if (renderer.IsSong)
            {
                var endpoint = renderer.ResolvedWatchEndpoint;
                if (thumbnail is null) return null;
                var id = renderer.PlaylistItemData?.VideoId ?? endpoint?.VideoId;
                if (id is null) return null;

                AlbumRef? album = null;
                var albumRun = metadata.ElementAtOrDefault(1)?.FirstOrDefault();
                if (albumRun?.Text is { } albumName
                    && albumRun.NavigationEndpoint?.BrowseEndpoint?.BrowseId is { } albumBrowseId)
                {
                    album = new AlbumRef(albumName, albumBrowseId);
                }

                var viewCountText = ViewCountText(metadata);
                return new Song
                {
                    Id = id,
                    Title = title,
                    Thumbnail = thumbnail,
                    Explicit = IsExplicit(renderer),
                    Artists = metadata.Select(ToArtists).FirstOrDefault(artists => artists.Count > 0)
                        ?? [],
                    Album = album,
                    DurationSeconds = Duration(metadata),
                    ViewCountText = viewCountText,
                    ViewCount = ParseViewCount(viewCountText),
                    VideoType = ToVideoType(endpoint?.WatchEndpointMusicSupportedConfigs?.WatchEndpointMusicConfig?.MusicVideoType),
                };
            }

            if (renderer.IsArtist)
            {
                var browseId = renderer.NavigationEndpoint?.BrowseEndpoint?.BrowseId;
                if (browseId is null) return null;

                return new Artist
                {
                    Id = browseId,
                    Title = title,
                    Thumbnail = thumbnail,
                };
            }

            if (renderer.IsAlbum)
            {
                if (thumbnail is null) return null;
                var browseId = renderer.NavigationEndpoint?.BrowseEndpoint?.BrowseId;
                if (browseId is null) return null;

                var playlistId = renderer.ResolvedWatchEndpoint?.PlaylistId
                    ?? renderer.Menu?.MenuRenderer?.Items?
                        .Select(menuItem =>
                            menuItem.MenuNavigationItemRenderer?.NavigationEndpoint?
                                .WatchPlaylistEndpoint?.PlaylistId)
                        .FirstOrDefault(id => id is not null)
                    ?? $"OLAK5uy_{RemovePrefix(browseId, "MPREb_")}";

                var artists = metadata.Count > 0 ? ToArtists(metadata[0]) : null;
                return new Album
                {
                    Id = browseId,
                    Title = title,
                    Thumbnail = thumbnail,
                    Explicit = IsExplicit(renderer),
                    PlaylistId = playlistId,
                    Artists = artists is { Count: > 0 } ? artists : null,
                    Year = Year(metadata),
                    ReleaseType = ReleaseType(MetadataGroups(renderer, clean: false)),
                };
            }

            if (renderer.IsPlaylist)
            {
                var playlistMetadata = MetadataGroups(renderer, clean: false);
                var playlistId = RemovePrefix(renderer.NavigationEndpoint?.BrowseEndpoint?.BrowseId, "VL")
                    ?? RemovePrefix(renderer.ResolvedWatchEndpoint?.PlaylistId, "VL");
                if (playlistId is null) return null;

                return new Playlist
                {
                    Id = playlistId,
                    Title = title,
                    Thumbnail = thumbnail,
                    Author = PlaylistAuthor(playlistMetadata),
                    SongCountText = LastText(playlistMetadata),
                    ViewCount = ViewCount(playlistMetadata),
                };
            }

            return null;
        }

        private static string? TitleText(MusicResponsiveListItemRenderer renderer)
        {
            var runs = renderer.FlexColumns?
                .FirstOrDefault()?.MusicResponsiveListItemFlexColumnRenderer?.Text?.Items;
            if (runs is null) return null;

            var text = string.Concat(runs.Select(run => run.Text));
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }

        internal static bool IsExplicit(IEnumerable<Badge>? badges) =>
            badges?.Any(badge => badge.MusicInlineBadgeRenderer?.Icon?.IconType == "MUSIC_EXPLICIT_BADGE") == true;

        internal static bool IsExplicit(MusicResponsiveListItemRenderer renderer) => IsExplicit(renderer.Badges);

        internal static YoutubeMusicVideoType ToVideoType(string? musicVideoType) => musicVideoType switch
        {
            MusicVideoType.Atv => YoutubeMusicVideoType.Atv,
            MusicVideoType.Omv => YoutubeMusicVideoType.Omv,
            MusicVideoType.Ugc => YoutubeMusicVideoType.Ugc,
            _ => YoutubeMusicVideoType.Unknown,
        };

        private static YoutubeMusicAlbumReleaseType ReleaseType(List<List<Run>> rawGroups) =>
            YoutubeMusicAlbumReleaseTypes.FromLabel(
                rawGroups.FirstOrDefault() is { } labelGroup
                    ? string.Concat(labelGroup.Select(run => run.Text))
                    : null);

        private static List<List<Run>> MetadataGroups(
            MusicResponsiveListItemRenderer renderer,
            bool clean = true)
        {
            var groups = new List<List<Run>>();

            if (renderer.FlexColumns is { } columns)
            {
                foreach (var column in columns.Skip(1))
                {
                    var runs = column.MusicResponsiveListItemFlexColumnRenderer?.Text?.Items;
                    if (runs is null) continue;
                    groups.AddRange(SplitBySeparator(runs));
                }
            }

            return clean ? Clean(groups) : groups;
        }

        internal static List<List<Run>> SplitBySeparator(List<Run> runs)
        {
            // Kotlin: separator is the run whose text is exactly " • " (U+2022).
            var groups = new List<List<Run>>();
            var current = new List<Run>();

            foreach (var run in runs)
            {
                if (run.Text == " \u2022 ")
                {
                    groups.Add(current);
                    current = new List<Run>();
                }
                else
                {
                    current.Add(run);
                }
            }

            groups.Add(current);
            return groups;
        }

        private static List<List<Run>> Clean(List<List<Run>> groups)
        {
            var first = groups.FirstOrDefault()?.FirstOrDefault();
            if (first?.NavigationEndpoint is not null) return groups;
            if (first?.Text is null || first.Text.IndexOfAny('&', ',') >= 0) return groups;
            return groups.Skip(1).ToList();
        }

        internal static List<ArtistRef> ToArtists(List<Run> group)
        {
            var artists = new List<ArtistRef>();

            foreach (var run in group)
            {
                var endpoint = run.NavigationEndpoint?.BrowseEndpoint;
                if (endpoint?.BrowseId is null) continue;
                if (!endpoint.IsArtistEndpoint
                    && !endpoint.BrowseId.StartsWith("UC", StringComparison.Ordinal))
                    continue;
                if (string.IsNullOrWhiteSpace(run.Text)) continue;

                artists.Add(new ArtistRef(run.Text, endpoint.BrowseId));
            }

            return artists;
        }

        private static string? EpisodeBrowseId(MusicResponsiveListItemRenderer renderer) =>
            renderer.FlexColumns?
                .SelectMany(column =>
                    column.MusicResponsiveListItemFlexColumnRenderer?.Text?.Items
                    ?? Enumerable.Empty<Run>())
                .Select(run => run.NavigationEndpoint?.BrowseEndpoint)
                .FirstOrDefault(browse => browse?.IsPodcastEpisodeEndpoint == true)
                ?.BrowseId;

        private static int? Duration(List<List<Run>> groups) => ParseTime(DurationText(groups));

        private static string? DurationText(List<List<Run>> groups)
        {
            for (var g = groups.Count - 1; g >= 0; g--)
            {
                for (var r = groups[g].Count - 1; r >= 0; r--)
                {
                    if (ParseTime(groups[g][r].Text) is not null)
                        return groups[g][r].Text;
                }
            }

            return null;
        }

        private static int? Year(List<List<Run>> groups)
        {
            for (var g = groups.Count - 1; g >= 0; g--)
            {
                for (var r = groups[g].Count - 1; r >= 0; r--)
                {
                    if (TryParseStrictInt(groups[g][r].Text) is { } year)
                        return year;
                }
            }

            return null;
        }

        private static ArtistRef? PodcastArtist(List<List<Run>> groups)
        {
            var runs = groups.SelectMany(group => group);

            // First pass: the podcast show run (MPSP...).
            foreach (var run in runs)
            {
                if (run.NavigationEndpoint?.BrowseEndpoint is { IsPodcastShowEndpoint: true } browse
                    && run.Text is { } name)
                {
                    return new ArtistRef(name, browse.BrowseId);
                }
            }

            // Fallback: show / artist endpoint / UC channel.
            foreach (var run in runs)
            {
                var browse = run.NavigationEndpoint?.BrowseEndpoint;
                if (browse is null) continue;
                if (!browse.IsPodcastShowEndpoint
                    && !browse.IsArtistEndpoint
                    && browse.BrowseId?.StartsWith("UC", StringComparison.Ordinal) != true)
                    continue;
                if (run.Text is null) continue;

                return new ArtistRef(run.Text, browse.BrowseId);
            }

            return null;
        }

        private static string? FirstTextExcludingDuration(List<List<Run>> groups) =>
            groups.SelectMany(group => group)
                .Select(run => run.Text?.Trim() ?? string.Empty)
                .FirstOrDefault(text => !string.IsNullOrWhiteSpace(text) && ParseTime(text) is null);

        private static string? ViewCountText(List<List<Run>> groups)
        {
            foreach (var group in groups)
            {
                if (group.Any(run => run.NavigationEndpoint is not null)) continue;

                var text = string.Concat(group.Select(run => run.Text)).Trim();
                if (ParseTime(text) is not null) continue;
                if (TryParseStrictInt(text) is int value && value is >= 1900 and <= 2100) continue;
                if (ParseViewCount(text) is null) continue;

                return text;
            }

            return null;
        }

        private static long? ViewCount(List<List<Run>> groups) => ParseViewCount(ViewCountText(groups));

        private static long? ParseViewCount(string? text)
        {
            if (string.IsNullOrEmpty(text)) return null;

            var timecodes = TimecodeRegex.Matches(text);
            Match? match = null;

            foreach (Match candidate in ViewCountRegex.Matches(text))
            {
                var overlapsTimecode = false;
                foreach (Match timecode in timecodes)
                {
                    if (candidate.Index <= timecode.Index + timecode.Length - 1
                        && timecode.Index <= candidate.Index + candidate.Length - 1)
                    {
                        overlapsTimecode = true;
                        break;
                    }
                }

                if (!overlapsTimecode) match = candidate; // last non-overlapping match wins
            }

            if (match is null) return null;

            var numberText = match.Groups[1].Value;
            var suffix = match.Groups[2].Value.ToUpperInvariant();
            var numericText = suffix.Length > 0
                ? numberText.Replace(',', '.')
                : new string(numberText.Where(char.IsDigit).ToArray());
            if (!double.TryParse(numericText, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
                return null;

            var multiplier = suffix switch
            {
                "K" => 1_000d,
                "M" => 1_000_000d,
                "B" => 1_000_000_000d,
                _ => 1d,
            };

            return (long)(value * multiplier);
        }

        private static ArtistRef? PlaylistAuthor(List<List<Run>> groups)
        {
            var authorRun = groups.ElementAtOrDefault(groups.Count >= 3 ? 1 : 0)?.FirstOrDefault();
            if (authorRun?.Text is not { } name) return null;

            return new ArtistRef(name, authorRun.NavigationEndpoint?.BrowseEndpoint?.BrowseId);
        }

        private static string? LastText(List<List<Run>> groups)
        {
            var last = groups.LastOrDefault();
            if (last is null) return null;

            var text = string.Concat(last.Select(run => run.Text));
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }

        internal static string? RemovePrefix(string? value, string prefix) =>
            value is null ? null
            : value.StartsWith(prefix, StringComparison.Ordinal) ? value[prefix.Length..]
            : value;

        internal static int? TryParseStrictInt(string? text) =>
            int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value)
                ? value
                : null;

        internal static List<Run> ExtractRuns(IEnumerable<FlexColumn>? columns, string typeLike)
        {
            var result = new List<Run>();
            if (columns is null) return result;

            foreach (var column in columns)
            {
                var runs = column.Renderer?.Text?.Items;
                if (runs is null) continue;

                foreach (var run in runs)
                {
                    var endpoint = run.NavigationEndpoint;
                    var type = endpoint?.WatchEndpoint?
                            .WatchEndpointMusicSupportedConfigs?.WatchEndpointMusicConfig?.MusicVideoType
                        ?? endpoint?.BrowseEndpoint?.PageType;
                    if (type is not null && type.Contains(typeLike, StringComparison.Ordinal))
                        result.Add(run);
                }
            }

            return result;
        }

        internal static List<Run> OddElements(List<Run> runs) =>
            runs.Where((_, index) => index % 2 == 0).ToList();

        internal static List<ArtistRef> ToOddArtists(List<Run> runs) =>
            OddElements(runs)
                .Select(run => new ArtistRef(
                    run.Text ?? string.Empty,
                    run.NavigationEndpoint?.BrowseEndpoint?.BrowseId))
                .ToList();

        internal static int? ParseTime(string? text)
        {
            if (string.IsNullOrEmpty(text)) return null;

            var normalized = new StringBuilder(text.Length);
            foreach (var ch in text)
            {
                var digit = CharUnicodeInfo.GetDecimalDigitValue(ch);
                if (digit >= 0) normalized.Append((char)('0' + digit));
                else if (IsDurationSeparator(ch)) normalized.Append(':');
                else if (IsIgnorableDurationChar(ch)) continue;
                else return null;
            }

            var parts = normalized.ToString().Split(':');
            if (parts.Length is not (2 or 3)) return null;
            if (parts.Any(part => part.Length == 0 || part.Length > 3)) return null;
            if (parts.Skip(1).Any(part => part.Length is < 1 or > 2)) return null;

            var values = new int[parts.Length];
            for (var i = 0; i < parts.Length; i++)
            {
                if (TryParseStrictInt(parts[i]) is not { } parsed) return null;
                values[i] = parsed;
            }

            for (var i = 1; i < values.Length; i++)
            {
                if (values[i] is < 0 or > 59) return null;
            }

            return values.Length switch
            {
                2 => values[0] * 60 + values[1],
                3 => values[0] * 3600 + values[1] * 60 + values[2],
                _ => null,
            };
        }

        private static bool IsDurationSeparator(char ch) =>
            ch is ':' or '.' or ',' or '：' or '．' or '﹕' or '꞉' or '∶' or '٫';

        private static bool IsIgnorableDurationChar(char ch) =>
            char.IsWhiteSpace(ch)
            || CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.Format;

        #endregion
    }
}
