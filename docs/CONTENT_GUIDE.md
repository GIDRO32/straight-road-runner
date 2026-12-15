# Adding content

All characters, stages, enemies, bosses and obstacles are **ScriptableObject assets** in `Assets/Content/`.
Create one with **right-click ▸ Create ▸ SRR ▸ …**. It is registered in `Assets/Resources/ContentDatabase.asset`
automatically (or run **Tools ▸ Straight Road Runner ▸ Rebuild Content Database**; it also logs warnings for missing prefabs, duplicate ids, etc.).

Every asset has an `id` (auto-filled from the file name). Saves and leaderboards store this id, so **don't change it after release**.
Untick `includeInDemo` to hide something without deleting it.

## Character
1. Make the gameplay prefab (tag `Player`, with `Movement` + `PlayerData`), e.g. in `Assets/Prefabs/Players`.
   For a unique moveset, subclass `Movement` (e.g. `NinjaMovement : Movement`), override `Update`, `PerformSuperJump`, `OnPunchHit`, … and use it on the prefab instead.
2. Create ▸ SRR ▸ Character. Set prefab, icon (selection tile + HUD), select artwork (Character Select), menu art (animated, title screen only),
   bio, profile (Speed/Jump grade F–S, Size XS–XL, Weight), gameplay stats and moveset.
   Each **moveset** entry has a name, icon, description and two control lines: `pcInput` (keyboard, e.g. `Hold S / Down to charge, then C`)
   and `mobileInput` (touch, e.g. `Punch button`, `Hold the screen`, `Swipe up`). Character Select shows it as
   `[Icon] Name` / description / `PC: …` / `Mobile: …`; an empty control line is hidden.
   The stats are applied to the prefab when it spawns.
3. **Attacks** (Punch, Uppercut, Low Kick) all work the same way: a trigger parameter (`TriggerPunch`, `TriggerUppercut`,
   `TriggerKick`) with an Any State transition into the attack state, and events on the clip (loop off):
   `ActivateHitbox` / `DeactivateHitbox` / `EndPunch`, `ActivateUppercutHitbox` / `DeactivateUppercutHitbox` / `EndUppercut`,
   `ActivateKickHitbox` / `DeactivateKickHitbox` / `EndKick`. Each hitbox is a child tagged `Hits` with a trigger collider
   and `Hitbox` (its name contains Punch / Uppercut / Kick for the hit sound). Low Kick: key **C**, `kickHitbox`
   (empty = the child named `Kick`), slows the run by `stats.kickSpeedReduction`.
4. **Duck** (S / Down / D-Pad Down): shrinks the body collider to `duckHeight` of its height (bottom at the feet); no moving
   or attacking. Placeholder Man charges a Super Jump while ducking (C then jumps instead of kicking); Zapaulo only ducks
   (`HasSuperJump => false`). The animator gets `IsDucking` (AnyState → Duck while true, Duck → Idle when false).
   Zapaulo's `duckHeight` is 0.82 (matches the ducked ear tips), Placeholder Man's 0.43.

