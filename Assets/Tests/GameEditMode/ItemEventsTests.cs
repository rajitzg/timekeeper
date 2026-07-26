using NUnit.Framework;
using UnityEngine;

public class ItemEventsTests
{
    [Test]
    public void Raise_BossKey_InvokesBossKeyUsed()
    {
        bool invoked = false;
        void Handler(ItemUseAttempt attempt) => invoked = true;

        ItemEvents.BossKeyUsed += Handler;
        try
        {
            var attempt = new ItemUseAttempt { User = null, Success = false };
            ItemEvents.Raise(ItemId.BossKey, attempt);
            Assert.IsTrue(invoked);
        }
        finally
        {
            ItemEvents.BossKeyUsed -= Handler;
        }
    }

    [Test]
    public void Raise_Key_DoesNotInvokeBossKeyUsed()
    {
        bool invoked = false;
        void Handler(ItemUseAttempt attempt) => invoked = true;

        ItemEvents.BossKeyUsed += Handler;
        try
        {
            ItemEvents.Raise(ItemId.Key, new ItemUseAttempt());
            Assert.IsFalse(invoked);
        }
        finally
        {
            ItemEvents.BossKeyUsed -= Handler;
        }
    }
}
