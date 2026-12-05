# Building navigation

Use **Bake Roof** on Building NavMesh Baker, or **Bake All Buildings** on City NavMesh Baker, to bake upward-facing building surfaces for the same agent type used by the enemies. Save the scene after baking.

The baker supports incremental asynchronous baking, forced rebuilds, geometry and blocking layer filters, nearby obstructions, and optional runtime baking. City baking processes buildings sequentially. Rebake after changing geometry or building transforms. **Clear Bake** removes the building's registered bake.

Building bakes no longer generate ground-to-roof links. Enemy movement follows walkable NavMesh paths; the wall-climbing state, direct link traversal, wall-contact animation and link-speed setting have been removed. Enemy prefabs disable automatic off-mesh traversal. Disconnected roofs require a walkable route or an enemy spawned directly on that surface.
