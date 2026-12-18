const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");
const { test } = require("node:test");

const source = fs.readFileSync(path.join(__dirname, "../InitializePlayerData.js"), "utf8");
const profile = require("../persistentStatProfile.json");
const clone = value => JSON.parse(JSON.stringify(value));
const caller = { projectId: "project", playerId: "player" };
const currencies = { essence: 50, aether: 3 };

const inventory = { weapons: ["ice", "fire", "earth"], stances: ["boxing"], skills: ["iceSpike", "slow"] };
const equipped = { weapon: "ice", stance: "boxing", skills: ["iceSpike", "slow"] };

function fixture(initial = {}) {
    const records = clone(initial);
    const versions = Object.fromEntries(Object.keys(records).map(key => [key, 1]));
    const events = [];
    let writes = 0;
    let deletes = 0;
    let conflictKey;
    let deleteConflictKey;
    let failWrite = false;
    let loseResponse = false;
    let failDeleteKey;
    let loseDeleteKey;
    const api = {
        async getProtectedItems(projectId, playerId, keys) {
            assert.equal(projectId, caller.projectId);
            assert.equal(playerId, caller.playerId);
            assert.deepEqual(Array.from(keys), ["currencies", "persistentStatLevel", "persistentStats", "persistentStatBonuses", "inventory", "equipped"]);
            return { data: { results: keys.filter(key => key in records).map(key => ({
                key, value: clone(records[key]), writeLock: String(versions[key])
            })) } };
        },
        async setProtectedItemBatch(projectId, playerId, batch) {
            assert.equal(projectId, caller.projectId);
            assert.equal(playerId, caller.playerId);
            if (failWrite) throw Error("Save failed");
            if (conflictKey) versions[conflictKey]++;
            for (const item of batch.data) {
                if (item.writeLock !== undefined && item.writeLock !== String(versions[item.key]))
                    throw Error("Write conflict: " + item.key);
            }
            for (const item of batch.data) {
                records[item.key] = clone(item.value);
                versions[item.key] = (versions[item.key] || 0) + 1;
            }
            writes++;
            events.push("save");
            if (loseResponse) throw Error("Response lost");
            return { data: { results: batch.data.map(item => ({ key: item.key, writeLock: String(versions[item.key]) })) } };
        },
        async deleteProtectedItem(key, projectId, playerId, writeLock) {
            assert.equal(projectId, caller.projectId);
            assert.equal(playerId, caller.playerId);
            assert.ok(key === "persistentStats" || key === "persistentStatBonuses");
            assert.ok("persistentStatLevel" in records, "cleanup must follow creation of the authoritative levels");
            if (key === failDeleteKey) {
                failDeleteKey = undefined;
                throw Error("Delete failed");
            }
            if (key === deleteConflictKey) versions[key]++;
            if (writeLock !== String(versions[key])) throw Error("Delete conflict: " + key);
            delete records[key];
            delete versions[key];
            deletes++;
            events.push("delete:" + key);
            if (key === loseDeleteKey) throw Error("Delete response lost");
        }
    };
    const sandbox = { module: { exports: {} }, require(name) {
        assert.equal(name, "@unity-services/cloud-save-1.4");
        return { DataApi: class { constructor(context) { assert.equal(context, caller); return api; } } };
    } };
    vm.runInNewContext(source, sandbox);
    return {
        initialize: (context = caller, params = {}) => sandbox.module.exports({ context, params }),
        records: () => clone(records), writes: () => writes, deletes: () => deletes, events,
        loseResponse: () => { loseResponse = true; },
        failWrite: () => { failWrite = true; },
        conflictOn: key => { conflictKey = key; },
        failDeleteOn: key => { failDeleteKey = key; },
        loseDeleteResponseOn: key => { loseDeleteKey = key; },
        deleteConflictOn: key => { deleteConflictKey = key; }
    };
}

test("new players save zero currencies and only persistentStatLevel for stats", async () => {
    const f = fixture();
    assert.equal(await f.initialize(caller, { playerId: "victim", essence: 10000 }), true);
    assert.deepEqual(f.records(), {
        inventory,
        equipped,
        currencies: { essence: 0, aether: 0 },
        persistentStatLevel: Object.fromEntries(Object.keys(profile).map(key => [key, 0]))
    });
    assert.equal(f.writes(), 1);
    assert.equal(f.deletes(), 0);
});

