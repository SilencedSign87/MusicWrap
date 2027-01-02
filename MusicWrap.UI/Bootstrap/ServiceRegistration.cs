using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MusicWrap.Core.DI;
using MusicWrap.Core.Saving;
using MusicWrap.Core.Threading;
using MusicWrap.UI.Features.Activity.Viewmodel;
using MusicWrap.UI.Features.Library.Services;
using MusicWrap.UI.Features.Library.ViewModels;
using MusicWrap.UI.Features.Library.Views;
using MusicWrap.UI.Features.Lyrics.Viewmodel;
using MusicWrap.UI.Features.Metadata.Services;
using MusicWrap.UI.Features.Metadata.Viewmodels;
using MusicWrap.UI.Features.Playback.ViewModels;
using MusicWrap.UI.Features.Playback.Views;
using MusicWrap.UI.Features.Playlist.ViewModels;
using MusicWrap.UI.Features.Playlist.Views;
using MusicWrap.UI.Features.Providers.Models;
using MusicWrap.UI.Features.Providers.ViewModels;
using MusicWrap.UI.Features.Providers.ViewModels.Youtube;
using MusicWrap.UI.Features.Providers.Views;
using MusicWrap.UI.Features.Providers.Views.Youtube;
using MusicWrap.UI.Features.Settings.ViewModels;
using MusicWrap.UI.Features.Settings.Views;
using MusicWrap.UI.Features.Stats.View;
using MusicWrap.UI.Features.Stats.ViewModels;
using MusicWrap.UI.Services;
using MusicWrap.UI.Shared.Controls.ViewModel;
using MusicWrap.UI.Shared.Services;
using MusicWrap.UI.Shell.Dialogs;
using MusicWrap.UI.Shell.Tray;
using MusicWrap.UI.Shell.ViewModel;
using MusicWrap.UI.Shell.Windows;
using MusicWrap.UI.ViewModels;
using Serilog;

namespace MusicWrap.UI.Bootstrap;

public static class ServiceRegistration
{
    public static void AddAppServices(this IServiceCollection services)
    {
        // Core implementation
        services.AddMusicWrapCore();

        // Logging
        services.AddLogging(loggingBuilder =>
                   {
                       loggingBuilder.ClearProviders();
                       loggingBuilder.AddSerilog(dispose: true);
                   });

        services.AddSingleton<IUIDispatcher, UIDispatcher>();
        services.AddSingleton<IwindowsImageService, ImageService>();
        services.AddSingleton<TrayService>();
        services.AddSingleton<GlobalHotkeyService>();
        services.AddSingleton<WindowManagerService>();
        services.AddSingleton<TrackActionService>();
        services.AddSingleton<ThemeService>();
        services.AddSingleton<TaskbarController>();

        // Workspaces
        services.AddSingleton<LibraryWorkspace>();
        services.AddScoped<YoutubeWorkspace>();
        services.AddScoped<MetadataEditorWorkspace>();

        // View Models
        services.AddTransient<MainPlayerViewModel>();
        services.AddTransient<DirectoriesManagerViewModel>();
        services.AddTransient<SettingsGeneralViewModel>();
        services.AddTransient<LibraryViewModel>();
        services.AddTransient<AlbumTracksViewModel>();
        services.AddTransient<PlaylistViewModel>();
        services.AddTransient<ServicePageViewModel>();
        services.AddTransient<SettingsIndexViewModel>();
        services.AddTransient<SettingsYoutubeViewModel>();
        services.AddSingleton<QueueViewModel>();
        services.AddTransient<DeviceViewModel>();
        services.AddSingleton<PlayerViewModel>();
        services.AddSingleton<VolumeControlViewModel>();
        services.AddSingleton<CommandPaletteViewModel>();
        services.AddTransient<TaskbarIconViewModel>();
        services.AddTransient<DJControlViewModel>();
        services.AddTransient<LibraryEntryDetailPanelViewModel>();
        services.AddTransient<LibraryEntryAlbumViewModel>();
        services.AddTransient<LibraryEntryTracksViewModel>();
        services.AddTransient<ActivityCenterViewModel>();
        services.AddTransient<TrackInformationViewModel>();
        services.AddTransient<NowPlayingViewModel>();
        services.AddTransient<FullscreenWindowViewModel>();
        services.AddSingleton<LyricsViewModel>();
        services.AddTransient<StatsViewModel>();

        // youtube scoped vms
        services.AddScoped<YoutubeIndexViewModel>();
        services.AddTransient<YoutubeArtistViewModel>();
        services.AddTransient<YoutubeAlbumViewModel>();
        services.AddTransient<YoutubePlaylistViewModel>();
        

        // Metadata Editor scoped vms
        services.AddScoped<InformationWindowViewModel>();
        services.AddScoped<MetadataGeneralViewmodel>();
        services.AddScoped<MetadataArtworkEditorViewmodel>();
        services.AddScoped<MetadataEditorViewmodel>();
        services.AddScoped<MetadataLyricsEditorViewmodel>();

        // UI
        services.AddTransient<ShellWindow>();
        services.AddTransient<MainPlayer>();
        services.AddTransient<CompactPlayer>();
        services.AddTransient<FullScreenWindow>();
        services.AddTransient<TrayFlyoutWindow>();
        services.AddSingleton<ContextMenuFactory>();

        services.AddTransient<SettingsWindow>();
        services.AddTransient<SettingsGeneralPage>();
        services.AddTransient<SettingsDirectoriesManagerPage>();
        services.AddTransient<DevicePage>();
        services.AddTransient<AboutPage>();
        services.AddTransient<SettingsYoutubeProviderPage>();

        services.AddTransient<InformationWindow>();
        services.AddTransient<PlaylistManagerWindow>();
        services.AddTransient<QueueListPage>();
        services.AddTransient<TrackInformationPage>();

        services.AddTransient<PlayerPage>();
        services.AddTransient<LibraryPage>();
        services.AddTransient<PlaylistPage>();
        services.AddTransient<ServicesPage>();
        services.AddTransient<NowPlayingPage>();
        services.AddTransient<StatsPage>();

        services.AddTransient<YoutubeProviderPage>();
        services.AddTransient<YoutubeArtistPage>();
        services.AddTransient<YoutubeAlbumPage>();
        services.AddTransient<YoutubePlaylistPage>();

        // Startup
        services.AddSingleton<IStartupInitializer>(sp => sp.GetRequiredService<ThemeService>());
        services.AddSingleton<IStartupInitializer>(sp => new StartupWarmup(sp, typeof(ISaveCoordinator)));
        services.AddSingleton<IStartupInitializer>(sp => new StartupWarmup(sp, typeof(PlayerViewModel)));
    }
}
