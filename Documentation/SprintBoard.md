# Sprint 看板：MR 射擊塔防遊戲

> 本規劃只描述後續建議修改，尚未據此修改遊戲程式或場景。☑ 代表專案已有可參考基礎，不代表塔防功能已完成。

> 依據「MR射擊塔防遊戲_A1產品初步目標_組員更新」及 2026-12-02 專案程式碼盤點整理。Sprint 分期是依 A1 第一至第三階段提出的初版建議；文件沒有提供 Sprint 長度、日期或任務負責人，因此此看板不預設這些資訊。

## 如何閱讀狀態

- **🟡 可沿用基礎，尚未符合 A1 驗收**：目前專案找到相關範例或元件，但尚不能視為新遊戲功能完成。
- **⬜ 待開發／待整合**：目前程式碼中未找到符合 A1 需求的實作，或需要串接新遊戲流程。
- **🔵 待實機驗證**：需依 A1 的完成定義，在 Meta Quest 3S 留下可重現步驟、版本、數據或畫面證據。
- **✅ A1 已驗收**：目前沒有項目可依文件證據標為完成。

## 專案進度基線

- 專案目前是 Unity **6000.6.5f1** 的 Phanto／Meta Presence Platform 範例基礎；已有 MR 場景資料載入、Phanto／Phantom 戰鬥流程與多個 Presence Platform 範例。
- 可供新遊戲評估沿用的程式包括 [SceneDataLoader](../Assets/Phanto/Environment/Scripts/SceneDataLoader.cs)、[EctoBlasterSpawner](../Assets/Phanto/EctoBlaster/Scripts/EctoBlasterSpawner.cs)、[EctoBlasterRadar](../Assets/Phanto/EctoBlaster/Scripts/EctoBlasterRadar.cs)、[PhantomManager](../Assets/Phanto/Enemies/Phantom/Scripts/PhantomManager.cs)、[GameplaySettingsManager](../Assets/Phanto/Gameplay/Scripts/GameplaySettingsManager.cs) 與[通用物件池](../Assets/Phanto/Utils/Pools/PoolManager.cs)。
- EctoBlaster 的放置與自動索敵、Phanto 的噴射攻擊、既有波次及水晶邏輯，和 A1 的基地、玩家槍械、可付費建造砲台及基地生命需求並不完全相同。請先確認可重用範圍，再以 A1 驗收條件判定完成。
- 目前未找到 A1 專用的 `EconomyManager`、`BaseHealth` 或升級系統實作。程式檔存在本身不代表已通過 A1 或 Quest 3S 實機驗收。

## 建議開發順序

以下順序以「先打通最小戰鬥循環，再加入經濟與防線，最後做成長及效能驗收」安排。使用者已刪除「據點放置」功能，因此不開發據點放置預覽、地面確認、位置驗證或重設；仍保留文件原有的固定防守目標、生命值與失敗判定。MR 空間辨識 Spike 不再是此遊戲循環的前置工作。

### 第 0 步：確認目標場景與裝置基線

選定新塔防玩法使用的場景，確認 Quest 3S 可啟動 Passthrough、控制器輸入和敵人場景；固定防守目標先由場景預置，不要求玩家在 MR 中放置。記錄 Unity／SDK 版本與裝置。

- ☑ 已有 Lobby／Game 場景、Scene API 載入與 MR 範例。`r`n- ☑ 已確認 Quest 3S 實機啟動，場景為 MR。`r`n- ☑ 不修改現有場景；不做玩家放置據點功能。`r`n- ☐ 塔防專用場景與固定防守目標尚未建立。

### 第 1 步：玩家射擊與敵人受傷／死亡（A1-01）

建立塔防用射擊命中流程，接上控制器瞄準、扳機輸入、射速限制及敵人傷害。先用單一測試敵人完成命中只扣一次血、死亡後清理／回收的流程。

- ☑ 有 `PolterblastTrigger` 控制器扳機與傷害處理可參考。`r`n- ☐ 塔防準心、射速限制、命中與彈體回收尚未完成。

### 第 2 步：固定防守目標生命與失敗狀態（A1-06 子項）

加入場景固定的防守目標與生命值；敵人抵達攻擊範圍後依冷卻造成傷害，生命歸零只觸發一次失敗狀態。此步不包含據點放置。

