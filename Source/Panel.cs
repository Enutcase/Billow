using System; using System.Collections.Generic; using System.Globalization; using System.IO; using KSP.UI.Screens; using UnityEngine; using UnityEngine.UI;
// One menu style for my mods. The same file is compiled into each of them, so none needs another one to be installed.
// Gives a button in the game's own list of mods (right side in flight, bottom row at the Space Center) and a window that saves by itself.
namespace ModPanel
{
    abstract class Panel : MonoBehaviour
    {
        protected abstract string Title { get; } protected abstract string Folder { get; } protected virtual string[] Tabs => null; protected virtual float Width => 380; protected virtual int Slot => 0;   // starting place, so that two open menus do not cover each other
        protected abstract void Page(int tab); protected abstract void Save(); protected abstract float Picture(float x, float y);   // icon: how much of it covers the point, x and y from -1 to 1
        protected virtual bool ShowAnyway => false;   // also while the game's interface is hidden
        protected virtual void Extra() { }            // drawn outside the window
        ApplicationLauncherButton button; Texture2D icon; bool open, hidden, hover, locked, moved, shrink; protected int tab; Rect win = new Rect(-1, -1, 0, 0); float saveAt; RectTransform shield; GameObject shieldRoot;
        public bool Open => open;
        string Place => KSPUtil.ApplicationRootPath + "GameData/" + Folder + "/PluginData/menu.cfg"; string LockId => "menu of " + Folder;
        protected const ApplicationLauncher.AppScenes Where = ApplicationLauncher.AppScenes.SPACECENTER | ApplicationLauncher.AppScenes.FLIGHT | ApplicationLauncher.AppScenes.MAPVIEW | ApplicationLauncher.AppScenes.TRACKSTATION;

        protected virtual void Awake()
        {
            DontDestroyOnLoad(gameObject); var n = File.Exists(Place) ? ConfigNode.Load(Place) : null; if (n != null) { float x = -1, y = -1; n.TryGetValue("x", ref x); n.TryGetValue("y", ref y); n.TryGetValue("tab", ref tab); win.x = x; win.y = y; moved = x >= 0; }
            GameEvents.onGUIApplicationLauncherReady.Add(AddButton); GameEvents.onHideUI.Add(Hide); GameEvents.onShowUI.Add(Unhide); GameEvents.onGameSceneLoadRequested.Add(Leave); if (ApplicationLauncher.Ready) AddButton();
        }
        protected virtual void OnDestroy()
        {
            GameEvents.onGUIApplicationLauncherReady.Remove(AddButton); GameEvents.onHideUI.Remove(Hide); GameEvents.onShowUI.Remove(Unhide); GameEvents.onGameSceneLoadRequested.Remove(Leave);
            if (button != null && ApplicationLauncher.Instance != null) ApplicationLauncher.Instance.RemoveModApplication(button); if (shieldRoot != null) Destroy(shieldRoot); Unlock(); Mute(false);
        }
        void Hide() { hidden = true; } void Unhide() { hidden = false; }
        void Leave(GameScenes s) { Set(false); hidden = false; hover = false; }
        void AddButton() { if (button != null || ApplicationLauncher.Instance == null) return; if (icon == null) icon = Draw(64, Picture); button = ApplicationLauncher.Instance.AddModApplication(() => open = true, () => Set(false), () => hover = true, () => hover = false, null, null, Where, icon); }
        public void Set(bool on) { if (button != null) { if (on) button.SetTrue(false); else button.SetFalse(false); } open = on; if (!on) { Kit.Quiet(); Mute(false); } if (!on && saveAt > 0) Store(); }
        static Texture2D Draw(int size, Func<float, float, float> f) { var t = new Texture2D(size, size, TextureFormat.ARGB32, false) { hideFlags = HideFlags.HideAndDontSave, name = "menu icon" }; for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) { float a = 0; for (int i = 0; i < 16; i++) a += Mathf.Clamp01(f(((x + (i % 4 + 0.5f) / 4) / size * 2 - 1) * 1.12f, ((y + (i / 4 + 0.5f) / 4) / size * 2 - 1) * 1.12f)); t.SetPixel(x, y, new Color(0.93f, 0.94f, 0.95f, a / 16)); } t.Apply(); return t; }

