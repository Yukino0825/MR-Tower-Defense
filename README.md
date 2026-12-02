![混合實境霓虹塔防激戰](./Media/MRTowerDefenseCover.png '混合實境霓虹塔防激戰')

# Project Phanto — Mixed Reality Tower Defense

Project Phanto is a room-scale mixed reality wave-defense game for Meta Quest. Players use the Polterblast 3000 to drive Phanto away, then place EctoBlasters around their scanned room to protect a crystal from incoming Phantoms.

The game uses the Meta Presence Platform, including Scene API and Scene Model data for room-aware gameplay. The repository also includes example scenes for features such as mesh navigation, depth occlusion, semantic scene queries, and haptics.

## Project Description

Gameplay alternates between Phanto and Phantom waves. During Phantom waves, players position EctoBlasters with their controllers and defend the crystal. The room scan and spatial data permission are required for the room-aware experience.

## How to Run the Project in Unity

1. Open the project with **Unity 6000.6.5f1**.
2. Open `Assets/Phanto/Scenes/LobbyScene.unity`.
3. Complete **Space Setup** and grant **Spatial Data** permission when prompted. The room scan and permission are required for room-aware gameplay.
4. Run the experience using one of these options:
    - **Meta Quest headset**: Build, deploy, and run the game on your device.
    - **Oculus Link** (Windows only): Start Oculus Link from the headset, select **Scene Api** as the **Scene Data Source** in `SceneDataLoaderSettings.asset`, then press **Play** in Unity. Start a room scan from the headset.
    - **Static Mesh**: Select **Static Mesh Data** as the **Scene Data Source** to develop without live Scene Model data.

## Dependencies

This project uses the following plugins and software:

- [Unity](https://unity.com/download) 6 or higher
- [Meta XR Interaction SDK](https://developers.meta.com/horizon/downloads/package/meta-xr-interaction-sdk-ovr-integration/)
- [Meta MR Utility Kit](https://developers.meta.com/horizon/documentation/unity/unity-mr-utility-kit-overview/)
- [Meta Core SDK](https://developers.meta.com/horizon/documentation/unity/unity-core-sdk/)
- [Meta Audio SDK](https://developers.meta.com/horizon/documentation/unity/meta-xr-audio-sdk-unity/)
- [Meta XR Simulator](https://developers.meta.com/horizon/documentation/unity/xrsim-intro/)
- [Haptics Studio](https://developers.meta.com/horizon/documentation/unity/haptics-studio/)
- [Haptics SDK for Unity](https://developers.meta.com/horizon/documentation/unity/unity-haptics-sdk/)
- [XRGizmos](https://github.com/darktable/XRGizmos.git)
- [Graphy](https://github.com/Tayx94/graphy.git)

To test this project within Unity, you need:

- [The Meta Quest App](https://www.meta.com/quest/setup/)
- Mac or Windows

## Getting the Code

First, ensure you have Git LFS installed by running:

```sh
git lfs install
```

Then, clone this repository using the "Code" button above or this command:

```sh
git clone https://github.com/115-1-ARVRMR/group-02-mr-tower-defense.git
```

## Documentation

More information is available in the sections below:

- [Health & Safety Guidelines](./Documentation/HealthAndSafetyGuidelines.md)
- [Design Flow](./Documentation/DesignFlow.md)
- [Device Compatibility](#device-compatibility)
- [Key Components](./Documentation/KeyComponents.md)
- [Main Scenes](./Documentation/MainScenes.md)
- [Example Scenes](./Documentation/ExampleScenes.md)

## Device Compatibility

| Device    | Scene API | Color Passthrough | High res color | Scene Mesh | Haptics<sup>[1](#HapticsQuality)</sup> |
| :-------- | :-------: | :---------------: | :------------: | :--------: | :------------------------------------: |
| Quest 3   |    ✔️     |        ✔️         |       ✔️       |     ✔️     |                   ✔️                   |
| Quest Pro |    ✔️     |        ✔️         |       ❌       |     ❌     |                   ✔️                   |
| Quest 2   |    ✔️     |        ❌         |       ❌       |     ❌     |                   ✔️                   |

<a name="HapticsQuality">1</a>: There have been significant improvements in the haptics capability of Quest Pro and Quest 3 controllers over Quest 2: Quest Pro and Quest 3 introduce TruTouch haptics, enabling a new level of immersion in your applications. For more information, visit our [Haptic Design Guidelines](https://developers.meta.com/horizon/design/haptics-overview/#meta-quest-platform-and-haptic-hardware-considerations).

## License

This codebase is available as both a reference and a template for mixed reality projects.

Most of Phanto is licensed under the [MIT License](./LICENSE.txt); however, files from [Text Mesh Pro](https://unity.com/legal/licenses/unity-companion-license) are licensed under their respective terms.

### Dependencies Licenses

[XRGizmos](https://github.com/darktable/XRGizmos.git) is sourced from https://github.com/darktable/XRGizmos.git. The License for XRGizmos can be found [here](https://github.com/darktable/XRGizmos/blob/main/LICENSE.txt).

[Graphy](https://github.com/Tayx94/graphy.git) is sourced from https://github.com/Tayx94/graphy.git. The License for Graphy can be found [here](https://github.com/Tayx94/graphy/blob/master/LICENSE).

## Contribution

See the [CONTRIBUTING](./CONTRIBUTING.md) file for information on how to contribute.

## AI coding agents

This repo is wired up for AI coding agents — `AGENTS.md`, `.vscode/extensions.json`, `.mcp.json`, `.cursor/rules/`, and a few client-specific dotfiles surface the **Meta Horizon** VS Code/Cursor extension, the `hzdb` MCP server, and the Meta Quest skill set automatically.

Full toolchain (including Unity skills and per-client install instructions): <https://github.com/meta-quest/agentic-tools>
