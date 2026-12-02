namespace PaintInMap.Drawing
{
    public partial class DrawingManager
    {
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
    }
}