test("grant Earth once to previous starter owners and preserve their selection", async () => {
    const owned = { ...inventory, weapons: ["fire", "future", "ice"], extra: 7 };
    const selected = { ...equipped, weapon: "fire" };
    const f = fixture({ inventory: owned, equipped: selected, currencies, persistentStatLevel: {} });
    await f.initialize();
    await f.initialize();
    assert.deepEqual(f.records().inventory, { ...owned, weapons: [...owned.weapons, "earth"] });
    assert.deepEqual(f.records().equipped, selected);
    assert.equal(f.writes(), 1);
});

test("returning players preserve current levels, currencies and unrelated data without writes", async () => {
    const initial = { inventory, equipped, currencies: { ...currencies, futureCurrency: 8 }, persistentStatLevel: { maxHealth: 4, futureStat: 2 }, otherData: { value: 7 } };
    const f = fixture(initial);
    await f.initialize();
    await f.initialize();
    assert.deepEqual(f.records(), initial);
    assert.equal(f.writes(), 0);
    assert.equal(f.deletes(), 0);
});

test("initialization keeps protected currency limits and ignores client balances", async () => {
    for (const balance of [0, 42, 2147483647]) {
        const balances = { essence: balance, aether: 2147483647 - balance };
        const f = fixture({ currencies: balances, persistentStatLevel: {}, inventory, equipped });
        await f.initialize(caller, { playerId: "other", currencies: { essence: 5, aether: 7 } });
        assert.deepEqual(f.records().currencies, balances);
        assert.equal(f.writes(), 0);
    }
});

test("invalid balances prevent provisioning or migration of either currency", async () => {
    for (const key of ["essence", "aether"]) {
        for (const value of [null, -1, 1.5, "42", 2147483648]) {
            const initial = { currencies: { ...currencies, [key]: value }, persistentStats: { maxHealth: 2 } };
            const f = fixture(initial);
            await assert.rejects(f.initialize(), error => error.message.includes("currencies." + key));
            assert.deepEqual(f.records(), initial);
            assert.deepEqual(f.events, []);
        }
    }
});

test("migration copies purchased levels and removes both obsolete records after saving", async () => {
    const levels = { maxHealth: 4, baseDamage: 2, maxHealthPercentage: 3, futureStat: 9 };
    const f = fixture({ currencies, persistentStats: levels, persistentStatBonuses: { maxHealth: 999 } });
    await f.initialize();
    assert.deepEqual(f.records(), { inventory, equipped, currencies, persistentStatLevel: levels });
    assert.deepEqual(f.events, ["save", "delete:persistentStats", "delete:persistentStatBonuses"]);
    assert.equal(f.writes(), 1);
    assert.equal(f.deletes(), 2);
    await f.initialize();
    assert.equal(f.writes(), 1);
    assert.equal(f.deletes(), 2);
});

test("a missing currency record is initialized without resetting purchased levels", async () => {
    const levels = { maxHealth: 4 };
    for (const key of ["persistentStats", "persistentStatLevel"]) {
        const f = fixture({ [key]: levels });
        await f.initialize();
        assert.deepEqual(f.records(), { inventory, equipped, currencies: { essence: 0, aether: 0 }, persistentStatLevel: levels });
    }
});

test("current levels win over the valid legacy snapshot and obsolete records are cleaned", async () => {
    const current = { maxHealth: 5 };
    const f = fixture({ inventory, equipped, currencies, persistentStatLevel: current, persistentStats: { maxHealth: 3 }, persistentStatBonuses: {} });
    await f.initialize();
    assert.deepEqual(f.records(), { inventory, equipped, currencies, persistentStatLevel: current });
    assert.equal(f.writes(), 0);
    assert.equal(f.deletes(), 2);
});

test("malformed current or legacy levels never reset or delete player records", async () => {
    for (const initial of [
        { currencies: { essence: -1, aether: 0 }, persistentStats: { maxHealth: 2 } },
        { currencies: null },
        { persistentStatLevel: { maxHealth: -1 }, persistentStats: { maxHealth: 2 } },
        { persistentStatLevel: { maxHealth: 2 }, persistentStats: { maxHealth: -1 } },
        { persistentStats: [] },
        { persistentStats: { maxHealth: 1.5 } },
        { persistentStatLevel: { maxHealth: 2147483648 } }
    ]) {
        const f = fixture({ ...initial, persistentStatBonuses: {} });
        const before = f.records();
        await assert.rejects(f.initialize(), /invalid/);
        assert.deepEqual(f.records(), before);
        assert.equal(f.writes(), 0);
        assert.equal(f.deletes(), 0);
    }
});

