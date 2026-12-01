# Haul Bots

Unity 6 mobile co-op horror prototype. The concept and responsibility chart are in `Assets/`.

## Aisha's module: lobby

Open `Assets/Scenes/SampleScene.unity` and press Play. The lobby panel appears automatically. One player selects **Create room**; others enter the host's IP address and six-digit code, then select **Join**. The host starts when 2–4 players are ready. `LobbyBootstrap.Lobby.MatchStarted` is the handoff point for the gameplay scene. `LobbyBootstrap.Lobby.Players` contains current participants.

The current connection is direct TCP on port 27777. Devices on the same Wi-Fi can connect with the host's displayed local IP. For internet play, the host needs a reachable address and TCP port forwarding; a relay service is still needed for normal mobile networks. This prototype handles lobby membership only. Gameplay state synchronization, player spawning, reconnection, and host migration are not yet implemented.

## Build

The project uses Unity `6000.6.4f1`. Install Android Build Support in Unity Hub, then choose **Haul Bots → Build Android APK**. Output goes to `Builds/HaulBots.apk`. For automation, use Unity's `-batchmode -quit -executeMethod HaulBots.Editor.HaulBotsBuild.BuildAndroid`. The initial scene is in Build Settings. Do not commit generated `Library`, `Temp`, or `Builds` folders.
