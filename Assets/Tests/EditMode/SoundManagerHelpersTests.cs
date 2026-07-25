using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class SoundManagerHelpersTests
{
    [Test]
    public void GetSyncedAmbienceTime_WrapsElapsedByClipLength()
    {
        Assert.AreEqual(0.5f, SoundManager.GetSyncedAmbienceTime(2.5f, 1f), 0.0001f);
        Assert.AreEqual(0f, SoundManager.GetSyncedAmbienceTime(3f, 1f), 0.0001f);
    }

    [Test]
    public void GetSyncedAmbienceTime_ZeroOrNegativeLength_ReturnsZero()
    {
        Assert.AreEqual(0f, SoundManager.GetSyncedAmbienceTime(1f, 0f));
        Assert.AreEqual(0f, SoundManager.GetSyncedAmbienceTime(1f, -1f));
    }

    [Test]
    public void NeedsAmbienceResync_RespectsThreshold()
    {
        Assert.IsFalse(SoundManager.NeedsAmbienceResync(0.50f, 0.51f, 0.02f));
        Assert.IsTrue(SoundManager.NeedsAmbienceResync(0.50f, 0.55f, 0.02f));
    }

    [Test]
    public void TryGetNamedClip_FindsAndMisses()
    {
        var map = new Dictionary<string, AudioClip>();
        Assert.IsFalse(SoundManager.TryGetNamedClip(map, "ui_click", out _));
    }

    [Test]
    public void TryGetNamedClip_HitRequiresNonNullClip()
    {
        var map = new Dictionary<string, AudioClip> { ["ui_click"] = null };
        Assert.IsFalse(SoundManager.TryGetNamedClip(map, "ui_click", out _));
    }

    [Test]
    public void TryGetNamedClip_ReturnsTrueForNonNullClip()
    {
        var clip = AudioClip.Create("t", 44100, 1, 44100, false);
        var map = new Dictionary<string, AudioClip> { ["ui_click"] = clip };
        Assert.IsTrue(SoundManager.TryGetNamedClip(map, "ui_click", out var result));
        Assert.AreSame(clip, result);
    }
}