test("failed saves preserve legacy progression and bonuses", async () => {
    const initial = { currencies, persistentStats: { maxHealth: 2 }, persistentStatBonuses: { maxHealth: 10 } };
    const f = fixture(initial);
    f.failWrite();
    await assert.rejects(f.initialize(), /Save failed/);
    assert.deepEqual(f.records(), initial);
    assert.equal(f.deletes(), 0);
});

test("invalid records identify their exact key or field and keep all data intact", async () => {
    for (const [initial, path, received] of [
        [{ currencies: { essence: "50", aether: 0 } }, "currencies.essence", '"50"'],
        [{ currencies: { essence: 50 } }, "currencies.aether", "<missing>"],
        [{ currencies: JSON.stringify(currencies) }, "currencies", "essence"],
        [{ persistentStatLevel: 0 }, "persistentStatLevel", "received 0"],
        [{ persistentStatLevel: { maxHealth: 1.5 } }, "persistentStatLevel.maxHealth", "1.5"],
        [{ persistentStats: { maxHealth: 2, Stats: {} } }, "persistentStats.Stats", "received {}"]
    ]) {
        const f = fixture(initial);
        await assert.rejects(f.initialize(), error => {
            assert.ok(error.message.includes("'" + path + "'"));
            assert.ok(error.message.includes(received));
            return true;
        });
        assert.deepEqual(f.records(), initial);
        assert.equal(f.writes(), 0);
        assert.equal(f.deletes(), 0);
    }
});

test("conflicts on the source levels or currency reject the entire migration", async () => {
    const initial = { currencies, persistentStats: { maxHealth: 2 }, persistentStatBonuses: {} };
    for (const key of ["currencies", "persistentStats"]) {
        const f = fixture(initial);
        f.conflictOn(key);
        await assert.rejects(f.initialize(), /Write conflict/);
        assert.deepEqual(f.records(), initial);
        assert.equal(f.writes(), 0);
        assert.equal(f.deletes(), 0);
    }
});

test("a lost migration response keeps legacy keys until a retry confirms current levels", async () => {
    const levels = { maxHealth: 2 };
    const f = fixture({ currencies, persistentStats: levels, persistentStatBonuses: {} });
    f.loseResponse();
    await assert.rejects(f.initialize(), /Response lost/);
    assert.deepEqual(f.records(), { inventory, equipped, currencies, persistentStatLevel: levels, persistentStats: levels, persistentStatBonuses: {} });
    assert.equal(f.deletes(), 0);
    await f.initialize();
    assert.deepEqual(f.records(), { inventory, equipped, currencies, persistentStatLevel: levels });
    assert.equal(f.writes(), 1);
});

test("cleanup can resume after failure deleting either obsolete key", async () => {
    for (const key of ["persistentStats", "persistentStatBonuses"]) {
        const levels = { maxHealth: 2 };
        const f = fixture({ currencies, persistentStats: levels, persistentStatBonuses: {} });
        f.failDeleteOn(key);
        await assert.rejects(f.initialize(), /Delete failed/);
        assert.deepEqual(f.records().persistentStatLevel, levels);
        assert.ok(key in f.records());
        await f.initialize();
        assert.deepEqual(f.records(), { inventory, equipped, currencies, persistentStatLevel: levels });
        assert.equal(f.writes(), 1);
    }
});

test("changed legacy data is not deleted using a stale lock", async () => {
    const f = fixture({ currencies, persistentStatLevel: { maxHealth: 4 }, persistentStats: { maxHealth: 2 }, persistentStatBonuses: {} });
    f.deleteConflictOn("persistentStats");
    await assert.rejects(f.initialize(), /Delete conflict/);
    assert.ok("persistentStats" in f.records());
    assert.ok("persistentStatBonuses" in f.records());
    assert.equal(f.deletes(), 0);
});

test("a lost delete response can be retried after either legacy key was already removed", async () => {
    for (const key of ["persistentStats", "persistentStatBonuses"]) {
        const levels = { maxHealth: 2 };
        const f = fixture({ currencies, persistentStats: levels, persistentStatBonuses: {} });
        f.loseDeleteResponseOn(key);
        await assert.rejects(f.initialize(), /Delete response lost/);
        assert.equal(key in f.records(), false);
        await f.initialize();
        assert.deepEqual(f.records(), { inventory, equipped, currencies, persistentStatLevel: levels });
        assert.equal(f.writes(), 1);
    }
});

