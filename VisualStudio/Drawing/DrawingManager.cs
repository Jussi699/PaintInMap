using Il2CppRewired;

namespace PaintInMap.Drawing
{
    /// <summary>Available drawing tools</summary>
    public enum DrawingTool
    {
        /// <summary>Free-hand charcoal pen</summary>
        Brush,
        /// <summary>Paint-style eraser</summary>
        Eraser,
        /// <summary>Icon stamp placement</summary>
        Stamp
    }

    internal sealed class UndoEntry
    {
        public UndoPatch? CanvasPatch { get; }
        public List<PlacedStamp>? StampsBefore { get; }

        public UndoEntry(UndoPatch? canvasPatch, List<PlacedStamp>? stampsBefore)
        {
            CanvasPatch = canvasPatch;
            StampsBefore = stampsBefore;
        }
    }

    /// <summary>
    /// Central controller for the Paint in Map drawing system.
    /// Freehand strokes draw crisp pixels on a 2560x2560 FilterMode.Point canvas,
    /// while stamps render as crisp auto-trimmed mipmapped icons (with Paint-style eraser support).
    /// </summary>
    public class DrawingManager
    {
        private const int CanvasResolution = 2560;
        private const float MapLocalHalfExtent = 1200f;
        private const int MaxUndoSteps = 20;
        private const float WarningDuration = 3f;
        private const float HotkeyCooldownSeconds = 0.2f;

        /// <summary>Charcoal color matching TLD map markings</summary>
        private static readonly Color32 CharcoalColor = new(30, 29, 27, 245);

        /// <summary>Whether the map panel is currently open</summary>
        public bool IsMapOpen => _isMapOpen;

        /// <summary>Whether drawing mode is currently active</summary>
        public bool IsDrawingMode { get; private set; }

        /// <summary>Currently active tool</summary>
        public DrawingTool CurrentTool { get; set; } = DrawingTool.Brush;

        /// <summary>Current eraser diameter in canvas pixels</summary>
        public float EraserSize { get; set; }

        /// <summary>Current pen diameter in canvas pixels</summary>
        public float BrushSize { get; set; }

        /// <summary>Current stamp size in canvas pixels</summary>
        public float StampSize { get; set; }

        /// <summary>Selected stamp index (-1 if none)</summary>
        public int SelectedStampIndex { get; set; } = -1;

        /// <summary>All available stamps (extracted vanilla icons + built-in charcoal presets)</summary>
        public List<StampDefinition> Stamps { get; }

        /// <summary>Whether undo history has entries</summary>
        public bool CanUndo => _undoStack.Count > 0;

        /// <summary>Current active canvas</summary>
        public DrawingCanvas? Canvas => _canvas;

        private readonly ToolPanel _toolPanel;
        private readonly SaveManager _saveManager;
        private readonly List<UndoEntry> _undoStack = new();
        private readonly List<PlacedStamp> _placedStamps = new();
        private List<PlacedStamp>? _strokeStampsBefore;

        // IMGUI event tracking
        private readonly HashSet<KeyCode> _imguiHeldKeys = new();
        private readonly HashSet<KeyCode> _imguiPressedKeys = new();
        private Vector2 _lastImguiMousePos;
        private bool _hasImguiMousePos;
        private bool _mouseCapturedByUI;

        private Panel_Map? _panelMap;
        private DrawingCanvas? _canvas;
        private bool _isMapOpen;
        private bool _vanillaIconsLoaded;
        private bool _hasUnsavedChanges;
        private string _currentSaveSlot = "default";
        private string _currentRegionKey = "";

        private bool _showNoCharcoalWarning;
        private float _warningTimer;
        private float _lastToggleRealtime = -10f;

        private Vector2 _lastCanvasPos;
        private bool _wasDrawingStroke;
        private Rect _lastMapGuiRect;

        private Texture2D? _penCursorTex;
        private Texture2D? _whitePixelTex;

