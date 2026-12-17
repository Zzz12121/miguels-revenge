# 最終更新資產與來源

## 製作環境
- Unity 6000.6.3f1，URP 與 Visual Effect Graph 17.6.0、Timeline 與 Cinemachine 6.6.0、Navigation 2.0.14、Input System 1.20.0。維持現有套件及渲染管線。
- Microsoft Store BlenderFoundation.Blender 5.3.1.0，透過 blender-launcher.exe -b --factory-startup 啟動。沒有安裝額外軟體。
- 參考圖文在專案上層 Inkbound_Town_V3 與 Inkbound_Town_Art_Pack。只用於風格分析，未作遊戲貼圖、天空盒或布景。網路資料只保留分析和連結。

## 既有來源
- 正式場景位於 Assets/_Project/Scenes，九個啟用項按 ProjectSettings/EditorBuildSettings.asset。主線為 MainMenu、JapaneseVillage、DojoArena_ArchitecturePreview、ForestIsland、InkboundTown_Exploration。Tutorial 與其他關卡維持。
- 城鎮由 Assets/_Project/Scripts/Editor/InkboundTownBuilder.*.cs 生成，執行階段邏輯在 Scripts/Level/InkboundTown。保留原先人物、毛筆、手持武器、城鎮生活、墨龍、法像、爆體和片尾。
- 掉落入口使用既有 Resources/ScenePortals/PF_ForestInkboundPortal。背包沿用 PlayerInventory 與 PlayerState。

## 最後匯出清單

新製 .blend 與 .py 源檔位於 Art/FinalChapter，執行期讀取 Assets/_Project/Resources/FinalChapter 同名 .inkfolio。共 18 冊，187 件網格，1,230,821 頂點，1,096,634 個三角面，包含 LOD、抽樣面及互斥關卡。這是原始網格加總，畫面上每幀的實際繪製量請看驗收文件。

| 檔名 | 生成程式 | 網格 | 頂點 | 三角面 | 用途 |
|---|---|---:|---:|---:|---|
| Blades | relics.py | 21 | 118714 | 77294 | 八型飛刃、歸宗巨劍與近戰曲面 |
| Brushwork | brushwork.py | 0 | 0 | 0 | 橫掃、點刺及回筆三組控制曲線 |
| Canopy | canopy.py | 11 | 168100 | 149492 | 竹木與沿街植被 |
| Courtyard | courtyard.py | 7 | 66751 | 50339 | 道場外院 |
| Currents | currents.py | 6 | 10770 | 20072 | 納氣、墨盾及葉片 |
| Dragon | dragon.py | 6 | 31575 | 38920 | 龍首、下頜、鬚爪、鱗脊 |
| Estuary | estuary.py | 12 | 63506 | 62168 | 漁村沿岸風物 |
| Landscape | hills.py | 9 | 141742 | 150222 | 遠山、樓閣、柳及古樹 |
| Lanes | sidewalls.py | 13 | 120893 | 74848 | 後巷、民宅、窗格和松 |
| Manuscript | manuscript.py | 8 | 25762 | 31282 | 無名卷軸、展卷動畫及圖示 |
| Quays | wharf.py | 10 | 80239 | 81402 | 橋、漁網、烏篷船和碼頭 |
| Riverfront | market.py | 31 | 152911 | 120352 | 河街、茶樓、店面和招牌 |
| Scatter | scatter.py | 6 | 481 | 540 | 葉瓣、碎岩及墨礫 |
| Stances | stances.py | 2 | 6221 | 6576 | 四段玩家戰技、蓮刃與取樣面 |
| Summit | summit.py | 13 | 56868 | 61800 | 門環、吊橋、島端坡板和斷岩 |
| Threshold | threshold.py | 4 | 44225 | 40446 | 兩座門樓與花牆 |
| Wares | wares.py | 17 | 88469 | 86002 | 店貨和器具 |
| Weavers | weavers.py | 11 | 53594 | 44879 | 漁村染布棚、盆景和門簾 |

