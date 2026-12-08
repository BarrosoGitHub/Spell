# Character Style & Asset Pipeline

Art direction for human survival characters in **Spell** (referenced by [AGENTS.md](../AGENTS.md)) and asset setup notes for generated models under [GeneratedAssets/](../GeneratedAssets/).

## 1. Character Style Preset: Dark Stylized Techwear

- **Approved visual reference:** [Techwear_balanced_dark.png](../GeneratedAssets/TechwearCharacter/Techwear_balanced_dark.png)
- **Active exploratory revisions (pending approval):**
  - [Techwear_cap.png](../GeneratedAssets/TechwearCharacter/Techwear_cap.png) — Earlier cap silhouette exploring compact headwear over tall spiky hair.
  - [Meshy_player_reference_20261006.png](../GeneratedAssets/TechwearCharacter/Meshy_player_reference_20261006.png) ([prompt](../GeneratedAssets/TechwearCharacter/Meshy_player_reference_20261006.prompt.txt)) — Baseball cap + lowered-hood charcoal techwear protagonist in A-pose.
  - [Meshy_player_bucket_hat_20261006.png](../GeneratedAssets/TechwearCharacter/Meshy_player_bucket_hat_20261006.png) ([prompt](../GeneratedAssets/TechwearCharacter/Meshy_player_bucket_hat_20261006.prompt.txt)) — Bucket hat + hoodless field jacket variant with separated garment contours.
- **Earlier variants to preserve (not default references):** `Techwear_reference.png`, `Techwear_masked_stylized.png`, `Techwear_masked_refined.png`.

### Art Direction Rules

- **Aesthetic:** Stylized, readable 3D hero-shooter shapes and simplified sculpted surfaces with a dark survival tone.
- **Anatomy:** Balanced athletic adult proportions (~7.5 head heights as a visual guide): natural torso-to-leg ratio, shoulders, pelvis, hands, and footwear. Avoid elongated legs, undersized torsos, giant hands, or oversized boots.
- **Outfit:** Modern technical streetwear — fitted jackets or compact-hooded layers, restrained utility pockets/straps, cargo or utility trousers, and proportionate sneakers/boots.
- **Palette:** Predominantly charcoal, black, and cool dark gray, separated by value, roughness, and clean cloth folds. Restrict orange/amber strictly to tiny emissive mask lights or indicators (no broad orange panels or trim by default).
- **Hands, Knees & Headgear:** Bare five-fingered hands by default (no gloves or armored wrist guards); continuous trouser fabric over knees (no knee pads); lower-face technical masks and compact headwear/hoods rather than tall exaggerated hair.

### Meshy Image-to-3D Reference Composition

When generating concept images for Meshy:
1. Single complete character, head to toe, centered in a front-facing relaxed A-pose.
2. Arms angled away from torso (~30 degrees), empty bare hands clearly separated from thighs, feet slightly apart.
3. Plain neutral light gray seamless backdrop, soft even studio lighting, near-orthographic framing.
4. No labels, watermarks, extra views, or floating accessories.
5. Image generation outputs a 2D concept only; Meshy 3D generation, retopology, rigging, and Unity import are separate steps.

## 2. Procedural Blender Asset: SmallGrunt

Source scripts and outputs live in [GeneratedAssets/SmallGrunt/](../GeneratedAssets/SmallGrunt/), targeting [SmallGrunt.fbx](../Assets/Models/Enemy/SmallGrunt/SmallGrunt.fbx).

### Verified Asset Specs ([validation.json](../GeneratedAssets/SmallGrunt/validation.json))

- **Geometry:** 1 skinned mesh, `5,310` triangles, `11` bones, dimensions `0.809 m x 0.325 m x 1.402 m`.
- **Clips (`30 fps`):** `SmallGrunt_Rig|SmallGrunt_Rig|Attack`, `SmallGrunt_Rig|SmallGrunt_Rig|Idle`, `SmallGrunt_Rig|SmallGrunt_Rig|Walk`.
- **Materials in FBX:** `Frame_Carbon.001`, `Machined_Steel.001`, `Energy_Orange.001`, `Connectors_Bronze.001`, `Armor_Titanium.001`, `Armor_Edge.001`. *(Note: [create_small_grunt.py](../GeneratedAssets/SmallGrunt/create_small_grunt.py) currently defines a crimson/amber palette — verify which version was last exported before regenerating.)*

### Unity Integration Notes

1. Import `SmallGrunt.fbx` with **Rig > Animation Type = Generic** (mechanical rigid skinning, not Humanoid).
2. Enable **Loop Time** on `Idle` and `Walk`; leave `Attack` non-looping.
3. Add as the visual child of an enemy prefab aligned to ground level, and resize the root collider and `NavMeshAgent` height/radius from the normal 2 m enemy defaults to fit the 1.40 m silhouette.
4. Extract/remap FBX materials to the project's URP Lit shader with emission enabled on the energy material.
