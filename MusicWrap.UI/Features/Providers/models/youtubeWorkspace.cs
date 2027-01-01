using CommunityToolkit.Mvvm.ComponentModel;
using System.Windows;

namespace MusicWrap.UI.Features.Providers.Models
{
    public sealed partial class YoutubeWorkspace : ObservableObject
    {
        [ObservableProperty] public partial bool IsLoading { get; set; } = false;
    }
}
