using MusicWrap.UI.Features.Library.ViewModels;
using System.Windows;
using System.Windows.Controls;

namespace MusicWrap.UI.Features.Library.Views
{
    public partial class LibraryEntryAlbumsView : UserControl
    {

        public LibraryEntryAlbumsView()
        {
            InitializeComponent();
        }

        private void CloseTracksButton_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is LibraryEntryAlbumViewModel viewModel)
                viewModel.CollapseAlbum();
        }
    }
}