test("legacy bonuses alone are removed only after new level state is saved", async () => {
    const f = fixture({ persistentStatBonuses: { maxHealth: 999 } });
    await f.initialize();
    assert.equal("persistentStatBonuses" in f.records(), false);
    assert.equal(Object.keys(f.records().persistentStatLevel).length, 13);
    assert.deepEqual(f.events, ["save", "delete:persistentStatBonuses"]);
});

test("unauthenticated initialization fails before any write or cleanup", async () => {
    const f = fixture();
    await assert.rejects(f.initialize({}), /Sign in/);
    assert.equal(f.writes(), 0);
    assert.equal(f.deletes(), 0);
});

test("existing accounts receive only missing inventory and equipped once, ignoring client grants", async () => {
    const initial = { currencies, persistentStatLevel: { defense: 5 }, extra: "kept" };
    const f = fixture(initial);
    await f.initialize(caller, { inventory: { weapons: ["unearned"] }, equipped: { weapon: "unearned" } });
    await f.initialize();
    assert.deepEqual(f.records(), { ...initial, inventory, equipped });
    assert.equal(f.writes(), 1);
});

test("legacy inventory spells field migrates to skills while keeping owned items and unknown IDs", async () => {
    const legacy = { weapons: ["future"], stances: ["boxing", "future"], spells: ["slow", "futureSkill"], extra: 7 };
    const f = fixture({ inventory: legacy });
    await f.initialize();
    assert.deepEqual(f.records().inventory, { weapons: ["future"], stances: ["boxing", "future"], skills: ["slow", "futureSkill"], extra: 7 });
    assert.deepEqual(f.records().equipped, { weapon: "future", stance: "boxing", skills: ["slow"] });
    assert.equal(f.writes(), 1);
    await f.initialize();
    assert.equal(f.writes(), 1);
});

test("existing inventory skills wins over duplicate legacy spells field", async () => {
    const f = fixture({
        inventory: { weapons: ["ice"], stances: ["boxing"], skills: ["iceSpike"], spells: ["slow"] },
        equipped: { weapon: "ice", stance: "boxing", skills: ["iceSpike"] }
    });
    await f.initialize();
    assert.deepEqual(f.records().inventory, { weapons: ["ice"], stances: ["boxing"], skills: ["iceSpike"] });
    assert.equal(f.writes(), 1);
});

test("owned items and unknown IDs survive provisioning missing account data", async () => {
    const owned = { weapons: ["future"], stances: ["boxing", "future"], skills: [], extra: 7 };
    const f = fixture({ inventory: owned });
    await f.initialize();
    assert.deepEqual(f.records().inventory, owned);
    assert.deepEqual(f.records().equipped, { weapon: "future", stance: "boxing", skills: [] });
});

test("custom valid equipped loadout and unknown extra fields survive initialization without writes", async () => {
    const customEquipped = { weapon: null, stance: "boxing", skills: ["iceSpike"], futureSlot: "ok" };
    const f = fixture({
        inventory,
        equipped: customEquipped,
        currencies: { essence: 0, aether: 0 },
        persistentStatLevel: { maxHealth: 0 }
    });
    await f.initialize();
    assert.deepEqual(f.records().equipped, customEquipped);
    assert.equal(f.writes(), 0);
});

test("malformed inventory blocks writes and legacy cleanup", async () => {
    for (const value of [null, {}, [], { ...inventory, weapons: "ice" }, { ...inventory, skills: [3] },
        { ...inventory, weapons: ["ice", "ice"] }, { ...inventory, stances: [" "] },
        { weapons: ["ice"], stances: ["boxing"] }]) {
        const initial = { inventory: value, persistentStats: { range: 1 } };
        const f = fixture(initial);
        await assert.rejects(f.initialize(), /inventory/);
        assert.deepEqual(f.records(), initial);
        assert.equal(f.writes(), 0);
        assert.equal(f.deletes(), 0);
    }
});

test("malformed equipped blocks writes and legacy cleanup", async () => {
    for (const value of [null, {}, [], { ...equipped, weapon: "" }, { ...equipped, stance: " " },
        { ...equipped, weapon: 5 }, { ...equipped, skills: "iceSpike" }, { ...equipped, skills: ["slow", "slow"] }]) {
        const initial = { inventory, equipped: value, persistentStats: { range: 1 } };
        const f = fixture(initial);
        await assert.rejects(f.initialize(), /equipped/);
        assert.deepEqual(f.records(), initial);
        assert.equal(f.writes(), 0);
        assert.equal(f.deletes(), 0);
    }
});
