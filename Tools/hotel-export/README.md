# 館內模型匯出（3D 館內圖 → Unity）

把既有 3D 館內圖（three.js，探索模式・Stylized）的建築、家具、門、燈與植栽，以原始座標與物件 ID 匯出給 Unity。

## 需要的東西
- 3D 館內圖原始碼（`src/*.js`，與 `export_unity.js` 放在同一個 `src/` 資料夾）
- `inputs/data.pinned.js`、`inputs/mapnav.pinned.js`（館內資料快照）
- Node 20+、`esbuild`、`playwright-core`、Chrome

## 執行
```
node export_unity.mjs <OaraiHotelTwin 倉庫根目錄>
```

## 輸出
| 路徑 | 內容 |
|---|---|
| `HotelSource/Site.bin.gz`、`Floor_1..9.bin.gz` | 各串流區塊的網格（格式 OHT1，見下） |
| `HotelSource/materials.json` | 344 種材質的參數與 73 張貼圖清單 |
| `HotelSource/textures/*.png` | 貼圖 |
| `Assets/_Project/Data/Hotel/hotel_data.json` | 樓層、房間、設施、電梯、樓梯、出生點、家具、門、燈 |

人物（浴衣的住宿客，本地圖的原創設計）另外匯出：`node export_guest.mjs <倉庫根目錄>` → `HotelSource/Guest.bin.gz`，
依動畫關節分成 Up、Skirt、Head、Arm.L/R、Foot.L/R，Unity 步驟 `character` 會做成 `Prefabs/Character/Guest.prefab`。

匯出後在 Unity 執行 **Oarai/Setup/4 Import Hotel**（或 `-oaraiSteps hotel`）產生網格、材質與 `Prefabs/Hotel/*.prefab`。

## OHT1 格式
`"OHT1"` ＋ u32 標頭長度 ＋ JSON 標頭 `{chunk, floor, nodes[]}` ＋ 資料區。
每個 node：`name, kind, id, floor, roomId, pivot[3], size[3], parts[], door`；
每個 part：`mat, vcount, icount, pos, nrm, idx, uv, col`（資料區位移，4 位元組對齊）。
位置 float32×3（相對 pivot，Unity 座標）、法線 int8×3、索引 uint32、UV float32×2、頂點色 u8×4（alpha = 植栽擺動權重）。

座標：Unity 世界座標 = (平面 X − 59, 高度, 平面 Z − 10)。
