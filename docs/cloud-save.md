# Persistent stat levels and shared profile

Players save stat progression only in the Protected Player Data key `persistentStatLevel`, such as `{ "maxHealth": 3, "baseDamage": 2 }`. This one record contains the purchased level for each stat. Per-level gains are shared game configuration in Private Game Data: custom ID `persistentStatRules`, key `persistentStatProfile`. On login, Unity loads these levels and the shared profile, multiplies each level by its gain, and applies the resulting Stats modifier in memory. Derived bonuses are neither saved per player nor calculated by Cloud Code.

## Configure the profile in Unity Dashboard

Use the linked **Survival** project and the same environment as runtime authentication and the Cloud Code scripts. Runtime currently initializes UGS without an environment override, which uses `production`; the editor environment selector does not change this initialization.

Open **Cloud Save > Game Data**, create or open the Custom Item with ID **persistentStatRules**, and use its **Private** access class. Add these keys as JSON objects (paste the file contents into the value field, without a key/value wrapper or surrounding quotes):

| Key | JSON file | Purpose |
| --- | --- | --- |
| `persistentStatProfile` | [persistentStatProfile.json](../CloudCode/persistentStatProfile.json) | Shared persistent stat profile: thirteen gains per purchased upgrade level. |
| `persistentStatUpgradePrices` | [persistentStatUpgradePrices.example.json](../CloudCode/persistentStatUpgradePrices.example.json) | Example Essence prices for every supported upgrade. Preserve existing prices if already configured; otherwise adjust this example before saving. |

Save each value in the portal. The gains JSON preserves the previous profile values (all one). The four `*Percentage` gains are fractions: `0.01` grants 1% per purchased level, while the current `1` grants 100%. Critical and multishot chance use percentage points: `1` grants 1% per level. Prices are arrays: element zero buys level 0 to 1; each subsequent entry prices another level, and the array length sets the maximum level. Example prices are designer-editable examples, not an automatic balance migration.

These are global Game Data values. Currency remains in its separate Protected Player Data record `currencies`; stat progression belongs only in `persistentStatLevel`. Both currency balances and stat levels must be integers from 0 to 2,147,483,647, matching the client's C# int fields. Invalid records report the exact key/field and offending value without resetting existing data. InitializePlayerData creates new balances and all thirteen upgrade levels at zero on sign-in. Legacy `persistentStats` and `persistentStatBonuses` records are migrated and removed as described below. There are no editor upload buttons, service-account headers, or credential settings in the project.

Updating gains in the portal changes bonuses on the next stat load or successful upgrade. Already loaded modifiers are not refreshed automatically. Default Game Data is a different access class; the endpoints read Private Game Data specifically.