### 第 3 步：敵人生成、移動與最小波次（A1-06、FLOW-01）

以固定路徑／現有可用導航先完成敵人生成、前往固定防守目標、抵達後攻擊。接上開始波次、存活敵人計數、清空判斷及下一波／失敗切換；以五種起點和障礙配置執行尋路 Spike。

### 第 4 步：經濟系統（A1-03）

建立金額管理、AddMoney／SpendMoney 與餘額事件。接上敵人死亡賞金及波次完成獎勵，確保各自只結算一次、餘額不會低於零。

### 第 5 步：砲台建造與自動索敵（A1-02）

加入可建造位置／節點、建造選單、費用檢查與地基占用，再接入敵人範圍偵測、目標切換及自動攻擊。砲台消費直接使用第 4 步的經濟服務。

### 第 6 步：塔防 HUD 與準備／戰鬥／結算介面（A1-07）

顯示金幣、固定防守目標生命、目前波次、敵人狀態及遊戲階段；提供開始波次、建造操作與勝敗提示。確認 MR 距離可讀且不遮擋主要視野。

### 第 7 步：武器與砲台升級（A1-04）

用 ScriptableObject 或等價資料定義等級、費用與戰鬥數值；接上金額檢查、滿級限制、介面更新和實際攻擊效果。

### 第 8 步：物件池與 Quest 3S 效能驗收（A1-08、SPIKE-03）

先將敵人、子彈和特效接到可重用物件池，檢查重用時狀態有重設；再以文件指定負載連續測試 60 秒，記錄 FPS、CPU Frame Time、GC Alloc、裝置、版本及畫面證據。

## Sprint 1：核心可玩原型

**目標：** 完成「玩家射擊、敵人進攻固定防守目標、目標受損／失敗」的最小遊戲循環。據點由場景預置，不含放置功能。

| ID | 工作項目 | 目前狀態與程式依據 | 完成條件 |
| --- | --- | --- | --- |
| A1-05（範圍已調整） | MR 空間辨識與據點放置 | 已依使用者指示刪除據點放置；不列入本產品開發。場景仍可沿用 MR Passthrough 作為遊戲背景。 | 無據點放置驗收項目。Quest 3S 啟動與 Passthrough 僅作裝置／場景基線確認。 |
| A1-01 | 玩家基礎射擊系統（高） | 🟡 [PolterblastTrigger](../Assets/Phanto/Polterblast/Scripts/PolterblastTrigger.cs) 有控制器觸發與傷害流程，但現有玩法是持續噴射，不等於 A1 定義的準心射擊、射速與彈體回收。 | 控制器瞄準與準心一致；射速符合設定；一次命中只扣一次血；彈體或命中效果可回收。 |
| A1-06 | 敵人生成、移動與據點生命（高） | 🟡 [PhantomManager](../Assets/Phanto/Enemies/Phantom/Scripts/PhantomManager.cs)、[PhantomBehaviour](../Assets/Phanto/Enemies/Phantom/Scripts/PhantomBehaviour.cs) 與水晶元件已有生成、導航及生命相關基礎；仍需整合 A1 據點攻擊與失敗條件。 | 敵人數量與間隔符合波次設定；抵達據點攻擊範圍並扣血；據點歸零只觸發一次失敗結算。 |
| SPIKE-01（移出範圍） | MR 地面辨識與放置驗證 | 因據點放置已刪除，不再是本玩法的必要 Spike。 | 不列為開發阻塞；若日後恢復 MR 放置需求再重新排入。 |
| SPIKE-02 | 敵人尋路方案 | 🔵 專案已有導航相關程式，但尚無 A1 所需的五種起點與障礙配置驗證紀錄。 | 測試五種起點；敵人能抵達據點範圍，且不穿越已納入導航資料的障礙；保存失敗案例。 |

## Sprint 2：波次、防線與經濟循環

**目標：** 玩家能在波次間建造防線，並透過擊殺和守波取得資源。

