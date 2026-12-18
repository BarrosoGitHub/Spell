using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

internal sealed partial class MissionMenuView
{
    private const float CardWidth = 294f;
    private const float CardHeight = 68f;
    private const float RowHeight = 72f;
    private const float ListWidth = 600f;
    private const float ListHeight = 380f;

    private static readonly (string Name, string Concept)[] PlannedWeapons =
    {
        ("Lightning", "Arc between enemies"),
        ("Poison", "Stack lingering damage"),
        ("Water", "Push foes back with waves")
    };

    private static readonly (string Name, string Concept)[] PlannedStances =
    {
        ("Muay Thai", "Knees and elbow strikes"),
        ("Karate", "Precise counterstrikes"),
        ("Kung Fu", "Flowing strike chains"),
        ("Taekwondo", "Long-range kicks"),
        ("Capoeira", "Evasive spinning kicks")
    };

    private static readonly Color Ink = new Color32(16, 26, 39, 252);
    private static readonly Color Tile = new Color32(36, 51, 69, 255);
    private static readonly Color Mint = new Color32(96, 226, 206, 255);
    private static readonly Color Muted = new Color32(180, 201, 219, 255);
    private static readonly Color Highlight = new Color32(27, 73, 78, 255);

    private readonly Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    private readonly RectTransform root;
    private readonly RectTransform menu;
    private readonly RectTransform overlay;
    private readonly Text missionName;
    private readonly Button start;
    private readonly Button inventory;
    private readonly CanvasGroup controls;
    private readonly ScrollRect scroll;
    private readonly RectTransform content;
    private readonly Text status;
    private readonly List<UnityAction> refreshCards = new();
    private readonly List<string> skills = new();
    private string weapon;
    private string stance;
    private float offset;

    public MissionMenuView(
        Transform parent,
        UnityAction startMission,
        UnityAction open,
        UnityAction close,
        UnityAction apply
    )
    {
        root = Rect(parent, "Mission Menu", 0, 0, 0, 0);
        Canvas canvas = root.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        CanvasScaler scaler = root.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        root.gameObject.AddComponent<GraphicRaycaster>();

        menu = Panel(root, "Mission", 0, 32, 434, 120, Ink);
        menu.anchorMin = menu.anchorMax = menu.pivot = new Vector2(0.5f, 0f);
        menu.anchoredPosition = new Vector2(0f, 32f);
        missionName = Label(menu, "Mission", 0, 32, 400, 32, 20, Color.white);
        start = ActionButton(menu, "Start", -100, -20, 190, Mint, Ink, startMission);
        inventory = ActionButton(menu, "Inventory", 100, -20, 190, Tile, Color.white, open);

        overlay = Panel(root, "Inventory Overlay", 0, 0, 0, 0, new Color(0.02f, 0.04f, 0.08f, 0.68f));
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;
        RectTransform panel = Panel(overlay, "Loadout", -296, 0, 660, 604, Ink);
        CreateStatsPanel();
        controls = panel.gameObject.AddComponent<CanvasGroup>();
        Label(panel, "Inventory", 0, 256, ListWidth, 44, 32, Color.white, TextAnchor.MiddleLeft);
        ActionButton(panel, "Back", 244, 256, 112, Tile, Color.white, close);
        RectTransform viewport = Panel(panel, "Items", 0, 18, ListWidth, ListHeight, Ink);
        viewport.gameObject.AddComponent<RectMask2D>();
        content = Rect(viewport, "Sections", 0, 0, ListWidth, 0);
        content.anchorMin = content.anchorMax = content.pivot = new Vector2(0f, 1f);
        scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 32f;
        status = Label(panel, "", 0, -201, ListWidth, 32, 17, Muted);
        ActionButton(panel, "Apply", 0, -250, ListWidth, Mint, Ink, apply);
        overlay.gameObject.SetActive(false);
    }

    public static string DisplayName(string id)
    {
        string words = Regex.Replace(id, "([a-z])([A-Z])", "$1 $2");
        return char.ToUpperInvariant(words[0]) + words.Substring(1);
    }

    public void Hide()
    {
        UnbindStats();
        root.gameObject.SetActive(false);
    }

    public void SetMessage(string message) => missionName.text = message;

    public void SetInventoryMessage(string message) => status.text = message;

    public void ShowMenu(string title, bool ready, bool canEquip)
    {
        UnbindStats();
        root.gameObject.SetActive(true);
        overlay.gameObject.SetActive(false);
        menu.gameObject.SetActive(true);
        missionName.text = title;
        start.interactable = ready;
        inventory.interactable = canEquip;
    }

    public void ShowInventory(InventoryManager owned, EquippedData current, bool offline, Entity player)
    {
        menu.gameObject.SetActive(false);
        overlay.gameObject.SetActive(true);
        weapon = current.Weapon;
        stance = current.Stance;
        skills.Clear();
        skills.AddRange(current.Skills);
        refreshCards.Clear();
        BindStats(player, owned, current);
        foreach (Transform child in content)
        {
            child.gameObject.SetActive(false);
            Object.Destroy(child.gameObject);
        }

        offset = 0f;
        CreateSection("WEAPON", owned.Owned.Weapons, id => owned.GetOwnedWeapon(id)?.Icon,
            id => weapon == id, id => weapon = weapon == id ? null : id, PlannedWeapons);
        CreateSection("STANCE", owned.Owned.Stances, id => owned.GetOwnedStance(id)?.Icon,
            id => stance == id, id => stance = stance == id ? null : id, PlannedStances);
        CreateSection("SKILLS", owned.Owned.Skills, id => owned.GetOwnedSkill(id)?.Icon,
            skills.Contains, ToggleSkill);
        content.sizeDelta = new Vector2(ListWidth, offset);
        scroll.StopMovement();
        content.anchoredPosition = Vector2.zero;
        status.text = offline ? "Session only   /   Cloud saving unavailable" : "Select an item to equip it or remove it.";
    }

