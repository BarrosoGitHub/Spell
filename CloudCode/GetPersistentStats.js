const { DataApi } = require("@unity-services/cloud-save-1.4");
const PROFILE_KEYS = [
    "maxHealth", "baseDamage", "attackSpeed", "movementSpeed", "defense", "criticalChance",
    "criticalDamage", "multishotChance", "range", "maxHealthPercentage", "baseDamagePercentage",
    "attackSpeedPercentage", "defensePercentage"
];

module.exports = async ({ context }) => {
    if (!context.playerId)
        throw Error("Sign in before loading persistent stats.");

    const api = new DataApi(context);
    const loaded = await api.getProtectedItems(context.projectId, context.playerId, ["persistentStatLevel"]);
    const item = loaded.data.results.find(item => item.key === "persistentStatLevel");
    if (!item)
        throw Error("Initialize the player's protected persistentStatLevel record first.");
    const levels = item.value;
    if (!levels || typeof levels !== "object" || Array.isArray(levels) ||
        !Object.values(levels).every(level => Number.isInteger(level) && level >= 0 && level <= 2147483647))
        throw Error("The player's persistent stat levels are invalid.");

    const rules = await api.getPrivateCustomItems(context.projectId, "persistentStatRules", ["persistentStatProfile", "persistentStatUpgradePrices"]);
    const config = rules.data.results.find(item => item.key === "persistentStatProfile");
    const profile = config && config.value;
    for (const key of PROFILE_KEYS) {
        if (!profile || typeof profile[key] !== "number" || !Number.isFinite(profile[key]) ||
            Math.abs(profile[key]) > 3.4028234663852886e38)
            throw Error("Configure a finite float persistentStatProfile gain for " + key);
    }
    const prices = rules.data.results.find(item => item.key === "persistentStatUpgradePrices");
    // Return the two source objects. The client calculates level * profile gain in memory.
    return {
        Levels: levels,
        Profile: profile,
        UpgradePrices: prices ? prices.value : null,
        RulesCustomId: "persistentStatRules"
    };
};
