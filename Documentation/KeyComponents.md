# 主要元件

本遊戲示範場景網格功能與新版 Scene API 的建議使用方式。

## 場景網格

[場景網格](https://developers.meta.com/horizon/documentation/unity/scene-best-practices/#using-the-scene-mesh)是低精細度但涵蓋範圍廣的場景資料，用來界定房間中的可通行空間與被佔用空間。它會在 Space Setup 期間自動建立，並可透過 Scene API 查詢。

在本專案中，透過 **OVRSceneManager** 存取場景網格。每個範例場景都會建立 **OVRSceneManager** 元件，自動載入網格以及 Space Setup 時擷取的房間元素。場景網格以標準 Unity 網格表示，可包含碰撞器並回應射線投射。本專案將場景網格指定至 **GlobalMesh** Layer Mask。

若要進一步了解場景網格，請參閱 [Meta Quest 開發者入口網站](https://developers.meta.com/horizon/design/haptics-overview/#meta-quest-platform-and-haptic-hardware-considerations)。

## Ectofluid（幽靈黏液）

![黏液動畫](../Media/Goo.gif '黏液')

Ectofluid 是 Phanto 和 Phantom 產生的幽靈黏液。請小心：房間裡的黏液覆蓋範圍過大時，遊戲就會失敗。

此元件示範如何將虛擬內容放置在場景網格所表示的實際環境中。內容可附著在房間重建出的任意位置，並依據實際空間調整。

## Polterblast 3000

![Polterblast 示意圖](../Media/Hose.png '軟管')

此元件使用場景網格處理物理碰撞，讓液體碰撞網格並產生飛濺效果。為了讓體驗更逼真，建議使用快速碰撞的粒子。

- 使用 Polterblast 3000 噴射 Ectofluid，清除房間裡的幽靈黏液。
- 按下右側扳機噴射 Ectofluid。

## Phanto 與 Phantom

![Phanto 與 Phantom](../Media/PhantoPhantoms.png 'Phanto 與 Phantom')

注意！Phantom 正在你的房間裡出現。使用 Polterblast 3000（右側扳機）和 Ecto Blaster（左側扳機）擊退牠們。

- Phanto 是可在空中導航的 NPC，會利用場景網格尋找可移動的位置，並在房間中生成虛擬物件（Ectofluid）。
- Phantom 是可在地面移動的小型 NPC，會利用場景網格與房間擷取資料（例如椅子、沙發、桌子和窗戶）導航、跳往目標位置並生成 Ectofluid。

## Ecto Blaster

![Blaster 示意圖](../Media/Blaster.png 'Blaster')

Ecto Blaster 可用來擊退 Phantom。將它部署在房間中後，便會自動鎖定 Phantom 並向牠們發射 Ectofluid。若要部署 Ecto Blaster，請指向房間中的位置並按下左側扳機。此元件示範如何對環境進行追蹤與射線投射，並使用場景網格作為射線投射圖層，讓使用者能在混合實境中放置會依照實際場景互動的虛擬內容。