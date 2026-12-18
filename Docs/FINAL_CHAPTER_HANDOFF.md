# 墨中故城與萬劍歸宗｜組員與 Agent 交接

## 2026-12-18　關卡模式

主畫面與新手教學結束選單都能開啟「關卡模式」。暫停後可重新挑戰或重新選關。每次直接選關都從大刀、滿箭、治癒與精力藥水各兩瓶開始，切換武器鍵依序換成弓與小刀、長槍、大刀。

| 選項 | Unity 場景 | 起始狀態 |
| --- | --- | --- |
| 道場 | `DojoArena_ArchitecturePreview` | 站在大門前自行推門。戰敗後回到門前。 |
| 橋上 | `ForestIsland` | 從吊橋出發，石碑尚未點亮，百足仍在場。 |
| 墨中故城 | `InkboundTown_Exploration` | 百足已倒下，入口可拾取卷軸。墨跡引路和老者戰照常觸發。 |

`GameManager.StartStageGame` 只接受表中三個場景。`SaveSystem.StageSlot` 為 -2，進度和戰鬥紀錄只保留在記憶體。關卡模式和快速遊戲共用 `FullLoadout`，不會清除快速存檔或寫入三個正式欄位。

## 2026-12-18　故城引路、百足重試與快速遊戲

- `InkboundTownEncounter.Approach.cs` 和 `InkSeepage.cs` 沿西岸到市街鋪設地面墨跡。玩家走入街道後，老者穿過牌坊跑到後方廣場，轉身等玩家走近。引路期間保護老者，開戰時解除並淡出墨跡，戰鬥仍可遍及全城。
- `Checkpoint.cs`、`Residence.cs` 和 `BossHealth.cs` 讓玩家在石碑或漁村屋內被褥周圍 4 公尺每秒回復 20% 最大生命。交戰、暫停、載入及死亡時不回復。石碑只亮一次，休息可重複使用。戰鬥封鎖沒有距離限制。
- `IslandCycle.cs`、`VillageReturn.cs` 和 `GameManager.cs` 在孤島死亡重試時先套用進場資料、安置到已啟用石碑旁的路面、補滿生命精力與已取得的藥水，最後自動存檔。未抵達石碑時從橋上重來。有座標的手動存檔優先回到原位。
- `SkeletonCentipedeBossAI.cs` 在硬直、停用或腳本重載後接回遺失的攻擊流程。死亡、暫停、硬直或技能執行中不重啟。檢查時留意 `FightActive`、`brain`、`stunRoutine` 和 `SkillBusy`。擊敗後仍由 `IslandCycle`、`CentipedeCredits` 接續符印。
- 快速遊戲以 `SaveSystem.QuickSlot` 隔離。切換武器鍵依序換大刀、弓與小刀、長槍。治癒及精力藥水各兩瓶，舊快速存檔依持有上限補足資格。讀檔、換武器和進新場景不補已用掉的藥或箭。一般欄位保留自身武器、弓解鎖、箭數和背包。開新局或讀檔清除四招蓄能，一般換場保留。

以下為 12 月 17 日大型更新的基準紀錄。

更新日 2026-12-17。整合基準 `421110ce`，含團隊弓技、百足分身及平衡調整。這輪遊戲變更為 `ad237449`。文末依 Git 列出新增與修改檔案，含共用系統和驗收工具。

