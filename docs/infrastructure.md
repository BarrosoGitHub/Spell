# Infrastructure Systems (`Assets/Scripts/Infrastructure/` & `Misc/`)

Technical reference for pooling, enemy spawning and group coordination, destructible voxel chunks, NavMesh baking, tweening/sequences, input actions, networking, helpers, and editor builders.

## 1. Pooling & Enemy Spawning

- [Pooler.cs](../Assets/Scripts/Infrastructure/Pooler/Pooler.cs): Singleton (`Pooler.Instance`, static `poolDictionary`) backing named `UnityEngine.Pool.ObjectPool<GameObject>` pools (`collectionCheck: false`). `SpawnFromPool(tag, pos, rot)` calls `Get()` (`SetActive(true)`) **before** `SetPositionAndRotation(pos, rot)` and performs no component state reset.
- [ControllerSpawner.cs](../Assets/Scripts/Infrastructure/EnemySystem/ControllerSpawner.cs): Bridges `Pooler` to `Controller` instances, tracking `SpawnedControllers` and raising `OnControllerSpawned` / `OnControllerDespawned`.
- [EnemyGroup.cs](../Assets/Scripts/Infrastructure/EnemySystem/EnemyGroup.cs) & [EnemyManager.cs](../Assets/Scripts/Infrastructure/EnemySystem/EnemyManager.cs):
  - `SpawnEnemy` spawns via `ControllerSpawner`, sets `level`, `enemyType`, `SetIdleTarget(player)`, `State = idlingState`, and restores health. Listens to `EntityManager.Instance.OnControllerDied` to despawn dead enemies.
  - Each registered `EnemyGroup` runs two coroutines:
    1. **Pursuit Assignment (`0.25 s` interval):** Retains active attackers (`preparing`/`executing`), queries `Physics.OverlapSphere` within `MaxEngagementDistance`, sorts eligible enemies by squared distance, assigns `Target` up to `MaxNumberOfEnemies`, and switches states between `idlingState` and `pursuingState`.
    2. **Attack Dispatch (`0.1 s` poll + `AttackInterval` wait):** Triggers `EnemyController.Attack()` on up to `MaxNumberOfEnemiesThatCanEngageSimultaneously` closest pursuing enemies within `AttackRange`.
- [EnemySetup.cs](../Assets/Scripts/Infrastructure/EnemySystem/EnemySetup.cs): Scene/service-group helper registering deduplicated `EnemyGroup`s per `EnemyType` and round-robin spawning initial enemies across `spawnPoints`.
- [DistanceManager.cs](../Assets/Scripts/Infrastructure/EnemySystem/DistanceManager.cs): Pre-allocates a `Dictionary<Transform, float>(1000)` and caches `(enemy.position - origin.position).sqrMagnitude` for `AnimationLodManager`.
- [EnemyType.cs](../Assets/Scripts/Misc/Enemy/EnemyType.cs) & [EnemyRangeIndicatorController.cs](../Assets/Scripts/Misc/Enemy/EnemyRangeIndicatorController.cs): Defines `Normal`, `Tank`, `Boss`, `Mutated` and drives shader `MaterialPropertyBlock` ground telegraphs (`Cone`, `Directional`, `Circle`) synchronized with `preparingTime` via `Interpolate.ToFloat`.

## 2. Destructible Voxel Chunks (`Assets/Scripts/Infrastructure/Chunks/`)

- [ChunkGenerator.cs](../Assets/Scripts/Infrastructure/Chunks/ChunkGenerator.cs) defines `GridBooleanDestruction`:
  - **Bake (`Awake`):** Clones source mesh, creates a temporary mesh collider, clips every source triangle against cell AABBs, marks interior solid cells via odd-even back-face raycasts (`Physics.queriesHitBackfaces = true`), pre-bakes shared solid-to-solid internal cap meshes (exact 2D slab clipping via [CapContourBaker.cs](../Assets/Scripts/Infrastructure/Chunks/CapContourBaker.cs) when `smoothCaps` is enabled, or a subdivided bitmask grid), frees bake caches, and builds `8x8x8` `RuntimeChunk` GameObjects (`MeshFilter`, `MeshRenderer`, `MeshCollider`).
  - **Runtime Destruction (`Update`):** Polls `Mouse.current.leftButton.wasPressedThisFrame`, runs CPU `PickCell` ray-triangle intersection against chunk triangle soups, removes cells using either `RemoveIrregularExplosion` (3-lobe ellipsoids + 3D Perlin noise + chip probability) or a `removeSize^3` cube, rebuilds dirty chunks and 6-neighbors, and calls `Physics.SyncTransforms()`.
