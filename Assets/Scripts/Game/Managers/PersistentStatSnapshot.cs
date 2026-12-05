using System;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

// Converts cloud-owned levels and a shared profile into a transient gameplay modifier.
internal static class PersistentStatSnapshot
{
    internal static PersistentStat Read(JToken levelData, JToken profileData)
    {
        if (!(levelData is JObject levels) || !(profileData is JObject profile))
            throw new InvalidOperationException("The cloud response must contain Levels and Profile objects. Republish GetPersistentStats and ProcessTransaction.");

        foreach (JProperty entry in levels.Properties())
        {
            if (entry.Value.Type != JTokenType.Integer ||
                !long.TryParse(entry.Value.ToString(Formatting.None), NumberStyles.Integer, CultureInfo.InvariantCulture, out long level) ||
                level < 0 || level > int.MaxValue)
                throw new InvalidOperationException("persistentStatLevel must contain non-negative integer levels: " + entry.Name);
        }

        // JsonUtility retains the level model's existing private serialized fields.
        PersistentStat stat = JsonUtility.FromJson<PersistentStat>(levels.ToString(Formatting.None));
        stat.Name = "Persistent Stats";
        stat.Stats = new Stats(
            maxHealth: GetBonus(profile, "maxHealth", stat.MaxHealth),
            baseDamage: GetBonus(profile, "baseDamage", stat.BaseDamage),
            attackSpeed: GetBonus(profile, "attackSpeed", stat.AttackSpeed),
            movementSpeed: GetBonus(profile, "movementSpeed", stat.MovementSpeed),
            defense: GetBonus(profile, "defense", stat.Defense),
            criticalChance: GetBonus(profile, "criticalChance", stat.CriticalChance),
            criticalDamage: GetBonus(profile, "criticalDamage", stat.CriticalDamage),
            multishotChance: GetBonus(profile, "multishotChance", stat.MultishotChance),
            range: GetBonus(profile, "range", stat.Range),
            maxHealthPerc: GetBonus(profile, "maxHealthPercentage", stat.MaxHealthPercentage),
            baseDamagePerc: GetBonus(profile, "baseDamagePercentage", stat.BaseDamagePercentage),
            attackSpeedPerc: GetBonus(profile, "attackSpeedPercentage", stat.AttackSpeedPercentage),
            defensePerc: GetBonus(profile, "defensePercentage", stat.DefensePercentage));
        return stat;
    }

    private static float GetBonus(JObject profile, string key, int level)
    {
        JToken token = profile[key];
        if (token == null || (token.Type != JTokenType.Integer && token.Type != JTokenType.Float) ||
            !double.TryParse(token.ToString(Formatting.None), NumberStyles.Float, CultureInfo.InvariantCulture, out double gain) ||
            double.IsNaN(gain) || double.IsInfinity(gain) || Math.Abs(gain) > float.MaxValue)
            throw new InvalidOperationException("persistentStatProfile must contain a finite float gain for " + key);

        double bonus = level * gain;
        if (double.IsNaN(bonus) || double.IsInfinity(bonus) || Math.Abs(bonus) > float.MaxValue)
            throw new InvalidOperationException("Persistent stat bonus exceeds the float range: " + key);
        return (float)bonus;
    }
}
