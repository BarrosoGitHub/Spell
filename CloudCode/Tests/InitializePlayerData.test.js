const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");
const { test } = require("node:test");

const source = fs.readFileSync(path.join(__dirname, "../InitializePlayerData.js"), "utf8");
const gains = require("../persistentStatProfile.json");
const clone = value => JSON.parse(JSON.stringify(value));
const caller = { projectId: "project", playerId: "player" };

function fixture(initial = {}) {
    const records = clone(initial);
    const versions = Object.fromEntries(Object.keys(records).map(key => [key, 1]));
    let writes = 0;
    let beforeWrite = () => {};
    let loseResponse = false;
    const api = {
        async getProtectedItems(projectId, playerId, keys) {
            assert.equal(projectId, caller.projectId);
            assert.equal(playerId, caller.playerId);
            assert.deepEqual(Array.from(keys), ["currencies", "persistentStats"]);
            return { data: { results: keys.filter(key => key in records).map(key => ({
                key, value: clone(records[key]), writeLock: String(versions[key])
            })) } };
        },
        async setProtectedItemBatch(projectId, playerId, batch) {
            assert.equal(projectId, caller.projectId);
            assert.equal(playerId, caller.playerId);
            beforeWrite();
            for (const item of batch.data) {
                if (item.writeLock !== undefined && item.writeLock !== String(versions[item.key]))
                    throw Error("Write conflict: " + item.key);
            }
            for (const item of batch.data) {
                records[item.key] = clone(item.value);
                versions[item.key] = (versions[item.key] || 0) + 1;
            }
            writes++;
            if (loseResponse) throw Error("Response lost");
        }
    };
    const sandbox = { module: { exports: {} }, require(name) {
        assert.equal(name, "@unity-services/cloud-save-1.4");
        return { DataApi: class { constructor(context) { assert.equal(context, caller); return api; } } };
    } };
    vm.runInNewContext(source, sandbox);
    return {
        initialize: (context = caller, params = {}) => sandbox.module.exports({ context, params }),
        records: () => clone(records), writes: () => writes,
        loseResponse: () => { loseResponse = true; },
        conflictOn: key => { beforeWrite = () => { versions[key]++; }; }
    };
}

test("first sign-in creates zero currencies and all thirteen levels without saved bonuses", async () => {
    const f = fixture();
    assert.equal(await f.initialize(caller, { playerId: "victim", essence: 10000 }), true);
    const records = f.records();
    assert.deepEqual(records.currencies, { essence: 0, aether: 0 });
    assert.deepEqual(records.persistentStats, Object.fromEntries(Object.keys(gains).map(key => [key, 0])));
    assert.equal("persistentStatBonuses" in records, false);
    assert.equal(f.writes(), 1);
});

test("returning players keep balances and progression with no additional writes", async () => {
    const seed = fixture();
    await seed.initialize();
    const initial = seed.records();
    initial.currencies.essence = 123;
    initial.currencies.futureCurrency = 7;
    initial.persistentStats.maxHealth = 4;
    const f = fixture(initial);
    await f.initialize();
    await f.initialize();
    assert.deepEqual(f.records(), initial);
    assert.equal(f.writes(), 0);
});

test("partial accounts keep existing currency while missing stats start at zero", async () => {
    const currencies = { essence: 50, aether: 12, futureCurrency: 8 };
    const f = fixture({ currencies });
    await f.initialize();
    assert.deepEqual(f.records().currencies, currencies);
    assert.ok(Object.values(f.records().persistentStats).every(level => level === 0));
});

test("existing levels are preserved without reading global gains or writing bonuses", async () => {
    const levels = { maxHealth: 4, maxHealthPercentage: 2, baseDamage: 3, futureStat: 9 };
    const f = fixture({ persistentStats: levels });
    await f.initialize();
    assert.deepEqual(f.records().persistentStats, levels);
    assert.deepEqual(f.records().currencies, { essence: 0, aether: 0 });
    assert.equal("persistentStatBonuses" in f.records(), false);
});

test("invalid existing levels or currencies fail without resetting anything", async () => {
    for (const initial of [
        { currencies: { essence: -1, aether: 0 } },
        { currencies: { essence: 1.5, aether: 0 } },
        { currencies: null },
        { persistentStats: { maxHealth: -1 } },
        { persistentStats: [] }
    ]) {
        const f = fixture(initial);
        await assert.rejects(f.initialize(), /invalid/);
        assert.deepEqual(f.records(), initial);
        assert.equal(f.writes(), 0);
    }
});

test("legacy saved bonuses do not affect initialization and are left untouched", async () => {
    const legacy = { maxHealth: 999 };
    const f = fixture({ persistentStatBonuses: legacy });
    await f.initialize();
    assert.deepEqual(f.records().persistentStatBonuses, legacy);
    assert.ok(Object.values(f.records().persistentStats).every(level => level === 0));
});

test("conflicts on existing keys abort the entire repair", async () => {
    for (const initial of [{ currencies: { essence: 50, aether: 3 } }, { persistentStats: { maxHealth: 2 } }]) {
        const key = Object.keys(initial)[0];
        const f = fixture(initial);
        f.conflictOn(key);
        await assert.rejects(f.initialize(), /Write conflict/);
        assert.deepEqual(f.records(), initial);
        assert.equal(f.writes(), 0);
    }
});

test("a lost creation response can be retried without another write", async () => {
    const f = fixture();
    f.loseResponse();
    await assert.rejects(f.initialize(), /Response lost/);
    const records = f.records();
    assert.equal(await f.initialize(), true);
    assert.deepEqual(f.records(), records);
    assert.equal(f.writes(), 1);
});

test("unauthenticated initialization fails before any write", async () => {
    const f = fixture();
    await assert.rejects(f.initialize({}), /Sign in/);
    assert.equal(f.writes(), 0);
});
