const { DataApi } = require("@unity-services/cloud-save-1.4");

// Standalone Cloud Code scripts cannot import local modules. Keep this calculation aligned
// with ProcessTransaction so loads and purchases use the same global gains.
function calculateBonuses(levels, gains) {
    const fields = {
        maxHealth: "maxHealth", baseDamage: "baseDamage", attackSpeed: "attackSpeed",
        movementSpeed: "movementSpeed", defense: "defense", criticalChance: "criticalChance",
        criticalDamage: "criticalDamage", multishotChance: "multishotChance", range: "range",
        maxHealthPercentage: "maxHealthPerc", baseDamagePercentage: "baseDamagePerc",
        attackSpeedPercentage: "attackSpeedPerc", defensePercentage: "defensePerc"
    };
    const bonuses = {};§
    for (const [key, field] of Object.entries(fields)) {
        if (!gains || typeof gains[key] !== "number" || !Number.isFinite(gains[key]))
            throw Error("Configure persistentStatProfile for " + key);
        const value = (levels[key] || 0) * gains[key];
        if (!Number.isFinite(value) || Math.abs(value) > 3.4028234663852886e38)
            throw Error("Persistent stat bonus exceeds the client float range: " + key);
        bonuses[field] = value;
    }
    return bonuses;
}

module.exports = async ({ context }) => {
    if (!context.playerId)
        throw Error("Sign in before loading persistent stats.");

    const api = new DataApi(context);
    const loaded = await api.getProtectedItems(context.projectId, context.playerId, ["persistentStats"]);
    const item = loaded.data.results.find(item => item.key === "persistentStats");
    if (!item)
        throw Error("Provision the player's protected persistentStats record first.");
    const levels = item.value;
    if (!levels || typeof levels !== "object" || Array.isArray(levels) ||
        !Object.values(levels).every(level => Number.isInteger(level) && level >= 0 && level <= 2147483647))
        throw Error("The player's persistent stat levels are invalid.");

    const rules = await api.getPrivateCustomItems(context.projectId, "persistentStatRules", ["persistentStatProfile", "persistentStatUpgradePrices"]);
    const config = rules.data.results.find(item => item.key === "persistentStatProfile");
    const priceConfig = rules.data.results.find(item => item.key === "persistentStatUpgradePrices");
    const bonuses = calculateBonuses(levels, config && config.value);
    // Bonuses are a response snapshot only; no derived values are saved to the player.
    return {
        LevelsJson: JSON.stringify(levels),
        BonusesJson: JSON.stringify(bonuses),
        RulesCustomId: "persistentStatRules",
        ProfileJson: JSON.stringify(config.value),
        UpgradePricesJson: priceConfig ? JSON.stringify(priceConfig.value) : null
    };
};
