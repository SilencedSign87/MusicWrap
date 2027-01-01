namespace MusicWrap.Core.Threading
{
    public interface IStartupInitializer
    {
        void Initialize();
    }

    public interface IBackgroundStartupInitializer : IStartupInitializer { }
}
