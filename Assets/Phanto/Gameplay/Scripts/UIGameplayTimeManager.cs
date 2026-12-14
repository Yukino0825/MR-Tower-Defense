// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using System;
using UnityEngine;

/// <summary>
/// Manages time spent in gameplay, including highscore management
/// </summary>
[MetaCodeSample("Phanto")]
public class UIGameplayTimeManager : MonoBehaviour
{
    private const string HIGHSCORE_KEY = "PHANTO_HIGH_SCORE_";
    private const string TIMED_HIGHSCORE_KEY = "PHANTO_TIMED_DEFENSE_90S_SCORE_";
    private const string LEGACY_TIMED_HIGHSCORE_KEY = "PHANTO_TIMED_DEFENSE_SCORE_";
    private const string TEST_HIGHSCORE_KEY = "PHANTO_TIMED_DEFENSE_TEST_SCORE_";
    private const int MAX_HIGHSCORE = 3;
    private float[] bestTimes = { 300, 600, 900, 1100 };
    private float endTime;
    private bool registered;

    private float startTime;
    private string _rankingKey;

    private void Awake()
    {
        startTime = Time.unscaledTime;
        var timedDefense = gameObject.scene.name == "GameScene";
        _rankingKey = HIGHSCORE_KEY;
        if (timedDefense)
        {
            var waveManager = FindFirstObjectByType<Phantom.PhantomManager>();
            _rankingKey = waveManager?.CombatSeconds switch
            {
                Phantom.PhantomManager.FormalCombatSeconds => TIMED_HIGHSCORE_KEY,
                180f => LEGACY_TIMED_HIGHSCORE_KEY,
                _ => TEST_HIGHSCORE_KEY
            };
            bestTimes[MAX_HIGHSCORE] = float.MaxValue;
        }

        for (var i = 0; i < MAX_HIGHSCORE; i++)
        {
            // Timed defense has a fixed minimum duration. Old speedrun records are incomparable.
            bestTimes[i] = PlayerPrefs.GetFloat(_rankingKey + i, timedDefense ? float.MaxValue : bestTimes[i]);
        }

        Array.Sort(bestTimes);
    }

    /// <summary>
    /// Called when game ends
    /// </summary>
    public void OnEndGame()
    {
        if (!registered)
        {
            registered = true;
            endTime = Time.unscaledTime;
            RegisterPlayerTime();
        }
    }

    /// <summary>
    /// Called to get the time spent in gameplay
    /// </summary>
    public string GetPlayedTime()
    {
        var msg = $"時間 <color=#ffff00>{Time2String(endTime - startTime)}</color>";
        return msg;
    }

    /// <summary>
    /// Called to get the best times spent in gameplay
    /// </summary>
    private void RegisterPlayerTime()
    {
        bestTimes[MAX_HIGHSCORE] = endTime - startTime;

        Array.Sort(bestTimes);

        for (int i = 0; i < MAX_HIGHSCORE; i++)
        {
            if (bestTimes[i] < float.MaxValue)
                PlayerPrefs.SetFloat(_rankingKey + i, bestTimes[i]);
        }
    }

    /// <summary>
    /// Called to get the best times spent in gameplay in ranking
    /// </summary>
    public string GetRanking()
    {
        var msg = "";
        var playerTime = endTime - startTime;
        string[] prefix = { "第 1 名", "第 2 名", "第 3 名" };
        var index = 0;

        Array.Sort(bestTimes);

        foreach (var bTime in bestTimes)
        {
            if (index < MAX_HIGHSCORE)
            {
                var color = bTime == playerTime ? "#ffff00" : "#ffffff";
                msg += $"{prefix[index]} <color={color}>{Time2String(bTime)}</color>\n";
            }

            index++;
        }

        return msg;
    }

    private string Time2String(float time)
    {
        if (time == float.MaxValue) return "--:--";
        var ts = TimeSpan.FromSeconds(time);
        return string.Format("{0:00}:{1:00}", (int)ts.TotalMinutes, ts.Seconds);
    }
}
