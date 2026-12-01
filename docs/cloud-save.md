# Cloud-owned persistent stats

PersistentStat contains saved levels and the final gameplay Stats modifier. It has no profile, GetLevel method, level mutation API, or bonus calculation. The debug panel reads its level properties directly. Controller, Entity, and StatModifier are unchanged.

CloudSavePersistentStatStorage reads two Protected Player Data objects:

- persistentStats: integer levels, such as `{ "maxHealth": 2 }`.
- persistentStatBonuses: all thirteen computed numeric bonuses: maxHealth, baseDamage, attackSpeed, movementSpeed, defense, criticalChance, criticalDamage, multishotChance, range, maxHealthPerc, baseDamagePerc, attackSpeedPerc, defensePerc.

The provider decodes levels with JsonUtility and final bonuses with the Cloud Save SDK's Stats deserializer. It performs no multiplication or progression calculation. Missing/invalid records are errors rather than a local fallback. It inherits PlayerDataStorage<PersistentStat>, alongside read-only currency storage under the same abstract contract.

```csharp
await authentication.SignInAsync();
await persistentStatManager.LoadPersistentStatsAsync(); // loads the signed-in player
PersistentStat snapshot = persistentStatManager.PersistentStat;
```

Assign only the storage reference on PersistentStatManager. The Unity PersistentStatProfile script/asset and scene reference have been removed. EntityManager has one ApplyPersistentStats(controller, persistentStat) method that adds directly through the existing Entity API.

## Server configuration and migration

Upload CloudCode/persistentStatGains.json as Private Custom Data key persistentStatGains under custom ID transactionRules. It preserves the gains from the removed Unity asset. Pricing stays in persistentStatUpgrades.

The transaction endpoint calculates every bonus from the cloud levels and gains, mapping percentage-level keys to Stats's *Perc names. It atomically saves currencies, persistentStats, and persistentStatBonuses, with write locks on all three. Responses include LevelsJson and BonusesJson. Prices, increments, and bonuses are server-owned; TransactionManager.SubmitPersistentStatLevelUpAsync validates and decodes the confirmed levels and bonuses into PersistentStat. The stat manager's LevelUpPersistentStatAsync assigns this result to its PersistentStat property, raises OnPersistentStatChanged, and returns the same object. It does not perform another cloud read. Rejections throw with the cloud code, leaving the previous value unchanged. Late replies do not update a disabled/destroyed manager or a different signed-in account; callers must guard their own UI after awaiting.

Before using the new client, deploy the endpoint and provision/backfill persistentStatBonuses for existing accounts on the server using current levels and gains. All thirteen bonus fields are required. A fresh zero-level account has thirteen zero bonuses; do not seed existing positive-level accounts with zero bonuses. Rebuild existing bonus records when changing gains; level-ups recalculate them as well. The client does not generate missing bonuses.

Default-access and PlayerPrefs records remain legacy level snapshots. They are not automatically migrated and cannot supply authoritative gameplay bonuses without cloud migration.

## Verification

Backend tests cover cloud gain calculations, percentage mapping, invalid gains, and atomic conflicts on all three keys. Standalone C# compilation checks runtime sources. Live Unity/hosted service checks and server provisioning remain required.

All player storage providers now expose LoadAsync() without a player ID. Cloud Save uses the authenticated token; the shared storage boundary checks sign-in first. Legacy PlayerPrefs reads use the authenticated player ID for their existing key prefix. Authentication is still performed once by the caller before loading.
