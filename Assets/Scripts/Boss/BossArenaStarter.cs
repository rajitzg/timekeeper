using System.Collections;
using UnityEngine;

public class BossArenaStarter : MonoBehaviour
{
    [SerializeField] float introDelaySeconds = 1.75f;
    [SerializeField] GameObject bossRoot;
    [SerializeField] Timekeeper timekeeper;

    IEnumerator Start()
    {
        if (bossRoot != null)
            bossRoot.SetActive(false);

        yield return new WaitForSeconds(introDelaySeconds);

        if (bossRoot != null)
            bossRoot.SetActive(true);

        if (timekeeper == null)
            timekeeper = FindFirstObjectByType<Timekeeper>();

        timekeeper?.Reset();
        timekeeper?.BeginRun();
        SoundManager.Instance?.StartLevelAudio();
    }
}
