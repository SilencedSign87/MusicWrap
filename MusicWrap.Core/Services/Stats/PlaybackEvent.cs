namespace MusicWrap.Core.Services.Stats
{
    public enum PlaybackEventType : byte
    {
        TrackStarted = 1,
        TrackPaused = 2,
        TrackResumed = 3,
        TrackSeeked = 4,
        TrackCompleted = 5,
        TrackSkipped = 6
    }

    public sealed record PlaybackEvent(
       PlaybackEventType Type,
       int TrackId,
       long Timestamp,
       long? PositionMs = null)
    {
        public static PlaybackEvent Create(
            PlaybackEventType type,
            int trackId,
            long? positionMs = null)
        {
            return new PlaybackEvent(
                type,
                trackId,
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                positionMs);
        }
    }
}