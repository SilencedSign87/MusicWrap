using CommunityToolkit.Mvvm.ComponentModel;
using MusicWrap.Core.Services.Youtube;
using MusicWrap.UI.Features.Providers.models;
using System;
using System.Collections.Generic;
using System.Text;
using YouTubeMusicAPI.Models.Info;
using YouTubeMusicAPI.Models.Search;

namespace MusicWrap.UI.Features.Providers.ViewModels.Youtube
{
    public partial class YoutubeArtistViewModel : ObservableObject
    {
        private readonly YoutubeMusicEngine _ytmEngine;
        private readonly YoutubeWorkspace _workspace;

        [ObservableProperty] public partial ArtistInfo? Artist { get; set; }

        public YoutubeArtistViewModel(YoutubeMusicEngine ytmEngine, YoutubeWorkspace workspace)
        {
            _ytmEngine = ytmEngine;
            _workspace = workspace;
        }

        public async Task LoadAsync(ArtistSearchResult artist, CancellationToken cancellationToken = default)
        {
            _workspace.IsLoading = true;
            try
            {
                Artist = await _ytmEngine.GetArtistInfoAsync(artist.Id, cancellationToken);
            }
            finally
            {
                _workspace.IsLoading = false;
            }
        }

    }
}
