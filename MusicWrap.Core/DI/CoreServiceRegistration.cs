using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MusicWrap.Core.Metadata;
using MusicWrap.Core.Queue;
using MusicWrap.Core.Saving;
using MusicWrap.Core.Services.Activity;
using MusicWrap.Core.Services.Contracts;
using MusicWrap.Core.Services.Images;
using MusicWrap.Core.Services.Library;
using MusicWrap.Core.Services.Lyrics;
using MusicWrap.Core.Services.Playback;
using MusicWrap.Core.Services.Playlists;
using MusicWrap.Core.Services.Search;
using MusicWrap.Core.Services.Stats;
using MusicWrap.Core.Services.YoutubeMusic;
using MusicWrap.Core.Sources.Contracts;
using MusicWrap.Core.Sources.Providers.Local;
using MusicWrap.Core.Sources.Providers.Queue;
using MusicWrap.Core.Sources.Providers.Runtime;
using MusicWrap.Core.Threading;
using MusicWrap.Data.Infrastructure;
using MusicWrap.Data.Library;
using MusicWrap.Data.Player;
using MusicWrap.Data.Playlist;
using MusicWrap.Data.User;

namespace MusicWrap.Core.DI
{
    public static class CoreServiceRegistration
    {
        public static IServiceCollection AddMusicWrapCore(this IServiceCollection services)
        {
            // Messenger
            services.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);

            // DataLayer
            services.AddSingleton<LibraryRepository>();
            services.AddSingleton(sp => sp.GetRequiredService<LibraryRepository>().Load());
            services.AddSingleton<LyricsRepository>();
            services.AddSingleton(sp => sp.GetRequiredService<LyricsRepository>().Load());
            services.AddSingleton<PlaybackRepository>();
            services.AddSingleton(sp => sp.GetRequiredService<PlaybackRepository>().Load());
            services.AddSingleton<UserSettingsRepository>();
            services.AddSingleton(sp => sp.GetRequiredService<UserSettingsRepository>().Load());
            services.AddSingleton<PlaylistRepository>();
            services.AddSingleton(sp => sp.GetRequiredService<PlaylistRepository>().Load());
            services.AddSingleton<ILibraryService, LibraryService>();

            // Http client
            services.AddHttpClient(LyricsWebSearchService.LRCLIBClientName, client =>
            {
                client.BaseAddress = new Uri("https://lrclib.net");
                client.DefaultRequestHeaders.UserAgent.ParseAdd(
                    "MusicWrap/0.1 (https://github.com/SilencedSign87/MusicWrap)"
                    );

            });

            services.AddHttpClient(YoutubeMusicEngine.YTMClientName, client =>
            {
                client.BaseAddress = new Uri(WebRemix.ApiBaseUrl);
                client.Timeout = TimeSpan.FromSeconds(15);
                client.DefaultRequestHeaders.UserAgent.ParseAdd(WebRemix.UserAgent);
                client.DefaultRequestHeaders.Add("X-Goog-Api-Format-Version", "1");
                client.DefaultRequestHeaders.Add("X-YouTube-Client-Name", WebRemix.ClientId);
                client.DefaultRequestHeaders.Add("X-YouTube-Client-Version", WebRemix.ClientVersion);
                client.DefaultRequestHeaders.Add("X-Origin", WebRemix.Origin);
                client.DefaultRequestHeaders.Referrer = new Uri(WebRemix.Referer);
            });

            // Core Services
            services.AddSingleton<ImageProcessor>();
            services.AddSingleton<ActivityService>();
            services.AddTransient<LibraryScanner>();
            services.AddTransient<LibraryIndexer>();
            services.AddSingleton<ISaveCoordinator, SaveScheduler>();
            services.AddSingleton<IMetadataAutocompleteService, MetadataAutocompleteService>();
            services.AddSingleton<MetadataEditorService>();
            services.AddTransient<LocalMetadataEditorService>();

            services.AddSingleton<IQueueManager, QueueManager>();
            services.AddSingleton<ILibraryIntegrityService, LibraryIntegrityService>();
            services.AddSingleton<SearchService>();
            services.AddSingleton<ISearchQueryProvider, SearchService>(
                sp => sp.GetRequiredService<SearchService>());
            services.AddSingleton<LyricsProviderService>();
            services.AddSingleton<LyricsWebSearchService>();
            services.AddSingleton<YoutubeMusicEngine>();

            // Providers
            services.AddTransient<IQueueItemPlaybackResolver, QueueItemPlaybackResolver>();
            services.AddSingleton<ITrackSourceProvider, LocalTrackSourceProvider>();
            services.AddSingleton<ITrackPlaybackResolver, TrackPlaybackResolver>();
            services.AddSingleton<IPlaylistService, PlaylistService>();

            // Player
            services.AddSingleton<MusicPlayerService>();


            // Startup Initializers
            services.AddSingleton<IStartupInitializer>(sp =>
                (IStartupInitializer)sp.GetRequiredService<MusicPlayerService>()
                );
            services.AddSingleton<IStartupInitializer>(sp =>
                (IStartupInitializer)sp.GetRequiredService<ILibraryIntegrityService>()
                );

            // stats
            var databasePath = Path.Combine(MusicWrapDirectories.ApplicationDirectory, "Stats", "playback_events.db");
            Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
            var connectionString = $"Data Source={databasePath};Pooling=True";

            services.AddSingleton<PlaybackHistoryWriter>(
                sp => new PlaybackHistoryWriter(connectionString, sp.GetRequiredService<ILogger<PlaybackHistoryWriter>>())
            );
            services.AddSingleton<PlaybackHistoryService>();
            services.AddSingleton<PlaybackStatsService>(
                sp => new PlaybackStatsService(connectionString, sp.GetRequiredService<ILogger<PlaybackStatsService>>(), sp.GetRequiredService<ILibraryService>())
             );


            return services;
        }
    }
}
