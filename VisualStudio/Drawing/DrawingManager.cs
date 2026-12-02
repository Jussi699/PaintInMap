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
    public partial class DrawingManager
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

        /// <summary>Toggle drawing mode when clicked from the on-map UI badge</summary>
        public void ToggleDrawingModeFromUI()
        {
            if (IsDrawingMode)
                DeactivateDrawingMode();
            else
                TryActivateDrawingMode();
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

        private void DeactivateDrawingMode()
        {
            CancelTextEdit();
            _toolPanel.ResetClearConfirm();
            ResetTransientInputState(finishStroke: true);
            IsDrawingMode = false;
            SaveCurrentDrawing();
            MelonLogger.Msg("[PaintInMap] Drawing mode OFF.");
        }
    }
}
