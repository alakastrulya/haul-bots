# Haul Bots

A mobile co-op game about small robots, fragile loot and teamwork. Team **Star Studio**, Game Development Fundamentals (CSS4008), Narxoz University.

**Engine:** Unity **6000.6.4f1** · **Platform:** Android (iOS if a Mac build is available)

## Who owns what

| Member | Part (the system they code) | Main scripts |
|---|---|---|
| Issabayeva Aisha (captain) | Networking, lobby, settings, builds | `Assets/Scripts/Networking/`, `Assets/Editor/HaulBotsBuild.cs` |
| Amanova Gulnura | Player controller, grab/physics, touch controls | `Assets/PlayerModule/Scripts/` |
| Seitkazy Nurym | Monster AI and level generator | `Assets/Gameplay/FacilityEnemy*.cs`, `FacilityLayout.cs`, `FacilityRooms.cs` |
| Abissaliyeva Aruzhan | UI/HUD, shop and economy | TODO: fill in after the team agrees who owns `FacilityHud.cs` / `FacilityEconomy.cs` |
| Abubakirov Nurtas | Art, sound, voice/pings, testing | TODO: list the sound/ping scripts |

AI notes for every part are in `DECISIONS.md`.

## How to play

Open `Assets/Scenes/SampleScene.unity` and press **Play**. The menu supports touch, Device Simulator and both screen orientations.

- **Internet:** the captain creates a room, friends enter its code. Uses Unity Relay (DTLS); no shared Wi-Fi needed.
- **Local network:** devices on one Wi-Fi network; enter the captain's IP and the six-digit code (TCP 27777).
- **Solo shift:** starts a shift on this device without a room.
- A room needs 2–4 ready players. When the captain leaves, the room closes. When the captain starts the shift, every device loads the shift scene.

**Settings** (in the lobby): language (қазақша, русский, English), master volume, interface sounds with a test button, 30/60/120 FPS, graphics quality, text size, high contrast and keep-screen-awake. Changes apply at once and are saved on the phone, so they stay in force during the shift. Esc/Back closes the window; reset asks for confirmation.

**Current limit:** the lobby connects the crew, but gameplay is not synchronised yet — after the start each device plays its own shift. Synchronising players, loot and monsters is the next step.

The project uses Unity Multiplayer Services 2.5.0 with anonymous sign-in. If you move the game to another Unity Cloud project, enable Authentication and Relay in its Unity Dashboard.

## Building

Install **Android Build Support** in Unity Hub.

- **Test APK:** **Haul Bots → Build Android APK (test)** → `Builds/HaulBots-test.apk`.
- **Signed release:** in *Player Settings → Android → Publishing Settings* turn on **Custom Keystore**, pick the keystore and enter its passwords (Unity does not save them). Then **Haul Bots → Build signed release (APK + AAB)** → `Builds/HaulBots.apk` and `Builds/HaulBots.aab`.

The keystore stays **outside** the project folder and is never committed: the repository is public. The build menu refuses a keystore inside the project.

## Asset licences

| Asset | Source | Licence |
|---|---|---|
| Lobby crew illustration (`Assets/Resources/Art/LobbyCrew.png`) | Generated with an AI image tool; prompt in `Docs/lobby-art-prompt.txt` | TODO |
| Crew sprites, quota item sprites (`Assets/PlayerModule/Art`, `Assets/QuotaItems`) | TODO: drawn by / generated with … | TODO |
| Enemy sprite sheets (`Assets/PlayerModule/Art/Enemy`) | TODO | TODO |
| Fonts | Unity built-in LegacyRuntime | Unity |
| Music and sound effects | TODO | TODO |
