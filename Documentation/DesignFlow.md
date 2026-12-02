# 設計流程

以下流程圖呈現遊戲的主要使用流程。

## 開始遊戲前的設定

開始遊戲前，設定流程會確認使用者已完成下列事項：

- 完成 **Space Setup** 並建立 Scene Model
- 授予 **Spatial Data** 權限（請參閱[設定說明](https://developers.meta.com/horizon/documentation/unity/unity-spatial-data-perm/)）

應用程式必須具備上述兩項條件才能運作。因此，使用者完成設定前無法進入下一個場景。

```mermaid
graph TD;
    Lobby-->SpaceSetup;
    SpaceSetup-->Lobby;
    Lobby-->Permission;
    Permission-->Lobby;
```

如果使用者拒絕權限，或尚未建立 Scene Model，系統會顯示提示，讓使用者重新掃描房間並授予權限。

| 找不到場景提示 | 權限提示 |
| :---: | :---: |
| ![重新掃描場景](../Media/NoSceneModel.png '找不到場景提示') | ![權限提示](../Media/PermissionPrompt.png '權限提示') |

## 遊戲流程

下方流程圖呈現使用者完成上述設定後的主要遊戲狀態。首次啟動遊戲時，玩家會先進入教學；之後可以略過教學。遊戲包含多個波次：

1. **Phanto 波次**：玩家使用 Polterblast 3000 噴射 Phanto，同時控制黏液量。
2. **Phantom 波次**：玩家使用兩個控制器將 EctoBlaster 部署在合適的位置，保護綠色水晶。

```mermaid
graph TD;
    Lobby-->Tutorial;
    Lobby-->Game;
    Tutorial-->Game;
    Game-->Phanto/PhantomWave;
    Phanto/PhantomWave-->Phanto/PhantomWave;
    Phanto/PhantomWave-->Win;
    Win-->Game;
    Phanto/PhantomWave-->Lose;
    Lose-->Game;
```

## 開發範例

以下範例場景示範各項 Presence Platform 元件的建議使用方式。

```mermaid
graph TD;
    ContentPlacement;
    MeshCollisions;
    AirNavigation;
    MeshNavigation;
    SceneVisualization;
    SemanticSceneQuery;
    DebugDrawingScene;
    UserInBounds;
    DepthOcclusion;
    HapticsDemo;
```