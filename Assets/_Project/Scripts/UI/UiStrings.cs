using Oarai.Core;

namespace Oarai.UI
{
    /// <summary>All interface texts (繁中 / 日本語 / English / 한국어).</summary>
    public static class UiStrings
    {
        static bool s_Done;

        public static void Register()
        {
            if (s_Done) return;
            s_Done = true;
            Loc.Add("app.title", "大洗飯店 數位孿生", "大洗ホテル デジタルツイン", "Oarai Hotel Digital Twin", "오아라이 호텔 디지털 트윈");
            Loc.Add("app.subtitle", "在 3D 中自由走進館內", "3D で館内を自由に歩く", "Walk freely through the hotel in 3D", "3D로 호텔을 자유롭게 걷기");
            Loc.Add("menu.start", "開始探索", "探索をはじめる", "Start exploring", "탐험 시작");
            Loc.Add("menu.resume", "繼續", "つづける", "Resume", "계속");
            Loc.Add("menu.settings", "設定", "設定", "Settings", "설정");
            Loc.Add("menu.environment", "時間與天氣", "時間と天気", "Time & weather", "시간과 날씨");
            Loc.Add("menu.map", "樓層地圖", "フロアマップ", "Floor map", "층별 지도");
            Loc.Add("menu.mainMenu", "回主選單", "メインメニューへ", "Main menu", "메인 메뉴");
            Loc.Add("menu.quit", "結束", "終了", "Quit", "종료");
            Loc.Add("menu.view", "視角", "視点", "View", "시점");
            Loc.Add("menu.paused", "暫停", "一時停止", "Paused", "일시 정지");
            Loc.Add("cam.0", "第一人稱", "一人称", "First person", "1인칭");
            Loc.Add("cam.1", "第三人稱", "三人称", "Third person", "3인칭");
            Loc.Add("cam.2", "自由視角", "自由カメラ", "Free camera", "자유 카메라");
            Loc.Add("hint.keys", "WASD 移動 · Shift 跑 · E 互動 · V 切換視角 · M 地圖 · T 時間天氣 · Esc 選單",
                "WASD 移動 · Shift 走る · E 操作 · V 視点 · M マップ · T 時間と天気 · Esc メニュー",
                "WASD move · Shift run · E use · V view · M map · T time & weather · Esc menu",
                "WASD 이동 · Shift 달리기 · E 사용 · V 시점 · M 지도 · T 시간·날씨 · Esc 메뉴");
            Loc.Add("hint.free", "WASD 移動 · E/空白 上升 · Q/Ctrl 下降 · Shift 加速 · 滾輪調速度",
                "WASD 移動 · E/スペース 上昇 · Q/Ctrl 下降 · Shift 速く · ホイールで速度",
                "WASD move · E/Space up · Q/Ctrl down · Shift faster · wheel = speed",
                "WASD 이동 · E/Space 상승 · Q/Ctrl 하강 · Shift 빠르게 · 휠 = 속도");
            Loc.Add("prompt.use", "使用", "使う", "Use", "사용");
            Loc.Add("prompt.open", "開門", "開ける", "Open", "열기");
            Loc.Add("prompt.close", "關門", "閉める", "Close", "닫기");
            Loc.Add("prompt.locked", "員工專用", "関係者以外立入禁止", "Staff only", "직원 전용");
            Loc.Add("prompt.elevator", "搭電梯", "エレベーターに乗る", "Take the elevator", "엘리베이터 타기");
            Loc.Add("prompt.elevatorBusy", "電梯運行中", "エレベーター運転中", "Elevator moving", "엘리베이터 이동 중");
            Loc.Add("prompt.lightOn", "開燈", "明かりをつける", "Lights on", "불 켜기");
            Loc.Add("prompt.lightOff", "關燈", "明かりを消す", "Lights off", "불 끄기");
            Loc.Add("elevator.choose", "要去幾樓？", "何階へ？", "Which floor?", "몇 층으로?");
            Loc.Add("elevator.cancel", "取消", "キャンセル", "Cancel", "취소");
            Loc.Add("env.title", "時間與天氣", "時間と天気", "Time & weather", "시간과 날씨");
            Loc.Add("env.auto", "自動（現在的大洗）", "自動（いまの大洗）", "Auto (Oarai now)", "자동 (지금의 오아라이)");
            Loc.Add("env.manual", "手動", "手動", "Manual", "수동");
            Loc.Add("env.time", "時間", "時刻", "Time", "시간");
            Loc.Add("env.playDay", "快轉一天", "1日を早送り", "Play a day", "하루 빨리 감기");
            Loc.Add("env.weather", "天氣", "天気", "Weather", "날씨");
            Loc.Add("env.real", "真實天氣", "実際の天気", "Real weather", "실제 날씨");
            Loc.Add("env.random", "隨機天氣", "ランダムな天気", "Random weather", "무작위 날씨");
            Loc.Add("env.source.Real", "來源：Open-Meteo（大洗即時）", "出典：Open-Meteo（大洗の実況）", "Source: Open-Meteo (live Oarai)", "출처: Open-Meteo (오아라이 실시간)");
            Loc.Add("env.source.Random", "來源：隨機（依大洗各月氣候）", "出典：ランダム（大洗の月別気候）", "Source: random (Oarai climate)", "출처: 무작위 (오아라이 기후)");
            Loc.Add("env.source.Manual", "來源：手動選擇", "出典：手動", "Source: chosen by hand", "출처: 수동 선택");
            Loc.Add("env.fallback", "（離線，暫用隨機天氣）", "（オフラインのためランダム）", "(offline, using random weather)", "(오프라인, 무작위 날씨 사용)");
            Loc.Add("env.sun", "太陽高度", "太陽高度", "Sun elevation", "태양 고도");
            Loc.Add("env.close", "關閉", "閉じる", "Close", "닫기");
            Loc.Add("wx.Clear", "晴", "晴れ", "Clear", "맑음");
            Loc.Add("wx.PartlyCloudy", "晴時多雲", "晴れ時々くもり", "Partly cloudy", "구름 조금");
            Loc.Add("wx.Cloudy", "多雲", "くもり", "Cloudy", "흐림");
            Loc.Add("wx.Overcast", "陰", "どんより", "Overcast", "잔뜩 흐림");
            Loc.Add("wx.Fog", "霧", "霧", "Fog", "안개");
            Loc.Add("wx.Drizzle", "毛毛雨", "霧雨", "Drizzle", "이슬비");
            Loc.Add("wx.Rain", "雨", "雨", "Rain", "비");
            Loc.Add("wx.HeavyRain", "大雨", "大雨", "Heavy rain", "폭우");
            Loc.Add("wx.Snow", "雪", "雪", "Snow", "눈");
            Loc.Add("wx.Thunderstorm", "雷雨", "雷雨", "Thunderstorm", "뇌우");
            Loc.Add("map.title", "樓層地圖", "フロアマップ", "Floor map", "층별 지도");
            Loc.Add("map.go", "走到這裡", "ここへ行く", "Go here", "여기로 이동");
            Loc.Add("map.you", "你在這裡", "現在地", "You are here", "현재 위치");
            Loc.Add("map.outside", "戶外", "屋外", "Outside", "야외");
            Loc.Add("map.sea", "海側", "海側", "Sea side", "바다 쪽");
            Loc.Add("map.hint", "點選房間或區域，再按「走到這裡」", "部屋やエリアを選んで「ここへ行く」", "Pick a room or area, then \"Go here\"", "방이나 구역을 고른 뒤 \"여기로 이동\"");
            Loc.Add("map.floor", "樓層", "フロア", "Floor", "층");
            Loc.Add("map.close", "關閉", "閉じる", "Close", "닫기");
            Loc.Add("set.title", "設定", "設定", "Settings", "설정");
            Loc.Add("set.quality", "畫質", "画質", "Quality", "화질");
            Loc.Add("set.auto", "自動", "自動", "Auto", "자동");
            Loc.Add("set.renderScale", "解析度比例", "解像度スケール", "Render scale", "렌더 배율");
            Loc.Add("set.fov", "視野角度", "視野角", "Field of view", "시야각");
            Loc.Add("set.mouse", "滑鼠靈敏度", "マウス感度", "Mouse sensitivity", "마우스 감도");
            Loc.Add("set.invertY", "上下反轉", "上下反転", "Invert Y", "상하 반전");
            Loc.Add("set.language", "語言", "言語", "Language", "언어");
            Loc.Add("set.vsync", "垂直同步", "垂直同期", "V-Sync", "수직 동기화");
            Loc.Add("set.fps", "幀數上限", "フレームレート上限", "Frame limit", "프레임 제한");
            Loc.Add("set.unlimited", "不限", "無制限", "Unlimited", "제한 없음");
            Loc.Add("set.display", "顯示模式", "表示モード", "Display", "표시 모드");
            Loc.Add("set.fullscreen", "全螢幕", "フルスクリーン", "Full screen", "전체 화면");
            Loc.Add("set.windowed", "視窗", "ウィンドウ", "Windowed", "창 모드");
            Loc.Add("set.showFps", "顯示幀數", "FPS を表示", "Show FPS", "FPS 표시");
            Loc.Add("set.apply", "套用", "適用", "Apply", "적용");
            Loc.Add("set.back", "返回", "戻る", "Back", "뒤로");
            Loc.Add("q.Low", "低", "低", "Low", "낮음");
            Loc.Add("q.Medium", "中", "中", "Medium", "중간");
            Loc.Add("q.High", "高", "高", "High", "높음");
            Loc.Add("q.Ultra", "極高", "最高", "Ultra", "최고");
            Loc.Add("loading", "載入中…", "読み込み中…", "Loading…", "불러오는 중…");
        }
    }
}