        /// <summary>Constructor</summary>
        public DrawingManager()
        {
            EraserSize = Math.Clamp(Settings.Instance.defaultEraserSize, 1f, 50f);
            BrushSize = Math.Clamp(Settings.Instance.defaultBrushSize, 1f, 15f);
            StampSize = Math.Clamp(Settings.Instance.defaultStampSize, 10f, 64f);

            Stamps = DrawStamps.CreateBuiltInStamps();
            _toolPanel = new ToolPanel(this);
            _saveManager = new SaveManager();
        }

        /// <summary>True if the mouse cursor is hovering any Paint in Map UI element or dragging a control</summary>
        public bool IsPointerOverModUI()
        {
            return _isMapOpen && (_toolPanel.IsMouseOverAnyUI() || _mouseCapturedByUI || GUIUtility.hotControl != 0);
        }

        /// <summary>Toggle drawing mode when clicked from the on-map UI badge</summary>
        public void ToggleDrawingModeFromUI()
        {
            if (IsDrawingMode)
                DeactivateDrawingMode();
            else
                TryActivateDrawingMode();
        }

        /// <summary>Get mouse position in IMGUI top-down coordinates matching GUI.DrawTexture</summary>
        public Vector2 GetMouseGuiPosition()
        {
            Event? ev = Event.current;
            if (ev != null && (ev.isMouse || ev.type == EventType.Repaint || ev.type == EventType.Layout))
            {
                _lastImguiMousePos = ev.mousePosition;
                _hasImguiMousePos = true;
                return ev.mousePosition;
            }

            try
            {
                var mouse = ReInput.controllers?.Mouse;
                if (mouse != null)
                {
                    Vector2 sp = mouse.screenPosition;
                    if (sp.x >= 0f && sp.y >= 0f && (sp.x > 0f || sp.y > 0f))
                        return new Vector2(sp.x, Screen.height - sp.y);
                }
            }
            catch { }

            if (_hasImguiMousePos)
                return _lastImguiMousePos;

            Vector3 lp = Input.mousePosition;
            return new Vector2(lp.x, Screen.height - lp.y);
        }

        /// <summary>Called when Panel_Map opens</summary>
        public void OnMapOpened(Panel_Map panelMap)
        {
            bool wasAlreadyOpen = _isMapOpen && _panelMap == panelMap;
            _panelMap = panelMap;
            _isMapOpen = true;

            if (!_vanillaIconsLoaded)
            {
                _vanillaIconsLoaded = true;
                var vanilla = VanillaIconExtractor.ExtractFromMapPanel(panelMap);
                if (vanilla.Count > 0)
                    Stamps.InsertRange(0, vanilla);
            }

            SyncSaveAndRegion(panelMap);

            if (!wasAlreadyOpen)
                MelonLogger.Msg($"[PaintInMap] Map opened: region='{_currentRegionKey}', save='{_currentSaveSlot}', charcoal={HasCharcoal()}");
        }

        /// <summary>Called when Panel_Map closes</summary>
        public void OnMapClosed()
        {
            if (IsDrawingMode)
                DeactivateDrawingMode();
            else
                SaveCurrentDrawing();

            _isMapOpen = false;
            _wasDrawingStroke = false;
            _mouseCapturedByUI = false;
            _toolPanel.ClearBadgeRect();
        }

        /// <summary>Called when a Unity scene loads</summary>
        public void OnSceneLoaded(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return;

            if (_isMapOpen && _panelMap != null)
                SyncSaveAndRegion(_panelMap);
        }

        /// <summary>Called every frame from Main.OnUpdate</summary>
        public void Update()
        {
            try
            {
                UpdateMapOpenState();

                if (_showNoCharcoalWarning)
                {
                    _warningTimer -= Time.unscaledDeltaTime;
                    if (_warningTimer <= 0f)
                        _showNoCharcoalWarning = false;
                }

                if (!_isMapOpen || _panelMap == null)
                    return;

                SyncSaveAndRegion(_panelMap);

                if (IsHotkeyTriggered())
                {
                    if (IsDrawingMode)
                        DeactivateDrawingMode();
                    else
                        TryActivateDrawingMode();
                }

                if (!IsDrawingMode || _canvas == null)
                    return;

                if ((IsKeyHeld(KeyCode.LeftControl) || IsKeyHeld(KeyCode.RightControl)) && IsKeyJustPressed(KeyCode.Z))
                {
                    Undo();
                }
            }
            finally
            {
                _imguiPressedKeys.Clear();
            }
        }

