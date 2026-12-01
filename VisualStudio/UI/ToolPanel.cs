namespace PaintInMap.UI
{
    /// <summary>
    /// Compact tool panel displayed on the left-middle of the screen in drawing mode,
    /// plus a small status badge at bottom-left whenever the map is open.
    /// </summary>
    public class ToolPanel
    {
        private readonly DrawingManager _manager;

        private const float PanelWidth = 196f;
        private const float Padding = 10f;
        private const float ToolBtnHeight = 24f;
        private const float ToolBtnGap = 4f;
        private const float ColorSwatchesRowHeight = 24f;
        private const float TileSize = 50f;
        private const float TileGap = 6f;
        private const int GridCols = 3;
        private const int GridRows = 3;
        private const int StampsPerPage = GridCols * GridRows;
        private const float ClearConfirmTimeoutSeconds = 3.0f;

        private int _currentPage;
        private int _textViewStart;
        private float _clearConfirmUntilRealtime = -10f;
        private Rect _panelRect;
        private Rect _badgeRect;
        private Rect _textPopupRect;
        private Rect _clearBtnRect;
        private bool _stylesInitialized;

        private Texture2D? _penIconTex;
        private Texture2D? _markerIconTex;
        private Texture2D? _eraserIconTex;
        private Texture2D? _textIconTex;
        private Texture2D? _caretTex;
        private Texture2D? _swatchBorderTex;
        private Texture2D? _lockIconTex;
        private Texture2D[]? _penSwatchTextures;
        private Texture2D[]? _swatchTextures;

        private GUIStyle? _panelStyle;
        private GUIStyle? _headerStyle;
        private GUIStyle? _toolBtnStyle;
        private GUIStyle? _toolBtnActiveStyle;
        private GUIStyle? _tileStyle;
        private GUIStyle? _tileActiveStyle;
        private GUIStyle? _labelStyle;
        private GUIStyle? _smallBtnStyle;
        private GUIStyle? _dangerBtnStyle;
        private GUIStyle? _dangerConfirmStyle;
        private GUIStyle? _tooltipStyle;
        private GUIStyle? _badgeLabelStyle;
        private GUIStyle? _textFieldStyle;
        private GUIStyle? _textPlaceholderStyle;
        private GUIStyle? _textBoxBorderStyle;
        private GUIStyle? _textBoxBgStyle;
        private GUIStyle? _popupHeaderStyle;

        private Texture2D? _bgPanel;
        private Texture2D? _bgBtn;
        private Texture2D? _bgBtnHover;
        private Texture2D? _bgBtnActive;
        private Texture2D? _bgDanger;

        /// <summary>Constructor</summary>
        public ToolPanel(DrawingManager manager)
        {
            _manager = manager;
        }

        /// <summary>True if the mouse cursor is currently over the drawing tool panel</summary>
        public bool IsMouseOverPanel()
        {
            if (!_manager.IsDrawingMode) return false;
            Vector2 mouseGuiPos = _manager.GetMouseGuiPosition();
            Rect padded = new(_panelRect.x - 4f, _panelRect.y - 4f, _panelRect.width + 8f, _panelRect.height + 8f);
            return padded.Contains(mouseGuiPos);
        }

        /// <summary>True if the mouse cursor is over any mod UI (tool panel, status badge, or text popup)</summary>
        public bool IsMouseOverAnyUI()
        {
            Vector2 mouseGuiPos = _manager.GetMouseGuiPosition();
            if (_badgeRect.width > 0f && _badgeRect.Contains(mouseGuiPos))
                return true;

            if (_manager.IsEditingText && _textPopupRect.width > 0f)
            {
                Rect paddedPopup = new(_textPopupRect.x - 4f, _textPopupRect.y - 4f, _textPopupRect.width + 8f, _textPopupRect.height + 8f);
                if (paddedPopup.Contains(mouseGuiPos))
                    return true;
            }

            return IsMouseOverPanel();
        }

        /// <summary>Draw the small status badge at bottom-left while the map is open</summary>
        public void DrawStatusBadge(bool isDrawingMode, string statusText)
        {
            EnsureInitialized();

            float badgeW = 290f;
            float badgeH = 32f;
            float bx = 18f;
            float by = Screen.height - badgeH - 18f;
            _badgeRect = new Rect(bx, by, badgeW, badgeH);

            GUI.Box(_badgeRect, string.Empty, _panelStyle!);

            float btnW = 84f;
            GUI.Label(
                new Rect(bx + 8f, by + 2f, badgeW - btnW - 18f, badgeH - 4f),
                statusText,
                _badgeLabelStyle!);

            string btnText = isDrawingMode ? "Done" : "Draw";
            if (GUI.Button(
                new Rect(bx + badgeW - btnW - 6f, by + 4f, btnW, badgeH - 8f),
                btnText,
                isDrawingMode ? _toolBtnActiveStyle! : _smallBtnStyle!))
            {
                _manager.ToggleDrawingModeFromUI();
            }
        }

        /// <summary>Hide badge and popup rect tracking when map is closed</summary>
        public void ClearBadgeRect()
        {
            _badgeRect = Rect.zero;
            _textPopupRect = Rect.zero;
            _clearBtnRect = Rect.zero;
            _textViewStart = 0;
            ResetClearConfirm();
        }

        /// <summary>Reset any pending two-step Clear confirmation</summary>
        public void ResetClearConfirm()
        {
            _clearConfirmUntilRealtime = -10f;
        }

        /// <summary>Clear popup rect when text editing closes</summary>
        public void ClearTextPopupRect()
        {
            _textPopupRect = Rect.zero;
            _textViewStart = 0;
        }

        /// <summary>Render the tool panel on the left-middle of the screen using Unity IMGUI</summary>
        public void Draw()
        {
            EnsureInitialized();

            bool canClear = _manager.CanClear;
            bool isClearArmed = canClear && Time.realtimeSinceStartup < _clearConfirmUntilRealtime;
            if (isClearArmed)
            {
                Event? ev = Event.current;
                if (ev != null && ev.type == EventType.MouseDown && !_clearBtnRect.Contains(ev.mousePosition))
                {
                    ResetClearConfirm();
                    isClearArmed = false;
                }
            }

            float panelHeight = CalculatePanelHeight();
            float panelX = 18f;
            float panelY = (Screen.height - panelHeight) / 2f;
            _panelRect = new Rect(panelX, panelY, PanelWidth, panelHeight);

            GUI.Box(_panelRect, string.Empty, _panelStyle!);

            float x = panelX + Padding;
            float w = PanelWidth - Padding * 2f;
            float y = panelY + Padding;

            // 1. Header
            GUI.Label(new Rect(x, y, w, 20f), "Paint in Map", _headerStyle!);
            y += 24f;

            // 2. Slider ABOVE the Pen/Eraser buttons
            y = DrawActiveToolSlider(x, y, w);

            // 3. Pen, Marker, Eraser & Text buttons stacked vertically above the 3x3 icon square
            DrawToolButton(new Rect(x, y, w, ToolBtnHeight), " Pen", _penIconTex, DrawingTool.Brush);
            y += ToolBtnHeight + ToolBtnGap;

            DrawToolButton(new Rect(x, y, w, ToolBtnHeight), " Marker", _markerIconTex, DrawingTool.Highlight);
            y += ToolBtnHeight + ToolBtnGap;

            DrawToolButton(new Rect(x, y, w, ToolBtnHeight), " Eraser", _eraserIconTex, DrawingTool.Eraser);
            y += ToolBtnHeight + ToolBtnGap;

            DrawToolButton(new Rect(x, y, w, ToolBtnHeight), " Text", _textIconTex, DrawingTool.Text);
            y += ToolBtnHeight + 8f;

            // 4. 3x3 square stamp grid
            string? hoveredStampName = DrawStampGrid(x, y, w);
            y += GridRows * TileSize + (GridRows - 1) * TileGap + 6f;

            // 5. Left / Right pagination
            int totalPages = Math.Max(1, Mathf.CeilToInt((float)_manager.Stamps.Count / StampsPerPage));
            _currentPage = Mathf.Clamp(_currentPage, 0, totalPages - 1);

            float navBtnW = 42f;
            float navH = 22f;

            GUI.enabled = _currentPage > 0;
            if (GUI.Button(new Rect(x, y, navBtnW, navH), "<", _smallBtnStyle!))
                _currentPage--;

            GUI.enabled = true;
            GUI.Label(
                new Rect(x + navBtnW, y, w - navBtnW * 2f, navH),
                $"{_currentPage + 1} / {totalPages}",
                _labelStyle!);

            GUI.enabled = _currentPage < totalPages - 1;
            if (GUI.Button(new Rect(x + w - navBtnW, y, navBtnW, navH), ">", _smallBtnStyle!))
                _currentPage++;
            GUI.enabled = true;

            y += navH + 8f;

            // 6. Undo + Clear row (two-step confirmation: Clear -> Sure?)
            float halfBtnW = (w - 6f) / 2f;
            float utilBtnH = 24f;
            GUI.enabled = _manager.CanUndo;
            if (GUI.Button(new Rect(x, y, halfBtnW, utilBtnH), "Undo", _smallBtnStyle!))
            {
                ResetClearConfirm();
                _manager.Undo();
            }
            GUI.enabled = true;

            _clearBtnRect = new Rect(x + halfBtnW + 6f, y, halfBtnW, utilBtnH);
            GUI.enabled = canClear;
            string clearLabel = isClearArmed ? "Sure?" : "Clear";
            GUIStyle clearStyle = isClearArmed ? _dangerConfirmStyle! : _dangerBtnStyle!;
            if (GUI.Button(_clearBtnRect, clearLabel, clearStyle))
            {
                if (isClearArmed)
                {
                    ResetClearConfirm();
                    _manager.ClearCanvas();
                }
                else
                {
                    _clearConfirmUntilRealtime = Time.realtimeSinceStartup + ClearConfirmTimeoutSeconds;
                }
            }
            GUI.enabled = true;

            // 7. Tooltip for hovered stamp tile (shown to the RIGHT of the left-side panel)
            if (!string.IsNullOrEmpty(hoveredStampName))
            {
                Vector2 mouseGui = _manager.GetMouseGuiPosition();
                Rect tipRect = new(panelX + PanelWidth + 8f, mouseGui.y - 12f, 130f, 24f);
                GUI.Box(tipRect, hoveredStampName, _tooltipStyle!);
            }
        }

        /// <summary>
        /// Draw the inline popup for creating or editing a text label on the map.
        /// Uses a pure-C# IMGUI input field to avoid stripped UnityEngine.TextEditor methods in IL2CPP.
        /// </summary>
        public void DrawTextInputPopup(Vector2 anchorScreenPos, bool isEditingExisting)
        {
            EnsureInitialized();

            if (HandleTextInputKeyEvent())
                return;

            const float popupW = 286f;
            const float popupH = 98f;
            const float pad = 10f;

            float px = Math.Clamp(anchorScreenPos.x - popupW * 0.5f, 12f, Math.Max(12f, Screen.width - popupW - 12f));
            float py = anchorScreenPos.y + 18f;
            if (py + popupH > Screen.height - 12f)
                py = Math.Max(12f, anchorScreenPos.y - popupH - 18f);

            _textPopupRect = new Rect(px, py, popupW, popupH);
            GUI.Box(_textPopupRect, string.Empty, _panelStyle!);

            float innerX = px + pad;
            float innerW = popupW - pad * 2f;
            float y = py + 8f;

            // Header row + small close button
            GUI.Label(
                new Rect(innerX, y, innerW - 24f, 18f),
                isEditingExisting ? "Edit Map Label" : "Add Map Label",
                _popupHeaderStyle!);

            if (GUI.Button(new Rect(px + popupW - pad - 22f, y, 22f, 18f), "X", _smallBtnStyle!))
            {
                _manager.CancelTextEdit();
                return;
            }
            y += 22f;

            // Custom IL2CPP-safe text input box
            DrawCustomTextInput(new Rect(innerX, y, innerW, 26f));
            y += 32f;

            // Bottom row: size controls on left, action buttons on right
            float curX = innerX;
            if (GUI.Button(new Rect(curX, y, 24f, 24f), "-", _smallBtnStyle!))
                _manager.AdjustEditingTextSize(-2f);
            curX += 26f;

            GUI.Label(new Rect(curX, y, 52f, 24f), $"Size: {(int)_manager.EditingFontSize}", _labelStyle!);
            curX += 54f;

            if (GUI.Button(new Rect(curX, y, 24f, 24f), "+", _smallBtnStyle!))
                _manager.AdjustEditingTextSize(2f);

            float rightX = px + popupW - pad;
            if (GUI.Button(new Rect(rightX - 54f, y, 54f, 24f), isEditingExisting ? "Save" : "OK", _toolBtnActiveStyle!))
            {
                _manager.CommitTextEdit();
                return;
            }
            rightX -= 58f;

            if (isEditingExisting)
            {
                if (GUI.Button(new Rect(rightX - 46f, y, 46f, 24f), "Del", _dangerBtnStyle!))
                    _manager.DeleteEditingTextLabel();
            }
            else
            {
                if (GUI.Button(new Rect(rightX - 58f, y, 58f, 24f), "Cancel", _smallBtnStyle!))
                    _manager.CancelTextEdit();
            }
        }

        private bool HandleTextInputKeyEvent()
        {
            Event? ev = Event.current;
            if (ev == null || ev.type != EventType.KeyDown)
                return false;

            if (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter)
            {
                _manager.CommitTextEdit();
                ev.Use();
                return true;
            }

            if (ev.keyCode == KeyCode.Escape)
            {
                _manager.CancelTextEdit(blockEscapeBriefly: true);
                ev.Use();
                return true;
            }

            string text = _manager.EditingText ?? string.Empty;
            int caret = Math.Clamp(_manager.EditingCaretPos, 0, text.Length);

            switch (ev.keyCode)
            {
                case KeyCode.Backspace:
                    if (caret > 0)
                    {
                        _manager.EditingText = text.Remove(caret - 1, 1);
                        _manager.EditingCaretPos = caret - 1;
                    }
                    ev.Use();
                    return false;

                case KeyCode.Delete:
                    if (caret < text.Length)
                    {
                        _manager.EditingText = text.Remove(caret, 1);
                        _manager.EditingCaretPos = caret;
                    }
                    ev.Use();
                    return false;

                case KeyCode.LeftArrow:
                    _manager.EditingCaretPos = Math.Max(0, caret - 1);
                    ev.Use();
                    return false;

                case KeyCode.RightArrow:
                    _manager.EditingCaretPos = Math.Min(text.Length, caret + 1);
                    ev.Use();
                    return false;

                case KeyCode.Home:
                    _manager.EditingCaretPos = 0;
                    ev.Use();
                    return false;

                case KeyCode.End:
                    _manager.EditingCaretPos = text.Length;
                    ev.Use();
                    return false;
            }

            if ((ev.control || ev.command) && ev.keyCode == KeyCode.V)
            {
                string pasted = string.Empty;
                try { pasted = GUIUtility.systemCopyBuffer ?? string.Empty; } catch { }
                pasted = pasted.Replace("\r", string.Empty).Replace("\n", " ").Replace("\t", " ");
                if (pasted.Length > 0 && text.Length < DrawingManager.MaxTextLabelLength)
                {
                    int room = DrawingManager.MaxTextLabelLength - text.Length;
                    if (pasted.Length > room)
                        pasted = pasted.Substring(0, room);

                    _manager.EditingText = text.Insert(caret, pasted);
                    _manager.EditingCaretPos = caret + pasted.Length;
                }
                ev.Use();
                return false;
            }

            if (!ev.control && !ev.alt)
            {
                char ch = ev.character;
                if (ch != '\0' && !char.IsControl(ch) && ch != '\r' && ch != '\n' && ch != '\t')
                {
                    if (text.Length < DrawingManager.MaxTextLabelLength)
                    {
                        _manager.EditingText = text.Insert(caret, ch.ToString());
                        _manager.EditingCaretPos = caret + 1;
                    }
                    ev.Use();
                    return false;
                }
            }

            if (ev.keyCode != KeyCode.None)
                ev.Use();

            return false;
        }

        private void DrawCustomTextInput(Rect fieldRect)
        {
            GUI.Box(fieldRect, string.Empty, _textBoxBorderStyle!);
            Rect innerBox = new(fieldRect.x + 1f, fieldRect.y + 1f, fieldRect.width - 2f, fieldRect.height - 2f);
            GUI.Box(innerBox, string.Empty, _textBoxBgStyle!);

            const float leftPad = 6f;
            float contentX = innerBox.x + leftPad;
            float contentW = Math.Max(10f, innerBox.width - leftPad * 2f);

            string text = _manager.EditingText ?? string.Empty;
            int caret = Math.Clamp(_manager.EditingCaretPos, 0, text.Length);
            _manager.EditingCaretPos = caret;

            if (caret < _textViewStart)
                _textViewStart = caret;

            _textViewStart = Math.Clamp(_textViewStart, 0, text.Length);
            while (_textViewStart < caret && MeasureTextWidth(text.Substring(_textViewStart, caret - _textViewStart)) > contentW - 4f)
                _textViewStart++;

            // Trim displayed tail so text never overflows right edge of input box
            string visible = text.Substring(_textViewStart);
            while (visible.Length > 0 && MeasureTextWidth(visible) > contentW)
                visible = visible.Substring(0, visible.Length - 1);

            // Allow clicking inside the field to move the caret
            Event? ev = Event.current;
            if (ev != null && ev.type == EventType.MouseDown && ev.button == 0 && innerBox.Contains(ev.mousePosition))
            {
                float clickRelX = Math.Max(0f, ev.mousePosition.x - contentX);
                int bestOffset = 0;
                float bestDist = float.MaxValue;
                for (int i = 0; i <= visible.Length; i++)
                {
                    float dist = Math.Abs(clickRelX - MeasureTextWidth(visible.Substring(0, i)));
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        bestOffset = i;
                    }
                }
                _manager.EditingCaretPos = Math.Clamp(_textViewStart + bestOffset, 0, text.Length);
                ev.Use();
            }

            Rect textRect = new(contentX, innerBox.y, contentW, innerBox.height);
            if (text.Length == 0)
            {
                GUI.Label(textRect, "Type map label...", _textPlaceholderStyle!);
            }
            else
            {
                GUI.Label(textRect, visible, _textFieldStyle!);
            }

            // Draw blinking caret
            if (Time.realtimeSinceStartup % 1f < 0.55f)
            {
                int caretInVisible = Math.Clamp(caret - _textViewStart, 0, visible.Length);
                float caretOffsetX = MeasureTextWidth(visible.Substring(0, caretInVisible));
                float caretX = Math.Clamp(contentX + caretOffsetX, contentX, contentX + contentW - 2f);
                GUI.DrawTexture(new Rect(caretX, innerBox.y + 4f, 1.5f, innerBox.height - 8f), _caretTex!);
            }
        }

        private float MeasureTextWidth(string sample)
        {
            if (string.IsNullOrEmpty(sample)) return 0f;
            float withMarker = _textFieldStyle!.CalcSize(new GUIContent(sample + "|")).x;
            float markerOnly = _textFieldStyle!.CalcSize(new GUIContent("|")).x;
            return Math.Max(0f, withMarker - markerOnly);
        }

        private void DrawToolButton(Rect rect, string label, Texture2D? icon, DrawingTool tool)
        {
            bool active = _manager.CurrentTool == tool;
            if (GUI.Button(rect, new GUIContent(label, icon, string.Empty), active ? _toolBtnActiveStyle! : _toolBtnStyle!))
                _manager.SelectTool(tool);
        }

        private float DrawActiveToolSlider(float x, float y, float w)
        {
            switch (_manager.CurrentTool)
            {
                case DrawingTool.Eraser:
                    GUI.Label(new Rect(x, y, w, 18f), $"Eraser Size: {(int)_manager.EraserSize}", _labelStyle!);
                    y += 18f;
                    _manager.EraserSize = Mathf.Round(GUI.HorizontalSlider(new Rect(x, y, w, 16f), _manager.EraserSize, 1f, 50f));
                    return y + 22f;

                case DrawingTool.Brush:
                {
                    bool colorsUnlocked = _manager.CanSelectPenColors;
                    string penLabel = colorsUnlocked
                        ? $"Pen Size: {(int)_manager.BrushSize}"
                        : $"Pen Size: {(int)_manager.BrushSize} (Locked)";
                    GUI.Label(new Rect(x, y, w, 18f), penLabel, _labelStyle!);
                    y += 18f;
                    _manager.BrushSize = Mathf.Round(GUI.HorizontalSlider(new Rect(x, y, w, 16f), _manager.BrushSize, 1f, 15f));
                    y += 22f;
                    DrawColorSwatches(
                        x, y, w,
                        _penSwatchTextures,
                        _manager.EffectivePenColorIndex,
                        lockNonFirstSwatches: !colorsUnlocked,
                        _manager.SelectPenColor);
                    return y + ColorSwatchesRowHeight;
                }

                case DrawingTool.Highlight:
                    GUI.Label(new Rect(x, y, w, 18f), $"Marker Size: {(int)_manager.HighlightSize}", _labelStyle!);
                    y += 18f;
                    _manager.HighlightSize = Mathf.Round(GUI.HorizontalSlider(new Rect(x, y, w, 16f), _manager.HighlightSize, DrawingManager.MinHighlightSize, DrawingManager.MaxHighlightSize));
                    y += 22f;
                    DrawColorSwatches(
                        x, y, w,
                        _swatchTextures,
                        _manager.SelectedHighlightColorIndex,
                        lockNonFirstSwatches: false,
                        index => _manager.SelectedHighlightColorIndex = index);
                    return y + ColorSwatchesRowHeight;

                case DrawingTool.Stamp:
                    GUI.Label(new Rect(x, y, w - 28f, 18f), $"Icon: {(int)_manager.StampSize} | {(int)_manager.StampRotation}°", _labelStyle!);
                    if (GUI.Button(new Rect(x + w - 24f, y, 24f, 17f), "R", _smallBtnStyle!))
                        _manager.RotateStamp(45f);
                    y += 18f;
                    _manager.StampSize = Mathf.Round(GUI.HorizontalSlider(new Rect(x, y, w, 16f), _manager.StampSize, 10f, 64f));
                    return y + 22f;

                case DrawingTool.Text:
                    GUI.Label(new Rect(x, y, w, 18f), $"Text Size: {(int)_manager.TextSize}", _labelStyle!);
                    y += 18f;
                    _manager.TextSize = Mathf.Round(GUI.HorizontalSlider(new Rect(x, y, w, 16f), _manager.TextSize, DrawingManager.MinTextSize, DrawingManager.MaxTextSize));
                    return y + 22f;

                default:
                    return y;
            }
        }

        private string? DrawStampGrid(float x, float y, float w)
        {
            var stamps = _manager.Stamps;
            int totalPages = Math.Max(1, Mathf.CeilToInt((float)stamps.Count / StampsPerPage));
            _currentPage = Mathf.Clamp(_currentPage, 0, totalPages - 1);

            float gridWidth = GridCols * TileSize + (GridCols - 1) * TileGap;
            float gridStartX = x + (w - gridWidth) / 2f;
            int startIdx = _currentPage * StampsPerPage;

            Vector2 mouseGui = _manager.GetMouseGuiPosition();
            string? hoveredName = null;

            for (int row = 0; row < GridRows; row++)
            {
                for (int col = 0; col < GridCols; col++)
                {
                    int idx = startIdx + row * GridCols + col;
                    float tx = gridStartX + col * (TileSize + TileGap);
                    float ty = y + row * (TileSize + TileGap);
                    Rect tileRect = new(tx, ty, TileSize, TileSize);

                    if (idx >= stamps.Count)
                    {
                        GUI.Box(tileRect, string.Empty, _tileStyle!);
                        continue;
                    }

                    var stamp = stamps[idx];
                    bool isSelected = _manager.CurrentTool == DrawingTool.Stamp && _manager.SelectedStampIndex == idx;

                    if (GUI.Button(tileRect, string.Empty, isSelected ? _tileActiveStyle! : _tileStyle!))
                        _manager.SelectTool(DrawingTool.Stamp, idx);

                    Rect iconRect = new(tx + 7f, ty + 7f, TileSize - 14f, TileSize - 14f);
                    GUI.DrawTexture(iconRect, stamp.PreviewTexture, ScaleMode.ScaleToFit, true);

                    if (tileRect.Contains(mouseGui))
                        hoveredName = stamp.Name;
                }
            }

            return hoveredName;
        }

        private void DrawColorSwatches(
            float x, float y, float w,
            Texture2D[]? textures,
            int selectedIndex,
            bool lockNonFirstSwatches,
            Action<int> onSelect)
        {
            if (textures == null || textures.Length == 0) return;

            int count = textures.Length;
            const float gap = 4f;
            float swatchW = (w - gap * (count - 1)) / count;
            const float swatchH = 18f;

            for (int i = 0; i < count; i++)
            {
                Rect rect = new(x + i * (swatchW + gap), y, swatchW, swatchH);
                bool locked = lockNonFirstSwatches && i > 0;
                bool selected = !locked && selectedIndex == i;

                if (selected)
                    GUI.DrawTexture(new Rect(rect.x - 1.5f, rect.y - 1.5f, rect.width + 3f, rect.height + 3f), _swatchBorderTex!);

                if (GUI.Button(rect, string.Empty, _smallBtnStyle!))
                    onSelect(i);

                Color prev = GUI.color;
                if (locked)
                    GUI.color = new Color(1f, 1f, 1f, 0.28f);

                GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f), textures[i], ScaleMode.StretchToFill, true);
                GUI.color = prev;

                if (locked && _lockIconTex != null)
                {
                    const float iconSize = 12f;
                    Rect iconRect = new(
                        rect.x + (rect.width - iconSize) * 0.5f,
                        rect.y + (rect.height - iconSize) * 0.5f,
                        iconSize, iconSize);
                    GUI.DrawTexture(iconRect, _lockIconTex, ScaleMode.ScaleToFit, true);
                }
            }
        }

        private float CalculatePanelHeight()
        {
            float h = Padding;
            h += 24f; // Header
            h += 40f; // Slider row
            if (_manager.CurrentTool == DrawingTool.Brush || _manager.CurrentTool == DrawingTool.Highlight)
                h += ColorSwatchesRowHeight;
            h += ToolBtnHeight * 4f + ToolBtnGap * 3f + 8f; // Stacked Pen, Marker, Eraser, Text buttons
            h += GridRows * TileSize + (GridRows - 1) * TileGap + 6f; // 3x3 square
            h += 30f; // Pagination
            h += 24f; // Undo & Clear
            h += Padding;
            return h;
        }

        private void EnsureInitialized()
        {
            if (_stylesInitialized) return;

            _bgPanel = MakeSolidTex(new Color32(18, 19, 21, 232));
            _bgBtn = MakeSolidTex(new Color32(42, 44, 48, 230));
            _bgBtnHover = MakeSolidTex(new Color32(62, 78, 96, 240));
            _bgBtnActive = MakeSolidTex(new Color32(55, 95, 130, 245));
            _bgDanger = MakeSolidTex(new Color32(120, 42, 42, 230));

            _penIconTex = CreatePenButtonIcon();
            _markerIconTex = CreateMarkerButtonIcon();
            _eraserIconTex = CreateEraserButtonIcon();
            _textIconTex = CreateTextButtonIcon();
            _caretTex = MakeSolidTex(new Color32(235, 228, 210, 245));
            _swatchBorderTex = MakeSolidTex(new Color32(240, 226, 178, 255));
            _lockIconTex = CreateLockButtonIcon();
            _penSwatchTextures = CreateSwatchTextures(DrawingManager.PenPalette, 245);
            // Show vivid swatch in UI even though marker strokes draw semi-transparent on map
            _swatchTextures = CreateSwatchTextures(DrawingManager.HighlightPalette, 225);

            _panelStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = _bgPanel }
            };

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.92f, 0.87f, 0.74f) }
            };

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.84f, 0.84f, 0.84f) }
            };

            _badgeLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = new Color(0.90f, 0.87f, 0.78f) }
            };

            _toolBtnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(4, 4, 2, 2),
                normal = { background = _bgBtn, textColor = Color.white },
                hover = { background = _bgBtnHover, textColor = Color.white },
                active = { background = _bgBtnActive, textColor = Color.white }
            };

            _toolBtnActiveStyle = new GUIStyle(_toolBtnStyle)
            {
                fontStyle = FontStyle.Bold,
                normal = { background = _bgBtnActive, textColor = Color.white }
            };

            _tileStyle = new GUIStyle(GUI.skin.button)
            {
                normal = { background = _bgBtn },
                hover = { background = _bgBtnHover },
                active = { background = _bgBtnActive }
            };

            _tileActiveStyle = new GUIStyle(_tileStyle)
            {
                normal = { background = _bgBtnActive }
            };

            _smallBtnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter,
                normal = { background = _bgBtn, textColor = Color.white },
                hover = { background = _bgBtnHover, textColor = Color.white },
                active = { background = _bgBtnActive, textColor = Color.white }
            };

            _dangerBtnStyle = new GUIStyle(_smallBtnStyle)
            {
                normal = { background = _bgDanger, textColor = Color.white },
                hover = { background = MakeSolidTex(new Color32(155, 55, 55, 240)), textColor = Color.white }
            };

            _dangerConfirmStyle = new GUIStyle(_dangerBtnStyle)
            {
                fontStyle = FontStyle.Bold,
                normal = { background = MakeSolidTex(new Color32(180, 48, 48, 245)), textColor = Color.white },
                hover = { background = MakeSolidTex(new Color32(205, 62, 62, 255)), textColor = Color.white }
            };

            _tooltipStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter,
                normal = { background = _bgPanel, textColor = new Color(0.95f, 0.91f, 0.78f) }
            };

            _popupHeaderStyle = new GUIStyle(_headerStyle)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft
            };

            _textBoxBorderStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = MakeSolidTex(new Color32(72, 114, 152, 240)) }
            };

            _textBoxBgStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = MakeSolidTex(new Color32(26, 28, 32, 248)) }
            };

            _textFieldStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0),
                normal = { textColor = Color.white }
            };

            _textPlaceholderStyle = new GUIStyle(_textFieldStyle)
            {
                normal = { textColor = new Color(0.58f, 0.58f, 0.60f, 0.85f) }
            };

            _stylesInitialized = true;
        }

        private static Texture2D MakeSolidTex(Color32 col)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.DontUnloadUnusedAsset
            };
            tex.SetPixels32(new[] { col, col, col, col });
            tex.Apply(false);
            return tex;
        }

        private static Texture2D CreateToolButtonIcon(Action<DrawingCanvas, Color32> drawShape)
        {
            var c = new DrawingCanvas(18, 18);
            var light = new Color32(235, 228, 210, 255);
            drawShape(c, light);
            c.Apply();
            var tex = new Texture2D(18, 18, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontUnloadUnusedAsset
            };
            tex.SetPixels32(c.Texture.GetPixels32());
            tex.Apply(false);
            UnityEngine.Object.Destroy(c.Texture);
            return tex;
        }

        private static Texture2D CreatePenButtonIcon()
        {
            return CreateToolButtonIcon((c, light) =>
            {
                c.DrawLine(3, 15, 14, 4, 1, light);
                c.DrawLine(2, 16, 5, 15, 1, light);
            });
        }

        private static Texture2D CreateMarkerButtonIcon()
        {
            return CreateToolButtonIcon((c, light) =>
            {
                c.DrawLine(4, 13, 13, 4, 3, light);
                c.DrawLine(2, 15, 5, 15, 2, light);
            });
        }

        private static Texture2D CreateEraserButtonIcon()
        {
            return CreateToolButtonIcon((c, light) =>
            {
                c.DrawRect(3, 5, 12, 8, 1, light);
                c.FillRect(4, 6, 5, 6, light);
            });
        }

        private static Texture2D[] CreateSwatchTextures(Color32[] palette, byte alpha)
        {
            var textures = new Texture2D[palette.Length];
            for (int i = 0; i < palette.Length; i++)
            {
                Color32 c = palette[i];
                textures[i] = MakeSolidTex(new Color32(c.r, c.g, c.b, alpha));
            }
            return textures;
        }

        private static Texture2D CreateTextButtonIcon()
        {
            return CreateToolButtonIcon((c, light) =>
            {
                c.DrawLine(4, 4, 13, 4, 2, light);
                c.DrawLine(8, 4, 8, 14, 2, light);
                c.DrawLine(6, 14, 11, 14, 1, light);
            });
        }

        private static Texture2D CreateLockButtonIcon()
        {
            return CreateToolButtonIcon((c, light) =>
            {
                c.DrawLine(6, 3, 11, 3, 1, light);
                c.DrawLine(6, 3, 6, 8, 1, light);
                c.DrawLine(11, 3, 11, 8, 1, light);
                c.FillRect(4, 8, 10, 7, light);
            });
        }
    }
}
