using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using FaziRiver.AR;

public static class FaziFishSwimUpgrade
{
    const string ScenePath="Assets/FaziFishAR/Scenes/FaziRiver_FishAR.unity";
    const string ReviewPath="Assets/FaziFishAR/Scenes/FaziRiver_SwimReview.unity";
    [InitializeOnLoadMethod] static void Queue()
    {
        EditorApplication.delayCall+=()=>
        {
            if(!EditorApplication.isPlayingOrWillChangePlaymode && !File.Exists("FaziAR_SWIM_UPGRADE_DONE.txt")) Upgrade();
        };
    }
    [MenuItem("Tools/Fazi Fish AR/Upgrade Swimming and Multi-target")]
    public static void Upgrade()
    {
        try
        {
            if(EditorApplication.isPlaying)throw new Exception("Stop Play Mode first.");
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=ScenePath)throw new Exception("Open the FaziRiver_FishAR scene first.");
            var app=UnityEngine.Object.FindAnyObjectByType<FaziFishARController>();
            if(!app)throw new Exception("Missing AR controller.");
            foreach(string guid in AssetDatabase.FindAssets("t:Model",new[]{"Assets/FaziRiverCollectionV03/Models"}))
            {
                var importer=(ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                if(!importer.isReadable){importer.isReadable=true;importer.SaveAndReimport();}
            }
            for(int i=0;i<app.fish.Length;i++)
            {
                var f=app.fish[i];
                var swim=f.augmentation.GetComponent<FaziFishSwimmer>()??f.augmentation.AddComponent<FaziFishSwimmer>();
                swim.phase=i/6f;swim.hoverHeight=f.printedWidthMetres*.6f;
                swim.radiusX=f.printedWidthMetres*.10f;swim.radiusZ=f.printedWidthMetres*.16f;
                swim.lapSeconds=9+i*.7f;swim.tailFrequency=1.4f+i*.11f;
                var preview=f.preview.GetComponent<FaziFishSwimmer>()??f.preview.AddComponent<FaziFishSwimmer>();
                preview.followPath=false;preview.phase=i/6f;preview.tailAmplitude=.010f;
                EditorUtility.SetDirty(swim);EditorUtility.SetDirty(preview);
            }
#if FAZI_VUFORIA
            var config=AssetDatabase.LoadAssetAtPath<Vuforia.VuforiaConfiguration>("Assets/Resources/VuforiaConfiguration.asset");
            config.Vuforia.MaxSimultaneousImageTargets=app.fish.Length;EditorUtility.SetDirty(config);
#endif
            if(app.arCamera)
            {
                var camera=app.arCamera.GetComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
            }
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            BuildReview(app);Verify(app);
            File.WriteAllText("FaziAR_SWIM_UPGRADE_DONE.txt","Swimming and native-resolution UI added. Simultaneous image target cap set to 6.\n");
            Debug.Log("Fazi AR swimming / multiple-image-target upgrade completed.");
        }
        catch(Exception e){File.WriteAllText("output/FaziFish_SwimUpgrade_ERROR.txt",e.ToString());Debug.LogException(e);}
    }
    static void BuildReview(FaziFishARController app)
    {
        var main=SceneManager.GetActiveScene();
        var review=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
        SceneManager.SetActiveScene(review);
        var cam=new GameObject("Review Camera",typeof(Camera),typeof(AudioListener)).GetComponent<Camera>();
        cam.tag="MainCamera";cam.orthographic=true;cam.orthographicSize=.45f;
        cam.transform.position=new Vector3(0,.85f,-1.05f);cam.transform.LookAt(new Vector3(0,.03f,.02f));
        cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.045f,.07f,.13f);cam.nearClipPlane=.01f;
        var light=new GameObject("Review Light",typeof(Light)).GetComponent<Light>();light.type=LightType.Directional;light.intensity=1.6f;
        light.transform.rotation=Quaternion.Euler(50,-35,0);
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.68f,.72f,.8f);
        Directory.CreateDirectory("Assets/FaziFishAR/ReviewMaterials");
        for(int i=0;i<6;i++)
        {
            var target=new GameObject("Offline Card "+app.fish[i].id);target.transform.position=new Vector3((i%3-1)*.29f,0,(i<3?.20f:-.20f));
            var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);quad.name="Reference Card";quad.transform.SetParent(target.transform,false);
            quad.transform.localRotation=Quaternion.Euler(90,0,0);
            var image=app.fish[i].image;quad.transform.localScale=new Vector3(.20f,.20f*image.height/image.width,1);
            string path="Assets/FaziFishAR/ReviewMaterials/"+app.fish[i].id+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Unlit"));AssetDatabase.CreateAsset(mat,path);}
            mat.mainTexture=image;if(mat.HasProperty("_Cull"))mat.SetFloat("_Cull",0);quad.GetComponent<Renderer>().sharedMaterial=mat;
            var content=UnityEngine.Object.Instantiate(app.fish[i].augmentation,target.transform,false);content.name=app.fish[i].displayName+" Swimming";
            content.SetActive(true);
        }
        new GameObject("Offline Review Label",typeof(FaziFishReviewLabel));
        EditorSceneManager.SaveScene(review,ReviewPath);SceneManager.SetActiveScene(main);EditorSceneManager.CloseScene(review,true);
        AssetDatabase.SaveAssets();
    }
    [MenuItem("Tools/Fazi Fish AR/Verify Swimming and Multi-target")]
    public static void VerifyMenu(){Verify(UnityEngine.Object.FindAnyObjectByType<FaziFishARController>());}
    static void Verify(FaziFishARController app)
    {
        var report=new StringBuilder("Swimming verification: sampled animation geometry, heading and independent tracking state.\n");
        int checks=0;
        foreach(var entry in app.fish)
        {
            var clone=UnityEngine.Object.Instantiate(entry.augmentation);clone.SetActive(false);clone.transform.SetParent(null,false);
            var swimmer=clone.GetComponent<FaziFishSwimmer>();
            try
            {
                swimmer.Initialize();
                swimmer.naturalMotion=false; // Baseline orbit test; exhibit verifier tests natural motion separately.
                Vector3 first=Vector3.zero;bool moved=false,bent=false;
                var filter=clone.GetComponentInChildren<MeshFilter>(true);var original=filter.sharedMesh.vertices;
                for(int frame=0;frame<=48;frame++)
                {
                    float time=frame*swimmer.lapSeconds/48f;swimmer.EvaluateAt(time);
                    var position=clone.transform.localPosition;
                    if(frame==0)first=position;else if((position-first).sqrMagnitude>.0001f)moved=true;
                    if(position.y<swimmer.hoverHeight-swimmer.bobHeight-.0001f)throw new Exception("Hover failed "+entry.id);
                    if(Mathf.Abs(position.x)>swimmer.radiusX+.0001f || Mathf.Abs(position.z)>swimmer.radiusZ+.0001f)throw new Exception("Orbit escaped "+entry.id);
                    float angle=(time/swimmer.lapSeconds+swimmer.phase)*Mathf.PI*2;
                    var tangent=new Vector3(-swimmer.radiusX*Mathf.Sin(angle),0,swimmer.radiusZ*Mathf.Cos(angle)).normalized;
                    if(Vector3.Dot(clone.transform.TransformDirection(Vector3.right),tangent)<.99f)throw new Exception("Fish swims backwards "+entry.id);
                    if(Vector3.Dot(clone.transform.up,Vector3.up)<.99f)throw new Exception("Fish flips upside-down "+entry.id);
                    float lowest=float.PositiveInfinity;
                    var sampled=filter.sharedMesh.vertices;
                    foreach(var vertex in sampled)lowest=Mathf.Min(lowest,filter.transform.TransformPoint(vertex).y);
                    if(lowest<.02f)throw new Exception("Fish intersects target plane "+entry.id+" at "+time+" s: y="+lowest);
                    if(frame==12){var deformed=filter.sharedMesh.vertices;for(int v=0;v<original.Length;v++)if((original[v]-deformed[v]).sqrMagnitude>.0000001f){bent=true;break;}}
                    checks+=5;
                }
                if(!moved || !bent)throw new Exception("Animation missing "+entry.id);
                report.AppendLine("PASS "+entry.id+": full loop, above card, forward-facing, runtime tail deformation.");checks+=2;
            }
            finally{UnityEngine.Object.DestroyImmediate(clone);}
        }
        foreach(var f in app.fish)app.SetTracked(f,true);
        if(app.TrackedCount!=6)throw new Exception("Cannot hold six independent tracked states.");checks++;
        app.SetTracked(app.fish[0],false);
        if(app.TrackedCount!=5 || !app.fish[1].tracked)throw new Exception("Losing one target affected others.");checks++;
        foreach(var f in app.fish)app.SetTracked(f,false);
        report.AppendLine("PASS independent six-target state and one-target loss. Synthetic state check, not physical Vuforia recognition.");
        report.AppendLine("PASS total checks: "+checks+". Physical multi-card recognition and measured FPS remain to be tested.");
        File.WriteAllText("output/FaziFish_Swimming_Verification.txt",report.ToString());Debug.Log(report);
    }
    [MenuItem("Tools/Fazi Fish AR/Open Offline Swim Review")]
    public static void OpenReview()
    { if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(ReviewPath); }
    [MenuItem("Tools/Fazi Fish AR/Open AR Scene %#F10")]
    public static void OpenAR()
    { if(!EditorApplication.isPlaying && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(ScenePath); }
}
