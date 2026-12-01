const { DataApi } = require("@unity-services/cloud-save-1.4");
const CURRENCIES_KEY = "currencies";
const STATS_KEY = "persistentStats";
const BONUSES_KEY = "persistentStatBonuses";
const MAX_INT = 2147483647;

function isAmount(value) {
    return Number.isInteger(value) && value >= 0 && value <= MAX_INT;
}

function reply(validated, code, currencies, key, value, stats, bonuses) {
    return {
        Validated: validated,
        Code: code,
        Data: {
            EssenceBalance: currencies.essence,
            AetherBalance: currencies.aether,
            Key: key,
            Value: value,
            LevelsJson: JSON.stringify(stats),
            BonusesJson: JSON.stringify(bonuses)
        }
    };
}

function calculateBonuses(levels, gains) {
    const fields = {
        maxHealth: "maxHealth", baseDamage: "baseDamage", attackSpeed: "attackSpeed",
        movementSpeed: "movementSpeed", defense: "defense", criticalChance: "criticalChance",
        criticalDamage: "criticalDamage", multishotChance: "multishotChance", range: "range",
        maxHealthPercentage: "maxHealthPerc", baseDamagePercentage: "baseDamagePerc",
        attackSpeedPercentage: "attackSpeedPerc", defensePercentage: "defensePerc"
    };
    const bonuses = {};
    for (const [key, field] of Object.entries(fields)) {
        if (!gains || typeof gains[key] !== "number" || !Number.isFinite(gains[key]))
            throw Error("Configure persistentStatGains for " + key);
        const value = (levels[key] || 0) * gains[key];
        if (!Number.isFinite(value) || Math.abs(value) > 3.4028234663852886e38)
            throw Error("Persistent stat bonus exceeds the client float range: " + key);
        bonuses[field] = value;
    }
    return bonuses;
}

module.exports = async ({ params, context }) => {
    if (!context.playerId)
        throw Error("Sign in before submitting transactions.");
    if (params.type !== "PersistentStat")
        throw Error("Unknown transaction type.");
    const data = params.data;
    if (!data || typeof data !== "object" || Array.isArray(data) ||
        typeof data.key !== "string" || !/^[A-Za-z][A-Za-z0-9]{0,63}$/.test(data.key))
        throw Error("Supply a persistent stat key.");

    const api = new DataApi(context);
    const loaded = await api.getProtectedItems(context.projectId, context.playerId, [CURRENCIES_KEY, STATS_KEY, BONUSES_KEY]);
    const currencyItem = loaded.data.results.find(item => item.key === CURRENCIES_KEY);
    const bonusItem = loaded.data.results.find(item => item.key === BONUSES_KEY);
    const statsItem = loaded.data.results.find(item => item.key === STATS_KEY);
    if (!currencyItem || !currencyItem.writeLock || !statsItem || !statsItem.writeLock || !bonusItem || !bonusItem.writeLock)
        throw Error("Provision the player's protected currencies, persistentStats and persistentStatBonuses records first.");

    const currencies = currencyItem.value;
    const stats = statsItem.value;
    if (!currencies || !isAmount(currencies.essence) || !isAmount(currencies.aether) ||
        !stats || typeof stats !== "object" || Array.isArray(stats) || !Object.values(stats).every(isAmount))
        throw Error("The player's cloud currency or stat data is invalid.");
    const level = Object.prototype.hasOwnProperty.call(stats, data.key) ? stats[data.key] : 0;

    const rules = await api.getPrivateCustomItems(context.projectId, "transactionRules", ["persistentStatUpgrades", "persistentStatGains"]);
    const config = rules.data.results.find(item => item.key === "persistentStatUpgrades");
    const gainConfig = rules.data.results.find(item => item.key === "persistentStatGains");
    let bonuses = calculateBonuses(stats, gainConfig && gainConfig.value);
    const costs = config && config.value && Object.prototype.hasOwnProperty.call(config.value, data.key)
        ? config.value[data.key] : null;
    if (!Array.isArray(costs) || !costs.every(isAmount))
        throw Error("Configure server Essence costs for persistent stat " + data.key);
    if (level >= costs.length || level === MAX_INT)
        return reply(false, "MaxValueReached", currencies, data.key, level, stats, bonuses);
    if (currencies.essence < costs[level])
        return reply(false, "InsufficientEssence", currencies, data.key, level, stats, bonuses);

    currencies.essence -= costs[level];
    stats[data.key] = level + 1;
    bonuses = calculateBonuses(stats, gainConfig.value);
    // A conflict on either key rejects the entire batch: never charge without the upgrade.
    await api.setProtectedItemBatch(context.projectId, context.playerId, {
        data: [
            { key: CURRENCIES_KEY, value: currencies, writeLock: currencyItem.writeLock },
            { key: STATS_KEY, value: stats, writeLock: statsItem.writeLock },
            { key: BONUSES_KEY, value: bonuses, writeLock: bonusItem.writeLock }
        ]
    });
    return reply(true, "Accepted", currencies, data.key, stats[data.key], stats, bonuses);
};

module.exports.params = {
    type: { type: "String", required: true },
    data: { type: "JSON", required: true }
};
