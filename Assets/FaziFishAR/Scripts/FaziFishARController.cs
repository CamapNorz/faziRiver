using System;
using UnityEngine;
#if FAZI_VUFORIA
using Vuforia;
#endif

namespace FaziRiver.AR
{
    [Serializable] public class FishTarget
    {
        public string id, displayName, scientificName;
        public Texture2D image;
        [Min(0.01f)] public float printedWidthMetres = 0.20f;
        public GameObject preview, augmentation;
        [NonSerialized] public bool tracked;
    }

    public class FaziFishARController : MonoBehaviour
    {
        public FishTarget[] fish;
        public Camera previewCamera;
        public GameObject arCamera;
        public bool startInAR;
        public bool autoRotate = true;
        [Range(0.5f, 2f)] public float modelScale = 1;
        public int selected;
        public string status = "離線預覽 · 尚未啟用攝影機";
        bool ar, subscribed, targetsCreated;
        bool initializing;
#if FAZI_VUFORIA && UNITY_ANDROID && !UNITY_EDITOR
        bool permissionPending, scanAfterPermission;
#endif
        string pendingInitFailure;
        float yaw = 15;
        FaziRiverInterface hud;
        Font font;
        float uiScale=1;
        public bool IsAR => ar;
        public FaziFishExhibit exhibit;
        public Shader habitatWaterShader;
        public int TrackedCount { get { int count=0;foreach(var f in fish)if(f.tracked)count++;return count; } }
#if FAZI_VUFORIA
        readonly System.Collections.Generic.List<ImageTargetBehaviour> observers = new System.Collections.Generic.List<ImageTargetBehaviour>();
#endif
        GUIStyle title, body, small, button;
        readonly Color ink = new Color(.04f,.065f,.12f);
        readonly Color blue = new Color(.23f,.51f,.92f);