        // ----- saving -----
        protected void Touch() { saveAt = Time.unscaledTime + 0.6f; }
        void Store() { saveAt = 0; try { Directory.CreateDirectory(Path.GetDirectoryName(Place)); Save(); var n = new ConfigNode(); if (moved) { n.AddValue("x", Mathf.Round(win.x)); n.AddValue("y", Mathf.Round(win.y)); } n.AddValue("tab", tab); n.Save(Place); } catch (Exception e) { Debug.LogWarning("[" + Folder + "] settings not saved: " + e.Message); } }

        // ----- clicks on the window must not reach the game behind it -----
        protected static float Scale => Mathf.Clamp(GameSettings.UI_SCALE * GameSettings.UI_SCALE_APPS * Mathf.Max(1, Screen.height / 1080f), 0.7f, 3);
        protected static Vector2 Mouse => new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y) / Scale;
        bool Drawn => open && (!hidden || ShowAnyway);
        string TypeId => LockId + ", typing"; bool mute; void Mute(bool x) { if (x == mute) return; mute = x; if (x) InputLockManager.SetControlLock(ControlTypes.All, TypeId); else InputLockManager.RemoveControlLock(TypeId); }   /* ControlTypes.All: everything but the interface */
        void Unlock() { if (locked) InputLockManager.RemoveControlLock(LockId); locked = false; }
        protected virtual void Update()
        {
            if (saveAt > 0 && Time.unscaledTime > saveAt) Store(); bool d = Drawn; if (!d || Kit.Lost) Kit.Quiet(); Mute(d && Kit.typing != null); bool over = d && win.width > 0 && win.Contains(Mouse); if (!over && Input.GetMouseButtonDown(0)) Kit.Quiet();
            if (over && !locked) { InputLockManager.SetControlLock(ControlTypes.CAMERACONTROLS | ControlTypes.UI_DRAGGING | ControlTypes.KSC_ALL | ControlTypes.TRACKINGSTATION_UI | ControlTypes.MAP_UI | ControlTypes.TARGETING | ControlTypes.MANNODE_ADDEDIT | ControlTypes.MANNODE_DELETE, LockId); locked = true; } else if (!over) Unlock();
            if (d && shieldRoot == null) { shieldRoot = new GameObject("menu shield", typeof(Canvas), typeof(GraphicRaycaster)); DontDestroyOnLoad(shieldRoot); var c = shieldRoot.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 30000; var g = new GameObject("shield", typeof(Image)); g.transform.SetParent(shieldRoot.transform, false); g.GetComponent<Image>().color = Color.clear; shield = (RectTransform)g.transform; shield.anchorMin = shield.anchorMax = shield.pivot = new Vector2(0, 1); }
            if (shieldRoot != null) { if (shieldRoot.activeSelf != d) shieldRoot.SetActive(d); if (d) { shield.anchoredPosition = new Vector2(win.x, -win.y) * Scale; shield.sizeDelta = win.size * Scale; } }
        }

        // ----- drawing -----
        void OnGUI()
        {
            bool d = Drawn; if (!d && !hover) { Extra(); return; } Kit.Make(); var old = GUI.matrix; var skin = GUI.skin;
            Extra(); GUI.depth = -1000;   // MechJeb's tab still draws over every window, so the first place is below its menu
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1)); float w = Screen.width / Scale, h = Screen.height / Scale;
            if (hover && !hidden) { var c = new GUIContent(Title); Vector2 z = Kit.tip.CalcSize(c), m = Mouse; GUI.Label(new Rect(Mathf.Clamp(m.x - z.x - 18, 4, w - z.x - 50), Mathf.Clamp(m.y - z.y / 2, 4, h - z.y - 48), z.x, z.y), c, Kit.tip); }
            if (d)
            {
                if (win.x < 0) { win.x = w - Width - 60 - Slot * 40; win.y = 335 + Slot * 30; } win.width = Width; if (shrink && Event.current.type == EventType.Layout) { shrink = false; win.height = 0; } var was = win.position; win = GUILayout.Window(GetHashCode(), win, Body, GUIContent.none, Kit.window, GUILayout.Width(Width)); if (Kit.front) { Kit.front = false; GUI.FocusWindow(GetHashCode()); } win.x = Mathf.Clamp(win.x, 0, Mathf.Max(0, w - win.width)); win.y = Mathf.Clamp(win.y, 0, Mathf.Max(0, h - Mathf.Max(win.height, 60)));
                if ((was - win.position).sqrMagnitude > 0.1f && Input.GetMouseButton(0)) { moved = true; Touch(); }
            }
            GUI.matrix = old; GUI.skin = skin;
        }
        void Body(int id)
        {
            GUI.changed = false; GUILayout.BeginHorizontal(); GUILayout.Label(Title, Kit.title); GUILayout.FlexibleSpace(); if (GUILayout.Button("×", Kit.close, GUILayout.Width(26), GUILayout.Height(26))) Set(false); GUILayout.EndHorizontal(); GUI.changed = false;
            if (Tabs != null) { GUILayout.BeginHorizontal(); for (int i = 0; i < Tabs.Length; i++) if (GUILayout.Button(Tabs[i], i == tab ? Kit.tabOn : Kit.tab)) { if (tab != i) { Kit.Quiet(); tab = i; shrink = true; Touch(); } } GUILayout.EndHorizontal(); GUILayout.Space(4); tab = Mathf.Clamp(tab, 0, Tabs.Length - 1); }
            try { Page(tab); } catch (ExitGUIException) { throw; } catch (ArgumentException) { throw; } catch (Exception e) { Kit.Note("This page failed: " + e.Message); if (Time.frameCount % 300 == 0) Debug.LogException(e); }
            if (GUI.changed) Touch(); Mute(Kit.typing != null); GUI.DragWindow(new Rect(0, 0, Width, 34));
        }
        protected void Shrink() { shrink = true; }
    }

    static class Kit
    {
        // a switch and a key among the rows, with the same dot
        static bool Dot(Rect r, bool changed) { if (!changed) return false; if (Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(r.x, r.y + 9, 8, 8), thumb.active.background); return GUI.Button(new Rect(r.x - 6, r.y, 20, 26), GUIContent.none, empty); }
        public static bool Flip(string s, bool v, bool changed, out bool back) { Rect r = GUILayoutUtility.GetRect(100, 26, GUILayout.ExpandWidth(true)); back = Dot(r, changed); GUI.Label(new Rect(r.x + 14, r.y, r.width - 60, 26), s, text); GUI.DrawTexture(new Rect(r.xMax - 36, r.y + 3, 36, 20), v ? on : off); if (GUI.Button(new Rect(r.x + 14, r.y, r.width - 14, 26), GUIContent.none, empty)) { v = !v; GUI.changed = true; } return v; }
        public static KeyCode PressKey(string id, string s, KeyCode v, bool changed, out bool back)
        {
            Rect r = GUILayoutUtility.GetRect(100, 26, GUILayout.ExpandWidth(true)), o = new Rect(r.xMax - 122, r.y + 1, 122, 24); back = Dot(r, changed); GUI.Label(new Rect(r.x + 14, r.y, r.width - 140, 26), s, text); var e = Event.current;
            if (typing != id) { if (GUI.Button(o, v.ToString(), number)) { Type(id, ""); grab = false; } return v; }
            drawnAt = Time.frameCount; GUI.Label(o, "press a key", number); if (e.type == EventType.MouseDown) Quiet(); if (e.type != EventType.KeyDown || e.keyCode == KeyCode.None || e.keyCode >= KeyCode.RightShift && e.keyCode <= KeyCode.AltGr) return v; e.Use(); Quiet(); if (e.keyCode == KeyCode.Escape) return v; GUI.changed = true; return e.keyCode;
        }
        public static GUIStyle window, title, close, tab, tabOn, text, dim, value, head, button, held, primary, stop, pick, pickOn, tip, field, fieldHint, number, number0, fillHigh, bar, fill, groove, thumb, empty; static Texture2D on, off, knob, line;
        static readonly Color Back = new Color(0.115f, 0.125f, 0.145f, 0.965f), Edge = new Color(0.27f, 0.29f, 0.33f, 1), Raised = new Color(0.20f, 0.215f, 0.245f, 1), High = new Color(0.27f, 0.29f, 0.33f, 1), Lime = new Color(0.71f, 0.90f, 0.20f, 1), LimeHi = new Color(0.79f, 0.96f, 0.32f, 1), Red = new Color(0.86f, 0.33f, 0.22f, 1), RedHi = new Color(0.94f, 0.42f, 0.30f, 1), Ink = new Color(0.91f, 0.92f, 0.94f, 1), Soft = new Color(0.66f, 0.69f, 0.74f, 1), Dark = new Color(0.08f, 0.10f, 0.05f, 1);
        public static void Make()
        {
            if (window != null && window.normal.background != null && on != null) return; var f = HighLogic.UISkin != null ? HighLogic.UISkin.font : null;
            text = new GUIStyle { font = f, fontSize = 14, alignment = TextAnchor.MiddleLeft, wordWrap = false, padding = new RectOffset(0, 0, 3, 3) }; text.normal.textColor = Ink; dim = new GUIStyle(text) { fontSize = 12, wordWrap = true, padding = new RectOffset(0, 0, 0, 4) }; dim.normal.textColor = Soft; value = new GUIStyle(text) { alignment = TextAnchor.MiddleRight }; value.normal.textColor = Lime;
            title = new GUIStyle(text) { fontSize = 18, fontStyle = FontStyle.Bold, padding = new RectOffset(0, 0, 2, 6) }; head = new GUIStyle(text) { fontSize = 13, fontStyle = FontStyle.Bold, padding = new RectOffset(0, 0, 10, 4) }; head.normal.textColor = Soft;
            window = new GUIStyle { padding = new RectOffset(14, 14, 10, 14), border = new RectOffset(10, 10, 10, 10) }; window.normal.background = window.onNormal.background = Box(32, 7, Back, Edge);
            button = Btn(Raised, High, Ink); primary = Btn(Lime, LimeHi, Dark); primary.fontSize = 16; primary.fontStyle = FontStyle.Bold; primary.fixedHeight = 38; held = Btn(Lime, LimeHi, Dark); stop = Btn(Red, RedHi, Color.white); stop.fontSize = 16; stop.fontStyle = FontStyle.Bold; stop.fixedHeight = 38;
            tab = Btn(new Color(0, 0, 0, 0), Raised, Soft); tab.fontStyle = FontStyle.Bold; tabOn = Btn(High, High, Ink); tabOn.fontStyle = FontStyle.Bold; close = Btn(new Color(0, 0, 0, 0), Red, Soft); close.fontSize = 18; close.padding = new RectOffset(0, 0, 0, 2);
            pick = Btn(Raised, High, Ink); pick.alignment = TextAnchor.MiddleLeft; pick.fontSize = 13; pick.fixedHeight = 25; pick.padding = new RectOffset(10, 6, 4, 2); pickOn = Btn(Lime, LimeHi, Dark); pickOn.alignment = TextAnchor.MiddleLeft; pickOn.fontSize = 13; pickOn.fixedHeight = 25; pickOn.padding = pick.padding;
            tip = new GUIStyle(text) { fontStyle = FontStyle.Bold, padding = new RectOffset(10, 10, 6, 6), border = new RectOffset(10, 10, 10, 10) }; tip.normal.background = window.normal.background; empty = new GUIStyle();
            bar = new GUIStyle { fixedHeight = 6, border = new RectOffset(3, 3, 3, 3), margin = new RectOffset(4, 4, 11, 8) }; bar.normal.background = Box(12, 3, High, High); fill = new GUIStyle(bar); fill.normal.background = Box(12, 3, Lime, Lime); fillHigh = new GUIStyle { border = new RectOffset(3, 3, 3, 3) }; fillHigh.normal.background = Box(12, 3, Soft, Soft); groove = new GUIStyle { fixedHeight = 16 };
            field = new GUIStyle(text) { padding = new RectOffset(9, 9, 3, 3), border = new RectOffset(6, 6, 6, 6), clipping = TextClipping.Clip }; field.normal.background = field.focused.background = field.hover.background = Box(20, 5, new Color(0.07f, 0.075f, 0.09f, 1), Edge); field.focused.textColor = field.hover.textColor = Ink; fieldHint = new GUIStyle(field); fieldHint.normal.textColor = fieldHint.hover.textColor = Soft;
            number = new GUIStyle(field) { alignment = TextAnchor.MiddleRight, padding = new RectOffset(4, 5, 2, 2) }; number.normal.textColor = number.focused.textColor = number.hover.textColor = Lime; number0 = new GUIStyle(number); number0.normal.background = null; thumb = new GUIStyle { fixedWidth = 16, fixedHeight = 16, margin = new RectOffset(0, 0, 0, 0) }; knob = Box(32, 16, Ink, Ink); thumb.normal.background = thumb.hover.background = knob; thumb.active.background = Box(32, 16, Lime, Lime);
            on = Pill(Lime, Dark, true); off = Pill(High, Soft, false); line = Box(4, 0, Edge, Edge);
        }
        static GUIStyle Btn(Color c, Color hi, Color ink) { var s = new GUIStyle(text) { alignment = TextAnchor.MiddleCenter, fixedHeight = 28, padding = new RectOffset(10, 10, 3, 4), margin = new RectOffset(2, 2, 2, 2), border = new RectOffset(6, 6, 6, 6), clipping = TextClipping.Clip }; s.normal.background = c.a > 0 ? Box(20, 5, c, c) : null; s.normal.textColor = ink; s.hover.background = Box(20, 5, hi, hi); s.hover.textColor = c.a > 0 ? ink : Ink; s.active.background = Box(20, 5, c.a > 0 ? c * 0.85f + new Color(0, 0, 0, 0.15f) : High, hi); s.active.textColor = s.hover.textColor; return s; }
        static float Cover(float x, float y, float w, float h, float r) { float dx = Mathf.Abs(x - w / 2) - (w / 2 - r), dy = Mathf.Abs(y - h / 2) - (h / 2 - r); return Mathf.Clamp01(0.5f - (new Vector2(Mathf.Max(dx, 0), Mathf.Max(dy, 0)).magnitude + Mathf.Min(Mathf.Max(dx, dy), 0) - r)); }
        static Texture2D Box(int n, float r, Color fill, Color edge) { var t = new Texture2D(n, n, TextureFormat.ARGB32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp }; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float a = Cover(x + 0.5f, y + 0.5f, n, n, r), b = Cover(x - 0.5f, y - 0.5f, n - 2, n - 2, Mathf.Max(r - 1, 0)); Color c = Color.Lerp(edge, fill, b); c.a *= a; t.SetPixel(x, y, c); } t.Apply(); return t; }
        static Texture2D Pill(Color c, Color k, bool right) { const int w = 72, h = 40; var t = new Texture2D(w, h, TextureFormat.ARGB32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp }; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float a = Cover(x + 0.5f, y + 0.5f, w, h, h / 2f), b = Mathf.Clamp01(14.5f - new Vector2(x + 0.5f - (right ? w - 20 : 20), y + 0.5f - 20).magnitude); var q = Color.Lerp(c, k, b); q.a = a; t.SetPixel(x, y, q); } t.Apply(); return t; }

        public static void Head(string s) { GUILayout.Label(s, head); }
        public static void Note(string s) { GUILayout.Label(s, dim); }
        public static void Line() { GUILayout.Space(8); var r = GUILayoutUtility.GetRect(10, 1, GUILayout.ExpandWidth(true)); GUI.DrawTexture(r, line); GUILayout.Space(4); }
        public static bool Switch(string s, bool v, string note = null, bool can = true)
        {
            bool en = GUI.enabled; GUI.enabled = en && can; Rect r = GUILayoutUtility.GetRect(100, 26, GUILayout.ExpandWidth(true)); var was = GUI.color; if (!GUI.enabled) GUI.color = new Color(1, 1, 1, 0.75f); GUI.Label(new Rect(r.x, r.y, r.width - 46, r.height), s, text); GUI.DrawTexture(new Rect(r.xMax - 36, r.y + 3, 36, 20), v ? on : off);
            if (GUI.Button(r, GUIContent.none, empty)) { v = !v; GUI.changed = true; } if (note != null) Note(note); GUI.color = was; GUI.enabled = en; return v;
        }
        // small tick in front of a camera
        public static bool Tick(bool v) { Rect r = GUILayoutUtility.GetRect(32, 25, GUILayout.Width(32)); GUI.DrawTexture(new Rect(r.x + 1, r.y + 6, 27, 15), v ? on : off); if (GUI.Button(r, GUIContent.none, empty)) { v = !v; GUI.changed = true; } return v; }
        public static float Slide(string s, float v, float a, float b, string low = null, string high = null, string f = "0.0")
        {
            Rect r = GUILayoutUtility.GetRect(100, 26, GUILayout.ExpandWidth(true)); GUI.Label(new Rect(r.x, r.y, 124, 26), s, text); Rect q = new Rect(r.x + 128, r.y + 5, r.width - 128 - 48, 16); if (Event.current.type == EventType.Repaint) { bar.Draw(new Rect(q.x, q.y + 5, q.width, 6), false, false, false, false); float k = Mathf.InverseLerp(a, b, v); if (k > 0.02f) fill.Draw(new Rect(q.x, q.y + 5, Mathf.Max(8, 8 + (q.width - 16) * k), 6), false, false, false, false); }
            float n = GUI.HorizontalSlider(q, v, a, b, groove, thumb); GUI.Label(new Rect(r.xMax - 44, r.y, 44, 26), n <= a + (b - a) * 0.005f && low != null ? low : n >= b - (b - a) * 0.005f && high != null ? high : n.ToString(f, CultureInfo.InvariantCulture), value); if (Mathf.Abs(n - v) > 1e-6f) GUI.changed = true; return n;
        }
        // ----- typing. "typing" names the field that has the keyboard; the panel locks the ship while there is one: a space would fire the next stage, a point would change the time warp -----
        public static string typing; static string typed; static bool grab;
        public static void Quiet() { if (typing == null) return; typing = null; GUIUtility.keyboardControl = 0; }
        static bool Key(KeyCode a, KeyCode b = KeyCode.None) { var e = Event.current; if (e.type != EventType.KeyDown || e.keyCode != a && (b == KeyCode.None || e.keyCode != b)) return false; e.Use(); return true; }
        // the text of the field "id" after this event. "end": 1 = Enter or a click elsewhere, -1 = Esc
        static string Field(Rect r, string id, string s, GUIStyle look, out int end)
        {
            drawnAt = Time.frameCount; end = 0; if (Key(KeyCode.Return, KeyCode.KeypadEnter)) end = 1; else if (Key(KeyCode.Escape)) end = -1; else if (Event.current.type == EventType.MouseDown && !r.Contains(Event.current.mousePosition)) end = 1;
            GUI.SetNextControlName(id); s = GUI.TextField(r, s, 40, look); if (grab && Event.current.type == EventType.Repaint) { grab = false; GUI.FocusControl(id); var t = (TextEditor)GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl); if (t != null) t.SelectAll(); } if (end != 0) Quiet(); return s;
        }
        public static bool front;   // the window must take the keyboard, or it goes to the last window that was clicked
        static int drawnAt; public static bool Lost => typing != null && Time.frameCount - drawnAt > 5;   // its field is no longer on the page: nobody would ever close it, and the ship would stay locked
        public static void Type(string id, string start) { front = true; drawnAt = Time.frameCount; typing = id; typed = start; grab = true; }
        // one line to search with. Returns what stands in it
        public static string Search(string s, string hint, string id = "search")
        {
            Rect r = GUILayoutUtility.GetRect(100, 28, GUILayout.ExpandWidth(true)); Rect f = new Rect(r.x, r.y, r.width - (s != "" ? 32 : 0), 26);
            if (typing == id) { int end; bool c = GUI.changed; string n = Field(f, id, s, field, out end); GUI.changed = c; if (end < 0) n = ""; s = n; } else { if (GUI.Button(f, s == "" ? hint : s, s == "" ? fieldHint : field)) Type(id, s); }
            if (r.width - f.width > 1 && GUI.Button(new Rect(r.xMax - 26, r.y, 26, 26), "×", close)) { s = ""; Quiet(); } return s;
        }
        // a slider with room for a long name. A dot marks a changed value; a click on it asks for the standard. A click on the number lets you type one, which may lie outside the slider and stays until the slider is moved
        public static float Row(string id, string s, float v, float a, float b, int digits, bool changed, out bool back)
        {
            Rect r = GUILayoutUtility.GetRect(100, 26, GUILayout.ExpandWidth(true)); back = false; if (changed) { if (Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(r.x, r.y + 9, 8, 8), thumb.active.background); if (GUI.Button(new Rect(r.x - 6, r.y, 20, 26), GUIContent.none, empty)) back = true; }
            GUI.Label(new Rect(r.x + 14, r.y, 204, 26), s, text); Rect q = new Rect(r.x + 222, r.y + 5, r.width - 222 - 62, 16), o = new Rect(r.xMax - 54, r.y + 1, 54, 24); float at = Mathf.Clamp(v, a, b); string f = "F" + digits; if (Event.current.type == EventType.Repaint) { bar.Draw(new Rect(q.x, q.y + 5, q.width, 6), false, false, false, false); float k = Mathf.InverseLerp(a, b, at); if (k > 0.02f) fill.Draw(new Rect(q.x, q.y + 5, Mathf.Max(8, 8 + (q.width - 16) * k), 6), false, false, false, false); }
            if (typing == id) { int end; bool c = GUI.changed; typed = Field(o, id, typed, number, out end); GUI.changed = c; float x; if (end > 0 && float.TryParse(typed.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out x) && !float.IsNaN(x) && !float.IsInfinity(x)) { GUI.changed = true; return x; } }
            else if (GUI.Button(o, v.ToString(f, CultureInfo.InvariantCulture), number0)) Type(id, v.ToString(f, CultureInfo.InvariantCulture));
            float n = GUI.HorizontalSlider(q, at, a, b, groove, thumb); if (Mathf.Abs(n - at) < 1e-6f) return v; GUI.changed = true; return n;
        }
        // a row that shows a colour; true = clicked, to open or close its sliders
        public static bool Swatch(string s, Color c, bool open, bool changed, out bool back)
        {
            Rect r = GUILayoutUtility.GetRect(100, 26, GUILayout.ExpandWidth(true)); back = false; if (changed) { if (Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(r.x, r.y + 9, 8, 8), thumb.active.background); if (GUI.Button(new Rect(r.x - 6, r.y, 20, 26), GUIContent.none, empty)) back = true; }
            GUI.Label(new Rect(r.x + 14, r.y, 204, 26), s, text); float m = Mathf.Max(1, c.r, c.g, c.b); var was = GUI.color; Rect q = new Rect(r.x + 222, r.y + 4, r.width - 222 - 62, 18); GUI.DrawTexture(q, line); GUI.color = new Color(c.r / m, c.g / m, c.b / m, was.a); GUI.DrawTexture(new Rect(q.x + 1, q.y + 1, q.width - 2, q.height - 2), Texture2D.whiteTexture); GUI.color = was;
            GUI.Label(new Rect(r.xMax - 54, r.y + 1, 54, 24), open ? "close" : "change", number0); return GUI.Button(new Rect(r.x + 14, r.y, r.width - 14, 26), GUIContent.none, empty);
        }
        public static bool Pick(string s, bool on, params GUILayoutOption[] o) => GUILayout.Button(s, on ? pickOn : pick, o);
        public static void Under(string s) { GUILayout.BeginHorizontal(); GUILayout.Space(14); GUILayout.Label(s, dim); GUILayout.EndHorizontal(); }   // the sentence below a row

        // ----- a list that scrolls once it is higher than "most" of the screen -----
        public static float most = 0.6f; static float high, seen;
        public static Vector2 Begin(Vector2 at, float screen) { seen = Mathf.Min(high > 0 ? high : 4000, screen * most, Mathf.Max(screen - 480, 150));   /* what stands above and below it needs room too */ at = GUILayout.BeginScrollView(at, false, false, GUIStyle.none, GUIStyle.none, GUILayout.Height(seen)); GUILayout.BeginHorizontal(); GUILayout.BeginVertical(); return at; }
        // true = the height has changed, so the window should fit itself again
        public static bool End(ref Vector2 at)
        {
            GUILayout.EndVertical(); bool grown = false; if (Event.current.type == EventType.Repaint) { float h = GUILayoutUtility.GetLastRect().height + 4; grown = Mathf.Abs(h - high) > 1; high = h; } GUILayout.Space(high > seen + 1 ? 16 : 0); GUILayout.EndHorizontal(); GUILayout.EndScrollView(); Rect r = GUILayoutUtility.GetLastRect(); if (high <= seen + 1) { at.y = 0; return grown; }
            var g = new Rect(r.xMax - 8, r.y, 8, r.height); float size = Mathf.Max(30, r.height * seen / high), free = r.height - size, max = high - seen; at.y = Mathf.Clamp(at.y, 0, max); int id = GUIUtility.GetControlID(7741, FocusType.Passive); var e = Event.current;
            if (e.type == EventType.MouseDown && new Rect(g.x - 4, g.y, 14, g.height).Contains(e.mousePosition)) { GUIUtility.hotControl = id; e.Use(); at.y = Mathf.Clamp01((e.mousePosition.y - g.y - size / 2) / free) * max; } else if (GUIUtility.hotControl == id) { if (e.type == EventType.MouseDrag) { at.y = Mathf.Clamp01((e.mousePosition.y - g.y - size / 2) / free) * max; e.Use(); } else if (e.rawType == EventType.MouseUp) { GUIUtility.hotControl = 0; e.Use(); } }
            if (e.type == EventType.Repaint) { bar.Draw(new Rect(g.x + 1, g.y, 6, g.height), false, false, false, false); fillHigh.Draw(new Rect(g.x + 1, g.y + free * at.y / max, 6, size), false, false, false, false); } return grown;
        }
        public static bool Button(string s, bool can = true, params GUILayoutOption[] o) { bool en = GUI.enabled; GUI.enabled = en && can; var was = GUI.color; if (!GUI.enabled) GUI.color = new Color(1, 1, 1, 0.75f); bool r = GUILayout.Button(s, button, o); GUI.color = was; GUI.enabled = en; return r; }
        // true for as long as it is held down
        public static bool Hold(string s, bool can = true)
        {
            bool en = GUI.enabled; GUI.enabled = en && can; var was = GUI.color; if (!GUI.enabled) GUI.color = new Color(1, 1, 1, 0.75f); var c = new GUIContent(s); Rect r = GUILayoutUtility.GetRect(c, button); int id = GUIUtility.GetControlID(7742, FocusType.Passive); var e = Event.current;
            if (GUI.enabled && e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition)) { GUIUtility.hotControl = id; e.Use(); } else if (GUIUtility.hotControl == id && (e.rawType == EventType.MouseUp || !GUI.enabled)) { GUIUtility.hotControl = 0; if (e.rawType == EventType.MouseUp) e.Use(); }
            bool down = GUIUtility.hotControl == id; if (e.type == EventType.Repaint) (down ? held : button).Draw(r, c, r.Contains(e.mousePosition), false, false, false); GUI.color = was; GUI.enabled = en; return down;
        }
        public static bool Big(string s, bool red = false, bool can = true) { bool en = GUI.enabled; GUI.enabled = en && can; var was = GUI.color; if (!GUI.enabled) GUI.color = new Color(1, 1, 1, 0.75f); bool r = GUILayout.Button(s, red ? stop : primary, GUILayout.ExpandWidth(true)); GUI.color = was; GUI.enabled = en; return r; }
        // icon shapes: 1 inside, 0 outside
        public static float Disc(float x, float y, float cx, float cy, float r) => (x - cx) * (x - cx) + (y - cy) * (y - cy) < r * r ? 1 : 0;
    }
}
