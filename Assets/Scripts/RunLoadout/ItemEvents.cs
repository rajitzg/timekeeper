using System;
using UnityEngine;

public enum ItemId
{
    Key = 0,
    TimeFreeze = 1,
    BossKey = 2
}

public sealed class ItemUseAttempt
{
    public Transform User;
    public bool Success;
}

public static class ItemEvents
{
    public static event Action<ItemUseAttempt> KeyUsed;
    public static event Action<ItemUseAttempt> TimeFreezeUsed;
    public static event Action<ItemUseAttempt> BossKeyUsed;

    public static void Raise(ItemId id, ItemUseAttempt attempt)
    {
        switch (id)
        {
            case ItemId.Key:
                KeyUsed?.Invoke(attempt);
                break;
            case ItemId.TimeFreeze:
                TimeFreezeUsed?.Invoke(attempt);
                break;
            case ItemId.BossKey:
                BossKeyUsed?.Invoke(attempt);
                break;
        }
    }
}
