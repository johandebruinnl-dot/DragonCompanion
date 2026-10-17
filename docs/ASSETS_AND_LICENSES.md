# Assets and licences log

Rule from the brief: never ship assets with unclear rights, and never buy paid assets without permission.
**No third-party art, audio or font files are included in this project.**

| Asset | Source | Rights | Status |
|---|---|---|---|
| All 3D models (island, buildings, props, trees, 8 dragons, tamer, NPCs, Shroomling, distant isles) | Generated at runtime by code in `Assets/Game/**/*Factory.cs` and `IslandBuilder.cs` | Original work in this repo | Production-capable style; iterate freely |
| Textures (cobblestone, roof tiles, bricks, planks, ground detail, particles) | `Rendering/TextureFactory.cs` | Original | OK |
| UI sprites and icons | `Rendering/TextureFactory.cs`, `UI/IconLibrary.cs` | Original | OK |
| Shaders (toon, water, sky, particle, ground marker) | `Resources/Shaders/*.shader` | Original, built on URP shader library includes | OK |
| Music, ambience, SFX, creature and NPC voices | `Audio/SynthAudio.cs` (procedural synthesis) | Original | **PLACEHOLDER**: replace with licensed production audio (ticket: AUDIO-001) |
| Fonts | Operating-system fonts loaded at runtime (`Font.CreateDynamicFontFromOSFont`), not bundled | Not redistributed | Choose and bundle a licensed font before release (ticket: FONT-001) |
| Unity packages (URP 17.6, Input System 1.20, AI Navigation 2.0.15, uGUI 2.6, Test Framework 1.8) | Unity Package Manager | Unity Companion / Unity terms | OK |

Design reference images supplied by the owner were used only as **style references**. They are not part of the
project files.
