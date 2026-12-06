# Ice effect

`IceEffect` adds a configurable ice overlay to a model, a bone area, or an impact
point. It is a presentation component: it does not stop movement, apply a buff,
change collision, or depend on player and combat scripts.

## Setup and preview

1. Add `IceEffect` to the model root in a scene or open prefab.
2. Leave **Target Renderers** empty to discover child mesh and skinned-mesh
   renderers, including inactive children. Assign the array to exclude equipment,
   indicators, or other meshes.
3. Leave **Ice Material** empty to use `Assets/Resources/IceEffect.mat`, which uses
   `Spell/Ice Effect`. A custom material must use the same shader properties.
4. Leave **Area Center** empty for the whole model. Assign a hand bone or another
   transform to limit the overlay to a sphere that follows it.
5. Use **Freeze**, **Thaw**, **Clear**, and **Play Ice Pulse** in the Inspector.

Edit Mode previews are instant and temporary; the generated overlay objects are
not saved. Preview a scene instance or an open prefab, rather than a prefab asset
selected in the Project window. **Play Ice Pulse** stays frozen in Edit Mode until
**Thaw** or **Clear** is pressed. In Play Mode, freezing, holding, and thawing use
scaled seconds, so pause and slow motion affect their timing.

## Appearance settings

All visual and timing settings are grouped under **Effect Data**.

| Setting | Use |
| --- | --- |
| Coverage | Maximum frost growth, from 0 to 1. Multiplied by the current animation amount. |
| Ice Color, Frost Color, Frost Strength, Opacity | Base blue, frost tint, frost blend, and transparency. |
| Thickness | Shell offset in world metres. Visual only; does not add geometry detail or collision. |
| Smoothness, Light Influence | Highlight sharpness and response to the main light. |
| Crack Strength, Cracks Per Metre, Crack Width | Visibility, density, and width of procedural cracks. |
| Crack Color, Crack Glow | HDR crack emission. A bloom halo also depends on the scene's post-processing. |
| Noise Per Metre, Noise Strength | Frost breakup scale and strength during growth. |
| Rim Power, Rim Strength | Edge highlight shape and intensity. |
| Radius, Feather | Sphere size and soft edge width in world metres. Feather is measured inward from the radius. |
| Mask Texture | Optional UV mask: red-channel white permits ice, black leaves the model unchanged. |
| Freeze Seconds, Hold Seconds, Thaw Seconds | Fade-in, pulse hold, and fade-out timing in scaled seconds. |
| Freeze On Enable | Starts freezing when enabled in Play Mode. |

The texture mask and sphere mask combine when both are supplied. Without an area
center or hit position, only the optional texture mask limits the model coverage.

## Runtime controls

```csharp
iceEffect.Freeze();                 // Uses Area Center, or the whole model.
iceEffect.FreezeAt(handBone);        // Follows this bone until thawed or cleared.
iceEffect.FreezeAt(hitPosition);     // Freezes around a world-space impact point.
iceEffect.PlayAt(hitPosition);       // Freezes, holds, then thaws automatically.
iceEffect.Play();                   // Pulses using the configured Area Center.
iceEffect.Thaw();                   // Fades out using Thaw Seconds.
iceEffect.SetAmount(0.5f);           // Sets a normalized amount immediately.
iceEffect.ClearIce();               // Resets amount/timers and hides the overlay.
```

`SetAmount` clamps its input to 0–1 and uses the configured Area Center. Effective
shader coverage is `Amount * Coverage`. A point supplied to `FreezeAt(Vector3)` or
`PlayAt(Vector3)` is stored relative to the component's root, so it follows that
root's later movement. It does not follow a deforming limb; use
`FreezeAt(Transform)` for a hand or other bone.

For two independent hand areas, use two components with their own hand bones and
settings. Each component owns one active area; calling `FreezeAt` again moves that
component's area.

## Animation event integration

Hand animation wiring is not installed automatically. Keep it in a focused
presentation listener with serialized references to `AnimationEventReceiver` and
the required `IceEffect` components. Subscribe to `ShootRequested` in `OnEnable`;
its `Transform` argument identifies the hand named by the existing `Shoot` event.
Call `FreezeAt(hand)` on the appropriate effect. Subscribe to `AttackEnded` to
thaw, and unsubscribe from both events in `OnDisable`, clearing any active ice.

For a timed pulse, assign **Area Center** to the hand and call `Play()` on that
hand's effect from the listener. If ice should appear during the punch wind-up,
author an earlier animation event and route it through a presentation receiver.
`PlayerAnimationController` does not need to reference the effect.

## Rendering and lifetime

The component creates separate overlay renderers and uses property blocks. It
never replaces the source materials or edits their shared assets, so source
material swaps such as `DamageGlow` can continue underneath the ice. Meshes,
skinned bones, and blend-shape weights are supported; source mesh replacements
are synchronized. Cloth deformation and vertex displacement performed by the
source material's shader are not reproduced by the overlay.

Renderer discovery happens lazily on first use and is cached until rebuild or
disable. Call `RebuildRenderers()` after changing the renderer hierarchy, custom
material, or bone bindings. Inspector changes to **Target Renderers** or **Ice
Material** rebuild automatically. Disabling the component resets its state and
releases its generated objects; re-enabling starts clean. `ClearIce()` hides and
resets the effect while retaining its overlays for reuse.

At runtime, overlays join the same LOD entries as their source renderers and are
removed on cleanup. Edit Mode preview follows source visibility without changing
serialized LOD renderer arrays. Each active overlay adds rendering work, and
skinned overlays add skinning work. Prefer explicit target renderers and limit
simultaneous components when applying the effect to many characters.
