const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");
const { test } = require("node:test");

const source = fs.readFileSync(path.join(__dirname, "../GetPersistentStats.js"), "utf8");
const defaultProfile = require("../persistentStatProfile.json");
const caller = { projectId: "project", playerId: "player" };
const clone = value => JSON.parse(JSON.stringify(value));

function fixture(levels = { maxHealth: 3 }, profile = { ...defaultProfile }, prices = { maxHealth: [10, 25] }) {
    const api = {
        async getProtectedItems(projectId, playerId, keys) {
            assert.equal(projectId, caller.projectId);
            assert.equal(playerId, caller.playerId);
            assert.deepEqual(Array.from(keys), ["persistentStatLevel"]);
            return { data: { results: levels === undefined ? [] : [{ key: "persistentStatLevel", value: levels }] } };
        },
        async getPrivateCustomItems(projectId, customId, keys) {
            assert.equal(projectId, caller.projectId);
            assert.equal(customId, "persistentStatRules");
            assert.deepEqual(Array.from(keys), ["persistentStatProfile", "persistentStatUpgradePrices"]);
            const results = [];
            if (profile) results.push({ key: "persistentStatProfile", value: profile });
            if (prices) results.push({ key: "persistentStatUpgradePrices", value: prices });
            return { data: { results } };
        }
        // No write API: loading returns source objects, never saved derived stats.
    };
    const sandbox = { module: { exports: {} }, require(name) {
        assert.equal(name, "@unity-services/cloud-save-1.4");
        return { DataApi: class { constructor(context) { assert.equal(context, caller); return api; } } };
    } };
    vm.runInNewContext(source, sandbox);
    return {
        load: (context = caller, params = {}) => sandbox.module.exports({ context, params }),
        setLevels: value => { levels = value; }, profile
    };
}

test("load returns authenticated player levels and global profile objects without calculated bonuses", async () => {
    const levels = { maxHealth: 3, baseDamage: 2, maxHealthPercentage: 4, futureStat: 8 };
    const profile = { ...defaultProfile, maxHealth: 5, maxHealthPercentage: 0.1 };
    const prices = { maxHealth: [15, 40] };
    const f = fixture(levels, profile, prices);
    const result = await f.load(caller, { playerId: "victim", levels: { maxHealth: 999 } });
    assert.deepEqual(clone(result), { Levels: levels, Profile: profile, UpgradePrices: prices, RulesCustomId: "persistentStatRules" });
    assert.equal("BonusesJson" in result, false);
    assert.equal("LevelsJson" in result, false);
});

test("the next load returns updated global gains without rewriting player levels", async () => {
    const levels = { maxHealth: 3 };
    const f = fixture(levels);
    assert.equal((await f.load()).Profile.maxHealth, 1);
    f.profile.maxHealth = 5;
    assert.equal((await f.load()).Profile.maxHealth, 5);
    assert.deepEqual(levels, { maxHealth: 3 });
});

test("zero or absent level fields remain raw levels for client calculation", async () => {
    const result = await fixture({}).load();
    assert.deepEqual(clone(result.Levels), {});
    assert.deepEqual(clone(result.Profile), defaultProfile);
});

test("missing prices do not block retrieving levels and the shared profile", async () => {
    const result = await fixture({ maxHealth: 2 }, { ...defaultProfile }, null).load();
    assert.equal(result.UpgradePrices, null);
    assert.equal(result.Levels.maxHealth, 2);
});

test("missing or malformed levels and profiles fail without a fallback", async () => {
    const missing = fixture();
    missing.setLevels(undefined);
    await assert.rejects(missing.load(), /Initialize/);
    for (const levels of [null, [], { maxHealth: -1 }, { maxHealth: 1.5 }, { maxHealth: 2147483648 }])
        await assert.rejects(fixture(levels).load(), /invalid/);
    for (const profile of [null, {}, { ...defaultProfile, maxHealth: "5" }, { ...defaultProfile, maxHealth: Infinity }, { ...defaultProfile, maxHealth: 3.5e38 }])
        await assert.rejects(fixture({}, profile).load(), /persistentStatProfile/);
});

test("a valid profile may contain zero and negative gains; no multiplication occurs on the server", async () => {
    const profile = { ...defaultProfile, maxHealth: -2, maxHealthPercentage: 0, baseDamage: 3.4e38 };
    const result = await fixture({ baseDamage: 2 }, profile).load();
    assert.deepEqual(clone(result.Profile), profile);
    assert.equal(result.Levels.baseDamage, 2);
});

test("unauthenticated loads are rejected", async () => {
    await assert.rejects(fixture().load({}), /Sign in/);
});
