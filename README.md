# Miguel's Revenge（神使之復仇）

Unity 6000.6.3f1（URP）的水墨風第三人稱動作遊戲。主角在漁村醒來、失去記憶，一路跟道場的道人和霧海孤島的百足交手，最後和村民一起在海邊打倒黑龍。

完整的系統說明在 **[Docs/GAME_GUIDE.md](Docs/GAME_GUIDE.md)**。

## 開專案、開始玩

1. 用 Unity Hub 開這個資料夾，版本選 **6000.6.3f1**。
2. 開 `Assets/_Project/Scenes/MainMenu.unity` 按 Play，按「開始遊戲」後選一個存檔欄（空的欄位 = 新遊戲）。
   - 直接在 `JapaneseVillage` 按 Play 會先跳回主畫面。選單 **GeminiGrowUp > 主畫面 > 直接測試漁村** 打勾可以跳過，這樣不會存檔。
3. 存檔、戰鬥紀錄放在 `Application.persistentDataPath`，三個存檔欄各一份：`save_1~3.json`、`combat_history_1~3.json`。

## 遊戲流程

主畫面 → 選存檔 → **漁村**（`JapaneseVillage`）↔ **道場**（`DojoArena_ArchitecturePreview`）→ 吊橋 → **霧海孤島**（`ForestIsland`，打倒百足 → 工作人員名單 → 回漁村）

- **漁村**：跟村民對話、跑腿、釣魚、買賣、跟僧侶修行、到祠堂試煉，打開村長家後院的門就能去道場。
- **一輪一輪打 Boss**：道場的玄清道人 → 霧海孤島的百足 → 畫中河鎮的遊墨行者，打完算一輪，下一輪 Boss 血更多、打人更痛。
- **最後一戰**：跟老漁夫、女鐵匠、藥師、女書生、僧侶都說過話以後，大家到海邊集合，跟殭屍漁夫和黑龍決戰。
- **舊關卡**：沙漠（`Planet`）→ 維京村莊 → 地下城（`Floor02`），從 Game Over 或通關畫面的「重新開始」進去。

## 基本操作

| 動作 | 鍵盤滑鼠 | 手把 |
|------|----------|------|
| 攻擊（三段連擊） | 左鍵 | — |
| 舉盾：按一下衝撞，按住格擋 | 右鍵 | — |
| 轉視角 / 縮放 | 滑鼠 / 滾輪 | 右搖桿 |
| 互動 | E | A |
| 暫停（存檔、讀檔、設定） | Esc | Start |
| 小地圖 | M | — |

## 素材注意

這個 repo 是公開的，**付費素材不放進 git**，要用的人自己從 Asset Store 匯入：

- 黑龍（Heroic Fantasy Creatures - Black Dragon）、殭屍漁夫（Knife - Zombie Fisherman）放在 `Assets/_Project/Resources/Creatures/`。沒有的話不會出現黑龍和殭屍，海邊那一戰會退回成只打三波殭屍。
- Dynamic Bone 放在 `Assets/DynamicBone`。沒有的話頭髮、尾巴不會晃，其他照常。

## 資料夾

```
Assets/_Project/   遊戲內容：Scenes、Scripts、Prefabs、Materials、Models、Resources、ThirdParty（下載的素材包）
Art/               原始美術檔和產生器腳本（不會被 Unity 匯入）
Docs/              說明文件
```

自己做的東西放 `_Project` 底下對應的資料夾，下載的素材包整包放 `_Project/ThirdParty`。在 Unity 裡搬檔案（或連 `.meta` 一起搬），引用才不會斷。

## 文件

| 文件 | 內容 |
|------|------|
| [Docs/GAME_GUIDE.md](Docs/GAME_GUIDE.md) | 所有系統、關卡、村民、Boss 的詳細說明 |
| [Docs/CALLIGRAPHY_BOSS.md](Docs/CALLIGRAPHY_BOSS.md) | 道人（遊墨行者）的招式 |
| [Docs/DOJO_CALLIGRAPHY_ENCOUNTER.md](Docs/DOJO_CALLIGRAPHY_ENCOUNTER.md) | 道場的 Boss 戰 |
| [Docs/INKBOUND_TOWN_EXPLORATION.md](Docs/INKBOUND_TOWN_EXPLORATION.md) | 墨中故城（畫中河鎮） |
| [Docs/GAME_FEEL_OVERHAUL.md](Docs/GAME_FEEL_OVERHAUL.md) | 打擊手感的調整 |
