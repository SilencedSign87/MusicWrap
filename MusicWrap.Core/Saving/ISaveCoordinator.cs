using MusicWrap.Data.Infrastructure.Saving;

namespace MusicWrap.Core.Saving
{
    public interface ISaveCoordinator
    {
        void Enqueue(SaveKind kind);
        Task FlushAsync(CancellationToken ct = default);
    }
}
