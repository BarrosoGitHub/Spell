# Project guidance

## Priorities

- Prioritize runtime performance, class decoupling, and readability. Preserve gameplay behavior unless the task calls for changing it.
- Prefer the simplest design that meets the requirements. Optimize demonstrated bottlenecks; explain tradeoffs when an optimization adds complexity or retained memory.
- Make focused changes. Avoid unrelated refactors, formatting churn, new frameworks, or speculative abstractions.

## Project context

This is a Unity third-person action prototype with traversal, shooting, enemy encounters, missions, and destructible geometry. Use `ProjectSettings/ProjectVersion.txt` and `Packages/manifest.json` as the source of truth for the editor version and dependencies.

- `Assets/Scripts/Gameplay`: actors, actions, combat, equipment, and interactions.
- `Assets/Scripts/Game`: game flow, managers, and missions.
- `Assets/Scripts/Infrastructure`: pooling, enemy spawning, navigation, input, networking, interpolation, chunks, and climbing holds.
- `Assets/Scripts/Presentation`: animation, rigging, camera, audio, and UI.
- `docs/`: feature descriptions and subsystem design notes. Start with `docs/game-features.md` and read the documentation relevant to the task. Verify claims against current code; documentation may lag implementation.

Follow the existing organization for new code. These folders are a guide for responsibilities, not proof that dependency boundaries are already enforced. Do not reorganize the project as a side effect of a feature change.

## Class responsibilities and dependencies

- Give each class a cohesive responsibility. Keep game rules separate from input handling, Unity lifecycle wiring, presentation, and resource management where practical.
- Prefer composition over extending controller inheritance or adding unrelated responsibilities to managers. Managers should coordinate collaborators rather than contain every subsystem's behavior.
- Make dependencies explicit through serialized references or initialization methods for Unity components, and constructors for plain C# classes. Resolve scene dependencies at setup boundaries rather than repeatedly discovering them during gameplay.
- Avoid introducing new global mutable state, singletons, or service locators. When integrating with existing globals such as `GameManager` or `Pooler`, contain access at the owning setup or orchestration boundary where practical.
- Introduce small interfaces when they provide a meaningful boundary, alternate implementation, or useful test seam. Do not create an interface for every class or add a dependency injection framework by default.
- Prefer direct method calls for commands and typed events for notifications. Gameplay state should not depend on UI, audio, or animation consumers to remain correct. Avoid a global event bus for local communication.
- Keep mutable collections and state owned by one class. Expose only the operations and read access consumers need. Prefer C# `event` for new notifications so only their owner can raise them.
- Pair subscriptions with unsubscriptions at matching lifecycle boundaries. Account for disable, destruction, scene changes, and repeated pool reuse; an object must not retain subscriptions or callbacks from a previous spawn.
- Make ownership of coroutines, interpolation sequences, jobs, and pooled objects explicit. Cancel or complete outstanding work at the appropriate lifecycle boundary, and prevent callbacks from acting on despawned or replaced objects.

## Gameplay feedback and effects

- Keep effects modular and outside gameplay scripts. Use a scene-owned EffectsManager and focused event-listening modules to trigger Feel feedbacks.
- Subscribe to existing gameplay events first. Modify original gameplay scripts only to expose a missing event or when integration is otherwise strictly necessary; do not embed feedback calls or Feel dependencies in controllers, weapons, missions, or stats.
- Keep individual effects configurable and disableable, pair subscriptions with cleanup, and stop/reset feedback on disable or scene teardown. Preserve pooling behavior and avoid changing gameplay timing for cosmetic feedback.

## Runtime performance

- Inspect the frequency and scale of changed code: per frame, physics tick, enemy, chunk, or hit. Avoid accidental quadratic work and repeated full-scene or full-collection scans.
- Keep steady-state hot paths allocation-free where practical. Avoid LINQ, closures, boxing, temporary collections, repeated string formatting, and allocating physics queries inside frequently executed loops. Initialization and editor code may favor clearer allocating APIs.
- Cache stable component references and reuse buffers with sensible capacities. Handle full query buffers explicitly so non-allocating queries do not silently lose gameplay results. Bound caches and release retained resources when their owner ends.
- Reuse the existing pooling infrastructure for frequently spawned enemies, holds, and effects where appropriate. Reset all per-use state on reuse, including targets, timers, events, physics state, and visual state. Check activation order when initialization must happen before `OnEnable`.
- Prefer notifications or scheduled work over polling unchanged state. Budget or spread expensive AI, navigation, geometry, and hold updates when their timing allows it; do not change simulation behavior silently.
- Preserve the existing Job System/Burst hold rebuild path. Keep unsupported Unity object APIs on the main thread, respect job dependencies, and dispose native allocations safely. Add job parallelism only when the workload justifies its scheduling and synchronization cost.
- Use `Update`, `FixedUpdate`, and `LateUpdate` according to the work's timing requirements. Be explicit about scaled versus unscaled time, especially for pause, slow motion, cooldowns, and recovery.
- Avoid repeated material instantiation, mesh allocation, and diagnostic logging in hot paths. Preserve shared assets and batch rendering behavior when modifying visual effects.
- For performance claims, compare representative before/after Unity Profiler captures under the same conditions. Report CPU time, allocations, memory, or frame spikes relevant to the change. Do not claim a speedup from code inspection alone.

