const { DataApi } = require("@unity-services/cloud-save-1.4");
const INVENTORY_KEY = "inventory";
const EQUIPPED_KEY = "equipped";

function isObject(value) {
    return value !== null && typeof value === "object" && !Array.isArray(value);
}

function isValidId(value) {
    return typeof value === "string" && value.length > 0 && value.trim() === value;
}

function isIdArray(ids) {
    return Array.isArray(ids) && !ids.some(id => !isValidId(id)) && new Set(ids).size === ids.length;
}

function isValidInventory(value) {
    return isObject(value) &&
        isIdArray(value.weapons) &&
        isIdArray(value.stances) &&
        isIdArray(value.skills);
}

function isValidEquipped(value) {
    return isObject(value) &&
        (value.weapon === null || isValidId(value.weapon)) &&
        (value.stance === null || isValidId(value.stance)) &&
        isIdArray(value.skills);
}

function arraysEqual(a, b) {
    if (a.length !== b.length) return false;
    for (let i = 0; i < a.length; i++) {
        if (a[i] !== b[i]) return false;
    }
    return true;
}

function reply(validated, code, equipped) {
    return {
        Validated: validated,
        Code: code,
        Equipped: equipped
    };
}

module.exports = async ({ params, context }) => {
    if (!context.playerId)
        throw Error("Sign in before updating equipped items.");

    const requested = params && params.equipped;
    if (!isValidEquipped(requested))
        throw Error("Supply an equipped object with weapon, stance, and unique skill IDs.");

    const api = new DataApi(context);
    const loaded = await api.getProtectedItems(context.projectId, context.playerId, [INVENTORY_KEY, EQUIPPED_KEY]);
    const inventoryItem = loaded.data.results.find(item => item.key === INVENTORY_KEY);
    const equippedItem = loaded.data.results.find(item => item.key === EQUIPPED_KEY);
    if (!inventoryItem || !equippedItem || !equippedItem.writeLock)
        throw Error("Provision the player's protected inventory and equipped records first.");

    const inventory = inventoryItem.value;
    const currentEquipped = equippedItem.value;
    if (!isValidInventory(inventory) || !isValidEquipped(currentEquipped))
        throw Error("The player's cloud inventory or equipped data is invalid.");

    if (requested.weapon !== null && !inventory.weapons.includes(requested.weapon))
        return reply(false, "WeaponNotOwned", currentEquipped);
    if (requested.stance !== null && !inventory.stances.includes(requested.stance))
        return reply(false, "StanceNotOwned", currentEquipped);
    if (requested.skills.some(id => !inventory.skills.includes(id)))
        return reply(false, "SkillNotOwned", currentEquipped);

    if (currentEquipped.weapon === requested.weapon &&
        currentEquipped.stance === requested.stance &&
        arraysEqual(currentEquipped.skills, requested.skills))
        return reply(true, "Accepted", currentEquipped);

    const nextEquipped = {
        ...currentEquipped,
        weapon: requested.weapon,
        stance: requested.stance,
        skills: [...requested.skills]
    };
    await api.setProtectedItemBatch(context.projectId, context.playerId, {
        data: [
            { key: EQUIPPED_KEY, value: nextEquipped, writeLock: equippedItem.writeLock }
        ]
    });
    return reply(true, "Accepted", nextEquipped);
};

module.exports.params = {
    equipped: { type: "JSON", required: true }
};
