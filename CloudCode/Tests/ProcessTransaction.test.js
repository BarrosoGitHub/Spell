const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");
const { test } = require("node:test");

const source = fs.readFileSync(path.join(__dirname, "../ProcessTransaction.js"), "utf8");
const clone = value => JSON.parse(JSON.stringify(value));
const caller = { projectId: "project", playerId: "player" };
const gains = require("../persistentStatProfile.json");
const upgrade = { type: "PersistentStat", data: { key: "maxHealth" } };

function fixture(overrides = {}, costs = [10, 25], serverGains = gains) {
    const records = { currencies: { essence: 100, aether: 7 }, persistentStatLevel: { maxHealth: 0 }, ...overrides };
    const versions = { currencies: 1, persistentStatLevel: 1 };
    let writes = 0;
    let loseResponse = false;
    let conflictKey;
    const api = {
        async getProtectedItems(projectId, playerId, keys) {
            assert.equal(projectId, caller.projectId);
            assert.equal(playerId, caller.playerId);
            assert.deepEqual(Array.from(keys), ["currencies", "persistentStatLevel"]);
            return { data: { results: keys.filter(key => records[key] !== null).map(key => ({
                key, value: clone(records[key]), writeLock: String(versions[key])
            })) } };
        },
        async getPrivateCustomItems(projectId, customId, keys) {
            assert.equal(customId, "persistentStatRules");
            assert.equal(keys[0], "persistentStatUpgradePrices");
            return { data: { results: [{ key: keys[0], value: { maxHealth: costs } }, {key: "persistentStatProfile", value: serverGains}] } };
        },
        async setProtectedItemBatch(projectId, playerId, batch) {
            assert.equal(projectId, caller.projectId);
            assert.equal(playerId, caller.playerId);
            assert.equal(batch.data.length, 2);
            // Emulate the service's atomic contract: check every lock before writing either key.
            for (const item of batch.data) {
                if (item.key === conflictKey || item.writeLock !== String(versions[item.key]))
                    throw Error("Write conflict: " + item.key);
            }
            for (const item of batch.data) {
                records[item.key] = clone(item.value);
                versions[item.key]++;
            }
            writes++;
            if (loseResponse) {
                loseResponse = false;
                throw Error("Response lost");
            }
        }
    };
    const sandbox = { module: { exports: {} }, require(name) {
        assert.equal(name, "@unity-services/cloud-save-1.4");
        return { DataApi: class { constructor(context) {
            assert.equal(context, caller);
            return api;
        } } };
    } };
    vm.runInNewContext(source, sandbox);
    return {
        submit: (params = upgrade, context = caller) => sandbox.module.exports({ params, context }),
        records: () => clone(records), writes: () => writes,
        loseResponse: () => { loseResponse = true; },
        conflict: key => { conflictKey = key; }
    };
}

test("persistent stat upgrade atomically saves the separate currencies and stats keys", async () => {
    const f = fixture();
    const result = await f.submit({ ...upgrade, data: { ...upgrade.data, cost: 0, playerId: "other" } });
    assert.equal(result.Validated, true);
    assert.equal(result.Data.Value, 1);
    assert.equal(result.Data.EssenceBalance, 90);
    assert.equal(result.Data.AetherBalance, 7);
    assert.equal(f.records().currencies.essence, 90);
    assert.equal(f.records().persistentStatLevel.maxHealth, 1);
    assert.deepEqual(clone(result.Data.Profile), gains);
    assert.equal("persistentStatBonuses" in f.records(), false);
    await f.submit({ ...upgrade, data: { ...upgrade.data } });
    assert.equal(f.records().currencies.essence, 65);
    assert.equal(f.records().persistentStatLevel.maxHealth, 2);
});

test("a conflict on either key prevents both the charge and the upgrade", async () => {
    for (const key of ["currencies", "persistentStatLevel"]) {
        const f = fixture();
        const before = f.records();
        f.conflict(key);
        await assert.rejects(f.submit(), /Write conflict/);
        assert.deepEqual(f.records(), before);
        assert.equal(f.writes(), 0);
    }
});

test("a new submission buys the next level; concurrent conflicting writes remain atomic", async () => {
    const f = fixture();
    f.loseResponse();
    await assert.rejects(f.submit(), /Response lost/);
    assert.equal((await f.submit()).Code, "Accepted");
    assert.equal(f.writes(), 2);
    assert.equal(f.records().persistentStatLevel.maxHealth, 2);
    assert.equal(f.records().currencies.essence, 65);
    const concurrent = fixture();
    await Promise.allSettled([concurrent.submit(), concurrent.submit()]);
    assert.equal(concurrent.writes(), 1);
    assert.equal(concurrent.records().currencies.essence, 90);
    assert.equal(concurrent.records().persistentStatLevel.maxHealth, 1);
});

