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
| `HotelSource/materials.json` | 343 種材質的參數與 73 張貼圖清單 |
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

## 動線修正（2026-12-09）
`patches/model_routes_20261209.patch` 是對 3D 館內圖 `src/model.js` 的修正，匯出前先套用（`patch -p1 < patches/model_routes_20261209.patch`）：
- 1F 東館、西館的裏方區塊延伸到外牆，不再留下沿著窗邊繞一圈、或寬 0.7 m 的死巷。
- 2F 東館電梯前打開到中央館走廊的通道（對照介紹站樓層圖：2F 從東館電梯一路通到西館）。
- 2F 遊戲室、兒童遊戲室背後與外牆之間的 0.8 m 縫隙封起；樓梯上到 2F 後往東的 1.2 m 寬死巷用扶手隔開。
- 客房層：電梯後方（海側）的空間、走廊往停車場側突出的死巷改為有門的裏方（非常階段・布品室）。

`export_unity.js` 也不再匯出只在地圖模式顯示的物件（大廳往花園露台出口那一格的玻璃、2F 挑空周圍的牆），探索模式裡這兩處原本就是開的。

## 1F 依現場說明重做（2026-12-09）
`patches/model_1f_layout_20261209.patch`（`src/model.js`、`src/walkworld.js`）依館方人員對 1F 的說明重做：
- 櫃台：三個 C/I 櫃台與行李小圓凳、約 140 cm 的資料長櫃、波浪造型牆與波浪燈條、深藍大地毯上的原木長桌與 8 張籐椅、北斗七星吊燈（金漆吊桿）、兩台自動精算機與館內案內書小桌、クローク（上下兩層行李櫃）、アメニティーバー與作務衣領取處。
- 賣店：白色酒類冰箱、名產直排貨架、橫排資料小櫃、左上面向左側的正方形服務台。
- 大廳：石材長方形壁爐煙囪與兩側小植栽、一體式沙發、右上通往迎賓小空間與露臺的出入口（露臺上的 NAGISA 台移到出口東側，不擋門）、靠櫃台的折返樓梯與館內案內圖。
- プレミアムラウンジ：深色木地板、整面獎牌酒瓶展示櫃、啤酒機與調酒台、兩台飲料冰箱、L 型吧檯（咖啡機、吧檯、朝入口的微波爐）、中間與入口左手桌上的小點心。
- 唱歌間 A（椅子席，留走道）、B・C（榻榻米座墊、掘りごたつ）。
- 東側：兩台並排、朝海開門的電梯（`walkworld.js` 的 `LIFTS` 加 `twin`、`front`），電梯與吸菸區之間的圓形沙發，折返樓梯（先向海、再 90 度向左）下方的吸菸區，水藍色牆。
- 泳池：出門先到右手邊的兒童圓池，再往前是大人用長方形池。


## 圖案解析度（2026-12-09）
`patches/core_texture_hires_20261209.patch`：`canvasTex` 依 `window.__TEX_HI` 放大畫布（最大 1024 px），圖案的畫法不變，只是線條與文字更清楚。`export_unity.mjs` 匯出時設為 4，所以 `HotelSource/textures` 的牆面、地板、標示圖案是原本的 4 倍解析度。
