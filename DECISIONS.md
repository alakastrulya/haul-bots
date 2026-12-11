# DECISIONS.md

What we asked AI tools for, what they got wrong, and what we changed. Each member keeps their own section and writes their own lines.

Format for every entry: **Asked** → **What went wrong** → **How I noticed** → **What I changed**. Link the commit.

---

## Issabayeva Aisha — networking, lobby, settings, builds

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

### 7. Lobby illustration — `4c973fb`
- **Asked:** Codex image generation for a lobby picture; prompt and reference in `Docs/lobby-art-prompt.txt`.
- TODO (Aisha): what was wrong in the first images and what you changed in the prompt.

### Earlier lobby work (1–2 Dec)
- TODO (Aisha): `d3fbd01` "Fix lobby script compilation error" — what did the generated code get wrong?
- TODO (Aisha): `e7c1963` "fix simulator input" — what did not work in Device Simulator and how you fixed it.
- TODO (Aisha): `49f112c` Relay rooms — anything the agent got wrong about Unity Relay or sign-in.

---

## Amanova Gulnura — player controller, grab/physics, touch controls
Tools: GitHub Copilot CLI (gameplay implementation, physics, prefab integration), ChatGPT (debugging, code explanation, Git workflow and manual corrections), Claude Code (review of teammates' changes to my scripts and the fixes in #13).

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

### Testing and limitations

- Local testing was performed with two players in PlayerTest.
- Movement, grabbing, item rotation and cooperative carrying were tested during development.
- Thirty reusable item prefabs were prepared.
- Mobile touch controls were implemented.
- Full network gameplay synchronisation and physical phone testing were not verified as part of my individual module.
- Development changes were grouped into two implementation commits rather than separate commits for every small feature.
- Fixes in #13: the project compiles in Unity 6000.6.4f1 with no errors; PlayerTest and FacilityTest were tested in Play Mode. Phone test: TODO.

**Pull Requests:** [Player Module — Controls, Physics and Cooperative Carrying #2](https://github.com/alakastrulya/haul-bots/pull/2), [Player module fixes #13](https://github.com/alakastrulya/haul-bots/pull/13)

## Seitkazy Nurym — monster AI and level generator
TODO

## Abissaliyeva Aruzhan — UI/HUD, shop and economy
TODO

## Abubakirov Nurtas — art, sound, voice/pings, testing
TODO
