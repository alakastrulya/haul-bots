# DECISIONS.md

What we asked AI tools for, what they got wrong, and what we changed. Each member keeps their own section and writes their own lines.

Format for every entry: **Asked** → **What went wrong** → **How I noticed** → **What I changed**. Link the commit.

---

## Issabayeva Aisha — networking, lobby, settings, Android test ads and builds

Tools: Codex (lobby code, lobby illustration), Claude (merge, shift start, build script, README).

### 1. Merging my lobby branch with `main` — `dcfff58`
- **Asked:** Claude to merge `main` (game scene, enemies, player) into `aisha/networking-lobby`.
- **What went wrong:** Claude's first version was built from the GitHub copy of my branch. My settings screen, new translations and lobby art were not pushed yet, so applying it would have overwritten them.
- **How I noticed:** I showed Claude my local project folder; `git status` listed the unpushed changes.
- **What I changed:** committed my local work first (`fa0df01`, `4c973fb`, `ef01e0c`), then merged on top of it. Kept my Relay modes, settings and `T()` translations, and main's crew portraits and `MaxPlayers` loop.

### 2. Starting the shift from the lobby — `dcfff58`
- **Asked:** connect the lobby to the game scene.
- **What went wrong:** nothing listened to `LobbyService.MatchStarted`; after "Start shift" the room only said "gameplay scene is still in development". Full gameplay sync (players, loot, monsters over the network) was not realistic before the deadline.
- **What I changed:** on `MatchStarted` every device loads `FacilityTest`; a "Solo shift" button starts one without a room. Gameplay is **not** synchronised — each device plays its own shift. The scene loads after a 1 s delay so the host's START message leaves the socket before the lobby is disposed.
- **Checked:** a two-device internet room connects and starts.

### 3. Unity Version Control error after the merge — `cf574f0`
- **What went wrong:** the merge brought a `.plastic/` workspace folder from another branch. Unity tried to connect to Unity VCS and showed `NotConfiguredClientException`.
- **What I changed:** stopped tracking `.plastic/` and `ignore.conf`, added them to `.gitignore`, moved the local copy out of the project.

### 4. Signed release build — `3b329fc`
- **Asked:** a menu command for a signed APK and AAB.
- **Decision:** the keystore path stays in Publishing Settings and the passwords are typed each session, so no secret reaches the public repository. The build refuses a keystore inside the project folder.

### 5. Removing the local network mode — `927eda5`
- **Decision:** rooms go only through Unity Relay; the LAN/Internet switch and the captain-IP field were removed from the UI. The LAN code in `LobbyService` is kept but unused.

### 6. README claim about settings — `7812a14`
- **What went wrong:** the README said settings open "during the shift", but the lobby object is destroyed when the shift loads.
- **What I changed:** settings are opened in the lobby; they are saved on the phone and stay in force during the shift.

### 7. Lobby illustration — `4c973fb`, replaced in `53d0c76`
- **Asked:** Codex image generation for a lobby picture; prompt and reference in `Docs/lobby-art-prompt.txt`.
- **What went wrong:** the generated picture followed the reference mock-up, not our game: its robots, room and colours did not match the crew sprites and room art the shift actually uses.
- **How I noticed:** comparing the lobby with the shift in Device Simulator.
- **What I changed:** the lobby now builds a "crew bay" from the game's own files: brick, floor, rug and props from `Resources/Art/FacilityProps` and the four animated crew colours from `Resources/Crew/Round`. `LobbyCrew.png` is no longer used.

### 8. Compilation error in the first lobby — `d3fbd01`
- **What went wrong:** the generated `LobbyService.Receive` declared `out var id` in two `else if` branches of the same block (`WELCOME` and `STATE`). A variable declared in an `if` condition belongs to the whole enclosing block, so the second one clashed with the first and the project did not compile.
- **What I changed:** renamed the second one to `playerId`.

### 9. Lobby did not react in Device Simulator — `e7c1963`
- **What went wrong:** the UI was built in code, but the scene had no EventSystem with `InputSystemUIInputModule`. The project uses the new Input System, so taps and clicks never reached the buttons. Joining a wrong address also hung with no feedback.
- **What I changed:** the lobby creates an EventSystem with `InputSystemUIInputModule` (or switches an existing one to it); added a connecting state, a 10-second timeout and an error message.

### 10. Internet rooms through Unity Relay — `49f112c`
- **Decision:** Relay instead of LAN, because phones on mobile networks cannot reach each other's IP. Encrypted DTLS connection, anonymous Unity Authentication.
- **Checked against failures:** an expired sign-in (`Unauthorized`) signs in again and retries once; a wrong code, a missing allocation and an inactive Relay project each get their own message instead of a generic error.

### 11. Blue screen before the shift — `53d0c76`
- **What went wrong:** after "Solo shift" or "Start shift" the screen stayed dark blue for a few seconds. The shift scene was loaded synchronously and the lobby disappeared at once, so the empty camera background showed while the floor was being built.
- **What I changed:** `ShiftLoadingScreen` loads the scene with `LoadSceneAsync` behind a loading screen (walking bot, "Loading the shift…", progress bar) and fades out only after the floor has been built.
- Same commit: the default player name is now "Bot" instead of "Bot-01"; an old saved "Bot-01" is cleared.

