# Haul Bots

A mobile co-op game about small robots, fragile loot and teamwork. Team **Star Studio**, Game Development Fundamentals (CSS4008), Narxoz University.

**Engine:** Unity **6000.6.4f1** · **Platform:** Android (iOS if a Mac build is available)

## Who owns what

| Member | Part (the system they code) | Main scripts |
|---|---|---|
| Issabayeva Aisha (captain) | Networking, lobby, settings, Android test ads and builds | `Assets/Scripts/Networking/`, `Assets/Editor/HaulBotsBuild.cs` |
| Amanova Gulnura | Player controller, grab/physics, touch controls | `Assets/PlayerModule/Scripts/` |
| Seitkazy Nurym | Monster AI and level generator | `Assets/Gameplay/FacilityEnemy*.cs`, `EnemyStats.cs`, `FacilityLayout.cs`, `FacilityDifficulty.cs`; balance in `Docs/LEVEL_BALANCE.md` |
| Abissaliyeva Aruzhan | UI/HUD, shop and economy | `Assets/Gameplay/FacilityHud.cs` (uGUI HUD, shop, victory and defeat screens), `FacilityEconomy.cs` |
| Abubakirov Nurtas | Art, sound, voice/pings, testing | `Assets/Gameplay/FacilitySound.cs`, `FacilityCrewPing.cs`, room art `Assets/Resources/Art/FacilityProps.png`; `Docs/ROOM_ART.md`, `Docs/audio-sources.md` |

AI notes for every part are in `DECISIONS.md`.

## How to play

Open `Assets/Scenes/SampleScene.unity` and press **Play**. The game runs in landscape only and supports touch and Device Simulator.

- **Internet:** the captain creates a room, friends enter its code. Uses Unity Relay (DTLS); no shared Wi-Fi needed.
- **Solo shift:** starts a shift on this device without a room.
- **A shift:** meet the floor's quota and extract in the truck to win the floor, then shop and start the next one. Floors continue without end and get harder (see `Docs/LEVEL_BALANCE.md`); the best floor and money are saved. If the whole crew goes down, the floor is lost. Both screens offer **Back to menu**.
- A room needs 2–4 ready players. When the captain leaves, the room closes.
- **Online co-op** lets two players grab the same heavy item and carry it to the truck. Deposits count once toward the crew's shared quota. Use crew pings to call for help or warn teammates about danger.

**Settings** (in the lobby): language (қазақша, русский, English), master volume, interface sounds with a test button, 30/60/120 FPS, graphics quality, text size, high contrast and keep-screen-awake. Changes apply at once and are saved on the phone, so they stay in force during the shift. Esc/Back closes the window; reset asks for confirmation.

## How online shifts work

The captain sends a seed so each phone generates the same floor and loot in the same order. [CoopShift.cs](Assets/Scripts/Networking/CoopShift.cs) uses each item's position in that list as its network ID. When two players carry the same item, the phone of the carrier with the lower player ID sends its position and rotation. The other phone follows those updates.

The captain's phone runs monster AI. It represents each remote player with a hidden copy that tracks movement and takes hits. The captain sends damage to the affected player before reviving the copy, so a lethal hit reaches the player's phone.

The project uses Unity Multiplayer Services 2.5.0 with anonymous sign-in. If you move the game to another Unity Cloud project, enable Authentication and Relay in its Unity Dashboard.

## Building

Install **Android Build Support** in Unity Hub.

- **Test APK:** **Haul Bots → Build Android APK (test)** → `Builds/HaulBots-test.apk`.
- **Signed release:** in *Player Settings → Android → Publishing Settings* turn on **Custom Keystore**, pick the keystore and enter its passwords (Unity does not save them). Then **Haul Bots → Build signed release (APK + AAB)** → `Builds/HaulBots.apk` and `Builds/HaulBots.aab`.

The keystore stays **outside** the project folder and is never committed: the repository is public. The build menu refuses a keystore inside the project.

Both build commands apply the Android launcher icons automatically. To inspect them before building, choose **Haul Bots → Apply Android launcher icons** and open **Player Settings → Android → Icon**. The adaptive preview should show the robot over the orange background.

## Release and testing

The team built the Android APK and AAB and tested an online shift with four players. Install the APK directly on a phone. Use the AAB for Google Play.

The [Android FPS report](Docs/HAUL-BOTS-Android-FPS-Report.pdf) covers a separate solo test on three phones. Average frame rates exceeded 30 FPS in all three measured gameplay windows. The Galaxy A50 briefly dropped below 30 FPS.

- [Google Play listing draft](Docs/Haul-Bots-Google-Play-Draft.pdf)
- [Privacy policy](PRIVACY.md)
- [Team decisions and AI notes](DECISIONS.md)

## Android test ads

Unity resolves Google Mobile Ads 11.5.0 and its dependency manager from OpenUPM. Allow package resolution and Android dependency resolution to finish before building. If Android libraries are missing, use **Assets → External Dependency Manager → Android Resolver → Force Resolve**. No separate unitypackage import is needed.

This build uses Google demo IDs only. Ads are disabled in the Editor and outside Android. Before any public release, review consent, audience settings, Data safety, and the store listing for the SDK.

Check on Android with the same starting wallet and a $700 floor payout:

- Main menu shows a test banner below controls. Open settings or join a room and confirm the banner disappears.
- Solo victory → shop directly adds $700. Closing the ad before earning a reward also leaves the original payout.
- Solo victory → watch to completion adds $1,400 total. The shop displays the new balance. Relaunch to check persistence. The loot record still counts $700.
- Without network, the shop remains available. Defeat, a local partner and online rooms have no bonus offer.

## Asset licences

Credits for recorded Foley, ambience and menu music are listed in [Audio recordings](Docs/audio-sources.md).

All art (lobby illustration, crew, enemies, quota items, room props, UI icons) was generated by the team with AI image tools for this project; no third-party asset packs are used. The lobby illustration prompt is in `Docs/lobby-art-prompt.txt`.

| Asset | Source | Licence |
|---|---|---|
| Lobby crew illustration (`Assets/Resources/Art/LobbyCrew.png`) | AI-generated (Codex image generation) | Made for this project |
| Crew, quota item and UI sprites (`Assets/PlayerModule/Art`, `Assets/QuotaItems`, `Assets/Resources/Crew`) | AI-generated | Made for this project |
| Enemy sprite sheets (`Assets/PlayerModule/Art/Enemy`) | AI-generated | Made for this project |
| Font | Unity built-in LegacyRuntime | Unity |
| Banger explosion recording (`Assets/Resources/Audio/BangerExplosion.ogg`) | [Fg2 / Wikimedia Commons](https://commons.wikimedia.org/wiki/File:Explosion-LS100155.ogg) | Public domain |
| Stealer cry (`Assets/Resources/Audio/StealerCry.ogg`) | [the_yura / Crying newborn baby](https://commons.wikimedia.org/wiki/File:Crying_newborn_baby.ogg) | CC0 1.0. Played as a trimmed, faded excerpt. |
| Stealer laugh (`Assets/Resources/Audio/StealerLaugh.ogg`) | [reinsamba / Baby Laugh](https://commons.wikimedia.org/wiki/File:Baby_Laugh.ogg) | [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/). Played as a trimmed, faded excerpt. |