Unity references: [Game Data and access classes](https://docs.unity.com/en-us/cloud-save/concepts/game-data), [Cloud Code dashboard and publishing](https://docs.unity.com/en-us/cloud-code/3.1.0/scripts/how-to-guides/write-scripts/unity-dashboard).

## Loading and upgrading

In Unity Dashboard, select **Survival > production**, then open **Development > Products > Cloud Code > JS Scripts**. Create or update each script below with the contents of its matching file under `CloudCode/`. Configure the parameters in the Dashboard, then **Save script** and **Publish version** for each script; saving a draft alone does not make it callable.

- [InitializePlayerData.js](../CloudCode/InitializePlayerData.js), named `InitializePlayerData`: no parameters; creates missing protected `currencies` and `persistentStatLevel`, migrates existing legacy levels, and removes obsolete stat records after the authoritative level record is saved.
- [GetPersistentStats.js](../CloudCode/GetPersistentStats.js), named `GetPersistentStats`: no parameters; reads the authenticated player's `persistentStatLevel` plus the global profile and prices. It returns raw objects `Levels`, `Profile`, and `UpgradePrices`, plus `RulesCustomId`, without calculating bonuses or writing player data. Missing prices return null without blocking stat loading.
- [ProcessTransaction.js](../CloudCode/ProcessTransaction.js), named `ProcessTransaction`: required String `type` and required JSON `data`; reads server prices and the shared profile, then atomically commits the Essence deduction and upgraded `persistentStatLevel` using write locks on the two player keys. Its response contains `Data.Levels` and `Data.Profile` objects along with balances, the upgraded key and its level. It does not calculate or persist bonuses.

`CloudSavePersistentStatStorage.LoadAsync()` calls GetPersistentStats. The storage and transaction paths share `PersistentStatSnapshot.Read` conversion: validate the returned level/profile objects, preserve the saved level fields, and multiply each level by its profile gain to create a PersistentStat with an in-memory Stats modifier. Percentage level names map to Stats's `*Perc` properties. EntityManager applies that modifier through the existing Entity API. Controllers and persistent stat managers do not duplicate this calculation.

```csharp
await authentication.SignInAsync();
await persistentStatManager.LoadPersistentStatsAsync();
PersistentStat snapshot = persistentStatManager.PersistentStat;
```

In the Unity Editor and development builds, returned GetPersistentStats data is logged as **[Cloud Stats] GetPersistentStats raw response** before contract validation, including null, stale or malformed response shapes. The client requires `Levels` and `Profile` JSON objects; mismatches explain which endpoint source to publish. Successful loads also show the shared profile, saved levels and the bonuses calculated locally. Transaction responses, including business rejections, log their result code, balances and returned levels/profile. Logs run only on completed requests, with no polling or release-build logging. A missing or malformed profile is an error rather than a local default.

`PlayerPersistentStatManager.LevelUpPersistentStatAsync` applies the modifier built from the confirmed levels and shared profile using the same client calculation as login. Applying a refreshed snapshot removes the previously applied persistent modifier first, so reloading or upgrading does not stack old bonuses. Rebinding to another controller also removes the old controller's modifier. Rejections throw without replacing the previous modifier. Late results do not update a disabled/destroyed manager or a different signed-in player. Callers must guard their own UI after awaiting.

## Migration and initialization

Stop older clients and publish all three updated endpoints before running the updated Unity client. They must agree on `persistentStatLevel` and the raw level/profile response contract. Keep the existing global `persistentStatRules/persistentStatProfile` and `persistentStatUpgradePrices` values.

InitializePlayerData migrates legacy protected `persistentStats` into `persistentStatLevel` while preserving purchased levels. If valid current and legacy level records both exist, `persistentStatLevel` is authoritative. Only after the authoritative level record has been saved or confirmed does initialization delete `persistentStats` and `persistentStatBonuses` with their write locks. Invalid data or a failed save must not erase the old progression. Interrupted cleanup can leave an obsolete key temporarily; a subsequent initialization retries cleanup without resetting the authoritative levels. Default-access and PlayerPrefs level snapshots are not migrated automatically.

Initialization checks record presence rather than whether Authentication just created an account. Successful sign-in awaits PlayerDataInitializer before callers load stats/currency; GameManager then loads the current levels/profile and applies the calculated modifier. Migration and partial-account repairs use an atomic batch with write locks on existing records. New keys omit their lock as required by Cloud Save; simultaneous first provisioning from separate clients is not serialized. Deployments requiring simultaneous first logins need server-side serialization. See [Unity write locks](https://docs.unity.com/en-us/cloud-save/concepts/write-locks).

Missing/invalid levels, global gains, prices, network errors, and conflicts are reported rather than silently replaced with local defaults. Updating global gains changes the next computed snapshot for every player without rewriting their levels.

## Verification

`node --test CloudCode/Tests/InitializePlayerData.test.js CloudCode/Tests/GetPersistentStats.test.js CloudCode/Tests/ProcessTransaction.test.js` covers new/returning/partial accounts, legacy-level migration and cleanup, progression preservation, raw profile/level responses, rejected upgrades, write conflicts, and lost responses. Client checks cover profile multiplication, percentage mapping and invalid snapshots; supplemental C# compilation verifies runtime sources. Hosted service calls, portal configuration, and Play Mode still require live Unity validation.
