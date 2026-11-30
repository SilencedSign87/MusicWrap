using MusicWrap.UI.ViewModels;
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace MusicWrap.UI.Features.Playback.Views
{
    /// <summary>
    /// Lógica de interacción para NowPlayingPage.xaml
    /// </summary>
    public partial class NowPlayingPage : UserControl
    {
        private const double MinInfoWidth = 200;
        private const double MinInfoHeight = 130;
        private const double DefaultAspectRatio = 1.0;

        private double _artworkAspectRatio = DefaultAspectRatio;

        public NowPlayingPage(PlayerViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
            Loaded += (_, _) => UpdateViewLayout();
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);

            UpdateViewLayout();
        }
        private void ArtworkImage_TargetUpdated(object sender, DataTransferEventArgs e)
        {
            if (sender is not Image image)
                return;

            _artworkAspectRatio = GetAspectRatio(image.Source);
            UpdateViewLayout();
        }

        private void UpdateViewLayout()
        {
            double width = ActualWidth;
            double height = ActualHeight;

            if (width <= 0 || height <= 0)
                return;

            InfoBorder.Width = double.NaN;
            InfoBorder.Height = double.NaN;

            double containerAspectRatio = width / height;

            if (containerAspectRatio > _artworkAspectRatio)
            {
                double spareWidth = width - height * _artworkAspectRatio;
                if (spareWidth >= MinInfoWidth)
                {
                    ShowInfo(Dock.Right);  
                    InfoBorder.Width = spareWidth;
                    return;
                }
            }
            else
            {
                double spareHeight = height - width / _artworkAspectRatio;
                if (spareHeight >= MinInfoHeight)
                {
                    ShowInfo(Dock.Bottom);
                    InfoBorder.Height = spareHeight;
                    return;
                }
            }

            InfoBorder.Visibility = Visibility.Collapsed;
        }

        private void ShowInfo(Dock dock)
        {
            DockPanel.SetDock(InfoBorder, dock);
            InfoBorder.Visibility = Visibility.Visible;
        }

        private static double GetAspectRatio(ImageSource? source)
        {
            if (source is null || source.Width <= 0 || source.Height <= 0)
                return DefaultAspectRatio;

            return source.Width / source.Height;
        }
    }
    internal enum LayoutMode
    {
        Portrait,
        Square,
        Landscape
    }
}
