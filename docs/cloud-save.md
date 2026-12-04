# Cloud-owned persistent stats

Players save purchased upgrade levels in protected `persistentStats`, such as `{ "maxHealth": 3 }`. Per-level gains are shared game configuration in Private Game Data: custom ID `persistentStatRules`, key `persistentStatProfile`. Calculated bonuses are response snapshots and are never saved per player.

## Configure the profile in Unity Dashboard

Use the linked **Survival** project and the same environment as runtime authentication and the Cloud Code scripts. Runtime currently initializes UGS without an environment override, which uses `production`; the editor environment selector does not change this initialization.

Open **Cloud Save > Game Data**, create or open the Custom Item with ID **persistentStatRules**, and use its **Private** access class. Add these keys as JSON objects (paste the file contents into the value field, without a key/value wrapper or surrounding quotes):

| Key | JSON file | Purpose |
| --- | --- | --- |
| `persistentStatProfile` | [persistentStatProfile.json](../CloudCode/persistentStatProfile.json) | Shared persistent stat profile: thirteen gains per purchased upgrade level. |
| `persistentStatUpgradePrices` | [persistentStatUpgradePrices.example.json](../CloudCode/persistentStatUpgradePrices.example.json) | Example Essence prices for every supported upgrade. Preserve existing prices if already configured; otherwise adjust this example before saving. |

Save each value in the portal. The gains JSON preserves the previous profile values (all one). The four `*Percentage` gains are fractions: `0.01` grants 1% per purchased level, while the current `1` grants 100%. Critical and multishot chance use percentage points: `1` grants 1% per level. Prices are arrays: element zero buys level 0 to 1; each subsequent entry prices another level, and the array length sets the maximum level. Example prices are designer-editable examples, not an automatic balance migration.

These are global Game Data values. `currencies` and `persistentStats` belong to **Protected Player Data** and are created at zero by InitializePlayerData on sign-in. No `persistentStatBonuses` player record is needed. There are no editor upload buttons, service-account headers, or credential settings in the project.

Updating gains in the portal changes bonuses on the next stat load or successful upgrade. Already loaded modifiers are not refreshed automatically. Default Game Data is a different access class; the endpoints read Private Game Data specifically.

Unity references: [Game Data and access classes](https://docs.unity.com/en-us/cloud-save/concepts/game-data), [Cloud Code dashboard and publishing](https://docs.unity.com/en-us/cloud-code/3.1.0/scripts/how-to-guides/write-scripts/unity-dashboard).

## Loading and upgrading

In Unity Dashboard, select **Survival > production**, then open **Development > Products > Cloud Code > JS Scripts**. Create or update each script below with the contents of its matching file under `CloudCode/`. Configure the parameters in the Dashboard, then **Save script** and **Publish version** for each script; saving a draft alone does not make it callable.

- [InitializePlayerData.js](../CloudCode/InitializePlayerData.js), named `InitializePlayerData`: no parameters; creates missing protected `currencies` and `persistentStats` at zero, preserving existing records.
- [GetPersistentStats.js](../CloudCode/GetPersistentStats.js), named `GetPersistentStats`: no parameters; reads authenticated player levels plus the global profile and prices, computes all thirteen bonuses, and returns `LevelsJson` and `BonusesJson` without writing any records. It also returns `RulesCustomId`, `ProfileJson`, and `UpgradePricesJson` so the client can show the actual retrieved configuration; missing prices return null without blocking stat loading.
- [ProcessTransaction.js](../CloudCode/ProcessTransaction.js), named `ProcessTransaction`: required String `type` and required JSON `data`; reads global gains and server prices, then atomically commits the Essence deduction and upgraded level using write locks on the two player keys. It returns levels and freshly calculated bonuses in the confirmed response.

`CloudSavePersistentStatStorage.LoadAsync()` calls GetPersistentStats. It preserves its component contract and decodes levels with JsonUtility and computed Stats with Newtonsoft.Json. The storage and transaction paths both supply a PersistentStat containing levels and the current gameplay modifier. EntityManager applies that modifier through the existing Entity API. There is no profile calculation in controllers or persistent stat managers.

```csharp
await authentication.SignInAsync();
await persistentStatManager.LoadPersistentStatsAsync();
PersistentStat snapshot = persistentStatManager.PersistentStat;
```

In the Unity Editor and development builds, successful loads produce one **[Cloud Stats]** Console entry containing the returned Custom ID, global profile JSON, global upgrade prices JSON, saved player levels and calculated bonuses. Transaction responses, including business rejections, also produce a **[Cloud Stats]** entry with their result code, balances and returned levels/bonuses. Logs run only on completed requests, with no polling or release-build logging. If the profile/prices say they were not returned, republish the latest GetPersistentStats and verify the Private Game Data keys. Runtime responses include the raw profile/prices for this diagnostic even in release builds, though release clients do not log them.

`PlayerPersistentStatManager.LevelUpPersistentStatAsync` applies the confirmed response directly. Rejections throw without replacing the previous modifier. Late results do not update a disabled/destroyed manager or a different signed-in player. Callers must guard their own UI after awaiting.

## Migration and initialization

Publish the gains and redeploy InitializePlayerData and ProcessTransaction; deploy GetPersistentStats before using the updated client. Configure prices separately in Private Game Data `persistentStatRules/persistentStatUpgradePrices`. Existing positive levels are used directly with the current global gains; no per-player bonus backfill is required. Old `persistentStatBonuses` records are ignored and left untouched. Default-access and PlayerPrefs level snapshots are not migrated automatically.

Initialization checks record presence rather than whether Authentication just created an account. Successful sign-in awaits PlayerDataInitializer before callers load stats/currency. Partial-account repairs use an atomic batch with write locks on existing records. New keys omit their lock as required by Cloud Save; simultaneous first provisioning from separate clients is not serialized. Deployments requiring simultaneous first logins need server-side serialization. See [Unity write locks](https://docs.unity.com/en-us/cloud-save/concepts/write-locks).

Missing/invalid levels, global gains, prices, network errors, and conflicts are reported rather than silently replaced with local defaults. Updating global gains changes the next computed snapshot for every player without rewriting their levels.

## Verification

`node --test CloudCode/Tests/InitializePlayerData.test.js CloudCode/Tests/GetPersistentStats.test.js CloudCode/Tests/ProcessTransaction.test.js` covers new/returning/partial accounts, progression preservation, ignored legacy bonuses, current global gains, percentage mapping, rejected upgrades, write conflicts, and lost responses. Supplemental C# compilation verifies the cleanup. Hosted service calls, portal configuration, and Play Mode still require live Unity validation.
