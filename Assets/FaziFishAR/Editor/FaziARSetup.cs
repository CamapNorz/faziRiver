using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FaziARSetup
{
    [InitializeOnLoadMethod] static void Queue()
    {
        EditorApplication.delayCall+=()=>
        {
#if FAZI_VUFORIA
            if(!EditorApplication.isPlayingOrWillChangePlaymode && !File.Exists("FaziAR_CAMERA_CONFIGURED_V2.txt"))
            { Configure(); File.WriteAllText("FaziAR_CAMERA_CONFIGURED_V2.txt","Delayed Vuforia initialization; Webcam play mode; image tracking without device pose.\n"); }
#endif
        };
    }
    [MenuItem("Tools/Fazi Fish AR/Configure Webcam Mode")]
    public static void Configure()
    {
#if FAZI_VUFORIA
        var config=AssetDatabase.LoadAssetAtPath<Vuforia.VuforiaConfiguration>("Assets/Resources/VuforiaConfiguration.asset");
        if(!config) throw new System.InvalidOperationException("Open Window > Vuforia Configuration first.");
        var so=new SerializedObject(config);
        so.FindProperty("vuforia.delayedInitialization").boolValue=true;
        so.FindProperty("deviceTracker.autoStartTracker").boolValue=false;
        so.FindProperty("playmode.playModeType").intValue=(int)Vuforia.PlayModeType.WEBCAM;
        so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(config); AssetDatabase.SaveAssets();
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("Fazi AR: Webcam mode configured. Preview does not initialize Vuforia. Camera and license still require setup.");
#endif
    }
    [MenuItem("Tools/Fazi Fish AR/Open Vuforia Configuration")]
    public static void OpenConfiguration() { EditorApplication.ExecuteMenuItem("Window/Vuforia Configuration"); }
    [MenuItem("Tools/Fazi Fish AR/Capture Preview")]
    public static void CapturePreview()
    {
        if(!EditorApplication.isPlaying) { Debug.LogWarning("Enter Play Mode first."); return; }
        Directory.CreateDirectory("output");
        ScreenCapture.CaptureScreenshot(Path.GetFullPath("output/FaziFishAR_Preview.png"));
        Debug.Log("Preview screenshot requested: output/FaziFishAR_Preview.png");
    }
}
