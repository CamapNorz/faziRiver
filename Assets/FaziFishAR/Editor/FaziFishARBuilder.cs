using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using FaziRiver.AR;

public static class FaziFishARBuilder
{
    const string Root="Assets/FaziFishAR";
    const string ScenePath=Root+"/Scenes/FaziRiver_FishAR.unity";
    static readonly string[] Ids={"01_Coarse_Head_Chub","02_Taiwan_Striped_Barb","03_Taiwan_Bitterling","04_Banarescu_Gudgeon","05_Nile_Tilapia","06_Leopard_Sailfin_Pleco"};
    static readonly string[] Names={"粗首馬口鱲","臺灣石賓","臺灣石鮒","巴氏銀鮈","吳郭魚","豹紋翼甲鯰"};
    static readonly string[] Latin={"Opsariichthys pachycephalus","Acrossocheilus paradoxus","Paratanakia himantegus","Squalidus banarescui","Oreochromis niloticus","Pterygoplichthys pardalis"};
    [InitializeOnLoadMethod] static void Queue()
    {
        EditorApplication.delayCall += ()=>
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if(File.Exists("FaziAR_ENABLE_VUFORIA.txt") && !File.Exists("FaziAR_VUFORIA_DONE.txt"))
            {
                bool available=AppDomain.CurrentDomain.GetAssemblies().Any(a=>a.GetType("Vuforia.VuforiaBehaviour")!=null);
                if(available && !SDKPresent())
                {
                    var target=UnityEditor.Build.NamedBuildTarget.Standalone;
                    string symbols=PlayerSettings.GetScriptingDefineSymbols(target);
                    if(!symbols.Split(';').Contains("FAZI_VUFORIA")) PlayerSettings.SetScriptingDefineSymbols(target,symbols+";FAZI_VUFORIA");
                    return;
                }
                if(SDKPresent()) { Build(); File.WriteAllText("FaziAR_VUFORIA_DONE.txt","Vuforia integration compiled and scene rebuilt."); return; }
            }
            if(File.Exists("FaziAR_BUILD_REQUEST.txt") && !File.Exists("FaziAR_BUILD_DONE.txt")) Build();
        };
    }
    [MenuItem("Tools/Fazi Fish AR/Build Scene")]
    public static void Build()
    {
        try
        {
            for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++)
                if(UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save the current scene before building the AR scene.");
            Directory.CreateDirectory(Root+"/Scenes");
            FaziFishCollectionSetupV03.Run();
            string[] images=Directory.GetFiles(Root+"/Targets","*.jpg").OrderBy(x=>x,StringComparer.Ordinal).ToArray();
            if(images.Length!=6) throw new Exception("Expected exactly six target images.");
            foreach(var p in images)
            {
                var ti=(TextureImporter)AssetImporter.GetAtPath(p);
                ti.textureType=TextureImporterType.Default; ti.isReadable=true; ti.mipmapEnabled=false;
                ti.textureCompression=TextureImporterCompression.Uncompressed; ti.maxTextureSize=2048;
                ti.npotScale=TextureImporterNPOTScale.None; ti.SaveAndReimport();
            }
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.66f,.71f,.82f);
            var camera=new GameObject("Preview Camera",typeof(Camera),typeof(AudioListener)).GetComponent<Camera>();
            camera.tag="MainCamera"; camera.transform.position=new Vector3(0,.14f,-.70f);
            camera.transform.LookAt(new Vector3(0,.025f,0)); camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color(.09f,.13f,.22f); camera.nearClipPlane=.01f; camera.farClipPlane=20; camera.fieldOfView=36;
            camera.rect=new Rect(.21f,.08f,.55f,.79f);
            var key=new GameObject("Soft Key",typeof(Light)).GetComponent<Light>(); key.type=LightType.Directional;
            key.intensity=1.7f; key.transform.rotation=Quaternion.Euler(38,-35,0); key.color=new Color(1,.91f,.82f);
            var fill=new GameObject("Blue Fill",typeof(Light)).GetComponent<Light>(); fill.type=LightType.Directional;
            fill.intensity=.8f; fill.transform.rotation=Quaternion.Euler(20,145,0); fill.color=new Color(.67f,.79f,1);
            var app=new GameObject("Fazi Fish AR",typeof(FaziFishARController)).GetComponent<FaziFishARController>();
            app.previewCamera=camera; app.fish=new FishTarget[6];
            app.habitatWaterShader=AssetDatabase.LoadAssetAtPath<Shader>(Root+"/Shaders/FaziRiverWater.shader");
            var preview=new GameObject("Offline Preview - no camera required");
            var targetRoot=new GameObject("Six Vuforia Augmentations - bound on startup");
            for(int i=0;i<6;i++)
            {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FaziRiverCollectionV03/Prefabs/"+Ids[i]+".prefab");
                if(!prefab)throw new Exception("Missing prefab "+Ids[i]);
                var pr=Fish(prefab,preview.transform,Ids[i]+" Preview",.34f,0);
                var pm=pr.AddComponent<FaziFishSwimmer>();pm.followPath=false;pm.tailAmplitude=.010f;pm.phase=i/6f;
                pr.SetActive(i==0);
                var ar=Fish(prefab,targetRoot.transform,Ids[i]+" Content",.16f,.025f); ar.SetActive(false);
                var am=ar.AddComponent<FaziFishSwimmer>();am.phase=i/6f;
                app.fish[i]=new FishTarget{id=Ids[i],displayName=Names[i],scientificName=Latin[i],image=AssetDatabase.LoadAssetAtPath<Texture2D>(images[i]),preview=pr,augmentation=ar};
            }
#if FAZI_VUFORIA
            var arCam=new GameObject("ARCamera - Vuforia - enable via AR button"); arCam.SetActive(false);
            var ac=arCam.AddComponent<Camera>(); ac.nearClipPlane=.01f; ac.farClipPlane=20;
            ac.clearFlags=CameraClearFlags.SolidColor; ac.backgroundColor=Color.black;
            arCam.AddComponent<Vuforia.VuforiaBehaviour>();
            app.arCamera=arCam;
#endif
            EditorSceneManager.SaveScene(scene,ScenePath);
            var builds=EditorBuildSettings.scenes.ToList();
            if(!builds.Any(s=>s.path==ScenePath)) { builds.Insert(0,new EditorBuildSettingsScene(ScenePath,true)); EditorBuildSettings.scenes=builds.ToArray(); }
            AssetDatabase.SaveAssets();
            File.WriteAllText("FaziAR_BUILD_DONE.txt","Scene built: "+ScenePath+"\n6 targets, 6 preview fish, 6 AR augmentations.\nVuforia SDK: "+SDKPresent()+"\nCamera tracking not tested.\n");
            Validate(); Selection.activeGameObject=app.gameObject;
            Debug.Log("Fazi Fish AR scene ready: "+ScenePath);
        }
        catch(Exception e){ File.WriteAllText("FaziAR_BUILD_ERROR.txt",e.ToString()); Debug.LogException(e); }
    }
    static GameObject Fish(GameObject prefab,Transform parent,string name,float length,float lift)
    {
        var pivot=new GameObject(name);pivot.transform.SetParent(parent,false);
        var model=(GameObject)PrefabUtility.InstantiatePrefab(prefab,pivot.transform);
        var renderers=model.GetComponentsInChildren<Renderer>();
        var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
        float factor=length/Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);
        model.transform.localScale*=factor;
        model.transform.localPosition-=bounds.center*factor;
        model.transform.localPosition+=Vector3.up*lift;
        return pivot;
    }
    static bool SDKPresent()
    {
#if FAZI_VUFORIA
        return true;
#else
        return false;
#endif
    }
    [MenuItem("Tools/Fazi Fish AR/Validate Scene")]
    public static void Validate()
    {
        var app=UnityEngine.Object.FindFirstObjectByType<FaziFishARController>();
        if(!app||app.fish.Length!=6)throw new Exception("Controller or six entries missing.");
        var report=new System.Text.StringBuilder();
        foreach(var f in app.fish)
        {
            if(!f.image||!f.image.isReadable||!f.preview||!f.augmentation||f.printedWidthMetres<=0)throw new Exception("Invalid target "+f.id);
            if(f.image.width>2048||f.image.height>2048)throw new Exception("Target too large "+f.id);
            foreach(var root in new[]{f.preview,f.augmentation})
                foreach(var r in root.GetComponentsInChildren<Renderer>(true))
                    if(!r.sharedMaterial||!r.sharedMaterial.mainTexture||r.sharedMaterial.shader.name!="Universal Render Pipeline/Lit")throw new Exception("Invalid material "+f.id);
            report.AppendLine("PASS "+f.id+" | "+f.image.name+" | readable RGB image | preview + AR model | URP material");
        }
        report.AppendLine("Vuforia installed: "+SDKPresent()+". Camera / license / physical tracking not tested.");
        File.WriteAllText("FaziAR_VALIDATION.txt",report.ToString()); Debug.Log(report.ToString());
    }
}
