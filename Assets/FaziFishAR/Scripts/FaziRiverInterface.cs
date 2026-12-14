using System;
using UnityEngine;
using Gui = UnityEngine.GUI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FaziRiver.AR
{
    // HUD is separate from the tracking/rendering scene and never changes a target's pose.
    internal sealed class FaziRiverInterface : IDisposable
    {
        const float Margin = 14f, Line = 52f;
        static readonly Color Ink = new Color32(8, 27, 34, 247), Tile = new Color32(20, 48, 55, 251);
        static readonly Color Rule = new Color32(55, 94, 97, 255), Bright = new Color32(111, 232, 208, 255);
        static readonly Color Paper = new Color32(239, 249, 246, 255), Soft = new Color32(177, 216, 208, 255);
        static readonly Color Amber = new Color32(255, 207, 144, 255), AmberBg = new Color32(60, 45, 36, 252);
#if UNITY_ANDROID && !UNITY_EDITOR
        const bool AndroidGlass = true;
#else
        const bool AndroidGlass = false;
#endif
        static readonly Color GlassFace = new Color32(13,51,68,230);
        static readonly Color GlassEdge = new Color32(154,214,229,165);
        static readonly Color GlassActive = new Color32(198,240,244,248);
        readonly FaziFishARController owner;
        readonly FaziFishExhibit exhibit;
        readonly Font font, displayFont;
        readonly Texture2D rule;
        readonly FaziUiLocale locale = new FaziUiLocale();
        GUIStyle title, headline, body, meta, latin, button;
        float scale, w, h, midTop, bottom, drawerBottom;
        Rect header, dock, drawer, simulation, status;
        bool compact, doubleNav, scrollDrag;
        int lastFocus = -1;
        bool lastSettings;
        int frameOfTouch;
        int sampledTouchFrame = -1;
        bool mobileTouch, fingerDown, swipe, touchConsumed, clippedTouch;
        bool releasedTouch, touchDrawing;
        Vector2 fingerStart, fingerPosition, fingerDelta, clipOffset;
        Rect touchClip, mousePressedRect;
        bool mousePressed;
        Vector2 scroll;
        enum Mode { Preview, Camera, Demo }

        public FaziRiverInterface(FaziFishARController owner, FaziFishExhibit exhibit)
        {
            this.owner = owner; this.exhibit = exhibit;
            font = Resources.Load<Font>("FaziFieldGuideTC");
            if (!font) font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft JhengHei", "Noto Sans CJK TC", "PingFang TC", "Arial" }, 24);
            displayFont = Resources.Load<Font>("FaziFieldNotesTC");
            if (!displayFont) displayFont = font;
            if (!owner.IsAR && !exhibit.simulating) exhibit.showInfo = false;
            rule = Texture2D.whiteTexture;
        }

        static Rect At(float x, float y, float width, float height) => new Rect(x, y, Mathf.Max(0, width), Mathf.Max(0, height));
        static Rect Inset(Rect r, float m) => At(r.x + m, r.y + m, r.width - 2 * m, r.height - 2 * m);

        GUIStyle Style(int size, Color tone, bool bold = false, bool center = false)
        {
            var style = new GUIStyle { font = font, fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, alignment = center ? TextAnchor.MiddleCenter : TextAnchor.UpperLeft, wordWrap = !center, clipping = TextClipping.Clip };
            style.normal.textColor = style.hover.textColor = style.active.textColor = style.focused.textColor = tone;
            return style;
        }
        void Styles()
        {
            if (title != null) return;
            title = Style(25, Paper); title.font = displayFont;
            headline = Style(22, Paper); headline.font = displayFont;
            body = Style(16, Paper);
            meta = Style(13, Soft);
            latin = Style(14, Soft); latin.fontStyle = FontStyle.Italic;
            button = Style(15, Paper, true, true);
        }
        void Pixel(Rect r, Color c)
        {
            if (r.width <= 0 || r.height <= 0) return;
            var old = Gui.color; Gui.color = c; Gui.DrawTexture(r, rule); Gui.color = old;
        }
        void Patch(Rect r, float radius, Color c, float outline = 0)
        {
            if (r.width <= 0 || r.height <= 0) return;
            radius = Mathf.Min(radius, r.width * .5f, r.height * .5f);
            // Let Unity shade a continuous rounded rectangle. Splitting a low-res
            // mask over seven UV quads can produce slivers at non-integer GUI scale.
            Gui.DrawTexture(r, rule, ScaleMode.StretchToFill, true, 0, c, outline, radius);
        }
        void Frame(Rect r, Color fill, Color edge)
        {
            Patch(r, 15, fill);
            Patch(r, 15, edge, 1f);
        }
        void Stroke(Vector2 a, Vector2 b, float thickness, Color c)
        {
            var m = Gui.matrix;
            try
            {
                var d = b - a;
                GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
                Patch(At(a.x - thickness * .5f, a.y - thickness * .5f, d.magnitude + thickness, thickness),
                      thickness * .5f, c);
            }
            finally { Gui.matrix = m; }
        }
        void SelectionCheck(Rect r, float textWidth, Color color)
        {
            float x = r.center.x - (textWidth + 20) * .5f + 2f;
            float y = r.center.y;
            var joint = new Vector2(x + 3.5f, y + 3f);
            Stroke(new Vector2(x, y - .5f), joint, 1.9f, color);
            Stroke(joint, new Vector2(x + 11, y - 4.5f), 1.9f, color);
        }
        void Label(Rect r, string s, GUIStyle style, Color? color = null)
        {
            Color prior = style.normal.textColor;
            if (color.HasValue) style.normal.textColor = color.Value;
            Gui.Label(r, s, style);
            style.normal.textColor = prior;
        }
        string L(string zh, string en) => locale.Text(zh, en);
        bool Tap(Rect r, string label, bool selected = false, bool strong = false, bool wrap = false, bool glassToggle = false)
        {
            if (r.width < 1 || r.height < 1) return false;
            var e = Event.current;
            bool hovering = !mobileTouch && r.Contains(e.mousePosition);
            if (hovering && e.type == EventType.MouseDown && e.button == 0)
            {
                mousePressedRect = r;
                mousePressed = true;
            }
            bool held = mobileTouch
                ? fingerDown && !swipe && TouchContains(r, fingerStart) && TouchContains(r, fingerPosition)
                : mousePressed && hovering && mousePressedRect.Equals(r) && GUIUtility.hotControl != 0;
            Color face = strong || selected ? Bright : Tile;
            Color ink = strong || selected ? Ink : Paper;
            // Press and hover are state layers, not cuts or changes to hit geometry.
            if (held) face = Color.Lerp(face, ink, .14f);
            else if (hovering) face = Color.Lerp(face, ink, .09f);
            if (AndroidGlass)
            {
                face = selected && !glassToggle ? GlassActive : strong && !glassToggle ? Bright : GlassFace;
                ink = selected && !glassToggle || strong && !glassToggle ? Ink : Paper;
                if (held) face = Color.Lerp(face, ink, .14f);
                var surface = Inset(r, 2f);
                Patch(surface, 11f, face);
                Patch(surface, 11f, GlassEdge, 1f);
                if (glassToggle)
                {
                    var track = At(r.xMax - 52f, r.center.y - 11f, 40f, 22f);
                    Patch(track, 11f, selected ? new Color32(59,171,184,250) : new Color32(22,43,59,255));
                    Patch(track, 11f, GlassEdge, 1f);
                    var knob = At(selected ? track.xMax - 19f : track.x + 3f, track.y + 3f, 16f, 16f);
                    Patch(knob, 8f, Paper);
                }
            }
            else Patch(r, r.height * .5f, face);

            SetButtonTone(ink);
            float textWidth = selected ? button.CalcSize(new GUIContent(label)).x : 0f;
            bool showCheck = !AndroidGlass && selected && r.width >= textWidth + 28;
            Vector2 priorOffset = button.contentOffset;
            bool priorWrap = button.wordWrap;
            button.wordWrap = wrap;
            button.contentOffset = showCheck ? new Vector2(9, 0) : Vector2.zero;
            bool pressed;
            try
            {
                if (showCheck) SelectionCheck(r, textWidth, ink);
                if (mobileTouch)
                {
                    Label(AndroidGlass && glassToggle ? At(r.x + 8, r.y, r.width - 62, r.height) : r, label, button);
                    pressed = touchDrawing && releasedTouch && !swipe && !touchConsumed
                        && TouchContains(r, fingerStart) && TouchContains(r, fingerPosition);
                    if (pressed) touchConsumed = true;
                }
                else pressed = Gui.Button(r, label, button);
            }
            finally { button.contentOffset = priorOffset; button.wordWrap = priorWrap; }
            return pressed;
        }
        void SetButtonTone(Color c) { button.normal.textColor = button.hover.textColor = button.active.textColor = button.focused.textColor = c; }

        public void Draw()
        {
            if (!owner || !exhibit || owner.fish == null || owner.fish.Length == 0) return;
            Rect safe = FaziPortraitFrame.SafeArea();
            FaziPortraitFrame.DrawGutters();
            // Design unit follows the effective short edge. On 360px wide viewports a
            // 52-unit control is about 45px; portrait and landscape use separate layouts.
            scale = Mathf.Clamp(Mathf.Min(safe.width / 420f, safe.height / 515f), .62f, Application.isMobilePlatform ? 4f : 1.35f);
            w = safe.width / scale; h = safe.height / scale;
            compact = w < 770;
            doubleNav = w < 660;
            Styles();
            var prior = Gui.matrix; var color = Gui.color; var content = Gui.contentColor; var bg = Gui.backgroundColor;
            try
            {
                Gui.color = Gui.contentColor = Gui.backgroundColor = Color.white;
                Gui.matrix = Matrix4x4.TRS(new Vector3(safe.x, Screen.height - safe.yMax, 0), Quaternion.identity, new Vector3(scale, scale, 1));
                SampleTouch(safe);
                if (Event.current.rawType == EventType.MouseUp) mousePressed = false;
                header = dock = drawer = simulation = status = Rect.zero;
                Mode mode = exhibit.simulating ? Mode.Demo : owner.IsAR ? Mode.Camera : Mode.Preview;
                Header(mode);
                mode = exhibit.simulating ? Mode.Demo : owner.IsAR ? Mode.Camera : Mode.Preview;
                int tracked = owner.TrackedCount;
                int items = mode == Mode.Preview ? owner.fish.Length : tracked;
                int cols = compact && items > 3 ? 3 : Mathf.Max(1, items);
                int rows = items == 0 ? 0 : Mathf.CeilToInt(items / (float)cols);
                float footerH = (mode == Mode.Preview ? 62 : rows == 0 ? 66 : 54) + rows * 54;
                bottom = h - Margin - footerH;
                if (mode == Mode.Demo) Simulation();
                if (mode != Mode.Preview && exhibit.labels && !exhibit.showSettings && !exhibit.showInfo) FishMarkers();
                if (mode == Mode.Camera && tracked == 0 && !exhibit.showSettings && !exhibit.showInfo) ScanPrompt();
                if (exhibit.showSettings || exhibit.showInfo) Drawer(mode);
                if (drawer.height == 0 || drawer.yMax <= bottom) Dock(mode, items, cols, rows);
                PickFish(mode, safe);
            }
            finally { Gui.matrix = prior; Gui.color = color; Gui.contentColor = content; Gui.backgroundColor = bg; }
        }
        void Header(Mode mode)
        {
            float navWidth = doubleNav ? w - Margin * 2 : 382;
            header = At(Margin, Margin, w - Margin * 2, doubleNav ? 104 : 56);
            float brandW = 152;
            Rect brand = At(header.x, header.y, brandW, 49);
            Patch(brand, 12, Ink);
            Pixel(At(brand.x + 12, brand.y + 12, 2, 25), Bright);
            Label(At(brand.x + 21, brand.y + 5, brandW - 26, 32), L("筏子溪", "Fazi River"), title);
            Label(At(brand.x + 21, brand.y + 32, brandW - 26, 18), L("水下圖鑑", "Underwater guide"), meta);

            const float languageW = 90;
            if (Tap(At(header.xMax - languageW, header.y, languageW, Line), L("English", "繁體中文")))
            {
                locale.Toggle();
                scroll = Vector2.zero;
            }
            float left = doubleNav ? header.x : header.xMax - languageW - 6 - navWidth;
            float top = doubleNav ? header.y + 53 : header.y;
            float gap = 6, width = (navWidth - gap * 3) / 4f;
            if (Tap(At(left, top, width, Line), L("圖鑑", "Guide"), mode == Mode.Preview) && mode != Mode.Preview) { owner.EnterPreview(); exhibit.showInfo = false; exhibit.showSettings = false; }
            if (Tap(At(left + width + gap, top, width, Line), L("掃描", "Scan"), mode == Mode.Camera, !AndroidGlass) && mode != Mode.Camera) { exhibit.showInfo = false; exhibit.showSettings = false; if (mode == Mode.Demo) owner.EnterPreview(); owner.EnterAR(); }
            if (Tap(At(left + (width + gap) * 2, top, width, Line), L("多卡示範", "Demo"), mode == Mode.Demo) && mode != Mode.Demo) owner.EnterSimulation();
            if (Tap(At(left + (width + gap) * 3, top, width, Line), L("設定", "Settings"), exhibit.showSettings))
            {
                exhibit.showSettings = !exhibit.showSettings; exhibit.showInfo = false; scroll = Vector2.zero;
            }
            midTop = header.yMax + 10;
        }

        void Simulation()
        {
            simulation = At(Margin, midTop, Mathf.Min(w - 2 * Margin, 476), 105);
            Frame(simulation, Ink, Rule);
            float x = simulation.x + 10, y = simulation.y + 9;
            float a = (simulation.width - 25) * .49f;
            if (Tap(At(x, y, a, 45), exhibit.simulationCount == 2 ? L("改為六張", "Show 6 cards") : L("改為兩張", "Show 2 cards")))
                exhibit.SetSimulationCount(exhibit.simulationCount == 2 ? 6 : 2);
            if (Tap(At(x + a + 5, y, simulation.width - a - 25, 45), owner.fish[0].tracked ? L("遮住第一張", "Hide card 1") : L("恢復第一張", "Restore card 1")))
                owner.SetTracked(owner.fish[0], !owner.fish[0].tracked);
            Label(At(x, y + 59, 91, 24), L("圖卡間距", "Card spacing"), meta);
            exhibit.cardSpacing = Slider(At(x + 90, y + 54, simulation.width - 112, 42), exhibit.cardSpacing, .13f, .42f);
        }
        void ScanPrompt()
        {
            string heading = L("把完整圖卡放進畫面", "Fit the whole card in view");
            float cardW = Mathf.Min(w - 2 * Margin, 360);
            float gap = bottom - midTop;
            float targetW = Mathf.Min(220, cardW * .65f);
            float targetH = Mathf.Min(106, gap * .32f);
            float centerY = midTop + gap * .43f;
            if (gap >= 170)
            {
                var r = At((w - targetW) * .5f, centerY - targetH * .5f, targetW, targetH);
                const float cap = 16;
                Pixel(At(r.x, r.y, cap, 2), Bright);
                Pixel(At(r.x, r.y, 2, cap), Bright);
                Pixel(At(r.xMax - cap, r.y, cap, 2), Bright);
                Pixel(At(r.xMax - 2, r.y, 2, cap), Bright);
                Pixel(At(r.x, r.yMax - 2, cap, 2), Bright);
                Pixel(At(r.x, r.yMax - cap, 2, cap), Bright);
                Pixel(At(r.xMax - cap, r.yMax - 2, cap, 2), Bright);
                Pixel(At(r.xMax - 2, r.yMax - cap, 2, cap), Bright);
            }
            status = At((w - cardW) * .5f, Mathf.Max(midTop, centerY + targetH * .5f + 12), cardW, 43);
            Patch(status, 10, Ink);
            Label(At(status.x + 12, status.y + 8, cardW - 24, 36), heading, headline);
        }

        void Dock(Mode mode, int items, int cols, int rows)
        {
            dock = At(Margin, bottom, w - Margin * 2, h - Margin - bottom);
            bool guide = mode == Mode.Preview, demo = mode == Mode.Demo;
            string eyebrow = guide ? L($"物種圖鑑 · {owner.fish.Length} 種魚", $"Field guide · {owner.fish.Length} species")
                : demo ? L($"離線示範 · {items} 張圖卡", $"Offline demo · {items} cards")
                : items == 1 ? L("已辨識 1 張圖卡", "1 card tracked") : L($"已辨識 {items} 張圖卡", $"{items} cards tracked");
            string hint = demo ? L("真實辨識請切換掃描。", "Use Scan for live card recognition.")
                : guide ? locale.Status(owner.status) : items > 0 ? locale.Relation(exhibit.relation)
                : !string.IsNullOrEmpty(owner.status) && owner.status.StartsWith("Vuforia 啟動中", StringComparison.Ordinal)
                    ? locale.Status(owner.status) : locale.CameraQuality(exhibit.qualityHint);
            float badgeW = Mathf.Min(dock.width, guide ? 500 : 440);
            float badgeH = guide ? 59 : items == 0 ? 64 : 51;
            Rect badge = At(dock.x, dock.y, badgeW, badgeH);
            Patch(badge, 10, Ink);
            Label(At(badge.x + 10, badge.y + 4, badgeW - 20, 21), eyebrow, meta, Bright);
            Label(At(badge.x + 10, badge.y + 20, badgeW - 20, badgeH - 20), hint, meta);
            if (items == 0) return;

            float maxWidth = guide ? dock.width : Mathf.Min(dock.width, 720);
            float width = (maxWidth - (cols - 1) * 6) / cols;
            int n = 0;
            for (int i = 0; i < owner.fish.Length; i++)
            {
                if (!guide && !owner.fish[i].tracked) continue;
                Rect c = At(dock.x + (n % cols) * (width + 6), dock.y + (guide ? 62 : 54) + (n / cols) * 54, width, Line);
                bool focused = (guide ? owner.selected : exhibit.focus) == i && (guide || exhibit.showInfo);
                string number = (n + 1).ToString("00");
                string label = guide ? locale.Name(owner.fish[i]) : L($"觀察 {number}", $"View {number}");
                if (Tap(c, label, focused, wrap: guide && locale.English)) OpenFish(i);
                n++;
            }
        }
        void OpenFish(int i)
        {
            exhibit.FocusFish(i); scroll = Vector2.zero;
        }
        void Drawer(Mode mode)
        {
            bool settings = exhibit.showSettings;
            int focus = Mathf.Clamp(exhibit.focus, 0, owner.fish.Length - 1);
            if (focus != lastFocus || settings != lastSettings) scroll = Vector2.zero;
            lastFocus = focus; lastSettings = settings;
            float drawerW = compact ? w - 2 * Margin : Mathf.Min(w * .37f, 366);
            float viewRoom = bottom - midTop - 16;
            drawerBottom = Mathf.Max(header.yMax + 125, bottom - 8);
            float y = compact ? Mathf.Max(midTop, drawerBottom - Mathf.Clamp(viewRoom * .68f, 224, 420)) : midTop;
            // In very short windows the open drawer intentionally replaces the bottom
            // dock rather than leaving an unreadable sliver of scroll content.
            if (drawerBottom - y < 180) drawerBottom = Mathf.Min(h - Margin, y + 190);
            drawer = At(w - Margin - drawerW, y, drawerW, drawerBottom - y);
            Frame(drawer, Ink, Rule);
            float x = drawer.x + 13, width = drawer.width - 26;
            if (Tap(At(drawer.xMax - 71, drawer.y + 8, 60, Line), L("收起", "Close")))
            { exhibit.showInfo = exhibit.showSettings = false; return; }
            string heading = settings ? L("展示設定", "Display settings") : locale.Name(owner.fish[focus]);
            float headingW = width - 70;
            float headingH = headline.CalcHeight(new GUIContent(heading), headingW);
            float nameY = Mathf.Max(49, 17 + headingH + 4);
            Label(At(x, drawer.y + 17, headingW, headingH + 3), heading, headline);
            if (!settings)
            {
                var fish = owner.fish[focus];
                if (heading != fish.scientificName) Label(At(x, drawer.y + nameY, width, 19), fish.scientificName, latin);
            }
            float top = settings ? Mathf.Max(61, 17 + headingH + 8) : nameY + 26;
            Rect scrollRect = At(x, drawer.y + top, width, drawer.height - top - 10);
            float contentW = Mathf.Max(60, width - 17);
            var facts = settings ? null : locale.Facts(owner.fish[focus], FaziFishFacts.Get(focus));
            float contentH = settings ? SettingsHeight(mode, contentW) : DetailsHeight(facts, contentW);
            if (scrollRect.height < 2) return;
            TouchScroll(scrollRect, contentH);
            scroll = Gui.BeginScrollView(scrollRect, scroll, At(0, 0, contentW, contentH), false, contentH > scrollRect.height);
            clippedTouch = true; touchClip = scrollRect; clipOffset = scrollRect.position - scroll;
            if (settings) Settings(mode, contentW); else Details(focus, contentW, facts);
            clippedTouch = false;
            Gui.EndScrollView();
        }
        string ExhibitNotice => L("模型、動作與棲地為展示示意，不是筏子溪現地調查紀錄。", "Models, behavior and habitats are illustrative. This is not a field survey of the Fazi River.");
        float DetailsHeight(string[] lines, float width)
        {
            float value = 100;
            foreach (string line in lines) value += body.CalcHeight(new GUIContent(line), width - 20) + 39;
            return value + body.CalcHeight(new GUIContent(ExhibitNotice), width - 20) + 39;
        }
        void Details(int focus, float width, string[] facts)
        {
            var f = FaziFishFacts.Get(focus);
            Patch(At(0, 0, width, 28), 9, f.introduced ? AmberBg : Tile);
            Label(At(9, 6, width - 18, 21), f.introduced ? L("外來魚種 · 勿棄養或放流", "Introduced · Do not release") : L("臺灣原生魚種", "Native to Taiwan"), meta, f.introduced ? Amber : Bright);
            float y = 35;
            Section(L("辨識特徵", "Identification"), facts[0], width, ref y);
            Section(L("棲息環境", "Habitat"), facts[1], width, ref y);
            Section(L("食性", "Diet"), facts[2], width, ref y);
            Section(L("關於這種魚", "About this fish"), facts[3], width, ref y);
            Section(L("展示說明", "Exhibit note"), ExhibitNotice, width, ref y);
            if (Tap(At(0, y + 4, width, Line), L("開啟臺灣魚類資料庫", "Taiwan Fish Database"))) Application.OpenURL(locale.Source(owner.fish[focus], f));
        }
        void Section(string k, string v, float width, ref float y)
        {
            float t = body.CalcHeight(new GUIContent(v), width - 20);
            Pixel(At(0, y + t + 31, width, 1), Rule);
            Label(At(2, y + 6, width - 4, 19), k, meta, Bright);
            Label(At(2, y + 25, width - 4, t + 4), v, body);
            y += t + 39;
        }
        string CardAdvice => L("圖卡平放，沿河道排列；可同時辨識多張。避免強烈反光，圖卡預設寬度為 20 cm。", "Lay cards flat along the river. You can scan several at once. Avoid glare. Standard card width: 20 cm.");
        float SettingsHeight(Mode mode, float width) =>
            (mode == Mode.Preview ? 284 : 174) + body.CalcHeight(new GUIContent(CardAdvice), width) + 14;
        void Settings(Mode mode, float width)
        {
            string State(bool on) => on ? L("開啟", "On") : L("關閉", "Off");
            if (Tap(At(0, 1, width, Line), L("河床與水光：", "Riverbed and light: ") + State(exhibit.habitats), exhibit.habitats, wrap: AndroidGlass, glassToggle: true)) exhibit.habitats = !exhibit.habitats;
            if (Tap(At(0, 55, width, Line), L("魚群避讓：", "Fish avoidance: ") + State(exhibit.interactions), exhibit.interactions, wrap: AndroidGlass, glassToggle: true)) exhibit.interactions = !exhibit.interactions;
            if (Tap(At(0, 109, width, Line), L("魚上方的觀察按鈕：", "Fish markers: ") + State(exhibit.labels), exhibit.labels, wrap: AndroidGlass, glassToggle: true)) exhibit.labels = !exhibit.labels;
            float y = 174;
            if (mode == Mode.Preview)
            {
                if (Tap(At(0, 163, width, Line), L("模型自動旋轉：", "Auto-rotate model: ") + State(owner.autoRotate), owner.autoRotate, wrap: AndroidGlass, glassToggle: true)) owner.autoRotate = !owner.autoRotate;
                Label(At(0, 224, width, 20), L("模型大小", "Model size"), meta);
                owner.modelScale = Slider(At(0, 244, width - 8, 42), owner.modelScale, .5f, 2f);
                y = 284;
            }
            Label(At(0, y, width, body.CalcHeight(new GUIContent(CardAdvice), width) + 3), CardAdvice, body);
        }
        // New Input System provides real touch data even when no legacy touch-to-mouse
        // events are synthesized. Desktop keeps native IMGUI mouse and wheel support.
        void SampleTouch(Rect safe)
        {
            mobileTouch = false; touchDrawing = false;
#if ENABLE_INPUT_SYSTEM
            var touch = Touchscreen.current;
            if (!Application.isMobilePlatform || touch == null) return;
            mobileTouch = true;
            if (Event.current.type != EventType.Repaint || sampledTouchFrame == Time.frameCount) return;
            sampledTouchFrame = Time.frameCount; touchDrawing = true;
            var primary = touch.primaryTouch;
            var raw = primary.position.ReadValue();
            var pos = new Vector2((raw.x - safe.x) / scale, (safe.yMax - raw.y) / scale);
            releasedTouch = primary.press.wasReleasedThisFrame;
            fingerDown = primary.press.isPressed;
            if (primary.press.wasPressedThisFrame)
            {
                fingerStart = fingerPosition = pos;
                swipe = false; touchConsumed = false;
            }
            if (fingerDown || releasedTouch)
            {
                fingerDelta = pos - fingerPosition; fingerPosition = pos;
                if ((fingerPosition - fingerStart).sqrMagnitude > 81) swipe = true;
            }
            else fingerDelta = Vector2.zero;
#endif
        }
        bool TouchContains(Rect r, Vector2 pos)
        {
            return clippedTouch ? touchClip.Contains(pos) && r.Contains(pos - clipOffset) : r.Contains(pos);
        }
        float Slider(Rect r, float current, float minimum, float maximum)
        {
            if (!mobileTouch) return Gui.HorizontalSlider(At(r.x, r.y + 11, r.width, 20), current, minimum, maximum);
            if (touchDrawing && (fingerDown || releasedTouch) && TouchContains(r, fingerStart)
                && (!clippedTouch || Mathf.Abs(fingerPosition.x - fingerStart.x) >= Mathf.Abs(fingerPosition.y - fingerStart.y)))
            {
                float x = fingerPosition.x - (clippedTouch ? clipOffset.x : 0);
                current = Mathf.Lerp(minimum, maximum, Mathf.InverseLerp(r.x + 9, r.xMax - 9, x));
                touchConsumed = true;
            }
            float bar = Mathf.Lerp(r.x + 9, r.xMax - 9, Mathf.InverseLerp(minimum, maximum, current));
            Patch(At(r.x + 3, r.center.y - 2, r.width - 6, 4), 2, Rule);
            Patch(At(bar - 8, r.center.y - 8, 16, 16), 8, Bright);
            return current;
        }
        void TouchScroll(Rect r, float max)
        {
            if (mobileTouch)
            {
                if (touchDrawing && fingerDown && swipe && r.Contains(fingerStart)
                    && Mathf.Abs(fingerPosition.y - fingerStart.y) > Mathf.Abs(fingerPosition.x - fingerStart.x))
                    scroll.y = Mathf.Clamp(scroll.y - fingerDelta.y, 0, Mathf.Max(0, max - r.height));
                return;
            }
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0) scrollDrag = r.Contains(e.mousePosition);
            if (e.type == EventType.MouseDrag && scrollDrag && Mathf.Abs(e.delta.y) > Mathf.Abs(e.delta.x))
            {
                scroll.y = Mathf.Clamp(scroll.y - e.delta.y, 0, Mathf.Max(0, max - r.height));
                GUIUtility.hotControl = 0;
                frameOfTouch = Time.frameCount;
                e.Use();
            }
            if (e.rawType == EventType.MouseUp) scrollDrag = false;
        }
        Camera CurrentCamera(Mode mode) => mode == Mode.Demo ? owner.previewCamera : owner.arCamera ? owner.arCamera.GetComponent<Camera>() : null;
        void FishMarkers()
        {
            Mode m = exhibit.simulating ? Mode.Demo : Mode.Camera;
            var cam = CurrentCamera(m); if (!cam) return;
            Rect safe = FaziPortraitFrame.SafeArea();
            for (int i = 0; i < exhibit.presentations.Count; i++)
            {
                var p = exhibit.presentations[i];
                if (!p.tracked || p.alpha < .55f || !p.swimmer) continue;
                Vector3 pos = cam.WorldToScreenPoint(p.swimmer.transform.position + cam.transform.up * .035f);
                if (pos.z <= 0) continue;
                float x = (pos.x - safe.x) / scale, y = (safe.yMax - pos.y) / scale;
                Rect hit = At(x - 21, y - 45, 42, 40);
                if (!Eligible(hit.center) || (!simulation.Equals(Rect.zero) && simulation.Overlaps(hit))) continue;
                if (Tap(hit, "+")) OpenFish(i);
            }
        }
        bool Eligible(Vector2 p)
        {
            return p.x >= Margin && p.x <= w - Margin && p.y >= midTop && p.y < bottom - 4
                && !(drawer.width > 0 && drawer.Contains(p)) && !(status.width > 0 && status.Contains(p)) && !(simulation.width > 0 && simulation.Contains(p));
        }
        void PickFish(Mode mode, Rect safe)
        {
            var e = Event.current;
            if (mode == Mode.Preview) return;
            Vector2 point = mobileTouch ? fingerPosition : e.mousePosition;
            if (!Eligible(point)) return;
            if (mobileTouch)
            {
                if (!touchDrawing || !releasedTouch || swipe || touchConsumed || !Eligible(fingerStart)) return;
            }
            else if (e.type != EventType.MouseUp || e.button != 0 || Time.frameCount <= frameOfTouch) return;
            var cam = CurrentCamera(mode); if (!cam) return;
            var ray = cam.ScreenPointToRay(new Vector3(safe.x + point.x * scale, safe.yMax - point.y * scale));
            float nearest = float.PositiveInfinity; int hit = -1;
            for (int i = 0; i < exhibit.presentations.Count; i++)
            {
                var p = exhibit.presentations[i];
                if (!p.tracked || p.alpha < .55f) continue;
                foreach (var r in p.renderers)
                    if (r && r.bounds.IntersectRay(ray, out float d) && d < nearest) { nearest = d; hit = i; }
            }
            if (hit >= 0) { OpenFish(hit); if (mobileTouch) touchConsumed = true; else e.Use(); }
        }
        public void Dispose() { }
    }
}
