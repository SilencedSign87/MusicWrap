using CommunityToolkit.Mvvm.ComponentModel;
using MusicWrap.Core.Services.YoutubeMusic;
using MusicWrap.UI.Features.Providers.models;

namespace MusicWrap.UI.Features.Providers.ViewModels.Youtube
{
    public partial class YoutubeArtistViewModel : ObservableObject
    {
        private readonly YoutubeMusicEngine _ytmEngine;
        private readonly YoutubeWorkspace _workspace;

        public YoutubeArtistViewModel(YoutubeMusicEngine ytmEngine, YoutubeWorkspace workspace)
        {
            _ytmEngine = ytmEngine;
            _workspace = workspace;
        }

        public async Task LoadAsync(string artist, CancellationToken cancellationToken = default)
        {
           
        }

    }
}
