using CommunityToolkit.Mvvm.ComponentModel;
using MusicWrap.Core.Services.Library;
using MusicWrap.Data.Library.Models;

namespace MusicWrap.UI.Features.Metadata.Services
{
    public sealed partial class MetadataEditorWorkspace : ObservableObject
    {
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsSingleTrack))]
        public partial IReadOnlyList<int> TrackIds { get; set; } = [];
        public bool IsSingleTrack => TrackIds.Count == 1;
    }
}
