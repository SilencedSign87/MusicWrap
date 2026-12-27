using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using MusicWrap.Core.Saving;
using MusicWrap.Core.Services.Playback;
using MusicWrap.Core.Services.Stats;
using MusicWrap.UI.Bootstrap;
using MusicWrap.UI.Helpers;
using MusicWrap.UI.Services;
using MusicWrap.UI.Shared.Services;
using Serilog;

namespace MusicWrap.UI
{
    public partial class App : Application
    {
        private static Mutex? _singleInstanceMutex;
        private const string AppUserModelId = "SilencedSign87.MusicWrap";
        public static IServiceProvider Services { get; private set; } = default!;

        public App()
        {
            Marshal.ThrowExceptionForHR(
                COMHelper.SetCurrentProcessExplicitAppUserModelID(AppUserModelId)
                );


            DispatcherUnhandledException += (_, e) =>
            {
                Log.Fatal(e.Exception, "Unhandled dispatcher exception");
                Log.CloseAndFlush();
            };

            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                Log.Fatal(e.ExceptionObject as Exception, "Unhandled AppDomain exception");
                Log.CloseAndFlush();
            };
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            SetDropDownMenuToBeRightAligned();
            _singleInstanceMutex = new Mutex(true, AppUserModelId, out bool createdNew);
            if (!createdNew)
            {
                Shutdown();
                return;
            }

            base.OnStartup(e);

            try
            {
                SplashScreen splash = new("Resources/SplashScreen.png");
                splash.Show(autoClose: false, topMost: true);

                Services = StartupOrquestrator.BuildServiceProvider();

                _ = StartupOrquestrator.InitializeAsync(Services, splash);
            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "Fatal error during application startup");
            }

        }
        protected override void OnExit(ExitEventArgs e)
        {
            try
            {
                if (Services is not null)
                {
                    var windowManager = Services.GetRequiredService<WindowManagerService>();
                    windowManager.IsShuttingDown = true;
                    // playback
                    Services.GetService<MusicPlayerService>()?.Dispose();


                    // UI
                    Services.GetService<TrayService>()?.Dispose();
                    Services.GetService<GlobalHotkeyService>()?.Dispose();
                    Services.GetService<TaskbarController>()?.Dispose();

                    // Flush
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                    Services.GetRequiredService<ISaveCoordinator>()
                            .FlushAsync(cts.Token)
                            .GetAwaiter().GetResult();

                    // Event Flush
                    Services.GetRequiredService<PlaybackHistoryService>()
                            .DisposeAsync()
                            .AsTask()
                            .GetAwaiter().GetResult();
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Error during shutdown");
            }
            finally
            {
                Log.Information("Exiting application...");
                Log.CloseAndFlush();
                base.OnExit(e);
            }
        }

        #region Internal

        private static void SetDropDownMenuToBeRightAligned()
        {
            var menuDropAlignmentField = typeof(SystemParameters).GetField("_menuDropAlignment", BindingFlags.NonPublic | BindingFlags.Static);
            Action setAlignmentValue = () =>
            {
                if (SystemParameters.MenuDropAlignment && menuDropAlignmentField != null) menuDropAlignmentField.SetValue(null, false);
            };

            setAlignmentValue();

            SystemParameters.StaticPropertyChanged += (sender, e) =>
            {
                setAlignmentValue();
            };
        }
        #endregion
    }

}




