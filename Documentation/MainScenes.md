# 主要場景

開啟專案後，會看到以下三個主要場景：

## LobbyScene（大廳）

![房間場景](../Media/LobbyScene_1.png '房間場景') ![開始遊戲](../Media/LobbyScene_2.png '開始遊戲')

[LobbyScene.unity](../Assets/Phanto/Scenes/LobbyScene.unity)：此場景包含遊戲介紹、目前的場景網格，以及開始遊戲的選項。玩家可以查看、掃描或變更房間場景。若尚無場景資料，系統會引導玩家進入 **Space Setup**。可選擇：

1. **TutorialScene**：開始教學。
2. **GameScene**：開始遊戲。
3. **Trigger Space Setup**：按下左側扳機，重新啟動 **Space Setup** 並再次掃描環境。

## TutorialScene（教學）

![教學 0](../Media/Tutorial_0.png '教學 0') ![教學 1](../Media/Tutorial_1.png '教學 1') ![教學 2](../Media/Tutorial_2.png '教學 2') ![教學 3](../Media/Tutorial_3.png '教學 3') ![教學 4](../Media/Tutorial_4.png '教學 4') ![教學 5](../Media/Tutorial_5.png '教學 5')

[TutorialScene.unity](../Assets/Phanto/Scenes/TutorialScene.unity)：此場景提供操作方式與遊戲玩法教學，內容包括：

- 使用 Polterblast 3000
- 對抗 Phanto
- 部署 Ecto Blaster
- 射擊 Phantom 並與之互動

首次執行應用程式時必須完成教學。之後，玩家可以重複教學或直接開始遊戲。

## GameScene（遊戲）

![遊戲控制方式](../Media/GameControls.png '控制方式')

![Blaster 遊戲畫面](../Media/GameplayBlaster.gif 'Blaster 遊戲畫面') ![導航遊戲畫面](../Media/GameplayNavigation.gif '導航遊戲畫面')

[GameScene.unity](../Assets/Phanto/Scenes/GameScene.unity)：此場景包含 Phanto、Phantom 等遊戲素材。主要遊戲元件的 Prefab 包括：

- Phanto
- Phantom
- Polterblast 3000
- Ecto Blaster

此場景可獨立執行，也可使用 Oculus Link 執行，或建置並部署至裝置。重新載入場景即可重新開始遊戲。