        /// <summary>
        /// Called from Main.OnGUI. Draws UI widgets FIRST so they consume clicks/slider drags
        /// via Event.current.Use() and GUIUtility.hotControl before map drawing input runs.
        /// </summary>
        public void OnGUI()
        {
            CaptureImguiKeyEvents();

            if (!_isMapOpen || _panelMap == null)
                return;

            if (_canvas != null)
            {
                _lastMapGuiRect = GetMapCanvasGuiRect(_panelMap);
                _canvas.Render(_lastMapGuiRect);
                RenderPlacedStamps(_lastMapGuiRect);
            }

            if (_showNoCharcoalWarning)
                DrawNoCharcoalWarning();

            // Render UI first so IMGUI buttons and sliders consume their MouseDown/MouseDrag events
            _toolPanel.DrawStatusBadge(IsDrawingMode, HasCharcoal(), FormatHotkeyText());

            if (!IsDrawingMode || _canvas == null)
                return;

            _toolPanel.Draw();

            // Process map canvas mouse input synchronously in OnGUI AFTER all UI widgets have had first priority
            HandleMapMouseEvent(_lastMapGuiRect);

            DrawCursor(_lastMapGuiRect);
        }

        /// <summary>Save the active drawing canvas and placed stamps to disk if modified</summary>
        public void SaveCurrentDrawing()
        {
            if (_hasUnsavedChanges && _canvas != null && !string.IsNullOrEmpty(_currentRegionKey))
            {
                _saveManager.SaveDrawing(_currentSaveSlot, _currentRegionKey, _canvas, _placedStamps);
                _hasUnsavedChanges = false;
            }
        }

        /// <summary>Clear the active canvas and all placed stamps (with instant undo)</summary>
        public void ClearCanvas()
        {
            if (_canvas == null) return;
            if (_canvas.IsEmpty() && _placedStamps.Count == 0) return;

            var patch = _canvas.CaptureClearUndoPatch();
            var stampsCopy = _placedStamps.Count > 0 ? CloneStampList(_placedStamps) : null;
            PushUndoEntry(new UndoEntry(patch, stampsCopy));

            _canvas.Clear();
            ClearPlacedStamps();
            _hasUnsavedChanges = true;
        }

        /// <summary>Restore the last undo entry (instant, zero PNG encoding)</summary>
        public void Undo()
        {
            if (_canvas == null || _undoStack.Count == 0) return;

            if (_wasDrawingStroke)
                FinishActiveStroke();

            UndoEntry entry = _undoStack[^1];
            _undoStack.RemoveAt(_undoStack.Count - 1);

            if (entry.CanvasPatch != null)
                _canvas.ApplyUndoPatch(entry.CanvasPatch);

            if (entry.StampsBefore != null)
            {
                ClearPlacedStamps();
                _placedStamps.AddRange(entry.StampsBefore);
            }

            _hasUnsavedChanges = true;
        }

