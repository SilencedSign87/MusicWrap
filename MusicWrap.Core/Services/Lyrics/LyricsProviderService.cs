using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using MusicWrap.Core.Messages;
using MusicWrap.Core.Saving;
using MusicWrap.Core.Services.Library;
using MusicWrap.Core.Services.Playback;
using MusicWrap.Data.Infrastructure.Saving;
using MusicWrap.Data.Library;
using MusicWrap.Data.Library.Models;
using System.Diagnostics;
using lyricsModel = MusicWrap.Data.Library.Models.Lyrics;

namespace MusicWrap.Core.Services.Lyrics
{
    public class LyricsProviderService : IDisposable
    {
        private readonly MusicPlayerService _player;
        private readonly ILibraryService _library;
        private readonly MetadataEditorService _metadataEditorService;
        private readonly ILogger<LyricsProviderService> _logger;
        private readonly LyricsData _lyricsLibrary;
        private readonly ISaveCoordinator _saveCoordinator;
        private readonly IMessenger _messenger;


        private readonly SemaphoreSlim _gate = new(1, 1);

        private ParsedLyrics _current = ParsedLyrics.Empty;
        private int _cachedTrackId = -1;
        private string _cachedPath = "";
        private long _cachedTicks = -1;
        private bool _disposed;

        public ParsedLyrics Current => _current;

        public LyricsProviderService(
            MusicPlayerService player,
            ILibraryService library,
            ILogger<LyricsProviderService> logger,
            MetadataEditorService metadataEditorService,
            LyricsData lyrics,
            ISaveCoordinator saveCoordinator,
            IMessenger messenger
            )
        {
            _player = player;
            _library = library;
            _logger = logger;
            _metadataEditorService = metadataEditorService;
            _lyricsLibrary = lyrics;
            _saveCoordinator = saveCoordinator;
            _messenger = messenger;
        }

        public async Task<TrackLyricsResult> GetCurrentAsync(CancellationToken ct = default)
        {
            int trackId = _player.CurrentTrackId;

            if (trackId <= 0)
            {
                UpdateCache(ParsedLyrics.Empty, -1, "", -1);
                return TrackLyricsResult.Empty;
            }

            var track = _library.GetTrackById(trackId);
            string path = track?.Path ?? _player.CurrentTrackPath;
            long ticks = track?.LastWriteTime ?? 0;

            if (IsCacheHit(trackId, path, ticks))
                return BuildResult(trackId);


            await _gate.WaitAsync(ct);
            try
            {
                // just in case
                if (IsCacheHit(trackId, path, ticks))
                    return BuildResult(trackId);

                var parsed = await LoadIndexedLyricsAsync(trackId, path, ct);

                if (!parsed.HasContent)
                {

                    var externalPath = await SearchLyricFileForTrack(path, ct);

                    if (!string.IsNullOrEmpty(externalPath))
                    {

                        var raw = await ReadExternalFileAsync(externalPath, ct);

                        if (!string.IsNullOrWhiteSpace(raw))
                        {
                            parsed = LyricsParser.Parse(raw, LyricsSource.External);

                            RegisterLyricsForTrack(
                                trackId,
                                tag: "Original",
                                type: parsed.IsSynced ? LyricsType.synced : LyricsType.plain,
                                origin: LyricsOrigin.File,
                                provider: externalPath
                                );

                            _saveCoordinator.Enqueue(SaveKind.Lyrics);
                        }
                    }
                }

                if (!parsed.HasContent)
                {

                    var raw = await ReadEmbeddedLyricsAsync(path, ct);

                    if (!string.IsNullOrWhiteSpace(raw))
                    {

                        parsed = LyricsParser.Parse(raw, LyricsSource.Embedded);

                        RegisterLyricsForTrack(
                            trackId,
                            tag: "Original",
                            type: parsed.IsSynced ? LyricsType.synced : LyricsType.plain,
                            origin: LyricsOrigin.Embedded,
                            provider: path
                            );
                        _saveCoordinator.Enqueue(SaveKind.Lyrics);
                    }
                }


                // saves parsed lyrics in _current.
                UpdateCache(parsed, trackId, path, ticks);
            }
            finally
            {
                _gate.Release();
            }

            return BuildResult(trackId);

        }

