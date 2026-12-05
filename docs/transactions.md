# Transactions

The caller uses PlayerPersistentStatManager.LevelUpPersistentStatAsync to submit a cloud-only level-up through TransactionManager's private generic transport. LevelUpPersistentStatAsync returns the updated PersistentStat built from confirmed cloud levels and the shared profile, then assigns the manager property, raising OnPersistentStatChanged and applying the modifier through EntityManager. Loading uses the same client calculation; it does not create empty stats as a fallback. Rejected transactions throw with their validation code; no local state is replaced. Player storage LoadAsync() reads the authenticated player without an ID parameter.

```csharp
await authentication.SignInAsync();
PersistentStat updated = await persistentStatManager.LevelUpPersistentStatAsync(PersistentStatType.MaxHealth);
```

Cloud responses contain Validated, Code, balances, saved levels in the `Data.Levels` object and global per-level gains in `Data.Profile`. TransactionManager.SubmitPersistentStatLevelUpAsync checks validation and uses the same client snapshot conversion as login: each purchased level is multiplied by its shared profile gain to produce the in-memory Stats modifier. It returns Task<PersistentStat>; the stat manager assigns this result without parsing transaction data. Level purchases, balances and prices remain server-authoritative. The cloud does not calculate or save bonuses.

The cloud operation type is `PersistentStat`. Its data contains only `key`. The cloud reads the current level and determines the cost. Other transaction types are not implemented for now. Keep the generic transport private and add a named method plus a cloud branch when another operation is needed.

## Player data

Use separate **Protected Player Data** keys:

| Key | Example object |
| --- | --- |
| `currencies` | `{ "essence": 100, "aether": 0 }` |
| `persistentStatLevel` | `{ "maxHealth": 0, "baseDamage": 0 }` |

Currencies belong in their own key because they are shared across transactions rather than being part of one upgrade's data. Both keys are saved in one atomic, write-locked batch: a failed stat update cannot leave the player charged. All other cloud writers must respect the same locks. Extra fields in either object are preserved. An absent stat field starts at level zero, but both records must already exist.

CloudSavePersistentStatStorage calls GetPersistentStats, which reads protected `persistentStatLevel` and the shared global profile without calculating or saving bonuses. Client snapshot conversion builds PersistentStat by multiplying the returned levels and gains. PlayerPersistentStatManager applies it through EntityManager's existing modifier API. Old Default Player Data JSON and earlier transactionState records are not migrated automatically. DebugManager's Essence display uses CloudSaveCurrencyStorage.

## Setup

1. Stop older clients and publish all three updated Cloud Code endpoints together before running the new client. Deploy `CloudCode/ProcessTransaction.js` as `ProcessTransaction`, with required String `type` and required JSON `data` parameters. Its response supplies the `Data.Levels` and `Data.Profile` objects used for client-side bonus calculation.
2. Deploy `CloudCode/InitializePlayerData.js` as `InitializePlayerData` with no parameters. PlayerAuthentication calls it through PlayerDataInitializer after sign-in and before loading records. Missing currencies and `persistentStatLevel` start at zero; existing balances and levels are preserved. Legacy protected `persistentStats` is migrated into `persistentStatLevel`, then obsolete `persistentStats` and `persistentStatBonuses` records are removed after the authoritative level record is confirmed. The balance example above is not a starting reward. Clients must not write authoritative balances.
3. In Unity Dashboard > Cloud Save > Game Data, open Custom Item `persistentStatRules`, select Private access, and add JSON object `persistentStatProfile` from `CloudCode/persistentStatProfile.json`. Deploy `CloudCode/GetPersistentStats.js` as `GetPersistentStats` with no parameters. No per-player bonuses are calculated by Cloud Code or saved. See [cloud stats](cloud-save.md) for portal setup, migration and simultaneous first-provisioning limitations.
4. Configure the Private Custom Data object `persistentStatUpgradePrices`, under custom ID `persistentStatRules`:

```json
{ "maxHealth": [10, 25, 50], "baseDamage": [15, 30] }
```

These are example Essence prices for two stats. `CloudCode/persistentStatUpgradePrices.example.json` provides editable example prices for all thirteen stats. Keep existing portal prices if already configured. Array index 0 buys stat level 0 -> 1; the array defines the maximum level. Only server-configured stats can be upgraded. The cloud verifies the current level, funds, and maximum level, deducts Essence, and increases the stat by one. Aether is persisted and returned, but this operation spends only Essence.

## Failures and retries

Business rejections return codes such as `MaxValueReached` or `InsufficientEssence`. Missing records/rules, malformed data, network failures, and write conflicts throw. No failure silently resets player data.

Every submission requests a new level-up at the server's current level and price. Requests are not deduplicated: retrying after a lost response can buy another level. There is no application-level automatic retry. Reload current data after an ambiguous failure before choosing another purchase. Write locks still prevent conflicting updates from partially committing.

## Verification

`node --test CloudCode/Tests/ProcessTransaction.test.js` uses a mocked atomic batch API to cover separate-key persistence, conflicts on either key, lost responses, concurrency, rejections, invalid records/rules, and complete authoritative response snapshots. Unity compilation, live service calls, endpoint deployment, portal configuration, and gameplay wiring remain unverified.

Reference: [Cloud Save server SDK and atomic protected batches](https://cloud-code-sdk-documentation.cloud.unity3d.com/cloud-save/v1.4).
