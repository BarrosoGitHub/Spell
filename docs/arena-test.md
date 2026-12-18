# Spell arena test build

**17 December 2026 · Base revision [e66d4d4](https://github.com/BarrosoGitHub/Spell/commit/e66d4d4f32ccf34b602fb197bb3395934a8ac5c9) with local review changes.** The arena is ready for an editor build attempt. A playable standalone build has yet to be verified.

## Build the candidate

1. Use Unity **6000.7.0f1** with Windows Build Support. After checkout, run `git lfs pull`. Open the project, let imports finish and resolve any Console compiler errors. Confirm that the editor resolves `Unity.ProjectAuditor.Editor` in `Unity67RenderingSetup.cs`. The project has no separate Project Auditor entry in its package lock.
2. Open [Nature Square Arena](../Assets/Scenes/Nature%20Square%20Arena.unity) by itself. Run **Tools → Environment → Validate Nature Square Arena**. Expect five reachable test points and four blocked directions. This checks arena geometry. Actual wave positions also depend on camera visibility and player location.
3. Inspect the Tank prefab for the missing script described below. Play from the arena and perform the checks in the next section. Save any intended scene edits and leave Play Mode.
4. Choose **Tools → Build → Windows Arena Test**. The [editor command](../Assets/Scripts/Infrastructure/Environment/Editor/ArenaTestBuild.cs) passes just the saved arena to Unity. It writes a development player under `Builds/ArenaTest-<UTC timestamp>/Spell.exe`. The shared scene list stays intact. If using the stock editor on the original revision, make a Windows x64 build profile with **Override Global Scene List** and add only the arena at index 0.
5. Exit the editor, launch the executable, then test a copy of the complete output folder on a second PC. Keep the executable, data directory and libraries together. For external review, build the same single scene with **Development Build** off in the profile. Check the actual ZIP from a fresh download. The development build logs cloud responses and is for internal testing.

Windows x64 is a suggested test platform based on the repo's Windows workflow. Confirm accepted platforms in the Fellowship application.

## What to verify in the player

| Test | Pass condition |
| --- | --- |
| Clean launch | A fresh user reaches the menu. Start enters Endless Waves, restores movement, and spawns five Normal enemies. No missing scripts, services or null exceptions in the player log. |
| Combat | WASD moves. Space dodges against a boundary. Left mouse aims, right mouse slows time and release restores it. Check automatic targeting with a blocked and a clear line of sight. With Ice Spike equipped, press **J → K → L → I** with less than one second between presses. Check the eruption and cooldown. |
| Loadout and progression | Switch ice to fire, check the stat preview, cancel, then apply. Confirm that attacks change. Earn XP, choose a rune, and verify one effect per choice. Reach wave five and check the boss warning and hit. |
| Wave profiles | Compare the Inspector [wave preview](game-flow-and-cloud.md#tuning-endless-waves) to play. Mutated first appears on wave 2, Tank on 4 and Boss on 5. On a test copy, change Boss cadence and verify the warning follows it. Keep survivors alive past the timer and check that all waves together stay under the cap. |
| Restart and reuse | Die and restart twice. Also test fail, complete and abort via the Mission Manager inspector in Play Mode. Old enemies must clear. Reused enemies must move, attack and animate once per action. Check for extra callbacks, stale rewards and stuck input. |
| Connectivity | Test a new account, returning account and disconnected launch separately. Check that the menu becomes usable, a saved loadout survives relaunch, and an unavailable save shows a recoverable message. Verify sign-in delays on another network. |
| Presentation | Record a run at the target resolution. Check legibility, audio, HUD, shader errors, frame spikes on a crowded wave and exit/relaunch. Record hardware, build hash and frame timings before making performance claims. |

For the online path, verify the linked UGS environment and anonymous authentication. Publish `InitializePlayerData` and `GetPersistentStats` with no client arguments, `SetEquipped` with required JSON `equipped`, and `ProcessTransaction` with `type` and `data` if testing upgrades. Confirm protected records `inventory`, `equipped`, `currencies` and `persistentStatLevel`. Check private game data `persistentStatRules/persistentStatProfile` and upgrade prices, plus readable `stanceRules/stanceProfiles` for cloud stances. The Git update does not deploy services. See [cloud setup](game-flow-and-cloud.md).

## Evidence and remaining risks

- [Build settings](../ProjectSettings/EditorBuildSettings.asset) currently launch `SampleScene` followed by the Starter Assets playground. [SampleScene](../Assets/Scenes/SampleScene.unity) line 1826 references player prefab GUID `d4102fd6db2e0ec41807984a3773fb3b`, which has no matching asset metadata. A separate Pooler there also competes with the one created at startup.
- Of five project scenes, only Nature Square Arena resolved every source prefab GUID in the recursive scene scan. It has a tagged main camera, a player, an input event system, reward display, navigation assets and `Components → Manager`. The manager's pool, drop table, weapon, stance and skill references resolve. Package scripts and actual Unity import still need editor verification.
- [Enemy_tank.prefab](../Assets/Prefab/Enemies/Enemy_tank.prefab) lines 282–289 retain `EnemyStateMaterialSwitcher` and four material bindings. Script GUID `1d1e175f1987a544d838e352b92d3231` has no matching metadata. The default Endless Waves profile first spawns Tank on wave 4. Check its rendering on initial spawn and reuse. Recover the original script and GUID if needed, or explicitly retire that component after checking the intended visuals.
- [GameManager](../Assets/Scripts/Game/Managers/GameManager.cs) calls `DontDestroyOnLoad` on a nested object in the arena. Check the root-object warning and scene transitions. It also adds a bare `EffectsManager` alongside the arena's configured one. Check which instance receives feedback before relying on `EffectsSmokeCheck`. That check uses a Unix temporary path.
- Before a reviewer build, check the debug overlays in `Manager.prefab`, replace template company and application identifiers when appropriate, and verify asset redistribution rights. `AudioManager` still contains stubs. The demo should demonstrate Endless Waves, since Survival and Exterminate lack complete victory flows.

## What ran here

All 752 LFS files were checked out, object integrity passed, and all 67 manifest dependencies matched the lockfile. Roslyn parsed 176 project C# files with editor and Windows symbols in their respective scopes. A temporary .NET harness passed 86 assertions covering inventory validation, identity changes, attack transitions and five simulated animation subscription cycles. Service and engine calls used test doubles. `node --test CloudCode/Tests/*.test.js` passed 51 tests with mocked services. There was no Unity editor on the machine, so compilation against Unity, package resolution, Play Mode, standalone execution, performance and live UGS remain unverified.
