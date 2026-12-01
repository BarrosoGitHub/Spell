# Transactions

The caller uses PlayerPersistentStatManager.LevelUpPersistentStatAsync to submit a cloud-only level-up through TransactionManager's private generic transport. LevelUpPersistentStatAsync returns the complete updated PersistentStat and assigns the manager property, raising OnPersistentStatChanged and applying the modifier through EntityManager. Loading also assigns the cloud snapshot directly; it does not create empty stats as a fallback. Rejected transactions throw with their validation code; no local state is replaced. Player storage LoadAsync() reads the authenticated player without an ID parameter.

```csharp
await authentication.SignInAsync();
PersistentStat updated = await persistentStatManager.LevelUpPersistentStatAsync(PersistentStatType.MaxHealth);
```

Cloud responses contain Validated, Code, balances, and saved levels/bonuses in Data.LevelsJson and Data.BonusesJson. TransactionManager.SubmitPersistentStatLevelUpAsync checks validation, deserializes both snapshots, and returns Task<PersistentStat>. The stat manager assigns this result without parsing transaction data. PersistentStat is the shared saved-level/modifier model; its private serialized field names match this JSON. Level increases and prices remain cloud-owned. There are no binding components or modifier subscriptions.

The cloud operation type is `PersistentStat`. Its data contains only `key`. The cloud reads the current level and determines the cost. Other transaction types are not implemented for now. Keep the generic transport private and add a named method plus a cloud branch when another operation is needed.

## Player data

Use separate **Protected Player Data** keys:

| Key | Example object |
| --- | --- |
| `currencies` | `{ "essence": 100, "aether": 0 }` |
| `persistentStats` | `{ "maxHealth": 0, "baseDamage": 0 }` |

Currencies belong in their own key because they are shared across transactions rather than being part of one upgrade's data. Both keys and persistentStatBonuses are saved in one atomic, write-locked batch: a failed stat update cannot leave the player charged. All other cloud writers must respect the same locks. Extra fields in either object are preserved. An absent stat field starts at level zero, but both records must already exist.

CloudSavePersistentStatStorage loads the protected stat object and computed bonuses into PersistentStat. PlayerPersistentStatManager applies it through EntityManager's existing modifier API. Old Default Player Data JSON and earlier transactionState records are not migrated automatically. DebugManager's Essence display uses CloudSaveCurrencyStorage.

## Setup

1. Resolve the Cloud Code package and deploy `CloudCode/ProcessTransaction.js` as `ProcessTransaction`, with String `type` and JSON `data` parameters. Redeploy the updated script before using this client: its responses now include Data.LevelsJson, a JSON string preserving the stat DTO's private serialized fields.
2. Provision the two protected objects above through trusted server/admin tooling. Initial balances are game configuration; the example is not a starting reward. Clients must not write authoritative balances.
3. Configure private persistentStatGains using CloudCode/persistentStatGains.json, and backfill protected persistentStatBonuses. See [cloud stats](cloud-save.md).
4. Configure the Private Custom Data object `persistentStatUpgrades`, under custom ID `transactionRules`:

```json
{ "maxHealth": [10, 25, 50], "baseDamage": [15, 30] }
```

These are example Essence prices. Array index 0 buys stat level 0 -> 1; the array defines the maximum level. Only server-configured stats can be upgraded. The cloud verifies the current level, funds, and maximum level, deducts Essence, and increases the stat by one. Aether is persisted and returned, but this operation spends only Essence.

## Failures and retries

Business rejections return codes such as `MaxValueReached` or `InsufficientEssence`. Missing records/rules, malformed data, network failures, and write conflicts throw. No failure silently resets player data.

Every submission requests a new level-up at the server's current level and price. Requests are not deduplicated: retrying after a lost response can buy another level. There is no application-level automatic retry. Reload current data after an ambiguous failure before choosing another purchase. Write locks still prevent conflicting updates from partially committing.

## Verification

`node --test CloudCode/Tests/ProcessTransaction.test.js` uses a mocked atomic batch API to cover separate-key persistence, conflicts on either key, lost responses, concurrency, rejections, invalid records/rules, and complete authoritative response snapshots. Unity compilation, live service calls, provisioning, deployment, and gameplay wiring remain unverified.

Reference: [Cloud Save server SDK and atomic protected batches](https://cloud-code-sdk-documentation.cloud.unity3d.com/cloud-save/v1.4).