    public EquippedData ReadSelection() => new EquippedData(weapon, stance, skills);

    public void SetSaving(bool saving)
    {
        controls.interactable = !saving;
        if (saving) status.text = "Applying...";
    }

    private void ToggleSkill(string id)
    {
        if (!skills.Remove(id)) skills.Add(id);
    }

    private void CreateSection(
        string title,
        IReadOnlyList<string> ids,
        System.Func<string, Sprite> icon,
        System.Predicate<string> selected,
        System.Action<string> toggle,
        params (string Name, string Concept)[] upcoming
    )
    {
        Label(content, title, ListWidth / 2f, -offset - 14f, ListWidth, 28, 16, Mint, TextAnchor.MiddleLeft);
        offset += 30f;
        int cardCount = ids.Count + upcoming.Length;
        if (cardCount == 0)
            Label(content, "None owned", ListWidth / 2f, -offset - 30f, ListWidth, 36, 18, Muted);

        for (int i = 0; i < cardCount; i++)
        {
            float x = CardWidth / 2f + i % 2 * (ListWidth - CardWidth);
            float y = -offset - CardHeight / 2f - i / 2 * RowHeight;
            if (i >= ids.Count)
            {
                CreateUpcomingCard(upcoming[i - ids.Count], x, y);
                continue;
            }

            string id = ids[i];
            CreateCard(id, x, y, icon(id), () => selected(id), () => toggle(id));
        }

        offset += Mathf.Max(1, (cardCount + 1) / 2) * RowHeight;
    }

    private void CreateUpcomingCard((string Name, string Concept) item, float x, float y)
    {
        RectTransform card = Panel(content, item.Name, x, y, CardWidth, CardHeight, Tile);
        CanvasGroup group = card.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0.6f;
        group.interactable = false;
        group.blocksRaycasts = false;
        Label(card, item.Name, -36, 12, 190, 28, 20, Color.white, TextAnchor.MiddleLeft);
        RectTransform badge = Panel(card, "Status", 96, 12, 76, 22, Ink);
        Label(badge, "Planned", 0, 0, 72, 22, 14, Muted);
        Label(card, item.Concept, 0, -14, 262, 24, 15, Muted, TextAnchor.MiddleLeft);
    }

    private void CreateCard(string id, float x, float y, Sprite icon, System.Func<bool> selected, UnityAction toggle)
    {
        RectTransform card = Panel(content, id, x, y, CardWidth, CardHeight, Tile);
        Image background = card.GetComponent<Image>();
        Button button = card.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1.3f, 1.3f, 1.3f);
        colors.selectedColor = Color.white;
        colors.colorMultiplier = 1f;
        button.colors = colors;
        Image stripe = Panel(card, "Selection", -144, 0, 6, CardHeight, Mint).GetComponent<Image>();
        Image art = Panel(card, "Icon", -106, 0, 50, 50, Color.white).GetComponent<Image>();
        art.sprite = icon;
        art.enabled = icon != null;
        Label(card, DisplayName(id), 36, 11, 208, 30, 20, Color.white, TextAnchor.MiddleLeft);
        Text state = Label(card, "", 36, -14, 208, 24, 15, Muted, TextAnchor.MiddleLeft);
        void Refresh()
        {
            bool active = selected();
            stripe.enabled = active;
            background.color = active ? Highlight : Tile;
            state.color = active ? Mint : Muted;
            state.text = active ? "Selected" : "Equip";
        }

        refreshCards.Add(Refresh);
        Refresh();
        button.onClick.AddListener(() =>
        {
            toggle();
            foreach (UnityAction refresh in refreshCards) refresh();
            UpdateStatsPanel();
        });
    }

    private Button ActionButton(
        Transform parent, string title, float x, float y, float width,
        Color background, Color foreground, UnityAction action
    )
    {
        RectTransform rect = Panel(parent, title, x, y, width, 52, background);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        button.onClick.AddListener(action);
        Label(rect, title, 0, 0, width, 48, 21, foreground);
        return button;
    }

    private Text Label(
        Transform parent, string title, float x, float y, float width, float height,
        int size, Color color, TextAnchor alignment = TextAnchor.MiddleCenter
    )
    {
        Text label = Rect(parent, "Label", x, y, width, height).gameObject.AddComponent<Text>();
        label.font = font;
        label.fontStyle = FontStyle.Bold;
        label.fontSize = size;
        label.color = color;
        label.alignment = alignment;
        label.raycastTarget = false;
        label.text = title;
        return label;
    }

    private RectTransform Panel(Transform parent, string name, float x, float y, float width, float height, Color color)
    {
        RectTransform rect = Rect(parent, name, x, y, width, height);
        rect.gameObject.AddComponent<Image>().color = color;
        return rect;
    }

    private RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
    {
        RectTransform rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        if (content != null && parent == content) rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }
}