## Readability and C# style

- When creating a script, use nearby scripts with similar responsibilities as the reference for both coding style and implementation approach. Reuse established lifecycle and subsystem patterns where they fit.
- Follow the surrounding C# formatting and naming conventions. Use descriptive names, explicit access modifiers, small cohesive methods, and guard clauses to keep control flow easy to follow.
- Prefer straightforward control flow over clever expressions, deeply nested conditions, or boolean arguments whose meaning is unclear at the call site.
- Name meaningful constants and expose designer-tunable settings through appropriate serialized fields. Include units in names or tooltips where ambiguity matters.
- Prefer private serialized fields and controlled properties for new component state. Preserve existing serialized names and public APIs unless their migration is part of the task.
- Document intent, ownership, invariants, and non-obvious algorithm choices. Avoid comments that repeat the code or speculative TODOs unrelated to the task.
- Validate required configuration at a clear boundary and provide actionable diagnostics. Do not hide invalid setup with broad exception handlers or endless null checks in every frame.
- Extract plain C# logic when it clarifies rules or enables useful tests; do not split simple behavior into many tiny classes just to reduce file length.

## Unity assets and repository safety

- Preserve existing user changes, including staged and unstaged edits. Inspect the working tree before editing and keep the task's diff focused.
- Preserve `.meta` files and GUIDs. Move or rename Unity assets with their metadata and check serialized references. Use `FormerlySerializedAs` for serialized field renames where appropriate; class, namespace, and assembly changes require separate reference checks.
- Keep editor-only code in editor assemblies or `Editor` folders, or behind `UNITY_EDITOR`. Runtime code must not acquire an unconditional `UnityEditor` dependency.
- Do not hand-edit generated `.csproj`/solution files or build caches such as `Library`, `Temp`, and `obj`. For input changes, edit `Assets/Scripts/Infrastructure/Input System/PlayerControls.inputactions` and regenerate its C# wrapper through Unity.
- Avoid modifying vendored packages or Starter Assets when project-owned code can solve the problem. Change dependencies only when the task requires it.
- Do not delete assets based only on missing text references. Consider scenes, prefabs, GUIDs, Resources loading, reflection, and authoring references. Preserve recovery assets and reference variants.

## Validation and delivery

- Run checks proportionate to the change. For behavior fixes or substantial logic changes, add focused regression coverage where useful; do not create tests that merely duplicate the implementation or test documentation edits.
- Use Unity compilation and relevant Edit Mode or Play Mode tests when available. `dotnet build Assembly-CSharp.csproj --verbosity quiet --nologo` can provide a supplemental C# check when generated project files and the SDK are available; it does not verify asset imports, scene wiring, player builds, or gameplay.
- For lifecycle changes, verify repeated spawn/despawn, enable/disable, cancellation, and scene teardown as applicable. For missions, check completion, failure, abort, and restart paths affected by the change.
- For geometry changes, run the relevant existing validation tools, including shell-edge or debris checks, and verify affected climbing holds and collision behavior.
- Check serialized references and prefab/scene wiring when changing component contracts. Update relevant subsystem documentation when behavior or architecture changes.
- Report what changed, what was verified, and any remaining limitations. Clearly distinguish static inspection, compilation, Play Mode testing, and measured performance. If Unity checks could not run, say so.

## Project character art

For new character concepts and image-to-3D references in this project, follow `docs/character-style.md` and use `GeneratedAssets/TechwearCharacter/Techwear_balanced_dark.png` as the approved visual reference. Apply this default unless the user requests a different direction. Preserve existing reference variants.

## Implementation style and reference

Rules for any AI agent or contributor changing this codebase. The reference implementation is `Assets/Scripts/Presentation/Animation/PlayerAnimationController.cs`. Every new implementation must look like it was written by the same person as the existing code.

### Core rule

