using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas), typeof(GraphicRaycaster))]
public class RewardDisplay : MonoBehaviour
{
    private const int RewardCount = 3;
    private const int NoPreview = -1;
    private const float IconSize = 52f;
    private const float IconGap = 10f;
    private const float BottomInset = 24f;
    private const float PreviewGap = 12f;
    private const float PreviewWidth = 224f;
    private const int PreviewPadding = 12;
    private static readonly Color[] rarityColors =
    {
        new Color(0.75f, 0.8f, 0.84f),
        new Color(0.3f, 0.85f, 0.5f),
        new Color(0.3f, 0.65f, 1f),
        new Color(0.75f, 0.4f, 1f),
        new Color(1f, 0.72f, 0.25f)
    };

    [SerializeField] private RewardManager rewardManager;
    [SerializeField] private Color rectangleColor = new Color(0.15f, 0.2f, 0.3f, 0.95f);
    [SerializeField] private Font textFont;

    private readonly Equipment[] currentRewards = new Equipment[RewardCount];
    private readonly RawImage[] rewardIcons = new RawImage[RewardCount];
    private readonly RuneRewardCard[] cards = new RuneRewardCard[RewardCount];
    private readonly Image[] backgrounds = new Image[RewardCount];
    private readonly Image[] accents = new Image[RewardCount];
    private CanvasGroup panelGroup;
    private Coroutine selection;
    private Controller rewardController;
    private GameObject panel;
    private GameObject preview;
    private Text previewTitle;
    private Text previewStats;
    private Color slotColor;
    private int previewIndex = NoPreview;

    private void Awake()
    {
        if (rewardManager == null)
            rewardManager = GetComponent<RewardManager>();

        if (rewardManager == null)
            rewardManager = FindAnyObjectByType<RewardManager>();

        if (rewardManager == null)
        {
            Debug.LogError("RewardDisplay requires a RewardManager reference.", this);
            enabled = false;
            return;
        }

        if (textFont == null)
            textFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        CreateRewardPanel();
    }

    private void OnEnable()
    {
        if (rewardManager != null) rewardManager.OnRewardsGenerated += ShowRewards;
    }

    private void OnDisable()
    {
        if (rewardManager != null)
            rewardManager.OnRewardsGenerated -= ShowRewards;
        HideRewards();
    }

    private void OnDestroy()
    {
        if (panel != null)
            Destroy(panel);
    }

    private void CreateRewardPanel()
    {
        panel = new GameObject("Reward Choices", typeof(RectTransform), typeof(CanvasGroup));
        panel.SetActive(false);
        panel.transform.SetParent(transform, false);
        RectTransform panelRect = (RectTransform)panel.transform;
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0f);
        panelRect.pivot = new Vector2(0.5f, 0f);
        panelRect.anchoredPosition = new Vector2(0f, BottomInset);
        panelRect.sizeDelta = new Vector2(RewardCount * IconSize + (RewardCount - 1) * IconGap, IconSize);
        panelGroup = panel.GetComponent<CanvasGroup>();
        slotColor = Color.Lerp(rectangleColor, new Color(0.035f, 0.045f, 0.065f, 1f), 0.65f);

        Texture2D runeAtlas = Resources.Load<Texture2D>("UI/RuneRarities");
        for (int i = 0; i < RewardCount; i++)
            CreateRewardIcon(i, runeAtlas);

