# 墨中故城｜分鏡、筆法與戰鬥參考

以下記錄觀察、轉化和可檢查的結果。標「方向」的影片僅依公開頁面或規格提供的說明，未將它們當成看過的片段。沒有將外部影音放入遊戲。

| 來源及依據 | 觀察與設計原則 | 實作與驗證 |
|---|---|---|
| 本地兩包，V3 街、河、俯視與細節 | 近處簷下布、梁、暖紙留白圍出人物，視線沿河岸碎橫筆消失在淡山。舊畫面則有通長白牆、重複屋形和孤立攤具 | P6 同一機位檢查垂簾、窗格、花枝、店面深度與街口明暗。河面照顧水線兩側的反射斷點 |
| [Phantom Blade Zero](https://www.youtube.com/watch?v=ZX1k0z2pPY0)，讀[開發手記](https://pbz.s-game.com/en-US/news/year-of-the-snake-trailer/) | 同伴形成一個攻擊單位，又有個別節拍。防守方需要真實的反應時間 | P3 外層繼續盤旋、抽出小隊依序切入，接筆時才偏折。P4 第三拍收筆後留下破綻 |
| [東方幻想預告](https://www.youtube.com/watch?v=VUlzltBX3Ac)、[終版預告](https://www.youtube.com/watch?v=pnSsgRJmsCc)，方向 | 大形體要有小比例參照與明確地面 | P3 巨劍取景保留屋脊與完整人物。檢查橋面深度及室內淨空 |
| [高速動作預告](https://www.youtube.com/watch?v=GL4tQAN-bCY)、[第二來源](https://www.youtube.com/watch?v=4mT1N4yIYUo)，方向 | 待勢、投射與回環分工，尾流傳達曲率與速度 | P2–3 自製異形飛劍和分層歷史筆帶。近景、空拍各檢視一次 |
| [燕雲十六聲](https://www.playstation.com/en-tw/games/where-winds-meet/)，讀[開發者動捕文章](https://blog.playstation.com/2025/09/25/how-where-winds-meets-wuxia-inspired-combat-turns-the-umbrella-into-a-weapon/) | 雙人同步捕捉動作與回應，器物的開合也在表演角色 | P3–4 以筆尖、下手握點與肩的關係定格擋節拍。劍尖抵達、手臂卸力、墨盾漣漪共用一個接觸時刻 |
| [Lost Soul Aside](https://www.youtube.com/watch?v=y1gEtCP2JIA)、[實機](https://www.youtube.com/watch?v=E9je8qOvVbw)，方向 | 快速連段仍需要看得清移動起終點 | P5 短衝刺保留方向，落腳後才准回斬，鏡頭不脫離敵我 |
| 讀[Sekiro 官方建議](https://blog.playstation.com/2019/03/22/sekiro-shadows-die-twice-tips-for-dark-souls-bloodborne-veterans/) | 攻防時機與失手的代價相互關聯 | P4–5 鎖定出手方向，分段驗證翻滾、落空後搖、有無命中回饋 |
| [河鎮](https://www.bilibili.com/video/BV1v5411p7gp/)、[御劍飛行](https://www.bilibili.com/video/BV1iM411o74k/)、[集群視覺](https://www.bilibili.com/video/BV1hGSNBWEBC/)，方向 | 中遠景的流向能用來交代高度和隊形 | P3 近處有重力感的攻防、屋頂上方交叉的墨流、天空緩慢的大弧。P6 仍以本地概念圖為美術基準 |
| [Gabriel Aguiar](https://www.youtube.com/watch?v=Er99e0OOBgc)，實看局部 | 約 1 分 37 秒見 Blender 開放曲面與水平分段，2 分 40 秒見 Unity 端特效物件。幾何、材質和掛點可以分開處理 | P2/P5 曲帶沿筆勢展 UV，起筆與收鋒有不同形狀，材質另做濕芯及飛白 |
| [Flex Unit](https://www.youtube.com/watch?v=uFd2GedLTnc)，章節方向 | 主形、細部與接觸回饋分層 | P4/P5 虛揮保留弧帶，實際命中才加墨滴、停頓與短震 |
| [Unity VFX Samples](https://github.com/Unity-Technologies/VisualEffectGraph-Samples)、[Timeline](https://unity.com/blog/engine-platform/how-to-use-timeline-signals)、[Cinemachine](https://github.com/Unity-Technologies/com.unity.cinemachine/blob/main/com.unity.cinemachine/Documentation~/CinemachineImpulse.md) | 連續條帶依歷史樣點排列。訊號發送者和接收者可分工，震動有來源與衰減 | P2–5 批次帶狀網格、單一狀態時鐘、指定節拍與震動減量，測跳過與死亡唯一性 |
| [渲染管線](https://docs.unity3d.com/Manual/render-pipelines-feature-comparison.html)、[Blender 背景模式](https://docs.blender.org/manual/en/latest/advanced/command_line/arguments.html)、[交換格式](https://docs.blender.org/manual/en/latest/addons/import_export/scene_fbx.html) | 實際執行環境決定網格、材質及動畫資料的轉換 | P2 使用既有 URP，測 Blender 5.3.1 匯出位置、法線、UV、色彩與動畫取樣，Unity 重建材質 |
| 玩家補充[墨龍片段](https://youtu.be/9Z-DNrxG5Qc)與[墨靈演示](https://www.bilibili.com/video/BV1BF411p71M/)，觀察播放畫面 | 前者 12–13 秒有墨屑飛離層霧，25–26 秒龍鱗的實邊和頸下破開的濃淡墨先後消退。後者 5:01–02 由近向遠露出底紋，5:09–10 筆鋒先碎、地面墨氣留得久 | P6 改為分離的濃墨、湍流薄霧與先後回聚。P4 龍身由鱗下不連續地逸出墨雲，判定仍對齊實形。只用於觀察 |
| [玩家補充的劍陣影片](https://www.bilibili.com/video/BV1XwNE6HE7N/)，檢視前 13 秒 | 1–3 秒的遠近差、5–6 秒的指尖聚焦和方向釋放、9 秒的近景巨物留出遠處小人物。先看懂誰發令，近物如風掃過時遠景仍指示方向 | P3 以本作指印操控八系飛劍，按實際會合時間從一把隨行到另一把，轉向時保持地標和目標在視線內 |
| 讀[《戰神》女武神戰鬥設計](https://blog.playstation.com/archive/2019/02/01/how-god-of-wars-nine-epic-valkyrie-boss-battles-were-created/)、[跨工作室戰鬥訪談](https://blog.playstation.com/2022/10/04/game-developers-explain-what-makes-god-of-war-2018s-combat-tick/)、[《臥龍》攻防](https://blog.playstation.com/?p=369890) | 讀取玩家位置和動作選擇不同威脅，起勢先交代應對方式，命中時再釋放。兩種距離招式能要求不同的應答 | P4 收筆承接橫掃、後撤可遇突送、貼近可遇回身轉筆。明確招式上限及攻後空檔，檢查翻滾與打中時機 |
| 讀[朴性厚導演訪談](https://www.creators-station.jp/interview/viva-movies/149330) | 描述在三維空間推演鏡頭如何從前一動作移到下一目標，保持打鬥位置關係 | P5 運鏡由預備姿勢帶出，跟隨斬向，命中時再短頓。畫面保留玩家和敵方預警，不重演作品的角色或分鏡 |
| 再看[《影之刃零》2:08、4:32–35](https://www.youtube.com/watch?v=ZX1k0z2pPY0&t=128s)、[《黑神話》3:08、3:13、3:25](https://www.youtube.com/watch?v=pnSsgRJmsCc&t=188s)，讀[《對馬戰鬼》開發團隊談特效](https://blog.playstation.com/?p=345372) | 前者突進的剪影崩為暗屑，俯衝後視線仍可穿過攻勢。後者下墜有零星紅點，接觸方向帶出細滴、大片碎物。開發團隊用腳步的方向和速度推動環境微粒 | P5 鍵 2 在腳掌和劍路兩側捲起青墨，3 用飛行的蓮瓣分段帶出旋流，4 讓大小墨礫先升再隨重心崩落。讓細滴和大塊有不同慣性，命中另起一簇 |
| [Smrvfx](https://github.com/keijiro/Smrvfx)、[StableFluids](https://github.com/keijiro/StableFluids)、[Mesh-to-SDF](https://github.com/Unity-Technologies/com.unity.demoteam.mesh-to-sdf)、[Curl noise 論文入口](https://doi.org/10.1145/1276377.1276435) | 表面位置和流場可分離。論文入口未取得全文 | P2/P6 保留骨架動態目標，以掃掠膠囊和小範圍渦流替代每人一套三維解算 |
| 讀[微距水墨攝影文章](https://petapixel.com/2017/05/01/hypnotizing-video-combines-ink-water-macro-slow-mo/) | 液體中的尺度不易辨識，小細節與濃度對比可形成空間 | P2/P6 以濃芯、絲狀尾端和稀邊建立近景層次，遠景縮減細絲 |

技術範例只作原理比較，沒有引入其套件、模型、腳本或媒體。版本與相容性以本機已安裝的套件和實測為準。
