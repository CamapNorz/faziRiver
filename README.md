# 筏子溪 AR 守護員

這是 Fazi River Unity 專案的公開來源快照，保留原有專案腳本、場景、六魚模型、貼圖、圖卡、Unity 專案設定及 Assets GUID。這個版本不是六包作業交付，也未套用介面補丁。

## 開啟

1. 使用 Unity **6000.6.2f1**，在 Unity Hub 加入這個資料夾。首次開啟會還原 Unity Registry 相依套件（URP 17.6.0、Input System 1.20.0 等）。
2. 開啟 Assets/FaziFishAR/Scenes/FaziRiver_FishAR.unity。Play 後可先檢查離線魚類預覽或多卡示範。
3. 真實鏡頭辨識：從 Vuforia 官方取得 **Vuforia Engine 11.4.4**，用 Unity Package Manager 的 Add package from tarball 安裝到自己的工作副本。請在 Vuforia Configuration 填入自己的有效 License Key；不要公開設定檔或 Key。
4. 安裝 SDK 後，在 Player Settings 的 Standalone Scripting Define Symbols 加回 **FAZI_VUFORIA**。專案原本的 Windows 實機流程使用 iPhone 的 DroidCam 畫面；確認電腦端已收到影像，再在 Unity 按「啟用 AR」。
5. 先用兩張不同實體圖卡，在同一平面測試。離線多卡示範不是攝影機的辨識驗證。

Vuforia SDK、授權設定、Unity Cloud 專案識別、Library、Logs、QCAR 和暫存未收錄。Unity 樣板的 SampleScene 與教學導覽未收錄；主場景及其 Assets 均保留。請依素材的原始授權使用；Vuforia SDK 不隨本 repo 重新散布。
