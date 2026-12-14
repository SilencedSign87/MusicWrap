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

namespace MusicWrap.UI.Controls
{
    /// <summary>
    /// Lógica de interacción para IsPlayingIcon.xaml
    /// </summary>
    public partial class IsPlayingIcon : UserControl
    {
        private readonly Random _random = new();

        #region Dependency Properties

        public int BarCount
        {
            get { return (int)GetValue(BarCountProperty); }
            set { SetValue(BarCountProperty, value); }
        }

        public static readonly DependencyProperty BarCountProperty =
            DependencyProperty.Register(nameof(BarCount), typeof(int), typeof(IsPlayingIcon), 
                new FrameworkPropertyMetadata(5, FrameworkPropertyMetadataOptions.AffectsRender, OnBarCountChanged));

        #endregion

        public IsPlayingIcon()
        {
            InitializeComponent();

            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            SizeChanged += OnSizeChanged;
        }

        private static void OnBarCountChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            throw new NotImplementedException();
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            throw new NotImplementedException();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            throw new NotImplementedException();
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            throw new NotImplementedException();
        }
    }
}
