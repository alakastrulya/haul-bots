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
TODO

## Seitkazy Nurym — monster AI and level generator
TODO

## Abissaliyeva Aruzhan — UI/HUD, shop and economy
TODO

## Abubakirov Nurtas — art, sound, voice/pings, testing
TODO
