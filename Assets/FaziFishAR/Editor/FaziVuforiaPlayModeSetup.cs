using System.IO;
using UnityEditor;

internal static class FaziVuforiaPlayModeSetup
{
    [InitializeOnLoadMethod] static void ApplyOnce()
    {
        EditorApplication.delayCall+=()=>
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || File.Exists("FaziAR_PLAYMODE_RESET_ENABLED.txt")) return;
            // The SDK keeps a native engine plus managed callbacks. Restore a
            // complete fresh scene/domain between tests, rather than carrying
            // observers and event subscriptions across fast Play Mode sessions.
            EditorSettings.enterPlayModeOptionsEnabled=false;
            File.WriteAllText("FaziAR_PLAYMODE_RESET_ENABLED.txt","Restored full domain and scene reload for repeated Vuforia Editor tests. Previous EditorSettings preserved in output/driver_fix_backup.\n");
        };
    }
}
