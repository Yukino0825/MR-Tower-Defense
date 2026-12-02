# 範例場景

以下範例場景展示各項 Presence Platform 元件的建議使用方式，協助開發者快速上手。

## ContentPlacement（內容放置）

![內容放置](../Media/ContentPlacement.gif '內容放置')

[ContentPlacement.unity](../Assets/Phanto/Scenes/Features/ContentPlacement.unity)：使用場景網格放置內容。此範例會將遊戲中的 Blaster 放到房間裡，示範如何利用網格將物件放置在任意位置。

## MeshCollisions（網格碰撞）

![網格碰撞](../Media/MeshCollisions.gif '網格碰撞')

[PhantomCollisions.unity](../Assets/Phanto/Scenes/Features/MeshCollisions.unity)：示範如何使用場景網格進行物理碰撞。Ectoplasma 透過快速碰撞效果在網格表面反彈，呈現逼真的互動。

## AirNavigation（空中導航）

![空中導航](../Media/AirNavigation.gif '空中導航')

[AirNavigation.unity](../Assets/Phanto/Scenes/Features/AirNavigation.unity)：示範如何將掃描出的網格作為感測資訊，讓 Phanto 在空間中飛行導航。

## MeshNavigation（網格導航）

![網格導航](../Media/MeshNavigation.gif '網格導航')

[MeshNavigation.unity](../Assets/Phanto/Scenes/Features/MeshNavigation.unity)：示範如何使用場景網格進行地面導航，也展示加入家具邊界框資訊前後的差異。家具資訊可透過手動擷取房間元素取得。

## SceneVisualization（場景視覺化）

![場景視覺化](../Media/SceneVisualization.gif '場景視覺化')

[SceneVisualization.unity](../Assets/Phanto/Scenes/Features/SceneVisualization.unity)：除錯場景，可顯示場景網格及家具邊界框（若有資料）。

## SemanticSceneQuery（語意場景查詢）

![語意場景查詢](../Media/SemanticSceneQuery.gif '語意場景查詢')

[SemanticSceneQuery.unity](../Assets/Phanto/Scenes/Features/SemanticSceneQuery.unity)：示範如何使用自動辨識的家具資訊。Phantom 會利用 Scene Mesh 生成、鎖定目標、移動並攻擊水晶。Phantom 的思考氣泡呈現其路徑規劃過程，並展示如何利用辨識出的家具資訊規劃進階路徑。

## DebugDrawingScene（除錯繪圖）

![除錯場景](../Media/DebugDrawScene.gif '除錯場景')

[DebugDrawingScene.unity](../Assets/Phanto/Scenes/Features/DebugDrawingScene.unity)：展示開發者除錯工具的除錯場景。

## UserInBounds（使用者是否位於場景範圍內）

![使用者位置範圍](../Media/UserInBounds.gif '使用者位置範圍')

[UserInBounds.unity](../Assets/Phanto/Scenes/Features/UserInBounds.unity)：示範使用者離開場景範圍時的處理方式。使用者離開範圍後，系統會顯示通知並提供重新掃描空間的選項。[InsideSceneChecker.cs](../Assets/Phanto/Samples/Scripts/InsideSceneChecker.cs) 會掛載在相機 Prefab 上，並在使用者頭部或手部進入或離開範圍時通知應用程式。

## DepthOcclusion（深度遮蔽）

![深度遮蔽](../Media/DepthOcclusions.gif '深度遮蔽')

[DepthOcclusion.unity](../Assets/Phanto/Scenes/Features/DepthOcclusion.unity)：示範如何使用 [Depth API](https://developers.meta.com/horizon/documentation/unity/unity-depthapi-overview/) 實作動態遮蔽。此 API 使用即時深度估算進行遮蔽。為降低效能影響，遊戲中的不同元素分別採用柔和或清晰的遮蔽方式。詳情與 SDK 請參閱 [Depth API 開放原始碼儲存庫](https://github.com/oculus-samples/Unity-DepthAPI)。

## HapticsDemo（觸覺回饋示範）

![觸覺回饋示範](../Media/HapticsDemo.gif '觸覺回饋示範')

[HapticsDemo.unity](../Assets/Phanto/Scenes/Features/HapticsDemo.unity)：示範觸覺回饋如何隨控制器互動及虛擬物件動態調整。Phanto 會漂浮在房間中央；使用者觸碰 Phanto 時會觸發同步的音效與觸覺回饋。扣下右側控制器扳機可增加效果強度，移動搖桿則可調整頻率。

本專案的觸覺素材使用 [Haptics Studio](https://developers.meta.com/horizon/documentation/unity/haptics-studio/) 設計，並依照[觸覺設計指南](https://developers.meta.com/horizon/design/haptics-overview/)整合 [Haptics SDK for Unity](https://developers.meta.com/horizon/documentation/unity/unity-haptics-sdk/)。

若要進一步了解 Haptics SDK for Unity，以及如何動態調整觸覺回饋，請參考示範場景的 [HapticsDemoController.cs](../Assets/Phanto/Samples/Scripts/HapticsDemoController.cs)，或主遊戲流程中 Polterblast 的 [PolterblastTrigger.cs](../Assets/Phanto/Polterblast/Scripts/PolterblastTrigger.cs)。