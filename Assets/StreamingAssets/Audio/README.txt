DRAGON COMPANION - DROP-IN AUDIO
================================

Every sound in the game is currently a procedural PLACEHOLDER made by Assets/Game/Audio/SynthAudio.cs.
To replace one with licensed production audio, give a file the same name as the sound you want to replace.
No code changes are needed.

Where to put the files
----------------------
* Windows build, no rebuild needed:
    Builds/Windows/DragonCompanion_Data/StreamingAssets/Audio/<name>.ogg   (or .wav / .mp3)
  The game loads them at start-up and logs "[AudioDirector] N licensed clip(s) loaded ..." in Player.log.
* In the project (included in every future build, Windows and Android):
    Assets/StreamingAssets/Audio/<name>.ogg      (desktop builds)
    Assets/Game/Resources/Audio/<name>.ogg       (all platforms, including Android - recommended)

Before you ship, log every file's source, licence and attribution in docs/ASSETS_AND_LICENSES.md
(design brief section 10: only use audio with verified game/commercial usage rights).

Tips
----
* Loops (music_*, amb_*) should loop seamlessly. For adaptive music, keep the same key and tempo across
  music_explore and music_combat; the game crossfades between them (explore -> alert -> combat -> victory).
* Keep short sounds short and trimmed (no silence at the start), and normalise to a similar loudness.
* Several takes of one sound sound more natural: step_grass0/1/2 are picked at random, with slight pitch changes.

Sound names
-----------
Music & stingers:  music_explore, music_combat, stinger_alert, jingle_victory, quest_done (fanfare)
Ambience loops:    amb_meadow, amb_glade, amb_fountain, amb_waterfall
Footsteps:         step_grass0, step_grass1, step_grass2, step_stone0, step_stone1, step_stone2
UI:                click, target, open, close, error, quest_new, quest_ready
Pickups:           pickup, coin, gather
Combat:            whoosh, spark, cast, heal_cast, hit, hit_magic, hit_heavy, player_hurt, spore, dodge,
                   drink, poof, shroom_alert
Hatching scene:    hatch_hum, hatch_heartbeat, egg_wobble, egg_crack0, egg_crack1, egg_crack2, egg_break,
                   hatch_shimmer, bond_chime
Dragon voices:     dragon_<Element>_<kind>
                   Element = Fire, Ice, Forest, Ghost, Rock, Mechanical, Lightning, Air
                   kind    = newborn, happy, happy2, attack, skill, hurt, sleepy, wake, eat, poof
                   e.g. dragon_Forest_newborn.ogg, dragon_Fire_happy.ogg

NPC speech is a short babble generated per line (subtitles always carry the words); recorded voice lines
need a small hook in AudioDirector.PlayVoice when they exist.
