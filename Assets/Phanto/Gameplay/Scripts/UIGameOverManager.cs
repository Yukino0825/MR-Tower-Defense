// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using Phanto.Audio.Scripts;
using Phantom;
using TMPro;
using UnityEngine;

/// <summary>
///     Responsible for managing UI Game over pop-ups
/// </summary>
[MetaCodeSample("Phanto")]
public class UIGameOverManager : MonoBehaviour
{
    [SerializeField] private GameObject winPopup;
    [SerializeField] private TextMeshProUGUI winPopupTime;
    [SerializeField] private GameObject rankingPopup;
    [SerializeField] private GameObject losePopup;
    [SerializeField] private PhantoGooSfxManager soundManager;
    [SerializeField] private AudioSource winSound;
    [SerializeField] private PhantoRandomOneShotSfxBehavior loseSound;
    [SerializeField] private MatchResultPanels.Style formalPanelStyle = new();
    private UIGameplayTimeManager uIGameplayTimeManager;
    private MatchResultPanels _formalPanels;

    private UIWaveChangeManager uiWaveManager;

    private void Awake()
    {
        winPopup.SetActive(false);
        losePopup.SetActive(false);
        rankingPopup.SetActive(false);
    }

    private void Start()
    {
        uiWaveManager = GetComponent<UIWaveChangeManager>();
        uIGameplayTimeManager = GetComponent<UIGameplayTimeManager>();
    }

    public void ShowWinPopup()
    {
        if (_formalPanels != null) return;
        if (CheckSoundManager())
        {
            soundManager.StopMusic(true);
            winSound.Play();
        }

        uiWaveManager.ShowPhanto(false);
        if (ShowFormalResult()) return;

        winPopup.SetActive(true);
        losePopup.SetActive(false);
        if (gameObject.scene.name != "GameScene")
        {
            uIGameplayTimeManager.OnEndGame();
            winPopupTime.text = uIGameplayTimeManager.GetPlayedTime();
        }
    }

    public void ShowLosePopup()
    {
        if (_formalPanels != null) return;
        if (CheckSoundManager())
        {
            soundManager.StopMusic();
            loseSound.PlaySfx();
        }

        uiWaveManager.ShowPhanto(false);
        if (ShowFormalResult()) return;

        winPopup.SetActive(false);
        losePopup.SetActive(true);
    }

    private bool ShowFormalResult()
    {
        if (gameObject.scene.name != "GameScene") return false;
        var match = PhantomManager.Instance;
        var result = match != null ? match.Result : null;
        if (result == null) return false;

        var popup = result.IsVictory ? winPopup : losePopup;
        HideLegacyChildren(popup.transform);
        HideLegacyChildren(rankingPopup.transform);
        if (match.TryGetFrontPanelPose(out var pose))
        {
            var canvas = new GameObject("FormalResultsCanvas", typeof(RectTransform), typeof(Canvas))
                .GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 3;
            var root = (RectTransform)canvas.transform;
            root.SetParent(match.transform, false);
            root.SetPositionAndRotation(pose.position, pose.rotation);
            root.localScale = Vector3.one * match.FrontPanelScale;
            CenterPopup(popup, root);
            CenterPopup(rankingPopup, root);
        }
        else
        {
            Debug.LogWarning("[MatchResult] No valid head pose; using the existing camera canvas.", this);
        }
        _formalPanels = new MatchResultPanels(popup.transform, rankingPopup.transform, winPopupTime.font,
            formalPanelStyle, result, match.ResultStanding);
        if (popup.TryGetComponent<UIShowRanking>(out var legacyRanking)) legacyRanking.enabled = false;
        popup.GetComponent<TutorialContinueButton>().SetResultPrompt(_formalPanels.ResultPrompt, () =>
        {
            popup.SetActive(false);
            rankingPopup.SetActive(true);
        });
        rankingPopup.GetComponent<TutorialContinueButton>().SetResultPrompt(_formalPanels.RankingPrompt);

        winPopup.SetActive(result.IsVictory);
        losePopup.SetActive(!result.IsVictory);
        return true;
    }

    private static void CenterPopup(GameObject popup, RectTransform parent)
    {
        var rect = (RectTransform)popup.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition3D = Vector3.zero;
        rect.localRotation = Quaternion.identity;
    }

    private static void HideLegacyChildren(Transform root)
    {
        foreach (Transform child in root)
            child.gameObject.SetActive(false);
    }

    private bool CheckSoundManager()
    {
        if (!soundManager) soundManager = FindAnyObjectByType<PhantoGooSfxManager>();
        return soundManager != null;
    }
}