        private void HandleMapMouseEvent(Rect mapGuiRect)
        {
            Event? ev = Event.current;
            if (ev == null || _canvas == null) return;

            // Update mouse pos accurately
            if (ev.isMouse || ev.type == EventType.Repaint)
            {
                _lastImguiMousePos = ev.mousePosition;
                _hasImguiMousePos = true;
            }

            // Release capture on MouseUp regardless of cursor position
            if (ev.rawType == EventType.MouseUp && ev.button == 0)
            {
                if (_wasDrawingStroke)
                    FinishActiveStroke();
                _mouseCapturedByUI = false;
                return;
            }

            // Ignore layout, keyboard, or events already consumed by UI buttons/sliders (EventType.Used)
            if (ev.type == EventType.Used || ev.type == EventType.Layout)
            {
                if (ev.rawType == EventType.MouseDown && ev.button == 0)
                {
                    _mouseCapturedByUI = true;
                    if (_wasDrawingStroke)
                        FinishActiveStroke();
                }
                return;
            }

            // If any IMGUI control (like a slider) owns hotControl or mouse is over mod UI, block map drawing
            if (GUIUtility.hotControl != 0 || _toolPanel.IsMouseOverAnyUI())
            {
                if (ev.type == EventType.MouseDown && ev.button == 0)
                    _mouseCapturedByUI = true;

                if (_wasDrawingStroke && ev.type == EventType.MouseDrag)
                    FinishActiveStroke();

                return;
            }

            if (_mouseCapturedByUI)
                return;

            // Only process left mouse button events on the map
            if (ev.button != 0) return;
            if (ev.type != EventType.MouseDown && ev.type != EventType.MouseDrag)
                return;

            Vector2 mouseGui = ev.mousePosition;
            if (!mapGuiRect.Contains(mouseGui))
                return;

            float normX = Math.Clamp((mouseGui.x - mapGuiRect.x) / mapGuiRect.width, 0f, 1f);
            float normY = Math.Clamp((mouseGui.y - mapGuiRect.y) / mapGuiRect.height, 0f, 1f);

            int canvasX = Math.Clamp((int)(normX * _canvas.Width), 0, _canvas.Width - 1);
            int canvasY = Math.Clamp((int)(normY * _canvas.Height), 0, _canvas.Height - 1);

            switch (CurrentTool)
            {
                case DrawingTool.Brush:
                    HandleFreehandEvent(ev.type, canvasX, canvasY, erase: false);
                    ev.Use();
                    break;

                case DrawingTool.Eraser:
                    HandleFreehandEvent(ev.type, canvasX, canvasY, erase: true);
                    ev.Use();
                    break;

                case DrawingTool.Stamp:
                    if (_wasDrawingStroke)
                        FinishActiveStroke();
                    if (ev.type == EventType.MouseDown)
                    {
                        HandleStampPlace(normX, normY);
                        ev.Use();
                    }
                    break;
            }

            _lastCanvasPos = new Vector2(canvasX, canvasY);
        }

        private void HandleFreehandEvent(EventType eventType, int x, int y, bool erase)
        {
            if (_canvas == null) return;

            float diameter = Math.Max(1f, erase ? EraserSize : BrushSize);

            if (eventType == EventType.MouseDown || !_wasDrawingStroke)
            {
                if (_wasDrawingStroke)
                    FinishActiveStroke();

                _canvas.BeginUndoCapture();
                _strokeStampsBefore = erase && _placedStamps.Count > 0 ? CloneStampList(_placedStamps) : null;
                _canvas.DrawBrushDot(x, y, diameter, CharcoalColor, erase);
                if (erase)
                    EraseStampsAlongLine(x, y, x, y, diameter * 0.5f);
                _wasDrawingStroke = true;
            }
            else if (eventType == EventType.MouseDrag)
            {
                _canvas.DrawBrushLine((int)_lastCanvasPos.x, (int)_lastCanvasPos.y, x, y, diameter, CharcoalColor, erase);
                if (erase)
                    EraseStampsAlongLine((int)_lastCanvasPos.x, (int)_lastCanvasPos.y, x, y, diameter * 0.5f);
            }

            _canvas.Apply();
            _hasUnsavedChanges = true;
        }

        private void HandleStampPlace(float normX, float normY)
        {
            if (SelectedStampIndex < 0 || SelectedStampIndex >= Stamps.Count)
                return;

            var stampsBefore = CloneStampList(_placedStamps);
            PushUndoEntry(new UndoEntry(null, stampsBefore));

            float size = Math.Max(10f, StampSize);
            _placedStamps.Add(new PlacedStamp(Stamps[SelectedStampIndex], normX, normY, size));
            _hasUnsavedChanges = true;
        }

