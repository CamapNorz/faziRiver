using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FaziRiver.AR
{
    [DefaultExecutionOrder(100)]
    public sealed class FaziFishExhibit : MonoBehaviour
    {
        public bool habitats=true, interactions=true, labels=true, showInfo=true, showSettings;
        public bool simulating {get;private set;}
        public int simulationCount=2;
        public float cardSpacing=.25f;
        public int focus;
        public string relation="平放多張圖卡，沿位置串接出一條河川。";
        public string qualityHint="保持完整圖卡入鏡、光線均勻，避免反光。";
        public float graceSeconds=.32f,fadeSeconds=.34f;
        public sealed class Presentation
        {
            public FishTarget fish;
            public Transform source,anchor;
            public FaziFishSwimmer swimmer;
            public FaziRiverHabitat habitat;
            public Renderer[] renderers;
            public float alpha,lostAt;
            public bool tracked,hasPose;
            public readonly AndroidPoseStabilizer mobilePose=new AndroidPoseStabilizer();
            public Color[][] baseColors;
        }
        public readonly List<Presentation> presentations=new List<Presentation>();
        public FaziLinkedRiver river {get;private set;}
        readonly List<Material> ownedMaterials=new List<Material>();
        readonly List<GameObject> simulationSources=new List<GameObject>();
        MaterialPropertyBlock block;
        FaziFishARController controller;
        Font font; GUIStyle heading,body,small,button;
        float scale=1,w,h; Vector2 infoScroll;
        Rect infoRegion,settingsRegion;
        Rect originalCameraRect;Vector3 originalCameraPosition;Quaternion originalCameraRotation;
        bool originalOrthographic;float originalOrthoSize,originalFov;
        Color ink=new Color(.035f,.055f,.10f,.97f),panel=new Color(.055f,.082f,.14f,.97f);
        Color accent=new Color(.21f,.43f,.83f),amber=new Color(.98f,.73f,.39f);
        public void Initialize(FaziFishARController owner)
        {
            controller=owner;focus=owner.selected;
            block=new MaterialPropertyBlock();
            FaziRiverHabitat.WaterShader=owner.habitatWaterShader;
            font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft JhengHei","Noto Sans CJK TC","Arial"},22);
            var cam=controller.previewCamera;originalCameraRect=cam.rect;originalCameraPosition=cam.transform.position;
            originalCameraRotation=cam.transform.rotation;originalOrthographic=cam.orthographic;originalOrthoSize=cam.orthographicSize;originalFov=cam.fieldOfView;
            foreach(var f in owner.fish)Ensure(f);
            var riverObject=new GameObject("Linked river - tracked cards form one channel");
            river=riverObject.AddComponent<FaziLinkedRiver>();river.Initialize(owner,this);
            owner.previewCamera.rect=new Rect(0,0,1,1);
        }
        Presentation Ensure(FishTarget f)
        {
            var existing=presentations.Find(p=>p.fish==f);if(existing!=null)return existing;
            int index=Array.IndexOf(controller.fish,f);
            var p=new Presentation{fish=f,swimmer=f.augmentation.GetComponent<FaziFishSwimmer>()};
            p.anchor=new GameObject(f.id+" Smoothed Presentation").transform;
            p.renderers=f.augmentation.GetComponentsInChildren<Renderer>(true);
            p.baseColors=new Color[p.renderers.Length][];
            for(int r=0;r<p.renderers.Length;r++)
            {
                var mats=p.renderers[r].sharedMaterials;p.baseColors[r]=new Color[mats.Length];
                for(int m=0;m<mats.Length;m++)
                {
                    mats[m]=new Material(mats[m]);MakeTransparent(mats[m]);ownedMaterials.Add(mats[m]);
                    p.baseColors[r][m]=mats[m].GetColor("_BaseColor");
                }
                p.renderers[r].sharedMaterials=mats;
            }
            f.augmentation.transform.SetParent(p.anchor,false);f.augmentation.SetActive(false);
            if(p.swimmer){p.swimmer.naturalMotion=true;p.swimmer.followPath=false;p.swimmer.lapSeconds=new[]{8.5f,12f,10f,13f,11f,18f}[index];p.swimmer.hoverHeight=index==5?.105f:.12f;p.swimmer.tailAmplitude=.0035f;}
            presentations.Add(p);return p;
        }
        public static void MakeTransparent(Material m)
        {
            if(m.HasProperty("_Surface"))m.SetFloat("_Surface",1);
            if(m.HasProperty("_Blend"))m.SetFloat("_Blend",0);
            m.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);m.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
            if(m.HasProperty("_ZWrite"))m.SetFloat("_ZWrite",0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType","Transparent");m.renderQueue=(int)RenderQueue.Transparent;
        }
        public void Bind(FishTarget f,Transform target){var p=Ensure(f);p.source=target;p.hasPose=false;p.mobilePose.Reset();}
        public void TrackingChanged(FishTarget f,bool tracked)
        {
            var p=Ensure(f);
            if(p.tracked==tracked)return;
            p.tracked=tracked;
            if(!tracked)p.lostAt=Time.unscaledTime;
            else if(p.source)
            {
                if(!p.hasPose || p.alpha<.01f){p.mobilePose.Reset();p.anchor.SetPositionAndRotation(p.source.position,p.source.rotation);p.hasPose=true;}
                p.fish.augmentation.SetActive(true);
            }
        }
        public static float FadeStep(float alpha,bool tracked,float elapsed,float delta,float grace,float duration)
        {return Mathf.MoveTowards(alpha,tracked || elapsed<grace?1:0,delta/Mathf.Max(.01f,duration));}
        public void HideAll()
        {
            foreach(var p in presentations){p.tracked=false;p.alpha=0;p.hasPose=false;p.mobilePose.Reset();p.fish.augmentation.SetActive(false);ApplyAlpha(p);}
            if(river)river.SetVisible(false,0);
        }
        void LateUpdate()
        {
            if(!controller)return;
            controller.previewCamera.rect=FaziPortraitFrame.PreviewCameraRect();
            if(simulating)UpdateSimulationPositions();
            foreach(var p in presentations)
            {
                p.alpha=FadeStep(p.alpha,p.tracked,Time.unscaledTime-p.lostAt,Time.unscaledDeltaTime,graceSeconds,fadeSeconds);
                if(p.tracked && p.source)
                {
                    float dt=Time.unscaledDeltaTime;
#if UNITY_ANDROID && !UNITY_EDITOR
                    if(controller.IsAR && !simulating && controller.arCamera)
                    {
                        // Filter relative to the camera so world-origin/camera jitter is not reintroduced at render time.
                        var camera=controller.arCamera.transform;
                        var rawPosition=camera.InverseTransformPoint(p.source.position);
                        var rawRotation=Quaternion.Inverse(camera.rotation)*p.source.rotation;
                        p.mobilePose.Step(rawPosition,rawRotation,p.fish.printedWidthMetres,dt);
                        p.anchor.SetPositionAndRotation(camera.TransformPoint(p.mobilePose.Position),camera.rotation*p.mobilePose.Rotation);
                    }
                    else
#endif
                    {
                        float blend=1-Mathf.Exp(-dt/.065f);
                        p.anchor.position=Vector3.Lerp(p.anchor.position,p.source.position,blend);
                        p.anchor.rotation=Quaternion.Slerp(p.anchor.rotation,p.source.rotation,blend);
                    }
                }
                if(p.alpha<=0 && !p.tracked)p.fish.augmentation.SetActive(false);
                p.anchor.localScale=Vector3.one*Mathf.Lerp(.92f,1,p.alpha);
                ApplyAlpha(p);
            }
            UpdateSocial();
            river.Tick(controller.IsAR,Time.time);
        }
        // Small pose changes settle slowly; deliberate motion catches up quickly.
        public static float AdaptivePoseBlend(float dt,float error,float quiet,float moving,float stableTime,float followTime)
        {
            float responsiveness=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(quiet,moving,error));
            return 1f-Mathf.Exp(-Mathf.Max(0f,dt)/Mathf.Lerp(stableTime,followTime,responsiveness));
        }
        // Median of three poses rejects isolated spikes; filter speed, not noisy position error.
        // Cutoffs are inspired by Casiez et al.'s One Euro filter (doi:10.1145/2207676.2208639).
        public sealed class AndroidPoseStabilizer
        {
            Vector3 newer,older,lastMedian,velocity,angularVelocity;
            Quaternion newerQ,olderQ,lastMedianQ;
            bool ready;
            public Vector3 Position { get; private set; }
            public Quaternion Rotation { get; private set; }
            public void Reset() { ready=false; }
            public void Step(Vector3 raw,Quaternion rawQ,float width,float elapsed)
            {
                if(!ready)
                {
                    older=newer=lastMedian=Position=raw;
                    olderQ=newerQ=lastMedianQ=Rotation=rawQ;
                    velocity=angularVelocity=Vector3.zero;
                    ready=true;
                    return;
                }
                if(elapsed<=0f)return;
                float dt=Mathf.Min(elapsed,.075f);
                Vector3 mid=new Vector3(Median(older.x,newer.x,raw.x),
                    Median(older.y,newer.y,raw.y),Median(older.z,newer.z,raw.z));
                Quaternion midQ=MedianRotation(olderQ,newerQ,rawQ);
                older=newer;olderQ=newerQ;newer=raw;newerQ=rawQ;
                float velocityBlend=Response(1.35f,dt);
                velocity=Vector3.Lerp(velocity,(mid-lastMedian)/dt,velocityBlend);
                Quaternion dq=midQ*Quaternion.Inverse(lastMedianQ);
                dq.ToAngleAxis(out float degrees,out Vector3 axis);
                if(degrees>180f)degrees-=360f;
                Vector3 instantAngular=Mathf.Abs(degrees)<.002f?Vector3.zero:axis*(degrees/dt);
                angularVelocity=Vector3.Lerp(angularVelocity,instantAngular,velocityBlend);
                float speed=velocity.magnitude/Mathf.Max(.05f,width);
                float posCutoff=Mathf.Min(12f,.31f+1.8f*Mathf.Max(0f,speed-.10f));
                float rotCutoff=Mathf.Min(12f,.22f+.055f*Mathf.Max(0f,angularVelocity.magnitude-11f));
                Position=Vector3.Lerp(Position,mid,Response(posCutoff,dt));
                Rotation=Quaternion.Slerp(Rotation,midQ,Response(rotCutoff,dt));
                lastMedian=mid;lastMedianQ=midQ;
            }
            static float Response(float hz,float dt)=>1f-Mathf.Exp(-2f*Mathf.PI*hz*dt);
            static float Median(float a,float b,float c)=>Mathf.Max(Mathf.Min(a,b),Mathf.Min(Mathf.Max(a,b),c));
            static Quaternion MedianRotation(Quaternion a,Quaternion b,Quaternion c)
            {
                Quaternion inv=Quaternion.Inverse(b);
                Vector3 before=RotationVector(inv*a), after=RotationVector(inv*c);
                Vector3 middle=new Vector3(Median(before.x,0,after.x),Median(before.y,0,after.y),Median(before.z,0,after.z));
                float length=middle.magnitude;
                return length<.0001f?b:b*Quaternion.AngleAxis(length,middle/length);
            }
            static Vector3 RotationVector(Quaternion q)
            {
                q.ToAngleAxis(out float angle,out Vector3 axis);
                if(angle>180f)angle-=360f;
                return Mathf.Abs(angle)<.0001f?Vector3.zero:axis*angle;
            }
        }
        void ApplyAlpha(Presentation p)
        {
            for(int i=0;i<p.renderers.Length;i++)for(int m=0;m<p.baseColors[i].Length;m++)
            {var c=p.baseColors[i][m];c.a*=p.alpha;block.Clear();block.SetColor("_BaseColor",c);p.renderers[i].SetPropertyBlock(block,m);}
        }
        public static Vector3 SocialDisplacement(Vector3 fishPosition,Vector3 otherFish,Vector3 cardPosition,Vector3 otherCard,int ownIndex,int otherIndex,float width)
        {
            float distance=Vector3.Distance(cardPosition,otherCard);if(distance>width*2.2f)return Vector3.zero;
            Vector3 apart=fishPosition-otherFish;float separation=apart.magnitude;
            if(separation<width*.68f)
            {
                if(separation<.0001f)apart=ownIndex<otherIndex?Vector3.left:Vector3.right;
                return apart.normalized*Mathf.Min(width*.12f,(width*.68f-separation)*.3f);
            }
            // Gentle curiosity when there is room; never a predation claim.
            return (otherCard-cardPosition).normalized*(width*.035f);
        }
        public void UpdateSocial()
        {
            relation="平放多張圖卡，沿位置串接出一條河川。";int nearestA=-1,nearestB=-1;float nearest=float.PositiveInfinity;
            for(int i=0;i<presentations.Count;i++)
            {
                var p=presentations[i];Vector3 offset=Vector3.zero;
                if(interactions && p.tracked)
                    for(int j=0;j<presentations.Count;j++)
                    {
                        var other=presentations[j];if(j==i || !other.tracked)continue;
                        float d=Vector3.Distance(p.anchor.position,other.anchor.position);
                        if(d<nearest && d<p.fish.printedWidthMetres*2.2f){nearest=d;nearestA=i;nearestB=j;}
                        offset+=p.anchor.InverseTransformVector(SocialDisplacement(p.swimmer.transform.position,other.swimmer.transform.position,p.anchor.position,other.anchor.position,i,j,p.fish.printedWidthMetres));
                    }
                offset.y=0;offset=Vector3.ClampMagnitude(offset,p.fish.printedWidthMetres*.14f);
                if(p.swimmer)p.swimmer.socialOffset=Vector3.Lerp(p.swimmer.socialOffset,offset,1-Mathf.Exp(-Time.unscaledDeltaTime*4));
            }
            if(!interactions)relation="魚群避讓已關閉，河道與游動仍會持續。";
            else if(nearestA>=0)
            {
                bool mixed=FaziFishFacts.Get(nearestA).introduced!=FaziFishFacts.Get(nearestB).introduced;
                relation=controller.fish[nearestA].displayName+" × "+controller.fish[nearestB].displayName+"："+(mixed?"原生與外來魚種同框。請勿任意放流。":"圖卡已串聯，魚沿河道往返並保持間距。");
            }
        }
        public void StartSimulation()
        {
            simulating=true;showInfo=false;showSettings=false;
            var cam=controller.previewCamera;cam.rect=new Rect(0,0,1,1);cam.orthographic=false;cam.fieldOfView=47;
            foreach(var f in controller.fish)
            {var obj=new GameObject("Simulated card - "+f.id);simulationSources.Add(obj);Bind(f,obj.transform);}
            SetSimulationCount(simulationCount);
        }
        public void SetSimulationCount(int count)
        {
            simulationCount=Mathf.Clamp(count,2,6);UpdateSimulationPositions();
            for(int i=0;i<controller.fish.Length;i++)controller.SetTracked(controller.fish[i],i<simulationCount);
        }
        void UpdateSimulationPositions()
        {
            if(simulationSources.Count<6)return;
            for(int i=0;i<6;i++)simulationSources[i].transform.position=simulationCount==2 ? new Vector3((i-.5f)*cardSpacing,0,Mathf.Sin(i*2)*.045f):new Vector3((i%3-1)*cardSpacing,0,(i<3?.19f:-.19f));
            var cam=controller.previewCamera;
            float halfWidth=simulationCount==2?cardSpacing*.55f+.18f:cardSpacing+.19f;
            float fit=halfWidth/(Mathf.Tan(cam.fieldOfView*.5f*Mathf.Deg2Rad)*Mathf.Max(.3f,cam.aspect));
            float distance=Mathf.Max(simulationCount==2?.59f:.84f,fit+.04f);
            // The lens is inside the water, close to the fish eye line.
            cam.transform.position=new Vector3(.015f,-.015f,-distance);
            cam.transform.LookAt(new Vector3(0,-.079f,.06f));
        }
        public void LeaveSimulation()
        {
            if(!simulating)return;simulating=false;
            foreach(var obj in simulationSources)if(obj)Destroy(obj);simulationSources.Clear();
            foreach(var p in presentations)p.source=null;
            var cam=controller.previewCamera;cam.rect=originalCameraRect;cam.transform.SetPositionAndRotation(originalCameraPosition,originalCameraRotation);cam.orthographic=originalOrthographic;cam.orthographicSize=originalOrthoSize;cam.fieldOfView=originalFov;
        }
        public void FocusFish(int index){focus=index;showInfo=true;showSettings=false;infoScroll=Vector2.zero;if(!controller.IsAR)controller.SelectFish(index);}
        Rect R(float x,float y,float width,float height)=>new Rect(x*scale,y*scale,width*scale,height*scale);
        void Box(float x,float y,float width,float height,Color c){var old=GUI.color;GUI.color=c;GUI.DrawTexture(R(x,y,width,height),Texture2D.whiteTexture);GUI.color=old;}
        void Text(float x,float y,float width,float height,string text,GUIStyle style)=>GUI.Label(R(x,y,width,height),text,style);
        bool Button(float x,float y,float width,string text,bool active=false)
        {Box(x,y,width,42,active?accent:new Color(.12f,.18f,.28f));return GUI.Button(R(x,y,width,42),text,button);}
        void Styles()
        {
            if(heading==null){heading=new GUIStyle();body=new GUIStyle();small=new GUIStyle();button=new GUIStyle();}
            foreach(var s in new[]{heading,body,small,button}){s.font=font;s.wordWrap=true;s.normal.textColor=Color.white;s.hover.textColor=Color.white;s.active.textColor=amber;}
            heading.fontSize=Mathf.RoundToInt(25*scale);heading.fontStyle=FontStyle.Bold;
            body.fontSize=Mathf.RoundToInt(17*scale);small.fontSize=Mathf.RoundToInt(13*scale);small.normal.textColor=new Color(.76f,.83f,.94f);
            button.fontSize=Mathf.RoundToInt(16*scale);button.alignment=TextAnchor.MiddleCenter;
        }
        public void DrawGUI()
        {
            if(!controller || font==null)return;
            GUI.matrix=Matrix4x4.identity;GUI.color=GUI.contentColor=GUI.backgroundColor=Color.white;
            bool portrait=Screen.height>Screen.width*1.1f;
            scale=portrait?Screen.width/720f:Mathf.Min(Screen.width/1280f,Screen.height/720f);scale=Mathf.Max(.25f,scale);
            w=Screen.width/scale;h=Screen.height/scale;Styles();
            Box(0,0,w,76,ink);Text(22,17,w-560,42,"筏子溪｜魚與河流",heading);
            if(Button(w-506,17,112,"魚類預覽",!controller.IsAR))controller.EnterPreview();
            if(Button(w-384,17,112,"啟用 AR",controller.IsAR&&!simulating))controller.EnterAR();
            if(Button(w-262,17,112,"多卡示範",simulating))controller.EnterSimulation();
            if(Button(w-140,17,118,"展示設定",showSettings)){showSettings=!showSettings;if(showSettings)showInfo=false;}
            float bottom=controller.IsAR?104:58;
            infoRegion=settingsRegion=Rect.zero;
            float drawerW=portrait?w-32:332,drawerX=portrait?16:w-348,drawerY=portrait?h*.47f:92,drawerH=h-bottom-drawerY-18;
            if(showInfo && !showSettings)infoRegion=R(drawerX,drawerY,drawerW,drawerH);
            if(showSettings)settingsRegion=R(drawerX,drawerY,drawerW,Mathf.Min(drawerH,440));
            if(!controller.IsAR)
            {
                Box(0,76,218,h-76-bottom,panel);Text(20,98,185,30,"六種魚類",body);
                for(int i=0;i<controller.fish.Length;i++)if(Button(16,143+i*59,186,controller.fish[i].displayName,focus==i))FocusFish(i);
                if(Button(16,h-bottom-56,186,controller.autoRotate?"暫停旋轉":"自動旋轉"))controller.autoRotate=!controller.autoRotate;
            }
            else
            {
                Text(22,90,w-48,30,simulating?"離線多卡示範 · 不使用攝影機辨識":"點選畫面中的魚，可開啟介紹。",body);
                if(controller.TrackedCount==0 && !simulating)
                {
                    float x=(w-480)/2,y=(h-160)/2;Box(x,y,480,128,panel);
                    Text(x+24,y+20,432,36,"將完整圖卡放入鏡頭畫面",heading);
                    Text(x+24,y+65,432,50,qualityHint+"\n短暫遮擋會保留片刻，再平順淡出。",body);
                }
                // Stable list remains selectable even when projected fish overlap.
                float bx=22;
                for(int i=0;i<controller.fish.Length;i++)if(controller.fish[i].tracked)
                {
                    if(bx+150>w-20)break;
                    if(Button(bx,h-bottom-54,144,controller.fish[i].displayName,showInfo&&focus==i))FocusFish(i);bx+=152;
                }
                if(simulating)
                {
                    if(Button(22,132,128,simulationCount==2?"顯示六張":"顯示兩張"))SetSimulationCount(simulationCount==2?6:2);
                    Text(166,134,150,28,"圖卡間距（示範）",small);
                    cardSpacing=GUI.HorizontalSlider(R(166,164,190,20),cardSpacing,.13f,.42f);
                    if(Button(370,132,132,presentations[0].tracked?"遮住第一張":"恢復第一張"))controller.SetTracked(controller.fish[0],!presentations[0].tracked);
                }
                if(labels)DrawLabels(bottom);
            }
            if(showInfo && !showSettings)
            {
                infoRegion=R(drawerX,drawerY,drawerW,drawerH);Box(drawerX,drawerY,drawerW,drawerH,panel);
                if(Button(drawerX+drawerW-76,drawerY+12,62,"收起"))showInfo=false;
                var f=controller.fish[focus];var fact=FaziFishFacts.Get(focus);
                Text(drawerX+20,drawerY+16,drawerW-106,62,f.displayName,heading);
                Text(drawerX+20,drawerY+78,drawerW-40,42,f.scientificName,small);
                Text(drawerX+20,drawerY+119,drawerW-40,26,fact.introduced?"外來魚種 · 請勿棄養放流":"臺灣原生魚種",small);
                float sy=drawerY+156,sh=drawerH-172,contentWidth=drawerW-54;
                var sections=new[]{"辨識特徵",fact.feature,"棲息環境",fact.habitat,"食性",fact.diet,"關於這種魚",fact.note,"展示說明","模型為 AI 製作，動作與棲地為示意；不是筏子溪現地調查紀錄。"};
                float contentH=82;for(int i=0;i<sections.Length;i++)contentH+=body.CalcHeight(new GUIContent(sections[i]),contentWidth*scale)/scale+12;
                infoScroll=GUI.BeginScrollView(R(drawerX+18,sy,drawerW-30,Mathf.Max(40,sh)),infoScroll,new Rect(0,0,contentWidth*scale,contentH*scale));
                float y=0;
                for(int i=0;i<sections.Length;i++)
                {var style=i%2==0?small:body;float height=style.CalcHeight(new GUIContent(sections[i]),contentWidth*scale)/scale;Text(0,y,contentWidth,height+3,sections[i],style);y+=height+(i%2==0?6:19);}
                if(Button(0,y,contentWidth,"查看資料來源（臺灣魚類資料庫）"))Application.OpenURL(fact.url);
                GUI.EndScrollView();
            }
            if(showSettings)
            {
                settingsRegion=R(drawerX,drawerY,drawerW,Mathf.Min(drawerH,440));Box(drawerX,drawerY,drawerW,Mathf.Min(drawerH,440),panel);
                Text(drawerX+20,drawerY+18,drawerW-40,38,"展示設定",heading);
                if(Button(drawerX+20,drawerY+76,drawerW-40,habitats?"河床與水光：開啟":"河床與水光：關閉"))habitats=!habitats;
                if(Button(drawerX+20,drawerY+132,drawerW-40,interactions?"魚群避讓：開啟":"魚群避讓：關閉"))interactions=!interactions;
                if(Button(drawerX+20,drawerY+188,drawerW-40,labels?"魚名標籤：開啟":"魚名標籤：關閉"))labels=!labels;
                    Text(drawerX+20,drawerY+250,drawerW-40,100,"圖卡平放、沿河道順序排列，會自動串成一條河川。\n魚沿河道來回游動，動作為展示示意。\n圖卡預設寬度 20 cm。",body);
                if(Button(drawerX+20,drawerY+370,drawerW-40,"完成設定"))showSettings=false;
            }
            Box(0,h-bottom,w,bottom,ink);
            Text(22,h-bottom+12,w-44,31,simulating?"模擬追蹤 "+controller.TrackedCount+" 張 · 可調整間距與遮擋測試":controller.status,body);
            if(controller.IsAR)Text(22,h-52,w-44,44,relation+"\n"+(simulating?"此處檢查動畫與介面；真實辨識仍需鏡頭測試。":qualityHint),small);
            HandleFishClick();
        }
        void DrawLabels(float bottom)
        {
            var cam=simulating?controller.previewCamera:controller.arCamera.GetComponent<Camera>();if(!cam)return;
            for(int i=0;i<presentations.Count;i++)
            {
                var p=presentations[i];if(!p.tracked || p.alpha<.5f)continue;
                Vector3 pos=cam.WorldToScreenPoint(p.swimmer.transform.position+cam.transform.up*.04f);if(pos.z<=0)continue;
                float x=pos.x/scale-70,y=(Screen.height-pos.y)/scale-42;
                if(y<190 || y>h-bottom-100 || x<0 || x+140>w)continue;
                var rect=R(x,y,140,42);if(infoRegion.Overlaps(rect) || settingsRegion.Overlaps(rect))continue;
                if(Button(x,y,140,p.fish.displayName))FocusFish(i);
            }
        }
        void HandleFishClick()
        {
            var e=Event.current;if(e.type!=EventType.MouseUp || e.button!=0 || !controller.IsAR)return;
            if(e.mousePosition.y<190*scale || e.mousePosition.y>(h-165)*scale || infoRegion.Contains(e.mousePosition)||settingsRegion.Contains(e.mousePosition))return;
            var cam=simulating?controller.previewCamera:controller.arCamera.GetComponent<Camera>();
            var ray=cam.ScreenPointToRay(new Vector3(e.mousePosition.x,Screen.height-e.mousePosition.y,0));float nearest=float.PositiveInfinity;int hit=-1;
            for(int i=0;i<presentations.Count;i++)if(presentations[i].tracked)
                foreach(var r in presentations[i].renderers)if(r.bounds.IntersectRay(ray,out float distance) && distance<nearest){nearest=distance;hit=i;}
            if(hit>=0){FocusFish(hit);e.Use();}
        }
        void OnDestroy(){if(river)Destroy(river.gameObject);foreach(var p in presentations)if(p.anchor)Destroy(p.anchor.gameObject);foreach(var m in ownedMaterials)if(m)Destroy(m);foreach(var s in simulationSources)if(s)Destroy(s);}
    }
}
