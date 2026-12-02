namespace PaintInMap.Drawing
{
    public partial class DrawingManager
    {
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
                    EraseOverlaysAlongLine(x, y, x, y, diameter * 0.5f);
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
                    EraseOverlaysAlongLine((int)_lastCanvasPos.x, (int)_lastCanvasPos.y, x, y, diameter * 0.5f);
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

        private void EraseOverlaysAlongLine(int x0, int y0, int x1, int y1, float radius)
        {
            if (_placedStamps.Count == 0 && _textLabels.Count == 0) return;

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
    }
}