### 12. Screen orientation — `03f605c`
- **Decision:** the shift is landscape only (Nurym's `FacilityRun`); the lobby turns every orientation back on whenever the menu opens, so the menu still rotates after a shift.

### 13. Parallel shift — `9619dbd`
- **Asked:** a reason to play in the same room, since full gameplay sync was not possible before the deadline.
- **Decision:** a parallel shift. `START` carries the captain's seed and floor, so every phone builds the same floor with the same loot. Each phone sends its robot's position, payout and state 8 times a second; the captain sends one snapshot to the crew. Others are drawn as translucent ghosts with names, and a board shows payouts and who extracted first. Loot and monsters stay local to each phone.
- **Decision:** positions use Relay's unreliable pipeline (`NetworkPipeline.Null`): a lost update is replaced by the next one 125 ms later. On the reliable pipeline a full send queue makes `Send` fail and the connection close. Lobby messages, `START` and pings stay reliable.
- **What went wrong:** Claude's first commit for the hook in Nurym's `FacilityRun.cs` rewrote the line endings of the whole file, so a 6-line change showed up as hundreds of changed lines in his file.
- **How I noticed:** reading the commit's diff before opening the pull request.
- **What I changed:** removed that commit; Nurym added the hook himself in his own commit (`c64e2d8`). My code only calls `LobbyService.TryTakeSharedFloor`.
- **Checked:** the project compiles against the Unity 6000.6.4f1 libraries; tested on two devices over the internet: the room connects, both build the same floor, ghosts move and the scoreboard updates.

### 14. Same colour on every phone, and "Retry floor" splitting the crew — `5df0ff0`
- **What went wrong:** in the two-device test both robots were purple, because each phone drew its own robot with the prefab's colour. After both players went down, "Retry floor" loaded a separate solo floor on each phone, and going back to the menu closed the room.
- **How I noticed:** playing the parallel shift on two devices.
- **What I changed:** every robot takes the colour of its lobby slot, on its own phone and as a ghost. Coming back to the menu returns the crew to the same open room (`LobbyService.ReturnToRoom`), so everyone readies up again and the captain can start another shift. "Retry floor" and "Start next floor" during a room shift lead back to the room.

### 15. Empty menu after "Back to menu" from a solo shift — `39dfa61`
- **What went wrong:** a solo shift destroys the lobby, and the lobby was created only once, when the app started (`RuntimeInitializeOnLoadMethod`). "Back to menu" from the pause, victory or defeat screen loaded the right scene, but nothing created the lobby again.
- **How I noticed:** reported by teammates after the pause menu was added.
- **What I changed:** the lobby subscribes to `SceneManager.sceneLoaded` and is created every time the menu scene loads, unless a room lobby already exists.

### 16. Landscape only — `d48344e`
- **Decision:** the whole game, lobby included, runs in landscape: portrait is off in Player Settings and the lobby only turns between the two landscape sides. This replaces the rotating lobby from item 12.

### 17. Lethal hits and footsteps in co-op — [`eaaab8b`](https://github.com/alakastrulya/haul-bots/commit/eaaab8b10880ddc38a233dacd5ba6a7d0a2800ea) and [`6ee3e4b`](https://github.com/alakastrulya/haul-bots/commit/6ee3e4b110272b4fced5126153031461fa398333)

- **Asked** — I asked Codex to fix remote players surviving lethal hits and the Old Man missing their footsteps.
- **What went wrong** — In the earlier version, the captain revived a remote player's hidden copy before comparing its health with the previous value. The copy also had a disabled movement controller.
- **How I noticed** — The ghost could hit a teammate without killing them. The Old Man often reacted only at close range. Both symptoms pointed to the captain's copy of the player.
- **What I changed** — With Codex, I moved the damage message ahead of revival in `UpdateCaptain()`. A living copy that was hidden becomes active again. I used changes in network position to report movement for 0.3 seconds after each step. Once Gulnura added `SetNetworkMovement`, I removed the temporary workaround and called her method directly.

### 18. Two players carrying one item — [`eaaab8b`](https://github.com/alakastrulya/haul-bots/commit/eaaab8b10880ddc38a233dacd5ba6a7d0a2800ea)

- **Asked** — I asked Codex to make heavy loot work across two phones.
- **What went wrong** — The first remote grab disabled physics on the other phone. That also removed the collider the second player needed to grab. The floor generator excluded heavy items from online shifts.
- **How I noticed** — A teammate could see an item being carried but could not join in. Checking the spawn condition showed why changing the grab logic alone would leave heavy loot unavailable.
- **What I changed** — I enabled heavy loot online and kept the collider available for a second grab. Both phones track the carriers. The carrier with the lower ID sends the item's position and rotation so two phones cannot give it conflicting positions.

### 19. Optional solo payout before the shop — [`195d7fc`](https://github.com/alakastrulya/haul-bots/commit/195d7fc580735afd158a43eeac7b7d7266bd54a8)

- **Asked** — I asked Codex for a menu banner and an optional AdMob test ad after a solo win.
- **What went wrong** — During Android setup, Unity could not copy `mainTemplate.gradle` and Gradle failed to resolve dependencies.
- **How I noticed** — Unity showed `Resolution Failed` in the Console. I checked the bundled Android tools and later saw dependency resolution succeed.
- **What I changed** — I chose to double only the current floor's payout. In `ShiftAds.cs`, only the reward callback calls `earned()`, and the `paid` flag blocks a second payment. Closing the ad alone gives no bonus. A player who goes straight to the shop keeps the normal payout.

### 20. Restarting a solo campaign — [`7b742d9`](https://github.com/alakastrulya/haul-bots/commit/7b742d9aec94bb96fab318ef36e1d677681b2352)

- **Asked** — My teammates supplied a patch for a solo reset button and asked me to integrate it.
- **What went wrong** — The economy code could clear solo progress, but players needed a way to trigger it safely from the lobby.
- **How I noticed** — The patch connected the lobby to the existing `FacilityEconomy.ResetSoloCampaign()` method.
- **What I changed** — I integrated the localized button and confirmation dialog with Codex. Only confirmation calls the reset method. Cancelling leaves the campaign intact.

### 21. Android launcher icon — [`d5e8617`](https://github.com/alakastrulya/haul-bots/commit/d5e8617f53a1e10e6f2ecd0fd9ff81307e207319), [`03b9ae1`](https://github.com/alakastrulya/haul-bots/commit/03b9ae127ec01e49da414fba0776e07fb666ff44) and [`8625a25`](https://github.com/alakastrulya/haul-bots/commit/8625a25cd42f9aedc056809ea55e67d948f134cb)

- **Asked** — I asked Codex to make our robot appear as the installed app icon.
- **What went wrong** — The first change covered the default and legacy icons. The APK still contained Unity artwork. The next change assigned both adaptive layers, but the phone showed only the orange background.
- **How I noticed** — Teammates reported the default icon. I shared the APK resources for inspection and then a photo of the orange icon on an Android phone.
- **What I changed** — With Codex, I updated both build commands to apply the launcher icons and reversed the adaptive layer order to `SetTextures(background, foreground)`. The check on a newly installed build is whether the robot appears over the orange background.

**Team check** — We played an online shift with four players and built both the APK and AAB. The three-phone FPS measurements in the [performance report](Docs/HAUL-BOTS-Android-FPS-Report.pdf) came from a separate solo session.

---

## Amanova Gulnura — player controller, grab/physics, touch controls
Tools: GitHub Copilot CLI (gameplay implementation, physics, prefab integration), ChatGPT (debugging, code explanation, Git workflow and manual corrections), Claude Code (review of teammates' changes to my scripts, the fixes in #13, the touch control layout and the iPhone build).

### 1. Player movement and controls — [5a52838](https://github.com/alakastrulya/haul-bots/commit/5a52838)
- **Asked:** implement 2D player movement with keyboard and mobile touch controls.
- **What went wrong:** the initial movement and rotation were too slow and did not feel natural.
- **How I noticed:** I tested both players in the PlayerTest scene.
- **What I changed:** adjusted movement and rotation settings and tested player responsiveness.

### 2. Item physics — [5a52838](https://github.com/alakastrulya/haul-bots/commit/5a52838)
- **Asked:** implement physics-based grabbing and transportation of valuable items.
- **What went wrong:** players pushed objects too easily, and some objects moved towards the player unexpectedly.
- **How I noticed:** I tested collisions and item interactions in Play Mode.
- **What I changed:** tested and adjusted the physics behaviour to reduce unwanted movement and improve object handling.

### 3. Cooperative carrying — [5a52838](https://github.com/alakastrulya/haul-bots/commit/5a52838)
- **Asked:** allow two players to grab and carry the same object.
- **What went wrong:** the first implementation did not allow both players to hold the same item correctly.
- **How I noticed:** I tested the grab action with both players and observed that cooperative carrying did not work as expected.
- **What I changed:** requested targeted corrections to the grab system and tested simultaneous grabbing again. The debug output confirmed two registered holders.

### 4. Item weight and rotation — [5a52838](https://github.com/alakastrulya/haul-bots/commit/5a52838)
- **Asked:** create light, medium and heavy items with different carrying behaviour and rotation controls.
- **What went wrong:** item movement and rotation were initially difficult to control.
- **How I noticed:** I tested objects with different weights in PlayerTest.
- **What I changed:** adjusted the handling behaviour and tested object rotation while carrying items.

### 5. Temporary scenes created by AI — [5a52838](https://github.com/alakastrulya/haul-bots/commit/5a52838)
- **Asked:** update and test the existing PlayerTest scene.
- **What went wrong:** Copilot created three unnecessary temporary scenes instead of working only with the existing scene.
- **How I noticed:** I found additional scene files while reviewing the project changes.
- **What I changed:** manually removed the temporary scenes and instructed the agent to work only inside the approved PlayerModule files. I avoided modifying Aisha's SampleScene.

### 6. Shared item artwork integration — [a0fb92d](https://github.com/alakastrulya/haul-bots/commit/a0fb92d)
- **Asked:** integrate the 30 shared item sprites created by our teammate Nurtas.
- **What went wrong:** the original and shared sprites had different Pixels Per Unit values (32 and 100).
- **How I noticed:** I checked the sprite import settings and prefab dimensions during integration.
- **What I changed:** used a separate Shared Artwork child with a scale of 3.125 to preserve the existing item size, root transform, collider and physics settings.

### 7. Character animation integration — [a0fb92d](https://github.com/alakastrulya/haul-bots/commit/a0fb92d)
- **Asked:** integrate the shared robot sprites and character animations.
- **What went wrong:** keeping two active animation systems could cause conflicts when updating the same character visuals.
- **How I noticed:** I reviewed the existing and shared animation components.
- **What I changed:** disabled the old PlayerSpriteAnimator and integrated PlayerCrewAnimationBridge with CrewSpriteAnimator. The existing gameplay logic was preserved.

### 8. Independent grab controls — [a0fb92d](https://github.com/alakastrulya/haul-bots/commit/a0fb92d)
- **Asked:** allow both players to grab and release objects independently.
- **What went wrong:** pressing Return triggered the grab or release action for both players.
- **How I noticed:** I manually tested both players after the AI-generated changes.
- **What I changed:** inspected the mobile Grab button in Unity and manually changed its Navigation setting from Automatic to None to prevent unwanted keyboard activation.

### 9. Grab beam and levitation visuals — [a0fb92d](https://github.com/alakastrulya/haul-bots/commit/a0fb92d)
- **Asked:** add a visible grab beam and a shadow under held objects to communicate the levitation effect.
- **What went wrong:** the shadow was almost invisible against the dark floor.
- **How I noticed:** I tested the visual effect in Play Mode.
- **What I changed:** manually adjusted the shadow colour, opacity, size and position in ItemSelectionIndicator.cs. Shadow visibility remained a minor visual limitation.

### 10. Safe Git integration — [cec9eb7](https://github.com/alakastrulya/haul-bots/commit/cec9eb7)
- **Asked:** integrate the team's shared assets into my player-controls branch without damaging other members' work.
- **What went wrong:** Unity generated unrelated local settings and sprite metadata changes during asset imports.
- **How I noticed:** I reviewed the changed files in GitHub Desktop before committing.
- **What I changed:** excluded unrelated files from my commits, preserved shared assets and submitted my work through Pull Request #2 instead of directly merging into main.

### 11. Review of teammates' changes to my scripts — [#13](https://github.com/alakastrulya/haul-bots/pull/13)
- **Asked:** review my PlayerModule scripts after Nurym's enemy/shop work (49c41a8) and Aisha's HUD/shop restore (b6d091d), and fix only what is needed.
- **What went wrong:** the AI review at first claimed there was no levitation effect for held items; the effect exists as a shadow in ItemSelectionIndicator.cs (entry 9).
- **How I noticed:** I compared the review with my own code and checked it in Play Mode.
- **What I changed:** corrected the review, kept all teammates' API (Dropped, SalePrice, IsCargoCart, MotorMultiplier, ConfigureLocalKeyboard) and limited the fixes to entries 12–14.

### 12. Mobile input stuck after pause — [a35e944](https://github.com/alakastrulya/haul-bots/commit/a35e944)
- **What went wrong:** if the app lost focus while a finger was on the joystick or a rotation button, the robot kept moving or rotating.
- **How I noticed:** OnPointerUp is never called when the app is paused.
- **What I changed:** input is cleared on pointer up, disable, pause and focus loss.

### 13. Configurable keys — [9cc40f2](https://github.com/alakastrulya/haul-bots/commit/9cc40f2)
- **What went wrong:** rotation was hard-coded to Q/R, and the grab key was turned into an input binding by name, which failed for Enter (player 2). Key.None threw an error.
- **How I noticed:** I tested player 2 in PlayerTest and read the input code.
- **What I changed:** PlayerGrab reads the keys set in the Inspector every frame; Key.None is ignored.

### 14. Double grab beam and Console spam — [c0e117e](https://github.com/alakastrulya/haul-bots/commit/c0e117e), [ffe15be](https://github.com/alakastrulya/haul-bots/commit/ffe15be)
- **What went wrong:** PlayerGrab and PlayerVisuals both drew the beam; every grab and release printed to the Console.
- **How I noticed:** two overlapping lines in Play Mode and a flooded Console.
- **What I changed:** only PlayerVisuals draws the beam; logs are behind a "Log Grab Events" checkbox (off by default).

### 15. Tuning values in the Inspector — [84f0a82](https://github.com/alakastrulya/haul-bots/commit/84f0a82), [304c554](https://github.com/alakastrulya/haul-bots/commit/304c554)
- **What went wrong:** cooperative carry bonuses, the join range and the beam look were fixed numbers inside the code.
- **How I noticed:** changing them meant editing scripts, which goes against the data-driven requirement.
- **What I changed:** they are now Inspector fields with the same default values, so the behaviour did not change.

### 16. Touch controls on phones and tablets — [523b326](https://github.com/alakastrulya/haul-bots/commit/523b326)
- **Asked:** Aisha's device review: on Tablet Small the rotate and grab buttons covered the game, on Tablet Large the right buttons went off screen.
- **What went wrong:** the buttons were placed by fixed offsets that did not know where the room is; on a real iPhone the first fix also made them too small to use.
- **How I noticed:** Device Simulator on several devices, then the game on my iPhone 13 Pro Max.
- **What I changed:** MobileControlsLayout puts the joystick and the buttons beside the room inside the safe area, with a minimum size in millimetres and a larger joystick with a wider touch area; all values are in the Inspector.

### 17. Controls under the bigger HUD, Fire button, stand-in footsteps — [d5a72e6](https://github.com/alakastrulya/haul-bots/commit/d5a72e6), [5c313bf](https://github.com/alakastrulya/haul-bots/commit/5c313bf), [1c6c0c8](https://github.com/alakastrulya/haul-bots/commit/1c6c0c8)
- **Asked:** after the team review: fix the button overlap, move Fire next to Grab, add `SetNetworkMovement()` for the online Old Man fix.
- **What went wrong:** the HUD cards became larger (PR #32, #33) and covered the touch controls; Fire was on the quota card, far from the right thumb; on the captain's phone a teammate's stand-in never counted as walking, so the Old Man could not hear it.
- **How I noticed:** team testing on phones and reading FacilityEnemy.Detect, which checks `ActualMovementDirection`.
- **What I changed:** the layout reads where the visible HUD cards are and keeps the controls below them (one row if there is not enough height); on touch screens it places the HUD button named "Blaster fire" above Grab; PlayerController gets `SetNetworkMovement()`. After the Simulator check I hid the two rotate buttons on phones (item rotation is not needed there; Q/R still work on a keyboard) and centred Grab in the strip beside the room, level with the joystick ([7e1ea12](https://github.com/alakastrulya/haul-bots/commit/7e1ea12)). Only PlayerModule files changed; the HUD button name and the CoopShift call are Aruzhan's and Aisha's parts.

### 18. Fire as a round icon button beside Grab
- **Asked:** team feedback: the "Fire" text button next to Grab looked out of place; it should be a round icon button like Grab.
- **What went wrong:** after the first change Fire stood in one row right next to Grab, which is easy to mis-tap. Without the blaster Grab was pushed to the screen edge: the layout still kept room for the Fire button that the HUD had hidden.
- **How I noticed:** Device Simulator (iOS Notch Device Large). I gave the test save the blaster through a temporary editor script and logged the layout numbers, which showed a hidden Fire button being counted.
- **What I changed:** on touch screens Fire gets Grab's round background, size and press colours, plus a new 32×32 crosshair icon (`UI_IconFire.png`, same palette as the Grab hand); the text is hidden. Fire sits up and to the left of Grab, on the arc of the right thumb, with `fireGap` between them. The layout only counts Fire while it is visible and lays out again when it appears; without it Grab sits at `grabAlonePosition` in the strip beside the room. The temporary test script was deleted. The HUD still shows, enables and counts the ammo; the separate ammo label is in Aruzhan's HUD change.
- **Idea for later:** let players drag the joystick and the buttons to their own places, as in many mobile shooters. Not done before the deadline.

### Testing and limitations

- Local testing was performed with two players in PlayerTest.
- Movement, grabbing, item rotation and cooperative carrying were tested during development.
- Thirty reusable item prefabs were prepared.
- Mobile touch controls were implemented.
- Full network gameplay synchronisation was not verified as part of my individual module.
- Development changes were grouped into two implementation commits rather than separate commits for every small feature.
- Fixes in #13: the project compiles in Unity 6000.6.4f1 with no errors; PlayerTest and FacilityTest were tested in Play Mode.
- Phone test (iPhone 13 Pro Max, build from `gulnura/mobile-layout`): joystick, rotation, grab, carry and drop work; holding the joystick, leaving the app and coming back leaves the robot standing; the controls are comfortable to use. A screen recording was made.
- Found during the phone test, not in my module: after a defeat the "Menu" button does not work; this belongs to FacilityRun / FacilityHud, not to my module.

**Pull Requests:** [Player Module — Controls, Physics and Cooperative Carrying #2](https://github.com/alakastrulya/haul-bots/pull/2), [Player module fixes #13](https://github.com/alakastrulya/haul-bots/pull/13), [Touch controls for phones and tablets #34](https://github.com/alakastrulya/haul-bots/pull/34), [Touch controls under the HUD, Fire next to Grab #47](https://github.com/alakastrulya/haul-bots/pull/47)

## Seitkazy Nurym — monster AI and level generator

I used Codex to help implement and test my enemy designs and the procedural facility. My notes below record the problems I reported, the fixes we made, and how those fixes were checked.

### 1. Tune Skull's chase and tie animation to AI states

- **Asked** — Implement Old Man, Skull, Charger, Banger, and Stealer from my enemy designs.
- **What went wrong** — Skull's initial chase speed was 3.6 units per second and felt too fast. The first playable version also used one still frame per enemy.
- **How I noticed** — I reported that Skull was too fast and pointed out that the supplied sprite sheets already had animation frames.
- **What I changed** — With Codex, lowered Skull's chase speed to 2.4 units per second and connected sprite playback to enemy states. Codex checked all five enemies in Unity Play Mode and measured Skull's new chase speed. [Enemy implementation](https://github.com/alakastrulya/haul-bots/commit/ef3a52c) · [Scoped AI and level changes](https://github.com/alakastrulya/haul-bots/commit/8365101)

### 2. Fix Banger and Stealer's animation transitions

- **Asked** — Fix the animations during Banger's countdown and Stealer's pickup.
- **What went wrong** — Banger switched to a stationary warning animation while still running. Stealer started fleeing during its pickup animation, and the real item overlapped the item drawn in the sprite sheet.
- **How I noticed** — I flagged both enemies' animations. Codex traced the symptoms to their state transitions and how the carried item was rendered.
- **What I changed** — With Codex, kept Banger's running frames during a moving countdown and added a faster warning flash as the fuse runs out. Stealer now stops for pickup, then flees. Its real loot sprite becomes visible again when the item drops. Codex checked both transitions in Unity Play Mode. [Scoped AI and level changes](https://github.com/alakastrulya/haul-bots/commit/8365101)

### 3. Give Old Man more sources of sound

- **Asked** — Let the blind Old Man react to falling loot and another monster winding up.
- **What went wrong** — The initial detection logic only considered nearby players and player footsteps.
- **How I noticed** — I pointed out that a dropped object or another enemy should also be able to draw his fire.
- **What I changed** — With Codex, added positional sound cues for drops, impacts, Charger windups, and Banger's fuse and blast. Old Man aims at the sound's position. His projectile can hit another monster, and walls muffle sound and block the shot. Codex verified that he reacted to dropped loot and hit Charger during its windup. [Scoped AI and level changes](https://github.com/alakastrulya/haul-bots/commit/8365101)

### 4. Make the generated rooms easier to escape from

- **Asked** — Make larger rooms with more escape space and reveal one room at a time.
- **What went wrong** — The first generator made rooms 9 units across and allowed dead ends, which left fewer ways to escape a chase.
- **How I noticed** — I asked for bigger rooms and more room to get away from monsters.
- **What I changed** — With Codex, increased the room size to 15 units, added an outer loop and at least two exits per room, and made the camera reveal the room the player enters. Furnishings provide cover, and the pathfinder routes enemies around pits. Codex checked room connectivity and exits across 64 seeds and checked the room reveal in Unity Play Mode. [Scoped AI and level changes](https://github.com/alakastrulya/haul-bots/commit/8365101)

### 5. Fix startup when Unity can't find the collision layers

- **Asked** — Fix the console error requiring the `FacilityWalls` and `FacilityPits` layers.
- **What went wrong** — The AI-assisted implementation stopped loading the scene if Unity couldn't find either custom layer.
- **How I noticed** — I reported the Unity console error from `FacilityRun.Start()`.
- **What I changed** — With Codex, added a fallback to Unity's Default layer and tracked generated walls and pits by their colliders. Walls still block sight, while pits block enemy movement. Codex reproduced the missing-layer setup and verified startup and both collision checks in Unity Play Mode. [Scoped AI and level changes](https://github.com/alakastrulya/haul-bots/commit/8365101)

### 6. Grow the facility across an endless run

- **Asked** — Make the first floors easy, then add rooms and enemies as the crew goes deeper. Keep floor and money records and let the crew retry the current floor.
- **What went wrong** — Extraction increased the floor number and changed the seed, but every floor still generated the same size and enemy count. A wipe also left the last floor in the save with no way to distinguish a retry from opening the game later.
- **How I noticed** — When the team changed the design to an endless run, reviewing `FacilityRun` and `FacilityEconomy` showed that extraction advanced the floor number without growing the layout or enemy roster.
- **What I changed** — With Codex, moved floor sizing, enemy counts, unlock order, hull scaling, and combat tuning into [FacilityDifficulty.asset](Assets/Gameplay/FacilityDifficulty.asset). The checkpoint saves the current floor and layout seed. Retry reloads that layout from the truck. Leaving after a wipe resets the active run on the next launch and keeps the deepest floor and highest total money extracted in one run.

| Floor | Rooms | Enemies | Enemy hull | Level overview |
| --- | ---: | ---: | ---: | --- |
| 1 | 4 | 1 | 60 | Truck and three rooms, with one Skull |
| 2 | 4 | 2 | 64 | Introduces Stealer |
| 3 | 6 | 3 | 68 | Introduces Old Man and pits |
| 7 | 12 | 7 | 84 | All five enemy types can spawn |
| 19 | 42 | 19 | 132 | Largest layout with continued enemy scaling |

**Checked** — Codex used an isolated Unity profile to verify the opening Skull, room connectivity and difficulty from floor 1 through 40, same-seed resume and retry, and the reset after a crew wipe. The deepest floor and extracted-money records survived the reset.

### 7. Give each enemy its own Stats asset

- **Asked** — Follow the Assignment 11 data-assets guide and move each enemy's speed, damage, hull, and ranges into a ScriptableObject.
- **What went wrong** — The previous version put most enemy tuning in the shared facility difficulty asset. That made the individual enemy values harder to find, and hitbox, navigation, and projectile values still lived in code.
- **How I noticed** — The assignment called for enemy Stats assets, so I compared it with where Enemy AI got its values.
- **What I changed** — With Codex, set up [EnemyStats.cs](Assets/Gameplay/EnemyStats.cs) and one asset per enemy. The scene binds each enemy's art to its Stats asset. The loader still applies floor scaling to the asset's base hull and chase speed, and each spawned enemy tracks its current hull separately.
- **Checked** — Unity Play Mode spawned all five types with their assigned assets. Editing the Skull asset changed its hull and chase speed on floor 5, with the floor bonuses still applied.

### 8. Expose floor generation tuning and document progression

- **Asked** — Put level generation numbers in data assets and show difficulty growth across at least three floors.
- **What I changed** — With Codex, added the enemy growth rate, explicit unlock floors, deterministic seed step, and pit interval to Facility Difficulty. Preserved the existing progression and documented the opening floors in the [balance table and level overview](Docs/LEVEL_BALANCE.md).
- **Checked** — Ran generator checks for floors 1–40 and verified that changing the asset settings affected the generated output.

### 9. Solo shift
- Changed logic in solo shift, in solo shift u can see only items that isn't heavy so player is able to grab them
- Added logic that every player has parallel shift

### 10. Light the generated rooms with URP 2D

- **Asked** — Use Nurtas’s room tileset in the generator and add 2D lighting.
- **What changed** — Kept the floor, brick, rug, and furniture sprites that Nurtas integrated in [PR #19](https://github.com/alakastrulya/haul-bots/pull/19). Generated room sprites now use URP’s lit sprite material. The crew lamp is a warm Light2D spotlight that follows the viewed crew member and shortens when its center ray hits a wall. The scene’s global Light2D provides ambient light, and the room masks still limit the view to the active room.

### 11. COOP Room
- Fixed bugs with co-op rooms, before that players go in parallel shift, everything was parallel for them
- All stuffs now is common

### 12. Change stats
- Stealer is too fast, that's really hard to bring something from his, made slower
- Old man couldnt land any damage, when u are fast, changed cooldown and bullet speed

## Abissaliyeva Aruzhan — UI/HUD, shop and economy
Team notes for review. Codex helped implement the initial HUD, economy, and shop on the gameplay branch. The scoped commit restores that work with its original author attribution.

### 1. Keep the minimap consistent with room visibility

- **Asked** — Add HUD cards for the cargo goal, hull, controls, and a facility map.
- **What went wrong** — The first HUD was a small status box with cargo count and hull. It had no map for finding the route back to the truck.
- **How we noticed** — The HUD was missing the navigation card shown in the reference, while adjacent rooms were already hidden by the camera.
- **What we changed** — Added separate quota and map cards. The map records visited rooms, highlights the current room and truck, and shows doorway stubs toward unexplored rooms. The quota card shows banked value, the target, and the value of carried loot. [Scoped feature commit](https://github.com/alakastrulya/haul-bots/commit/120d865)

### 2. Move the shop between floors

- **Asked** — Add priced loot, a level quota, extraction payouts, and a shop.
- **What went wrong** — The first version let players shop from the truck during the active floor.
- **How we noticed** — The user pointed out that the shop should open after the level ends.
- **What we changed** — Successful extraction credits the banked loot to the crew wallet and opens the shop. Purchases apply on the next floor. Reinforced hull and motor upgrades persist, while the speed boost and six-shot blaster kit are floor-specific. The economy also rejects repeat purchases and prevents a second payout for the same extraction.
- **Checked** — Codex exercised the purchase gate, payout, next-floor loadout, boost consumption, and blaster damage in Unity Play Mode in a temporary project. [Scoped feature commit](https://github.com/alakastrulya/haul-bots/commit/120d865)

### 3. Lower the first-floor quota

- **Asked** — Make the early quota easier.
- **What went wrong** — The original formula started at 60% of the loot value generated for the floor.
- **How we noticed** — The user asked to lower the quota.
- **What we changed** — The current formula starts at 20% of available loot value and rises to 85% by floor 7. It rounds the target up to the next $50 and caps it at the total available loot value. [Scoped feature commit](https://github.com/alakastrulya/haul-bots/commit/120d865)

### 4. Separate this work from Enemy AI and LevelLoader

- **Asked** — Put the HUD, economy, and shop on their own branch.
- **What went wrong** — The first merge combined these systems with the enemy and level work, which made the individual contributions hard to review.
- **How we noticed** — Reviewing the exam brief and the branch diff showed that two assigned areas were in the same merge.
- **What we changed** — Reverted the combined merge with a regular commit, restored the enemy and level changes separately, then restored the HUD, economy, and shop on their own branch. [Revert](https://github.com/alakastrulya/haul-bots/commit/5a250f1) · [Enemy and level changes](https://github.com/alakastrulya/haul-bots/commit/8365101) · [Scoped feature commit](https://github.com/alakastrulya/haul-bots/commit/120d865)


### 5. Show victory and defeat screens

- **Asked** — Add victory and defeat screens with a «В меню» button that loads `SampleScene`.
- **Before** — Successful extraction opened the shop immediately. A crew wipe showed a retry prompt. Neither flow had a button to return to the menu.
- **What changed** — The «Победа» screen shows the completed floor, collected loot, and quota. From there, the crew can open the shop or return to the menu. The «Поражение» screen appears when the entire crew goes down, shows the best floor and money record, and offers a same-floor retry or a return to the menu. Mobile gameplay controls are hidden on both screens. [HUD](Assets/Gameplay/FacilityHud.cs) · [Scene transitions](Assets/Gameplay/FacilityRun.cs)
- **Checked** — An isolated Unity Play Mode check exercised both return-to-menu actions, verified that successful extraction saved progress to the next floor, and confirmed that defeat retry reopened the same floor. Visual layout was not checked on a device.

### 6. Move the HUD and shop to Unity Canvas

- **Asked** — Build the HUD and shop with Unity uGUI (Canvas).
- **Before** — The facility drew the quota card, minimap, shop, and outcome screens through `OnGUI`.
- **What changed** — The facility builds a screen-space Canvas when the scene loads, then updates its text, meters, and minimap as the run progresses. uGUI buttons use the scene's existing Input System event module for extraction, purchases, retry, and menu navigation. The layout uses the screen's safe area. [Facility HUD](Assets/Gameplay/FacilityHud.cs)
- **Checked** — A Unity Play Mode test checked the minimap's initial room visibility and sent pointer clicks through the Canvas raycaster. It verified the extraction quota gate, victory screen, a shop purchase, next-floor continuation, defeat retry, and return to `SampleScene`.

### 7. Enlarge the mobile HUD and add a pause menu

- **Asked** — Make the HUD readable on phones, enlarge the shop and result windows, and add a pause menu with a way back to the lobby.
- **What changed** — Touch layouts use screen DPI to size the HUD and reserve space for the room view and mobile controls. Dialogs cover 86% of the safe area in both dimensions. Extract, boost, and fire use larger buttons. Keyboard hints are hidden when a touchscreen is present, and the extraction button appears in the truck room.
- **Pause** — The pause button and Escape open a menu with Resume and Back to Menu. The Android Back handler uses the same Escape input path. The facility freezes gameplay through `Time.timeScale` and restores the previous value on resume or exit.
- **Checked** — Unity Play Mode with a simulated touchscreen verified the extraction button's visibility and quota gate, the dialog size, pause, resume, and return to the lobby. Android Back still needs a physical-device check.

### 8. Changed size
- In different devices text was really small, I have changed it

### Changes in teammates’ files

- **Amanova Gulnura — [PlayerGrab.cs](Assets/PlayerModule/Scripts/PlayerGrab.cs).** Grab input is ignored while paused. The behavior change is an early return in `Update()`. Line-ending changes account for the rest of the file diff. [PR #32](https://github.com/alakastrulya/haul-bots/pull/32)

### 9. Coop Room
- UI is common, and changes every time for everyone

### 10. Show remaining blaster ammo on the mobile HUD

- **Asked** — Restore the ammo count on phones after PR #55 changed the touch Fire control to a crosshair.
- **What changed** — Added a localized ammo counter to the quota card. The Fire action and counter appear with the blaster kit. On desktop the Fire button still shows the shortcut and remaining rounds. [Facility HUD](Assets/Gameplay/FacilityHud.cs) · [Touch icon in PR #55](https://github.com/alakastrulya/haul-bots/pull/55)

## Abubakirov Nurtas — art, sound, voice/pings, testing

Tools — Codex for implementation, asset integration, and testing. ImageGen for room props.

### Changes in teammates’ files

- **Abissaliyeva Aruzhan — [FacilityHud.cs](Assets/Gameplay/FacilityHud.cs).** I added space below the minimap for the crew pings and adjusted the HUD bounds so the buttons follow the map across screen sizes. [PR #26](https://github.com/alakastrulya/haul-bots/pull/26)
- **Seitkazy Nurym — [FacilityRun.cs](Assets/Gameplay/FacilityRun.cs).** I moved ping initialization into the HUD and initially added a Stealer-only backdrop filter. After review, I baked the transparency into the PNG and removed the runtime filter from the floor-loading code. [PR #26](https://github.com/alakastrulya/haul-bots/pull/26) · [PR #28](https://github.com/alakastrulya/haul-bots/pull/28)

### 1. Use recorded audio and separate the Stealer’s voice cues

- **Asked** — Add footsteps, enemy sounds, loot and quota feedback, menu music, and separate volume controls for effects and background audio.
- **What went wrong** — The first sound effects sounded artificial. The Stealer’s chase cry and laugh overlapped when it grabbed an item.
- **How I noticed** — I listened to the effects in-game and heard both voice cues during the theft.
- **What I changed** — Replaced key effects with recordings and documented their sources. The chase cry now stops when the Stealer takes an item, and the laugh starts half a second later. [PR #18](https://github.com/alakastrulya/haul-bots/pull/18)

### 2. Localize the HUD and supply shop

- **Asked** — Make the game’s interface follow the language selected in settings.
- **What went wrong** — The supply shop mixed English and Russian on the same screen.
- **How I noticed** — With English selected, the return-to-menu button still read «В меню».
- **What I changed** — Connected the HUD, shop, and end-of-floor text to the existing localization system for English, Russian, and Kazakh. [PR #18](https://github.com/alakastrulya/haul-bots/pull/18)

### 3. Give rooms a consistent scale and clearer decoration

- **Asked** — Add about 25 decorative sprites and integrate them into the generated rooms.
- **What went wrong** — Some props looked out of scale or appeared to sit on the walls. During review, one door panel overlapped its opening and a rug could clip into a pit.
- **How I noticed** — I compared the room layouts with the reference and reviewed Unity Play Mode captures from floors 1, 3, 7, and 12.
- **What I changed** — Used 64 pixels per unit for the room artwork, grouped props by room theme, and fixed door and rug placement. [PR #19](https://github.com/alakastrulya/haul-bots/pull/19)

### 4. Place crew pings below the minimap

- **Asked** — Add touch buttons for “Come here”, “Danger”, and “Need help”.
- **What went wrong** — The map covered “Need help” on a 1080×2340 phone layout, and the buttons floated over the room on Tablet Small.
- **How I noticed** — The two layouts showed that the buttons were positioned independently of the map.
- **What I changed** — Moved the buttons into the bottom of the minimap card and removed the “Test ping” prefix in solo mode. Compilation passed. Visibility and tap handling on both device layouts still need Play Mode verification. [PR #26](https://github.com/alakastrulya/haul-bots/pull/26)

### 5. Remove the Stealer’s grey backdrop

- **Asked** — Remove the grey patch visible behind the Stealer.
- **What went wrong** — The original transparency filter left parts of the backdrop baked into the animation sheet visible.
- **How I noticed** — I inspected the 24 frames against a contrasting background.
- **What I changed** — Added a cleanup step for the Stealer sheet that clears the remaining backdrop around the character. [PR #26](https://github.com/alakastrulya/haul-bots/pull/26)

### 6. Make the Google Play draft match the game

- **Asked** — Prepare a store listing draft with screenshots, an icon, a feature graphic, and a public privacy policy.
- **What went wrong** — The first graphics showed a robot that looked different from the in-game character. The listing only mentioned solo play and lacked a public policy link.
- **How I noticed** — I compared the draft with the game and reviewed the submission feedback.
- **What I changed** — Rebuilt the icon and feature graphic using the actual robot sprite, described the online rooms and team pings, and linked the public privacy policy in the English, Russian, and Kazakh listings. Replaced the Unity Play Mode images with four frames from Android test-build recordings showing the lobby, gameplay HUD, and touch controls. [Updated Google Play draft](https://github.com/alakastrulya/haul-bots/blob/main/Docs/Haul-Bots-Google-Play-Draft.pdf) · [Privacy Policy](https://github.com/alakastrulya/haul-bots/blob/main/PRIVACY.md) · [PR #52](https://github.com/alakastrulya/haul-bots/pull/52)
- **Checked** — Recorded floor-one gameplay on a Galaxy S25 Ultra, Galaxy A50, and POCO M3 Pro 5G. The selected gameplay windows averaged 119, 46, and 55 FPS, respectively. The Galaxy A50 dropped below 30 FPS in some one-second intervals, as documented in the report. [Android FPS measurements](https://github.com/alakastrulya/haul-bots/blob/main/Docs/HAUL-BOTS-Android-FPS-Report.pdf)
