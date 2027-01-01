using CommunityToolkit.Mvvm.ComponentModel;

namespace MusicWrap.UI.Features.Providers.Models;

public sealed partial class YoutubeWorkspace : ObservableObject
{
    [ObservableProperty] public partial bool IsLoading { get; set; } = false;

    public event EventHandler<YoutubeNavigation>? NavigationRequested;

    public void Navigate(YoutubePageType page, string? id = null)
        => NavigationRequested?.Invoke(this, new YoutubeNavigation(page, id));
}

public enum YoutubePageType
{
    Search,
    Artist,
    Album,
}

public sealed record YoutubeNavigation(YoutubePageType Page, string? Id = null);
