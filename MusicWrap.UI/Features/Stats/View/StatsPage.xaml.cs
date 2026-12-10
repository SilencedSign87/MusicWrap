using MusicWrap.UI.Controls.Models;
using MusicWrap.UI.Features.Stats.ViewModels;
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
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace MusicWrap.UI.Features.Stats.View
{
    /// <summary>
    /// Lógica de interacción para StatsPage.xaml
    /// </summary>
    public partial class StatsPage : UserControl
    {
        private readonly StatsViewModel _viewModel;
        private const double widthThreshold = 800;

        public StatsPage(StatsViewModel viewmodel)
        {
            InitializeComponent();
            DataContext = viewmodel;
            _viewModel = viewmodel;

            SizeChanged += StatsPage_SizeChanged;
            Unloaded += StatsPage_Unloaded;
        }

        private void StatsPage_Unloaded(object sender, RoutedEventArgs e)
        {
            SizeChanged -= StatsPage_SizeChanged;
        }

        private void StatsPage_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (e.NewSize.Width < widthThreshold && _viewModel.Columns != 1)
            {
                _viewModel.Columns = 1;
            }
            else if (e.NewSize.Width >= widthThreshold && _viewModel.Columns != 2)
            {
                _viewModel.Columns = 2;
            }
        }
    }
}
