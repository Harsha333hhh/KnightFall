# Status

## Tested (automated, plain .NET)
Attack phases, feints, parry/block/guard break, dodge, clash priority, speed- and mass-based damage and
knockback, armour by damage type, hit location, the six enchantment rules, AI attack limit, AI parry timing,
AI-versus-AI duels ending at every difficulty.

## Written, never run in Unity
Movement and momentum, swept-blade hit detection, cameras, touch controls, menu, HUD, courtyard,
particles, synthesised sounds, save, build script, CI workflow. Expect compile or tuning fixes on first open.

## Placeholders (not acceptable for the final game)
- **Knights are primitive shapes.** No rigged model or motion capture is included.
- **Sword animation is procedural** (code-driven arcs), with no hands or arms holding it.
- Longsword mesh is generated in code; courtyard is a greybox without textures.
- Sounds are synthesised tones and noise. No music or ambience.
- Menu and HUD use Unity's default immediate-mode UI.

## Not done
Weapon selection and other weapon models (stats only), shields, ranged weapons, per-piece armour UI,
character customisation, extra maps, combat styles, navigation mesh, ragdoll joints, blood decals,
control layout editor, separate audio sliders, ScriptableObject data, performance work.

Ten opponents can be selected, but performance and balance are unmeasured.

## Assets needed
| Need | Possible source | Note |
|---|---|---|
| Rigged knight, modular armour | Unity Asset Store, Sketchfab (check each licence) | Humanoid rig |
| Sword combat mocap | Unity Asset Store animation packs, Mixamo | Check redistribution terms before committing to a public repo |
| Stone/wood/metal PBR textures | Poly Haven, ambientCG | CC0 |
| Combat audio | Freesound (filter by licence), Asset Store | Record attribution |

A humanoid prefab at `Assets/.../Resources/KnightModel` is picked up instead of the placeholder and gets
bone hit zones. This path is untested and still needs an Animator Controller (`Speed`, `Die`) and hands
bound to the weapon.

## Check first when opening in Unity
- The Unity code has only been type-checked against hand-written stand-ins for the engine API.
- The game uses the old Input Manager. If controls do nothing, set Project Settings > Player >
  Active Input Handling to "Input Manager" and rebuild.
- The CI image for editor 6000.3.26f1 has not been confirmed to exist.
