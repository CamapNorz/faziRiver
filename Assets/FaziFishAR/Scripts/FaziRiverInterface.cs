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
        readonly FaziFishARController owner;
        readonly FaziFishExhibit exhibit;
        readonly Font font, displayFont;
        readonly Texture2D rounded, rule;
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
            rounded = CreateMask(32, 8);
            rule = Texture2D.whiteTexture;
        }

        static Texture2D CreateMask(int size, int radius)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Fazi HUD corner mask", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0, Mathf.Abs(x + .5f - size / 2f) - (size / 2f - radius));
                float dy = Mathf.Max(0, Mathf.Abs(y + .5f - size / 2f) - (size / 2f - radius));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(radius + .5f - Mathf.Sqrt(dx * dx + dy * dy)) * 255));
            }
            t.SetPixels32(pixels); t.Apply(false, true);
            return t;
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
        void Patch(Rect r, float radius, Color c)
        {
            if (r.width <= 0 || r.height <= 0) return;
            radius = Mathf.Min(radius, r.width * .5f, r.height * .5f);
            var old = Gui.color; Gui.color = c;
            const float u = .25f, o = .75f, seam = .015625f;
            Gui.DrawTextureWithTexCoords(At(r.x, r.y, radius, radius), rounded, At(0, o, u, u));
            Gui.DrawTextureWithTexCoords(At(r.xMax - radius, r.y, radius, radius), rounded, At(o, o, u, u));
            Gui.DrawTextureWithTexCoords(At(r.x, r.yMax - radius, radius, radius), rounded, At(0, 0, u, u));
            Gui.DrawTextureWithTexCoords(At(r.xMax - radius, r.yMax - radius, radius, radius), rounded, At(o, 0, u, u));
            // Sample the solid middle. Each strip fills the space between two corner quads.
            Gui.DrawTextureWithTexCoords(At(r.x + radius, r.y, r.width - radius * 2, r.height), rounded, At(.5f - seam, .5f - seam, seam * 2, seam * 2));
            Gui.DrawTextureWithTexCoords(At(r.x, r.y + radius, radius, r.height - radius * 2), rounded, At(.5f - seam, .5f - seam, seam * 2, seam * 2));
            Gui.DrawTextureWithTexCoords(At(r.xMax - radius, r.y + radius, radius, r.height - radius * 2), rounded, At(.5f - seam, .5f - seam, seam * 2, seam * 2));
            Gui.color = old;
        }
        void Frame(Rect r, Color fill, Color edge)
        {
            Patch(r, 15, edge);
            Patch(Inset(r, 1), 14, fill);
        }
        void Label(Rect r, string s, GUIStyle style, Color? color = null)
        {
            Color prior = style.normal.textColor;
            if (color.HasValue) style.normal.textColor = color.Value;
            Gui.Label(r, s, style);
            style.normal.textColor = prior;
        }
        bool Tap(Rect r, string label, bool selected = false, bool strong = false)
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
            Rect silhouette = Inset(r, held ? 2 : 0);
            float radius = strong ? Mathf.Min(20, silhouette.height * .5f) : 11;
            if (strong && !selected)
            {
                Patch(silhouette, radius, Bright);
                Patch(Inset(silhouette, 1), Mathf.Max(1, radius - 1), hovering || held ? Rule : Ink);
            }
            else Patch(silhouette, radius, selected ? Bright : hovering || held ? Rule : Tile);
            // The selected tab or on toggle has a stroke as a second cue, beyond color.
            if (selected)
                Patch(At(silhouette.center.x - 9, silhouette.yMax - 8, 18, 2), 1, Ink);
            else if (held)
                Patch(At(silhouette.center.x - 9, silhouette.yMax - 6, 18, 2), 1, Paper);
            SetButtonTone(selected ? Ink : Paper);
            bool pressed;
            if (mobileTouch)
            {
                Label(r, label, button);
                pressed = touchDrawing && releasedTouch && !swipe && !touchConsumed
                    && TouchContains(r, fingerStart) && TouchContains(r, fingerPosition);
                if (pressed) touchConsumed = true;
            }
            else pressed = Gui.Button(r, label, button);
            return pressed;
        }
        void SetButtonTone(Color c) { button.normal.textColor = button.hover.textColor = button.active.textColor = button.focused.textColor = c; }

        public void Draw()
        {
            if (!owner || !exhibit || owner.fish == null || owner.fish.Length == 0) return;
            Rect safe = Screen.safeArea;
            if (safe.width < 1 || safe.height < 1) safe = new Rect(0, 0, Screen.width, Screen.height);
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
                float footerH = mode == Mode.Preview ? 56 + rows * 54
                    : rows == 0 ? 60 : 44 + rows * 54;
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
            float navWidth = doubleNav ? w - Margin * 2 : 450;
            header = At(Margin, Margin, w - Margin * 2, doubleNav ? 104 : 56);
            float brandW = 152;
            Rect brand = At(header.x, header.y, brandW, 49);
            Patch(brand, 12, Ink);
            Pixel(At(brand.x + 12, brand.y + 12, 2, 25), Bright);
            Label(At(brand.x + 21, brand.y + 5, brandW - 26, 32), "筏子溪", title);
            Label(At(brand.x + 21, brand.y + 32, brandW - 26, 18), "水下圖鑑", meta);

            float left = doubleNav ? header.x : header.xMax - navWidth;
            float top = doubleNav ? header.y + 53 : header.y;
            float gap = 6, width = (navWidth - gap * 3) / 4f;
            if (Tap(At(left, top, width, Line), "圖鑑", mode == Mode.Preview) && mode != Mode.Preview) { owner.EnterPreview(); exhibit.showInfo = false; exhibit.showSettings = false; }
            if (Tap(At(left + width + gap, top, width, Line), "掃描", mode == Mode.Camera, true) && mode != Mode.Camera) { exhibit.showInfo = false; exhibit.showSettings = false; if (mode == Mode.Demo) owner.EnterPreview(); owner.EnterAR(); }
            if (Tap(At(left + (width + gap) * 2, top, width, Line), "多卡示範", mode == Mode.Demo) && mode != Mode.Demo) owner.EnterSimulation();
            if (Tap(At(left + (width + gap) * 3, top, width, Line), "設定", exhibit.showSettings))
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
            if (Tap(At(x, y, a, 45), exhibit.simulationCount == 2 ? "改為六張" : "改為兩張"))
                exhibit.SetSimulationCount(exhibit.simulationCount == 2 ? 6 : 2);
            if (Tap(At(x + a + 5, y, simulation.width - a - 25, 45), owner.fish[0].tracked ? "遮住第一張" : "恢復第一張"))
                owner.SetTracked(owner.fish[0], !owner.fish[0].tracked);
            Label(At(x, y + 59, 91, 24), "圖卡間距", meta);
            exhibit.cardSpacing = Slider(At(x + 90, y + 54, simulation.width - 112, 42), exhibit.cardSpacing, .13f, .42f);
        }
        void ScanPrompt()
        {
            const string heading = "把完整圖卡放進畫面";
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
            string eyebrow = guide ? "物種圖鑑 · " + owner.fish.Length + " 種魚" : demo ? "離線示範 · " + items + " 張圖卡" : "已辨識 " + items + " 張圖卡";
            string hint = demo ? "真實辨識請切換掃描。" : guide ? owner.status : items > 0 ? exhibit.relation : exhibit.qualityHint;
            float badgeW = Mathf.Min(dock.width, guide ? 500 : 440);
            float badgeH = guide ? 49 : items == 0 ? 58 : 42;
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
                Rect c = At(dock.x + (n % cols) * (width + 6), dock.y + (guide ? 54 : 44) + (n / cols) * 54, width, Line);
                bool focused = (guide ? owner.selected : exhibit.focus) == i && (guide || exhibit.showInfo);
                string label = guide ? owner.fish[i].displayName : "觀察 " + (n + 1).ToString("00");
                if (Tap(c, label, focused)) OpenFish(i);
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
            if (Tap(At(drawer.xMax - 71, drawer.y + 8, 60, Line), "收起"))
            { exhibit.showInfo = exhibit.showSettings = false; return; }
            string heading = settings ? "展示設定" : owner.fish[focus].displayName;
            Label(At(x, drawer.y + 17, width - 70, 31), heading, headline);
            if (!settings)
            {
                var fish = owner.fish[focus];
                Label(At(x, drawer.y + 49, width, 19), fish.scientificName, latin);
            }
            float top = settings ? 61 : 75;
            Rect scrollRect = At(x, drawer.y + top, width, drawer.height - top - 10);
            float contentW = Mathf.Max(60, width - 17);
            float contentH = settings ? (mode == Mode.Preview ? 396 : 322) : DetailsHeight(focus, contentW);
            if (scrollRect.height < 2) return;
            TouchScroll(scrollRect, contentH);
            scroll = Gui.BeginScrollView(scrollRect, scroll, At(0, 0, contentW, contentH), false, contentH > scrollRect.height);
            clippedTouch = true; touchClip = scrollRect; clipOffset = scrollRect.position - scroll;
            if (settings) Settings(mode, contentW); else Details(focus, contentW);
            clippedTouch = false;
            Gui.EndScrollView();
        }
        // Keep the original database variant in the fact table; this bundled
        // font subset uses the common spelling already shown in the scene.
        static string NoteForDisplay(FaziFishFact f) => f.note.Replace("\U00029F27", "賓");
        float DetailsHeight(int focus, float width)
        {
            var f = FaziFishFacts.Get(focus);
            string[] lines = { f.feature, f.habitat, f.diet, NoteForDisplay(f), "模型、動作與棲地為展示示意，不是筏子溪現地調查紀錄。" };
            float value = 116;
            foreach (string s in lines) value += body.CalcHeight(new GUIContent(s), width - 20) + 39;
            return value;
        }
        void Details(int focus, float width)
        {
            var f = FaziFishFacts.Get(focus);
            Patch(At(0, 0, width, 28), 9, f.introduced ? AmberBg : Tile);
            Label(At(9, 6, width - 18, 21), f.introduced ? "外來魚種 · 勿棄養或放流" : "臺灣原生魚種", meta, f.introduced ? Amber : Bright);
            float y = 35;
            Section("辨識特徵", f.feature, width, ref y);
            Section("棲息環境", f.habitat, width, ref y);
            Section("食性", f.diet, width, ref y);
            Section("關於這種魚", NoteForDisplay(f), width, ref y);
            Section("展示說明", "模型、動作與棲地為展示示意，不是筏子溪現地調查紀錄。", width, ref y);
            if (Tap(At(0, y + 4, width, Line), "開啟臺灣魚類資料庫")) Application.OpenURL(f.url);
        }
        void Section(string k, string v, float width, ref float y)
        {
            float t = body.CalcHeight(new GUIContent(v), width - 20);
            Pixel(At(0, y + t + 31, width, 1), Rule);
            Label(At(2, y + 6, width - 4, 19), k, meta, Bright);
            Label(At(2, y + 25, width - 4, t + 4), v, body);
            y += t + 39;
        }
        void Settings(Mode mode, float width)
        {
            string State(bool on) => on ? "開啟" : "關閉";
            if (Tap(At(0, 1, width, Line), "河床與水光：" + State(exhibit.habitats), exhibit.habitats)) exhibit.habitats = !exhibit.habitats;
            if (Tap(At(0, 55, width, Line), "魚群避讓：" + State(exhibit.interactions), exhibit.interactions)) exhibit.interactions = !exhibit.interactions;
            if (Tap(At(0, 109, width, Line), "魚上方的觀察按鈕：" + State(exhibit.labels), exhibit.labels)) exhibit.labels = !exhibit.labels;
            float y = 174;
            if (mode == Mode.Preview)
            {
                if (Tap(At(0, 163, width, Line), "模型自動旋轉：" + State(owner.autoRotate), owner.autoRotate)) owner.autoRotate = !owner.autoRotate;
                Label(At(0, 224, width, 20), "模型大小", meta);
                owner.modelScale = Slider(At(0, 244, width - 8, 42), owner.modelScale, .5f, 2f);
                y = 284;
            }
            Label(At(0, y, width, 86), "圖卡平放，沿河道排列；可同時辨識多張。避免強烈反光，圖卡預設寬度為 20 cm。", body);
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
            Rect safe = Screen.safeArea;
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
        public void Dispose()
        {
            if (rounded) UnityEngine.Object.Destroy(rounded);
        }
    }
}
