# HUD / 物品介面風格規則

之後新加的物品、道具格、技能格、提示框，都照這份規則畫，跟現有的介面保持同一個風格。
現有的範例：右下角藥水格（`PlayerItems.Slot`）、無名卷軸格、左上技能 2 / 3 / 4（`PlayerInkArts.PaperHud.cs`）、拉索瞄準提示（`EnergyTetherSkill.OnGUI`）。

## 1. 底：一律用破紙

- 用 `using (GameUI.PaperPanel(rect)) { … }` 畫底。這塊布跟選單、拿到物品的提示是同一套（`MenuSkin`）。
- 不要用深色的 `GameUI.Panel`、自己畫的黑色方塊，或另做的底圖。
- 重要、被拒絕或用完時，閃一下朱紅的布：`GameUI.PaperPanel(rect, chosen: true)`。

## 2. 內容：按鍵框 → 圖示 → 墨色的字 → 一筆顏色

- **按鍵**：用 `GameUI.Key(rect, key, alpha)` 畫金底黑字的小方塊，在紙上會自動多一圈墨框。
  - 按鍵名稱用 `InputBindings.DisplayName(...)` 取。
  - 太長的名稱用 `InkKeyGuide.Short` 縮短。
- **字**：在 PaperPanel 裡先設 `GUI.contentColor = Color.white`，再自己指定顏色。
  - 一般的字用 `MenuSkin.Ink`。
  - 重要、警告、數量用完的字用 `MenuSkin.Cinnabar`。
  - 字用 `GameUI.HudLabel` 畫，樣式用 `GameUI.Small` 或 `GameUI.SmallRight`。
- **物品的顏色**：不要把整塊底或整行字染色。
  - 在名字底下刷一筆淡淡的墨（`MenuSkin.BrushStroke`，透明度約 0.4），或畫一條 3 px 的細條。
  - 亮色在牛皮紙上看不清楚，先壓深：用 `GameUI.OnPaper(color)`，或自己指定一個深色。
- **圖示**：
  - 彩色圖示用原本的顏色畫（`GUI.color = Color.white`）。
  - 白色的符號圖示要染成上面那個深色。
- **狀態**：
  - 不能用（沒有了、冷卻中、技能條不夠）時，整格 alpha 改成 0.45～0.55。
  - 冷卻進度或要花的格數，畫成字底下的一條細條：淡的底，加上實心的進度。
- **敵人、強敵的血條和蓄力條**：一律用 `EnemyBar.Draw`（斜邊條、深褐外框、白色的扣血殘影），名字用 `EnemyBar.Name`，大小乘 `EnemyBar.Scale`。不要自己畫長方形的條。
- **選單蓋住時不畫**：每個 `OnGUI` 第一行寫 `if (GameUI.OverlayOpen) return;`，不然會蓋在設定、暫停選單上面。
- **讀不到布時的退路**：用 `GameUI.OnPaperNow` 判斷。是 false 時改用原本的亮色字，免得在深色底上看不見。

## 3. 大小與位置

- 角落的介面一律包在 `using (GameUI.Hud())` 裡，裡面的座標用 HUD 單位（900p 為 1，再乘 1.2）。
  - 靠右、靠下的東西用 `GameUI.HudW` / `GameUI.HudH` 算位置，不要直接用 `Screen.width` / `Screen.height`。
- 道具格的標準尺寸：寬 220、高 40、間距 12、離邊 24。左上那排技能格高 32。
- 各區域的位置：

  | 位置 | 放什麼 |
  |---|---|
  | 左上 | 由上往下：血條、精力條、技能條 → 武器招式的圓（`MoveCooldownHud.ScreenBottom`）→ 技能 2 / 3 / 4 → 任務框（y = 150）。血條右邊是仙力模式的龍頭圓章（`SpiritPowerHud`，跟著血條的長度往右挪） |
  | 右下 | 道具格往上疊。弓箭格等疊在 `PlayerItems.HudTop` 上面。新物品就加進這一疊 |
  | 畫面下方中間 | 保留給 Boss 血條和對話框，不要放提示 |
  | 畫面上方中間（y ≈ 18） | 暫時的操作提示 |
  | 畫面中間 | 一次性的大提示，用 `GameUI.Banner` |

- 新的東西不能疊在既有的介面上。真的要放在同一區，就照上面的順序往下或往上排。

## 4. 新物品的檢查清單

- [ ] 底是 `GameUI.PaperPanel`，字是墨色或朱紅
- [ ] 按鍵用 `GameUI.Key`，名稱照目前的按鍵設定，鍵盤和手把都對
- [ ] 物品顏色只用一筆墨或一條細條表示
- [ ] 不能用時整格變淡，數量用完時數字是朱紅
- [ ] 在 `GameUI.Hud()` 裡，用 HUD 座標
- [ ] 不疊到其他介面，畫面下方中間沒有放東西
- [ ] 讀不到布時字也看得清楚
- [ ] 開設定或暫停選單時不會蓋在上面