        public async Task<string> SearchLyricFileForTrack(string trackPath, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(trackPath)) return string.Empty;

            var directory = Path.GetDirectoryName(trackPath);
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory)) return string.Empty;

            var trackName = Path.GetFileNameWithoutExtension(trackPath);

            string? best = null;
            int bestRank = int.MaxValue;

            try
            {
                foreach (var file in Directory.EnumerateFiles(directory))
                {
                    var ext = Path.GetExtension(file);
                    int rank = ext.ToLowerInvariant() switch
                    {
                        ".lrc" => 0,
                        ".txt" => 1,
                        "" => 2,
                        _ => int.MaxValue
                    };
                    if (rank >= bestRank) continue;

                    if (!string.Equals(Path.GetFileNameWithoutExtension(file), trackName,
                                       StringComparison.OrdinalIgnoreCase))
                        continue;

                    best = file;
                    bestRank = rank;
                    if (rank == 0) break;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning(ex, "Failed to enumerate lyric files in {Directory}", directory);
                return string.Empty;
            }

            if (best is null) return string.Empty;

            return best;

        }

        public ParsedLyrics GetLyricsForTrackId(int trackId)
        {
            var track = _library.GetTrackById(trackId);
            if (track is null || track.Id == 0) return ParsedLyrics.Empty;
            try
            {
                using var f = TagLib.File.Create(track.Path);
                return LyricsParser.Parse(f.Tag.Lyrics, LyricsSource.Embedded);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to read lyrics from file {Path}", track.Path);
                return ParsedLyrics.Empty;
            }
        }

        public async Task<bool> EmbedLyricsAsync(int trackId, string rawLyrics, CancellationToken ct = default)
        {
            var success = await _metadataEditorService.EditTagAsync(trackId, tag =>
            {
                tag.Lyrics = rawLyrics;
            }, ct);

            return success;
        }
        public lyricsModel? GetSelectedLyrics(int trackId)
        {
            if (_lyricsLibrary.TrackSelectedLyrics.TryGetValue(trackId, out var lyricsId))
            {
                var selected = _lyricsLibrary.Lyrics.FirstOrDefault(l =>
                    l.Id == lyricsId && l.TrackId == trackId);

                if (selected is not null)
                    return selected;

                _lyricsLibrary.TrackSelectedLyrics.Remove(trackId);
            }

            var defaultLyrics = LoadLyricsByTrackId(trackId).FirstOrDefault();

            if (defaultLyrics is not null)
            {
                _lyricsLibrary.TrackSelectedLyrics[trackId] = defaultLyrics.Id;
                return defaultLyrics;
            }

            return null;
        }

        public void SelectLyrics(int trackId, int lyricsId)
        {

            var selected = _lyricsLibrary.Lyrics.FirstOrDefault(l =>
                l.Id == lyricsId && l.TrackId == trackId);

            if (selected is null) return;

            // setted as selected for this track
            _lyricsLibrary.TrackSelectedLyrics[trackId] = selected.Id;

            _saveCoordinator.Enqueue(SaveKind.Lyrics);
            Invalidate();

        }

        public List<lyricsModel> LoadLyricsByTrackId(int id)
        {
            var lyrics = _lyricsLibrary.Lyrics
                .FindAll(x => x.TrackId == id)
                .OrderByDescending(x => x.Origin)
                .ThenByDescending(x => x.Type)
                .ThenByDescending(x => x.Tag)
                .ToList();

            return lyrics;
        }

        public List<lyricsModel> LoadLyricsByTrackIdWithEmbedded(int id)
        {
            var lyrics = _lyricsLibrary.Lyrics
                .FindAll(x => x.TrackId == id)
                .OrderByDescending(x => x.Origin)
                .ThenByDescending(x => x.Type)
                .ThenByDescending(x => x.Tag)
                .ToList();

            foreach (var lyricsEntry in lyrics.Where(x => x.Origin == LyricsOrigin.Embedded))
            {
                lyricsEntry.LyricsText = GetLyricsForTrackId(id).RawText;
            }

            return lyrics;
        }

        public async Task<bool> SaveLyricsAsync(
            IReadOnlyList<int> trackIds,
            IReadOnlyList<LyricsEdit> edits,
            CancellationToken ct = default
            )
        {
            if (trackIds.Count == 0 || edits.Count == 0) return false;

            var affectedTrackIds = trackIds
                .Concat(edits.SelectMany(edit => edit.Sources.Select(source => source.TrackId)))
                .Distinct()
                .ToList();

            var selectedBefore = affectedTrackIds.ToDictionary(
                id => id,
                id => GetSelectedLyrics(id)?.Id);

            var affected = new List<AffectedEntry>();

            bool anyChange = false;

            foreach (var edit in edits)
            {
                if (edit.Delete)
                {
                    foreach (var source in edit.Sources)
                    {
                        if (await DeleteEntryAsync(source, ct) is { } deleted)
                        {
                            affected.Add(deleted);
                            anyChange = true;
                        }

                    }
                    continue;
                }

                if (edit.Sources.Count == 0)
                {
                    // new entry
                    foreach (var trackId in trackIds)
                        if (await InsertEntryAsync(trackId, edit, ct) is { } inserted)
                        {
                            affected.Add(inserted);
                            anyChange = true;
                        }
                    continue;
                }

                // existing entry
                foreach (var source in edit.Sources)
                {

                    if (await UpdateEntryAsync(source, edit, ct) is { } updated)
                    {
                        affected.Add(updated);
                        anyChange = true;
                    }
                }
            }

            if (!anyChange) return false;

            _saveCoordinator.Enqueue(SaveKind.Lyrics);

            var messages = new List<TrackLyricsChangedMessage>();
            var invalidateCache = false;

            foreach (var trackId in affected.Select(a => a.TrackId).Distinct())
            {
                var trackAffected = affected.Where(a => a.TrackId == trackId).ToList();
                var before = selectedBefore.TryGetValue(trackId, out var selectedBeforeId) ? selectedBeforeId : null;
                var after = GetSelectedLyrics(trackId)?.Id;

                bool reload = before != after
                    || trackAffected.Any(a => a.LyricsId == before)
                    || trackAffected.Any(a => a.IsEmbedded);
                if (reload)
                {
                    messages.Add(new TrackLyricsChangedMessage(trackId, LyricsChangeType.Reload));
                    if (trackId == _cachedTrackId)
                        invalidateCache = true;
                }
                else
                {
                    foreach (var kind in trackAffected.Select(a => a.Kind).Distinct())
                        messages.Add(new TrackLyricsChangedMessage(trackId, kind));
                }
            }

            if (invalidateCache)
                Invalidate();

            foreach (var message in messages)
                _messenger.Send(message);

            return true;
        }

        public LyricsSearchQuery? BuildWebSearchForTrackIds(IReadOnlyList<int> trackIds)
        {
            if (trackIds is null || trackIds.Count != 1) return null;

            var track = _library.GetTrackById(trackIds[0]);
            var album = _library.GetAlbumById(track?.AlbumId ?? 0);
            var artist = _library.GetArtistNamesByIds(track?.ArtistIds ?? [0]);
            return new LyricsSearchQuery(
                SongTitle: track?.Title ?? "",
                ArtistName: artist[0],
                AlbumName: album?.Title ?? "",
                DurationSeconds: track?.Duration ?? 0
                );
        }


        public void Invalidate() { _cachedTrackId = -1; }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _gate.Dispose();
        }

        #region Internal

        private sealed record AffectedEntry(
        int TrackId,
        int LyricsId,
        LyricsChangeType Kind,
        bool IsEmbedded);

        private bool IsCacheHit(int id, string path, long ticks) =>
            id == _cachedTrackId && path == _cachedPath && ticks == _cachedTicks;

        private TrackLyricsResult BuildResult(int trackId) =>
            new(_current, LoadLyricsByTrackId(trackId), GetSelectedLyrics(trackId));

        private async Task<ParsedLyrics> LoadIndexedLyricsAsync(int trackId, string trackPath, CancellationToken ct = default)
        {
            if (!_lyricsLibrary.TrackSelectedLyrics.TryGetValue(trackId, out var lyricsId))
                return ParsedLyrics.Empty;

            var entry = _lyricsLibrary.Lyrics.FirstOrDefault(l => l.Id == lyricsId && l.TrackId == trackId);
            if (entry is null)
            {
                _lyricsLibrary.TrackSelectedLyrics.Remove(trackId);
                return ParsedLyrics.Empty;
            }

            string? raw = entry.Origin switch
            {
                LyricsOrigin.Manual => entry.LyricsText,
                LyricsOrigin.File => await ReadExternalFileAsync(entry.Provider, ct),
                LyricsOrigin.Embedded => await ReadEmbeddedLyricsAsync(trackPath, ct),
                _ => null
            };

            if (string.IsNullOrWhiteSpace(raw))
                return ParsedLyrics.Empty;

            var source = entry.Origin switch
            {
                LyricsOrigin.File => LyricsSource.External,
                LyricsOrigin.Embedded => LyricsSource.Embedded,
                _ => LyricsSource.None
            };

            return LyricsParser.Parse(raw, source);
        }

        private async Task<AffectedEntry?> InsertEntryAsync(int trackId, LyricsEdit edit, CancellationToken ct)
        {
            var track = _library.GetTrackById(trackId);
            if (track is null || string.IsNullOrWhiteSpace(track.Path)) return null;

            if (edit.Origin == LyricsOrigin.Embedded &&
                !await TryEmbedAsync(track, edit.RawLyrics, ct))
                return null;

            var model = new lyricsModel
            {
                Id = _lyricsLibrary.GenerateLyricsId(),
                TrackId = trackId,
                Tag = edit.Tag,
                Origin = edit.Origin,
                Type = ResolveType(edit.RawLyrics, LyricsType.plain),
                Provider = edit.Origin == LyricsOrigin.Embedded ? track.Path : edit.Provider ?? string.Empty,
                LyricsText = edit.Origin == LyricsOrigin.Manual ? edit.RawLyrics : null,
            };

            _lyricsLibrary.Lyrics.Add(model);

            if (!_lyricsLibrary.TrackSelectedLyrics.ContainsKey(trackId))
                _lyricsLibrary.TrackSelectedLyrics[trackId] = model.Id;

            return new AffectedEntry(trackId, model.Id, LyricsChangeType.EntryAdded, model.Origin == LyricsOrigin.Embedded);
        }

        private async Task<AffectedEntry?> UpdateEntryAsync(LyricsRef source, LyricsEdit edit, CancellationToken ct)
        {
            var model = _lyricsLibrary.Lyrics.FirstOrDefault(l => l.Id == source.LyricsId && l.TrackId == source.TrackId);
            if (model is null) return null;

            bool wasEmbedded = model.Origin == LyricsOrigin.Embedded;

            var track = _library.GetTrackById(source.TrackId);
            if (track is null || string.IsNullOrWhiteSpace(track.Path)) return null;

            if (edit.Origin == LyricsOrigin.Embedded &&
                !await TryEmbedAsync(track, edit.RawLyrics, ct))
                return null;

            model.Tag = edit.Tag;
            model.Origin = edit.Origin;
            model.Provider = edit.Origin == LyricsOrigin.Embedded ? track.Path : edit.Provider ?? string.Empty;
            model.Type = ResolveType(edit.RawLyrics, model.Type);
            model.LyricsText = edit.Origin == LyricsOrigin.Manual ? edit.RawLyrics : null;

            return new AffectedEntry(source.TrackId, source.LyricsId, LyricsChangeType.EntryUpdated, wasEmbedded);
        }

        private async Task<AffectedEntry?> DeleteEntryAsync(LyricsRef source, CancellationToken ct)
        {
            var model = _lyricsLibrary.Lyrics.FirstOrDefault(l => l.Id == source.LyricsId && l.TrackId == source.TrackId);
            if (model is null) return null;

            bool wasEmbedded = model.Origin == LyricsOrigin.Embedded;

            if (model.Origin == LyricsOrigin.Embedded)
            {
                var track = _library.GetTrackById(source.TrackId);
                if (track is not null && !string.IsNullOrWhiteSpace(track.Path))
                    await _metadataEditorService.EditTagAsync(
                        source.TrackId, tag => tag.Lyrics = string.Empty, ct);
            }

            _lyricsLibrary.Lyrics.Remove(model);

            return new AffectedEntry(source.TrackId, source.LyricsId, LyricsChangeType.EntryRemoved, wasEmbedded);
        }

        private async Task<bool> TryEmbedAsync(Track track, string? rawLyrics, CancellationToken ct)
        {
            var currentRaw = await ReadEmbeddedLyricsAsync(track.Path, ct) ?? string.Empty;
            var nextRaw = rawLyrics ?? string.Empty;

            if (string.Equals(currentRaw, nextRaw, StringComparison.Ordinal))
                return true;

            if (await _metadataEditorService.EditTagAsync(track.Id, tag => tag.Lyrics = nextRaw, ct))
                return true;

            _logger.LogWarning("Failed to embed lyrics for track {Path}", track.Path);
            return false;
        }
        private static LyricsType ResolveType(string? rawLyrics, LyricsType fallback) =>
            string.IsNullOrEmpty(rawLyrics)
                ? fallback
                : ResolveType(LyricsParser.Parse(rawLyrics));
        private static LyricsType ResolveType(ParsedLyrics parsed) =>
            parsed.HasWordSync ? LyricsType.enhanced
            : parsed.IsSynced ? LyricsType.synced
                               : LyricsType.plain;

        private async Task<string?> ReadExternalFileAsync(string trackPath, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(trackPath)) return null;
            if (!File.Exists(trackPath)) return null;
            return await File.ReadAllTextAsync(trackPath, ct);
        }

        private async Task<string?> ReadEmbeddedLyricsAsync(string trackPath, CancellationToken ct)
        {
            return await Task.Run(() =>
            {
                try
                {
                    using var f = TagLib.File.Create(trackPath);
                    return f.Tag.Lyrics;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to read lyrics from file {Path}", trackPath);
                    return null;
                }
            }, ct);
        }

        private ParsedLyrics UpdateCache(ParsedLyrics p, int id, string path, long ticks)
        {
            _cachedTrackId = id;
            _cachedPath = path;
            _cachedTicks = ticks;
            _current = p;

            return p;
        }

        private void RegisterLyricsForTrack(int trackId, string tag, LyricsType type, LyricsOrigin origin, string provider, string? userEditedLyrics = null)
        {
            var existing = _lyricsLibrary.Lyrics.FirstOrDefault(l => l.TrackId == trackId && l.Provider == provider && l.Origin == origin);

            if (existing is not null)
            {
                existing.Tag = tag;
                existing.Type = type;
                existing.LyricsText = userEditedLyrics;

                return;
            }


            var newLyrics = new lyricsModel
            {
                Id = _lyricsLibrary.GenerateLyricsId(),
                TrackId = trackId,
                Tag = tag,
                Origin = origin,
                Type = type,
                Provider = provider,
                LyricsText = origin == LyricsOrigin.Manual ? userEditedLyrics : null,
            };

            _lyricsLibrary.Lyrics.Add(newLyrics);
            _lyricsLibrary.TrackSelectedLyrics[trackId] = newLyrics.Id;
        }

        #endregion
    }

    #region Models
    public sealed record LyricsRef(int TrackId, int LyricsId);
    public sealed record LyricsEdit(
        IReadOnlyList<LyricsRef> Sources,
        string Tag,
        LyricsOrigin Origin,
        string? Provider,
        string? RawLyrics,
        bool Delete
        );
    public sealed record TrackLyricsResult(
        ParsedLyrics ParsedLyrics,
        IReadOnlyList<lyricsModel> AvailableLyrics,
        lyricsModel? ActiveLyrics
    )
    {
        public static TrackLyricsResult Empty => new(ParsedLyrics.Empty, Array.Empty<lyricsModel>(), null);
    }
    #endregion
}
