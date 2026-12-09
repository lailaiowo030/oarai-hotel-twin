# 住宿客人物（浴衣）製作流程

原創設計的浴衣女性住宿客，自然比例（身高 1.587 m，加木屐 5 cm）。人體底模取自 MakeHuman（MPFB2 的 CC0 資料：基本網格、
`game_engine` 骨架與權重、嘴唇／指甲等 UV 遮罩），其餘全部在這裡用程式產生：浴衣（上身、袖、下襬、衣領）、半幅帶與文庫結、
帶締、木屐與鼻緒、盤髮與簪、所有貼圖與動作。

| 檔案 | 內容 |
|---|---|
| `mh.py`, `common.py` | 讀 MakeHuman 基本網格與 macro 變形、骨架、權重；共用的 UV、姿勢工具 |
| `build2.py` | 人體、眼睛、骨架、浴衣各部位、帶、木屐、頭髮，指定 UV 與材質 → `guest_a.blend`、`skin_geo.npz` |
| `raster.py`, `paint.py` | 把身體三角形畫進 UV（位置圖），依 3D 位置畫皮膚（眉、眼線、唇、腮紅、指甲、髮際陰影）；浴衣布（紺地、流水與桔梗）、衣領、帶、帶締、頭髮、桐木 |
| `anim.py` | 原地動作 30 fps：Idle 4 s、Walk（1.26 m/s）、Run（2.75 m/s）、Fall；腳用兩骨 IK 依木屐的軌跡，上身用 FK |
| `export.py` | 合併成一個蒙皮網格，輸出 `Assets/_Project/Art/Models/Character/Guest.fbx`（4 個 take） |
| `render.py`, `sheet.sh`, `face.py` | Cycles 預覽（正面、斜面、側面、背面、臉） |

執行（Blender 5.3 Python 模組，例如 `/opt/bpyenv/bin/python`；MPFB2 資料在 `/tmp/dl/mpfb2/src/mpfb/data`，工作目錄 `/tmp/char`）：

```
python build2.py && python raster.py 2048 && python3 paint.py && python build2.py && python anim.py && python export.py
```

（`paint.py` 用一般 Python + numpy + Pillow；皮膚貼圖需要 `build2.py` 先輸出的 `skin_geo.npz`。）

Unity 端：Pipeline 的 `character` 步驟（`CharacterImporter`）把 FBX 設成 Generic 骨架、各動作循環、材質換成 URP Lit
（`Art/Materials/Character/M_Guest_*.mat`，貼圖在 `Art/Textures/Character`），建立 `Guest.controller`
（參數 Speed 的 1D 混合：Idle 0、Walk 1.26、Run 2.75；Grounded 為 false 時切到 Fall），輸出 `Prefabs/Character/Guest.prefab`。
找不到 FBX 時才退回舊的分段人物 `HotelSource/Guest.bin.gz`。
