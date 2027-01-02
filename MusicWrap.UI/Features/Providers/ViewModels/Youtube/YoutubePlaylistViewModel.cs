using CommunityToolkit.Mvvm.ComponentModel;
using MusicWrap.Core.Services.Contracts;
using MusicWrap.Core.Services.YoutubeMusic;
using MusicWrap.Core.Services.YoutubeMusic.Models;
using MusicWrap.UI.Features.Providers.Models;

namespace MusicWrap.UI.Features.Providers.ViewModels.Youtube;

public partial class YoutubePlaylistViewModel : ObservableObject
{
    private readonly YoutubeMusicEngine _ytmEngine;
    private readonly YoutubeWorkspace _workspace;

    [ObservableProperty] public partial Core.Services.YoutubeMusic.Models.Playlist? CurrentPlaylist { get; set; }
    [ObservableProperty] public partial IReadOnlyList<NumberedTrack> Tracks { get; set; } = [];


    public YoutubePlaylistViewModel(YoutubeMusicEngine ytmEngine, YoutubeWorkspace workspace)
    {
        _ytmEngine = ytmEngine;
        _workspace = workspace;
    }

    public async Task LoadAsync(string playlistId, CancellationToken ct = default)
    {
        _workspace.IsLoading = true;

        CurrentPlaylist = null;
        Tracks = [];

        try
        {
            var result = await _ytmEngine.GetPlaylistAsync(playlistId, ct);

            if (result is Some<YoutubeMusicPlaylistResult>(var playlistPage))
            {
                CurrentPlaylist = playlistPage.Playlist;
                Tracks = [.. playlistPage.Songs.Select((song, index) => new NumberedTrack(index + 1, song))];
            }
        }
        finally
        {
            _workspace.IsLoading = false;
        }
    }
}