        void Start()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Screen.orientation=ScreenOrientation.Portrait;
#endif
            exhibit=GetComponent<FaziFishExhibit>() ?? gameObject.AddComponent<FaziFishExhibit>();
            exhibit.Initialize(this);
            font = Font.CreateDynamicFontFromOSFont(new[]{"Microsoft JhengHei", "Noto Sans CJK TC", "Arial"}, 22);
            SelectFish(selected);
            if(startInAR) EnterAR();
        }
        void Update()
        {
            if(pendingInitFailure!=null)
            {
                string message=pendingInitFailure;pendingInitFailure=null;
                EnterPreview();status=message;
            }
            if(ar) return;
            if(autoRotate) yaw += Time.deltaTime * 12;
            if(fish != null && fish.Length > selected && fish[selected].preview)
            {
                var t = fish[selected].preview.transform;
                t.localRotation = Quaternion.Euler(0, yaw, 0);
                t.localScale = Vector3.one * modelScale;
            }
        }
        public void SelectFish(int index)
        {
            selected = Mathf.Clamp(index, 0, fish.Length-1); yaw = 15; modelScale = 1;
            for(int i=0;i<fish.Length;i++) fish[i].preview.SetActive(!ar && i==selected);
        }
        public void EnterPreview()
        {
            if(exhibit)exhibit.LeaveSimulation();
            ar = false;
            initializing=false;
#if FAZI_VUFORIA && UNITY_ANDROID && !UNITY_EDITOR
            scanAfterPermission=false;
#endif
            foreach(var f in fish) { f.tracked=false; if(f.augmentation) f.augmentation.SetActive(false); }
            if(exhibit)exhibit.HideAll();
            previewCamera.gameObject.SetActive(true);
            SelectFish(selected);
            status = "離線預覽 · 尚未啟用攝影機";
            if(arCamera) arCamera.SetActive(false);
        }
        public void EnterAR()
        {
#if FAZI_VUFORIA
            if(exhibit && exhibit.simulating)EnterPreview();
            if(initializing || ar) return;
            if(string.IsNullOrWhiteSpace(VuforiaConfiguration.Instance.Vuforia.LicenseKey))
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                status = "尚未設定掃描。可使用圖鑑或多卡示範。";
#else
                status = "請先在 Vuforia Configuration 填入 License Key，再啟用 AR。";
#endif
                return;
            }
            if(!arCamera)
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                status = "掃描設定不完整。可使用圖鑑或多卡示範。";
#else
                status = "ARCamera 尚未建立，請執行 Tools > Fazi Fish AR > Build Scene。";
#endif
                return;
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            if(!CheckOrRequestCamera()) return;
#else
            if(WebCamTexture.devices.Length == 0)
            { status = "尚未找到電腦攝影機；手機接成 Webcam 後再試。"; return; }
#endif
#if UNITY_EDITOR_WIN
            if(!FaziVuforiaEditorDriver.EnsureLoaded(out string driverError))
            { status="Vuforia 驅動載入失敗："+driverError; Debug.LogError(status); return; }
#endif
            VuforiaConfiguration.Instance.Vuforia.MaxSimultaneousImageTargets=fish.Length;
            if(!subscribed)
            {
                VuforiaApplication.Instance.OnVuforiaStarted += CreateTargets;
                VuforiaApplication.Instance.OnVuforiaInitialized += Initialized;
                subscribed = true;
            }
            ar = true;
            initializing=true;
            // Vuforia draws its video mesh before scene geometry without depth
            // writes; a skybox pass would subsequently cover the camera image.
            var renderCamera=arCamera.GetComponent<Camera>();
            renderCamera.clearFlags=CameraClearFlags.SolidColor;
            renderCamera.backgroundColor=Color.black;
            foreach(var f in fish) f.preview.SetActive(false);
            previewCamera.gameObject.SetActive(false);
            status = "Vuforia 啟動中…請將鏡頭朝向完整圖卡。";
            arCamera.SetActive(true);
            if(!VuforiaApplication.Instance.IsInitialized) VuforiaApplication.Instance.Initialize();
            else if(!targetsCreated) CreateTargets();
            else for(int i=0;i<observers.Count;i++) { exhibit.Bind(fish[i],observers[i].transform); ApplyTracking(fish[i],observers[i].TargetStatus); }
            if(targetsCreated) status = "請將鏡頭朝向圖卡，辨識後顯示對應魚類。";
#elif UNITY_ANDROID && !UNITY_EDITOR
            status = "尚未設定掃描。可使用圖鑑或多卡示範。";
#else
            status = "Vuforia SDK 尚未安裝；離線預覽可正常使用。";
#endif
        }
        public void EnterSimulation()
        {
            EnterPreview(); ar=true;
            foreach(var f in fish)f.preview.SetActive(false);
            exhibit.StartSimulation();
        }
#if FAZI_VUFORIA && UNITY_ANDROID && !UNITY_EDITOR
        bool CheckOrRequestCamera()
        {
            const string camera = UnityEngine.Android.Permission.Camera;
            if(UnityEngine.Android.Permission.HasUserAuthorizedPermission(camera))return true;
            scanAfterPermission=true;
            if(permissionPending)return false;
            permissionPending=true;
            status="請允許使用攝影機來掃描圖卡。";
            var request=new UnityEngine.Android.PermissionCallbacks();
            request.PermissionGranted+=name=>{
                if(!this || name!=camera)return;
                permissionPending=false;
                bool scan=scanAfterPermission;scanAfterPermission=false;
                if(scan)EnterAR();
            };
            request.PermissionDenied+=name=>{
                if(!this || name!=camera)return;
                permissionPending=false;scanAfterPermission=false;
                status="未允許使用攝影機。請到系統設定開啟，或使用離線圖鑑。";
            };
            UnityEngine.Android.Permission.RequestUserPermission(camera,request);
            return false;
        }