        CreatePreview();
    }

    private void CreateRewardIcon(int index, Texture2D runeAtlas)
    {
        GameObject slot = new GameObject($"Reward {index + 1}", typeof(RectTransform), typeof(Image), typeof(Button));
        slot.transform.SetParent(panel.transform, false);
        RectTransform slotRect = (RectTransform)slot.transform;
        slotRect.anchorMin = slotRect.anchorMax = new Vector2(0f, 0.5f);
        slotRect.anchoredPosition = new Vector2(IconSize / 2f + index * (IconSize + IconGap), 0f);
        slotRect.sizeDelta = Vector2.one * IconSize;

        backgrounds[index] = slot.GetComponent<Image>();
        Button button = slot.GetComponent<Button>();
        button.targetGraphic = backgrounds[index];
        button.onClick.AddListener(() => HandleRewardClick(index));
        cards[index] = slot.AddComponent<RuneRewardCard>();

        GameObject accent = new GameObject("Rarity accent", typeof(RectTransform), typeof(Image));
        accent.transform.SetParent(slot.transform, false);
        RectTransform accentRect = (RectTransform)accent.transform;
        accentRect.anchorMin = new Vector2(0f, 0f);
        accentRect.anchorMax = new Vector2(1f, 0f);
        accentRect.offsetMin = Vector2.zero;
        accentRect.offsetMax = new Vector2(0f, 2f);
        accents[index] = accent.GetComponent<Image>();
        accents[index].raycastTarget = false;

        GameObject icon = new GameObject("Rune", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
        icon.transform.SetParent(slot.transform, false);
        RectTransform iconRect = (RectTransform)icon.transform;
        iconRect.anchorMin = new Vector2(0.5f, 0.16f);
        iconRect.anchorMax = new Vector2(0.5f, 0.84f);
        iconRect.sizeDelta = Vector2.zero;
        AspectRatioFitter aspect = icon.GetComponent<AspectRatioFitter>();
        aspect.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
        aspect.aspectRatio = runeAtlas != null ? runeAtlas.width / (rarityColors.Length * (float)runeAtlas.height) : 0.6f;
        RawImage runeImage = icon.GetComponent<RawImage>();
        runeImage.texture = runeAtlas;
        runeImage.raycastTarget = false;
        rewardIcons[index] = runeImage;
    }

    private void CreatePreview()
    {
        preview = new GameObject(
            "Rune Preview",
            typeof(RectTransform),
            typeof(Image),
            typeof(VerticalLayoutGroup),
            typeof(ContentSizeFitter)
        );
        preview.SetActive(false);
        preview.transform.SetParent(panel.transform, false);

        RectTransform rect = (RectTransform)preview.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, PreviewGap);
        rect.sizeDelta = new Vector2(PreviewWidth, 0f);

        Image background = preview.GetComponent<Image>();
        background.color = rectangleColor;
        background.raycastTarget = false;

        VerticalLayoutGroup layout = preview.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(PreviewPadding, PreviewPadding, PreviewPadding, PreviewPadding);
        layout.spacing = 4f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandHeight = false;
        preview.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        previewTitle = CreatePreviewLabel("Rune Name", 16, FontStyle.Bold);
        previewStats = CreatePreviewLabel("Stat Gains", 14, FontStyle.Normal);
        Text hint = CreatePreviewLabel("Confirm Hint", 12, FontStyle.Normal);
        hint.text = "Click again to equip";
        hint.color = new Color(0.71f, 0.76f, 0.83f);
    }

    private Text CreatePreviewLabel(string name, int size, FontStyle style)
    {
        GameObject label = new GameObject(name, typeof(RectTransform), typeof(Text));
        label.transform.SetParent(preview.transform, false);
        Text text = label.GetComponent<Text>();
        text.font = textFont;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = new Color(0.87f, 0.9f, 0.94f);
        text.supportRichText = false;
        text.raycastTarget = false;
        return text;
    }

    private void ShowRewards(Controller controller, IReadOnlyList<Equipment> rewards)
    {
        HideRewards();
        rewardController = controller;
        panelGroup.interactable = true;
        float atlasCellWidth = 1f / rarityColors.Length;
        for (int i = 0; i < RewardCount; i++)
        {
            currentRewards[i] = rewards[i];
            int rarity = (int)rewards[i].Rarity;
            backgrounds[i].color = slotColor;
            accents[i].color = rarityColors[rarity];
            cards[i].Reveal(i * 0.07f);
            rewardIcons[i].uvRect = new Rect(rarity * atlasCellWidth, 0f, atlasCellWidth, 1f);
        }
        panel.SetActive(true);
    }

    private void HandleRewardClick(int index)
    {
        if (selection != null || rewardController == null || currentRewards[index] == null)
            return;

        if (previewIndex != index)
        {
            PreviewReward(index);
            return;
        }

        panelGroup.interactable = false;
        cards[index].Choose();
        selection = StartCoroutine(ConfirmSelection(index));
    }

    private void PreviewReward(int index)
    {
        if (previewIndex != NoPreview)
            backgrounds[previewIndex].color = slotColor;

        Equipment equipment = currentRewards[index];
        Color rarityColor = accents[index].color;
        backgrounds[index].color = Color.Lerp(slotColor, rarityColor, 0.3f);
        previewTitle.text = equipment.Name;
        previewTitle.color = rarityColor;
        previewStats.text = GetRewardText(equipment).TrimEnd();
        previewIndex = index;
        preview.SetActive(true);
    }

    private IEnumerator ConfirmSelection(int index)
    {
        yield return new WaitForSecondsRealtime(0.18f);
        selection = null;
        Controller controller = rewardController;
        Equipment equipment = currentRewards[index];
        HideRewards();
        rewardManager.SelectReward(controller, equipment);
    }

    private void HideRewards()
    {
        if (selection != null) StopCoroutine(selection);
        selection = null;
        rewardController = null;
        previewIndex = NoPreview;
        for (int i = 0; i < RewardCount; i++)
            currentRewards[i] = null;
        if (panel != null)
            panel.SetActive(false);
        if (preview != null)
            preview.SetActive(false);
    }

    private static string GetRewardText(Equipment equipment)
    {
        StringBuilder text = new StringBuilder(256);

        int headerLength = text.Length;
        Stats stats = equipment.Stats;
        AppendStat(text, "Max health", stats.MaxHealth);
        AppendStat(text, "Damage", stats.BaseDamage);
        AppendStat(text, "Attack speed", stats.AttackSpeed);
        AppendStat(text, "Defense", stats.Defense);
        AppendStat(text, "Critical chance", stats.CriticalChance, "%");
        AppendStat(text, "Multishot chance", stats.MultishotChance, "%");
        AppendStat(text, "Range", stats.Range, "");
        AppendStat(text, "Critical damage", stats.CriticalDamage, "x");
        AppendStat(text, "Max health", stats.MaxHealthPerc * 100f, "%");
        AppendStat(text, "Damage", stats.BaseDamagePerc * 100f, "%");
        AppendStat(text, "Attack speed", stats.AttackSpeedPerc * 100f, "%");
        AppendStat(text, "Defense", stats.DefensePerc * 100f, "%");
        if (text.Length == headerLength)
            text.Append("No bonus stats");

        return text.ToString();
    }

    private static void AppendStat(StringBuilder text, string label, float value, string unit = "")
    {
        if (value == 0f) return;
        text.Append(label).Append(' ')
            .Append(value.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture))
            .Append(unit).AppendLine();
    }
}
