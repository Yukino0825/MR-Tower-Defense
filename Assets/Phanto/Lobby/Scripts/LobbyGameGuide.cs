using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class LobbyGameGuide
{
    private const float Width = 1400f;
    private const float PanelHeight = 564f;
    private const float ImageGap = 20f;
    private const float HintGap = 14f;
    private const float HintHeight = 64f;
    private static readonly Color PanelColor = new Color32(32, 33, 36, 255);
    private static readonly Color SecondaryColor = new Color32(203, 213, 225, 255);
    private static readonly Color HeadingColor = new Color32(250, 204, 21, 255);
    private static readonly Color DividerColor = new Color32(69, 71, 75, 255);

    private readonly int _waves;
    private readonly float _preparationSeconds;
    private readonly float _combatSeconds;
    private readonly int _maxLevel;
    private readonly int _groundReward;
    private readonly int _flyingReward;
    private readonly bool _healingEnabled;
    private readonly int _healingCost;
    private readonly float _healingAmount;

    internal LobbyGameGuide(int waves, float preparationSeconds, float combatSeconds,
        int maxLevel, int groundReward, int flyingReward,
        bool healingEnabled, int healingCost, float healingAmount)
    {
        _waves = waves;
        _preparationSeconds = preparationSeconds;
        _combatSeconds = combatSeconds;
        _maxLevel = maxLevel;
        _groundReward = groundReward;
        _flyingReward = flyingReward;
        _healingEnabled = healingEnabled;
        _healingCost = healingCost;
        _healingAmount = healingAmount;
    }

    private string WaveTiming => $"每波準備 {_preparationSeconds:0.##} 秒、戰鬥 {_combatSeconds:0.##} 秒";
    private string KillRewards => $"幽影侵略者 {_groundReward} 點、飛行怨靈 {_flyingReward} 點";
    private string HealQuote => _healingEnabled
        ? $"{_healingCost} 點最多回復 {_healingAmount:0.##} HP"
        : "目前未開放據點回復";

    private static readonly Color RoomInk = new Color32(24, 20, 31, 255);
    private static readonly Color RoomHeadingInk = new Color32(72, 25, 120, 255);

    internal void BuildRoomCard(TMP_Text rules, Texture2D artwork)
    {
        var modal = (RectTransform)rules.transform.parent;
        var logo = modal.Find("logo");
        if (logo != null) logo.gameObject.SetActive(false);

        // The original rounded modal clips the white backing to the card outline.
        if (modal.Find("background") is RectTransform backing)
        {
            backing.localScale = Vector3.one;
            backing.anchorMin = Vector2.zero;
            backing.anchorMax = Vector2.one;
            backing.offsetMin = Vector2.zero;
            backing.offsetMax = new Vector2(0f, -398f);
            if (backing.TryGetComponent<Image>(out var white)) white.color = Color.white;
        }

        if (artwork != null)
        {
            const float artworkWidth = 546f;
            var artworkHeight = artworkWidth * artwork.height / artwork.width;
            const float headerCenterY = 231f;
            var imageRect = MakeRect(modal, "Flying Wraith Header", (modal.rect.width - artworkWidth) * 0.5f,
                headerCenterY - artworkHeight * 0.5f, artworkWidth, artworkHeight);
            var image = imageRect.gameObject.AddComponent<RawImage>();
            image.texture = artwork;
            image.raycastTarget = false;
        }

        rules.gameObject.SetActive(false);
        RoomSection(modal, rules.font, "◆ 敵人介紹",
            "在空中飛行的怨靈，會發射黏液球\n攻擊據點。", 512f);
        RoomSection(modal, rules.font, "◆ 行為特性",
            "速度快、遠程攻擊，\n碰到障礙物時會轉向。", 652f);
        RoomSection(modal, rules.font, "◆ 弱點提示",
            "建議優先擊殺，避免被大量\n飛行敵人包圍。", 792f);

        if (modal.Find("button") is not RectTransform hint) return;
        hint.anchorMin = hint.anchorMax = new Vector2(0.5f, 0f);
        hint.pivot = new Vector2(0.5f, 0.5f);
        hint.anchoredPosition3D = new Vector3(0f, 29f, 0f);
        hint.localScale = Vector3.one;
        hint.sizeDelta = new Vector2(300f, 42f);
        hint.SetAsLastSibling();
        var label = hint.Find("text")?.GetComponent<TMP_Text>();
        if (label == null) return;
        label.rectTransform.localScale = Vector3.one;
        label.rectTransform.anchoredPosition = Vector2.zero;
    }

    private static void RoomSection(RectTransform parent, TMP_FontAsset font, string heading, string body, float top)
    {
        Label(parent, font, heading, heading, 52f, top, 516f, 44f, 30f, RoomHeadingInk,
            TextAlignmentOptions.MidlineLeft, bold: true);
        Label(parent, font, heading + "內容", body, 52f, top + 49f, 516f, 77f, 26f,
            RoomInk, TextAlignmentOptions.TopLeft, wrap: true);
    }

    internal void BuildCover(RectTransform canvas, Texture2D cover, TMP_FontAsset font)
    {
        var aspect = (float)cover.width / cover.height;
        var imageHeight = Mathf.Min(648f, 1152f / aspect);
        canvas.sizeDelta = new Vector2(Width, imageHeight + ImageGap + PanelHeight + HintGap + HintHeight);
        var coverRect = MakeRect(canvas, "Tower Defense Cover", (Width - imageHeight * aspect) * 0.5f,
            0f, imageHeight * aspect, imageHeight);
        var artwork = coverRect.gameObject.AddComponent<RawImage>();
        artwork.texture = cover;
        artwork.raycastTarget = false;

        var panelTop = imageHeight + ImageGap;
        var panel = MakeRect(canvas, "Game Guide", 0f, panelTop, Width, PanelHeight);
        var background = Paint(panel, PanelColor);
        background.sprite = Resources.GetBuiltinResource<Sprite>("UI/Skin/UISprite.psd");
        if (background.sprite != null)
        {
            background.type = Image.Type.Sliced;
            background.pixelsPerUnitMultiplier = 0.5f;
        }

        Label(panel, font, "Heading", "遊戲說明", 40f, 8f, 1320f, 54f, 36f, Color.white,
            TextAlignmentOptions.Center, bold: true);
        Label(panel, font, "Objective", $"使用手持武器與自動砲台保護綠色據點，抵禦全部 {_waves} 波攻擊。\n{WaveTiming}。",
            40f, 57f, 1320f, 58f, 24f, SecondaryColor, TextAlignmentOptions.Center);
        Paint(MakeRect(panel, "Divider", 40f, 116f, 1320f, 2f), DividerColor);
        Label(panel, font, "Controls Heading", "操作方式", 40f, 129f, 636f, 46f, 31f, HeadingColor,
            TextAlignmentOptions.MidlineLeft, bold: true);
        Label(panel, font, "Shop Heading", "點數與商店", 724f, 129f, 636f, 46f, 31f, HeadingColor,
            TextAlignmentOptions.MidlineLeft, bold: true);
        Paint(MakeRect(panel, "Column Divider", 699f, 135f, 2f, 268f), DividerColor);
        Label(panel, font, "Controls",
            "右手 A：瞄準合法地面，放置據點\n右扳機：射擊\n左手 X：切換砲台放置模式\n" +
            "左扳機：確認放置砲台\n右手 B：手動開關商店，戰鬥時關閉\n右手光線瞄準，按右扳機購買",
            40f, 176f, 636f, 232f, 26f, Color.white, TextAlignmentOptions.TopLeft);
        Label(panel, font, "Shop",
            $"新局初始 100 點，每波準備階段自動開啟商店。\n玩家或砲台擊殺：{KillRewards}\n" +
            "守完每波可領生存獎勵\n" +
            $"武器、砲台各可升級傷害與射速\n四項最高 Lv.{_maxLevel}，升級跨波保留\n" +
            (_healingEnabled ? $"<color=#4ADE80>{HealQuote}</color>\n回復後的 HP 跨波保留" : HealQuote),
            724f, 176f, 636f, 232f, 24f, Color.white, TextAlignmentOptions.TopLeft);
        Paint(MakeRect(panel, "Divider", 40f, 413f, 1320f, 2f), DividerColor);
        Label(panel, font, "Outcomes",
            $"<color=#4ADE80>勝利：守住全部 {_waves} 波</color>　　<color=#EF4444>失敗：據點歸零</color>",
            40f, 422f, 1320f, 42f, 29f, Color.white, TextAlignmentOptions.Center);
        Label(panel, font, "Leaderboard", "勝敗皆有統計及歷史排行榜，依累計總分排名；購買升級或回復不減總分。",
            40f, 464f, 1320f, 42f, 28f, SecondaryColor, TextAlignmentOptions.Center);
        Label(panel, font, "Room Setup Note", "注意事項：進入遊戲前，請先設定好地板高度及空間設定。",
            40f, 508f, 1320f, 40f, 25f, HeadingColor, TextAlignmentOptions.Center, bold: true);
        Label(canvas, font, "Continue Prompt", "按任意鍵繼續", 0f, panelTop + PanelHeight + HintGap,
            Width, HintHeight, 44f, Color.white, TextAlignmentOptions.Center, bold: true);
    }

    private static RectTransform MakeRect(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private static Image Paint(RectTransform rect, Color color)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        image.color = color;
        return image;
    }

    private static void Label(Transform parent, TMP_FontAsset font, string name, string text, float x, float y,
        float width, float height, float size, Color color, TextAlignmentOptions alignment,
        bool bold = false, bool wrap = false)
    {
        var label = MakeRect(parent, name, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = text;
        label.fontSize = size;
        label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        label.color = color;
        label.alignment = alignment;
        label.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        label.raycastTarget = false;
    }
}