#endif
#if FAZI_VUFORIA
        void Initialized(VuforiaInitError error)
        {
            // Do not disable VuforiaBehaviour while Vuforia is inside AbortInit.
            // Recover in Update, after all SDK initialization callbacks return.
            if(error != VuforiaInitError.NONE)
            {
                initializing=false;
#if UNITY_ANDROID && !UNITY_EDITOR
                pendingInitFailure="掃描啟動失敗。請重開 App，或使用多卡示範。";
                Debug.LogWarning("Fazi AR: Vuforia initialization failed ("+error+").");
#else
                pendingInitFailure="Vuforia 啟動失敗："+error+"。請停止 Play 後再試。";
#endif
            }
        }
        void CreateTargets()
        {
            initializing=false;
            if(targetsCreated) return;
            try
            {
                if(!VuforiaBehaviour.Instance.SetMaximumSimultaneousTrackedImages(fish.Length))
                    throw new InvalidOperationException("Vuforia could not enable "+fish.Length+" simultaneous image targets.");
                foreach(var f in fish)
                {
                    var target = VuforiaBehaviour.Instance.ObserverFactory.CreateImageTarget(f.image, f.printedWidthMetres, f.id);
                    if(!target) throw new InvalidOperationException("Cannot create target: " + f.id);
                    observers.Add(target);
                    exhibit.Bind(f,target.transform);
                    f.augmentation.SetActive(false);
                    var entry = f;
                    target.OnTargetStatusChanged += (observer, state) => ApplyTracking(entry,state);
                }
                targetsCreated = true;
                UpdateTrackingStatus();
                Debug.Log("Fazi AR: Vuforia started successfully; all six image targets created; simultaneous tracking limit="+fish.Length+".");
                foreach(var webcam in Resources.FindObjectsOfTypeAll<WebCamTexture>())
                    if(webcam.isPlaying)Debug.Log("Fazi AR: camera input="+webcam.width+"x"+webcam.height+"; Game View render="+Screen.width+"x"+Screen.height+".");
            }
            catch(Exception e)
            {
                EnterPreview();
#if UNITY_ANDROID && !UNITY_EDITOR
                status = "圖卡載入失敗。請重開 App，或使用多卡示範。";
#else
                status = "圖卡載入失敗："+e.Message;
#endif
                Debug.LogException(e);
            }
        }
        void ApplyTracking(FishTarget entry, TargetStatus state)
        {
            if(exhibit)exhibit.qualityHint=state.Status==Status.TRACKED ? "辨識中 · 保持圖卡清晰，避免反光。" : "追蹤較弱或已離開畫面 · 請靠近、補足光線並讓完整圖卡入鏡。";
            SetTracked(entry,state.Status == Status.TRACKED || state.Status == Status.EXTENDED_TRACKED);
        }
        void UnbindVuforia()
        {
            if(!subscribed) return;
            VuforiaApplication.Instance.OnVuforiaStarted -= CreateTargets;
            VuforiaApplication.Instance.OnVuforiaInitialized -= Initialized;
        }