        private void RenderPlacedStamps(Rect mapGuiRect)
        {
            if (_placedStamps.Count == 0) return;

            float zoomScale = mapGuiRect.width / CanvasResolution;
            for (int i = 0; i < _placedStamps.Count; i++)
            {
                var st = _placedStamps[i];
                float screenSize = Math.Max(6f, st.Size * zoomScale);
                float sx = mapGuiRect.x + st.NormX * mapGuiRect.width;
                float sy = mapGuiRect.y + st.NormY * mapGuiRect.height;

                GUI.DrawTexture(
                    new Rect(sx - screenSize * 0.5f, sy - screenSize * 0.5f, screenSize, screenSize),
                    st.RenderTexture,
                    ScaleMode.ScaleToFit,
                    true);
            }
        }

        private void UpdateMapOpenState()
        {
            if (_panelMap != null)
            {
                bool activeNow = IsMapPanelActive(_panelMap);
                if (_isMapOpen && !activeNow)
                    OnMapClosed();
                else if (!_isMapOpen && activeNow)
                    OnMapOpened(_panelMap);
                _isMapOpen = activeNow;
            }
            else if (InterfaceManager.TryGetPanel<Panel_Map>(out var foundMap) && IsMapPanelActive(foundMap))
            {
                OnMapOpened(foundMap);
            }
        }

        private static bool IsMapPanelActive(Panel_Map? panel)
        {
            if (panel == null) return false;
            try
            {
                return panel.IsEnabled() || panel.isActiveAndEnabled;
            }
            catch
            {
                return false;
            }
        }

        private void CaptureImguiKeyEvents()
        {
            Event? ev = Event.current;
            if (ev == null) return;

            if (ev.isMouse || ev.type == EventType.Repaint)
            {
                _lastImguiMousePos = ev.mousePosition;
                _hasImguiMousePos = true;
            }

            if (ev.type == EventType.KeyDown && ev.keyCode != KeyCode.None)
            {
                if (_imguiHeldKeys.Add(ev.keyCode))
                    _imguiPressedKeys.Add(ev.keyCode);
            }
            else if (ev.type == EventType.KeyUp && ev.keyCode != KeyCode.None)
            {
                _imguiHeldKeys.Remove(ev.keyCode);
            }
        }

        private bool IsHotkeyTriggered()
        {
            if (Time.realtimeSinceStartup - _lastToggleRealtime < HotkeyCooldownSeconds)
                return false;

            var settings = Settings.Instance;
            KeyCode mainKey = settings.toggleDrawingKey;
            KeyCode modKey = settings.modifierKey;

            if (mainKey == KeyCode.None)
                return false;

            bool triggered;
            if (modKey == KeyCode.None || modKey == mainKey)
            {
                triggered = IsKeyJustPressed(mainKey);
            }
            else
            {
                triggered = (IsKeyHeld(modKey) && IsKeyJustPressed(mainKey)) ||
                            (IsKeyHeld(mainKey) && IsKeyJustPressed(modKey));
            }

            if (triggered)
                _lastToggleRealtime = Time.realtimeSinceStartup;

            return triggered;
        }

        private bool IsKeyJustPressed(KeyCode key)
        {
            if (key == KeyCode.None) return false;

            if (_imguiPressedKeys.Contains(key))
                return true;

            try
            {
                var kb = ReInput.controllers?.Keyboard;
                if (kb != null && kb.GetKeyDown(key))
                    return true;
            }
            catch { }

            try
            {
                if (Il2Cpp.InputManager.GetKeyDown(Il2Cpp.InputManager.m_CurrentContext, key))
                    return true;
            }
            catch { }

            try
            {
                if (Input.GetKeyDown(key))
                    return true;
            }
            catch { }

            return false;
        }

        private bool IsKeyHeld(KeyCode key)
        {
            if (key == KeyCode.None) return false;

            if (_imguiHeldKeys.Contains(key) || _imguiPressedKeys.Contains(key))
                return true;

            try
            {
                var kb = ReInput.controllers?.Keyboard;
                if (kb != null && (kb.GetKey(key) || kb.GetKeyDown(key)))
                    return true;
            }
            catch { }

            try
            {
                if (Input.GetKey(key) || Input.GetKeyDown(key))
                    return true;
            }
            catch { }

            return false;
        }

