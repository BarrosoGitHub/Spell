const { DataApi } = require("@unity-services/cloud-save-1.4");
const CURRENCIES_KEY = "currencies";
const INVENTORY_KEY = "inventory";
const LEVELS_KEY = "persistentStatLevel";
const LEGACY_LEVELS_KEY = "persistentStats";
const LEGACY_BONUSES_KEY = "persistentStatBonuses";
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

function invalidValue(path, expected, value) {
    const json = value === undefined ? "<missing>" : JSON.stringify(value);
    const preview = json.length > 180 ? json.slice(0, 180) + "..." : json;
    return Error("Protected player data is invalid at '" + path + "': expected " + expected +
        ", received " + preview + ". Existing player data was not reset.");
}

function validateCurrencies(value) {
    if (!isObject(value))
        throw invalidValue(CURRENCIES_KEY, "a JSON object with essence and aether balances", value);
    for (const key of ["essence", "aether"]) {
        if (!isAmount(value[key]))
            throw invalidValue(CURRENCIES_KEY + "." + key, "an integer from 0 to 2147483647", value[key]);
    }
}

function validateInventory(value) {
    if (!isObject(value))
        throw invalidValue(INVENTORY_KEY, "a JSON object of owned items", value);
    for (const category of ["weapons", "stances", "spells"]) {
        const ids = value[category];
        if (!Array.isArray(ids) || ids.some(id => typeof id !== "string" || !id || id.trim() !== id) ||
            new Set(ids).size !== ids.length)
            throw invalidValue(INVENTORY_KEY + "." + category, "an array of unique nonempty item IDs", ids);
    }
}

function validateLevels(key, value) {
    if (!isObject(value))
        throw invalidValue(key, "a JSON object of per-stat levels, for example {\"maxHealth\":0}", value);
    for (const [stat, level] of Object.entries(value)) {
        if (!isAmount(level))
            throw invalidValue(key + "." + stat, "an integer from 0 to 2147483647", level);
    }
}

function lockedItem(key, value, existing) {
    const item = { key, value };
    if (existing) {
        if (!existing.writeLock)
            throw Error("Missing write lock for existing player data: " + key);
        item.writeLock = existing.writeLock;
    }
    return item;
}

module.exports = async ({ context }) => {
    if (!context.playerId)
        throw Error("Sign in before initializing player data.");

    const api = new DataApi(context);
    const loaded = await api.getProtectedItems(context.projectId, context.playerId,
        [CURRENCIES_KEY, LEVELS_KEY, LEGACY_LEVELS_KEY, LEGACY_BONUSES_KEY, INVENTORY_KEY]);
    const items = Object.fromEntries(loaded.data.results.map(item => [item.key, item]));
    const currencies = items[CURRENCIES_KEY] ? items[CURRENCIES_KEY].value : { essence: 0, aether: 0 };
    const currentLevels = items[LEVELS_KEY];
    const legacyLevels = items[LEGACY_LEVELS_KEY];
    const inventory = items[INVENTORY_KEY];
    validateCurrencies(currencies);
    if (inventory) validateInventory(inventory.value);
    if (currentLevels) validateLevels(LEVELS_KEY, currentLevels.value);
    if (legacyLevels) validateLevels(LEGACY_LEVELS_KEY, legacyLevels.value);

    // The current record is authoritative after migration; never replace it with an older snapshot.
    const levels = currentLevels ? currentLevels.value : legacyLevels ? legacyLevels.value
        : Object.fromEntries(LEVEL_KEYS.map(key => [key, 0]));
    const data = [];
    if (!inventory) {
        data.push({ key: INVENTORY_KEY, value: {
            weapons: ["ice", "fire"],
            stances: ["boxing"],
            spells: ["iceSpike", "slow"]
        } });
    }
    if (!items[CURRENCIES_KEY] || !currentLevels) {
        data.push(lockedItem(CURRENCIES_KEY, currencies, items[CURRENCIES_KEY]));
        data.push(lockedItem(LEVELS_KEY, levels, currentLevels));
        if (!currentLevels && legacyLevels)
            data.push(lockedItem(LEGACY_LEVELS_KEY, legacyLevels.value, legacyLevels));
    }
    if (data.length > 0) {
        // Lock the legacy source in the same batch so a changed source cannot be copied silently.
        // New keys omit their lock as required by Cloud Save; stop older clients during migration.
        const saved = await api.setProtectedItemBatch(context.projectId, context.playerId, { data });
        if (!currentLevels && legacyLevels) {
            const savedLegacy = saved.data.results && saved.data.results.find(item => item.key === LEGACY_LEVELS_KEY);
            if (!savedLegacy || !savedLegacy.writeLock)
                throw Error("Cloud Save did not return the migration write lock; retry initialization before cleanup.");
            legacyLevels.writeLock = savedLegacy.writeLock;
        }
    }

    // Only delete obsolete records after the authoritative level record exists successfully.
    // Cleanup is intentionally retryable: a failed delete never rolls back the migrated levels.
    for (const key of [LEGACY_LEVELS_KEY, LEGACY_BONUSES_KEY]) {
        const item = items[key];
        if (!item) continue;
        if (!item.writeLock)
            throw Error("Missing write lock for legacy player data: " + key);
        await api.deleteProtectedItem(key, context.projectId, context.playerId, item.writeLock);
    }
    return true;
};