test("maxed or unaffordable upgrades leave both keys unchanged", async () => {
    for (const [overrides, params, code] of [
        [{ currencies: { essence: 9, aether: 7 } }, upgrade, "InsufficientEssence"],
        [{ persistentStatLevel: { maxHealth: 2 } }, { ...upgrade, data: { key: "maxHealth" } }, "MaxValueReached"]
    ]) {
        const f = fixture(overrides);
        const before = f.records();
        assert.equal((await f.submit(params)).Code, code);
        assert.deepEqual(f.records(), before);
        assert.equal(f.writes(), 0);
    }
});

test("missing stat fields start at zero and unrelated data is preserved", async () => {
    const f = fixture({ persistentStatLevel: { baseDamage: 3 }, currencies: { essence: 100, aether: 7, futureCurrency: 5 } });
    await f.submit();
    assert.equal(f.records().persistentStatLevel.maxHealth, 1);
    assert.equal(f.records().persistentStatLevel.baseDamage, 3);
    assert.equal(f.records().currencies.futureCurrency, 5);
});

test("removed operations, missing records, invalid data and rules never write", async () => {
    const f = fixture();
    await assert.rejects(f.submit(upgrade, {}), /Sign in/);
    for (const type of ["GetState", "UpgradeSkill", "UpgradeValue"])
        await assert.rejects(f.submit({ ...upgrade, type }), /Unknown/);
    for (const key of ["currencies", "persistentStatLevel"])
        await assert.rejects(fixture({ [key]: null }).submit(), /Provision/);
    await assert.rejects(fixture({ currencies: { essence: -1, aether: 0 } }).submit(), /invalid/);
    await assert.rejects(fixture({ persistentStatLevel: { maxHealth: -1 } }).submit(), /invalid/);
    await assert.rejects(fixture({}, [-1]).submit(), /Configure/);
    await assert.rejects(f.submit({ ...upgrade, data: { key: "unknown" } }), /Configure/);
    assert.equal(f.writes(), 0);
});

test("responses include the server-selected levels without a client level", async () => {
    const f = fixture({ persistentStatLevel: { maxHealth: 0, baseDamage: 3 } });
    const accepted = await f.submit();
    assert.deepEqual(clone(accepted.Data.Levels), { maxHealth: 1, baseDamage: 3 });
    const next = await f.submit();
    assert.equal(next.Code, "Accepted");
    assert.deepEqual(clone(next.Data.Levels), { maxHealth: 2, baseDamage: 3 });
    assert.equal(f.writes(), 2);
});

test("transactions return the confirmed levels and shared profile without derived bonuses", async () => {
    const profile = { ...gains, maxHealth: 2.5, baseDamage: 4, maxHealthPercentage: 0.1 };
    const f = fixture({ persistentStatLevel: { maxHealth: 0, baseDamage: 2, maxHealthPercentage: 3 } }, [10, 25], profile);
    const result = await f.submit();
    assert.deepEqual(clone(result.Data.Levels), { maxHealth: 1, baseDamage: 2, maxHealthPercentage: 3 });
    assert.deepEqual(clone(result.Data.Profile), profile);
    assert.equal("BonusesJson" in result.Data, false);
    assert.equal("LevelsJson" in result.Data, false);
    assert.equal("persistentStatBonuses" in f.records(), false);
});

test("missing gain configuration rejects the transaction before charging", async () => {
    const f = fixture({}, [10, 25], {});
    const before = f.records();
    await assert.rejects(f.submit(), /persistentStatProfile/);
    assert.deepEqual(f.records(), before);
    assert.equal(f.writes(), 0);
});

test("legacy saved bonuses are ignored and never rewritten by upgrades", async () => {
    const legacy = { maxHealth: 999 };
    const f = fixture({ persistentStatBonuses: legacy });
    const result = await f.submit();
    assert.deepEqual(clone(result.Data.Profile), gains);
    assert.deepEqual(f.records().persistentStatBonuses, legacy);
});

test("invalid profile values reject before charging or upgrading", async () => {
    for (const value of ["5", Infinity, 3.5e38]) {
        const f = fixture({}, [10, 25], { ...gains, maxHealth: value });
        const before = f.records();
        await assert.rejects(f.submit(), /persistentStatProfile/);
        assert.deepEqual(f.records(), before);
        assert.equal(f.writes(), 0);
    }
});

test("an upgrade that would overflow the client modifier never spends currency", async () => {
    for (const gain of [3.4e38, -3.4e38]) {
        const f = fixture({ persistentStatLevel: { maxHealth: 1 } }, [10, 25], { ...gains, maxHealth: gain });
        const before = f.records();
        await assert.rejects(f.submit(), /client float range/);
        assert.deepEqual(f.records(), before);
        assert.equal(f.writes(), 0);
    }
    const zeroGain = fixture({ persistentStatLevel: { maxHealth: 1 } }, [10, 25], { ...gains, maxHealth: 0 });
    assert.equal((await zeroGain.submit()).Validated, true);
});

test("already unrepresentable saved levels are rejected before business validation", async () => {
    const f = fixture({ persistentStatLevel: { maxHealth: 2 } }, [10, 25], { ...gains, maxHealth: 3.4e38 });
    const before = f.records();
    await assert.rejects(f.submit(), /client float range/);
    assert.deepEqual(f.records(), before);
    assert.equal(f.writes(), 0);
});
