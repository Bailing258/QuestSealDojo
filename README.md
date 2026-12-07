# QuestSealDojo — Starfall Grimoire VR

> First-person standalone VR wand-spellcasting & grimoire sandbox built for **Meta Quest 3** (Unity 6 URP + OpenXR / Meta XR SDK).

[![Platform: Meta Quest 3](https://img.shields.io/badge/Platform-Meta%20Quest%203%20(Standalone%20VR)-0f172a?style=flat-square)](#)
[![Engine: Unity 6 URP](https://img.shields.io/badge/Engine-Unity%206%20(6000.3.29f1)%20URP-1e293b?style=flat-square)](#)
[![Version: v0.5.21 Alpha](https://img.shields.io/badge/Build-v0.5.21%20Alpha-d97706?style=flat-square)](#)

---

## Overview

**QuestSealDojo** puts a physical walnut-and-brass wand in your right hand and an interactive 3D Grimoire in your left. Draw aerial runes, weave elemental seals, fuse dual spells on the fly, and unleash custom mobile-VR volumetric magic across an open highland castle valley or practice realistic firelight combustion inside the rain-soaked **Firelight Cloister**.

### Core Features

- **Physical VR Wand & Gesture Spellcasting** (`Assets/Coop/WandPlay.cs`, `WandRunes.cs`) — First-person OpenXR / Meta XR tracked wand aiming, gesture-drawn elemental runes, spatial targeting reticle, and synchronized Quest 3 haptics & audio (`ArcaneAudioHaptics.cs`).
- **372-Spell Combinatorial Grimoire & Live Book Preview** (`GrimoireRegistry.cs`, `GrimoireBookUI.cs`, `BookSpellPreview.cs`) — 13 chapters spanning 16 elements, 48 procedural/sculpted 3D spell forms, dual-spell fusion, and 12 multi-stage **Forbidden Arts** (Black Hole Singularity, Meteor Rain, Sword Array, Dimensional Gate, etc.) previewed live in miniature above the grimoire page.
- **Custom Mobile-VR Volumetric Shaders (90Hz-Oriented Single-Pass Stereo)**
  - `WandFlame.shader`: Single-draw-call multi-layer volumetric flame — 3D blue-violet laminar pilot nozzle cone, three curl-noise-advected translucent filigree ribbons with blackbody temperature ramp, rising smoke wisps, optical halo, and 32 GPU-animated micro-embers.
  - `FirelightSurface.shader`: Microfacet GGX PBR lighting, tangent-space leather & stone bump relief, animated wet-limestone firelight reflections, and ACES filmic tone mapping.
  - `OpticalMatter.shader` & `SpellFlow.shader`: Real-time water refraction, faceted frost blooms, and GPU-extruded elemental current ribbons.
- **Open Highland Ecology & 2-Player LAN Co-op** (`PalEcology.cs`, `PalCreatureAgent.cs`, `DojoLink.cs`) — Roaming creatures, regional bosses, arcane scroll shrines, and local-network cooperative spellcasting.

---

## Tech Stack

| Layer | Technology |
| :--- | :--- |
| Engine | Unity 6 (`6000.3.29f1`), Universal Render Pipeline (`17.0.1`), VFX Graph (`17.0.3`) |
| XR Runtime | OpenXR (`1.16.1`), XR Hands (`1.7.2`), Meta XR Core & Interaction SDK (`209.0.0`) |
| Target Hardware | Meta Quest 3 / Standalone Android ARM64 (ASTC texture compression, Single-Pass Instanced Stereo) |
| Custom Shaders | HLSL URP Forward shaders (`Assets/Highlands/Forms/Resources/`) |

---

## Repository Structure

```text
QuestSealDojo/
├── Assets/
│   ├── Coop/                          # VR rig, wand play, grimoire, creature AI, LAN co-op, impact FX
│   ├── Highlands/
│   │   └── Forms/                     # Volumetric spell VFX, WandFlame, FirelightCloister, custom HLSL shaders
│   ├── Editor/                        # Headless APK build (QuestApkBuild.cs) & automated scene/rule checks
│   └── Settings/                      # Mobile & PC URP pipeline assets
├── Packages/manifest.json             # Unity & Meta XR package dependencies
├── ProjectSettings/                   # Android ARM64 / OpenXR / Quality settings
└── DEVIN.md                           # AI engineering & automated QA playbook for Devin
```

---

## Building for Meta Quest 3

1. Open the project in **Unity 6 (`6000.3.29f1`)** with Android Build Support (NDK / OpenJDK / SDK 34).
2. Run **Menu → `Build / Quest 3 APK`** or execute headless batchmode:
   ```powershell
   Unity.exe -batchmode -quit -buildTarget Android -projectPath . -executeMethod QuestApkBuild.Build -logFile build.log
   ```
3. Output APK: `../Builds/QuestSealDojo.apk` (`com.questsealdojo.practice`, ASTC compressed).

---

## License & Contact

- **Developer**: Bailing (`Bailing258`)
- **Contact**: `ajingzhu939@gmail.com` / `a2669521609@gmail.com`
