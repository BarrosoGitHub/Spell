using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

internal sealed class BuffBadgeRow
{
    private readonly Transform parent;
    private readonly HealthBarData data;
    private readonly List<Image> icons = new();
    private readonly List<Text> counts = new();
    private Controller source;

    public BuffBadgeRow(Transform parent, HealthBarData data)
    {
        this.parent = parent;
        this.data = data;
    }

    public void Bind(EnemyController enemy)
    {
        source = enemy;
        source.OnBuffStarted += BuffChanged;
        source.OnBuffStackChanged += BuffChanged;
        source.OnBuffFinished += BuffChanged;
        UpdateBadges();
    }

    public void Unbind()
    {
        if (source != null)
        {
            source.OnBuffStarted -= BuffChanged;
            source.OnBuffStackChanged -= BuffChanged;
            source.OnBuffFinished -= BuffChanged;
        }

        source = null;
        HideFrom(0);
    }

    private void BuffChanged(Buff buff)
    {
        UpdateBadges();
    }

    private void UpdateBadges()
    {
        int index = 0;
        float center = (source.ActiveBuffs.Count - 1) * 0.5f;
        float spacing = data.badgeSize + data.badgeGap;

        foreach (Buff buff in source.ActiveBuffs)
        {
            if (index == icons.Count) CreateBadge();

            Image icon = icons[index];
            icon.sprite = buff.Definition.BadgeIcon != null ? buff.Definition.BadgeIcon : data.defaultBadge;
            icon.rectTransform.anchoredPosition = new Vector2((index - center) * spacing, data.badgeGap);
            counts[index].text = buff.StackCount.ToString();
            icon.gameObject.SetActive(true);
            index++;
        }

        HideFrom(index);
    }

    private void CreateBadge()
    {
        GameObject badge = new GameObject("Buff Badge", typeof(RectTransform), typeof(Image));
        badge.transform.SetParent(parent, false);
        Image icon = badge.GetComponent<Image>();
        icon.raycastTarget = false;
        RectTransform rect = icon.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = Vector2.one * data.badgeSize;
        icons.Add(icon);

        GameObject label = new GameObject("Stacks", typeof(RectTransform), typeof(Text), typeof(UnityEngine.UI.Outline));
        label.transform.SetParent(rect, false);
        Text count = label.GetComponent<Text>();
        count.raycastTarget = false;
        count.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        count.fontStyle = FontStyle.Bold;
        count.fontSize = data.stackFontSize;
        count.alignment = TextAnchor.LowerRight;
        count.resizeTextForBestFit = true;
        count.resizeTextMaxSize = data.stackFontSize;
        count.resizeTextMinSize = 1;
        count.rectTransform.anchorMin = Vector2.zero;
        count.rectTransform.anchorMax = Vector2.one;
        count.rectTransform.sizeDelta = Vector2.zero;
        UnityEngine.UI.Outline outline = label.GetComponent<UnityEngine.UI.Outline>();
        outline.effectColor = Color.black;
        outline.effectDistance = new Vector2(data.stackOutline, -data.stackOutline);
        counts.Add(count);
    }

    private void HideFrom(int index)
    {
        for (int i = index; i < icons.Count; i++)
        {
            icons[i].gameObject.SetActive(false);
            icons[i].sprite = null;
            counts[i].text = string.Empty;
        }
    }
}
