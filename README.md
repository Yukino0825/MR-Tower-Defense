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

### 1. 下載遊戲 APK

開啟 [MR Tower Defense v1.0.0-rc.2 Release 頁面](https://github.com/115-1-ARVRMR/group-02-mr-tower-defense/releases/tag/v1.0.0-rc.2)，向下捲動至 **Assets** 區域，選擇 **`Group02.apk`** 下載。請下載 APK 檔，不要選擇 **Source code (zip)** 或 **Source code (tar.gz)**；那些是專案原始碼封裝，不能用來安裝遊戲。

`v1.0.0-rc.2` 是候選測試版（Release Candidate），供驗收及測試使用；正式版 `v1.0.0` 尚未發布。若 GitHub 儲存庫設為私人，請先登入有該儲存庫讀取權限的帳號，否則看不到 Release 內容或 Assets。

### 2. 安裝前準備

請備妥以下項目：

- Meta Quest 3S 頭戴裝置。
- Windows 電腦。
- 支援資料傳輸的 USB-C 傳輸線（只有充電功能的線無法連接 ADB）。
- 已安裝並配對 Quest 3S 的 Meta Horizon 手機應用程式。
- Android SDK Platform-Tools（內含 ADB，以下提供下載方式）。
- 已下載的 `Group02.apk`。

**一般玩家只需使用 ADB 安裝 APK，不需要安裝 Unity、Android Studio 或 Android SDK 全套開發環境。**

### 3. 啟用 Meta Quest 開發者模式

開發者模式允許在頭戴裝置上安裝非 Meta Horizon Store 發行的應用程式。依 [Meta 官方裝置測試與開發者模式指南](https://developers.meta.com/vr/documentation/android-apps/enable-developer-mode/)操作：

1. 使用 Meta 帳號登入 [Meta VR Developer Dashboard](https://developers.meta.com/vr/sign-up/)；依帳號頁面要求完成開發者帳號驗證。
2. 建立或加入開發者組織，並完成 Meta 要求的組織驗證。若手機應用程式要求加入組織，請先完成此步驟。
3. 在手機開啟 **Meta Horizon** 應用程式，並登入與開發者帳號相符的 Meta 帳號。
4. 確認 Meta Quest 3S 已與手機應用程式配對。
5. 點選應用程式中的頭戴裝置圖示，再選擇已配對的 Quest 3S。
6. 開啟頭戴裝置設定中的 **Developer Mode／開發者模式**，將其切換為開啟。
7. 若系統提示或設定未立即生效，請依畫面指示重新啟動頭戴裝置，再回到手機應用程式確認開發者模式狀態。

Meta Horizon 應用程式及頭戴裝置的選單名稱可能因應用程式或 Horizon OS 版本而略有不同；請尋找頭戴裝置設定中的 Developer Mode。Meta 官方亦要求開發者帳號完成驗證，並加入已驗證的開發者組織。

### 4. 下載及設定 ADB

ADB 是電腦用來辨識頭戴裝置及安裝 APK 的命令列工具。一般玩家使用方法 A 即可；已安裝 Unity 的開發者可使用方法 B。

#### 方法 A：一般玩家（推薦）

1. 從 [Android Developers 官方網站下載 Windows 版 SDK Platform-Tools](https://developer.android.com/tools/releases/platform-tools)。下載的是 ZIP 壓縮檔，不需要安裝 Unity。
2. 在檔案總管中建立資料夾 `C:\platform-tools`，將下載 ZIP 內的檔案解壓縮至該資料夾。確認 `adb.exe` 位於 `C:\platform-tools\adb.exe`，而不是多出一層巢狀資料夾。
3. 在檔案總管開啟 `C:\platform-tools`：
   - Windows 11：在資料夾空白處按右鍵，選擇 **在終端機中開啟**；若開啟的是命令提示字元，從下拉選單切換至 PowerShell。
   - 或點選檔案總管的網址列，輸入 `powershell` 後按 Enter，即會在該資料夾開啟 PowerShell。
4. 輸入以下指令確認 ADB 可執行：

   ```powershell
   .\adb.exe version
   ```

   若顯示 Android Debug Bridge 版本資訊，即表示可繼續。

#### 方法 B：已安裝 Unity 的開發者

Unity 的 **Android Build Support** 通常會附帶 Android SDK Platform-Tools。`adb.exe` 常見位置如下；若 Unity 安裝在其他磁碟或自訂目錄，請將路徑開頭換成實際 Unity Editor 安裝路徑：

```text
<Unity Editor 安裝路徑>\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe
```

以下 PowerShell 範例適用於 Unity Hub 安裝在預設位置的情況：

```powershell
$adb = "C:\Program Files\Unity\Hub\Editor\6000.6.5f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe"
& $adb version
```

如果路徑不存在，請在 Unity Hub 對應 Editor 的安裝位置尋找 `Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe`。之後可使用 `& $adb devices`、`& $adb install -r "C:\完整路徑\Group02.apk"` 執行後續指令。

### 5. 連接 Meta Quest 3S

1. 開啟 Quest 3S，並使用 USB-C 資料線連接 Windows 電腦。
2. 戴上頭戴裝置；首次連接時，畫面會詢問是否允許這部電腦進行 USB 偵錯。
3. 選取 **Always allow from this computer／一律允許這部電腦**（可選），再按 **Allow／允許**。
4. 在 `C:\platform-tools` 的 PowerShell 視窗執行：

   ```powershell
   .\adb.exe devices
   ```

正常輸出會在裝置序號後顯示 `device`：

```text
List of devices attached
XXXXXXXXXXXX    device
```

狀態含義：

| ADB 顯示 | 意義與處理方式 |
|---|---|
| `device` | 連線及 USB 偵錯授權正常，可以安裝。 |
| `unauthorized` | 頭戴裝置尚未允許這部電腦。戴上裝置查看授權提示並按允許；若沒有提示，拔除再接上 USB 線後重試。 |
| `offline` | ADB 尚未與裝置建立可用連線。重新插拔資料線、確認頭戴裝置已開機並解鎖，再執行 `.\adb.exe devices`。 |
| 清單沒有裝置 | 確認使用資料傳輸線、換 USB 埠、開啟 Developer Mode，並在 Windows 裝置管理員檢查 USB 驅動程式。必要時依 [Meta 官方 Windows 裝置設定指南](https://developers.meta.com/vr/documentation/native/android/mobile-device-setup/)安裝 ADB USB 驅動程式。 |

### 6. 安裝 APK

1. 將下載的 `Group02.apk` 複製到 `C:\platform-tools`。
2. 在該資料夾開啟 PowerShell（方法見上方 ADB 設定）。
3. 執行安裝指令：

   ```powershell
   .\adb.exe install -r ".\Group02.apk"
   ```

4. 安裝成功時會看到類似以下訊息：

   ```text
   Performing Streamed Install
   Success
   ```

`-r` 表示覆蓋安裝。當 APK 套件名稱相同且簽署相容時，可更新既有應用程式並保留應用程式資料。若簽署不相容，請先確認取得正確的更新 APK；解除安裝舊版可能會刪除排行榜及其他本機遊戲資料，不應作為一般更新步驟。

### 7. 確認安裝版本

在同一個 PowerShell 視窗執行：

```powershell
.\adb.exe shell dumpsys package com.Samples.Phanto | Select-String "versionCode|versionName"
```

`v1.0.0-rc.2` 預期顯示：

```text
versionCode=7
versionName=1.0.0
```

### 8. 啟動遊戲

**從頭戴裝置啟動：**戴上 Quest 3S，開啟應用程式庫（Library），進入 **Unknown Sources／未知來源**或開發者應用程式區，找到 **MR Tower Defense** 並啟動。自行安裝的應用程式通常不會出現在一般商店應用程式列表；若找不到，先確認 ADB 安裝有顯示 `Success`，再重新開啟應用程式庫。

**使用 ADB 啟動：**在 `C:\platform-tools` 的 PowerShell 執行：

```powershell
.\adb.exe shell monkey -p com.Samples.Phanto -c android.intent.category.LAUNCHER 1
```

### 9. 首次遊玩前的空間設定

- 清出安全的遊玩區域，移開可能碰撞的家具、寵物及其他障礙物；遊玩時留意周遭實體環境。
- 在 Quest 3S 空間設定中正確設定地板高度。
- 完成空間設定及目前房間的掃描；更換場地後，請重新檢查或掃描目前房間。
- 遊戲首次要求空間資料存取時，請選擇允許。
- 依照遊戲中的繁體中文狀態提示完成房間確認；空間掃描完成後，按右扳機確認房間。
- 若掃描或房間讀取失敗，依照畫面提示重新掃描或重試讀取。
- 載入房間網格及導航資料需要時間，請留意繁體中文載入狀態提示，等待遊戲開放據點放置。

### 10. 常見問題與排除方式

| 問題 | 建議處理方式 |
|---|---|
| PowerShell 顯示找不到 `adb` 指令 | 若使用方法 A，先切換至 `C:\platform-tools`，並使用 `.\adb.exe`（命令前需加上點與反斜線）。若使用 Unity 版 ADB，改用 `& $adb` 加上完整路徑。 |
| ADB 無法偵測 Quest 3S | 確認頭戴裝置已開機、Developer Mode 已開啟，改用支援資料傳輸的 USB-C 線或其他 USB 埠；必要時安裝 Meta USB 驅動程式。 |
| 裝置顯示 `unauthorized` | 戴上頭戴裝置並接受 USB 偵錯授權；若沒有提示，拔插 USB 線後再執行 `.\adb.exe devices`。 |
| 裝置顯示 `offline` | 重新插拔 USB 線，確認頭戴裝置已開機，等待數秒後重試 `.\adb.exe devices`。 |
| 找不到 `Group02.apk` | 確認已在 rc.2 Release 頁面的 Assets 區下載 APK，而非 Source code 壓縮檔；在 PowerShell 執行 `Get-ChildItem .\Group02.apk` 確認檔案位於目前資料夾。 |
| APK 安裝失敗 | 確認檔案下載完整、裝置顯示 `device`，並查看 ADB 顯示的 `INSTALL_FAILED_...` 錯誤。重新從 Release 下載 APK 後再試。 |
| `INSTALL_FAILED_UPDATE_INCOMPATIBLE` | 裝置上的同套件應用程式與新 APK 簽署不同。先確認取得正式相同簽署來源的更新包；若必須解除安裝舊版，應先接受本機排行榜與遊戲資料可能遺失。 |
| `INSTALL_FAILED_VERSION_DOWNGRADE` | 裝置現有版本的 Android Version Code 高於 APK。請取得較新的相容版本；解除安裝舊版可能清除本機資料，不建議為一般更新而解除安裝。 |
| 安裝成功但找不到遊戲 | 到 Library 的 Unknown Sources／開發者應用程式區尋找；此分類可能在首次側載應用程式安裝後才出現。也可用上方 ADB 啟動指令確認。 |
| 空間掃描無法完成 | 確認房間已完成 Quest 空間設定、遊戲獲得空間資料權限，並依畫面提示重新掃描或重試讀取。必要時返回大廳再開始空間設定。 |
| 遊戲場景載入時間較長 | 等待中文載入狀態提示完成；房間網格及 NavMesh 準備期間不需重複啟動遊戲或反覆按確認鍵。 |

更多裝置連線與安裝說明可參考 [Meta 官方 ADB 指南](https://developers.meta.com/vr/documentation/unity/ts-adb/)及 [Android SDK Platform-Tools 官方下載頁](https://developer.android.com/tools/releases/platform-tools)。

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
