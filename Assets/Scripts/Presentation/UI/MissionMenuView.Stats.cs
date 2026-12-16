using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

internal sealed partial class MissionMenuView
{
    private const float StatRowHeight = 44f;
    private const float TableWidth = 548f;

    private static readonly string[] StatHeaders = { "Base", "Weapon", "Permanent", "Other", "Stance", "Final" };
    private static readonly float[] ColumnEdges = { -172f, -116f, -43f, 53f, 117f, 186f, 269f };

    private static readonly (string Name, Func<Stats, float> Read, string Unit)[] StatRows =
    {
        ("Damage", s => s.Damage, ""),
        ("Max health", s => s.MaxHealth, ""),
        ("Defense", s => s.EffectiveDefense, ""),
        ("Attacks/s", s => Mathf.Max(0.01f, s.EffectiveAttackSpeed), ""),
        ("Move speed", s => s.MovementSpeed, ""),
        ("Range", s => s.Range, ""),
        ("Crit chance", s => s.CriticalChance, "%"),
        ("Crit damage", s => s.CriticalDamage, "x"),
        ("Multishot", s => s.MultishotChance, "%")
    };

    private readonly Text[,] statCells = new Text[StatRows.Length, StatHeaders.Length];
    private RectTransform statsPanel;
    private Text statsHeading;
    private Entity statsOwner;
    private InventoryManager statsInventory;
    private EquippedData applied;

    private void CreateStatsPanel()
    {
        statsPanel = Panel(overlay, "Stat breakdown", 336, 0, 580, 604, Ink);
        statsHeading = Label(statsPanel, "", 0, 256, TableWidth, 44, 27, Color.white, TextAnchor.MiddleLeft);
        Label(statsPanel, "STAT", -220, 202, 98, 26, 15, Muted, TextAnchor.MiddleLeft);
        for (int column = 0; column < StatHeaders.Length; column++)
            CreateStatCell(column, 202f, StatHeaders[column], 15, Muted);

        for (int row = 0; row < StatRows.Length; row++)
        {
            float y = 163f - row * StatRowHeight;
            if (row % 2 == 0)
                Panel(statsPanel, "Row", 0, y, TableWidth, StatRowHeight, Tile).GetComponent<Image>().raycastTarget = false;

            Label(statsPanel, StatRows[row].Name, -220, y, 100, 30, 16, Color.white, TextAnchor.MiddleLeft);
            for (int column = 0; column < StatHeaders.Length; column++)
            {
                bool final = column == StatHeaders.Length - 1;
                statCells[row, column] = CreateStatCell(column, y, "", final ? 19 : 16, final ? Mint : Color.white);
            }
        }

        Label(statsPanel, "Base includes level gains. Other includes runes and buffs.",
            0, -235, TableWidth, 28, 16, Muted, TextAnchor.MiddleLeft);
        Label(statsPanel, "Bonuses include percentage effects. Damage is before defense.",
            0, -263, TableWidth, 28, 16, Muted, TextAnchor.MiddleLeft);
    }

    private Text CreateStatCell(int column, float y, string value, int size, Color tint)
    {
        float width = ColumnEdges[column + 1] - ColumnEdges[column];
        float x = ColumnEdges[column] + width / 2f;
        Text cell = Label(statsPanel, value, x, y, width - 4f, 30f, size, tint, TextAnchor.MiddleRight);
        cell.resizeTextForBestFit = true;
        cell.resizeTextMinSize = 10;
        cell.resizeTextMaxSize = size;
        return cell;
    }

    private void BindStats(Entity player, InventoryManager inventory, EquippedData current)
    {
        UnbindStats();
        statsPanel.gameObject.SetActive(player != null);
        if (player == null) return;

        statsOwner = player;
        statsInventory = inventory;
        applied = current;
        statsOwner.OnStatsChanged += UpdateStatsPanel;
        UpdateStatsPanel();
    }

    private void UnbindStats()
    {
        if (statsOwner != null) statsOwner.OnStatsChanged -= UpdateStatsPanel;
        statsOwner = null;
        statsInventory = null;
        applied = null;
    }

    private void UpdateStatsPanel()
    {
        if (statsOwner == null || !statsInventory) return;

        var parts = statsOwner.GetStatBreakdown();
        bool preview = weapon != applied.Weapon || stance != applied.Stance;
        statsHeading.text = preview ? "Stat preview" : "Current stats";
        Stance style = statsInventory.GetOwnedStance(stance);
        Stats total = statsOwner.stats;
        if (preview) total = style ? style.Apply(parts.BeforeStance) : parts.BeforeStance;

        Weapon selectedWeapon = statsInventory.GetOwnedWeapon(weapon);
        for (int row = 0; row < StatRows.Length; row++)
        {
            var stat = StatRows[row];
            float multiplier = row == 0 && selectedWeapon ? selectedWeapon.DamageMultiplier : 1f;
            float baseline = stat.Read(parts.Base);
            float armed = baseline * multiplier;
            float permanent = stat.Read(parts.WithPermanent) * multiplier;
            float modified = stat.Read(parts.BeforeStance) * multiplier;
            float final = stat.Read(total) * multiplier;

            statCells[row, 0].text = FormatValue(baseline);
            statCells[row, 1].text = FormatBonus(baseline, armed);
            statCells[row, 2].text = FormatBonus(armed, permanent);
            statCells[row, 3].text = FormatBonus(permanent, modified);
            statCells[row, 4].text = FormatBonus(modified, final);
            statCells[row, 5].text = "= " + FormatValue(final) + stat.Unit;
        }
    }

    private static string FormatValue(float value)
    {
        return Math.Round((double)value, 2).ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static string FormatBonus(float before, float after)
    {
        // Subtract displayed totals so rounded contributions still add up.
        double difference = Math.Round((double)after, 2) - Math.Round((double)before, 2);
        return difference.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture);
    }
}