## Enemy
1. Make the prefab (tag `Enemy`, Rigidbody2D, Collider2D). Put a script on it that derives from `EnemyBase`:
   ```csharp
   public class Slime : EnemyBase
   {
       void FixedUpdate()
       {
           if (player == null || isDefeated) return;
           // movement / attacks here, call PlayAttackSound() when attacking
       }
       protected override void OnHit(Collider2D source) { /* flash, knockback... */ }
   }
   ```
   Hits, health, score, sounds and the fade-out on death are handled by `EnemyBase`.
   Optional overrides: `DealsContactDamage => false` (touching it doesn't hurt, only its attacks do) and
   `ShouldPlayHitSound(bool fatal)` (e.g. `=> fatal` to stay silent until the killing hit).
   Enemies that live on platforms (like the **Smoke Hound**) use a kinematic Rigidbody2D, a trigger **body** collider
   (takes punches, hurts the player) and a trigger **Feet** collider on a child (platform recognition); they find platforms
   with `FindObjectsOfType<Platform>()`. `SmokePuff.Spawn(position)` plays a code-built smoke burst (no asset needed).
   **Standing on enemies**: the player can stand on any living enemy's solid (non-trigger) collider, like the Ball Devil's
   head, and jump off it, even while it moves up and down. Trigger-only enemies (Smoke Hound) can't be stood on.
2. Create ▸ SRR ▸ Enemy. Set prefab, stats (health, contact damage/stun, score), sounds (each enemy has its own set: spawn, hit, defeat, attack), spawn weight and Y range.
3. Add it to the `enemies` list of the stage(s) it appears on.

## Boss
Same as an enemy, but the script derives from `BossBase` and the asset is Create ▸ SRR ▸ Boss.
Bosses don't go in stage lists: `BossDirector` (added automatically to the StageControl object) runs the fights:
- **Whenever a regular song ends** (`MusicManager.TrackFinished`) the **Intense phase** starts: a boss fight, or a
  **Highway Run** (see below) with `highwayChance` (0.5). Without music it falls back to every `fallbackInterval` seconds.
- Stage difficulty and normal enemy spawning freeze, the music switches to `Music/Intense` (or the boss's `musicFolder`)
  and keeps playing until the boss is defeated. A red warning with the boss's `title` fades in and out, then a random boss
  (respecting `allowedStages` and `minRunTimeSeconds`) is summoned. Its health bar and `icon` appear in the bottom right corner (`BossHud`, built at runtime).
- **Health**: every boss gets the stage's current **Boss Max Health** (`pacing.bossMaxHealth`, default 50 → 200, +10 per nudge);
  it's one of the values DifficultyManager raises during the regular phase. The boss asset's own health is only a fallback.
- Defeating it brings back the stage music and resumes everything; the end of the next song brings the next boss.
- Testing: in Play mode right-click the BossDirector component ▸ **Start Boss Fight Now** / **Start Highway Run Now** /
  **End Highway Run Now** / **Start Intense Phase Now (random)**.

## Highway Run
The other Intense phase. `HighwayRun` is added next to `BossDirector`; all its numbers and texts are on that component.
- Starts with the red **"Warning! You're entering the highway. Movement speed increased."** while platforms, backgrounds,
  the floor and decorations smoothly speed up to `speedMultiplier` (1.5×) over `speedUpTime`, and platform rows spawn
  `spawnRateMultiplier` (1.5×) as often, so the gaps between them stay the same.
- Plays the Intense music and **ends when that song ends**: the blue **"You're now leaving the highway. Regular speed restored."**
  while everything slows back down over `slowDownTime`. Without music it lasts `highwayFallbackDuration` (BossDirector).
- Difficulty doesn't change during it (the endgame speed-up pauses too), but **enemies keep spawning**.
- Surviving it counts toward `SurviveHighway` tasks (**Highway Survivor**: 10 runs = 1 Shard) and `RunInfo.highwaysSurvived`.
- Untick `highwayEnabled` on a stage to always get boss fights there. When no boss can appear (none allowed yet,
  or `bossesEnabled` off), the Intense phase is always a Highway Run.
- How it works: everything scrolling with `ScrollingObject` multiplies its speed by `WorldSpeed.Multiplier`, and
  StageControl's platform timer runs `WorldSpeed.SpawnRateMultiplier` times as fast. Objects you want to speed up
  with the highway only need a `ScrollingObject` (enemies don't; Smoke Hounds ride their platforms anyway).

Damaging a boss:
- Punches on its `hurtboxes` deal `punchDamage` (bosses usually sit where punching is hard).
- A **sign punched with full stamina** during a fight flies at the boss's `signTarget` and deals `signDamage`.
  The sign's points are still added.

Boss attacks call `HitPlayer(movement)`: damage/stun from the boss's stats, and **with no stamina left it's game over**.
Hit sounds, flash on hit, and the fade-out of every sprite on death are handled by `BossBase`/`EnemyBase`.
`WarningCircle.Create(position, radius, sortingOrder)` makes a red warning circle (`Lock()` = solid, `Pop()` = gone) for any boss attack.

**Testing a boss:** TestScene has a `Boss Test Button` object (`BossTestButton`): in Play mode, the buttons in the
top right corner pick a boss (`<` / `>`), **Summon** it, then **Defeat** or **Remove** it. Add the component to any
scene; in a stage scene it starts the full fight through `BossDirector` (warning and music included).

### Black Ink Crab
`Assets/Prefabs/Bosses/BlackInkCrab.prefab`, built from the slices of `BlackInkCrab_parts.png`:
`Rig` (bobs) → `BackClaw`/`FrontClaw`, `Legs` (pivots at the hips), `Body` + `Head/UpperJaw` (hurtboxes), `Head/JawPivot`, `Head/Eye`.
- Slides in and stands on the floor (the object tagged `Ground`) at the right edge of the screen, walking. It doesn't follow the camera.
- **Volleys**: `spotCount` strikes, one at a time, the claws taking turns. Each strike picks its spot near the player
  (within `aimSpread`) the moment it starts, so the spots follow the player one by one. The claw glides there
  (eases in and out) at a random speed from `strikeSpeed` (world units/s; never quicker than the claw's `minTravelTime`)
  and **snaps** as soon as it arrives (only this hurts, only inside `SnapZone`). The spot's red circle appears only
  `warningTime` (0.35 s, enraged `enragedWarningTime` 0.3 s) before the claw gets there. After a snap the other claw
  starts `strikeGap` later; `warningLead` is the pause before the first strike.
  Then it rests (`restTime`). Below `enragedHealth` it uses `enragedStrikeSpeed`/`enragedStrikeGap`.
  All numbers are on `BlackInkCrab` (**Volleys**, **Enraged**).
- The arm is copies of the `Segment` sprite stretched from `Shoulder` to the claw.

## Too far ahead
Running past the left edge of the screen (`GameOverManager` ▸ **Too Far Ahead**, `aheadBoundaryOffset` 1) sends the player
back to the starting point (onto the platform nearest to it, if there's one within `startPlatformSearchWidth`), costs
`aheadStaminaCost` (25) stamina and shows "Don't get too far ahead." (`aheadMessage`, orange, in the middle of the screen).
With less than 25 stamina it's game over instead. Falling behind past the right edge is still game over at once.

## Platform types
Assets in `Assets/Content/Platforms`. Create ▸ SRR ▸ Platform:
- **Look**: `sprite`, or `idleFrames` + fps for an animated platform.
- **Mechanic**: `Regular`, `Fragile` (breaks after `breakTime` seconds of standing on it) or
  `Lava` (after `heatUpTime`, hits like an enemy: `staminaDamage` + `stunDuration`, again every `hitInterval`;
  plays `hitFrames` once per hit).
- `allowObstacles`: untick to keep walls/signs off this type.
- New mechanic (ice, bouncy...): add a value to `PlatformMechanicType`, a `PlatformMechanic` subclass in
  `Assets/Codes/Platforms`, and a case in `Platform.AddMechanic`.

All types share the stage's base platform prefab (`Cloud.prefab`: collider, scrolling, particles); a stage can use its own
with `platformPrefab`.

## Obstacle
Assets in `Assets/Content/Obstacles`, prefabs in `Assets/Prefabs/Obstacles`. Create ▸ SRR ▸ Obstacle:
- `prefab`, `offset` (position on the platform, platform-local), `slot` (two obstacles in the same slot never share a platform).
- Walls: `hitsToBreak` x–y (random per wall, e.g. 1–2). 0 = the prefab's `WallShatter` min/max.
- The same prefab can back several obstacles (e.g. **Wall** = 1 hit, **Hardened Wall** = 1–2 hits).

## Stage
1. Make the scene (duplicate `SketchyRoad`, change backgrounds/decorations) and add it to **Build Settings**.
   Several stages may share one scene (Volcanic Desert uses `SketchyRoad` for now).
2. Create ▸ SRR ▸ Stage. Set scene name, artwork, description, intro title, music folder and enemies, then:
   - **Platforms**: `basePlatform` (the normal one) and `specialPlatforms`, each with a `chance` range.
     Each new platform rolls the special chances (random order, first hit wins), otherwise it's the base platform.
   - **Obstacles**: `obstacleSpawns`, each with a `chance` range, rolled per platform.
   - **Pacing & Difficulty**: platform/enemy intervals and chances, max enemies, endgame speed-up.
   - **Title Screen**: `menuBackgroundPrefab` (+ scroll speed and tile width) and `titleLogo`, shown on the main menu
     while this stage is selected. Empty = the menu's default background / logo.
3. Create a leaderboard in the Unity Cloud dashboard with the stage's id (or set `leaderboardId`).
4. Load it from the menu with `MenuControl.PlayStage("stage_id")` or `GameSession.LoadStage(stage)`.

**Chaos Mode** (`ChaosMode.asset`) automatically pulls enemies, special platforms and obstacles from every other stage
(plus other stages' base platforms at `otherBasePlatformChance`), so it needs no maintenance.
It uses the `SketchyRoad` scene; point it at any stage scene.

## Enemies per stage
List the stage's enemy types in `enemies`. After `pacing.firstEnemyDelay` the first enemy ALWAYS spawns (no chance roll).
Then every `enemyInterval` a wave: up to `maxEnemies` rolls of `enemyChance`, each spawn a random type from the list
(weighted by the enemy asset's `spawnWeight`, all 1 = equal odds), `enemyWaveSpawnDelay` seconds apart.
A wave stops once `maxEnemies` are alive. Interval, chance and max enemies are difficulty ranges.

## Difficulty
Every value that ramps up is a **range**: `start` → `limit`, moving by `step` (negative = goes down, 0 = constant).
Every `pacing.difficultyInterval` seconds, `DifficultyManager` picks ONE random range that hasn't hit its limit and steps it.
That covers the stage's pacing ranges (including Boss Max Health) and every special platform and obstacle chance.
It's paused during boss fights.
Once all are at their limits, the endgame starts: platforms speed up by `endgameSpeedStep` every `endgameInterval` seconds.
Each nudge is logged in the Console (`DifficultyManager > Log Changes`).

**Difficulty messages**: each nudge also shows a line right under the score counter, e.g.
"Enemy spawn chance increased to 45%", "Enemy spawn interval reduced to 3.5 sec", "Boss Max Health increased to 80",
"Fragile Platform spawn chance increased to 12%". It pops in and slowly fades out.
The player-facing names and units (%, sec, plain number) are in `DifficultyManager.Initialize`; platform/obstacle names
come from their assets. On the DifficultyManager: `increasedWord` / `reducedWord`, and the endgame lines
`endgameStartMessage` ("Maximum difficulty reached!") and `endgameMessage` ("Platform speed increased to {0}").
`DifficultyMessageHud` is added automatically and puts its text next to the score (same left edge, width and outlined
material); colour, size, gap, hold and fade times can be changed on it (or assign your own TMP text as `label`).
Players turn them off in **Settings ▸ Gameplay ▸ Difficulty Messages** (saved in PlayerPrefs, see `GameSettings`).

## Leaderboards (Unity Gaming Services)
- Link the project: **Edit ▸ Project Settings ▸ Services**, then select or create a Unity Cloud project.
- In the dashboard (Leaderboards), create the board `global` plus one per stage id (`sketchy_road`, `chaos_mode`, …),
  sort descending, keep the best score.
- On game over, the score is sent to the stage board and `global`, along with the character, stage, run time and bosses defeated.
  Players sign in anonymously; scores earned offline are queued and uploaded later.
- To read boards for UI: `LeaderboardManager.Instance.GetStageTopAsync(stage)` / `GetGlobalTopAsync()` return
  `LeaderboardRecord`s with `rank`, `playerName`, `score`, `CharacterName`, `CharacterIcon` and `StageName`.

## Stage Select panel
Open `MainMenu` and run **Tools ▸ Straight Road Runner ▸ Build Stage Select Panel**, then save the scene.
It creates `PanelCollection/StageSelect` plus the **Select Stage** button (bottom right, above the version text),
styled with the existing menu sprites and font. Run it again to rebuild (it replaces the old one; Ctrl+Z undoes it).
- Left: a grid of stages from the ContentDatabase (Chaos Mode last), scrollable once there are many.
- Right: **Artwork** shows `artwork` + name; **Info** is a scrollable list with the stage `description`, its enemies and its obstacles (icon, name, description).
- The panel's **Play** button, and optionally the main menu Play button, load the selected stage. The choice is remembered.
Tweak sizes, colors and fonts freely after building; the `StageSelectPanel` component only needs its references.

## Character Select panel
Open `MainMenu` and run **Tools ▸ Straight Road Runner ▸ Build Character Select Panel**, then save the scene.
It creates `PanelCollection/CharacterSelect` plus the **Character** button left of the Stage button, and can delete the old `CharacterSelectionScreen`.
- Left: grid of character `icon`s (no text).
- Middle: the character's `selectArtwork` and name. (The animated `menuArt` is only used on the title screen.)
- Right: info wall with **Bio** (`bio` text), **Stats** and **Moveset** (`moveset`: icon, name, description, then `PC:` and `Mobile:` controls; the label texts and color are on the `CharacterSelectPanel` component).
- Stats list: Speed (F–S), Jump (F–S), Size (XS–XL), Weight (Light/Medium/Heavy) from `profile`, and Stamina from `stats.maxStamina`.
  Labels can be renamed on the `CharacterSelectPanel` component.
- Picking a character saves it immediately and updates the main menu art; **Select** just closes the panel.

## Particle effects
Effects built in code have a prefab slot; drop your own particle prefab in to replace the built-in one (empty = built-in):
- Smoke Hound ▸ **Smoke Effect Prefab**: smoke when it appears, vanishes and teleports.
- Sign ▸ **Epic Particles Prefab**: sparkles on Epic Signs (placed on the sign, follows it).
- Sign ▸ **Boss Hit Effect Prefab**: puff when a thrown sign hits a boss.
- Platform (Lava) ▸ Lava ▸ **Hit Particles Prefab**: lava droplets popping up each time the lava burns the player (`hitParticles` turns them off, `hitDroplets` = how many).
Particle materials use the **Sprites/Default** shader (like sprites): soft edges without squares, and they follow
the renderer's Sorting Layer / Order in Layer. Don't use *Particles/Standard Unlit* in Cutout mode: it's drawn as solid
geometry, ignores sorting order and can cut holes in sprites behind it.
One-shot prefabs are played on spawn and removed after 5 seconds; set their Stop Action / duration as you like.

## Shards, unlocks and tasks
**Shards** are the currency. All of it lives in `PlayerProgress` (shards, unlocked content, task progress, Epic Signs),
kept on this device in an encrypted file (`progress.dat` in `Application.persistentDataPath`) and saved automatically.
Testing: **Tools ▸ Straight Road Runner ▸ Progress ▸ Add 10 Shards / Reset Progress / Show Progress**.

- **Unlocks**: every character and stage has `unlockCost` (Shards; 0 = unlocked from the start). Zapaulo and Volcanic Desert cost 5.
  Locked tiles get a lock and the price. Click a locked tile to look at it (the price turns into "Unlock?"),
  click it again to buy it. If the panel has a Select / Play button assigned, it also turns into **Unlock (N Shards)**.
  Locked content can be looked at but not picked, and a locked saved selection falls back to the default.
- **Tasks**: assets in `Assets/Content/Tasks`, Create ▸ SRR ▸ Task. `type` (ScorePoints, DefeatEnemy, DestroyWall, SurviveHighway, CollectDust, SurviveTime),
  `targets` (which enemies / bosses / obstacles count; empty = any), `goal`, `rewardShards`, `repeatable`
  (the counter resets after paying out, leftover progress carries over). They show up in the Tasks panel automatically.
  Score, kills (enemies and bosses) and walls are already reported; for a new kind of task add a `TaskType`
  and call `PlayerProgress.Report(type, subject, amount)` where it happens.
- **Epic Signs**: bought in the Tasks panel for `epicSignPrice` (3) Shards (ContentDatabase ▸ Shards & Shop).
  While the player owns more than are on screen, each sign has `epicSignChance` to be epic: purple, purple particles,
  `epicStaminaGain` (50) stamina. One is used up only when it's punched; missed ones come back later.

## Dust
Collectible Dust, set up in **ContentDatabase ▸ Dust** (no prefab or scene setup: `DustSpawner` is added to the
StageControl object when the player appears).
- Every `spawnInterval` seconds (random, 4–9) one appears on the platform spawn side at a random height between the
  lowest and highest platform lane (+ `heightAboveLanes`), and scrolls with the platforms (faster on the Highway).
- Look: `sprite` (DustParticle), `size` in world units, spinning (`spinSpeed`) and floating up and down (`bobHeight`, `bobSpeed`),
  trailing semi-transparent pastel rainbow dust (`particleAlpha`, `particleRate`) and bursting when collected (`collectBurst`).
  `trailParticlesPrefab` / `collectParticlesPrefab` replace the built-in particles; `collectSounds` plays on pickup.
- Touching it collects it: **Dust Collector** task (CollectDust, 20 Dust = 1 Shard, repeatable) and `RunInfo.dustCollected`.
  `DustCollectible.Collected` fires for anything else that wants to count it (e.g. a HUD counter).
- Testing: in Play mode right-click the DustSpawner component ▸ **Spawn Dust Now**. Untick `enabled` to turn Dust off.

## Survivor task
**Survivor** (SurviveTime): survive 600 seconds in total, every run adds up (1 Shard, repeatable).
`SurvivalTimer` (added to StageControl when the player appears) reports each whole second alive until game over;
pausing stops it. The Tasks panel shows time tasks as minutes:seconds (5:12 / 10:00).
`RunInfo.secondsSurvived` holds this run's seconds.

## Settings panel
Open `MainMenu` and run **Tools ▸ Straight Road Runner ▸ Build Scrollable Settings**, then save the scene.
The Settings frame becomes a scrolling list (mouse wheel / drag / scrollbar) with sections:
**Audio** (the two sliders), **Gameplay** (Difficulty Messages: On/Off), **Progress** (Save / Load),
**Info** (Upcoming Features / How to play?) and **Credits** (edit `CreditsText`).
The existing sliders and buttons are moved, not rebuilt, so their wiring stays. Ctrl+Z undoes it.
- **Add a section**: in `Settings/MainFrame/Settings/SettingsScroll/Viewport/Content`, duplicate a header and a row (Ctrl+D)
  and drag them where you want; the list re-lays itself out. A row's height is its Layout Element's Preferred Height,
  and the things inside keep their x position.
- **Add an on/off option**: add a key + property to `GameSettings`, duplicate `DifficultyMessagesToggle` and set
  the `SettingToggle`'s Setting Key, Label and Default Value. Read it in code with `GameSettings.GetBool(key, default)`
  (or your property); `GameSettings.Changed` fires when it flips.
- Running **Build Tasks, Shop and Save UI** afterwards only rewires the Save / Load / How to play? buttons in their rows.

## Android / touch controls
**Building**: install *Android Build Support* (with OpenJDK and Android SDK & NDK) in Unity Hub, then
**File ▸ Build Settings ▸ Android ▸ Switch Platform** and **Build**. Already set in Player Settings: landscape only,
package `com.geedro.straightroadrunner`, IL2CPP with ARMv7 + ARM64 (Google Play needs 64-bit).
On phones the game runs at 60 FPS and the screen doesn't dim (`MobilePlatformSetup`).

**Input**: movement scripts read `GameInput` instead of `Input`, so keys and touch work the same way:
`GameInput.Held(GameControl.Punch)`, `GameInput.Pressed(GameControl.SwipeUp)`, `GameInput.Horizontal`.
| Control | Keyboard | Touch |
|---|---|---|
| Left / Right / Up (jump) / Down | A D W S, arrows, Space | 8-way D-Pad (bottom left; slide between arrows, diagonals press two) |
| Punch / Uppercut / Low Kick | Z / X / C | one row of buttons, bottom right (character buttons in a row above) |
| Special 1–3 | (the character's own keys) | the character's extra buttons |
| SwipeLeft/Right/Up/Down | – | quick swipe on the free part of the screen |
| Hold / TwoFingerHold | – | one / two fingers held still on the free part of the screen |
Placeholder Man: Hold = Super Run, swipe up while ducking = Super Jump, swipe left/right in the air = Air Dash.
Zapaulo: Hold = Aggressive Scratching, two-finger hold = Platform Grasp (keyboard: hold V).

**TouchControls** is built in code when the player appears, only on phones. Touches that start on real UI (Pause,
open panels) are left alone; the controls hide while paused and after game over.
Settings in **ContentDatabase ▸ Mobile Controls**:
- Icons: `buttonSprite` (round background), `dpadArrowIcon` (pointing up; turned for the others), `punchIcon`,
  `uppercutIcon`, `lowKickIcon`. Empty = a placeholder (plain circle / triangle / the move's name).
- Colors, layout (D-Pad center from the bottom left; buttons from the bottom right, x negative; 1920x1080 reference,
  inside the notch-free safe area) and gestures (`holdDelay` 0.2 s, `holdTolerance`, `swipeDistance`, `swipeMaxTime`).
- `showInEditor`: test the controls in Play mode with the mouse as one finger (Unity Remote gives real multi-touch).
**Extra buttons for a character**: Character asset ▸ Mobile ▸ `mobileButtons` (label, icon) fill slots Special 1–3;
read them in that character's Movement with `GameInput.Pressed(GameControl.Special1)`.

**Music on Android**: StreamingAssets is packed inside the app, where folders can't be listed, so MusicManager reads
`StreamingAssets/music_index.txt`. It's rewritten automatically before every build (and with
**Tools ▸ Straight Road Runner ▸ Update Music Index**), so just drop songs into the folders as before.

**Saves on Android**: Save / Load use the in-game file list (the "open folder" button is hidden on phones).
The in-game **Pause** button works by touch/click through `PauseButton` (same as Esc / P). The intro says "Tap to Start" on phones (`IntroControl ▸ mobileInstructions`).

### Screen sizes (phones and tablets)
Every UI canvas uses a 1920×1080 reference with **Screen Match Mode = Expand**: the whole 1920×1080 area always fits on
screen. Wider phones get extra room left and right; 4:3 tablets get extra room above and below. Nothing is cut off.
To keep an element in a corner on every screen, **anchor it to that corner** (Rect Transform anchor presets) rather than
placing it far from the center. The score/stamina (top left), Pause and the shard counter (top right), the Select
Stage/Character buttons (bottom right) and the main menu buttons (left edge) are anchored that way. Full-screen panels
stretch (anchors 0–1) so they cover any screen. Preview in the Game view with 16:9, 20:9 and 4:3 resolutions.

## Tasks, shop and save UI
Open `MainMenu` and run **Tools ▸ Straight Road Runner ▸ Build Tasks, Shop and Save UI**, then save the scene.
- The main menu's **How to play?** button becomes **Tasks** (task list with progress bars, Shard balance, Epic Sign shop).
- Settings gets the tutorial button (**How to play?**), **Save** and **Load** (the Upcoming Features button moves to the left).
- Shard counters on the main menu (top right), Stage Select and Character Select.
Run it again to rebuild (it replaces what it made before; Ctrl+Z undoes it).

## Save files
- **Save** asks for a password (twice) and warns that a forgotten password makes the save unrecoverable,
  then **Save As...** opens the system's save dialog: the player picks the folder and the file name (`.srrsave`).
- The file holds the Shards, unlocked characters and stages, Epic Signs and task progress, encrypted with
  **AES-256-GCM**. The key comes from the password (PBKDF2-HMAC-SHA256, 100,000 rounds, random salt); the password
  isn't stored. Any change to the file, or a wrong password, makes it fail to open. (`SaveCrypto` implements GCM itself,
  because Unity's Mono doesn't support .NET's `AesGcm`.)
- **Load** opens the system's file dialog right away; after picking the file the player types its password,
  and the current progress is replaced.
- File dialogs (`NativeFileDialog`): Unity's panels in the Editor, the Windows dialog in Windows builds.
  Other platforms fall back to a `Saves` folder in `Application.persistentDataPath` with a file list.

## TextMeshPro
All UI text uses TextMeshPro (`TMP_Text` fields in code). To convert legacy `Text` in scenes/prefabs, run
**Tools ▸ Straight Road Runner ▸ Convert Legacy Text to TextMeshPro** (it asks you to import TMP Essential Resources first if needed).
It creates a TMP font asset next to each legacy font (`<Font> SDF.asset`), turns `Outline` effects into outline material presets,
and re-links every script field and button that pointed at the old Text. Use those font assets/materials for new text.
