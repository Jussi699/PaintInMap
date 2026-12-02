namespace PaintInMap.Drawing
{
    public partial class DrawingManager
    {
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
