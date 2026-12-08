using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using FaziRiver.AR;

[InitializeOnLoad]
public static class FaziRiverVerification
{
    static int stage,checks,errors;static double next;static StringBuilder report;
    static Vector3 previousPosition;
    const string Report="output/FaziLinkedRiver_Verification.txt";
    static FaziRiverVerification()
    {
        EditorApplication.playModeStateChanged+=state=>
        {
            if(state==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("FaziRiverVerify",false))
            {stage=checks=errors=0;report=new StringBuilder("Linked river and corrected +X fish-head verification\n");next=EditorApplication.timeSinceStartup+1;EditorApplication.update+=Tick;Application.logMessageReceived+=Log;}
            if(state==PlayModeStateChange.ExitingPlayMode){EditorApplication.update-=Tick;Application.logMessageReceived-=Log;}
        };
    }
    [MenuItem("Tools/Fazi Fish AR/Verify Linked River %#F7")]
    public static void Verify()
    {
        if(EditorApplication.isPlaying)return;
        HeadingEvidence();SessionState.SetBool("FaziRiverVerify",true);EditorApplication.isPlaying=true;
    }
    static void Check(bool pass,string label){if(!pass)throw new Exception(label);checks++;report.AppendLine("PASS "+label);}
    static void Log(string message,string stack,LogType type){if(type==LogType.Error || type==LogType.Exception){errors++;report?.AppendLine("ERROR "+message);}}
    static void Capture(string label)=>ScreenCapture.CaptureScreenshot(Path.GetFullPath("output/"+label+".png"));
    static void Tick()
    {
        if(!EditorApplication.isPlaying || EditorApplication.timeSinceStartup<next)return;
        var owner=UnityEngine.Object.FindAnyObjectByType<FaziFishARController>();if(!owner || !owner.exhibit)return;
        var ex=owner.exhibit;var river=ex.river;
        try
        {
            switch(stage++)
            {
                case 0:
                    owner.EnterSimulation();ex.labels=false;ex.cardSpacing=.32f;ex.SetSimulationCount(2);next=EditorApplication.timeSinceStartup+1.3;break;
                case 1:
                    Check(owner.TrackedCount==2 && river.VisibleCardCount==2,"two cards share one river");
                    Check(river.surfaces.Length==3 && System.Array.TrueForAll(river.surfaces,r=>r.enabled),
                        "one backdrop, one broad offline terrain and one drift batch");
                    Check(river.length>.40f,"open channel extends through both cards");
                    CheckWaterDepth(ex);
                    var queue=ex.presentations[0].renderers[0].sharedMaterial.renderQueue;
                    Check(river.surfaces[0].sharedMaterial.renderQueue<queue && river.surfaces[2].sharedMaterial.renderQueue>queue,
                        "atmosphere is behind the fish with a separate foreground drift layer");
                    Check(!owner.previewCamera.orthographic && owner.previewCamera.transform.position.y<FaziLinkedRiver.WaterLevel,
                        "offline perspective is within the water column, not above it");
                    CheckHabitatArt(river,owner.previewCamera,true);
                    Check(ex.presentations.TrueForAll(p=>p.habitat==null),"old circular pools are no longer instantiated");
                    previousPosition=ex.presentations[0].swimmer.transform.position;
                    Capture("FaziRiver_TwoCards");next=EditorApplication.timeSinceStartup+.35;break;
                case 2:
                    var fish=ex.presentations[0].swimmer;
                    var travel=fish.transform.position-previousPosition;
                    Check(travel.magnitude>.001f,"fish moves along river");
                    Check(Vector3.Dot(fish.transform.right,travel.normalized)>.96f,"actual +X head leads measured displacement");
                    for(int i=0;i<6;i++)CheckDeformation(ex.presentations[i].swimmer,i);
                    ex.SetSimulationCount(6);next=EditorApplication.timeSinceStartup+1.3;break;
                case 3:
                    Check(river.VisibleCardCount==6 && owner.TrackedCount==6,"six cards linked in one channel");
                    Check(river.cardOrder.Count==6,"river visits each card once");
                    foreach(var p in ex.presentations)
                    {
                        float nearest=float.PositiveInfinity;foreach(var point in river.centreline)nearest=Mathf.Min(nearest,Vector3.Distance(point,p.anchor.position));
                        Check(nearest<river.halfWidth*.8f,"river overlaps control card "+p.fish.id);
                    }
                    for(int sample=0;sample<80;sample++)
                    {
                        float s=sample*river.LoopLength/80;var p=river.LoopPoint(s);var d=(river.LoopPoint(s+.001f)-river.LoopPoint(s-.001f)).normalized;
                        var rot=FaziFishSwimmer.HeadRotation(d,river.up);
                        Check(Vector3.Dot(rot*Vector3.right,d)>.99f,"head follows sampled river tangent");
                        Check(Vector3.Dot(rot*Vector3.up,river.up)>.999f,"turn stays upright");
                        Check(!float.IsNaN(p.x) && !float.IsInfinity(p.z),"finite swim route");
                        Check(Vector3.Distance(river.LoopPoint(s-.001f),river.LoopPoint(s+.001f))<.012f,"no jump along sampled route");
                    }
                    Check(Vector3.Distance(river.LoopPoint(0),river.LoopPoint(river.LoopLength))<.00001f,"route wraps continuously without a teleport");
                    CheckWaterDepth(ex);
                    Capture("FaziRiver_SixCards");next=EditorApplication.timeSinceStartup+.6;break;
                case 4:
                    owner.SetTracked(owner.fish[0],false);next=EditorApplication.timeSinceStartup+1;break;
                case 5:
                    Check(owner.TrackedCount==5 && river.VisibleCardCount==5,"lost card removed after fade");
                    Check(!ex.presentations[0].fish.augmentation.activeSelf && ex.presentations[1].fish.augmentation.activeSelf,"one card loss preserves other fish");
                    Check(river.surfaces[0].enabled,"depth field remains visible for other cards");
                    owner.SetTracked(owner.fish[0],true);next=EditorApplication.timeSinceStartup+1;break;
                case 6:
                    Check(river.VisibleCardCount==6,"reacquired card rejoins river");
                    ex.habitats=false;next=EditorApplication.timeSinceStartup+.3;break;
                case 7:
                    foreach(var r in river.surfaces)Check(!r.enabled,"river display toggle works");
                    CheckHabitatArt(river,owner.previewCamera,false);
                    ex.habitats=true;ex.labels=false;ex.showInfo=false;ex.showSettings=false;
                    Check(errors==0,"zero runtime errors in final integration run");
                    report.AppendLine("PASS "+checks+" checks. Model +X head orientation also requires visual review of FaziFish_ImportedAxes.png. Synthetic tracking, not camera recognition or physical six-card testing.");
                    File.WriteAllText(Report,report.ToString());Debug.Log("Linked river verification PASS: "+checks+" checks.");
                    SessionState.SetBool("FaziRiverVerify",false);EditorApplication.update-=Tick;Application.logMessageReceived-=Log;break;
            }
        }
        catch(Exception e)
        {report.AppendLine("FAIL "+e);File.WriteAllText(Report,report.ToString());SessionState.SetBool("FaziRiverVerify",false);EditorApplication.update-=Tick;Application.logMessageReceived-=Log;Debug.LogException(e);}
    }
    static void CheckHabitatArt(FaziLinkedRiver river,Camera cam,bool enabled)
    {
        for(int i=0;i<2;i++)
        {
            var plant=river.transform.Find(i==0?"Offline freshwater foreground left":"Offline freshwater foreground right");
            Check(plant && plant.GetComponent<Renderer>().enabled==enabled,"near grass follows offline visual toggle");
            if(!enabled)continue;
            var mesh=plant.GetComponent<MeshFilter>().sharedMesh;
            Check(mesh.vertexCount>=280 && mesh.uv2.Length==mesh.vertexCount,"near grass has rooted tip deformation");
            float reach=i==0?float.NegativeInfinity:float.PositiveInfinity;
            foreach(var vertex in mesh.vertices)
            {
                // Allow the shader's maximum XZ sway in either direction.
                var edge=vertex+new Vector3(i==0?.018f:-.018f,0,.037f);
                float x=cam.WorldToViewportPoint(plant.TransformPoint(edge)).x;
                reach=i==0?Mathf.Max(reach,x):Mathf.Min(reach,x);
            }
            Check(i==0?reach<.34f:reach>.66f,"near plants preserve the middle fish corridor");
        }
        if(enabled)
        {
            var bed=river.surfaces[1].GetComponent<MeshFilter>().sharedMesh;
            Check(bed.vertexCount>14000 && bed.uv2.Length==bed.vertexCount,"distant plants, leaves and shell meshes in the open bed");
            Check(river.surfaces[2].GetComponent<MeshFilter>().sharedMesh.vertexCount==76*4,
                "single small drift batch; no opaque effect or additional live geometry");
        }
    }
    static void CheckWaterDepth(FaziFishExhibit exhibit)
    {
        var river=exhibit.river;
        var origin=river.centreline[0];
        var bed=river.surfaces[1].GetComponent<MeshFilter>();
        var field=river.surfaces[0].GetComponent<MeshFilter>();
        Check(bed.sharedMesh.bounds.size.x>8 && bed.sharedMesh.bounds.min.y<FaziLinkedRiver.SwimFloor-.06f,
            "submerged exhibit terrain extends far beyond the card path with no bank, channel or rim");
        Check(field.sharedMesh.vertexCount==4 &&
            field.transform.TransformPoint(field.sharedMesh.bounds.center).sqrMagnitude>2,
            "underwater optics is a distant camera backdrop, not a surface over the fish");
        foreach(var p in exhibit.presentations)
        {
            if(!p.tracked)continue;
            float roof=float.NegativeInfinity,baseY=float.PositiveInfinity;
            foreach(var filter in p.swimmer.GetComponentsInChildren<MeshFilter>())
                foreach(var vertex in filter.sharedMesh.vertices)
                {
                    float height=Vector3.Dot(filter.transform.TransformPoint(vertex)-origin,river.up);
                    roof=Mathf.Max(roof,height);baseY=Mathf.Min(baseY,height);
                }
            Check(baseY<=roof && roof<FaziLinkedRiver.WaterLevel-.004f &&
                baseY>FaziLinkedRiver.SwimFloor, p.fish.id+" entire animated mesh stays under the waterline and above swim floor");
        }
    }
    static void CheckDeformation(FaziFishSwimmer fish,int index)
    {
        fish.Initialize();fish.followPath=false;fish.EvaluateAt(0);
        var filters=fish.GetComponentsInChildren<MeshFilter>(true);var before=new Vector3[filters.Length][];
        float min=float.PositiveInfinity,max=float.NegativeInfinity;
        for(int f=0;f<filters.Length;f++)
        {
            before[f]=filters[f].sharedMesh.vertices;
            for(int v=0;v<before[f].Length;v++)
            {before[f][v]=fish.transform.InverseTransformPoint(filters[f].transform.TransformPoint(before[f][v]));min=Mathf.Min(min,before[f][v].x);max=Mathf.Max(max,before[f][v].x);}
        }
        fish.EvaluateAt(.17f);float head=0,tail=0;
        for(int f=0;f<filters.Length;f++)
        {
            var after=filters[f].sharedMesh.vertices;
            for(int v=0;v<after.Length;v++)
            {
                var p=fish.transform.InverseTransformPoint(filters[f].transform.TransformPoint(after[v]));float delta=Vector3.Distance(p,before[f][v]);
                float u=Mathf.InverseLerp(min,max,before[f][v].x);
                if(u>.8f)head=Mathf.Max(head,delta);if(u<.25f)tail=Mathf.Max(tail,delta);
            }
        }
        Check(tail>.0001f,"negative-X tail deforms, species "+index);
        Check(head<tail*.15f,"positive-X head stays stable, species "+index);
    }
    [MenuItem("Tools/Fazi Fish AR/Inspect Imported Fish Axes")]
    static void HeadingEvidence()
    {
        Directory.CreateDirectory("output");
        var original=SceneManager.GetActiveScene();var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(scene);
        RenderTexture rt=null;Texture2D image=null;
        try
        {
            var owner=UnityEngine.Object.FindAnyObjectByType<FaziFishARController>();
            var cam=new GameObject("Axis evidence camera",typeof(Camera)).GetComponent<Camera>();cam.transform.position=new Vector3(0,0,-2);cam.transform.rotation=Quaternion.identity;cam.orthographic=true;cam.orthographicSize=.27f;cam.cullingMask=1<<30;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.04f,.065f,.11f);
            var light=new GameObject("Evidence light",typeof(Light)).GetComponent<Light>();light.type=LightType.Directional;light.transform.rotation=Quaternion.Euler(40,-35,0);light.intensity=1.8f;light.cullingMask=1<<30;
            for(int i=0;i<owner.fish.Length;i++)
            {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FaziRiverCollectionV03/Prefabs/"+owner.fish[i].id+".prefab");
                var obj=UnityEngine.Object.Instantiate(prefab);foreach(var t in obj.GetComponentsInChildren<Transform>())t.gameObject.layer=30;
                var rs=obj.GetComponentsInChildren<Renderer>();var bounds=rs[0].bounds;foreach(var r in rs)bounds.Encapsulate(r.bounds);
                float factor=.22f/bounds.size.x;obj.transform.localScale*=factor;
                var centre=new Vector3((i%3-1)*.31f,i<3?.13f:-.11f,0);obj.transform.position=centre-bounds.center*factor;
                Label((i+1)+"  "+new[]{"Chub","Barb","Bitterling","Gudgeon","Tilapia","Pleco"}[i],centre+new Vector3(-.105f,.07f,0),Color.white,.0035f);
                Label("TAIL -X",centre+new Vector3(-.11f,-.065f,0),new Color(1,.68f,.28f),.0025f);
                Label("HEAD +X",centre+new Vector3(.018f,-.065f,0),new Color(.46f,.72f,1),.0025f);
            }
            rt=new RenderTexture(1500,800,24);cam.targetTexture=rt;cam.Render();var previous=RenderTexture.active;RenderTexture.active=rt;
            image=new Texture2D(1500,800,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1500,800),0,0);image.Apply();RenderTexture.active=previous;
            File.WriteAllBytes("output/FaziFish_ImportedAxes.png",image.EncodeToPNG());
        }
        finally
        {if(rt){rt.Release();UnityEngine.Object.DestroyImmediate(rt);}if(image)UnityEngine.Object.DestroyImmediate(image);SceneManager.SetActiveScene(original);EditorSceneManager.CloseScene(scene,true);}
    }
    static void Label(string text,Vector3 position,Color colour,float size)
    {
        var obj=new GameObject(text,typeof(TextMesh));obj.layer=30;obj.transform.position=position;
        var label=obj.GetComponent<TextMesh>();label.text=text;label.fontSize=40;label.characterSize=size;label.color=colour;
    }
}
