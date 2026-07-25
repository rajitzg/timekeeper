public interface IUnlockable
{
    bool IsLocked { get; }
    void Unlock();
}
