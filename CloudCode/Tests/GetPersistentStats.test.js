const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");
const { test } = require("node:test");

const source = fs.readFileSync(path.join(__dirname, "../GetPersistentStats.js"), "utf8");
const defaultGains = require("../persistentStatProfile.json");
const caller = { projectId: "project", playerId: "player" };

function fixture(levels = { maxHealth: 3 }, gains = { ...defaultGains }, prices = { maxHealth: [10, 25] }) {
    const api = {
        async getProtectedItems(projectId, playerId, keys) {
            assert.equal(projectId, caller.projectId);
            assert.equal(playerId, caller.playerId);
            // Loading must never depend on a per-player bonus record.
            assert.deepEqual(Array.from(keys), ["persistentStats"]);
            return { data: { results: levels === undefined ? [] : [{ key: "persistentStats", value: levels }] } };
        },
        async getPrivateCustomItems(projectId, customId, keys) {
            assert.equal(projectId, caller.projectId);
            assert.equal(customId, "persistentStatRules");
            assert.deepEqual(Array.from(keys), ["persistentStatProfile", "persistentStatUpgradePrices"]);
            const results = [];
            if (gains) results.push({ key: "persistentStatProfile", value: gains });
            if (prices) results.push({ key: "persistentStatUpgradePrices", value: prices });
            return { data: { results } };
        }
        // No write API: a load must only derive a response from levels and global gains.
    };
    const sandbox = { module: { exports: {} }, require(name) {
        assert.equal(name, "@unity-services/cloud-save-1.4");
        return { DataApi: class { constructor(context) { assert.equal(context, caller); return api; } } };
    } };
    vm.runInNewContext(source, sandbox);
    return {
        load: (context = caller, params = {}) => sandbox.module.exports({ context, params }),
        setLevels: value => { levels = value; }, gains
    };
}

test("load derives bonuses from levels and shared gains without saving results", async () => {
    const levels = { maxHealth: 3, baseDamage: 2, maxHealthPercentage: 4, futureStat: 8 };
    const f = fixture(levels, { ...defaultGains, maxHealth: 5, maxHealthPercentage: 0.1 });
    const result = await f.load(caller, { playerId: "victim", levels: { maxHealth: 999 } });
    assert.deepEqual(JSON.parse(result.LevelsJson), levels);
    const bonuses = JSON.parse(result.BonusesJson);
    assert.equal(bonuses.maxHealth, 15);
    assert.equal(bonuses.baseDamage, 2);
    assert.equal(bonuses.maxHealthPerc, 0.4);
    assert.equal(bonuses.attackSpeed, 0);
    assert.equal(Object.keys(bonuses).length, 13);
});

test("changing the global gains changes the next load without rewriting player levels", async () => {
    const levels = { maxHealth: 3 };
    const f = fixture(levels);
    assert.equal(JSON.parse((await f.load()).BonusesJson).maxHealth, 3);
    f.gains.maxHealth = 5;
    assert.equal(JSON.parse((await f.load()).BonusesJson).maxHealth, 15);
    assert.deepEqual(levels, { maxHealth: 3 });
});

test("zero and missing level fields derive zero bonuses", async () => {
    const result = await fixture({}).load();
    assert.ok(Object.values(JSON.parse(result.BonusesJson)).every(value => value === 0));
});

test("diagnostics return the actual global profile and prices read from Private Game Data", async () => {
    const gains = { ...defaultGains, maxHealth: 5 };
    const prices = { maxHealth: [15, 40], baseDamage: [20] };
    const result = await fixture({ maxHealth: 2 }, gains, prices).load();
    assert.equal(result.RulesCustomId, "persistentStatRules");
    assert.deepEqual(JSON.parse(result.ProfileJson), gains);
    assert.deepEqual(JSON.parse(result.UpgradePricesJson), prices);
    assert.equal(JSON.parse(result.BonusesJson).maxHealth, 10);
});

test("missing prices are visible in diagnostics without blocking stat loading", async () => {
    const result = await fixture({ maxHealth: 2 }, { ...defaultGains }, null).load();
    assert.equal(result.UpgradePricesJson, null);
    assert.equal(JSON.parse(result.BonusesJson).maxHealth, 2);
});

test("missing or malformed levels and global gains fail without a fallback", async () => {
    const missing = fixture();
    missing.setLevels(undefined);
    await assert.rejects(missing.load(), /Provision/);
    for (const levels of [null, [], { maxHealth: -1 }, { maxHealth: 1.5 }, { maxHealth: 2147483648 }])
        await assert.rejects(fixture(levels).load(), /invalid/);
    for (const gains of [null, {}, { ...defaultGains, maxHealth: "5" }, { ...defaultGains, maxHealth: Infinity }])
        await assert.rejects(fixture({}, gains).load(), /Configure/);
    await assert.rejects(fixture({ maxHealth: 2 }, { ...defaultGains, maxHealth: 3.4e38 }).load(), /float range/);
});

test("unauthenticated loads are rejected", async () => {
    await assert.rejects(fixture().load({}), /Sign in/);
});

test("loading and upgrading produce the same bonuses for all global gain fields", async () => {
    const gains = Object.fromEntries(Object.keys(defaultGains).map((key, index) => [key, (index + 1) * 0.1]));
    const levels = Object.fromEntries(Object.keys(defaultGains).map((key, index) => [key, index + 1]));
    let savedLevels;
    const api = {
        async getProtectedItems() {
            return { data: { results: [
                { key: "currencies", value: { essence: 100, aether: 0 }, writeLock: "currency-lock" },
                { key: "persistentStats", value: { ...levels }, writeLock: "stat-lock" }
            ] } };
        },
        async getPrivateCustomItems() {
            return { data: { results: [
                { key: "persistentStatProfile", value: gains },
                { key: "persistentStatUpgradePrices", value: { maxHealth: [10, 20] } }
            ] } };
        },
        async setProtectedItemBatch(projectId, playerId, batch) {
            savedLevels = batch.data.find(item => item.key === "persistentStats").value;
        }
    };
    const sandbox = { module: { exports: {} }, require: () => ({ DataApi: class { constructor() { return api; } } }) };
    vm.runInNewContext(fs.readFileSync(path.join(__dirname, "../ProcessTransaction.js"), "utf8"), sandbox);
    const upgraded = await sandbox.module.exports({ context: caller, params: { type: "PersistentStat", data: { key: "maxHealth" } } });
    const loaded = await fixture(savedLevels, gains).load();
    assert.deepEqual(JSON.parse(loaded.LevelsJson), JSON.parse(upgraded.Data.LevelsJson));
    assert.deepEqual(JSON.parse(loaded.BonusesJson), JSON.parse(upgraded.Data.BonusesJson));
});
