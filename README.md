# 筏子溪 AR 守護員

這是筏子溪 AR 守護員的水下觀察改版：一套完整 Unity 專案，保留六種淡水魚、原圖卡、模型及既有 Asset GUID。這不是六個素材套件，也不是已上架的手機 App。

## 先看新版

1. 用 Unity Hub 加入專案根目錄（裡面有 Assets、Packages、ProjectSettings），使用 Unity **6000.6.2f1**。
2. 開啟 `Assets/FaziFishAR/Scenes/FaziRiver_FishAR.unity`，按 **Play**。先在圖鑑查看魚種，再按 **多卡示範**，不用相機。
3. 在示範畫面切換 2 張與 6 張，點魚查看介紹；可示範遮住一張卡與恢復。這是模擬追蹤，不是實際相機辨識。

畫面以水下觀察取代有泥巴外框的溪流模型；相機仍是 AR 的底圖。首次使用若想先熟悉操作，可不用啟用相機，直接看圖鑑或多卡示範。

繁中字型附在 `Assets/FaziFishAR/Resources`，每套字型的 OFL 與原作者聲明一併保留。

## 真實圖卡與 Vuforia

1. 真實鏡頭辨識：從 Vuforia 官方取得 **Vuforia Engine 11.4.4**，用 Unity Package Manager 的 Add package from tarball 安裝到自己的工作副本。請在 Vuforia Configuration 填入自己的有效 License Key；不要公開設定檔或 Key。
2. 安裝 SDK 後，在 Player Settings 的 Standalone Scripting Define Symbols 加回 **FAZI_VUFORIA**。專案原本的 Windows 實機流程使用 iPhone 的 DroidCam 畫面；確認電腦端已收到影像，再在 Unity 按「掃描」。
3. 先用兩張不同實體圖卡，在同一平面測試。離線多卡示範不是攝影機的辨識驗證。

Vuforia SDK、授權設定、Unity Cloud 專案識別、Library、Logs、QCAR 和暫存未收錄。Unity 樣板的 SampleScene 與教學導覽未收錄；主場景及其 Assets 均保留。請依素材的原始授權使用；Vuforia SDK 不隨本 repo 重新散布。