**這輪共 534 個檔案**，含本文件與 Unity 的 .meta。遊戲與驗收提交新增 463、修改 70，交接提交再新增本文件。[完整程式差異](https://github.com/Zzz12121/miguels-revenge/compare/421110ce...ad237449)。第一、二、三關沒有另外改造。請保留既有存檔、個人按鍵和隊友的套件設定，不需要安裝新套件。

## 先知道這五件事

1. 正式路徑為 `JapaneseVillage → DojoArena_ArchitecturePreview → ForestIsland → InkboundTown_Exploration → JapaneseVillage`。專案保留九個啟用場景。靶場使用編輯器原場景 `VFX_VoidRend_Bocchi`。
2. 持劍的 **1** 仍是蓄力加左鍵虛空連斬。持弓的 **1** 保留團隊弓技。**2** 踏風可再按回斬、**3** 墨蓮兩拍、**4** 斷嶽下劈接裂浪。消耗 3、6、10 格。先確認角色武器、氣量、綁鍵和目前是否正在瞄準。
3. 道場半血逃跑。百足勝利後地面拾取無名卷軸，預設 **E**，可改鍵。漏撿可在城內補拾。故城老者生命跨到 **5%** 才覺醒，停在該值是預期行為。按 **R** 後自動到回村與片尾。空白鍵或 Enter 可略過。動作鎖、受擊、瞄準、浮空、對話、暫停與讀圖時都會拒絕。
4. 玩家與老者正常走位仍受地面及建物阻擋。老者攻擊與終局飛劍可穿屋牆及植被，穿出位置有墨孔和飛濺。家具、居民、商品可以穿過，會散墨回流。巨筆結束後仍保留實體及生活路線。
5. 靶場 **F6** 依序展示老者 16 招，**Shift + F6** 反向，**F7** 重播，**F8** 原展示，**F5** 完整展卷，**F9** 直接從爆卷起拍，**F10** 停止及還原。關閉 K 設定和瞄準後再試。靶場不產生道具、不寫擊殺與結局。

## 這次改到哪些玩法

| 系統 | 實際操作和結果 | 除錯時注意 |
|---|---|---|
| 玩家 1、格擋與彈反 | 鍵盤按住 1，蓄滿瞄準後左鍵。持弓走團隊的弓大招。格擋、彈反、推力、減傷、反擊和專屬特效依 `421110ce`。 | `PlayerCombat.cs` 與原版相同。故城專用受擊潑墨在格擋成功時繞回原有回饋。新增戰技有自己的防禦判定，不觸發盾反獎勵。 |
| 2 踏風、回斬 | 扣 3 格，冷卻 1.66 秒。朝移動方向突進，左上出現「回斬」時再按 2，第二斬免費。兩段施放時都無敵、免控，沿途打散飛行攻擊，斬中前方敵人會將其擊飛。 | 踏風與回斬在空地的目標位移為 2.4、2.9 公尺，離地高度為 0.68、0.9 公尺。回斬墨滴向前掃，與刀鋒共用單次命中判定。老者的腳下位置走地面碰撞與導航，模型和毛筆一起抬升。 |
| 3 墨蓮 | 扣 6 格，冷卻 3.81 秒。施放時無敵、免控。五瓣護身，打散碰到的飛行攻擊與追擊蝙蝠。末拍向前合擊命中才會拉近敵人。 | 依實際花瓣軌跡判定。最多回拉 3.1 公尺，計算時留出 1.35 公尺間距。兩招都沿用百足本體與分身的僵直規則。普通敵人依地形與碰撞調整位移。 |
| 4 斷嶽 | 扣 10 格，冷卻 6.42 秒。朝前重劈再推出裂浪。免控、防硬直、承受真實傷害，可被打死。 | `SwordFootwork` 隔離控制和受擊動作，`SetSkillInvulnerability` 僅給 2、3。翻滾取消、死亡、停用、跨場景均應釋放。 |
| 中斷與攔截 | 2、3 造成有效傷害時可斷老者起手。已發出的攻擊保留，直到劍路或花瓣真的碰上。 | `CalligraphyEncounterControl.ReceiveSwordArt`、`InkboundBrushArts.Winding`、`InkboundSpace.Across`。保留領域、巨筆事件、瞬移途中和結局的流程保護。玩家進入道場領域後沿用原技能限制。 |
| 技能蓄能 | 普攻每命中一個目標，大招和 2、3、4 各加 1 格，各存 10 格。施放只扣該招。滿格依序放踏風、回斬、墨蓮，三招分別剩 7、4、10 格。大招仍可用。 | `SkillGauge.Value` 與 `Ready` 只看大招。戰技用 `Pips`、`CanAfford` 和 `SpendPips`。技能下方的刻度顯示各自存量，金線標出一次消耗。大招已滿時仍能替戰技蓄能。 |
| 新手訓練 | 39 項：共通操作 22、大刀 7、弓與小刀 5、長槍 4、實戰 1。教學自動補滿各招。弓連段、繞背斬一次最多累積 2 格。 | `Level/Tutorial/TutorialDirector.cs`。大刀的踏風需實際接回斬，接著是墨蓮與斷嶽。卷軸在共通操作裡，用真實綁鍵試按。只預覽提示，不寫背包、勝利或存檔。 |
| 百足與傳送 | 百足死亡後撿卷，再靠近符印按互動進城。離場只讓顯示模型沉入，實體留在地面。抵達用故城出生點。 | `ForestInkboundPortal.Acquire / RestoreVisual / Release`。已移除抵達前 18m 高空落下的流程。未調低地圖死亡高度。 |
| 血量及卷軸 | 首輪 22,500，11,250 逃入畫，1,125 覺醒。連續兩拍金光和卷軸輕顫，右下持續顯示「卷軸感應到一縷劍意」與按鍵。 | 原版 15,000 × 1.5。兩個正式 Prefab 與 `DojoMasterBoss.cs` 已同步。後續輪用 `BossRematch.HealthScale`，5% 以當輪最大值計算。門檻要求玩家主動按下使用鍵，提前按鍵不會排隊。 |
| 翻滾與武器連段 | 翻滾鍵依玩家綁定。翻滾、攻擊、翻滾仍能接繞背斬。跳劈、繞背斬、弓與槍的招式不能在其他招式暫停角色動畫時接手。 | 一旦翻滾有位移且成功扣除精力，`ThirdPersonController.UpdateRoll` 會恢復意外停用的 `PlayerVisualAnimator`。新招起手共用 `PlayerSkillAvailability.CanStartWeaponMove`，避免結束時把動畫還原成停用。 |
| 老者與畫中世界 | 故城 16 招以抬筆、墨霧、墨滴與穿出時的飛濺傳達方向，移除跑條、牽線和塑膠白芯。領域墨龍錯開近身時間，掠過後游出再迴轉，沒有等待、蓄力與預警圈。龍身維持深墨色，穿過玩家時保持完整。 | 游動看 `PaintingDragonSwim`，姿勢與用墨看 `CalligraphyRiverSpirit`、`InkDragonRig`。故城繼續使用自己的散墨遮罩。`CalligraphyPaintingWorld.BuildSheets` 展開六面宣紙，`BuildSupport` 只建立碰撞面。領域內不複製外場地面或玩家膠囊。 |
| 水墨與終局 | 家具與居民依接觸位置散成墨滴、薄霧和流體，再向移動中的原形收攏。展卷後老者瞬步，玩家劍指引導劍陣，飛劍交接視角，破盾、巨劍、掌心鼓掌、自動返回與片尾。 | 角色和牆面碰撞保留。終局瞬步及攻防局部加速 2.2 倍。場景沒有被固定廣場綁死。 |

**飛行攻擊的接點**　`VFX/FinalChapter/PlayerInkArts.Contact.cs` 的 `ScatterIncoming` 做相對運動掃掠。一般飛墨、百足遠程彈、俯衝蝙蝠、敵船箭和火球在觸發傷害前呼叫它。故城的飛刃、俯衝墨龍、落雨和回潮分別在 Forms、Flight、Wash 內處理。道場的光束、墜印和前方墨浪以各自生效位置判斷。新增投射物應在套傷害或爆炸前處理，成功後結束該次攻擊，避免同一幀再次命中。近身兵器和已留在地上的殘墨不屬於飛行彈。

**輸入與教學**　一般關卡看玩家自己的綁定。預設鍵盤 E 互動、R 展卷。這台電腦互動已改 C。Xbox 配置的展卷與互動共用 Y，附近有可互動物件時先互動。PS4 配置預設十字右展卷，技能 2–4 沿用可自訂欄位，手把未綁定時可到設定分配。F5–F10 只用於開發靶場，不會在主線或新手訓練誤觸。

## 出問題時先查哪裡

下表路徑相對於 `Assets/_Project/Scripts`。城內檔案在 `Level/InkboundTown`，新戰技與演出組件在 `VFX/FinalChapter`。有些類別拆成多個 partial 檔案，搜尋類別名可找齊。

| 症狀 | 第一個檢查點 | 下游、相依與不變條件 |
|---|---|---|
| 過橋卡住、扶索錯位、漁村在 Hierarchy 看不到新景物 | `Wayside.Enter`、`Wayside.Summit.cs` 的 `Gangway` | 只處理三個場景的 Single 載入。島端 19 片補板、兩個承重斜面。查 SuspensionBridge 下的 Planks、Ropes、BridgePost 和 Summit 資產。道場端查 BridgeToForestIsland。漁村併批在 `Editor/VillageHouseBatches.cs`，只處理播放和建置時的場景副本。 |
| 百足死後沒掉卷、撿兩次 | `Level/ForestInkboundPortal.cs` → `UnknownScrollPickup.OfferAtFeet` | 掉落在百足鑽回後的既有流程。背包用 `PlayerInventory` 的 `UnknownScroll`，由 `PlayerItems` 顯示和觸發。進城及重試由 `RecoverItem` 檢查物件與旗標。 |
| 5% 不覺醒、瞬殺、讀檔多一隻老者 | `InkboundTownEncounter` → `Boss/BossHealth.SurvivalFloor` → `InkboundFinale.ObserveHealth` | 扣血與 SetHealth 都先套保底，其他頭目預設為零。只在正式故城流程建置終局。查看 OnDamaged、Awaken、AfterRetry。 |
| R 無反應、按一次開兩次 | `Core/InputBindings.cs`、`Player/PlayerItems.cs` → `InkboundFinale.TryActivate`、`Commit` | 新增列舉 UseScroll 在末尾。Commit 先鎖狀態再清玩家技能，控制、鏡頭和無敵由 Release 清理。弓瞄準與 BowVolleyCinematic 期間不能消耗卷軸。 |
| 重複扣卷、重播爆體、結局後卡黑 | `InkboundFinale.ResolveOnce` → `InkboundTownEncounter.Defeated` → `Level/CentipedeCredits.cs` | 唯一扣卷點先 Spend，再解除保底和 SetHealth(0)。保留 OnDied 原事件與老者爆體。重播、略過或相機腳本不得重送死亡。查看 `GameManager.SaveGame`、`BossRematch`、`StoryDialogue` 及 `VictoryCongratulations`。 |
| 老者不追、貼牆、出招無傷 | `InkboundTownEncounter`、`InkboundTownTactics`、`InkboundBrushArts.*` | 場景 NavMeshAgent 預設停用，等待尋路資料可用後再啟用、Warp。位移看 `InkboundSpace`、Travel。判定看 Forms、ShortForms、Flight、Wash、CalligraphyPlayerHitGate。碰撞、視效、聲音各有獨立路徑。 |
| 戰技不發動、切弓殘留、取消不順 | `Player/PlayerSkillAvailability.Start` 自動掛 `PlayerInkArts` | 檢查 `PlayerInkArts.cs` 的 Forms、輸入暫存、翻滾取消、`SkillGauge.SpendPips`、`PlayerInkArts.Contact`。回斬窗為 31 ≤ Frame < 53。1 維持原路徑，勿再開舊 VoidRendTargetingSkills 的 2–4 發招。共用整合處包含 MoveCooldownHud、TutorialDirector、ThirdPersonController、ThirdPersonCamera.SwordArts 和 PlayerHealth。 |
| 特效 / 音效重複、掉幀 | `InkPlayerPaint.Phrases`、`InkPlayerPaint.Grains`、`InkStripBatch`、`InkFoley` | 三招以粒子、殘影、瓣與碎岩表現。查技能的命中一次性事件、CalligraphyAttackContext、CombatCameraImpulse。音源在 Resources/FinalChapter/Sound，終局同步在 InkboundFinale.Sound。 |
| 水墨失效、家具不重構、巨筆後市場消失 | `InkboundTownInkSettings`、`InkboundEcho`、`InkPigmentWorld`、`InkSeepage` | 查接收器、`InkboundTownSweepDissolve`、`InkWakeVolume`、InkTransport.compute 和 InkDepth.shader。volumeInk、inkDensity、currentStrength、bleedWidth 分別控制啟用、濃度、速度和暈寬。穿牆看 InkPerforations、InkPassageMap 和 InkTears.hlsl。 |
| 劍指、鏡頭穿牆、劍尖落點、握筆 | `InkboundFinale.Screenplay`、`InkboundStage`、`InkStageCamera`、`InkSwordRelay` | 以現場合法落點編排，保留玩家位置。InkConfluence 處理展卷吸墨，InkSwordSign 控手指，InkSwordRiver 的 Command、Duel、Retort、Union、Rain 分管劍陣。CalligraphyFinalPose 和 CalligraphyShaft 是 CalligraphyBrushPresentation 的 partial。落筆與死亡動畫分開。 |
| 龍、掌聲、散場出錯 | `CalligraphyPaintingWorld`、`CalligraphyInkDragon`、`InkDragonRig`、`InkWelcome.*` | 道場第一階段保留原規則。居民依可達路徑移動，雙手骨架不足者行禮，日文及繁中字卡配掌聲，沒有日語配音。淡出次序查 InkboundFinale.Goodbye、Aftersong。 |
| 編輯器與實際場景長得不同 | `InkboundRiverfront.*`、`Wayside.*`、`Editor/InkFolioImporter.cs` | 以本版 Play Mode 為準。正式場景只修改故城水墨參數和老者 agent 初始開關，城鎮生成器也已同步。無須重建城鎮、重烤場景或安裝套件。 |

## 存檔與跨場景

| 欄位 | 生命週期 |
|---|---|
| `ink.scroll.carried` | 拾取寫入。RestoreCheckpoint 把持有量校正為一。成功擊殺時移除。 |
| `ink.scroll.awake` | 覺醒寫入。死亡重試與重載保留，成功擊殺移除。 |
| `ink.farewell.pending` | 擊殺後待回村。存檔落點指向漁村。返回中重載不重生故城老者。 |
| `ink.farewell.seen` | 片尾流程收束後記錄，清掉 pending。 |

`InkboundFinale.TransactionOpen` 期間阻止存出半套演出。正常遊戲沿用原存檔位置。驗收工具啟用時寫入證據資料夾下的 saves，排錯時請分開比較。舊存檔及個人綁鍵請保留。

## 終局的兩個時間基準

`InkboundFinale.Clock` 是用來對動作的時間碼。手臂、筆尖、攝影機、護盾、飛劍和接觸判定都讀它。實際播放的秒數改由 `InkboundFinale.FilmSeconds(t)` 換算。**若要改速度，請一起更新 `Art/FinalChapter/resonance.py` 的 bursts、tempo，並重製 PaperSong、PineWind。** 現行兩段皆為 2.2 倍。玩家劍指、飛劍接力和收尾保持原速。沒有調高全局時間。

| 事件 | 動作時間碼（秒） | 從按 R 算起的約略秒數 |
|---|---|---|
| 爆卷和老者瞬步 | 9.817、10.676–11.137 | 9.82、10.41–10.62 |
| 劍指、三劍交接 | 11.987、13.205–16.257 | 11.19、12.41–15.46 |
| 撥劍、盾擋、化墨、返身反擊與破盾 | 16.257–30.67 | 15.46–22.01 |
| 巨劍落地、咳墨、原死亡 | 39.50、42.52、45.50 | 30.84、33.93、36.91，含落地後 72ms 停頓 |

`InkboundFinale.Sound` 使用 DSP 播放時鐘。跳過與暫停需要保留 PauseScore、AlignSound、Release 的順序。靶場 F9 從爆卷前 .32 秒起拍，表中絕對秒數僅適用按 R 或 F5。

## 最快的重現方法

1. Unity `6000.6.3f1`，保留專案 URP 與套件版本。等匯入及編譯完成。正常開 MainMenu 或原靶場。若只想看終局，靶場 F9 即可。
2. 在專案根目錄開 PowerShell，以下例子啟動一次隔離的 Play Mode 驗證。需要此專案使用的 Unity CLI 連到**已開啟且未播放**的編輯器。執行前先保存手上的場景。自動操作會接管 Play Mode 輸入並在結束後退出播放。

```powershell
$case = 'cinema'
$out = Join-Path $PWD ("output/final-update/local-" + $case + "-" + (Get-Date -Format yyyyMMdd-HHmmss))
$path = $out.Replace('\','/')
$body = 'FinalChapterValidation.Run("' + $case + '","' + $path + '",840);return "started";'
unity command eval $body --project-path $PWD.Path --format json --timeout 120
```

3. 查看該次目錄的 `probe.txt`、`errors.txt`、`*.jpg`。預期 `DONE collectedErrors=0 timeScale=1`。非零時先看 FAIL、WATCHDOG 和例外堆疊。曾有編輯器 MCP 連線逾時，先確認是否真的來自遊戲。指令逾時請先檢查該次 probe 是否已經開始，以免重複啟動。
4. 本次最後調整只驗證 Editor，未附執行檔。若看到舊建置或過去的測試紀錄，以版本與執行時間區別。請先在這次提交的專案開 Play Mode。

| 案名 | 驗證目的 |
|---|---|
| `pilgrimage`、`brood`、`gangway` | 漁村推門到醒來、實打九千血百足與兩隻分身、孤島三條線雙向上落。快速主線會定位及調血，brood 另補氣及保護玩家。 |
| `regression` | 依序執行 missing、retry、cycle、reload、flow。另可跑 skip。 |
| `cinema`、`bridge`、`tea`、`far`、`vista` | 主街、橋、室內、分隔兩街、開闊處。查 measured、duel、pin、fallen brush、palms、scene cleanup。 |
| `skills`、`weapons`、`saberDefense`、`saberSchool`、`saber`、`saberChain`、`saberRate`、`saberLens`、`saberPace` | 原 1、弓劍互斥、攔截和防禦、教學、受擊和取消、接招、多幀率、鏡頭、效能。 |
| `domain`、`domainWide`、`pressure`、`tactics`、`library`、`through`、`evade`、`shortEvade` | 道場領域、老者節奏、全城、招式、穿牆、翻滾。量幀率時請避免同時錄製另一個 Unity 視窗。 |
| `relics`、`breath`、`paint`、`places`、`range` | 原創資產、吸收來源、故城巡檢、四個場景、驗收快捷鍵。range 需編輯器，靶場不在正式建置清單。 |

## 資產與實測證據

- [改造前後](Validation/FinalChapter/Town.jpg) 每列左為原版、右為新版。順序為俯視、主街、河岸、石橋、室內、側巷、廣場。兩輪採集方式不同，原版含部分 UI。
- [旅程與橋尾](Validation/FinalChapter/Journey.jpg)、[玩家三招和棋桌回流](Validation/FinalChapter/Brush.jpg)、[2.2 倍終局](Validation/FinalChapter/Duel.jpg) 都是 Unity 畫面。Windows 相機測試不含畫面最上層 UI。終局來自編輯器 Game View。
- [資產製作及清單](FINAL_UPDATE_ASSET_MANIFEST.md)、[進度和按鍵](FINAL_UPDATE_PROGRESS.md)、[驗收紀錄](FINAL_UPDATE_TESTS.md)、[設計研究](REFERENCE_NOTES.md)。Blender 的 .blend 和生成程式在 Art/FinalChapter，Unity 讀取 Resources/FinalChapter 的 .inkfolio、圖、聲音及 BoundScroll.prefab。編輯器利用 InkFolioImporter 產生子網格。若只玩或排錯，不必重跑 Blender。
- 實錄影片和執行紀錄保留在製作者本機，錄影用的逐幀暫存已陸續清掉。Git 內附重現工具與精選畫面。測試腳本只在編輯器或 FINAL_CHAPTER_CHECKS 參與編譯。



### 最後驗收和已知限制

- [新手訓練墨蓮課](Validation/FinalChapter/Tutorial.jpg) 與 [5% 卷軸提示](Validation/FinalChapter/Scroll.jpg) 是本版 Game View 實際畫面。
- `releaseRoute` 用時 258.51 秒。道場五龍、半血退場、孤島百足、撿卷、符印、故城、5% 展卷、片尾及回村醒來通過。傳送 0 死，命數 3 → 3。5.1% 尚未觸發，越線後停在 1,125 / 22,500。擊殺與扣卷各一次。結束後控制、相機、單一玩家及存檔正常。
- `tutorialMain` 用時 14.36 秒，教學四項走完。`finalGuard` 用時 16.49 秒，右鍵彈反 0 傷，普通格擋 10 點扣 3。2、3 分別打散飛墨與俯衝蝙蝠，兩次中斷老者起手。4 受擊後血量 100 → 92，能完整命中和解除動作鎖。這三趟沒有錄到錯誤，最後一次 Console 為 0 錯誤、0 警告。
- 快速主線為重現情境會調整位置和血量。其餘百足實戰、兩橋和五種終局位置的測試分開記錄。較早測到併行錄影、低幀率時，翻滾無傷但有一次沒記到兵器接觸。原條件單獨重跑三次通過。此次未窮舉各種裝備、手把改鍵和硬體組合。
- 早期 15,000 / 750 血量紀錄、舊版人物受擊中斷說明、`Range-16.mp4` 和 `MountainDragon.mp4` 都是歷史狀態。製作者本機在 `output/final-update/movies/` 留有 `Range-16-Brush.mp4`、`MountainDragon-Return.mp4`、`MountainDragon-Wide.mp4`、`ThreeForms.mp4`、`MarketInk.mp4`、`TenThousand.mp4`。手感與介面以目前專案為準。

## Git 檔案清單

對照基準 `421110ce36593d4878b5efe708d5fa1a00416aea`，遊戲提交 `ad2374497a57851e4f4b7c2f2b49676060d0b166`。下表不含另一次提交的 `Docs/FINAL_CHAPTER_HANDOFF.md`。A 是新增，M 是修改。含 Art 的 18 個 Blender 檔及 26 個製作腳本、Unity 執行期素材、驗收工具及精選圖。相同檔名的 .meta 請一起保留，避免場景和資產參照失效。

| 目錄 | 新增 | 修改 |
|---|---:|---:|
| `Art` | 44 | 0 |
| `Assets/_Project/Prefabs` | 0 | 2 |
| `Assets/_Project/Resources` | 188 | 0 |
| `Assets/_Project/Scenes` | 0 | 1 |
| `Assets/_Project/Scripts/Audio` | 0 | 4 |
| `Assets/_Project/Scripts/Boss` | 0 | 2 |
| `Assets/_Project/Scripts/Characters` | 0 | 3 |
| `Assets/_Project/Scripts/Core` | 0 | 7 |
| `Assets/_Project/Scripts/Editor` | 12 | 1 |
| `Assets/_Project/Scripts/Level` | 58 | 13 |
| `Assets/_Project/Scripts/Player` | 2 | 13 |
| `Assets/_Project/Scripts/VFX` | 93 | 21 |
| `Assets/_Project/Scripts/Validation.meta` | 1 | 0 |
| `Assets/_Project/Scripts/Validation` | 46 | 0 |
| `Assets/_Project/VFX` | 6 | 3 |
| `Docs` | 13 | 0 |
| 合計 | 463 | 70 |

```powershell
git diff --stat 421110ce ad237449
git -c core.quotepath=false diff --name-status 421110ce ad237449
git diff 421110ce ad237449 -- Assets/_Project/Scripts/Player Assets/_Project/Scripts/VFX/FinalChapter
```

<details>
<summary>展開 533 個檔案的完整相對路徑</summary>

```text
A	Art/FinalChapter/Blades.blend
A	Art/FinalChapter/Brushwork.blend
A	Art/FinalChapter/Canopy.blend
A	Art/FinalChapter/Courtyard.blend
A	Art/FinalChapter/Currents.blend
A	Art/FinalChapter/Dragon.blend
A	Art/FinalChapter/Estuary.blend
A	Art/FinalChapter/Landscape.blend
A	Art/FinalChapter/Lanes.blend
A	Art/FinalChapter/Manuscript.blend
A	Art/FinalChapter/Quays.blend
A	Art/FinalChapter/Riverfront.blend
A	Art/FinalChapter/Scatter.blend
A	Art/FinalChapter/Stances.blend
A	Art/FinalChapter/Summit.blend
A	Art/FinalChapter/Threshold.blend
A	Art/FinalChapter/Wares.blend
A	Art/FinalChapter/Weavers.blend
A	Art/FinalChapter/brushwork.py
A	Art/FinalChapter/canopy.py
A	Art/FinalChapter/courtyard.py
A	Art/FinalChapter/currents.py
A	Art/FinalChapter/diffusion.py
A	Art/FinalChapter/dragon.py
A	Art/FinalChapter/estuary.py
A	Art/FinalChapter/hills.py
A	Art/FinalChapter/inktool.py
A	Art/FinalChapter/manuscript.py
A	Art/FinalChapter/market.py
A	Art/FinalChapter/papermill.py
A	Art/FinalChapter/relics.py
A	Art/FinalChapter/resonance.py
A	Art/FinalChapter/scatter.py
A	Art/FinalChapter/seals.py
A	Art/FinalChapter/sidewalls.py
A	Art/FinalChapter/sounding.py
A	Art/FinalChapter/spatter.py
A	Art/FinalChapter/stances.py
A	Art/FinalChapter/summit.py
A	Art/FinalChapter/threshold.py
A	Art/FinalChapter/wares.py
A	Art/FinalChapter/weathering.py
A	Art/FinalChapter/weavers.py
A	Art/FinalChapter/wharf.py
M	Assets/_Project/Prefabs/Boss/PF_InkboundTown_Elder.prefab
M	Assets/_Project/Prefabs/NPC/PF_DojoMaster.prefab
A	Assets/_Project/Resources/FinalChapter.meta
A	Assets/_Project/Resources/FinalChapter/Blades.inkfolio
A	Assets/_Project/Resources/FinalChapter/Blades.inkfolio.meta
A	Assets/_Project/Resources/FinalChapter/BoundScroll.prefab
A	Assets/_Project/Resources/FinalChapter/BoundScroll.prefab.meta
A	Assets/_Project/Resources/FinalChapter/Brushwork.inkfolio
A	Assets/_Project/Resources/FinalChapter/Brushwork.inkfolio.meta
A	Assets/_Project/Resources/FinalChapter/Canopy.inkfolio
A	Assets/_Project/Resources/FinalChapter/Canopy.inkfolio.meta
A	Assets/_Project/Resources/FinalChapter/Courtyard.inkfolio
A	Assets/_Project/Resources/FinalChapter/Courtyard.inkfolio.meta
A	Assets/_Project/Resources/FinalChapter/Currents.inkfolio
A	Assets/_Project/Resources/FinalChapter/Currents.inkfolio.meta
A	Assets/_Project/Resources/FinalChapter/Dragon.inkfolio
A	Assets/_Project/Resources/FinalChapter/Dragon.inkfolio.meta
A	Assets/_Project/Resources/FinalChapter/Estuary.inkfolio
A	Assets/_Project/Resources/FinalChapter/Estuary.inkfolio.meta
A	Assets/_Project/Resources/FinalChapter/Ink.meta
A	Assets/_Project/Resources/FinalChapter/Ink/AssembledBreath.shader
A	Assets/_Project/Resources/FinalChapter/Ink/AssembledBreath.shader.meta
A	Assets/_Project/Resources/FinalChapter/Ink/Billow.png
A	Assets/_Project/Resources/FinalChapter/Ink/Billow.png.meta
A	Assets/_Project/Resources/FinalChapter/Ink/Brocade.mat
A	Assets/_Project/Resources/FinalChapter/Ink/Brocade.mat.meta
A	Assets/_Project/Resources/FinalChapter/Ink/BrushWard.shader
A	Assets/_Project/Resources/FinalChapter/Ink/BrushWard.shader.meta
A	Assets/_Project/Resources/FinalChapter/Ink/Capillary.shader
A	Assets/_Project/Resources/FinalChapter/Ink/Capillary.shader.meta
A	Assets/_Project/Resources/FinalChapter/Ink/ChasedInk.shader
A	Assets/_Project/Resources/FinalChapter/Ink/ChasedInk.shader.meta
A	Assets/_Project/Resources/FinalChapter/Ink/Cypress.png
A	Assets/_Project/Resources/FinalChapter/Ink/Cypress.png.meta
A	Assets/_Project/Resources/FinalChapter/Ink/DryCut.shader
A	Assets/_Project/Resources/FinalChapter/Ink/DryCut.shader.meta
A	Assets/_Project/Resources/FinalChapter/Ink/Footfall.shader
A	Assets/_Project/Resources/FinalChapter/Ink/Footfall.shader.meta
A	Assets/_Project/Resources/FinalChapter/Ink/InkDepth.shader
A	Assets/_Project/Resources/FinalChapter/Ink/InkDepth.shader.meta
A	Assets/_Project/Resources/FinalChapter/Ink/InkSight.hlsl
A	Assets/_Project/Resources/FinalChapter/Ink/InkSight.hlsl.meta
A	Assets/_Project/Resources/FinalChapter/Ink/InkTransport.compute
A	Assets/_Project/Resources/FinalChapter/Ink/InkTransport.compute.meta
A	Assets/_Project/Resources/FinalChapter/Ink/Porphyry.png
A	Assets/_Project/Resources/FinalChapter/Ink/Porphyry.png.meta
A	Assets/_Project/Resources/FinalChapter/Ink/Seepage.shader
A	Assets/_Project/Resources/FinalChapter/Ink/Seepage.shader.meta
A	Assets/_Project/Resources/FinalChapter/Ink/ShedSkin.shader
A	Assets/_Project/Resources/FinalChapter/Ink/ShedSkin.shader.meta
A	Assets/_Project/Resources/FinalChapter/Ink/Slate.png
A	Assets/_Project/Resources/FinalChapter/Ink/Slate.png.meta
A	Assets/_Project/Resources/FinalChapter/Ink/Spatter.png
A	Assets/_Project/Resources/FinalChapter/Ink/Spatter.png.meta
A	Assets/_Project/Resources/FinalChapter/Ink/Spindrift.shader
A	Assets/_Project/Resources/FinalChapter/Ink/Spindrift.shader.meta
A	Assets/_Project/Resources/FinalChapter/Ink/Suspension.hlsl
A	Assets/_Project/Resources/FinalChapter/Ink/Suspension.hlsl.meta
A	Assets/_Project/Resources/FinalChapter/Ink/Suspension.png
A	Assets/_Project/Resources/FinalChapter/Ink/Suspension.png.meta
A	Assets/_Project/Resources/FinalChapter/Ink/Swash.shader
A	Assets/_Project/Resources/FinalChapter/Ink/Swash.shader.meta
A	Assets/_Project/Resources/FinalChapter/Ink/Swirls.png
A	Assets/_Project/Resources/FinalChapter/Ink/Swirls.png.meta
A	Assets/_Project/Resources/FinalChapter/Ink/Underglaze.shader
A	Assets/_Project/Resources/FinalChapter/Ink/Underglaze.shader.meta
A	Assets/_Project/Resources/FinalChapter/Ink/Weathered.shader
A	Assets/_Project/Resources/FinalChapter/Ink/Weathered.shader.meta
A	Assets/_Project/Resources/FinalChapter/Ink/Xuan.png
A	Assets/_Project/Resources/FinalChapter/Ink/Xuan.png.meta
A	Assets/_Project/Resources/FinalChapter/Landscape.inkfolio
A	Assets/_Project/Resources/FinalChapter/Landscape.inkfolio.meta
A	Assets/_Project/Resources/FinalChapter/Lanes.inkfolio
A	Assets/_Project/Resources/FinalChapter/Lanes.inkfolio.meta
A	Assets/_Project/Resources/FinalChapter/Manuscript.inkfolio
A	Assets/_Project/Resources/FinalChapter/Manuscript.inkfolio.meta
A	Assets/_Project/Resources/FinalChapter/Quays.inkfolio
A	Assets/_Project/Resources/FinalChapter/Quays.inkfolio.meta
A	Assets/_Project/Resources/FinalChapter/Riverfront.inkfolio
A	Assets/_Project/Resources/FinalChapter/Riverfront.inkfolio.meta
A	Assets/_Project/Resources/FinalChapter/Scatter.inkfolio
A	Assets/_Project/Resources/FinalChapter/Scatter.inkfolio.meta
A	Assets/_Project/Resources/FinalChapter/ScrollIcon.png
A	Assets/_Project/Resources/FinalChapter/ScrollIcon.png.meta
A	Assets/_Project/Resources/FinalChapter/Seals.png
A	Assets/_Project/Resources/FinalChapter/Seals.png.meta
A	Assets/_Project/Resources/FinalChapter/Sound.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Aftershock.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Aftershock.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Boulder.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Boulder.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Breaker.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Breaker.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Bristle.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Bristle.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Coil.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Coil.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Divide.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Divide.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Drag.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Drag.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Flood.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Flood.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Gale.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Gale.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Leaves.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Leaves.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Loaded.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Loaded.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Paper.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Paper.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Pool.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Pool.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Rain.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Rain.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Run.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Run.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Seal.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Seal.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Sigh.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Sigh.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Spit0.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Spit0.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Spit1.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Spit1.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Spit2.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Spit2.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Spout.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Spout.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Storm.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Storm.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Surge.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Surge.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Thump.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Thump.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Touch0.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Touch0.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Touch1.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Touch1.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Touch2.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Touch2.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Wake.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Brush/Wake.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Chime.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Chime.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Clap0.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Clap0.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Clap1.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Clap1.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Clap2.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Clap2.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Clap3.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Clap3.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Clap4.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Clap4.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Clap5.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Clap5.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Clap6.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Clap6.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Clap7.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Clap7.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Fall.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Fall.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Gather.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Gather.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Hit.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Hit.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/PaperSong.ogg
A	Assets/_Project/Resources/FinalChapter/Sound/PaperSong.ogg.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Petal.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Petal.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/PineWind.ogg
A	Assets/_Project/Resources/FinalChapter/Sound/PineWind.ogg.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Silk.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Silk.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Tear.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Tear.wav.meta
A	Assets/_Project/Resources/FinalChapter/Sound/Windstep.wav
A	Assets/_Project/Resources/FinalChapter/Sound/Windstep.wav.meta
A	Assets/_Project/Resources/FinalChapter/Stances.inkfolio
A	Assets/_Project/Resources/FinalChapter/Stances.inkfolio.meta
A	Assets/_Project/Resources/FinalChapter/Summit.inkfolio
A	Assets/_Project/Resources/FinalChapter/Summit.inkfolio.meta
A	Assets/_Project/Resources/FinalChapter/Threshold.inkfolio
A	Assets/_Project/Resources/FinalChapter/Threshold.inkfolio.meta
A	Assets/_Project/Resources/FinalChapter/Wares.inkfolio
A	Assets/_Project/Resources/FinalChapter/Wares.inkfolio.meta
A	Assets/_Project/Resources/FinalChapter/Weavers.inkfolio
A	Assets/_Project/Resources/FinalChapter/Weavers.inkfolio.meta
M	Assets/_Project/Scenes/InkboundTown_Exploration.unity
M	Assets/_Project/Scripts/Audio/CalligraphyAudio.cs
M	Assets/_Project/Scripts/Audio/CombatMusic.cs
M	Assets/_Project/Scripts/Audio/GameAudioHost.cs
M	Assets/_Project/Scripts/Audio/PlayerSfx.cs
M	Assets/_Project/Scripts/Boss/BossHealth.cs
M	Assets/_Project/Scripts/Boss/DojoMasterBoss.cs
M	Assets/_Project/Scripts/Characters/SkeletonCentipede/SkeletonBat.cs
M	Assets/_Project/Scripts/Characters/SkeletonCentipede/SkeletonCentipedeAnimationPreview.cs
M	Assets/_Project/Scripts/Characters/SkeletonCentipede/SkeletonCentipedeRangedVfx.cs
M	Assets/_Project/Scripts/Core/AutoSave.cs
M	Assets/_Project/Scripts/Core/CombatLog.cs
M	Assets/_Project/Scripts/Core/ControlsSettingsMenu.cs
M	Assets/_Project/Scripts/Core/GameManager.cs
M	Assets/_Project/Scripts/Core/InputBindings.cs
M	Assets/_Project/Scripts/Core/SaveSystem.cs
M	Assets/_Project/Scripts/Core/StoryDialogue.cs
A	Assets/_Project/Scripts/Editor/FinalChapterCoverage.shader
A	Assets/_Project/Scripts/Editor/FinalChapterCoverage.shader.meta
A	Assets/_Project/Scripts/Editor/FinalChapterValidation.cs
A	Assets/_Project/Scripts/Editor/FinalChapterValidation.cs.meta
A	Assets/_Project/Scripts/Editor/FinalInkImport.cs
A	Assets/_Project/Scripts/Editor/FinalInkImport.cs.meta
A	Assets/_Project/Scripts/Editor/InkFolioImporter.cs
A	Assets/_Project/Scripts/Editor/InkFolioImporter.cs.meta
A	Assets/_Project/Scripts/Editor/InkRelicBuilder.cs
A	Assets/_Project/Scripts/Editor/InkRelicBuilder.cs.meta
M	Assets/_Project/Scripts/Editor/InkboundTownBuilder.V3Layout.cs
A	Assets/_Project/Scripts/Editor/VillageHouseBatches.cs
A	Assets/_Project/Scripts/Editor/VillageHouseBatches.cs.meta
M	Assets/_Project/Scripts/Level/BoatProjectile.cs
M	Assets/_Project/Scripts/Level/BossRematch.cs
M	Assets/_Project/Scripts/Level/CentipedeCredits.cs
M	Assets/_Project/Scripts/Level/ForestInkboundPortal.cs
M	Assets/_Project/Scripts/Level/InkboundStoryBeats.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkPigmentWorld.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkPigmentWorld.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkSeepage.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkSeepage.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkWelcome.Applause.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkWelcome.Applause.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkWelcome.Motion.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkWelcome.Motion.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkWelcome.Street.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkWelcome.Street.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkWelcome.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkWelcome.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundBrushArts.Flight.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundBrushArts.Flight.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundBrushArts.Forms.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundBrushArts.Forms.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundBrushArts.ShortForms.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundBrushArts.ShortForms.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundBrushArts.Travel.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundBrushArts.Travel.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundBrushArts.Wash.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundBrushArts.Wash.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundBrushArts.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundBrushArts.cs.meta
M	Assets/_Project/Scripts/Level/InkboundTown/InkboundDisturbanceSource.cs
M	Assets/_Project/Scripts/Level/InkboundTown/InkboundEcho.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundFinale.Aftersong.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundFinale.Aftersong.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundFinale.Goodbye.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundFinale.Goodbye.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundFinale.Screenplay.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundFinale.Screenplay.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundFinale.Sound.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundFinale.Sound.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundFinale.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundFinale.cs.meta
M	Assets/_Project/Scripts/Level/InkboundTown/InkboundGroundWash.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundGrounding.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundGrounding.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundRiverfront.District.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundRiverfront.District.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundRiverfront.Harbour.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundRiverfront.Harbour.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundRiverfront.Hills.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundRiverfront.Hills.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundRiverfront.Lanes.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundRiverfront.Lanes.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundRiverfront.Threshold.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundRiverfront.Threshold.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundRiverfront.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundRiverfront.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundSpace.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundSpace.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundSumi.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundSumi.cs.meta
M	Assets/_Project/Scripts/Level/InkboundTown/InkboundTownEncounter.cs
M	Assets/_Project/Scripts/Level/InkboundTown/InkboundTownInkSettings.cs
M	Assets/_Project/Scripts/Level/InkboundTown/InkboundTownSweepDissolve.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundTownTactics.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundTownTactics.cs.meta
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundTributaries.cs
A	Assets/_Project/Scripts/Level/InkboundTown/InkboundTributaries.cs.meta
M	Assets/_Project/Scripts/Level/InkboundTown/InkboundWaterReflection.cs
A	Assets/_Project/Scripts/Level/InkboundTown/UnknownScrollPickup.cs
A	Assets/_Project/Scripts/Level/InkboundTown/UnknownScrollPickup.cs.meta
M	Assets/_Project/Scripts/Level/Tutorial/TutorialDirector.cs
M	Assets/_Project/Scripts/Player/CombatCameraImpulse.cs
M	Assets/_Project/Scripts/Player/MoveCooldownHud.cs
M	Assets/_Project/Scripts/Player/PlayerHealth.cs
M	Assets/_Project/Scripts/Player/PlayerItems.cs
M	Assets/_Project/Scripts/Player/PlayerLoadout.cs
M	Assets/_Project/Scripts/Player/PlayerSkillAvailability.cs
M	Assets/_Project/Scripts/Player/PlayerWeaponPresenter.cs
M	Assets/_Project/Scripts/Player/RangeInputSettings.cs
M	Assets/_Project/Scripts/Player/SkillGauge.cs
M	Assets/_Project/Scripts/Player/ThirdPersonCamera.FullView.cs
M	Assets/_Project/Scripts/Player/ThirdPersonCamera.LockOn.cs
A	Assets/_Project/Scripts/Player/ThirdPersonCamera.SwordArts.cs
A	Assets/_Project/Scripts/Player/ThirdPersonCamera.SwordArts.cs.meta
M	Assets/_Project/Scripts/Player/ThirdPersonCamera.cs
M	Assets/_Project/Scripts/Player/ThirdPersonController.cs
M	Assets/_Project/Scripts/VFX/CalligraphyAttackContext.cs
M	Assets/_Project/Scripts/VFX/CalligraphyAvatarSettings.cs
M	Assets/_Project/Scripts/VFX/CalligraphyBossCombat.cs
M	Assets/_Project/Scripts/VFX/CalligraphyBossRangeTest.cs
M	Assets/_Project/Scripts/VFX/CalligraphyBossSkills.cs
M	Assets/_Project/Scripts/VFX/CalligraphyBrushPresentation.cs
M	Assets/_Project/Scripts/VFX/CalligraphyBrushWake.cs
M	Assets/_Project/Scripts/VFX/CalligraphyEncounterControl.cs
M	Assets/_Project/Scripts/VFX/CalligraphyInkAvatarUltimate.cs
M	Assets/_Project/Scripts/VFX/CalligraphyInkDragon.cs
M	Assets/_Project/Scripts/VFX/CalligraphyInkField.cs
M	Assets/_Project/Scripts/VFX/CalligraphyInkProjectile.cs
M	Assets/_Project/Scripts/VFX/CalligraphyPackageEffect.cs
M	Assets/_Project/Scripts/VFX/CalligraphyPaintingWorld.cs
M	Assets/_Project/Scripts/VFX/CalligraphyPlayerHitGate.cs
M	Assets/_Project/Scripts/VFX/CalligraphySkillSequence.cs
A	Assets/_Project/Scripts/VFX/FinalChapter.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/CalligraphyBossRangeTest.Gallery.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/CalligraphyBossRangeTest.Gallery.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/CalligraphyFinalPose.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/CalligraphyFinalPose.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/CalligraphyRiverSpirit.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/CalligraphyRiverSpirit.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/CalligraphyShaft.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/CalligraphyShaft.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkAfterimages.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkAfterimages.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkArms.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkArms.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkBladeBatch.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkBladeBatch.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkBrushMotion.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkBrushMotion.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkConfluence.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkConfluence.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkCraft.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkCraft.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkDragonRig.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkDragonRig.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkFoley.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkFoley.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkFolio.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkFolio.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkGesture.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkGesture.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkManuscript.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkManuscript.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkPassageMap.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkPassageMap.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkPerforations.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkPerforations.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkPlayerPaint.Grains.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkPlayerPaint.Grains.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkPlayerPaint.Phrases.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkPlayerPaint.Phrases.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkPlayerPaint.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkPlayerPaint.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkSkyCurtain.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkSkyCurtain.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkSlip.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkSlip.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkStageCamera.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkStageCamera.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkStance.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkStance.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkStripBatch.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkStripBatch.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkSwordRelay.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkSwordRelay.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkSwordRiver.Command.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkSwordRiver.Command.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkSwordRiver.Duel.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkSwordRiver.Duel.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkSwordRiver.Rain.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkSwordRiver.Rain.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkSwordRiver.Retort.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkSwordRiver.Retort.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkSwordRiver.Union.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkSwordRiver.Union.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkSwordRiver.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkSwordRiver.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkSwordSign.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkSwordSign.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkTrail.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkTrail.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkWakeStream.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkWakeStream.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkWakeVolume.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkWakeVolume.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkboundGiantBrush.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkboundGiantBrush.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/InkboundStage.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/InkboundStage.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/PlayerInkArts.Contact.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/PlayerInkArts.Contact.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/PlayerInkArts.Hud.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/PlayerInkArts.Hud.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/PlayerInkArts.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/PlayerInkArts.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/Wayside.Estuary.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/Wayside.Estuary.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/Wayside.Footfall.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/Wayside.Footfall.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/Wayside.Summit.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/Wayside.Summit.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/Wayside.Weavers.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/Wayside.Weavers.cs.meta
A	Assets/_Project/Scripts/VFX/FinalChapter/Wayside.cs
A	Assets/_Project/Scripts/VFX/FinalChapter/Wayside.cs.meta
M	Assets/_Project/Scripts/VFX/HitBloodSpray.cs
M	Assets/_Project/Scripts/VFX/PlayerHitFeedback.cs
M	Assets/_Project/Scripts/VFX/VictoryCongratulations.cs
M	Assets/_Project/Scripts/VFX/VoidRendSkillDemo.cs
M	Assets/_Project/Scripts/VFX/VoidRendTargetingSkills.cs
A	Assets/_Project/Scripts/Validation.meta
A	Assets/_Project/Scripts/Validation/FinalChapterBreath.cs
A	Assets/_Project/Scripts/Validation/FinalChapterBreath.cs.meta
A	Assets/_Project/Scripts/Validation/FinalChapterBrood.cs
A	Assets/_Project/Scripts/Validation/FinalChapterBrood.cs.meta
A	Assets/_Project/Scripts/Validation/FinalChapterBrushTest.cs
A	Assets/_Project/Scripts/Validation/FinalChapterBrushTest.cs.meta
A	Assets/_Project/Scripts/Validation/FinalChapterCinema.cs
A	Assets/_Project/Scripts/Validation/FinalChapterCinema.cs.meta
A	Assets/_Project/Scripts/Validation/FinalChapterCost.cs
A	Assets/_Project/Scripts/Validation/FinalChapterCost.cs.meta
A	Assets/_Project/Scripts/Validation/FinalChapterCoverage.cs
A	Assets/_Project/Scripts/Validation/FinalChapterCoverage.cs.meta
A	Assets/_Project/Scripts/Validation/FinalChapterCross.cs
A	Assets/_Project/Scripts/Validation/FinalChapterCross.cs.meta
A	Assets/_Project/Scripts/Validation/FinalChapterEvade.cs
A	Assets/_Project/Scripts/Validation/FinalChapterEvade.cs.meta
A	Assets/_Project/Scripts/Validation/FinalChapterGallery.cs
A	Assets/_Project/Scripts/Validation/FinalChapterGallery.cs.meta
A	Assets/_Project/Scripts/Validation/FinalChapterInkTest.cs
A	Assets/_Project/Scripts/Validation/FinalChapterInkTest.cs.meta
A	Assets/_Project/Scripts/Validation/FinalChapterMarket.cs
A	Assets/_Project/Scripts/Validation/FinalChapterMarket.cs.meta
A	Assets/_Project/Scripts/Validation/FinalChapterPainting.cs
A	Assets/_Project/Scripts/Validation/FinalChapterPainting.cs.meta
A	Assets/_Project/Scripts/Validation/FinalChapterPlaces.cs
A	Assets/_Project/Scripts/Validation/FinalChapterPlaces.cs.meta
A	Assets/_Project/Scripts/Validation/FinalChapterProbe.cs
A	Assets/_Project/Scripts/Validation/FinalChapterProbe.cs.meta
A	Assets/_Project/Scripts/Validation/FinalChapterRelics.cs
A	Assets/_Project/Scripts/Validation/FinalChapterRelics.cs.meta
A	Assets/_Project/Scripts/Validation/FinalChapterRenderCheck.cs
A	Assets/_Project/Scripts/Validation/FinalChapterRenderCheck.cs.meta
A	Assets/_Project/Scripts/Validation/FinalChapterRoute.cs
A	Assets/_Project/Scripts/Validation/FinalChapterRoute.cs.meta
A	Assets/_Project/Scripts/Validation/FinalChapterSaber.cs
A	Assets/_Project/Scripts/Validation/FinalChapterSaber.cs.meta
A	Assets/_Project/Scripts/Validation/FinalChapterSaberSchool.cs
A	Assets/_Project/Scripts/Validation/FinalChapterSaberSchool.cs.meta
A	Assets/_Project/Scripts/Validation/FinalChapterTactics.cs
A	Assets/_Project/Scripts/Validation/FinalChapterTactics.cs.meta
A	Assets/_Project/Scripts/Validation/FinalChapterTake.cs
A	Assets/_Project/Scripts/Validation/FinalChapterTake.cs.meta
A	Assets/_Project/Scripts/Validation/FinalChapterTimings.cs
A	Assets/_Project/Scripts/Validation/FinalChapterTimings.cs.meta
A	Assets/_Project/Scripts/Validation/FinalInkPassage.cs
A	Assets/_Project/Scripts/Validation/FinalInkPassage.cs.meta
A	Assets/_Project/VFX/InkboundTown/Shaders/InkTears.hlsl
A	Assets/_Project/VFX/InkboundTown/Shaders/InkTears.hlsl.meta
M	Assets/_Project/VFX/InkboundTown/Shaders/InkboundPaperSky.shader
M	Assets/_Project/VFX/InkboundTown/Shaders/InkboundRiver.shader
M	Assets/_Project/VFX/InkboundTown/Shaders/InkboundTownSurface.shader
A	Assets/_Project/VFX/InkboundTown/Shaders/SurfacePigment.hlsl
A	Assets/_Project/VFX/InkboundTown/Shaders/SurfacePigment.hlsl.meta
A	Assets/_Project/VFX/InkboundTown/Shaders/WetPaper.hlsl
A	Assets/_Project/VFX/InkboundTown/Shaders/WetPaper.hlsl.meta
A	Docs/FINAL_UPDATE_ASSET_MANIFEST.md
A	Docs/FINAL_UPDATE_PROGRESS.md
A	Docs/FINAL_UPDATE_TESTS.md
A	Docs/REFERENCE_NOTES.md
A	Docs/Validation/FinalChapter/Brush.jpg
A	Docs/Validation/FinalChapter/Duel.jpg
A	Docs/Validation/FinalChapter/Journey.jpg
A	Docs/Validation/FinalChapter/Scroll.jpg
A	Docs/Validation/FinalChapter/Town.jpg
A	Docs/Validation/FinalChapter/Tutorial.jpg
A	Docs/Validation/FinalChapterBuild.cs
A	Docs/Validation/FinalChapterIterations.md
A	Docs/Validation/FinalChapterJournal.md
```

</details>