        private static string FormatHotkeyText()
        {
            var settings = Settings.Instance;
            if (settings.modifierKey == KeyCode.None || settings.modifierKey == settings.toggleDrawingKey)
                return settings.toggleDrawingKey.ToString();
            return $"{settings.modifierKey} + {settings.toggleDrawingKey}";
        }

        private void SyncSaveAndRegion(Panel_Map panelMap)
        {
            string saveSlot = GetCurrentSaveSlotName();
            string regionKey = GetCurrentRegionKey(panelMap);

            if (string.IsNullOrEmpty(regionKey)) return;

            if (saveSlot != _currentSaveSlot || regionKey != _currentRegionKey || _canvas == null)
            {
                SaveCurrentDrawing();
                _currentSaveSlot = saveSlot;
                _currentRegionKey = regionKey;
                ClearUndoStack();
                ClearPlacedStamps();
                _wasDrawingStroke = false;
                _hasUnsavedChanges = false;

                _canvas ??= new DrawingCanvas(CanvasResolution, CanvasResolution);
                _canvas.Clear();
                _saveManager.LoadDrawing(_currentSaveSlot, _currentRegionKey, _canvas, _placedStamps, Stamps);
            }
        }

        private static string GetCurrentSaveSlotName()
        {
            try
            {
                string name = SaveGameSystem.GetCurrentSaveName();
                return string.IsNullOrEmpty(name) ? "default" : name;
            }
            catch
            {
                return "default";
            }
        }

        private static string GetCurrentRegionKey(Panel_Map panelMap)
        {
            try
            {
                if (panelMap.IsWorldMapActive())
                    return "__WorldMap__";

                var regions = panelMap.m_UnlockedRegionNames;
                int idx = panelMap.m_RegionSelectedIndex;
                if (regions != null && idx >= 0 && idx < regions.Count)
                {
                    string selected = regions[idx];
                    if (!string.IsNullOrEmpty(selected))
                        return selected;
                }

                string mapName = panelMap.GetMapNameOfCurrentScene();
                if (!string.IsNullOrEmpty(mapName))
                    return mapName;

                return GameManager.m_ActiveScene ?? "default";
            }
            catch
            {
                return GameManager.m_ActiveScene ?? "default";
            }
        }

        private Rect GetMapCanvasGuiRect(Panel_Map panelMap)
        {
            try
            {
                Transform? mapTransform = panelMap.IsWorldMapActive()
                    ? panelMap.m_WorldMapParent
                    : panelMap.m_MapElementsTransform;

                if (mapTransform != null)
                {
                    Camera? uiCam = NGUITools.FindCameraForLayer(panelMap.gameObject.layer);
                    if (uiCam != null)
                    {
                        Vector3 worldBL = mapTransform.TransformPoint(new Vector3(-MapLocalHalfExtent, -MapLocalHalfExtent, 0f));
                        Vector3 worldTR = mapTransform.TransformPoint(new Vector3(MapLocalHalfExtent, MapLocalHalfExtent, 0f));

                        Vector3 screenBL = uiCam.WorldToScreenPoint(worldBL);
                        Vector3 screenTR = uiCam.WorldToScreenPoint(worldTR);

                        float width = screenTR.x - screenBL.x;
                        float height = screenTR.y - screenBL.y;

                        if (width > 64f && height > 64f)
                            return new Rect(screenBL.x, Screen.height - screenTR.y, width, height);
                    }
                }
            }
            catch
            {
                // Fallback below
            }

            return new Rect(0f, 0f, Screen.width, Screen.height);
        }

