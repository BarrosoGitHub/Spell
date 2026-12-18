const { DataApi } = require("@unity-services/cloud-save-1.4");
const CURRENCIES_KEY = "currencies";
const INVENTORY_KEY = "inventory";
const EQUIPPED_KEY = "equipped";
const LEVELS_KEY = "persistentStatLevel";
const LEGACY_LEVELS_KEY = "persistentStats";
const LEGACY_BONUSES_KEY = "persistentStatBonuses";
const LEVEL_KEYS = [
    "maxHealth", "baseDamage", "attackSpeed", "movementSpeed", "defense", "criticalChance",
    "criticalDamage", "multishotChance", "range", "maxHealthPercentage", "baseDamagePercentage",
    "attackSpeedPercentage", "defensePercentage"
];
const DEFAULT_STARTER_SKILLS = ["iceSpike", "slow"];

function isObject(value) {
    return value !== null && typeof value === "object" && !Array.isArray(value);
}

function isAmount(value) {
    return Number.isInteger(value) && value >= 0 && value <= 2147483647;
}

function isValidId(value) {
    return typeof value === "string" && value.length > 0 && value.trim() === value;
}

function invalidValue(path, expected, value) {
    const json = value === undefined ? "<missing>" : JSON.stringify(value);
    const preview = json.length > 180 ? json.slice(0, 180) + "..." : json;
    return Error("Protected player data is invalid at '" + path + "': expected " + expected +
        ", received " + preview + ". Existing player data was not reset.");
}

function validateIdArray(path, ids) {
    if (!Array.isArray(ids) || ids.some(id => !isValidId(id)) || new Set(ids).size !== ids.length)
        throw invalidValue(path, "an array of unique nonempty item IDs", ids);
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
    validateIdArray(INVENTORY_KEY + ".weapons", value.weapons);
    validateIdArray(INVENTORY_KEY + ".stances", value.stances);

    const hasSkills = Object.prototype.hasOwnProperty.call(value, "skills");
    const hasSpells = Object.prototype.hasOwnProperty.call(value, "spells");
    if (hasSkills) validateIdArray(INVENTORY_KEY + ".skills", value.skills);
    if (hasSpells) validateIdArray(INVENTORY_KEY + ".spells", value.spells);
    if (!hasSkills && !hasSpells)
        throw invalidValue(INVENTORY_KEY + ".skills", "an array of unique nonempty item IDs", value.skills);
}

function migrateInventory(value) {
    const hasSkills = Object.prototype.hasOwnProperty.call(value, "skills");
    const hasSpells = Object.prototype.hasOwnProperty.call(value, "spells");
    const grantEarth = value.weapons.includes("ice") && value.weapons.includes("fire") &&
        !value.weapons.includes("earth");
    if (!hasSpells && !grantEarth) return { migrated: false, value };

    const next = { ...value };
    if (grantEarth) next.weapons = [...value.weapons, "earth"];
    if (!hasSkills) next.skills = value.spells;
    delete next.spells;
    return { migrated: true, value: next };
}

function validateEquipped(value) {
    if (!isObject(value))
        throw invalidValue(EQUIPPED_KEY, "a JSON object of equipped items", value);
    if (value.weapon !== null && !isValidId(value.weapon))
        throw invalidValue(EQUIPPED_KEY + ".weapon", "null or a nonempty item ID", value.weapon);
    if (value.stance !== null && !isValidId(value.stance))
        throw invalidValue(EQUIPPED_KEY + ".stance", "null or a nonempty item ID", value.stance);
    validateIdArray(EQUIPPED_KEY + ".skills", value.skills);
}

function createDefaultInventory() {
    return {
        weapons: ["ice", "fire", "earth"],
        stances: ["boxing"],
        skills: [...DEFAULT_STARTER_SKILLS]
    };
}

function createDefaultEquipped(inventory) {
    return {
        weapon: inventory.weapons.includes("ice")
            ? "ice"
            : (inventory.weapons.length > 0 ? inventory.weapons[0] : null),
        stance: inventory.stances.includes("boxing")
            ? "boxing"
            : (inventory.stances.length > 0 ? inventory.stances[0] : null),
        skills: DEFAULT_STARTER_SKILLS.filter(id => inventory.skills.includes(id))
    };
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
        [CURRENCIES_KEY, LEVELS_KEY, LEGACY_LEVELS_KEY, LEGACY_BONUSES_KEY, INVENTORY_KEY, EQUIPPED_KEY]);
    const items = Object.fromEntries(loaded.data.results.map(item => [item.key, item]));
    const currencies = items[CURRENCIES_KEY] ? items[CURRENCIES_KEY].value : { essence: 0, aether: 0 };
    const currentLevels = items[LEVELS_KEY];
    const legacyLevels = items[LEGACY_LEVELS_KEY];
    const inventoryItem = items[INVENTORY_KEY];
    const equippedItem = items[EQUIPPED_KEY];
    validateCurrencies(currencies);
    if (inventoryItem) validateInventory(inventoryItem.value);
    if (equippedItem) validateEquipped(equippedItem.value);
    if (currentLevels) validateLevels(LEVELS_KEY, currentLevels.value);
    if (legacyLevels) validateLevels(LEGACY_LEVELS_KEY, legacyLevels.value);

    // The current record is authoritative after migration; never replace it with an older snapshot.
    const levels = currentLevels ? currentLevels.value : legacyLevels ? legacyLevels.value
        : Object.fromEntries(LEVEL_KEYS.map(key => [key, 0]));
    const data = [];
    let resolvedInventory;
    if (!inventoryItem) {
        resolvedInventory = createDefaultInventory();
        data.push({ key: INVENTORY_KEY, value: resolvedInventory });
    } else {
        const inventoryMigration = migrateInventory(inventoryItem.value);
        resolvedInventory = inventoryMigration.value;
        if (inventoryMigration.migrated)
            data.push(lockedItem(INVENTORY_KEY, resolvedInventory, inventoryItem));
    }
    if (!equippedItem) {
        data.push({ key: EQUIPPED_KEY, value: createDefaultEquipped(resolvedInventory) });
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