- **Unused Legacy Files:** [CapFace.cs](../Assets/Scripts/Infrastructure/Chunks/CapFace.cs), [Cell.cs](../Assets/Scripts/Infrastructure/Chunks/Cell.cs), [RuntimeChunk.cs](../Assets/Scripts/Infrastructure/Chunks/RuntimeChunk.cs), and [V.cs](../Assets/Scripts/Infrastructure/Chunks/V.cs) are obsolete top-level definitions shadowed by nested private types inside `GridBooleanDestruction`.

## 3. Navigation Baking (`Assets/Scripts/Infrastructure/Navigation/`)

- [BuildingNavMeshBaker.cs](../Assets/Scripts/Infrastructure/Navigation/BuildingNavMeshBaker.cs) (`[ExecuteAlways]`): Collects `geometryLayers` meshes (excluding nested bakers, agents, obstacles, and area 1) plus nearby `blockingLayers` bounds (`area = 1` Not Walkable), clones `NavMeshData` into transient `HideFlags.DontSave` data before async `NavMeshBuilder.UpdateNavMeshDataAsync`, registers instances with `NavMesh.AddNavMeshData`, and persists `.asset` files under `Assets/GeneratedNavMeshes/` in the Editor.
- [CityNavMeshBaker.cs](../Assets/Scripts/Infrastructure/Navigation/CityNavMeshBaker.cs): Sequentially drives all child `BuildingNavMeshBaker`s (`BakeAllAsync`), supports `StopAfterCurrentBuilding()`, and saves assets once at completion in the Editor.
- [NavMeshBakerEditors.cs](../Assets/Scripts/Infrastructure/Navigation/Editor/NavMeshBakerEditors.cs): Custom Inspectors with `agentTypeID` selector, Bake/Clear/Force Rebuild/Stop controls, and status display.

## 4. Interpolation, Input, Networking & Helpers

- [Interpolate.cs](../Assets/Scripts/Infrastructure/Interpolator/Interpolate.cs) & [Ease.cs](../Assets/Scripts/Infrastructure/Interpolator/Ease.cs): Fluent extension helpers (`InterpolatePosition`, `InterpolateRotation`, `ToFloat`, `InterpolateMoveBy`) that attach transient `Interpolate` components, interpolate over scaled `Time.deltaTime` using 31 `Ease.Function` curves, and `Destroy(this)` on completion/cancel. *(Note: comments in `Ease.cs` flag `*D` derivatives as untested.)*
- [Sequence.cs](../Assets/Scripts/Infrastructure/Interpolator/Sequence.cs): Plain C# coroutine timeline (`AppendInterval`, `AppendCallback`, `Cancel`, `ExecuteActions`) using scaled `Time.deltaTime`.
- [PlayerControls.inputactions](../Assets/Scripts/Infrastructure/Input%20System/PlayerControls.inputactions) & [PlayerControls.cs](../Assets/Scripts/Infrastructure/Input%20System/PlayerControls.cs): Input System `"Player"` map (`Move`, `JumpPressed`, `JumpReleased`, `JumpTap`, `AttackPressed`, `Look`); regenerated via Unity Input System.
- [PlayerActionsSO.cs](../Assets/Scripts/Infrastructure/Scriptable%20Objects/Player/PlayerActionsSO.cs): Holds `ActionStats` (`preparingTime`, `executingTime`) for `Dodge`.
- [ClientPlayerMovement.cs](../Assets/Scripts/Infrastructure/Networking/ClientPlayerMovement.cs): Defines `Client : NetworkBehaviour`, disabling `controller` in `Awake()` and enabling it on `OnNetworkSpawn()` only when `IsOwner`.
- [CalculationsHelper.cs](../Assets/Scripts/Infrastructure/Helpers/CalculationsHelper.cs): Defines `CalculationHelper.TryGetMouseAimPoint` (raycasting `Mouse.current.position`, ignoring owner/weapon colliders, with a horizontal `Plane` fallback) and `randomFloatBetween`.

## 5. Editor Builders

- [MutatedEnemyBuilder.cs](../Assets/Scripts/Infrastructure/EnemySystem/Editor/MutatedEnemyBuilder.cs): Menu `"Tools/Enemies/Create Mutated Enemy"` builds `Enemy_mutated.prefab` from `Enemy_normal.prefab` + `Meshy_AI_Crimson_Revenant_20261118_animated_mixamo_RunFast.fbx` and adds a `"Mutated"` pool to loaded scene `Pooler`s.
- [NatureArenaBuilder.cs](../Assets/Scripts/Infrastructure/Environment/Editor/NatureArenaBuilder.cs): Menu `"Tools/Environment/..."` creates, finishes, validates, restyles, camera-configures, and renders an overview of `Nature Square Arena.unity` (64x64 m arena with URP VolumeProfile, Cinemachine camera, and `NavMeshSurface`).
