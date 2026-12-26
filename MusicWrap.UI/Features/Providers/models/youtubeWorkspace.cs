using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Text;

namespace MusicWrap.UI.Features.Providers.models
{
    public sealed partial class YoutubeWorkspace : ObservableObject
    {
        [ObservableProperty] public partial bool IsLoading { get; set; } = false;

    }
}