        private void TryActivateDrawingMode()
        {
            if (!HasCharcoal())
            {
                _showNoCharcoalWarning = true;
                _warningTimer = WarningDuration;
                MelonLogger.Msg("[PaintInMap] Cannot enter drawing mode: no charcoal in inventory.");
                return;
            }

            IsDrawingMode = true;
            CurrentTool = DrawingTool.Brush;
            SelectedStampIndex = -1;
            _wasDrawingStroke = false;
            _mouseCapturedByUI = false;

            if (_panelMap != null)
                SyncSaveAndRegion(_panelMap);

            MelonLogger.Msg($"[PaintInMap] Drawing mode ON (region='{_currentRegionKey}').");
        }

        private void DeactivateDrawingMode()
        {
            if (_wasDrawingStroke)
                FinishActiveStroke();

            IsDrawingMode = false;
            _mouseCapturedByUI = false;
            SaveCurrentDrawing();
            MelonLogger.Msg("[PaintInMap] Drawing mode OFF.");
        }

        private static bool HasCharcoal()
        {
            try
            {
                var inventory = GameManager.GetInventoryComponent();
                if (inventory == null) return false;

                return inventory.GetNumGearWithName("GEAR_Charcoal") > 0 ||
                       inventory.HasNonRuinedItem("GEAR_Charcoal") ||
                       inventory.GetBestGearItemWithName("GEAR_Charcoal") != null;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[PaintInMap] Could not check charcoal inventory: {ex.Message}");
                return false;
            }
        }

        private void EraseStampsAlongLine(int x0, int y0, int x1, int y1, float radius)
        {
            if (_placedStamps.Count == 0) return;

            int dx = Math.Abs(x1 - x0);
            int dy = Math.Abs(y1 - y0);
            int steps = Math.Max(1, Math.Max(dx, dy) / Math.Max(1, (int)MathF.Ceiling(radius * 0.5f)));

            for (int s = 0; s <= steps; s++)
            {
                float t = steps == 0 ? 0f : (float)s / steps;
                float cx = Mathf.Lerp(x0, x1, t);
                float cy = Mathf.Lerp(y0, y1, t);

                for (int i = _placedStamps.Count - 1; i >= 0; i--)
                {
                    if (!_placedStamps[i].EraseAtCanvasCircle(cx, cy, radius, CanvasResolution))
                        _placedStamps.RemoveAt(i);
                }
            }
        }

        private void FinishActiveStroke()
        {
            if (_canvas == null || !_wasDrawingStroke) return;
            _wasDrawingStroke = false;
            var patch = _canvas.EndUndoCapture();
            if (patch != null || _strokeStampsBefore != null)
                PushUndoEntry(new UndoEntry(patch, _strokeStampsBefore));
            _strokeStampsBefore = null;
        }

        private void PushUndoEntry(UndoEntry entry)
        {
            _undoStack.Add(entry);
            if (_undoStack.Count > MaxUndoSteps)
            {
                DisposeStampList(_undoStack[0].StampsBefore);
                _undoStack.RemoveAt(0);
            }
        }

        private void ClearUndoStack()
        {
            for (int i = 0; i < _undoStack.Count; i++)
                DisposeStampList(_undoStack[i].StampsBefore);
            _undoStack.Clear();
        }

        private void ClearPlacedStamps()
        {
            for (int i = 0; i < _placedStamps.Count; i++)
                _placedStamps[i].Dispose();
            _placedStamps.Clear();
        }

        private static List<PlacedStamp> CloneStampList(List<PlacedStamp> source)
        {
            var copy = new List<PlacedStamp>(source.Count);
            for (int i = 0; i < source.Count; i++)
                copy.Add(source[i].Clone());
            return copy;
        }

        private static void DisposeStampList(List<PlacedStamp>? list)
        {
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
                list[i].Dispose();
        }

        private void DrawNoCharcoalWarning()
        {
            EnsureCursorAssets();

            float boxW = 460f;
            float boxH = 48f;
            float x = (Screen.width - boxW) / 2f;
            float y = Screen.height * 0.14f;

            Color prev = GUI.color;
            GUI.color = new Color(0.08f, 0.08f, 0.08f, 0.88f);
            GUI.DrawTexture(new Rect(x, y, boxW, boxH), _whitePixelTex!);

            GUI.color = new Color(1f, 0.45f, 0.35f, 1f);
            var style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 17,
                fontStyle = FontStyle.Bold
            };
            GUI.Label(new Rect(x, y, boxW, boxH), "Charcoal is required to draw on the map!", style);
            GUI.color = prev;
        }