## 重建及調校

在專案根目錄使用 PowerShell。以下以橋梁為例，其餘各冊選對應腳本。執行會重新匯出原始模型及 Unity 檔案。

```powershell
$blender = (Get-Command blender-launcher.exe).Source
& $blender --background --factory-startup --python-exit-code 2 --python "$PWD/Art/FinalChapter/summit.py"
```

- 共用 inktool.py 以 Blender Z 朝上、Y 朝前，轉為 Unity Y 朝上、Z 朝前。InkFolioImporter 將各網格建成子資產，保留頂點色、法線、切線、UV 和命名。近劍以護手為原點，正 Z 到劍尖。Brushwork 只匯出控制曲線。角色控制與展卷採每段 61 個取樣。字牌以本機標楷體轉幾何，未散布字型。
- 同一 Blender 指令可執行 papermill.py、diffusion.py、weathering.py、seals.py、spatter.py，依序產生紙墨、64 幀流體、石木裂隙、四枚按鍵筆印與 16 格墨滴。新增貼圖後使用 Unity 的 Tools/Inkbound Town/Final Chapter 下 Configure ink masks、Configure seals。展卷預製物使用 Bind manuscript。BoundScroll.prefab 和 Ink/Brocade.mat 為掉落與終局共用。InkboundTownInkSettings 的 volumeInk、inkDensity、currentStrength、bleedWidth 連動三維開關、墨濃、速度及暈寬。
- 音訊使用本機 Python、NumPy、SciPy 和 FFmpeg。先執行 `python Art/FinalChapter/resonance.py`，再執行 `python Art/FinalChapter/sounding.py`。以數學合成兩條立體聲樂曲、44 段單聲道短音效，含掌聲和 26 段甩墨、潑濺、穿紙及戰鬥擬音。Configure short effects 將短音效預讀為 PCM，長音軌保留壓縮。使用字卡和原創掌聲，未下載語音、配樂、模型或影片。
- 96×64×96 三維墨流由 InkTransport.compute、InkWakeVolume 及 InkDepth.shader 處理。沒有運算著色器時保留局部裁切和粒子回流。家具不另連一條長線。自製即時著色器放在 Resources/FinalChapter/Ink，既有城鎮的共用著色器在 VFX/InkboundTown/Shaders。
- [第一輪](Validation/FinalChapterJournal.md) 和 [後續歷次紀錄](Validation/FinalChapterIterations.md) 保留原始素材、資源設定、技術和每次重製數字。[參考筆記](REFERENCE_NOTES.md) 列出網路及本機視覺研究。

## 最新素材與證據

- 兩段終局加速均為 2.2 倍。依 resonance.py 的節拍重新生成 PaperSong 與 PineWind，與 InkboundFinale.FilmSeconds 配套。不是在遊戲內調整音高或全局時間。
- 故城老者筆勢再利用自製 Spatter、Suspension、Spindrift 與 Capillary。雨滴、飛墨及筆尖的顆粒各自模擬，不需要另裝套件。五龍沿用 Dragon 的脊身和頭顱，從骨架橫截面縮細，保留縱向間距。
- 版本庫的 Docs/Validation/FinalChapter 收錄 Game View 及遊戲相機的精選對照圖。完整實錄在本機 output/final-update/movies。實錄、測試存檔、Unity 快取及 Windows 執行檔均未加入交付。

- 12 月 17 日定版將 `Prefabs/NPC/PF_DojoMaster.prefab` 的 BossHealth、DojoMasterBoss 與 `Prefabs/Boss/PF_InkboundTown_Elder.prefab` 的 CalligraphyBossCombat 設為 22,500。靶場和黑龍的獨立數值不變。攔截時沿用自製碎墨、花瓣與短聲，教學和實戰共用 ScrollIcon。
- 本機複查採用 `Range-16-Brush.mp4`、`MountainDragon-Return.mp4` 與 `MountainDragon-Wide.mp4`。原影片留作比對，已清掉這些錄影的逐幀與未壓縮聲音暫存。
