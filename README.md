# Oarai Hotel Twin（大洗飯店數位孿生）

Unity 6.3 LTS（6000.3.30f1）／URP／Windows x64 的飯店數位孿生。以實際尺寸重建館內外，可用第一人稱、第三人稱與自由視角探索，時間與天氣跟隨現地（36.313182, 140.586741，海側方位 136°），也可手動切換。

## 專案結構

```
Assets/_Project/
  Art/        Materials, Models/Hotel, Shaders/Graphs (6 個 Shader Graph), Shaders/HLSL, Textures
  Data/Hotel  hotel_data.json（樓層、房間、設施、電梯、出生點、家具 ID）與 HotelConfiguration
  Input/      OaraiControls.inputactions（Input System）
  Prefabs/    Hotel（每層一個 Addressables 區塊：Hotel/Site、Hotel/Floor/{n}）
  Scenes/     Bootstrap、HotelWorld、DevTest
  Scripts/    Core, Data, Physics, Streaming, World, Interaction, Character, Camera, Environment, UI, Automation, Editor
  Settings/   URP（Low / Medium / High / Ultra）與 Volume
  Tests/      EditMode、PlayMode
HotelSource/  從 3D 館內圖匯出的飯店（OHT1 網格、materials.json、貼圖）
Tools/        merge-manifest.mjs（套件清單）、shadergraph/make_graphs.py（Shader Graph 產生器）、hotel-export/（飯店匯出器）
```

## 從零建置

1. 用 Unity 6000.3.30f1 開一個空的 URP 專案，或直接開啟本倉庫。
2. `node Tools/merge-manifest.mjs` 寫入需要的套件版本。
3. 執行選單 **Oarai/Setup/Run All**，或批次模式：
   ```
   Unity.exe -batchmode -quit -projectPath . -executeMethod Oarai.EditorTools.Pipeline.RunBatch [-oaraiSteps a,b,c] -logFile Logs/setup.log
   ```
   | 步驟 | 內容 |
   | --- | --- |
   | `settings` | 專案設定、圖層、URP 品質（Low／Medium／High／Ultra）、Volume |
   | `textures` | 細節貼圖（木紋、石材、布紋…）與雨雪粒子 |
   | `materials` | 材質庫 35 種（全部用 Shader Graph） |
   | `hotel` | 從 `HotelSource/` 匯入飯店：網格、材質對應、碰撞、門、電梯、燈 → `Prefabs/Hotel/*.prefab` |
   | `character` | 原創人物（浴衣住宿客）→ `Prefabs/Character/Guest.prefab` |
   | `ui` | UI Toolkit 主題與 Panel Settings |
   | `scenes` | 產生 Bootstrap、HotelWorld、DevTest 三個場景並加入建置清單 |
   | `navmesh` | 由飯店 prefab 烘焙 NavMesh |
   | `addressables` | 每個區塊一個 bundle（`Hotel/Site`、`Hotel/Floor/{n}`）＋共用材質 bundle |
   | `build` | 只在指定時執行：Addressables 內容＋ `Builds/Windows/OaraiHotelTwin.exe` |
   | `shaderdebug` | 只在指定時執行：輸出 Shader Graph 產生的程式碼供除錯 |
4. 測試：
   ```
   Unity.exe -batchmode -projectPath . -runTests -testPlatform EditMode -testResults Logs/tests_editmode.xml
   Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults Logs/tests_playmode.xml
   ```
5. 飯店模型來源見 `Tools/hotel-export/README.md`。`Prefabs/Hotel`、`Art/Models/Hotel/Generated`、`Art/Materials/Hotel`、`Art/Textures/Hotel` 都是由 `hotel` 步驟產生，不進版控。

## 執行參數

| 參數 | 用途 |
| --- | --- |
| `-oaraiScene DevTest` | 直接進開發測試場景 |
| `-oaraiAutostart` | 略過主選單 |
| `-oaraiQuality n` | 指定品質（0 Low ～ 3 Ultra） |
| `-oaraiCapture <資料夾>` | 依固定機位輸出截圖後結束 |
| `-oaraiBenchmark <檔案> [-oaraiBenchmarkSeconds 60]` | 跑效能測試並寫出 JSON 報告 |

## 操作

WASD 移動、Shift 跑、Space 跳、E 互動、V 切換視角、M 樓層地圖、T 環境面板、Esc 暫停。支援手把。