        private void DrawCursor(Rect mapGuiRect)
        {
            if (_toolPanel.IsMouseOverAnyUI() || _mouseCapturedByUI || GUIUtility.hotControl != 0)
                return;

            Vector2 mouseGui = GetMouseGuiPosition();
            EnsureCursorAssets();
            float zoomScale = _canvas != null && _canvas.Width > 0
                ? mapGuiRect.width / _canvas.Width
                : 1f;

            switch (CurrentTool)
            {
                case DrawingTool.Brush:
                {
                    float tipRadius = Math.Max(1f, BrushSize * 0.5f * zoomScale);
                    Color prev = GUI.color;
                    GUI.color = new Color(0.14f, 0.14f, 0.13f, 0.75f);
                    GUI.DrawTexture(
                        new Rect(mouseGui.x - tipRadius, mouseGui.y - tipRadius, tipRadius * 2f, tipRadius * 2f),
                        _whitePixelTex!);
                    GUI.color = prev;

                    GUI.DrawTexture(new Rect(mouseGui.x - 1f, mouseGui.y - 31f, 32f, 32f), _penCursorTex!);
                    break;
                }

                case DrawingTool.Eraser:
                {
                    float r = Math.Max(2f, EraserSize * 0.5f * zoomScale);
                    DrawRectOutline(new Rect(mouseGui.x - r, mouseGui.y - r, r * 2f, r * 2f), 1.5f, new Color(0.95f, 0.95f, 0.95f, 0.85f));
                    DrawRectOutline(new Rect(mouseGui.x - r - 1f, mouseGui.y - r - 1f, r * 2f + 2f, r * 2f + 2f), 1f, new Color(0.1f, 0.1f, 0.1f, 0.8f));
                    break;
                }

                case DrawingTool.Stamp:
                {
                    if (SelectedStampIndex >= 0 && SelectedStampIndex < Stamps.Count)
                    {
                        float size = Math.Max(6f, StampSize * zoomScale);
                        var stamp = Stamps[SelectedStampIndex];
                        GUI.DrawTexture(
                            new Rect(mouseGui.x - size / 2f, mouseGui.y - size / 2f, size, size),
                            stamp.CharcoalPreviewTexture,
                            ScaleMode.ScaleToFit,
                            true);
                    }
                    break;
                }
            }
        }

        private void DrawRectOutline(Rect rect, float thickness, Color color)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness), _whitePixelTex!);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), _whitePixelTex!);
            GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height), _whitePixelTex!);
            GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), _whitePixelTex!);
            GUI.color = prev;
        }

        private void EnsureCursorAssets()
        {
            if (_whitePixelTex == null)
            {
                _whitePixelTex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    hideFlags = HideFlags.DontUnloadUnusedAsset
                };
                var w = new Color32(255, 255, 255, 255);
                _whitePixelTex.SetPixels32(new[] { w, w, w, w });
                _whitePixelTex.Apply(false);
            }

            if (_penCursorTex == null)
            {
                var c = new DrawingCanvas(32, 32);
                var outline = new Color32(235, 228, 210, 220);
                var charcoalBody = new Color32(34, 33, 31, 245);
                var charcoalMid = new Color32(58, 56, 52, 245);

                c.DrawLine(2, 29, 26, 5, 4, outline);
                c.DrawLine(2, 29, 25, 6, 3, charcoalBody);
                c.DrawLine(7, 24, 24, 7, 2, charcoalMid);
                c.DrawCircle(1, 30, 1, charcoalBody);
                c.Apply();

                _penCursorTex = new Texture2D(32, 32, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.DontUnloadUnusedAsset
                };
                _penCursorTex.SetPixels32(c.Texture.GetPixels32());
                _penCursorTex.Apply(false);
                UnityEngine.Object.Destroy(c.Texture);
            }
        }
    }
}
