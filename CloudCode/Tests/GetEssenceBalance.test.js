const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");
const { test } = require("node:test");

const source = fs.readFileSync(path.join(__dirname, "../GetEssenceBalance.js"), "utf8");
const caller = { projectId: "project", playerId: "player" };

function endpoint(value, missing = false) {
    const sandbox = { module: { exports: {} }, require(name) {
        assert.equal(name, "@unity-services/cloud-save-1.4");
        return { DataApi: class {
            constructor(context) { assert.equal(context, caller); }
            async getProtectedItems(projectId, playerId, keys) {
                assert.equal(projectId, caller.projectId);
                assert.equal(playerId, caller.playerId);
                assert.deepEqual(Array.from(keys), ["currencies"]);
                return { data: { results: missing ? [] : [{ key: "currencies", value }] } };
            }
        } };
    } };
    vm.runInNewContext(source, sandbox);
    return context => sandbox.module.exports({ context });
}

test("Essence is read from the authenticated player's protected currency record", async () => {
    assert.equal(await endpoint({ essence: 42, aether: 7 })(caller), 42);
    assert.equal(await endpoint({ essence: 0 })(caller), 0);
});

test("missing and malformed currency records fail rather than returning a local balance", async () => {
    await assert.rejects(endpoint(null, true)(caller), /missing/);
    for (const value of [null, {}, { essence: -1 }, { essence: 1.5 }, { essence: "42" }, { essence: 2147483648 }])
        await assert.rejects(endpoint(value)(caller), /non-negative integer/);
});

test("unauthenticated reads are rejected", async () => {
    await assert.rejects(endpoint({ essence: 42 })({}), /Sign in/);
});