Before writing anything, read the file you are changing and the nearest similar file. Copy their structure, naming, and patterns. If the existing code does something one way, do it that way. Do not introduce a second style for the same thing.

If you think the existing style is wrong, say so in your reply. Do not mix a "better" style into the file.

### Scope discipline

- Make only the change that was requested. No drive-by refactors, renames, or reformatting of unrelated code.
- Do not change behavior while restyling. A style pass and a behavior fix are separate changes.
- If you spot a probable bug (for example a clamp missing its input term), report it and ask. Do not silently fix it.
- Do not delete existing comments, fields, or legacy serialized data unless asked.

### File layout

Members appear in this order. Add new members to the matching group.

1. Constants and static readonly animator hashes
2. Public and `[SerializeField]` fields
3. Legacy serialized fields (kept for migration)
4. Private runtime state, grouped by feature (hanging, attack, tilt)
5. Serialization callbacks and migration
6. Unity lifecycle: `Awake`, `Start`, `Update`, `OnEnable`, `OnDisable`
7. Public API
8. Event wiring: `SetOnEnterState`, `SetOnFixedUpdateState`, `SetOnExitState`
9. Update helpers
10. Event handlers
11. Reset and cleanup helpers

### Formatting

- Allman braces. Four-space indentation.
- Always write the access modifier, including on Unity messages: `private void Awake()`, never `void Awake()`.
- One variable per declaration. No `private int a, b, c;` and no two statements on one line.
- Single-statement guards may stay on one line: `if (!animator) return;`
- Use expression-bodied members only for one-line forwarding methods, as the existing code does.
- One blank line between members. No blank lines directly before a closing brace.
- Long calls wrap with one argument per line and the closing parenthesis on its own line, matching `UpdateBodyPosition` and `UpdateBodyTilt`.
- Comments are short and explain why, not what. No commented-out code in new work.

### Naming

- Fields and locals: camelCase. Methods and constants: PascalCase.
- Animator hashes are `private static readonly int`, PascalCase, named after the parameter, one per line, initialized at the declaration:

```csharp
private static readonly int HorizontalSpeed = Animator.StringToHash("HorizontalSpeed");
```

- Never assign hashes in `Awake`, and never declare them as a comma-separated static int list.
- Handlers are named after what they react to: `GroundedValueChanged`, `ActionValueChanged`, `PlayAttackAnimation`.
- Update helpers start with `Update`: `UpdateBodyPosition`, `UpdateBodyTilt`, `UpdateHangingBody`.

### Tunable values

- Tunables belong in `PlayerAnimationData` (or the equivalent data class for that feature), read as `animationData.someValue`.
- Do not add new `[SerializeField]` tunables to the MonoBehaviour itself.
- Do not hardcode new magic numbers inside methods. Add a field to the data class, or a named const for values that are truly fixed.
- When renaming a serialized field, keep the old name with `[FormerlySerializedAs]`. When moving a field into the data class, follow the `MigrateAnimationData` pattern and keep the legacy field.

### Structure and logic

- Keep methods small and single-purpose. New behavior goes into a new focused private method, not into the middle of an existing long one. `UpdateHangingBody` is already the largest method and must not grow. Extract instead.
- Wire state callbacks in the `SetOn...State` methods, called from `Start`. Use a method group when a handler is a single method, and a lambda when it is a few statements.
- Event subscriptions follow a strict pair: subscribe in `OnEnable`, unsubscribe in `OnDisable`, in the same order and for the same events.
- Anything that holds cached state (pendulum, spring, pending velocities) must be reset in `OnDisable`.
- Guard animator access the way the existing code does (`if (!animator) return;`). Do not assume it exists in public methods.
- Fixed-update logic uses `Time.fixedDeltaTime`. Per-frame animator parameters go in `Update`.
- Reuse existing helpers (`UpdateBodyPosition`, `UpdateBodyRotation`) instead of duplicating their math.

### Avoiding spaghetti

- No new flags that change the meaning of existing methods. Add a new method instead.
- No logic duplicated across action handlers. If two handlers need the same steps, share a helper.
- No new state field without a clear owner group in the field list and a reset path.
- Do not make one method both compute and apply. Compute into locals, then apply once, as `UpdateHangingBody` does with `SetPositionAndRotation`.

### Before you finish

- [ ] The new code is indistinguishable in style from the code around it.
- [ ] No second pattern was introduced for something the file already does.
- [ ] No unrelated lines were changed.
- [ ] Tunables live in the data class, with no new magic numbers.
- [ ] Subscriptions, resets, and migrations are paired and complete.
- [ ] Suspected bugs are reported, not silently fixed.
