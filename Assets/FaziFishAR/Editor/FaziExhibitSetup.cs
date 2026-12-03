using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using FaziRiver.AR;

[InitializeOnLoad]
public static class FaziExhibitSetup
{
    const string Report="output/FaziExhibit_Verification.txt";
    static FaziFishARController app;
    static int stage,checks;
    static double next;
    static StringBuilder result;
    static Vector3 firstPosition;static Vector3[] firstMesh;
    static int errorCount;
    static FaziExhibitSetup()
    {
        EditorApplication.delayCall+=Install;
        EditorApplication.playModeStateChanged+=state=>
        {
            if(state==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("FaziExhibitVerify",false))
            {stage=0;checks=0;errorCount=0;result=new StringBuilder("Fazi River exhibition integration verification\n");next=EditorApplication.timeSinceStartup+1;EditorApplication.update+=Tick;Application.logMessageReceived+=Log;}
            if(state==PlayModeStateChange.ExitingPlayMode){EditorApplication.update-=Tick;Application.logMessageReceived-=Log;}
        };
    }
    static void Install()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)return;
        var owner=UnityEngine.Object.FindAnyObjectByType<FaziFishARController>();
        if(!owner || owner.gameObject.scene.path!="Assets/FaziFishAR/Scenes/FaziRiver_FishAR.unity")return;
        if(File.Exists("FaziAR_EXHIBIT_INSTALLED.txt"))return;
        var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/FaziFishAR/Shaders/FaziRiverWater.shader");
        if(!shader)return;
        owner.habitatWaterShader=shader;EditorUtility.SetDirty(owner);
        EditorSceneManager.MarkSceneDirty(owner.gameObject.scene);EditorSceneManager.SaveScene(owner.gameObject.scene);
        File.WriteAllText("FaziAR_EXHIBIT_INSTALLED.txt","Exhibit runtime, fish facts, smoothing, habitat shader and multi-card interactions installed.\n");
        Debug.Log("Fazi exhibition installed. Tools > Fazi Fish AR > Verify Exhibition starts the offline integration check.");
    }
    [MenuItem("Tools/Fazi Fish AR/Verify Exhibition %#F9")]
    public static void Verify()
    {
        if(EditorApplication.isPlaying){Debug.LogWarning("Stop Play Mode before starting exhibition verification.");return;}
        SessionState.SetBool("FaziExhibitVerify",true);EditorApplication.isPlaying=true;
    }
    [MenuItem("Tools/Fazi Fish AR/Capture Exhibition %#F8")]
    public static void Capture()
    {if(EditorApplication.isPlaying)ScreenCapture.CaptureScreenshot(Path.GetFullPath("output/FaziExhibit_Manual.png"));}
    static void Log(string message,string stack,LogType type)
    {if(type==LogType.Error || type==LogType.Exception){errorCount++;result?.AppendLine("RUNTIME ERROR "+message);}}
    static void Check(bool value,string label)
    {if(!value)throw new Exception(label);checks++;result.AppendLine("PASS "+label);}
    static void Screenshot(string name)=>ScreenCapture.CaptureScreenshot(Path.GetFullPath("output/"+name+".png"));
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<next || !EditorApplication.isPlaying)return;
        try
        {
            app=UnityEngine.Object.FindAnyObjectByType<FaziFishARController>();
            if(!app || !app.exhibit)return;
            var ex=app.exhibit;
            switch(stage++)
            {
                case 0:
                    Check(ex.presentations.Count==6,"six independent presentations");
                    Check(app.habitatWaterShader && app.habitatWaterShader.isSupported,"water shader retained and supported");
                    for(int i=0;i<6;i++)
                    {
                        Check(FaziFishFacts.Get(i).url.StartsWith("https://fishdb.sinica.edu.tw/"),"species source "+i);
                        Check(ex.river && ex.river.surfaces.Length==3,"shared continuous river render surfaces "+i);
                    }
                    Screenshot("FaziExhibit_Preview");next=EditorApplication.timeSinceStartup+.6;break;
                case 1:
                    app.EnterSimulation();ex.SetSimulationCount(6);next=EditorApplication.timeSinceStartup+1.5;break;
                case 2:
                    Check(app.TrackedCount==6,"six simulated tracked targets");
                    foreach(var p in ex.presentations)Check(p.alpha>.99f && p.fish.augmentation.activeSelf,"all targets revealed independently");
                    firstPosition=ex.presentations[0].swimmer.transform.localPosition;
                    firstMesh=ex.presentations[0].swimmer.GetComponentInChildren<MeshFilter>().sharedMesh.vertices;
                    Screenshot("FaziExhibit_SixCards");next=EditorApplication.timeSinceStartup+.6;break;
                case 3:
                    var sw=ex.presentations[0].swimmer;
                    Check(Vector3.Distance(firstPosition,sw.transform.localPosition)>.001f,"natural path advances");
                    var vertices=sw.GetComponentInChildren<MeshFilter>().sharedMesh.vertices;bool deformed=false;
                    for(int i=0;i<vertices.Length;i++)if((firstMesh[i]-vertices[i]).sqrMagnitude>.00000001f){deformed=true;break;}
                    Check(deformed,"runtime tail and fin geometry animates");
                    foreach(var p in ex.presentations)
                    {
                        var swimmer=p.swimmer;
                        for(int sample=0;sample<12;sample++)
                        {
                            swimmer.EvaluateAt(sample*swimmer.lapSeconds/12);
                            Check(Vector3.Dot(swimmer.transform.up,Vector3.up)>.99f,"natural motion remains upright");
                            float low=float.PositiveInfinity;
                            foreach(var filter in swimmer.GetComponentsInChildren<MeshFilter>())
                                foreach(var v in filter.sharedMesh.vertices)low=Mathf.Min(low,p.anchor.InverseTransformPoint(filter.transform.TransformPoint(v)).y);
                            Check(low>.018f,"animated fish clears water and riverbed");
                        }
                    }
                    float held=FaziFishExhibit.FadeStep(1,false,.1f,.05f,.32f,.34f);
                    Check(held==1,"brief occlusion grace holds visibility");
                    Check(FaziFishExhibit.FadeStep(1,false,.5f,.1f,.32f,.34f)<1,"long loss fades out");
                    app.SetTracked(app.fish[0],false);next=EditorApplication.timeSinceStartup+1;break;
                case 4:
                    Check(ex.presentations[0].alpha==0 && !app.fish[0].augmentation.activeSelf,"lost target completely hides");
                    Check(app.TrackedCount==5 && ex.presentations[1].alpha>.99f,"one loss preserves the other five");
                    app.SetTracked(app.fish[0],true);next=EditorApplication.timeSinceStartup+1;break;
                case 5:
                    Check(ex.presentations[0].alpha>.99f,"reacquired target reveals again");
                    var away=FaziFishExhibit.SocialDisplacement(Vector3.zero,Vector3.zero,Vector3.zero,Vector3.zero,0,1,.2f);
                    var other=FaziFishExhibit.SocialDisplacement(Vector3.zero,Vector3.zero,Vector3.zero,Vector3.zero,1,0,.2f);
                    Check(away.sqrMagnitude>0 && Vector3.Dot(away,other)<0,"coincident fish receive opposite avoidance directions");
                    Check(FaziFishExhibit.SocialDisplacement(Vector3.zero,Vector3.one,Vector3.zero,Vector3.one,0,1,.2f)==Vector3.zero,"far cards do not interact");
                    ex.SetSimulationCount(2);ex.cardSpacing=.18f;ex.FocusFish(0);next=EditorApplication.timeSinceStartup+1;break;
                case 6:
                    Check(app.TrackedCount==2,"switch from six to two targets");
                    Check(ex.relation.Contains("河道"),"near cards show relationship context");
                    Screenshot("FaziExhibit_Info");next=EditorApplication.timeSinceStartup+.6;break;
                case 7:
                    ex.showInfo=false;ex.showSettings=true;next=EditorApplication.timeSinceStartup+.6;break;
                case 8:
                    Screenshot("FaziExhibit_Settings");
                    next=EditorApplication.timeSinceStartup+.6;break;
                case 9:
                    ex.interactions=false;ex.habitats=false;next=EditorApplication.timeSinceStartup+.5;break;
                case 10:
                    Check(ex.relation.Contains("已關閉"),"interaction switch applies");
                    foreach(var r in ex.river.surfaces)Check(!r.enabled,"habitat switch hides all generated surfaces");
                    app.EnterPreview();Check(!app.IsAR && !ex.simulating && app.TrackedCount==0,"return to preview resets tracking and camera mode");
                    ex.habitats=true;ex.interactions=true;ex.showSettings=false;ex.FocusFish(0);next=EditorApplication.timeSinceStartup+1;break;
                case 11:
                    Check(errorCount==0,"zero runtime errors during offline integration scenarios");
                    result.AppendLine("PASS "+checks+" checks. Simulated states only; no live camera recognition or physical six-card FPS assertion.");
                    File.WriteAllText(Report,result.ToString());Debug.Log(result.ToString());SessionState.SetBool("FaziExhibitVerify",false);EditorApplication.update-=Tick;Application.logMessageReceived-=Log;break;
            }
        }
        catch(Exception e)
        {result.AppendLine("FAIL "+e);File.WriteAllText(Report,result.ToString());SessionState.SetBool("FaziExhibitVerify",false);EditorApplication.update-=Tick;Application.logMessageReceived-=Log;Debug.LogException(e);}
    }
}
