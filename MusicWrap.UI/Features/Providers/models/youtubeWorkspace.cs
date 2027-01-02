using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MusicWrap.Core.Services.YoutubeMusic.Models;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MusicWrap.UI.Features.Providers.Models;

public sealed partial class YoutubeWorkspace : ObservableObject
{
    [ObservableProperty] public partial bool IsLoading { get; set; } = false;

    public event EventHandler<YoutubeNavigation>? NavigationRequested;

    [RelayCommand]
    private void NavigateAlbum(string albumId)
        => NavigationRequested?.Invoke(this, new YoutubeNavigation(YoutubePageType.Album, albumId));

    [RelayCommand]
    private void NavigateArtist(string artistId)
        => NavigationRequested?.Invoke(this, new YoutubeNavigation(YoutubePageType.Artist, artistId));

    [RelayCommand]
    private void NavigatePlaylist(string playlistId)
        => NavigationRequested?.Invoke(this, new YoutubeNavigation(YoutubePageType.Playlist, playlistId));

    public void Navigate(YoutubePageType page, string? id = null)
        => NavigationRequested?.Invoke(this, new YoutubeNavigation(page, id));
}

public enum YoutubePageType
{
    Search,
    Artist,
    Album,
    Playlist
}

public sealed record YoutubeNavigation(YoutubePageType Page, string? Id = null);

public static class YoutubeModelsContextMenuFactory
{
    public static ContextMenu CreateFor(SearchItem item, YoutubeWorkspace workspace)
    {
        var menu = new ContextMenu();

        // generic commands
        AddMenuItem(menu.Items, "Play now", "\uE768", () => { });
        AddMenuItem(menu.Items, "Play next", "\xE97A", () => { });
        AddMenuItem(menu.Items, "Add to queue", "\xEE35", () => { });

        switch (item)
        {
            case Song song:

                AddMenuItem(menu.Items, "Download", "\xE896", () => { });

                if (song.Artists is not null && song.Artists.Count > 0)
                {
                    menu.Items.Add(new Separator());
                    var songartistmenuheader = new MenuItem { Header = "Open Artists", Icon = Icon("") };
                    menu.Items.Add(songartistmenuheader);

                    foreach (var artist in song.Artists)
                    {
                        AddMenuItem(songartistmenuheader.Items, artist.Name, "", () => workspace.Navigate(YoutubePageType.Artist, artist.Id));
                    }
                }
                if (song.Album is not null)
                {
                    menu.Items.Add(new Separator());
                    AddMenuItem(menu.Items, "Open Album", "", () => workspace.Navigate(YoutubePageType.Album, song.Album.Id));
                }
                break;
            case Album album:
                
                AddMenuItem(menu.Items, "Download", "\xE896", () => { });

                if (album.Artists is not null && album.Artists.Count > 0)
                {
                    menu.Items.Add(new Separator());
                    var albumartistmenuheader = new MenuItem { Header = "Open Artists", Icon = Icon("") };
                    menu.Items.Add(albumartistmenuheader);
                    foreach (var artist in album.Artists)
                    {
                        AddMenuItem(albumartistmenuheader.Items, artist.Name, "", () => workspace.Navigate(YoutubePageType.Artist, artist.Id));
                    }
                }
                break;
        }


        return menu;
    }

    private static void AddMenuItem(ItemCollection items, string header, string glyph, Action onClick)
    {
        var item = new MenuItem { Header = header, Icon = Icon(glyph) };

        item.Click += (_, _) => onClick();

        items.Add(item);
    }
    private static TextBlock Icon(string glyph, double fontSize = 16, VerticalAlignment verticalAlignment = VerticalAlignment.Center, HorizontalAlignment horizontalAlignment = HorizontalAlignment.Center) => new()
    {
        Text = glyph,
        FontFamily = new FontFamily("Segoe Fluent Icons"),
        FontSize = fontSize,
        VerticalAlignment = verticalAlignment,
        HorizontalAlignment = horizontalAlignment,
    };
}