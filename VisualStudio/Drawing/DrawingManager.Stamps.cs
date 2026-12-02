namespace PaintInMap.Drawing
{
    public partial class DrawingManager
    {
        /// <summary>Rotate the active stamp preview angle in degrees (wrapped to [0..360))</summary>
        public void RotateStamp(float deltaDegrees)
        {
            StampRotation = ((StampRotation + deltaDegrees) % 360f + 360f) % 360f;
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
    }
}
