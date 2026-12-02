![混合實境霓虹塔防激戰](./Media/MRTowerDefenseCover.png '混合實境霓虹塔防激戰')

# Project Phanto — 混合實境塔防

Project Phanto 是一款為 Meta Quest 打造的房間尺度混合實境波次防守遊戲。玩家使用 Polterblast 3000 擊退 Phanto，接著在掃描出的房間中部署 EctoBlaster，保護水晶免受 Phantom 攻擊。

遊戲運用 Meta Presence Platform，包含 Scene API 與 Scene Model 資料，支援依據實際房間環境進行遊戲。此儲存庫也包含多個功能範例場景，例如網格導航、深度遮蔽、語意場景查詢與觸覺回饋。

## 專案介紹

遊戲在 Phanto 波次與 Phantom 波次之間交替。Phantom 波次期間，玩家使用控制器部署 EctoBlaster，保護水晶。若要體驗依據房間環境運作的玩法，必須先完成房間掃描並授予空間資料權限。

## 在 Unity 中執行

1. 使用 **Unity 6000.6.5f1** 開啟專案。
2. 開啟 `Assets/Phanto/Scenes/LobbyScene.unity`。
3. 依照提示完成 **Space Setup**，並授予 **Spatial Data** 權限。房間掃描與此權限是房間環境玩法的必要條件。
4. 選擇下列其中一種方式執行：
    - **Meta Quest 頭戴裝置**：建置並部署遊戲至裝置後執行。
    - **Oculus Link**（僅限 Windows）：從頭戴裝置啟動 Oculus Link，在 `SceneDataLoaderSettings.asset` 將 **Scene Data Source** 設為 **Scene Api**，接著在 Unity 按下 **Play**。房間掃描須從頭戴裝置啟動。
    - **Static Mesh**：將 **Scene Data Source** 設為 **Static Mesh Data**，即可在沒有即時 Scene Model 資料的情況下進行開發。

## 相依項目

本專案使用下列外掛與軟體：

- [Unity](https://unity.com/download) 6 或更新版本
- [Meta XR Interaction SDK](https://developers.meta.com/horizon/downloads/package/meta-xr-interaction-sdk-ovr-integration/)
- [Meta MR Utility Kit](https://developers.meta.com/horizon/documentation/unity/unity-mr-utility-kit-overview/)
- [Meta Core SDK](https://developers.meta.com/horizon/documentation/unity/unity-core-sdk/)
- [Meta Audio SDK](https://developers.meta.com/horizon/documentation/unity/meta-xr-audio-sdk-unity/)
- [Meta XR Simulator](https://developers.meta.com/horizon/documentation/unity/xrsim-intro/)
- [Haptics Studio](https://developers.meta.com/horizon/documentation/unity/haptics-studio/)
- [Haptics SDK for Unity](https://developers.meta.com/horizon/documentation/unity/unity-haptics-sdk/)
- [XRGizmos](https://github.com/darktable/XRGizmos.git)
- [Graphy](https://github.com/Tayx94/graphy.git)

若要在 Unity 中測試本專案，還需要：

- [Meta Quest App](https://www.meta.com/quest/setup/)
- Mac 或 Windows 電腦

## 取得程式碼

複製前請先安裝 Git LFS，並執行：

```sh
git lfs install
```

接著按上方的「Code」按鈕複製此儲存庫，或執行以下指令：

```sh
git clone https://github.com/115-1-ARVRMR/group-02-mr-tower-defense.git
```

## 文件

更多資訊請參閱：

- [健康與安全指南](./Documentation/HealthAndSafetyGuidelines.md)
- [設計流程](./Documentation/DesignFlow.md)
- [裝置相容性](#device-compatibility)
- [主要場景](./Documentation/MainScenes.md)
- [範例場景](./Documentation/ExampleScenes.md)
- [主要元件](./Documentation/KeyComponents.md)
- [Sprint 看板](./Documentation/SprintBoard.md)

<a id="device-compatibility"></a>
## 裝置相容性

| 裝置 | Scene API | 彩色透視 | 高解析度彩色透視 | Scene Mesh（場景網格） | 觸覺回饋<sup>[1](#HapticsQuality)</sup> |
| :--- | :---: | :---: | :---: | :---: | :---: |
| Quest 3 | ✔️ | ✔️ | ✔️ | ✔️ | ✔️ |
| Quest Pro | ✔️ | ✔️ | ❌ | ❌ | ✔️ |
| Quest 2 | ✔️ | ❌ | ❌ | ❌ | ✔️ |

<a name="HapticsQuality">1</a>：相較於 Quest 2，Quest Pro 與 Quest 3 控制器的觸覺回饋能力大幅提升。Quest Pro 與 Quest 3 採用 TruTouch 觸覺技術，讓應用程式能提供更豐富的沉浸體驗。詳情請參閱[觸覺設計指南](https://developers.meta.com/horizon/design/haptics-overview/#meta-quest-platform-and-haptic-hardware-considerations)。

## 授權條款

本程式庫同時提供作為混合實境專案的參考範例與開發範本。

Phanto 的大部分內容採用 [MIT License](./LICENSE.txt) 授權；Text Mesh Pro 的檔案則依其[各自的授權條款](https://unity.com/legal/licenses/unity-companion-license)使用。

### 相依項目的授權

[XRGizmos](https://github.com/darktable/XRGizmos.git) 來源為 https://github.com/darktable/XRGizmos.git，其授權條款請見[此處](https://github.com/darktable/XRGizmos/blob/main/LICENSE.txt)。

[Graphy](https://github.com/Tayx94/graphy.git) 來源為 https://github.com/Tayx94/graphy.git，其授權條款請見[此處](https://github.com/Tayx94/graphy/blob/master/LICENSE)。

## 貢獻方式

如何參與貢獻，請參閱 [CONTRIBUTING](./CONTRIBUTING.md) 文件。

## AI 程式開發代理工具

此儲存庫已設定 AI 程式開發代理工具。`AGENTS.md`、`.vscode/extensions.json`、`.mcp.json`、`.cursor/rules/` 與部分用戶端專屬設定檔，會自動提供 **Meta Horizon** VS Code／Cursor 擴充功能、`hzdb` MCP 伺服器及 Meta Quest 技能組。

完整工具鏈（包含 Unity 技能及各用戶端的安裝說明）：<https://github.com/meta-quest/agentic-tools>