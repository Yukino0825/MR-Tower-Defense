using System.Globalization;
using PhantoUtils;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Phantom
{
    internal sealed class MatchResultPanels
    {
        private static readonly Color32 Background = new(32, 33, 36, 255);
        private static readonly Color32 Primary = new(255, 255, 255, 255);
        private static readonly Color32 Secondary = new(203, 213, 225, 255);
        private static readonly Color32 Victory = new(74, 222, 128, 255);
        private static readonly Color32 Defeat = new(239, 68, 68, 255);
        private static readonly Color32 Gold = new(250, 204, 21, 255);
        private static readonly Color32 Divider = new(69, 71, 75, 255);
        private static readonly Color32 Highlight = new(250, 204, 21, 36);

        [System.Serializable]
        internal sealed class Style
        {
            [SerializeField] internal Vector2 resultSize = new(680f, 810f);
            [SerializeField] internal Vector2 rankingSize = new(1040f, 750f);
            [SerializeField, Range(0.85f, 1.1f)] internal float fontScale = 1f;
            [SerializeField, Range(40f, 43f)] internal float rowSpacing = 43f;
        }

        private readonly TMP_FontAsset _font;
        private readonly Style _style;
        private readonly Sprite _rounded;
        private RectTransform _surface;
        private Vector2 _layoutScale;

        internal GameObject ResultPrompt { get; }
        internal GameObject RankingPrompt { get; }

        internal MatchResultPanels(Transform resultRoot, Transform rankingRoot, TMP_FontAsset font, Style style,
            MatchResult result, ScoreLeaderboard.Standing standing)
        {
            _font = font;
            _style = style;
            _rounded = Resources.GetBuiltinResource<Sprite>("UI/Skin/UISprite.psd");
            ResultPrompt = BuildResult(resultRoot, result, standing);
            RankingPrompt = BuildRanking(rankingRoot, result, standing);
        }

        private GameObject BuildResult(Transform root, MatchResult result, ScoreLeaderboard.Standing standing)
        {
            CreateSurface(root, "MatchResult", new Vector2(680f, 810f), _style.resultSize);
            Label("Outcome", result.IsVictory ? "防守成功" : "防守失敗", 34, 26, 612, 62, 54,
                result.IsVictory ? Victory : Defeat, TextAlignmentOptions.Center, true);
            Label("Subtitle", result.IsVictory ? $"成功守住全部 {result.TotalWaves} 波" : "據點已被摧毀",
                34, 91, 612, 36, 28, Secondary);
            Line(34, 140, 612);
            Label("ScoreCaption", "本局總分", 34, 153, 612, 33, 29, Gold);
            Label("TotalScore", Number(result.TotalScore), 34, 187, 612, 85, 76, Gold,
                TextAlignmentOptions.Center, true);
            Line(34, 284, 612);

            Stat(0, "完成波次", $"{result.CompletedWaves} / {result.TotalWaves}");
            Stat(1, "幽影侵略者擊殺", Number(result.GroundEnemyKills));
            Stat(2, "飛行怨靈擊殺", Number(result.FlyingEnemyKills));
            Stat(3, "擊殺獎勵", Number(result.KillRewardPoints));
            Stat(4, "生存獎勵", Number(result.WaveRewardPoints));
            Stat(5, "已消費點數", Number(result.TotalSpentPoints));
            Stat(6, "剩餘點數", Number(result.AvailablePoints));
            Stat(7, "據點生命值", $"{Mathf.CeilToInt(result.RemainingDefenseHP)} / {Mathf.CeilToInt(result.MaxDefenseHP)}");
            Line(34, 660, 612);
            Label("Rank", RankText(standing), 34, 677, 612, 39, 28, Gold);
            var prompt = Label("Continue", "按右扳機繼續", 34, 735, 612, 49, 34, Primary);
            MRForegroundUI.Apply(_surface.gameObject);
            return prompt.gameObject;
        }

        private GameObject BuildRanking(Transform root, MatchResult result, ScoreLeaderboard.Standing standing)
        {
            CreateSurface(root, "HistoryLeaderboard", new Vector2(1040f, 750f), _style.rankingSize);
            Label("Heading", "歷史排行榜", 36, 26, 968, 65, 50, Primary, TextAlignmentOptions.Center, true);
            Row("Header", 107, "排名", "總分", "波次", "結果", Secondary, Secondary, Secondary, Secondary);
            Line(36, 154, 968);
            var entries = standing?.Entries;
            if (entries == null || entries.Count == 0)
                Label("NoRecords", "尚無排行榜紀錄", 36, 261, 968, 50, 34, Secondary);
            else
            {
                for (var i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];
                    var y = 165 + i * _style.rowSpacing;
                    if (entry.MatchId == result.MatchId)
                        Paint(Rect("CurrentMatch", _surface, 36, y, 968, 39), Highlight);
                    Row($"Rank{i + 1}", y, (i + 1).ToString(CultureInfo.InvariantCulture),
                        Number(entry.TotalScore), $"{entry.CompletedWaves}/{entry.TotalWaves}",
                        entry.IsVictory ? "勝利" : "失敗", i == 0 ? Gold : Primary, Gold, Primary,
                        entry.IsVictory ? Victory : Defeat);
                }
            }
            Line(36, 603, 968);
            Label("CurrentRank", RankText(standing), 36, 615, 968, 43, 32, Gold);
            var prompt = Label("Continue", "按右扳機繼續", 36, 676, 968, 50, 34, Primary);
            MRForegroundUI.Apply(_surface.gameObject);
            return prompt.gameObject;
        }

        private void Stat(int row, string title, string value)
        {
            var y = 305 + row * _style.rowSpacing;
            Label($"Stat{row}Name", title, 48, y, 286, 40, 30, Secondary, TextAlignmentOptions.MidlineLeft);
            Label($"Stat{row}Value", value, 344, y, 288, 40, 30, Primary, TextAlignmentOptions.MidlineRight);
        }

        private void Row(string name, float y, string rank, string score, string wave, string outcome,
            Color rankColor, Color scoreColor, Color waveColor, Color outcomeColor)
        {
            Label(name + "Place", rank, 54, y, 150, 39, 32, rankColor);
            Label(name + "Score", score, 220, y, 320, 39, 32, scoreColor);
            Label(name + "Waves", wave, 548, y, 210, 39, 32, waveColor);
            Label(name + "Outcome", outcome, 780, y, 206, 39, 32, outcomeColor);
        }

        private void CreateSurface(Transform parent, string name, Vector2 designSize, Vector2 size)
        {
            _layoutScale = new Vector2(size.x / designSize.x, size.y / designSize.y);
            _surface = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).GetComponent<RectTransform>();
            _surface.SetParent(parent, false);
            _surface.anchorMin = _surface.anchorMax = _surface.pivot = new Vector2(0.5f, 0.5f);
            _surface.anchoredPosition = Vector2.zero;
            _surface.sizeDelta = size;
            var image = Paint(_surface, Background);
            if (_rounded != null)
            {
                image.sprite = _rounded;
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 0.5f;
            }
        }

        private void Line(float x, float y, float width) =>
            Paint(Rect("Divider", _surface, x, y, width, 2), Divider);

        private TextMeshProUGUI Label(string name, string text, float x, float y, float width, float height,
            float fontSize, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center, bool bold = false)
        {
            var label = Rect(name, _surface, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            if (_font != null) label.font = _font;
            label.text = text;
            label.fontSize = fontSize * _style.fontScale;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.alignment = alignment;
            label.color = color;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        private RectTransform Rect(string name, Transform parent, float x, float y, float width, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x * _layoutScale.x, -y * _layoutScale.y);
            rect.sizeDelta = new Vector2(width * _layoutScale.x, height * _layoutScale.y);
            return rect;
        }

        private static Image Paint(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static string Number(int number) => number.ToString("N0", CultureInfo.InvariantCulture);

        private static string RankText(ScoreLeaderboard.Standing standing) => standing?.Status switch
        {
            ScoreLeaderboard.SaveStatus.Ranked => $"本局排名：第 {standing.Rank} 名",
            ScoreLeaderboard.SaveStatus.BelowCutoff => "本局未進入前10名",
            ScoreLeaderboard.SaveStatus.Ineligible => "測試局不列入排行榜",
            _ => "排行榜儲存或讀取失敗，本局未確認上榜"
        };
    }
}
