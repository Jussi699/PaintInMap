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
        /// <summary>Translucent zone highlighter marker</summary>
        Highlight,
        /// <summary>Icon stamp placement</summary>
        Stamp,
        /// <summary>Text annotation placement</summary>
        Text
    }

    internal sealed class UndoEntry
    {
        public UndoPatch? CanvasPatch { get; }
        public UndoPatch? HighlightPatch { get; }
        public List<PlacedStamp>? StampsBefore { get; }
        public List<PlacedTextLabel>? LabelsBefore { get; }

        public UndoEntry(
            UndoPatch? canvasPatch,
            List<PlacedStamp>? stampsBefore,
            List<PlacedTextLabel>? labelsBefore = null,
            UndoPatch? highlightPatch = null)
        {
            CanvasPatch = canvasPatch;
            HighlightPatch = highlightPatch;
            StampsBefore = stampsBefore;
            LabelsBefore = labelsBefore;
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
        private const int HighlightResolution = 1280;
        private const float HighlightScale = (float)HighlightResolution / CanvasResolution;
        private const float MapLocalHalfExtent = 1200f;
        private const int MaxUndoSteps = 20;
        private const float WarningDuration = 3f;
        private const float HotkeyCooldownSeconds = 0.2f;
        private const float InventoryCacheIntervalSeconds = 0.25f;
        private const float BaseTextFontSize = 48f;
        private const float TextDragThresholdPixels = 5f;
        private const float MinMapZoomScale = 0.65f;
        private const float MaxMapZoomScale = 5.0f;

        /// <summary>Minimum allowed highlighter diameter in reference canvas pixels</summary>
        public const float MinHighlightSize = 12f;

        /// <summary>Maximum allowed highlighter diameter in reference canvas pixels</summary>
        public const float MaxHighlightSize = 120f;

        /// <summary>Minimum allowed text label font size in canvas pixels</summary>
        public const float MinTextSize = 2f;

        /// <summary>Maximum allowed text label font size in canvas pixels</summary>
        public const float MaxTextSize = 80f;

        /// <summary>Maximum allowed character length for a map label</summary>
        public const int MaxTextLabelLength = 80;

        /// <summary>Preset translucent marker colors for shading map areas (danger, explore, looted, water, shade)</summary>
        public static readonly Color32[] HighlightPalette =
        {
            new(196, 54, 46, 85),
            new(214, 168, 46, 85),
            new(62, 152, 82, 85),
            new(64, 132, 198, 85),
            new(28, 27, 25, 80)
        };

        /// <summary>Charcoal color matching TLD map markings</summary>
        private static readonly Color32 CharcoalColor = new(30, 29, 27, 245);

        /// <summary>Preset opaque pen colors (Charcoal first, followed by spray-paint-unlocked inks)</summary>
        public static readonly Color32[] PenPalette =
        {
            CharcoalColor,
            new(178, 42, 36, 245),
            new(198, 126, 24, 245),
            new(42, 128, 64, 245),
            new(44, 104, 174, 245)
        };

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

        /// <summary>Current highlighter marker diameter in reference canvas pixels</summary>
        public float HighlightSize { get; set; }

        /// <summary>Active preset index into PenPalette</summary>
        public int SelectedPenColorIndex { get; set; }

        /// <summary>Effective preset index into PenPalette (falls back to 0 when colored inks are locked)</summary>
        public int EffectivePenColorIndex => CanSelectPenColors ? Math.Clamp(SelectedPenColorIndex, 0, PenPalette.Length - 1) : 0;

        /// <summary>Currently active opaque pen color</summary>
        public Color32 ActivePenColor => PenPalette[EffectivePenColorIndex];

        /// <summary>Active preset index into HighlightPalette</summary>
        public int SelectedHighlightColorIndex { get; set; }

        /// <summary>Currently active translucent marker color</summary>
        public Color32 ActiveHighlightColor => HighlightPalette[Math.Clamp(SelectedHighlightColorIndex, 0, HighlightPalette.Length - 1)];

        /// <summary>Current stamp size in canvas pixels</summary>
        public float StampSize { get; set; }

        /// <summary>Active stamp rotation in degrees [0..360)</summary>
        public float StampRotation { get; private set; }

        /// <summary>Current text font size in canvas pixels</summary>
        public float TextSize { get; set; }

        /// <summary>Selected stamp index (-1 if none)</summary>
        public int SelectedStampIndex { get; set; } = -1;

        /// <summary>True when the inline map text input popup is open</summary>
        public bool IsEditingText => _isEditingText;

        /// <summary>Current text value inside the inline text input popup</summary>
        public string EditingText { get; set; } = "";

        /// <summary>Current font size for the label being created or edited</summary>
        public float EditingFontSize { get; set; } = 16f;

        /// <summary>Current caret index inside EditingText [0..EditingText.Length]</summary>
        public int EditingCaretPos { get; set; }

        /// <summary>All available stamps (extracted vanilla icons + built-in charcoal presets)</summary>
        public List<StampDefinition> Stamps { get; }

        /// <summary>Whether undo history has entries</summary>
        public bool CanUndo => _undoStack.Count > 0;

        /// <summary>True when charcoal tools (Pen, Stamps, Text) are permitted</summary>
        public bool CanUseCharcoalTools => !RequiresCharcoal() || HasCharcoal();

        /// <summary>True when Marker tool is permitted (Simplified marker or non-ruined spray paint in inventory)</summary>
        public bool CanUseMarkerTool => !RequiresSprayPaint() || HasSprayPaint();

        /// <summary>True when colored Pen inks (palette indices 1+) are unlocked</summary>
        public bool CanSelectPenColors => Settings.Instance.penColorMode != CharcoalMode.Realistic || HasSprayPaint();

        /// <summary>Whether the active map currently has any strokes, highlights, stamps, or text labels to clear</summary>
        public bool CanClear =>
            _canvas != null &&
            (!_canvas.IsEmpty() || (_highlightCanvas != null && !_highlightCanvas.IsEmpty()) || _placedStamps.Count > 0 || _textLabels.Count > 0);

        /// <summary>Current active canvas</summary>
        public DrawingCanvas? Canvas => _canvas;

        private readonly ToolPanel _toolPanel;
        private readonly SaveManager _saveManager;
        private readonly CustomStampLoader _customStampLoader;
        private int _customStampCount;
        private readonly List<StampDefinition> _retiredStampDefs = new();
        private readonly List<UndoEntry> _undoStack = new();
        private readonly List<PlacedStamp> _placedStamps = new();
        private readonly List<PlacedTextLabel> _textLabels = new();
        private List<PlacedStamp>? _strokeStampsBefore;
        private List<PlacedTextLabel>? _strokeLabelsBefore;

        // Inline text label editing state
        private bool _isEditingText;
        private int _editingLabelIndex = -1;
        private float _editingNormX;
        private float _editingNormY;
        private float _blockKeyboardUntilRealtime = -10f;

        // Text label dragging state
        private int _dragLabelIndex = -1;
        private bool _isDraggingTextLabel;
        private Vector2 _dragTextStartMouseGui;
        private float _dragTextOffsetNormX;
        private float _dragTextOffsetNormY;

        // IMGUI event tracking
        private readonly HashSet<KeyCode> _imguiHeldKeys = new();
        private readonly HashSet<KeyCode> _imguiPressedKeys = new();
        private bool _wasAppFocused = true;
        private Vector2 _lastImguiMousePos;
        private bool _hasImguiMousePos;
        private bool _mouseCapturedByUI;

        private Panel_Map? _panelMap;
        private Panel_Map? _cachedCamPanel;
        private Camera? _cachedUiCam;
        private DrawingCanvas? _canvas;
        private DrawingCanvas? _highlightCanvas;
        private bool _cachedHasCharcoal;
        private bool _cachedHasSprayPaint;
        private float _lastInventoryCheckRealtime = -10f;
        private bool _isMapOpen;
        private bool _vanillaIconsLoaded;
        private bool _hasUnsavedChanges;
        private string _currentSaveSlot = "default";
        private string _currentRegionKey = "";

        private bool _showWarning;
        private string _warningMessage = "";
        private float _warningTimer;
        private float _lastToggleRealtime = -10f;

        private Vector2 _lastCanvasPos;
        private bool _wasDrawingStroke;
        private bool _wasHighlightStroke;
        private bool _isPanningMap;
        private int _panButton = -1;
        private Vector2 _lastPanMouseGui;
        private Rect _lastMapGuiRect;

        private Texture2D? _penCursorTex;
        private Texture2D? _whitePixelTex;
        private Texture2D? _circleCursorTex;
        private Texture2D? _circleRingTex;
        private GUIStyle? _mapTextStyle;
        private GUIStyle? _mapTextOutlineStyle;
        private GUIStyle? _warningStyle;

        /// <summary>Constructor</summary>
        public DrawingManager()
        {
            SyncDefaultSizesFromSettings(brush: true, eraser: true, highlight: true, stamp: true, text: true);

            Stamps = DrawStamps.CreateBuiltInStamps();
            _toolPanel = new ToolPanel(this);
            _saveManager = new SaveManager();
            _customStampLoader = new CustomStampLoader();
            SyncCustomFolderStamps();
        }

        internal void SyncDefaultSizesFromSettings(bool brush, bool eraser, bool highlight, bool stamp, bool text)
        {
            var settings = Settings.Instance;
            if (eraser)
                EraserSize = Math.Clamp(settings.defaultEraserSize, 1f, 50f);
            if (brush)
                BrushSize = Math.Clamp(settings.defaultBrushSize, 1f, 15f);
            if (highlight)
                HighlightSize = Math.Clamp(settings.defaultHighlightSize, MinHighlightSize, MaxHighlightSize);
            if (stamp)
                StampSize = Math.Clamp(settings.defaultStampSize, 10f, 64f);
            if (text)
                TextSize = Math.Clamp(settings.defaultTextSize, MinTextSize, MaxTextSize);
        }

        /// <summary>True when game keyboard shortcuts (Esc/M/Pause) should be blocked while typing a label</summary>
        public bool IsBlockingGameKeyboardInput()
        {
            return _isMapOpen && (_isEditingText || Time.realtimeSinceStartup < _blockKeyboardUntilRealtime);
        }

        /// <summary>True if the mouse cursor is hovering any Paint in Map UI element or dragging a control</summary>
        public bool IsPointerOverModUI()
        {
            return _isMapOpen && (_toolPanel.IsMouseOverAnyUI() || _mouseCapturedByUI || GUIUtility.hotControl != 0);
        }

        /// <summary>Select a drawing tool (or stamp), validating required inventory items</summary>
        public bool SelectTool(DrawingTool tool, int stampIndex = -1)
        {
            if (tool == DrawingTool.Highlight && !CanUseMarkerTool)
            {
                ShowWarning("Spray paint can is required for Marker!");
                return false;
            }

            if ((tool == DrawingTool.Brush || tool == DrawingTool.Stamp || tool == DrawingTool.Text) && !CanUseCharcoalTools)
            {
                ShowWarning("Charcoal is required for this tool!");
                return false;
            }

            if (tool != DrawingTool.Text)
                CancelTextEdit();

            CurrentTool = tool;
            SelectedStampIndex = tool == DrawingTool.Stamp ? stampIndex : -1;
            return true;
        }

        /// <summary>Adjust the font size of the active inline text edit</summary>
        public void AdjustEditingTextSize(float delta)
        {
            EditingFontSize = Math.Clamp(MathF.Round(EditingFontSize + delta), MinTextSize, MaxTextSize);
            TextSize = EditingFontSize;
        }

        /// <summary>Select a preset color for the Pen tool, requiring spray paint for colors when Realistic</summary>
        public void SelectPenColor(int index)
        {
            int clamped = Math.Clamp(index, 0, PenPalette.Length - 1);
            if (clamped != 0 && !CanSelectPenColors)
            {
                ShowWarning("Spray paint can is required for Pen colors!");
                return;
            }
            SelectedPenColorIndex = clamped;
        }

        /// <summary>Rotate the active stamp preview angle in degrees (wrapped to [0..360))</summary>
        public void RotateStamp(float deltaDegrees)
        {
            StampRotation = ((StampRotation + deltaDegrees) % 360f + 360f) % 360f;
        }

        /// <summary>Commit the active inline text edit (creates, updates, or deletes if cleared)</summary>
        public void CommitTextEdit()
        {
            if (!_isEditingText) return;

            string trimmed = (EditingText ?? string.Empty).Trim();
            if (_editingLabelIndex >= 0 && _editingLabelIndex < _textLabels.Count)
            {
                if (string.IsNullOrEmpty(trimmed))
                {
                    DeleteEditingTextLabel();
                    return;
                }

                var labelsBefore = CloneTextLabelList(_textLabels);
                PushUndoEntry(new UndoEntry(null, null, labelsBefore));

                var target = _textLabels[_editingLabelIndex];
                target.Text = trimmed;
                target.FontSize = EditingFontSize;
                target.CachedBaseSize = Vector2.zero;
                _hasUnsavedChanges = true;
            }
            else if (!string.IsNullOrEmpty(trimmed))
            {
                var labelsBefore = CloneTextLabelList(_textLabels);
                PushUndoEntry(new UndoEntry(null, null, labelsBefore));

                _textLabels.Add(new PlacedTextLabel(trimmed, _editingNormX, _editingNormY, EditingFontSize));
                _hasUnsavedChanges = true;
            }

            CloseTextEditor(blockEscapeBriefly: true);
        }

        /// <summary>Delete the text label currently open in the editor</summary>
        public void DeleteEditingTextLabel()
        {
            if (!_isEditingText) return;

            if (_editingLabelIndex >= 0 && _editingLabelIndex < _textLabels.Count)
            {
                var labelsBefore = CloneTextLabelList(_textLabels);
                PushUndoEntry(new UndoEntry(null, null, labelsBefore));
                _textLabels.RemoveAt(_editingLabelIndex);
                _hasUnsavedChanges = true;
            }

            CloseTextEditor(blockEscapeBriefly: true);
        }

        /// <summary>Close the inline text editor without saving changes</summary>
        public void CancelTextEdit(bool blockEscapeBriefly = false)
        {
            CancelTextDrag();
            if (!_isEditingText) return;
            CloseTextEditor(blockEscapeBriefly);
        }

        private void CancelTextDrag()
        {
            _dragLabelIndex = -1;
            _isDraggingTextLabel = false;
        }

        private void ClearHeldInputStates()
        {
            _imguiHeldKeys.Clear();
            _imguiPressedKeys.Clear();
        }

        private void ResetTransientInputState(bool finishStroke = true)
        {
            CancelTextDrag();
            if (finishStroke && _wasDrawingStroke)
                FinishActiveStroke();
            _wasDrawingStroke = false;
            _wasHighlightStroke = false;
            _isPanningMap = false;
            _panButton = -1;
            _mouseCapturedByUI = false;
            ClearHeldInputStates();
        }

        private void CloseTextEditor(bool blockEscapeBriefly)
        {
            _isEditingText = false;
            _editingLabelIndex = -1;
            EditingText = "";
            EditingCaretPos = 0;
            ClearHeldInputStates();

            try { Input.imeCompositionMode = IMECompositionMode.Auto; } catch { }

            _toolPanel.ClearTextPopupRect();

            if (blockEscapeBriefly)
                _blockKeyboardUntilRealtime = Time.realtimeSinceStartup + 0.15f;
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
            RefreshInventoryStatus(force: true);

            if (!_vanillaIconsLoaded)
            {
                _vanillaIconsLoaded = true;
                var vanilla = VanillaIconExtractor.ExtractFromMapPanel(panelMap, GetNonCustomStampNames());
                if (vanilla.Count > 0)
                    Stamps.InsertRange(_customStampCount, vanilla);
            }

            SyncCustomFolderStamps();
            SyncSaveAndRegion(panelMap);

            if (!wasAlreadyOpen)
                MelonLogger.Msg($"[PaintInMap] Map opened: region='{_currentRegionKey}', save='{_currentSaveSlot}', mode={Settings.Instance.charcoalMode}, charcoal={HasCharcoal()}");
        }

        private List<string> GetNonCustomStampNames()
        {
            var reserved = new List<string>(Math.Max(0, Stamps.Count - _customStampCount));
            for (int i = _customStampCount; i < Stamps.Count; i++)
                reserved.Add(Stamps[i].Name);
            return reserved;
        }

        private void SyncCustomFolderStamps()
        {
            bool changed = _customStampLoader.RefreshCustomStamps(
                GetNonCustomStampNames(),
                out var customStamps,
                out var retired);

            if (retired.Count > 0)
                _retiredStampDefs.AddRange(retired);

            if (!changed && (_customStampCount > 0 || customStamps.Count == 0))
            {
                CleanupRetiredStampDefinitions();
                return;
            }

            if (_customStampCount > 0)
                Stamps.RemoveRange(0, _customStampCount);

            if (customStamps.Count > 0)
                Stamps.InsertRange(0, customStamps);

            _customStampCount = customStamps.Count;
            if (CurrentTool == DrawingTool.Stamp)
            {
                SelectedStampIndex = -1;
                CurrentTool = DrawingTool.Brush;
            }

            CleanupRetiredStampDefinitions();
        }

        /// <summary>Called when Panel_Map closes</summary>
        public void OnMapClosed()
        {
            CancelTextEdit();

            if (IsDrawingMode)
                DeactivateDrawingMode();
            else
                SaveCurrentDrawing();

            _isMapOpen = false;
            _cachedUiCam = null;
            _cachedCamPanel = null;
            ResetTransientInputState(finishStroke: false);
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

                if (_showWarning)
                {
                    _warningTimer -= Time.unscaledDeltaTime;
                    if (_warningTimer <= 0f)
                        _showWarning = false;
                }

                if (!Application.isFocused)
                {
                    if (_wasAppFocused)
                    {
                        _wasAppFocused = false;
                        ResetTransientInputState(finishStroke: true);
                    }
                    return;
                }
                _wasAppFocused = true;

                if (!_isMapOpen || _panelMap == null)
                    return;

                SyncSaveAndRegion(_panelMap);
                RefreshInventoryStatus();

                // Do not toggle drawing mode or run Ctrl+Z while typing inside the map text popup
                if (_isEditingText)
                    return;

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

                if (CurrentTool == DrawingTool.Stamp &&
                    Settings.Instance.toggleDrawingKey != KeyCode.R &&
                    IsKeyJustPressed(KeyCode.R))
                {
                    bool reverse = IsKeyHeld(KeyCode.LeftShift) || IsKeyHeld(KeyCode.RightShift);
                    RotateStamp(reverse ? -45f : 45f);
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

            bool isRepaint = Event.current?.type == EventType.Repaint;

            if (_canvas != null)
            {
                _lastMapGuiRect = GetMapCanvasGuiRect(_panelMap);
                if (isRepaint)
                {
                    _highlightCanvas?.Apply();
                    _canvas.Apply();
                    _highlightCanvas?.Render(_lastMapGuiRect);
                    _canvas.Render(_lastMapGuiRect);
                    RenderPlacedStamps(_lastMapGuiRect);
                    RenderTextLabels(_lastMapGuiRect);
                }
            }

            if (_showWarning && isRepaint)
                DrawWarningBanner();

            // Render UI first so IMGUI buttons and sliders consume their MouseDown/MouseDrag events
            _toolPanel.DrawStatusBadge(IsDrawingMode, FormatStatusBadgeText());

            if (!IsDrawingMode || _canvas == null)
                return;

            _toolPanel.Draw();

            if (_isEditingText)
            {
                Vector2 anchorScreenPos = new(
                    _lastMapGuiRect.x + _editingNormX * _lastMapGuiRect.width,
                    _lastMapGuiRect.y + _editingNormY * _lastMapGuiRect.height);
                _toolPanel.DrawTextInputPopup(anchorScreenPos, _editingLabelIndex >= 0);
            }

            // Process map canvas mouse input synchronously in OnGUI AFTER all UI widgets have had first priority
            HandleMapMouseEvent(_lastMapGuiRect);

            if (isRepaint)
                DrawCursor(_lastMapGuiRect);
        }

        /// <summary>Save the active drawing canvas, highlight layer, placed stamps, and text labels to disk if modified</summary>
        public void SaveCurrentDrawing()
        {
            if (_hasUnsavedChanges && _canvas != null && _highlightCanvas != null && !string.IsNullOrEmpty(_currentRegionKey))
            {
                _canvas.Apply();
                _highlightCanvas.Apply();
                _saveManager.SaveDrawing(_currentSaveSlot, _currentRegionKey, _canvas, _highlightCanvas, _placedStamps, _textLabels);
                _hasUnsavedChanges = false;
            }
        }

        /// <summary>Clear the active canvas, highlight layer, stamps, and text labels (with instant undo)</summary>
        public void ClearCanvas()
        {
            if (_canvas == null) return;
            CancelTextEdit();
            if (!CanClear) return;

            var patch = _canvas.CaptureClearUndoPatch();
            var hlPatch = _highlightCanvas?.CaptureClearUndoPatch();
            var stampsCopy = _placedStamps.Count > 0 ? CloneStampList(_placedStamps) : null;
            var labelsCopy = _textLabels.Count > 0 ? CloneTextLabelList(_textLabels) : null;
            PushUndoEntry(new UndoEntry(patch, stampsCopy, labelsCopy, hlPatch));

            _canvas.Clear();
            _highlightCanvas?.Clear();
            ClearPlacedStamps();
            _textLabels.Clear();
            _hasUnsavedChanges = true;
        }

        /// <summary>Restore the last undo entry (instant, zero PNG encoding)</summary>
        public void Undo()
        {
            if (_canvas == null || _undoStack.Count == 0) return;

            CancelTextEdit();

            if (_wasDrawingStroke)
                FinishActiveStroke();

            UndoEntry entry = _undoStack[^1];
            _undoStack.RemoveAt(_undoStack.Count - 1);

            if (entry.CanvasPatch != null)
                _canvas.ApplyUndoPatch(entry.CanvasPatch);

            if (entry.HighlightPatch != null)
                _highlightCanvas?.ApplyUndoPatch(entry.HighlightPatch);

            if (entry.StampsBefore != null)
            {
                ClearPlacedStamps();
                _placedStamps.AddRange(entry.StampsBefore);
            }

            if (entry.LabelsBefore != null)
            {
                _textLabels.Clear();
                _textLabels.AddRange(entry.LabelsBefore);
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

            // Release capture or map panning on MouseUp regardless of cursor position
            if (ev.rawType == EventType.MouseUp)
            {
                if (_isPanningMap && ev.button == _panButton)
                {
                    _isPanningMap = false;
                    _panButton = -1;
                    return;
                }

                if (ev.button == 0)
                {
                    if (_dragLabelIndex >= 0)
                        HandleTextDragMouseUp();
                    if (_wasDrawingStroke)
                        FinishActiveStroke();
                    _mouseCapturedByUI = false;
                    return;
                }
            }

            // Continue smooth map panning while RMB / MMB / Space+LMB drag is active
            if (_isPanningMap)
            {
                if (ev.type == EventType.MouseDrag && ev.button == _panButton)
                {
                    PanMapByScreenDelta(_lastPanMouseGui, ev.mousePosition);
                    _lastPanMouseGui = ev.mousePosition;
                    ev.Use();
                }
                return;
            }

            // Ignore layout, keyboard, or events already consumed by UI buttons/sliders (EventType.Used)
            if (ev.type == EventType.Used || ev.type == EventType.Layout)
            {
                if (ev.rawType == EventType.MouseDown && ev.button == 0)
                {
                    CancelTextDrag();
                    _mouseCapturedByUI = true;
                    if (_wasDrawingStroke)
                        FinishActiveStroke();
                }
                return;
            }

            // Continue active text label dragging even if cursor temporarily crosses panel edges
            if (_dragLabelIndex >= 0)
            {
                if (ev.type == EventType.MouseDrag && ev.button == 0)
                {
                    HandleTextDragMove(ev.mousePosition, mapGuiRect);
                    ev.Use();
                    return;
                }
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

            // Scroll wheel zooms map smoothly toward cursor (Shift/Alt + wheel rotates active stamp)
            if (ev.type == EventType.ScrollWheel)
            {
                if (Math.Abs(ev.delta.y) > 0.001f)
                {
                    bool stampModifierHeld = CurrentTool == DrawingTool.Stamp &&
                        (ev.shift || ev.alt ||
                         IsKeyHeld(KeyCode.LeftShift) || IsKeyHeld(KeyCode.RightShift) ||
                         IsKeyHeld(KeyCode.LeftAlt) || IsKeyHeld(KeyCode.RightAlt));

                    if (stampModifierHeld)
                    {
                        RotateStamp(ev.delta.y > 0f ? 15f : -15f);
                    }
                    else
                    {
                        ZoomMapAtScreenPoint(ev.mousePosition, ev.delta.y);
                    }
                    ev.Use();
                }
                return;
            }

            // Right-click, middle-click, or Space + Left-click pans the map directly in drawing mode
            if (ev.type == EventType.MouseDown &&
                (ev.button == 1 || ev.button == 2 || (ev.button == 0 && !_isEditingText && IsKeyHeld(KeyCode.Space))))
            {
                CancelTextDrag();
                if (_wasDrawingStroke)
                    FinishActiveStroke();

                _isPanningMap = true;
                _panButton = ev.button;
                _lastPanMouseGui = ev.mousePosition;
                ev.Use();
                return;
            }

            // Only process left mouse button events on the map for drawing tools
            if (ev.button != 0) return;
            if (ev.type != EventType.MouseDown && ev.type != EventType.MouseDrag)
                return;

            Vector2 mouseGui = ev.mousePosition;
            if (!mapGuiRect.Contains(mouseGui))
            {
                if (_wasDrawingStroke && ev.type == EventType.MouseDrag)
                    FinishActiveStroke();
                return;
            }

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

                case DrawingTool.Highlight:
                    HandleHighlightEvent(ev.type, canvasX, canvasY);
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

                case DrawingTool.Text:
                    if (_wasDrawingStroke)
                        FinishActiveStroke();
                    if (ev.type == EventType.MouseDown)
                    {
                        if (_isEditingText)
                            CommitTextEdit();
                        else
                            HandleTextMouseDown(mouseGui, normX, normY, mapGuiRect);
                        ev.Use();
                    }
                    break;
            }

            _lastCanvasPos = new Vector2(canvasX, canvasY);
        }

        private void HandleFreehandEvent(EventType eventType, int x, int y, bool erase)
        {
            if (_canvas == null) return;
            if (!erase && !CanUseCharcoalTools)
            {
                ShowWarning("Charcoal is required for this tool!");
                return;
            }

            float diameter = Math.Max(1f, erase ? EraserSize : BrushSize);
            Color32 strokeColor = erase ? CharcoalColor : ActivePenColor;

            if (eventType == EventType.MouseDown || !_wasDrawingStroke || _wasHighlightStroke)
            {
                if (_wasDrawingStroke)
                    FinishActiveStroke();

                _canvas.BeginUndoCapture();
                if (erase)
                    _highlightCanvas?.BeginUndoCapture();

                _strokeStampsBefore = erase && _placedStamps.Count > 0 ? CloneStampList(_placedStamps) : null;
                _strokeLabelsBefore = erase && _textLabels.Count > 0 ? CloneTextLabelList(_textLabels) : null;
                _canvas.DrawBrushDot(x, y, diameter, strokeColor, erase);
                if (erase)
                {
                    DrawHighlightBrushStep(x, y, x, y, diameter, isLine: false, erase: true);
                    EraseStampsAlongLine(x, y, x, y, diameter * 0.5f);
                    EraseTextLabelsAlongLine(x, y, x, y, diameter * 0.5f);
                }
                _wasHighlightStroke = false;
                _wasDrawingStroke = true;
            }
            else if (eventType == EventType.MouseDrag)
            {
                _canvas.DrawBrushLine((int)_lastCanvasPos.x, (int)_lastCanvasPos.y, x, y, diameter, strokeColor, erase);
                if (erase)
                {
                    DrawHighlightBrushStep((int)_lastCanvasPos.x, (int)_lastCanvasPos.y, x, y, diameter, isLine: true, erase: true);
                    EraseStampsAlongLine((int)_lastCanvasPos.x, (int)_lastCanvasPos.y, x, y, diameter * 0.5f);
                    EraseTextLabelsAlongLine((int)_lastCanvasPos.x, (int)_lastCanvasPos.y, x, y, diameter * 0.5f);
                }
            }

            _hasUnsavedChanges = true;
        }

        private void HandleHighlightEvent(EventType eventType, int x, int y)
        {
            if (_highlightCanvas == null) return;
            if (!CanUseMarkerTool)
            {
                if (_wasDrawingStroke)
                    FinishActiveStroke();
                ShowWarning("Spray paint can is required for Marker!");
                return;
            }

            float diameter = Math.Clamp(HighlightSize, MinHighlightSize, MaxHighlightSize);
            if (eventType == EventType.MouseDown || !_wasDrawingStroke || !_wasHighlightStroke)
            {
                if (_wasDrawingStroke)
                    FinishActiveStroke();

                _highlightCanvas.BeginUndoCapture(enableSinglePassMask: true);
                DrawHighlightBrushStep(x, y, x, y, diameter, isLine: false, erase: false);
                _wasHighlightStroke = true;
                _wasDrawingStroke = true;
            }
            else if (eventType == EventType.MouseDrag)
            {
                DrawHighlightBrushStep((int)_lastCanvasPos.x, (int)_lastCanvasPos.y, x, y, diameter, isLine: true, erase: false);
            }

            _hasUnsavedChanges = true;
        }

        private void DrawHighlightBrushStep(int x0, int y0, int x1, int y1, float canvasDiameter, bool isLine, bool erase)
        {
            if (_highlightCanvas == null) return;

            int hx0 = Math.Clamp((int)MathF.Round(x0 * HighlightScale), 0, HighlightResolution - 1);
            int hy0 = Math.Clamp((int)MathF.Round(y0 * HighlightScale), 0, HighlightResolution - 1);
            float scaledDiam = Math.Max(1f, canvasDiameter * HighlightScale);
            Color32 color = ActiveHighlightColor;

            if (!isLine)
            {
                _highlightCanvas.DrawBrushDot(hx0, hy0, scaledDiam, color, erase, singlePassStroke: !erase);
                return;
            }

            int hx1 = Math.Clamp((int)MathF.Round(x1 * HighlightScale), 0, HighlightResolution - 1);
            int hy1 = Math.Clamp((int)MathF.Round(y1 * HighlightScale), 0, HighlightResolution - 1);
            _highlightCanvas.DrawBrushLine(hx0, hy0, hx1, hy1, scaledDiam, color, erase, singlePassStroke: !erase);
        }

        private void HandleTextMouseDown(Vector2 mouseGui, float normX, float normY, Rect mapGuiRect)
        {
            if (!CanUseCharcoalTools)
            {
                ShowWarning("Charcoal is required for this tool!");
                return;
            }

            int hitIdx = FindTextLabelAtScreenPos(mouseGui, mapGuiRect);
            if (hitIdx >= 0)
            {
                var existing = _textLabels[hitIdx];
                _dragLabelIndex = hitIdx;
                _isDraggingTextLabel = false;
                _dragTextStartMouseGui = mouseGui;
                _dragTextOffsetNormX = existing.NormX - normX;
                _dragTextOffsetNormY = existing.NormY - normY;
                return;
            }

            OpenTextEditor(-1, normX, normY, string.Empty, TextSize);
        }

        private void HandleTextDragMove(Vector2 mouseGui, Rect mapGuiRect)
        {
            if (_dragLabelIndex < 0 || _dragLabelIndex >= _textLabels.Count ||
                mapGuiRect.width <= 0f || mapGuiRect.height <= 0f)
            {
                CancelTextDrag();
                return;
            }

            if (!_isDraggingTextLabel)
            {
                if (Vector2.Distance(mouseGui, _dragTextStartMouseGui) < TextDragThresholdPixels)
                    return;

                var labelsBefore = CloneTextLabelList(_textLabels);
                PushUndoEntry(new UndoEntry(null, null, labelsBefore));
                _isDraggingTextLabel = true;
            }

            float normX = Math.Clamp((mouseGui.x - mapGuiRect.x) / mapGuiRect.width, 0f, 1f);
            float normY = Math.Clamp((mouseGui.y - mapGuiRect.y) / mapGuiRect.height, 0f, 1f);

            var label = _textLabels[_dragLabelIndex];
            label.NormX = Math.Clamp(normX + _dragTextOffsetNormX, 0f, 1f);
            label.NormY = Math.Clamp(normY + _dragTextOffsetNormY, 0f, 1f);
            _hasUnsavedChanges = true;
        }

        private void HandleTextDragMouseUp()
        {
            int idx = _dragLabelIndex;
            bool wasDragging = _isDraggingTextLabel;
            CancelTextDrag();

            if (!wasDragging && idx >= 0 && idx < _textLabels.Count && CurrentTool == DrawingTool.Text && !_isEditingText)
            {
                var existing = _textLabels[idx];
                OpenTextEditor(idx, existing.NormX, existing.NormY, existing.Text, existing.FontSize);
            }
        }

        private void OpenTextEditor(int labelIndex, float normX, float normY, string initialText, float fontSize)
        {
            _editingLabelIndex = labelIndex;
            _editingNormX = normX;
            _editingNormY = normY;
            EditingText = initialText;
            EditingFontSize = Math.Clamp(fontSize, MinTextSize, MaxTextSize);
            TextSize = EditingFontSize;

            _isEditingText = true;
            EditingCaretPos = EditingText.Length;
            ClearHeldInputStates();
            try { Input.imeCompositionMode = IMECompositionMode.On; } catch { }
        }

        private int FindTextLabelAtScreenPos(Vector2 screenPos, Rect mapGuiRect)
        {
            if (_textLabels.Count == 0 || mapGuiRect.width <= 0f) return -1;

            float zoomScale = mapGuiRect.width / CanvasResolution;
            for (int i = _textLabels.Count - 1; i >= 0; i--)
            {
                Rect screenRect = GetTextLabelScreenRect(_textLabels[i], mapGuiRect, zoomScale);
                Rect padded = new(screenRect.x - 4f, screenRect.y - 3f, screenRect.width + 8f, screenRect.height + 6f);
                if (padded.Contains(screenPos))
                    return i;
            }
            return -1;
        }

        private Vector2 GetOrMeasureTextBaseSize(PlacedTextLabel label)
        {
            Vector2 baseSize = label.CachedBaseSize;
            if (baseSize.x <= 0f || baseSize.y <= 0f)
            {
                EnsureTextStyles();
                Vector2 measured = _mapTextStyle!.CalcSize(new GUIContent(label.Text));
                baseSize = new Vector2(measured.x + 6f, measured.y + 2f);
                label.CachedBaseSize = baseSize;
            }
            return baseSize;
        }

        private Rect GetTextLabelScreenRect(PlacedTextLabel label, Rect mapGuiRect, float zoomScale)
        {
            Vector2 baseSize = GetOrMeasureTextBaseSize(label);

            float scale = (label.FontSize / BaseTextFontSize) * zoomScale;
            float w = baseSize.x * scale;
            float h = baseSize.y * scale;
            float sx = mapGuiRect.x + label.NormX * mapGuiRect.width;
            float sy = mapGuiRect.y + label.NormY * mapGuiRect.height;
            return new Rect(sx - w * 0.5f, sy - h * 0.5f, w, h);
        }

        private void RenderTextLabels(Rect mapGuiRect)
        {
            if (_textLabels.Count == 0) return;

            EnsureTextStyles();
            EnsureCursorAssets();

            float zoomScale = mapGuiRect.width / CanvasResolution;
            int hoveredIdx = _isDraggingTextLabel && _dragLabelIndex >= 0
                ? _dragLabelIndex
                : (IsDrawingMode && CurrentTool == DrawingTool.Text && !_isEditingText && !_toolPanel.IsMouseOverAnyUI()
                    ? FindTextLabelAtScreenPos(GetMouseGuiPosition(), mapGuiRect)
                    : -1);

            for (int i = 0; i < _textLabels.Count; i++)
            {
                var lbl = _textLabels[i];
                if (string.IsNullOrEmpty(lbl.Text)) continue;

                Vector2 baseSize = GetOrMeasureTextBaseSize(lbl);

                float sx = mapGuiRect.x + lbl.NormX * mapGuiRect.width;
                float sy = mapGuiRect.y + lbl.NormY * mapGuiRect.height;
                float scale = (lbl.FontSize / BaseTextFontSize) * zoomScale;
                if (scale <= 0.0005f) continue;

                Matrix4x4 prevMatrix = GUI.matrix;
                try
                {
                    GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), new Vector2(sx, sy));
                    Rect baseRect = new(sx - baseSize.x * 0.5f, sy - baseSize.y * 0.5f, baseSize.x, baseSize.y);

                    const float outlineOffset = 1.6f;
                    GUI.Label(new Rect(baseRect.x - outlineOffset, baseRect.y, baseRect.width, baseRect.height), lbl.Text, _mapTextOutlineStyle!);
                    GUI.Label(new Rect(baseRect.x + outlineOffset, baseRect.y, baseRect.width, baseRect.height), lbl.Text, _mapTextOutlineStyle!);
                    GUI.Label(new Rect(baseRect.x, baseRect.y - outlineOffset, baseRect.width, baseRect.height), lbl.Text, _mapTextOutlineStyle!);
                    GUI.Label(new Rect(baseRect.x, baseRect.y + outlineOffset, baseRect.width, baseRect.height), lbl.Text, _mapTextOutlineStyle!);
                    GUI.Label(baseRect, lbl.Text, _mapTextStyle!);
                }
                finally
                {
                    GUI.matrix = prevMatrix;
                }

                if (i == hoveredIdx || (_isEditingText && i == _editingLabelIndex))
                {
                    Rect screenRect = new(sx - baseSize.x * scale * 0.5f - 3f, sy - baseSize.y * scale * 0.5f - 2f, baseSize.x * scale + 6f, baseSize.y * scale + 4f);
                    DrawRectOutline(screenRect, 1.5f, new Color(0.95f, 0.85f, 0.55f, 0.9f));
                }
            }
        }

        private void HandleStampPlace(float normX, float normY)
        {
            if (!CanUseCharcoalTools)
            {
                ShowWarning("Charcoal is required for this tool!");
                return;
            }

            if (SelectedStampIndex < 0 || SelectedStampIndex >= Stamps.Count)
                return;

            var stampsBefore = CloneStampList(_placedStamps);
            PushUndoEntry(new UndoEntry(null, stampsBefore));

            float size = Math.Max(10f, StampSize);
            _placedStamps.Add(new PlacedStamp(Stamps[SelectedStampIndex], normX, normY, size, StampRotation));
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

                DrawRotatedTexture(
                    new Rect(sx - screenSize * 0.5f, sy - screenSize * 0.5f, screenSize, screenSize),
                    st.RenderTexture,
                    st.Rotation);
            }
        }

        private static void DrawRotatedTexture(Rect rect, Texture2D tex, float rotationDegrees)
        {
            if (Math.Abs(rotationDegrees) <= 0.01f)
            {
                GUI.DrawTexture(rect, tex, ScaleMode.ScaleToFit, true);
                return;
            }

            Matrix4x4 prevMatrix = GUI.matrix;
            try
            {
                GUIUtility.RotateAroundPivot(rotationDegrees, rect.center);
                GUI.DrawTexture(rect, tex, ScaleMode.ScaleToFit, true);
            }
            finally
            {
                GUI.matrix = prevMatrix;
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

                // Keep modifier state synced with live OS flags in case KeyUp was missed
                if (_imguiHeldKeys.Count > 0)
                {
                    if (!ev.shift)
                    {
                        _imguiHeldKeys.Remove(KeyCode.LeftShift);
                        _imguiHeldKeys.Remove(KeyCode.RightShift);
                    }
                    if (!ev.control)
                    {
                        _imguiHeldKeys.Remove(KeyCode.LeftControl);
                        _imguiHeldKeys.Remove(KeyCode.RightControl);
                    }
                    if (!ev.alt)
                    {
                        _imguiHeldKeys.Remove(KeyCode.LeftAlt);
                        _imguiHeldKeys.Remove(KeyCode.RightAlt);
                    }
                }
            }

            if (ev.rawType == EventType.KeyUp && ev.keyCode != KeyCode.None)
            {
                _imguiHeldKeys.Remove(ev.keyCode);
                return;
            }

            if (ev.type == EventType.KeyDown && ev.keyCode != KeyCode.None)
            {
                if (_imguiHeldKeys.Add(ev.keyCode))
                    _imguiPressedKeys.Add(ev.keyCode);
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
                CancelTextEdit();
                _toolPanel.ResetClearConfirm();
                ResetTransientInputState(finishStroke: true);
                SaveCurrentDrawing();
                _currentSaveSlot = saveSlot;
                _currentRegionKey = regionKey;
                ClearUndoStack();
                ClearPlacedStamps();
                _textLabels.Clear();
                _hasUnsavedChanges = false;

                _canvas ??= new DrawingCanvas(CanvasResolution, CanvasResolution);
                _canvas.Clear();
                _highlightCanvas ??= new DrawingCanvas(HighlightResolution, HighlightResolution, FilterMode.Bilinear);
                _highlightCanvas.Clear();
                _saveManager.LoadDrawing(_currentSaveSlot, _currentRegionKey, _canvas, _highlightCanvas, _placedStamps, _textLabels, Stamps);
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

        private bool TryGetMapTransformAndCamera(Panel_Map panelMap, out Transform? mapTransform, out Camera? uiCam)
        {
            mapTransform = null;
            uiCam = null;

            try
            {
                mapTransform = panelMap.IsWorldMapActive()
                    ? panelMap.m_WorldMapParent
                    : panelMap.m_MapElementsTransform;
                if (mapTransform == null) return false;

                if (_cachedCamPanel != panelMap || _cachedUiCam == null || !_cachedUiCam.gameObject.activeInHierarchy)
                {
                    _cachedUiCam = NGUITools.FindCameraForLayer(panelMap.gameObject.layer);
                    _cachedCamPanel = panelMap;
                }

                uiCam = _cachedUiCam;
                return uiCam != null;
            }
            catch
            {
                mapTransform = null;
                uiCam = null;
                _cachedUiCam = null;
                _cachedCamPanel = null;
                return false;
            }
        }

        private void PanMapByScreenDelta(Vector2 prevMouseGui, Vector2 currMouseGui)
        {
            if (_panelMap == null) return;
            if (!TryGetMapTransformAndCamera(_panelMap, out Transform? mapTransform, out Camera? uiCam) ||
                mapTransform == null || uiCam == null)
            {
                return;
            }

            float depth = uiCam.WorldToScreenPoint(mapTransform.position).z;
            Vector3 worldPrev = uiCam.ScreenToWorldPoint(new Vector3(prevMouseGui.x, Screen.height - prevMouseGui.y, depth));
            Vector3 worldCurr = uiCam.ScreenToWorldPoint(new Vector3(currMouseGui.x, Screen.height - currMouseGui.y, depth));

            mapTransform.position += worldCurr - worldPrev;
            ClampAndNotifyMapTransform(_panelMap, mapTransform);
        }

        private void ZoomMapAtScreenPoint(Vector2 mouseGui, float scrollDeltaY)
        {
            if (_panelMap == null) return;
            if (!TryGetMapTransformAndCamera(_panelMap, out Transform? mapTransform, out Camera? uiCam) ||
                mapTransform == null || uiCam == null)
            {
                return;
            }

            float curScale = Math.Max(0.25f, mapTransform.localScale.x);
            float notches = Math.Clamp(-scrollDeltaY, -3f, 3f);
            float maxZoom = Math.Max(MaxMapZoomScale, _panelMap.m_ZoomedInSize * 2f);
            float newScale = Math.Clamp(curScale * MathF.Pow(1.06f, notches), MinMapZoomScale, maxZoom);
            if (Math.Abs(newScale - curScale) < 0.0001f)
                return;

            float depth = uiCam.WorldToScreenPoint(mapTransform.position).z;
            Vector3 mouseWorldBefore = uiCam.ScreenToWorldPoint(new Vector3(mouseGui.x, Screen.height - mouseGui.y, depth));
            Vector3 offsetFromOrigin = mouseWorldBefore - mapTransform.position;

            float ratio = newScale / curScale;
            mapTransform.localScale = new Vector3(newScale, newScale, mapTransform.localScale.z);
            mapTransform.position += offsetFromOrigin * (1f - ratio);

            ClampAndNotifyMapTransform(_panelMap, mapTransform);
        }

        private static void ClampAndNotifyMapTransform(Panel_Map panelMap, Transform mapTransform)
        {
            bool isWorld = panelMap.IsWorldMapActive();
            float scale = Math.Max(0.5f, mapTransform.localScale.x);
            Vector3 orig = isWorld ? Vector3.zero : panelMap.m_MapElementsOrigPos;
            float maxOffset = Math.Max(450f, MapLocalHalfExtent * scale + 250f);

            Vector3 lp = mapTransform.localPosition;
            lp.x = Math.Clamp(lp.x, orig.x - maxOffset, orig.x + maxOffset);
            lp.y = Math.Clamp(lp.y, orig.y - maxOffset, orig.y + maxOffset);
            mapTransform.localPosition = lp;

            if (!isWorld)
                panelMap.m_IsZoomed = scale > 1.15f;

            panelMap.OnMapElementsPositionChanged();
        }

        private Rect GetMapCanvasGuiRect(Panel_Map panelMap)
        {
            try
            {
                if (TryGetMapTransformAndCamera(panelMap, out Transform? mapTransform, out Camera? uiCam) &&
                    mapTransform != null && uiCam != null)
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
            catch
            {
                // Fallback below
            }

            return new Rect(0f, 0f, Screen.width, Screen.height);
        }

        private void TryActivateDrawingMode()
        {
            RefreshInventoryStatus(force: true);
            bool canCharcoal = CanUseCharcoalTools;
            bool canMarker = CanUseMarkerTool;
            if (!canCharcoal && !canMarker)
            {
                ShowWarning("Charcoal (or Spray Paint for Marker) is required!");
                MelonLogger.Msg("[PaintInMap] Cannot enter drawing mode: neither charcoal nor spray paint available.");
                return;
            }

            IsDrawingMode = true;
            CurrentTool = canCharcoal ? DrawingTool.Brush : DrawingTool.Highlight;
            SelectedStampIndex = -1;
            _wasDrawingStroke = false;
            _wasHighlightStroke = false;
            _isPanningMap = false;
            _panButton = -1;
            _mouseCapturedByUI = false;
            _showWarning = false;
            CancelTextDrag();

            if (_panelMap != null)
                SyncSaveAndRegion(_panelMap);

            MelonLogger.Msg($"[PaintInMap] Drawing mode ON (region='{_currentRegionKey}', tool={CurrentTool}).");
        }

        private void ShowWarning(string message)
        {
            _warningMessage = message;
            _showWarning = true;
            _warningTimer = WarningDuration;
        }

        private string FormatStatusBadgeText()
        {
            string hotkey = FormatHotkeyText();
            if (IsDrawingMode)
                return $"Drawing: ON ({hotkey})";

            if (CanUseCharcoalTools)
            {
                return !RequiresCharcoal() && !HasCharcoal()
                    ? $"Paint: [{hotkey}] | Free Draw"
                    : $"Paint: [{hotkey}] | Charcoal: OK";
            }

            return CanUseMarkerTool
                ? $"Paint: [{hotkey}] | Marker: OK"
                : $"Paint: [{hotkey}] | No Charcoal";
        }

        private void DeactivateDrawingMode()
        {
            CancelTextEdit();
            _toolPanel.ResetClearConfirm();
            ResetTransientInputState(finishStroke: true);
            IsDrawingMode = false;
            SaveCurrentDrawing();
            MelonLogger.Msg("[PaintInMap] Drawing mode OFF.");
        }

        private static bool RequiresCharcoal()
        {
            return Settings.Instance.charcoalMode == CharcoalMode.Realistic;
        }

        private static bool RequiresSprayPaint()
        {
            return Settings.Instance.markerMode == CharcoalMode.Realistic;
        }

        private void RefreshInventoryStatus(bool force = false)
        {
            float now = Time.realtimeSinceStartup;
            if (!force && now - _lastInventoryCheckRealtime < InventoryCacheIntervalSeconds)
                return;

            _lastInventoryCheckRealtime = now;
            try
            {
                var inventory = GameManager.GetInventoryComponent();
                if (inventory == null)
                {
                    _cachedHasCharcoal = false;
                    _cachedHasSprayPaint = false;
                    return;
                }

                _cachedHasCharcoal = QueryHasCharcoal(inventory);
                _cachedHasSprayPaint = QueryHasSprayPaint(inventory);
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[PaintInMap] Could not refresh inventory status: {ex.Message}");
            }
        }

        private bool HasCharcoal()
        {
            RefreshInventoryStatus();
            return _cachedHasCharcoal;
        }

        private bool HasSprayPaint()
        {
            RefreshInventoryStatus();
            return _cachedHasSprayPaint;
        }

        private static bool QueryHasCharcoal(Inventory inventory)
        {
            try
            {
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

        private static bool QueryHasSprayPaint(Inventory inventory)
        {
            try
            {
                if (inventory.HasNonRuinedItem("GEAR_SprayPaintCan") ||
                    inventory.HasNonRuinedItem("GEAR_SprayPaintCanGlyphA"))
                {
                    return true;
                }

                var items = inventory.m_Items;
                if (items == null) return false;

                for (int i = 0; i < items.Count; i++)
                {
                    var entry = items[i];
                    if (entry == null) continue;

                    var gi = entry.m_GearItem;
                    if (gi != null && gi.m_SprayPaintCan != null && !gi.m_WornOut)
                        return true;

                    string? name = entry.m_GearItemName;
                    if (!string.IsNullOrEmpty(name) &&
                        name.Contains("SprayPaint", StringComparison.OrdinalIgnoreCase) &&
                        (gi == null || !gi.m_WornOut))
                    {
                        return true;
                    }
                }

                return false;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[PaintInMap] Could not check spray paint inventory: {ex.Message}");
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

        private void EraseTextLabelsAlongLine(int x0, int y0, int x1, int y1, float radius)
        {
            if (_textLabels.Count == 0) return;

            int dx = Math.Abs(x1 - x0);
            int dy = Math.Abs(y1 - y0);
            int steps = Math.Max(1, Math.Max(dx, dy) / Math.Max(1, (int)MathF.Ceiling(radius * 0.5f)));

            for (int s = 0; s <= steps; s++)
            {
                float t = steps == 0 ? 0f : (float)s / steps;
                float cx = Mathf.Lerp(x0, x1, t);
                float cy = Mathf.Lerp(y0, y1, t);

                for (int i = _textLabels.Count - 1; i >= 0; i--)
                {
                    if (_textLabels[i].IntersectsCanvasCircle(cx, cy, radius, CanvasResolution, BaseTextFontSize))
                        _textLabels.RemoveAt(i);
                }
            }
        }

        private void FinishActiveStroke()
        {
            if (_canvas == null || !_wasDrawingStroke) return;
            _wasDrawingStroke = false;
            _wasHighlightStroke = false;
            _canvas.Apply();
            _highlightCanvas?.Apply();
            var patch = _canvas.EndUndoCapture();
            var hlPatch = _highlightCanvas?.EndUndoCapture();
            if (patch != null || hlPatch != null || _strokeStampsBefore != null || _strokeLabelsBefore != null)
                PushUndoEntry(new UndoEntry(patch, _strokeStampsBefore, _strokeLabelsBefore, hlPatch));
            _strokeStampsBefore = null;
            _strokeLabelsBefore = null;
        }

        private void PushUndoEntry(UndoEntry entry)
        {
            _undoStack.Add(entry);
            if (_undoStack.Count > MaxUndoSteps)
            {
                DisposeStampList(_undoStack[0].StampsBefore);
                _undoStack.RemoveAt(0);
                CleanupRetiredStampDefinitions();
            }
        }

        private void ClearUndoStack()
        {
            for (int i = 0; i < _undoStack.Count; i++)
                DisposeStampList(_undoStack[i].StampsBefore);
            _undoStack.Clear();
            CleanupRetiredStampDefinitions();
        }

        private void ClearPlacedStamps()
        {
            for (int i = 0; i < _placedStamps.Count; i++)
                _placedStamps[i].Dispose();
            _placedStamps.Clear();
            CleanupRetiredStampDefinitions();
        }

        private void CleanupRetiredStampDefinitions()
        {
            if (_retiredStampDefs.Count == 0) return;

            for (int i = _retiredStampDefs.Count - 1; i >= 0; i--)
            {
                var def = _retiredStampDefs[i];
                if (!IsStampDefinitionReferenced(def))
                {
                    def.Dispose();
                    _retiredStampDefs.RemoveAt(i);
                }
            }
        }

        private bool IsStampDefinitionReferenced(StampDefinition def)
        {
            for (int i = 0; i < _placedStamps.Count; i++)
            {
                if (ReferenceEquals(_placedStamps[i].Definition, def))
                    return true;
            }

            if (_strokeStampsBefore != null)
            {
                for (int i = 0; i < _strokeStampsBefore.Count; i++)
                {
                    if (ReferenceEquals(_strokeStampsBefore[i].Definition, def))
                        return true;
                }
            }

            for (int u = 0; u < _undoStack.Count; u++)
            {
                var before = _undoStack[u].StampsBefore;
                if (before == null) continue;
                for (int i = 0; i < before.Count; i++)
                {
                    if (ReferenceEquals(before[i].Definition, def))
                        return true;
                }
            }

            return false;
        }

        private static List<PlacedStamp> CloneStampList(List<PlacedStamp> source)
        {
            var copy = new List<PlacedStamp>(source.Count);
            for (int i = 0; i < source.Count; i++)
                copy.Add(source[i].Clone());
            return copy;
        }

        private static List<PlacedTextLabel> CloneTextLabelList(List<PlacedTextLabel> source)
        {
            var copy = new List<PlacedTextLabel>(source.Count);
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

        private void DrawWarningBanner()
        {
            EnsureCursorAssets();

            float boxW = 480f;
            float boxH = 48f;
            float x = (Screen.width - boxW) / 2f;
            float y = Screen.height * 0.14f;

            Color prev = GUI.color;
            GUI.color = new Color(0.08f, 0.08f, 0.08f, 0.88f);
            GUI.DrawTexture(new Rect(x, y, boxW, boxH), _whitePixelTex!);

            GUI.color = new Color(1f, 0.45f, 0.35f, 1f);
            _warningStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 17,
                fontStyle = FontStyle.Bold
            };
            GUI.Label(new Rect(x, y, boxW, boxH), _warningMessage, _warningStyle);
            GUI.color = prev;
        }

        private void DrawCursor(Rect mapGuiRect)
        {
            if (_toolPanel.IsMouseOverAnyUI() || _mouseCapturedByUI || GUIUtility.hotControl != 0)
                return;

            Vector2 mouseGui = GetMouseGuiPosition();
            EnsureCursorAssets();

            if (_isPanningMap)
            {
                Color prev = GUI.color;
                GUI.color = new Color(0.92f, 0.87f, 0.74f, 0.9f);
                GUI.DrawTexture(new Rect(mouseGui.x - 9f, mouseGui.y - 1.5f, 18f, 3f), _whitePixelTex!);
                GUI.DrawTexture(new Rect(mouseGui.x - 1.5f, mouseGui.y - 9f, 3f, 18f), _whitePixelTex!);
                GUI.color = new Color(0.12f, 0.11f, 0.10f, 0.95f);
                GUI.DrawTexture(new Rect(mouseGui.x - 8f, mouseGui.y - 0.5f, 16f, 1f), _whitePixelTex!);
                GUI.DrawTexture(new Rect(mouseGui.x - 0.5f, mouseGui.y - 8f, 1f, 16f), _whitePixelTex!);
                GUI.color = prev;
                return;
            }

            float zoomScale = _canvas != null && _canvas.Width > 0
                ? mapGuiRect.width / _canvas.Width
                : 1f;

            switch (CurrentTool)
            {
                case DrawingTool.Brush:
                {
                    float tipRadius = Math.Max(1f, BrushSize * 0.5f * zoomScale);
                    Color prev = GUI.color;
                    Color32 penCol = ActivePenColor;
                    GUI.color = new Color(penCol.r / 255f, penCol.g / 255f, penCol.b / 255f, 0.8f);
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

                case DrawingTool.Highlight:
                {
                    float d = Math.Max(8f, HighlightSize * zoomScale);
                    Rect cursorRect = new(mouseGui.x - d * 0.5f, mouseGui.y - d * 0.5f, d, d);
                    Color32 active = ActiveHighlightColor;
                    Color prev = GUI.color;
                    GUI.color = new Color(active.r / 255f, active.g / 255f, active.b / 255f, 0.36f);
                    GUI.DrawTexture(cursorRect, _circleCursorTex!, ScaleMode.StretchToFill, true);
                    GUI.color = new Color(active.r / 255f, active.g / 255f, active.b / 255f, 0.92f);
                    GUI.DrawTexture(cursorRect, _circleRingTex!, ScaleMode.StretchToFill, true);
                    GUI.color = prev;
                    break;
                }

                case DrawingTool.Stamp:
                {
                    if (SelectedStampIndex >= 0 && SelectedStampIndex < Stamps.Count)
                    {
                        float size = Math.Max(6f, StampSize * zoomScale);
                        var stamp = Stamps[SelectedStampIndex];
                        DrawRotatedTexture(
                            new Rect(mouseGui.x - size / 2f, mouseGui.y - size / 2f, size, size),
                            stamp.CharcoalPreviewTexture,
                            StampRotation);
                    }
                    break;
                }

                case DrawingTool.Text:
                {
                    if (_isEditingText || _isDraggingTextLabel)
                        break;

                    const float h = 22f;
                    const float cap = 5f;
                    Color light = new(0.92f, 0.87f, 0.74f, 0.9f);
                    Color dark = new(0.12f, 0.11f, 0.10f, 0.95f);

                    Color prev = GUI.color;
                    GUI.color = light;
                    GUI.DrawTexture(new Rect(mouseGui.x - 1.5f, mouseGui.y - h * 0.5f - 1f, 3f, h + 2f), _whitePixelTex!);
                    GUI.DrawTexture(new Rect(mouseGui.x - cap - 1f, mouseGui.y - h * 0.5f - 1f, cap * 2f + 2f, 3f), _whitePixelTex!);
                    GUI.DrawTexture(new Rect(mouseGui.x - cap - 1f, mouseGui.y + h * 0.5f - 2f, cap * 2f + 2f, 3f), _whitePixelTex!);

                    GUI.color = dark;
                    GUI.DrawTexture(new Rect(mouseGui.x - 0.5f, mouseGui.y - h * 0.5f, 1f, h), _whitePixelTex!);
                    GUI.DrawTexture(new Rect(mouseGui.x - cap, mouseGui.y - h * 0.5f, cap * 2f, 1f), _whitePixelTex!);
                    GUI.DrawTexture(new Rect(mouseGui.x - cap, mouseGui.y + h * 0.5f - 1f, cap * 2f, 1f), _whitePixelTex!);
                    GUI.color = prev;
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

        private void EnsureTextStyles()
        {
            if (_mapTextStyle != null && _mapTextOutlineStyle != null)
                return;

            _mapTextStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = (int)BaseTextFontSize,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Overflow,
                normal = { textColor = new Color(0.11f, 0.10f, 0.09f, 0.96f) }
            };

            _mapTextOutlineStyle = new GUIStyle(_mapTextStyle)
            {
                normal = { textColor = new Color(0.86f, 0.80f, 0.69f, 0.88f) }
            };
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
                _penCursorTex = BuildTextureFromTempCanvas(32, (c) =>
                {
                    var outline = new Color32(235, 228, 210, 220);
                    var charcoalBody = new Color32(34, 33, 31, 245);
                    var charcoalMid = new Color32(58, 56, 52, 245);

                    c.DrawLine(2, 29, 26, 5, 4, outline);
                    c.DrawLine(2, 29, 25, 6, 3, charcoalBody);
                    c.DrawLine(7, 24, 24, 7, 2, charcoalMid);
                    c.DrawCircle(1, 30, 1, charcoalBody);
                });
            }

            if (_circleCursorTex == null)
            {
                _circleCursorTex = BuildTextureFromTempCanvas(64, c =>
                {
                    c.DrawCircle(31, 31, 29, new Color32(255, 255, 255, 255));
                });
            }

            if (_circleRingTex == null)
            {
                _circleRingTex = BuildTextureFromTempCanvas(64, c =>
                {
                    c.DrawCircleOutline(31, 31, 30, 2, new Color32(255, 255, 255, 255));
                });
            }
        }

        private static Texture2D BuildTextureFromTempCanvas(int size, Action<DrawingCanvas> drawAction)
        {
            var c = new DrawingCanvas(size, size);
            drawAction(c);
            c.Apply();

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontUnloadUnusedAsset
            };
            tex.SetPixels32(c.Texture.GetPixels32());
            tex.Apply(false);
            UnityEngine.Object.Destroy(c.Texture);
            return tex;
        }
    }
}
