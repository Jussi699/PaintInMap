namespace PaintInMap.Drawing
{
    public partial class DrawingManager
    {
        /// <summary>Adjust the font size of the active inline text edit</summary>
        public void AdjustEditingTextSize(float delta)
        {
            EditingFontSize = Math.Clamp(MathF.Round(EditingFontSize + delta), MinTextSize, MaxTextSize);
            TextSize = EditingFontSize;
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
    }
}
