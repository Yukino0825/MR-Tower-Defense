<div align="center">

# MR Tower Defense

### 混合實境射擊塔防遊戲

<p>
  <img src="./Media/MRTowerDefenseCover.png" alt="MR Tower Defense 專案封面" width="720">
</p>

![Unity](https://img.shields.io/badge/Unity-6000.6.5f1-black?logo=unity)
![CSharp](https://img.shields.io/badge/C%23-遊戲開發-239120?logo=csharp)
![Platform](https://img.shields.io/badge/Platform-Meta%20Quest%203S-0467DF?logo=meta)
![Mixed Reality](https://img.shields.io/badge/Experience-Mixed%20Reality-6A5ACD)
![Version](https://img.shields.io/badge/Version-1.0.0-555)
![Android Version Code](https://img.shields.io/badge/Android%20Version%20Code-7-555)

[取得候選版本 v1.0.0-rc.2](https://github.com/115-1-ARVRMR/group-02-mr-tower-defense/releases/tag/v1.0.0-rc.2) · [瀏覽 GitHub 專案](https://github.com/115-1-ARVRMR/group-02-mr-tower-defense)

> v1.0.0-rc.2 是候選測試版本；正式版 v1.0.0 尚未發布。請至 Releases 確認是否已有 `Group02.apk` 附件。

</div>

## 目錄

- [專案介紹](#專案介紹)
- [遊戲特色](#遊戲特色)
- [遊戲流程](#遊戲流程)
- [遊戲操作方式](#遊戲操作方式)
- [遊戲規則與數值](#遊戲規則與數值)
- [系統架構](#系統架構)
- [技術選型](#技術選型)
- [APK 下載及安裝](#apk-下載及安裝)
- [開發環境與專案啟動](#開發環境與專案啟動)
- [相關開發文件](#相關開發文件)
- [專案目錄結構](#專案目錄結構)
- [遊戲畫面展示](#遊戲畫面展示)
- [開發歷程](#開發歷程)
- [版本紀錄](#版本紀錄)
- [已知問題與後續規劃](#已知問題與後續規劃)
- [開發團隊及致謝](#開發團隊及致謝)

## 專案介紹

MR Tower Defense 是一款以玩家實際房間作為戰場的混合實境射擊塔防遊戲。玩家在房間地面放置水晶據點，以手持武器射擊敵人，並部署自動砲台協助防守，抵禦五波敵人的攻擊。

本專案為 `115-1-ARVRMR` 課程專題，從 Meta Unity-Phanto MR 範例延伸，將房間感知、空間網格與 NavMesh 導航結合塔防玩法，探索混合實境互動與遊戲系統整合。

## 遊戲特色

- **MR 房間掃描與辨識**：讀取 Meta Scene API 房間資料及場景網格，並提供空間初始化狀態提示與重試入口。
- **自由放置水晶據點**：玩家在通過地面、空間定位與安全檢查的位置確認據點。
- **手持射擊**：使用 Polterblast 武器攻擊敵人。
- **自動砲台**：放置 EctoBlaster，由砲台索敵並在有效射程內攻擊。
- **地面與飛行敵人**：包含幽影侵略者（Phantom）及飛行怨靈（Phanto）；地面敵人使用 NavMesh 導航並依空間網格避障。
- **五波攻防**：每波包含準備與戰鬥階段，準備時可購買升級、補充據點 HP 及部署砲台。
- **點數與商店**：擊殺及波次生存可獲得點數，購買武器／砲台升級與據點修復。
- **據點生命值及勝敗判定**：保護水晶撐過五波；據點 HP 歸零即告失敗。
- **結算及排行榜**：保存對局分數、完成波數與據點狀態，顯示本機排行榜。
- **繁體中文介面**：遊戲引導、空間掃描及操作資訊以繁體中文呈現。

## 遊戲流程

```mermaid
flowchart TD
    A[啟動遊戲] --> B[LobbyScene 專案封面]
    B --> C[空間資料權限與房間資料讀取]
    C --> D{空間資料有效且已定位？}
    D -- 否 --> E[依狀態提示授權、掃描或重試]
    E --> C
    D -- 是 --> F[確認房間並前往 TutorialScene]
    F --> G[歡迎畫面]
    G -- 右扳機開始 --> H[GameScene 載入房間資料與場景]
    H --> I[放置水晶據點]
    I --> J[準備階段 30 秒]
    J --> K[戰鬥階段 90 秒]
    K --> L{水晶據點 HP 歸零？}
    L -- 是 --> M[失敗結算]
    L -- 否 --> R{是否完成第五波？}
    R -- 否 --> J
    R -- 是 --> N[勝利結算]
    M --> O[對局統計與排行榜]
    N --> O
    O --> P[重新開始：TutorialScene 歡迎畫面]
    P --> G
    G -- 左扳機返回 --> Q[LobbyScene]
```

實際場景順序為 `LobbyScene` → `TutorialScene` → `GameScene`。大廳取得並確認房間資料後載入歡迎畫面；按右扳機才進入遊戲場景。對局結算後，繼續操作會重新載入 `TutorialScene`；在歡迎畫面按左扳機可返回大廳。

## 遊戲操作方式

| 階段 | 控制器操作 | 功能 |
|---|---|---|
| 專案封面 | 任一新控制器輸入 | 關閉封面並開始空間初始化 |
| 大廳／空間設定 | 右手扳機 | 確認房間並前往歡迎畫面；若權限或資料尚未就緒，依畫面提示處理 |
| 大廳／空間設定 | 左手扳機 | 重新掃描／讀取房間資料 |
| 歡迎畫面 | 右手扳機 | 開始遊戲並載入 GameScene |
| 歡迎畫面 | 左手扳機 | 返回大廳 |
| 據點放置 | 右手 A | 放置／確認水晶據點（需符合地面及空間安全檢查） |
| 準備與戰鬥 | 右手扳機 | 射擊；商店開啟時作為商店指標的選購輸入，不觸發武器射擊 |
| 準備階段 | 右手 B | 手動開關商店；戰鬥時商店關閉 |
| 準備階段 | 左手 X | 切換砲台放置模式 |
| 準備階段 | 左手扳機 | 確認有效位置並放置砲台 |

每次進入準備階段商店會自動開啟一次；玩家手動關閉後，同一階段不會再次自動彈出，但可按右手 B 重新開啟。

## 遊戲規則與數值

| 項目 | 目前設定 |
|---|---:|
| 波數 | 5 波 |
| 每波準備時間 | 30 秒 |
| 每波戰鬥時間 | 90 秒 |
| 理論對局時間 | 10 分鐘（不含空間掃描、場景載入及據點放置） |
| 水晶據點初始 HP | 1000 HP |
| 新局初始點數 | 100 點 |
| 擊殺幽影侵略者 | +10 點 |
| 擊殺飛行怨靈 | +50 點 |
| 波次生存獎勵 | 第 1 至 5 波：+100、+150、+200、+250、+300 點 |
| 砲台部署額度 | 第 1 至 5 波準備階段分別可放置 3、4、5、6、7 台；額度按波次重設 |
| 砲台有效攻擊半徑 | 3 公尺 |

| 商店項目 | 價格／效果 |
|---|---|
| 武器傷害升級 | 每次 100、200、300、400 點；每級傷害 +15%，最多 4 級 |
| 武器射速升級 | 每次 100、200、300、400 點；每級射速 +10%，最多 4 級 |
| 砲台傷害升級 | 每次 100、200、300、400 點；每級傷害 +15%，最多 4 級 |
| 砲台射速升級 | 每次 100、200、300、400 點；每級射速 +10%，最多 4 級 |
| 據點修復 | 100 點最多回復 100 HP；不超過最大 HP，僅在可用且可支付時購買 |

升級增益按等級累加，最高為傷害 +60%、射速 +40%。結算總分由擊殺點數與波次生存獎勵組成；購買商店項目會扣除可用點數，但不回扣排行榜累計總分。排行榜最多保存 10 筆，依總分排序，並以完成波數、剩餘生命比例、完成時間等欄位決定同分次序。

**勝利條件：**完成第五波戰鬥且水晶仍存活。**失敗條件：**水晶據點 HP 歸零。

## 系統架構

```mermaid
flowchart TB
    subgraph MR[MR 空間感知與初始化]
      LM[LobbyManager]
      SDL[SceneDataLoader / MRUK]
      SBC[SceneBoundsChecker]
      PP[PhantoScenePostProcessor / SceneQuery]
      NAV[NavMeshGenerator]
    end
    subgraph LOAD[場景載入]
      TUT[TutorialManager]
      GSL[GameSceneLoading]
    end
    subgraph GAME[對局系統]
      RIG[CameraRig / OVRInput]
      PLAYER[PolterblastTrigger]
      BASE[PhantomManager：據點與波次]
      ENEMY[Enemy / PhantoBehaviour / PhantomBehaviour]
      TURRET[EctoBlasterSpawner / EctoBlasterRadar]
      SCORE[ScoreManager：點數與獎勵]
      SHOP[ShopUpgradeTransactions / UpgradeShopUI]
      UI[波次、狀態與結算 UI]
      LEADER[ScoreLeaderboard]
    end
```

| 系統 | 主要程式 | 職責與資料流 |
|---|---|---|
| 系統 | 主要程式 | 職責 |
|---|---|---|
| MR 空間感知 | `LobbyManager`, `SceneDataLoader`, MRUK, `SceneBoundsChecker`, `PhantoScenePostProcessor`, `SceneQuery` | 管理權限與房間資料，檢查空間定位、地面及場景網格 |
| NavMesh 與載入 | `NavMeshGenerator`, `GameSceneLoading` | 依房間空間資料建立導航，呈現遊戲場景初始化進度 |
| 玩家控制 | `CameraRig`, `OVRInput`, `PolterblastTrigger`, `PolterblastManager` | 控制器輸入、玩家武器射擊與命中處理 |
| 據點及波次 | `PhantomManager`, `GameplaySettingsManager`, `GameplaySettings` | 據點驗證與生命值、準備／戰鬥計時及波次管理 |
| 敵人與砲台 | `Enemy`, `PhantoBehaviour`, `PhantomBehaviour`, `EctoBlasterSpawner`, `EctoBlasterRadar` | 敵人生命週期與導航、砲台放置及索敵攻擊 |
| 點數與商店 | `ScoreManager`, `ShopUpgradeTransactions`, `UpgradeShopUI` | 對局獎勵、購買交易、升級與據點修復 |
| UI 與排行榜 | `UIWaveChangeManager`, `UIGameOverManager`, `MatchResultPanels`, `ScoreLeaderboard` | 波次與結算介面、本機排行榜保存及顯示 |

下圖依系統職責整理資料與操作方向，呈現高階關係，並非程式方法呼叫順序：

```mermaid
flowchart LR
    ROOM[MRUK 房間資料] -->|房間錨點與場景網格| SPATIAL[空間檢查與場景處理]
    SPATIAL -->|有效地面與定位資料| NAV[NavMesh]
    NAV -->|導航與合法位置| MATCH[據點與波次管理]
    INPUT[CameraRig / OVRInput] -->|玩家操作| MATCH
    INPUT -->|射擊操作| WEAPON[玩家武器]
    MATCH -->|生成與波次狀態| ENEMIES[敵人與砲台]
    WEAPON -->|傷害事件| SCORE[點數與交易]
    ENEMIES -->|擊殺與攻擊結果| SCORE
    MATCH -->|HP 與波次狀態| UI[遊戲 UI 與結算]
    SCORE -->|點數、升級、分數| UI
    SCORE -->|結算資料| LEADERBOARD[本機排行榜]
```

## 技術選型

| 技術 | 專案版本／用途 |
|---|---|
| Unity Editor | `6000.6.5f1`；Android／Meta Quest 遊戲執行環境 |
| C# | Unity 遊戲邏輯及工具腳本 |
| Meta XR All-in-One SDK | `com.meta.xr.sdk.all 209.0.0`；Meta XR 專案套件集合 |
| Meta XR Core SDK | `83.0.0`（套件 manifest 中的核心 XR 依賴） |
| Meta XR MR Utility Kit | `com.meta.xr.mrutilitykit 83.0.0`；房間資料與場景理解 |
| Meta OpenXR | `com.meta.xr.sdk.openxr 2.6.1`；Meta OpenXR 整合 |
| Unity XR Management | `4.7.0`；XR Loader／執行期管理 |
| Unity AI Navigation | `2.0.15`；房間 NavMesh 導航 |
| Universal Render Pipeline | `17.6.0`；渲染管線 |
| Unity Input System / OVRInput | `OVRInput` 用於目前控制器操作；manifest 未列出直接使用的 `com.unity.inputsystem` 套件 |
| Object Pooling | 專案 `PoolManager` 等物件池工具，用於重用遊戲物件 |
| Git、GitHub、Git LFS | 版本控制、協作與大型 Unity 資產管理；本專案須先安裝 Git LFS |

`Depth API` 相關依賴以 Git URL 引入，manifest 未固定可直接標示的套件版本；請以 [Packages/manifest.json](./Packages/manifest.json) 為準。

## APK 下載及安裝

### 下載候選版本

前往 [v1.0.0-rc.2 Release 專屬頁面](https://github.com/115-1-ARVRMR/group-02-mr-tower-defense/releases/tag/v1.0.0-rc.2)查看候選測試版及其附件。此版本為 Release Candidate，供測試使用，並非正式版；正式版 `v1.0.0` 尚未發布。若頁面提供 APK，檔名為 `Group02.apk`。該儲存庫如設為私人，下載者需先登入具備相應讀取權限的 GitHub 帳號。

### Meta Quest 3S 安裝

1. 在 Meta Horizon 行動應用程式中，選擇已配對的頭戴裝置，進入裝置設定並開啟 **Developer Mode**。
2. 以 USB-C 資料線連接電腦並戴上頭戴裝置；接受 **USB debugging** 提示，建議選取「Always allow from this computer」。Windows 可能需要安裝 Meta/Oculus ADB USB driver。
3. 確認 ADB 偵測到裝置：

   ```powershell
   adb devices
   ```

   裝置狀態應顯示為 `device`。

4. 在 APK 所在目錄安裝或覆蓋同套件的版本：

   ```powershell
   adb install -r .\Group02.apk
   ```

5. 戴上 Quest 3S，從應用程式庫的 **Unknown Sources／未知來源**（或開發者應用程式區）啟動應用程式。

初次遊玩前，請先在頭戴裝置設定正確的地板高度及空間設定，再於目前遊玩場地完成房間掃描。初次空間權限及 MRUK 房間資料讀取需在頭戴裝置上操作。

安裝指引參考 [Meta 開發者模式設定](https://developers.meta.com/vr/documentation/android-apps/enable-developer-mode/) 與 [Meta Android Debug Bridge 說明](https://developers.meta.com/vr/documentation/unity/ts-adb/)；命令列安裝與更新可使用上述 `adb install -r`。

## 開發環境與專案啟動

- Unity Hub 與 Unity Editor `6000.6.5f1`。
- 在 Unity Hub 安裝 Editor 時加入 **Android Build Support**，並包含 **Android SDK & NDK Tools**、**OpenJDK** 模組。
- 安裝 Git 與 Git LFS，首次使用先執行 `git lfs install`。
- 取得專案：

  ```powershell
  git lfs install
  git clone https://github.com/115-1-ARVRMR/group-02-mr-tower-defense.git
  cd group-02-mr-tower-defense
  git lfs pull
  ```

- 使用 Unity Hub 開啟專案根目錄，選擇 `ProjectSettings/ProjectVersion.txt` 指定的 Editor。
- 在 **File > Build Profiles** 選擇 Android（依已安裝平台可能顯示 Meta Quest），確認 Android Player Settings 與 XR 專案設定，再選擇 **Build** 輸出 APK。
- 專案場景與載入順序請參考 [Documentation/MainScenes.md](./Documentation/MainScenes.md)。Scene Data Source 的 Quest 執行設定須使用 Scene API；靜態網格來源僅供無即時 Scene Model 的桌面開發流程。

建置前請確認 [README 專案設定來源](./ProjectSettings/ProjectVersion.txt)、[套件清單](./Packages/manifest.json)及 Android Build Profile；不要在未確認簽署設定前覆蓋既有發布設定。

## 相關開發文件

- [健康與安全指南](./Documentation/HealthAndSafetyGuidelines.md)：MR 空間體驗的安全注意事項。
- [設計流程](./Documentation/DesignFlow.md)：專案設計概念與遊戲流程。
- [主要場景](./Documentation/MainScenes.md)：主要遊戲場景與進入方式。
- [範例場景](./Documentation/ExampleScenes.md)：專案內功能展示場景。
- [主要元件](./Documentation/KeyComponents.md)：核心元件用途及設定概要。
- [貢獻指南](./CONTRIBUTING.md)：提交貢獻與參與專案的方式。
- [AGENTS.md](./AGENTS.md)：專案開發代理工具使用的工作指引與來源文件。
- [Meta Quest Agentic Tools](https://github.com/meta-quest/agentic-tools)：Meta Quest／Unity 開發代理工具與技能；本專案亦提供 `.mcp.json` 等工具設定。

## 專案目錄結構

```text
Assets/Phanto/
├── CameraRig/          # XR Rig 與控制器錨點
├── Enemies/            # Phanto、敵人及相關資源
├── EctoBlaster/        # 自動砲台與索敵
├── Environment/        # 房間場景網格及空間處理
├── Gameplay/           # 波次、點數、商店與結算
├── Lobby/              # 大廳、空間初始化與遊戲引導
├── Navigation/         # NavMesh 與敵人導航
├── Polterblast/        # 玩家武器
├── Tutorial/           # 歡迎／開始畫面
└── Utils/              # 共用 UI、物件池與診斷工具
Documentation/          # 場景、架構、流程及安全文件
Media/                   # 專案封面及展示素材
Packages/                # Unity Package manifest 與 lock
ProjectSettings/         # Unity、Android、XR 專案設定
```

## 遊戲畫面展示

| 專案封面 | 敵人概念圖 |
|---|---|
| ![MR Tower Defense 封面](./Media/MRTowerDefenseCover.png) | ![Phanto 與 Phantom 敵人概念圖](./Media/PhantoPhantoms.png) |

展示素材包括專案封面及 Phanto、Phantom 敵人概念圖；概念圖用於呈現角色設計，不代表遊戲內實機畫面。遊戲操作畫面可於後續版本加入本機截圖展示。

## 開發歷程

| 階段 | 主要完成內容 | 可查驗紀錄 |
|---|---|---|
| 第一階段 | 啟動流程、大廳引導及準備倒數基礎 | PR #14；`62668b1` |
| 第二階段 | 水晶據點防守及 MR 遊戲 UI | PR #15；`a7c2aa7` |
| 第三階段 | 多種敵人、波次與雷射砲台整合 | PR #16；`13f1142`、`bbe4fcd` |
| 第四階段 | 控制器商店與遊戲經濟整合 | PR #19；`b7569c6` |
| 第五階段 | 正式點數、商店交易、結算與排行榜 | `4b38285` |
| 第六階段 | 資源整合、正式 UI、戰鬥平衡、砲台與載入調整 | `46e41ae`、`e29cd47`、`01389cf`、`46c99ff`、`b767472`、`43dae33`、`309e285` |
| 後續 Issue #23 | 空間掃描／重試與提示、場景初始化、敵人血條生命週期及尺寸、準備階段自動開商店、遊戲說明更新 | `c578095`；rc.2 標籤 `da0a464` |

各階段列出代表性功能與開發紀錄。

## 版本紀錄

| 版本 | 狀態 | 主要內容 |
|---|---|---|
| [v1.0.0-rc.1](https://github.com/115-1-ARVRMR/group-02-mr-tower-defense/releases/tag/v1.0.0-rc.1) | 候選版 | 第一個 1.0.0 候選版本及正式遊戲設定 |
| [v1.0.0-rc.2](https://github.com/115-1-ARVRMR/group-02-mr-tower-defense/releases/tag/v1.0.0-rc.2) | 最新候選版 | Issue #23 空間流程與重試修正、血條生命週期／尺寸調整、商店與說明更新 |
| v1.0.0 | 尚未發布 | 正式版尚未發布 |

更多版本資訊請見 [GitHub Releases](https://github.com/115-1-ARVRMR/group-02-mr-tower-defense/releases)。

## 已知問題與後續規劃

- GameScene 載入時間仍有優化空間；目前沒有足以宣稱改善幅度的 Quest 3S 分階段量測數據。
- 不同房間與掃描品質下的空間相容性仍需持續實測。
- Issue #23 已完成空間掃描流程修正及初步實機驗收；後續將持續驗證不同場地的掃描相容性。
- 後續建議補充 Quest 3S 遊戲內截圖，並記錄空間資料讀取、定位、GlobalMesh、NavMesh 與據點放置的實機耗時。

## 開發團隊及致謝

本專案以 Meta 官方 [Unity-Phanto Sample](https://github.com/oculus-samples/Unity-Phanto) 為基礎延伸，作為 `115-1-ARVRMR` 課程專題開發。感謝 Meta 提供 MR 範例及工具鏈，並感謝所有參與遊戲設計、程式實作與測試的團隊成員。

原始專案及第三方授權資訊請見 [LICENSE.txt](./LICENSE.txt) 與 [THIRD_PARTY_NOTICES.txt](./THIRD_PARTY_NOTICES.txt)。根目錄 MIT 授權標示 Meta Platforms, Inc. 及其關係企業的版權；第三方 notices 另列 XRGizmos（Unlicense）與 Graphy（MIT）。TextMeshPro 及各套件仍依其各自授權條款使用，不應視為全數納入根目錄 MIT 授權。請一併遵守 [MR 健康與安全指引](./Documentation/HealthAndSafetyGuidelines.md)。