| ID | 工作項目 | 目前狀態與程式依據 | 完成條件 |
| --- | --- | --- | --- |
| A1-02 | 砲台建造與自動索敵（高） | 🟡 [EctoBlasterSpawner](../Assets/Phanto/EctoBlaster/Scripts/EctoBlasterSpawner.cs) 和 [EctoBlasterRadar](../Assets/Phanto/EctoBlaster/Scripts/EctoBlasterRadar.cs) 可作放置／索敵參考；A1 的建造點、金額檢查、地基占用及多砲台仍待整合。 | 空地可建造並正確扣款；金額不足或位置占用時拒絕建造；砲台能攻擊有效目標並在目標離開或死亡後停火／切換。 |
| A1-03 | 經濟系統與波次獎勵（高） | ⬜ 未找到 A1 金幣管理與 `AddMoney`／`SpendMoney` 流程。 | 擊殺與守波獎勵各只發放一次；HUD 餘額即時正確；金額不足不能消費或變成負數。 |
| FLOW-01 | 準備、戰鬥、結算與下一波流程 | 🟡 [GameplaySettingsManager](../Assets/Phanto/Gameplay/Scripts/GameplaySettingsManager.cs) 和 [UIWaveChangeManager](../Assets/Phanto/Gameplay/Scripts/UIWaveChangeManager.cs) 已有波次基礎；需確認並整合 A1 的準備階段、敵人清空、獎勵及勝敗流程。 | 玩家可開始波次；敵人清空後只結算一次並發獎勵；基地歸零即結束；勝利可進入下一波。 |

## Sprint 3：升級、介面與效能

**目標：** 補上長局成長資訊，並確認代表性戰鬥負載能在目標裝置穩定執行。

| ID | 工作項目 | 目前狀態與程式依據 | 完成條件 |
| --- | --- | --- | --- |
| A1-04 | 玩家武器與砲台升級（中） | ⬜ 未找到 A1 等級資料、升級價格與升級流程。 | 顯示正確等級與費用；不足額或滿級時不能升級；升級數值與實際攻擊效果一致。 |
| A1-07 | 波次進度與遊戲介面（中） | 🟡 [UIStatisticsManager](../Assets/Phanto/Gameplay/Scripts/UIStatisticsManager.cs) 等有舊玩法 UI；A1 所需金幣、基地生命、波次、準備／戰鬥／結算狀態尚待整合。 | 各項資訊即時正確；在 MR 使用距離可辨讀且不遮擋視野；波次與勝敗提示只顯示一次。 |
| A1-08 | 敵人、子彈與特效效能管理（中） | 🟡 專案已有[通用物件池](../Assets/Phanto/Utils/Pools/PoolManager.cs)；A1 物件重設與 Quest 3S 效能數據尚未驗證。 | 代表負載連續運行 60 秒，無持續卡頓或物件累積；記錄 FPS、CPU Frame Time、GC Alloc、裝置與版本。 |
| SPIKE-03 | Quest 3S 效能量測 | 🔵 文件標示待執行，未找到實測結果。 | 比較 Instantiate／Destroy 與 Object Pooling；以文件指定負載測量並保存 Profiler 數據與錄影。 |

## 依賴關係摘要

```text
裝置／場景基線 → A1-01 → 固定目標生命 → A1-06 + FLOW-01
                                           ↓
                                      A1-03 經濟
                                           ↓
                                      A1-02 砲台
                                           ↓
                               A1-07 HUD → A1-04 升級
                                           ↓
                                  A1-08 + SPIKE-03
```

A1-02 需要 A1-03 的金額檢查；A1-04 依賴經濟系統及可運作的武器／砲台；A1-07 應隨各功能逐步接線，最後再完成整體 HUD 驗收。A1-08 與 SPIKE-03 在核心玩法整合後，以代表性負載量測。A1-05／SPIKE-01 因需求刪除，不阻塞其他工作。

## Sprint Review／完成定義

每項工作完成前，請依 A1 文件的 DoD 留下：

- 可重現的操作步驟，以及程式／功能互相檢視的結果。
- 整合後重新執行的驗收結果，確認核心流程沒有退化。
- MR 項目的 Quest 3S 實機結果；無法實測時記錄原因及後續安排。
- Unity／SDK 版本、測試裝置、量測數據、畫面證據與已知問題。

**目前看板沒有項目標為「✅ A1 已驗收」**：A1 文件中的 Spike 1–3 都待實測，現有程式只作為可重用基礎的盤點依據。
