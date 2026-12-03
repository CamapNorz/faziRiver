# 筏子溪六魚 v03：胸鰭貼圖修正

本版針對 01 粗首馬口鱲、02 臺灣石賓、05 吳郭魚的左右胸鰭，將整體側面投影改為局部鰭面平面對齊，並修補魚身殘留的原圖胸鰭影像。原 v02 及修正試作均保留於原資料夾。03、04、06 維持 v02。

主檔 `Fazi_River_Six_Fish_Collection_v03.blend` 已打包貼圖。開啟後使用 `00_SIX_FISH_REVIEW` 看六隻並排展示，`01_SOURCE_ASSETS_METRES` 各 Collection 保留各魚原始公尺尺寸。原始場景六魚在原點，可隔離 Collection 編輯。

修正沒有改動網格頂點、三角面或原 GameUV。每魚仍只有一個材質、一組 UV、一張 4K Base Color；六魚總計 42,714 三角面。模型仍為靜態，未綁骨或加入動畫。

Unity 資料夾包含六個 FBX、貼圖、材質、prefab 以及獨立 GUID，可與 v02 並存。將整個 Unity 資料夾改名 FaziRiverCollectionV03 後放入 Assets，保留 `.meta`，再把 Prefabs 中模型放入對應的 Vuforia ImageTarget。交付材質為 Built-in Standard；若專案使用 URP/HDRP，執行 `Tools > Fazi Fish > Build Materials and Prefabs V03` 重建相應材質。模型長軸 X、頭朝 -X、背朝 +Y。

物種、圖卡對照及其他製作紀錄參見 v02 的 README.md、SPECIES_AND_PROMPTS.json。此次沒有改動辨識圖卡，尚未進行 Vuforia 實機追蹤或手機效能測試。Unity 檢查結果見 Unity/UNITY_VALIDATION.txt。局部近照保存在 Previews，供檢查這次修正；低面數鰭邊與根部的幾何輪廓仍沿用先前模型。
