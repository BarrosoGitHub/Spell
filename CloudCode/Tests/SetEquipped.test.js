const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");
const { test } = require("node:test");

const source = fs.readFileSync(path.join(__dirname, "../SetEquipped.js"), "utf8");
const clone = value => JSON.parse(JSON.stringify(value));
const caller = { projectId: "project", playerId: "player" };
const defaultInventory = { weapons: ["ice", "fire"], stances: ["boxing"], skills: ["iceSpike", "slow"] };
const defaultEquipped = { weapon: "ice", stance: "boxing", skills: ["iceSpike", "slow"] };

function fixture(overrides = {}) {
    const records = {
        inventory: clone(defaultInventory),
        equipped: clone(defaultEquipped),
        ...clone(overrides)
    };
    const versions = { inventory: 1, equipped: 1 };
    let writes = 0;
    let conflictKey;
    let loseResponse = false;
    const api = {
        async getProtectedItems(projectId, playerId, keys) {
            assert.equal(projectId, caller.projectId);
            assert.equal(playerId, caller.playerId);
            assert.deepEqual(Array.from(keys), ["inventory", "equipped"]);
            return {
                data: {
                    results: keys.filter(key => records[key] !== null && records[key] !== undefined).map(key => ({
                        key,
                        value: clone(records[key]),
                        writeLock: String(versions[key])
                    }))
                }
            };
        },
        async setProtectedItemBatch(projectId, playerId, batch) {
            assert.equal(projectId, caller.projectId);
            assert.equal(playerId, caller.playerId);
            assert.equal(batch.data.length, 1);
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
    const sandbox = {
        module: { exports: {} },
        require(name) {
            assert.equal(name, "@unity-services/cloud-save-1.4");
            return {
                DataApi: class {
                    constructor(context) {
                        assert.equal(context, caller);
                        return api;
                    }
                }
            };
        }
    };
    vm.runInNewContext(source, sandbox);
    return {
        submit: (equipped, context = caller) => sandbox.module.exports({ params: { equipped }, context }),
        records: () => clone(records),
        writes: () => writes,
        conflict: key => { conflictKey = key; },
        loseResponse: () => { loseResponse = true; }
    };
}

test("valid equipped changes persist to protected equipped record", async () => {
    const f = fixture();
    const next = { weapon: "fire", stance: "boxing", skills: ["iceSpike"] };
    const result = await f.submit(next);
    assert.equal(result.Validated, true);
    assert.equal(result.Code, "Accepted");
    assert.deepEqual(clone(result.Equipped), next);
    assert.deepEqual(f.records().equipped, next);
    assert.equal(f.writes(), 1);
});

test("unequipping weapon, stance, or all skills with null/empty is allowed", async () => {
    const f = fixture();
    const next = { weapon: null, stance: null, skills: [] };
    const result = await f.submit(next);
    assert.equal(result.Validated, true);
    assert.deepEqual(f.records().equipped, next);
    assert.equal(f.writes(), 1);
});

test("unowned weapon, stance, or skill is rejected without writing", async () => {
    const f = fixture();
    const before = f.records();

    const badWeapon = await f.submit({ weapon: "lightning", stance: "boxing", skills: ["slow"] });
    assert.equal(badWeapon.Validated, false);
    assert.equal(badWeapon.Code, "WeaponNotOwned");

    const badStance = await f.submit({ weapon: "ice", stance: "karate", skills: ["slow"] });
    assert.equal(badStance.Validated, false);
    assert.equal(badStance.Code, "StanceNotOwned");

    const badSkill = await f.submit({ weapon: "ice", stance: "boxing", skills: ["shatter"] });
    assert.equal(badSkill.Validated, false);
    assert.equal(badSkill.Code, "SkillNotOwned");

    assert.deepEqual(f.records(), before);
    assert.equal(f.writes(), 0);
});

test("unchanged loadout succeeds without calling setProtectedItemBatch", async () => {
    const f = fixture();
    const result = await f.submit(clone(defaultEquipped));
    assert.equal(result.Validated, true);
    assert.equal(result.Code, "Accepted");
    assert.deepEqual(clone(result.Equipped), defaultEquipped);
    assert.equal(f.writes(), 0);
});

test("server-only extra properties on equipped survive updates while client injections are ignored", async () => {
    const f = fixture({ equipped: { ...defaultEquipped, serverField: 42 } });
    const result = await f.submit({ weapon: "fire", stance: "boxing", skills: ["slow"], injected: true });
    assert.equal(result.Validated, true);
    assert.deepEqual(f.records().equipped, { weapon: "fire", stance: "boxing", skills: ["slow"], serverField: 42 });
});

test("write conflicts prevent stale overwrites and retries succeed cleanly", async () => {
    const f = fixture();
    f.conflict("equipped");
    await assert.rejects(f.submit({ weapon: "fire", stance: "boxing", skills: ["iceSpike"] }), /Write conflict/);
    assert.deepEqual(f.records().equipped, defaultEquipped);
    assert.equal(f.writes(), 0);

    const retry = fixture();
    retry.loseResponse();
    await assert.rejects(retry.submit({ weapon: "fire", stance: "boxing", skills: ["iceSpike"] }), /Response lost/);
    const second = await retry.submit({ weapon: "fire", stance: "boxing", skills: ["slow"] });
    assert.equal(second.Validated, true);
    assert.deepEqual(retry.records().equipped, { weapon: "fire", stance: "boxing", skills: ["slow"] });
    assert.equal(retry.writes(), 2);
});

test("unauthenticated, missing records, or malformed inputs fail before writing", async () => {
    const f = fixture();
    await assert.rejects(f.submit(defaultEquipped, {}), /Sign in/);

    for (const invalid of [null, {}, [], { weapon: "", stance: "boxing", skills: [] },
        { weapon: "ice", stance: " ", skills: [] }, { weapon: "ice", stance: "boxing", skills: ["slow", "slow"] },
        { weapon: "ice", stance: "boxing", skills: "slow" }]) {
        await assert.rejects(f.submit(invalid), /Supply an equipped object/);
    }

    for (const key of ["inventory", "equipped"])
        await assert.rejects(fixture({ [key]: null }).submit(defaultEquipped), /Provision/);

    await assert.rejects(fixture({ inventory: { weapons: "bad" } }).submit(defaultEquipped), /invalid/);
    await assert.rejects(fixture({ equipped: { weapon: 7 } }).submit(defaultEquipped), /invalid/);
    assert.equal(f.writes(), 0);
});
