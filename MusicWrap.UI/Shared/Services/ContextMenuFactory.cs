using MusicWrap.Core.Services.Playlists;
using MusicWrap.UI.Controls.Models;
using MusicWrap.UI.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MusicWrap.UI.Shared.Services
{
    public enum ContextMenuType
    {
        None = 0,
        Playback = 1 << 0,   // Play now / Play next
        //QueuePlayback = 1 << 1,   // Play now / Play next with queue index
        AddToQueue = 1 << 2,
        AddToPlaylist = 1 << 3,
        TrackProperties = 1 << 4,
        ShowInExplorer = 1 << 5,
        //RemoveFromQueue = 1 << 6,
        //MoveToLast = 1 << 7,
        RemoveFromLibrary = 1 << 8,

        Standard = Playback | AddToQueue | AddToPlaylist | TrackProperties | ShowInExplorer,
        //Queue = QueuePlayback | AddToPlaylist | RemoveFromQueue | MoveToLast,
    }
    public sealed record ExtraMenuItem(
        string Header,
        string IconGlyph,
        ICommand Command,
        object? CommandParameter = null
        );
    public sealed class ContextMenuFactory
    {
        private readonly TrackActionService _actions;
        private readonly IPlaylistService _playlistService;
        private readonly WindowManagerService _windowManager;

        public ContextMenuFactory(TrackActionService actions, IPlaylistService playlistService, WindowManagerService windowManager)
        {
            _actions = actions;
            _playlistService = playlistService;
            _windowManager = windowManager;
        }

        public ContextMenu Create(TracksView view, ContextMenuType type, IReadOnlyList<ExtraMenuItem>? extras = null) => Create(view.GetSelectedTrackIds, type, extras);

        public ContextMenu Create(Func<List<int>> getSelectedIds, ContextMenuType type, IReadOnlyList<ExtraMenuItem>? extras = null)
        {
            var menu = new ContextMenu();
            Populate(menu.Items, getSelectedIds, type, extras);
            return menu;
        }

        public void Populate(ItemCollection items, Func<List<int>> getSelectedIds, ContextMenuType type, IReadOnlyList<ExtraMenuItem>? extras = null)
        {
            if (type.HasFlag(ContextMenuType.Playback))
            {
                Add(items, "Play now", "\uE768", () => WithSelection(getSelectedIds, _actions.PlayNow));
                Add(items, "AddMenuItem to next", "\xE97A", () => WithSelection(getSelectedIds, _actions.PlayNext));
            }

            if (type.HasFlag(ContextMenuType.AddToQueue))
                Add(items, "AddMenuItem to queue", "\uE710", () => WithSelection(getSelectedIds, _actions.AddToQueue));

            if (type.HasFlag(ContextMenuType.AddToPlaylist))
            {
                if (items.Count > 0)
                    items.Add(new Separator());
                items.Add(CreateAddToPlaylistMenuItem(getSelectedIds));
            }

            if (extras is { Count: > 0 })
            {
                items.Add(new Separator());
                foreach (var extra in extras)
                    items.Add(new MenuItem { Header = extra.Header, Icon = Icon(extra.IconGlyph), Command = extra.Command, CommandParameter = extra.CommandParameter });
            }

            if (type.HasFlag(ContextMenuType.TrackProperties))
            {
                if (items.Count > 0)
                    items.Add(new Separator());
                Add(items, "Properties", "\uE90F", () => WithSelection(getSelectedIds, t => _actions.ShowTrackInformationDialog(t, 0)));
            }

            if (type.HasFlag(ContextMenuType.ShowInExplorer))
            {
                if (items.Count > 0)
                    items.Add(new Separator());
                Add(items, "Show in file explorer", "\uEC50", () => WithSelection(getSelectedIds, _actions.ShowInFileExplorer));
            }

            if (type.HasFlag(ContextMenuType.RemoveFromLibrary))
                Add(items, "Remove from library", "\uE738", () => WithSelection(getSelectedIds, _actions.RemoveFromLibrary));
        }

        public MenuItem CreateAddToPlaylistMenuItem(Func<List<int>> selectedIds)
        {
            var menu = new MenuItem { Header = "AddMenuItem to Playlist", Icon = Icon("\uE142") };

            var newPlaylistItem = new MenuItem { Header = "New Playlist", Icon = Icon("\uE710") };
            newPlaylistItem.Click += (_, _) => _windowManager.LaunchNewPlaylistWindow(selectedIds());
            menu.Items.Add(newPlaylistItem);
            menu.Items.Add(new Separator());

            menu.SubmenuOpened += (_, _) => PopulatePlaylists(menu, selectedIds);

            return menu;

        }
        public static void AddMenuItem(ContextMenu menu, string header, string glyph, Action onClick)
        {
            var item = new MenuItem
            {
                Header = header,
                Icon = new TextBlock
                {
                    Text = glyph,
                    FontFamily = new FontFamily("Segoe Fluent Icons"),
                    FontSize = 16,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                }
            };
            item.Click += (_, _) => onClick();
            menu.Items.Add(item);
        }

        #region internal
        private void PopulatePlaylists(MenuItem menu, Func<List<int>> selectedIds)
        {
            while (menu.Items.Count > 2)
                menu.Items.RemoveAt(menu.Items.Count - 1);

            var trackids = selectedIds();

            if (trackids.Count == 0)
                return;

            foreach (var item in _playlistService.GetMenuItems(trackids))
            {
                var checkItem = new MenuItem
                {
                    Header = item.Name,
                    IsCheckable = true,
                    IsChecked = item.IsChecked,
                    StaysOpenOnClick = true,
                };
                checkItem.Checked += (_, _) =>
                {
                    _playlistService.SetTracksInPlaylist(trackids, item.PlaylistId, true);
                    PopulatePlaylists(menu, selectedIds); // trigger a refresh
                };
                checkItem.Unchecked += (_, _) =>
                {
                    _playlistService.SetTracksInPlaylist(trackids, item.PlaylistId, false);
                    PopulatePlaylists(menu, selectedIds); // trigger a refresh
                };

                menu.Items.Add(checkItem);
            }

        }
        private static void WithSelection(Func<List<int>> getSelectedIds, Action<List<int>> action)
        {
            var ids = getSelectedIds();

            if (ids.Count > 0)
                action(ids);
        }
        private static void Add(ItemCollection items, string header, string glyph, Action onClick)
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
        #endregion
    }
}
