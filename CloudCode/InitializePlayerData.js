const { DataApi } = require("@unity-services/cloud-save-1.4");
const KEYS = ["currencies", "persistentStats"];
const LEVEL_KEYS = [
    "maxHealth", "baseDamage", "attackSpeed", "movementSpeed", "defense", "criticalChance",
    "criticalDamage", "multishotChance", "range", "maxHealthPercentage", "baseDamagePercentage",
    "attackSpeedPercentage", "defensePercentage"
];

function isObject(value) {
    return value !== null && typeof value === "object" && !Array.isArray(value);
}

function isAmount(value) {
    return Number.isInteger(value) && value >= 0 && value <= 2147483647;
}

module.exports = async ({ context }) => {
    if (!context.playerId)
        throw Error("Sign in before initializing player data.");

    const api = new DataApi(context);
    const loaded = await api.getProtectedItems(context.projectId, context.playerId, KEYS);
    const items = Object.fromEntries(loaded.data.results.map(item => [item.key, item]));
    const currencies = items.currencies ? items.currencies.value : { essence: 0, aether: 0 };
    const levels = items.persistentStats ? items.persistentStats.value
        : Object.fromEntries(LEVEL_KEYS.map(key => [key, 0]));
    if (!isObject(currencies) || !isAmount(currencies.essence) || !isAmount(currencies.aether) ||
        !isObject(levels) || !Object.values(levels).every(isAmount))
        throw Error("Existing player currencies or persistent stats are invalid; initialization will not reset them.");

    if (KEYS.every(key => items[key]))
        return true;

    const values = { currencies, persistentStats: levels };
    // Include existing records with locks so a concurrent transaction rejects the entire repair.
    // New keys have no lock; Cloud Save requires omission on creation.
    await api.setProtectedItemBatch(context.projectId, context.playerId, {
        data: KEYS.map(key => {
            const item = { key, value: values[key] };
            if (items[key]) {
                if (!items[key].writeLock)
                    throw Error("Missing write lock for existing player data: " + key);
                item.writeLock = items[key].writeLock;
            }
            return item;
        })
    });
    return true;
};
