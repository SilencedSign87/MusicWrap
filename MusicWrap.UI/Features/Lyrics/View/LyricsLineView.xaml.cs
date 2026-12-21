using Microsoft.Extensions.DependencyInjection;
using MusicWrap.Core.Services.Lyrics;
using MusicWrap.UI.Features.Lyrics.Viewmodel;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MusicWrap.UI.Features.Lyrics.View
{
    public partial class LyricsLineView : UserControl
    {
        private const double DimWordOpacity = 0.25;
        private const int WordAnimationDuration = 100;
        private const int FadeOutDuration = 120;
        private const int FadeInDuration = 180;

        private readonly LyricsViewModel _viewModel;
        private Window? _hostWindow;
        private bool _isActive;
        private int _renderVersion;

        private Brush? _dimBrush;
        private Brush? _activeBrush;

        public LyricsLineView()
        {
            InitializeComponent();
            _viewModel = App.Services.GetRequiredService<LyricsViewModel>();
            DataContext = _viewModel;

            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            IsVisibleChanged += OnVisibilityChanged;
        }

        #region Dependency Properties

        public TextAlignment LyricsAlignment
        {
            get { return (TextAlignment)GetValue(LyricsAlignmentProperty); }
            set { SetValue(LyricsAlignmentProperty, value); }
        }
        public static readonly DependencyProperty LyricsAlignmentProperty =
            DependencyProperty.Register(nameof(LyricsAlignment), typeof(TextAlignment), typeof(LyricsLineView), new PropertyMetadata(TextAlignment.Left));

        #endregion

        #region Events
        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _viewModel.PropertyChanged -= OnViewmodelPropertyChanged;
            _viewModel.PropertyChanged += OnViewmodelPropertyChanged;

            _hostWindow = Window.GetWindow(this);
            if (_hostWindow is not null)
            {
                _hostWindow.IsVisibleChanged -= OnHostWindowIsVisibleChanged;
                _hostWindow.IsVisibleChanged += OnHostWindowIsVisibleChanged;
            }

            UpdateActivation();
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => RenderCurrentLine(animate: false)));
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            _viewModel.PropertyChanged -= OnViewmodelPropertyChanged;

            if (_hostWindow is not null)
            {
                _hostWindow.IsVisibleChanged -= OnHostWindowIsVisibleChanged;
                _hostWindow = null;
            }

            _renderVersion++;
            FadeHost.BeginAnimation(OpacityProperty, null);
            _activeBrush?.BeginAnimation(SolidColorBrush.OpacityProperty, null);

            SetActive(false);

        }

        private void OnVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!IsVisible) return;
            RenderCurrentLine(animate: false);
        }

        private void OnViewmodelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case nameof(LyricsViewModel.ActiveIndex):
                case nameof(LyricsViewModel.Lyrics):
                    RenderCurrentLine(animate: true);
                    break;
                case nameof(LyricsViewModel.ActiveWordIndex):
                    UpdateActiveWordBrushes();
                    break;
            }
        }

        private void OnHostWindowIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e) => UpdateActivation();


        #endregion

        #region Internal
        private void UpdateActivation() => SetActive(_hostWindow is { IsVisible: true });
        private void SetActive(bool active)
        {
            if (_isActive == active) return;
            _isActive = active;

            if (active) _viewModel.Activate();
            else _viewModel.Deactivate();
        }
        private LyricsLine? GetActiveLine()
        {
            if (!_viewModel.HasSyncedLyrics) return null;

            var lines = _viewModel.Lines;
            int index = _viewModel.ActiveIndex;
            return index >= 0 && index < lines.Count ? lines[index] : null;
        }

        private void RenderCurrentLine(bool animate)
        {
            //Debug.WriteLine($"[LyricsLineView] ActiveIndex changed to {_viewModel.ActiveIndex}, ActiveWordIndex: {_viewModel.ActiveWordIndex}, Animated: {animate}, Version: {_renderVersion}");

            LyricsLine? line = GetActiveLine();
            int version = ++_renderVersion;

            if (!animate || !IsVisible)
            {
                FadeHost.BeginAnimation(OpacityProperty, null);
                ApplyLine(line);
                FadeHost.Opacity = 1.0;
                return;
            }

            var fadeOut = new DoubleAnimation(FadeHost.Opacity, 0d,
                TimeSpan.FromMilliseconds(FadeOutDuration))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
                FillBehavior = FillBehavior.HoldEnd
            };

            fadeOut.Completed += (_, _) =>
            {
                if (version != _renderVersion) return;

                ApplyLine(line);
                if (version != _renderVersion) return;

                var fadeIn = new DoubleAnimation(1d,
                    TimeSpan.FromMilliseconds(FadeInDuration))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
                    FillBehavior = FillBehavior.HoldEnd
                };
                fadeIn.Completed += (_, _) =>
                {
                    if (version != _renderVersion) return;
                    FadeHost.BeginAnimation(OpacityProperty, null);
                    FadeHost.Opacity = 1.0;
                };

                FadeHost.BeginAnimation(OpacityProperty, fadeIn);
            };

            FadeHost.BeginAnimation(OpacityProperty, fadeOut);
        }

        private void ApplyLine(LyricsLine? line)
        {
            LineText.Inlines.Clear();

            if (line is null)
            {
                LineText.Inlines.Add(new Run(string.Empty));
                return;
            }

            if (line.HasWordSync)
            {
                SyncWordBrushes(LineText.Foreground);
                foreach (var word in line.Words)
                    LineText.Inlines.Add(new Run(word.Text) { Foreground = _dimBrush });

                ApplyWordBrushes();
            }
            else
            {
                LineText.Inlines.Add(new Run(line.Text));
            }
        }

        private void UpdateActiveWordBrushes()
        {
            var line = GetActiveLine();
            if (line is null || !line.HasWordSync) return;
            if (LineText.Inlines.Count != line.Words.Count) return;

            ApplyWordBrushes();
        }

        private void ApplyWordBrushes()
        {
            SyncWordBrushes(LineText.Foreground);
            int activeWord = _viewModel.ActiveWordIndex;

            int wordIndex = 0;

            foreach (Inline inline in LineText.Inlines)
            {
                if (inline is not Run run)
                    continue;

                run.Foreground = wordIndex < activeWord
                    ? LineText.Foreground
                    : wordIndex == activeWord
                        ? _activeBrush
                        : _dimBrush;

                wordIndex++;
            }

            if (activeWord >= 0)
                AnimateActiveWord();
        }

        private void SyncWordBrushes(Brush source)
        {
            var color = (source as SolidColorBrush)?.Color ?? Colors.White;
            _dimBrush = new SolidColorBrush(color) { Opacity = DimWordOpacity };
            _activeBrush = new SolidColorBrush(color) { Opacity = 1.0 };
        }

        private void AnimateActiveWord()
        {
            if (_activeBrush is null) return;

            _activeBrush.BeginAnimation(SolidColorBrush.OpacityProperty, null);
            _activeBrush.Opacity = 1.0;
            _activeBrush.BeginAnimation(
                SolidColorBrush.OpacityProperty,
                new DoubleAnimation
                {
                    From = DimWordOpacity,
                    To = 1.0,
                    Duration = TimeSpan.FromMilliseconds(WordAnimationDuration),
                    FillBehavior = FillBehavior.Stop
                });
        }
        #endregion
    }
}