#endif
        void OnDestroy()
        {
            hud?.Dispose();
#if FAZI_VUFORIA
            UnbindVuforia();
#endif
        }
        public void SetTracked(FishTarget entry,bool tracked)
        {
            entry.tracked=tracked;
            if(exhibit)exhibit.TrackingChanged(entry,ar && tracked);
            else entry.augmentation.SetActive(ar && tracked);
            if(ar)UpdateTrackingStatus();
        }
        void UpdateTrackingStatus()
        {
            var names=new System.Collections.Generic.List<string>();
            foreach(var f in fish)if(f.tracked)names.Add(f.displayName);
            status=names.Count==0?"六張圖卡已載入 · 請將鏡頭朝向圖卡":$"追蹤 {names.Count}/{fish.Length} 張圖卡："+string.Join("、",names);
        }
        Rect UiRect(float x,float y,float width,float height) { return new Rect(x*uiScale,y*uiScale,width*uiScale,height*uiScale); }
        void Styles()
        {
            if(title == null)
            {
                title = new GUIStyle(); body = new GUIStyle(); small = new GUIStyle(); button = new GUIStyle();
            }
            // Own styles explicitly: SDK inspectors and runtime overlays may replace GUI.skin.
            foreach(var style in new[]{title,body,small,button})
            {
                style.font=font; style.wordWrap=true; style.normal.textColor=Color.white;
                style.hover.textColor=Color.white; style.active.textColor=Color.white;
            }
            title.fontSize=Mathf.RoundToInt(29*uiScale); title.fontStyle=FontStyle.Bold;
            body.fontSize=Mathf.RoundToInt(17*uiScale); small.fontSize=Mathf.RoundToInt(13*uiScale); button.fontSize=Mathf.RoundToInt(17*uiScale);
            button.alignment=TextAnchor.MiddleLeft;button.padding=new RectOffset(Mathf.RoundToInt(16*uiScale),Mathf.RoundToInt(12*uiScale),Mathf.RoundToInt(8*uiScale),Mathf.RoundToInt(8*uiScale));
        }
        bool Button(Rect r,string label,Color? color=null)
        {
            Panel(r,color ?? new Color(.15f,.21f,.32f));
            return GUI.Button(r,label,button);
        }
        void Panel(Rect r, Color color) { var old=GUI.color; GUI.color=color; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color=old; }
        void OnGUI()
        {
            if(exhibit)
            {
                if(hud == null) hud = new FaziRiverInterface(this, exhibit);
                hud.Draw();
                return;
            }
            GUI.color=Color.white;GUI.contentColor=Color.white;GUI.backgroundColor=Color.white;GUI.enabled=true;
            float scale = Mathf.Min(Screen.width/1280f, Screen.height/720f);
            uiScale=scale;Styles();
            GUI.matrix = Matrix4x4.identity;
            float w = Screen.width/scale, h = Screen.height/scale;
            Panel(UiRect(0,0,w,92),ink);
            GUI.Label(UiRect(28,17,650,43),"筏子溪｜六魚 AR 圖鑑",title);
            GUI.Label(UiRect(29,61,650,25),"FAZI RIVER  /  IMAGE TARGET EXPERIENCE",small);
            if(Button(UiRect(w-300,24,132,42),"離線預覽")) EnterPreview();
            if(Button(UiRect(w-156,24,132,42),"啟用 AR")) EnterAR();
            if(!ar)
            {
                Panel(UiRect(0,92,270,h-150),new Color(.065f,.09f,.16f));
                GUI.Label(UiRect(24,113,225,28),"選擇魚類  /  01—06",small);
                for(int i=0;i<fish.Length;i++)
                {
                    if(Button(UiRect(20,155+i*65,230,52),$"{i+1:00}   {fish[i].displayName}",i==selected ? blue : new Color(.14f,.18f,.27f))) SelectFish(i);
                }
                GUI.backgroundColor=Color.white;
                var f = fish[selected];
                Panel(UiRect(w-300,112,276,h-192),new Color(.065f,.09f,.16f));
                GUI.Label(UiRect(w-280,132,238,42),f.displayName,title);
                GUI.Label(UiRect(w-280,179,238,48),f.scientificName,small);
                GUI.DrawTexture(UiRect(w-280,239,236,160),f.image,ScaleMode.ScaleToFit);
                GUI.Label(UiRect(w-280,412,238,46),"對應辨識圖卡\n預設印刷寬度：20 cm（可調）",small);
                if(Button(UiRect(w-280,477,236,32),autoRotate?"自動旋轉：開啟":"自動旋轉：關閉"))autoRotate=!autoRotate;
                GUI.Label(UiRect(w-280,518,220,25),"模型大小",small);
                modelScale=GUI.HorizontalSlider(UiRect(w-280,553,230,25),modelScale,.5f,2);
                GUI.Label(UiRect(300,110,500,28),"模型展示 · 可切換六種魚類",body);
                GUI.Label(UiRect(300,h-104,500,30),"程序擺尾預覽 · AR 模式會在各自圖卡上方繞游。",small);
            }
            Panel(UiRect(0,h-58,w,58),ink);
            GUI.Label(UiRect(24,h-43,w-48,34),status,body);
        }
    }
}

