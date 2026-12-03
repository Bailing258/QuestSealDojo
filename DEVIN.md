# DEVIN.md — Engineering Onboarding & Autonomous Task Guide

This guide equips **Devin** to safely build, test, optimize, and ship features in **QuestSealDojo** (Unity 6 URP standalone Meta Quest 3 VR game).

## 1. Architecture Map

| Subsystem | Key Files | Notes |
| :--- | :--- | :--- |
| VR Player & Wand Input | `Assets/Coop/WandPlay.cs`, `WandRunes.cs`, `VrTitleMenuUI.cs` | OpenXR / Meta XR Interaction SDK, right-hand wand & left-hand grimoire |
| Spell System & Progression | `Assets/Coop/GrimoireRegistry.cs`, `GrimoireBookUI.cs`, `ForbiddenArts.cs` | 372 spells, 13 chapters, dual fusion, 12 Forbidden Arts |
| Volumetric Fire & Cloister | `Assets/Highlands/Forms/WandFlame.cs`, `FirelightCloister.cs`, `Resources/Firelight/*.shader` | Single-draw-call volumetric flame + GGX wet stone PBR + bokeh courtyard |
| Elemental Combat VFX | `Assets/Coop/SpellImpactEffects.cs`, `Assets/Highlands/Forms/SpellFlow.cs`, `SpellMedium.cs`, `CompositeSpellVfx.cs` | Charge → Flight → Impact pipeline, Houdini flipbooks, GPU ribbons |
| Creature Ecology & Bosses | `Assets/Coop/PalEcology.cs`, `PalCreatureAgent.cs`, `PalHealthBar.cs`, `PalCombatExtensions.cs` | 20 highland creatures, patrol/combat AI, boss drops |
| LAN Co-op Networking | `Assets/Coop/DojoLink.cs`, `WandEncounter.cs` | Local-network spell sync & encounter state |
| Build & Checks | `Assets/Editor/QuestApkBuild.cs`, `WandChecks.cs`, `ArcaneChecks.cs`, `SealRuleChecks.cs` | Automated APK build & editor validation checks |

## 2. Hard Constraints (Quest 3 Mobile VR)

1. **Single-Pass Instanced Stereo Mandatory**: Every custom HLSL shader MUST include `UNITY_VERTEX_INPUT_INSTANCE_ID`, `UNITY_VERTEX_OUTPUT_STEREO`, `UNITY_SETUP_INSTANCE_ID`, `UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO`, and `UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX`.
2. **Mobile Quality Budget**: Target Quest 3 standalone mobile URP (`Assets/Settings/Mobile_RPAsset.asset`, ASTC textures, avoid heavy multi-pass screen-space post-processing or dynamic shadow cascades on point lights).
3. **Zero Shader/Compiler Warnings Regression**: Always verify no `Shader error in` or `error CS` lines appear in Unity batchmode logs.
4. **Preserve Scene Serialization**: Do not break serialized `PalCreatureAgent`, `PalHealthBar`, or `ArcaneScrollShrine` references in `Assets/Coop/WandPrairie.unity`.

## 3. Verification Commands

- **Editor Compile & Rule Checks**:
  ```bash
  Unity -batchmode -quit -nographics -projectPath . -executeMethod ArcaneChecks.RunAll -logFile checks.log
  ```
- **Quest 3 Android APK Build**:
  ```bash
  Unity -batchmode -quit -buildTarget Android -projectPath . -executeMethod QuestApkBuild.Build -logFile android_build.log
  ```

## 4. High-Impact Backlog for Devin

1. **Shaders & Rendering**: Extend the single-draw-call volumetric shader architecture (`WandFlame.shader`) to Frost, Lightning, Water, and Arcane Void wand flames with matching dynamic wet-stone reflections.
2. **Quest 3 Performance & Frame Pacing**: Add automated draw-call, triangle-count, overdraw, and memory profiling harness targeting locked 90 FPS on Quest 3; pool `SpellImpactEffects` and `CompositeSpellVfx` allocations to eliminate GC spikes during Forbidden Arts.
3. **Automated Playmode & Visual Regression Suite**: Expand headless Unity test coverage for all 13 grimoire chapters, dual-spell fusion edge cases, boss AI state machines, and shader compilation across Vulkan/GLES3.
4. **LAN Co-op Hardening**: Add packet loss resilience, late-join state synchronization, and deterministic spell VFX replication tests for `DojoLink.cs`.
5. **Build & Release Automation**: Automate version bumping, APK signing verification, ASTC texture audits, and itch.io / Meta Horizon release artifact packaging.
