using System;
using System.Collections.Generic;
using System.Text;

namespace MusicWrap.UI.Features.Providers.Models;

public sealed record NumberedTrack(int Number, Core.Services.YoutubeMusic.Models.Song Song);
