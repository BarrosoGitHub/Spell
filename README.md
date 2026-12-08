# Spell

A Unity 6 third-person action survival prototype featuring physics-hover locomotion, ranged ice combat, modular status effects and rune equipment, wave/arena missions, procedural voxel chunk destruction, and Unity Gaming Services (UGS) cloud persistence.

## Tech Stack

Verified from [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt) and [manifest.json](Packages/manifest.json):

| Component | Version / Package |
| --- | --- |
| **Unity Editor** | `6000.6.7f1` |
| **Render Pipeline** | Universal RP (`com.unity.render-pipelines.universal` `17.6.0`) |
| **Input** | Input System (`com.unity.inputsystem` `1.20.1`) |
| **Camera** | Cinemachine (`com.unity.cinemachine` `6.6.0`) |
| **Animation & Rigging** | Animation Rigging (`com.unity.animation.rigging` `6.6.0`) |
| **Navigation** | AI Navigation (`com.unity.ai.navigation` `2.0.16`) |
| **Networking** | Netcode for GameObjects (`com.unity.netcode.gameobjects` `2.13.3`) |
| **Backend Services** | Authentication `3.8.0`, Cloud Save `3.4.0`, Cloud Code `2.10.4` |
| **VFX & Feedback** | Visual Effect Graph `17.6.0`, Feel (`Assets/Feel/`, vendored) |

## Repository Hierarchy

| Path | Responsibility |
| --- | --- |
| [Assets/Scripts/Game/](Assets/Scripts/Game/) | Composition root (`GameManager`), `GameState`, UGS auth/cloud storage, transactions, currencies, rewards, `OptimizationManager`, and mission orchestration. |
| [Assets/Scripts/Gameplay/](Assets/Scripts/Gameplay/) | Domain rules and actors: `Controller`/`State`, `PlayerController`, `EnemyController`, `ActionInstance`s, `Entity`/`Stats`/`StatModifier`s, `EntityManager`, `CombatHandler`/`Weapon`, `Skill`s, `Equipment`, and `Currency`. |
| [Assets/Scripts/Infrastructure/](Assets/Scripts/Infrastructure/) | Reusable technical systems: `Pooler`, `ControllerSpawner`, `EnemyManager`/`EnemyGroup`, destructible voxel chunks (`ChunkGenerator.cs`), `BuildingNavMeshBaker`, `Interpolate`/`Sequence`/`Ease`, Input System actions, networking, and arena/enemy editor builders. |
| [Assets/Scripts/Presentation/](Assets/Scripts/Presentation/) | View and feedback systems: animation & rigging, `FootPlacementIK`, `HitRagdollManager` & `RagdollHitbox`, Feel `EffectsManager` modules, ice/VFX shaders & overlays, camera input, UI, audio, and debug overlays. |
| [Assets/Scripts/Controllers/](Assets/Scripts/Controllers/) | Partial class extensions `HitRagdollManager.Setup.cs` and `HitRagdollManager.Recovery.cs` (legacy folder placement). |
| [Assets/Scripts/Misc/](Assets/Scripts/Misc/) | `EnemyType` enum and `EnemyRangeIndicatorController`. |
| [CloudCode/](CloudCode/) | Server-side UGS Cloud Code JavaScript functions (`InitializePlayerData.js`, `GetPersistentStats.js`, `ProcessTransaction.js`), stat profile config, and JS tests. |
| [Assets/Scenes/](Assets/Scenes/) | Playable and test scenes (`SampleScene`, `Nature Square Arena`, `Cliffstone Basin`, `Enemy Hit Reactions`, `Test 1`). |
| [Assets/Prefab/](Assets/Prefab/) | Player, enemy, camera, weapon, UI, and manager prefabs. |
| [Assets/Scriptable Objects/](Assets/Scriptable%20Objects/) | `StatProfile` assets, `EquipmentDropTable` / `EquipmentDrop` / `EquipmentRaritySettings`, `BuffDefinition`s, `SkillProfileAsset`, and `PlayerActions.asset`. |
| [GeneratedAssets/](GeneratedAssets/) | Concept art references, Meshy prompts, and procedural Blender `SmallGrunt` source/validation files. |

## Scenes

Build settings ([EditorBuildSettings.asset](ProjectSettings/EditorBuildSettings.asset)) include [SampleScene.unity](Assets/Scenes/SampleScene.unity) and the Starter Assets `Playground.unity`. Project scenes under `Assets/Scenes/`:

- `SampleScene.unity` — Primary development scene (enabled in build settings).
- `Nature Square Arena.unity` — 64x64 m woodland arena generated/configured via `NatureArenaBuilder`, `ArenaLightingBaker`, and `ArenaEffectsSetup`.
- `Cliffstone Basin.unity` — Arena environment scene.
- `Enemy Hit Reactions.unity` — Ragdoll hit reaction and recovery test scene.
- `Test 1.unity` — Test scene with baked per-object NavMeshes.

## Documentation Map

Start with [AGENTS.md](AGENTS.md) for contributor rules, runtime performance standards, and code style conventions.

| Document | Focus |
| --- | --- |
| [docs/architecture.md](docs/architecture.md) | Layer boundaries, dependency flow, single responsibility, decoupling, lifecycle/pooling contracts, and code style rules. |
| [docs/game-features.md](docs/game-features.md) | High-level feature catalog, player loop, controls, scenes, and verified runtime implementation status. |
| [docs/gameplay-systems.md](docs/gameplay-systems.md) | Actors, state machine, actions, combat, stats, formulas, skills, equipment, and currencies (`Assets/Scripts/Gameplay/`). |
| [docs/game-flow-and-cloud.md](docs/game-flow-and-cloud.md) | `GameManager` bootstrap, UGS Cloud Code/Save, persistent stat transactions, rewards, and missions (`Assets/Scripts/Game/`, `CloudCode/`). |
| [docs/infrastructure.md](docs/infrastructure.md) | Pooling, enemy group spawning, voxel chunk destruction, NavMesh baking, tweening, input, and editor builders (`Assets/Scripts/Infrastructure/`, `Misc/`). |
| [docs/presentation-and-effects.md](docs/presentation-and-effects.md) | Animation, rigging, Foot IK, active ragdoll, Feel effects modules, ice/damage VFX, UI, camera, debug, and audio (`Assets/Scripts/Presentation/`, `Controllers/`). |
| [docs/character-style.md](docs/character-style.md) | Techwear character art direction, approved references, Meshy prompt workflow, and `SmallGrunt` Blender asset guide. |
| [docs/code-quality-and-refactoring.md](docs/code-quality-and-refactoring.md) | Verified bugs, coupling hotspots, hot-path allocations, pool-reset gaps, and prioritized refactoring plan. |
| [todo.md](todo.md) | Active bug fixes, incomplete features, and cleanup backlog verified against current code. |
