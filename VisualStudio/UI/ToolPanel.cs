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
        private const float TileSize = 50f;
        private const float TileGap = 6f;
        private const int GridCols = 3;
        private const int GridRows = 3;
        private const int StampsPerPage = GridCols * GridRows;

        private int _currentPage;
        private Rect _panelRect;
        private Rect _badgeRect;
        private bool _stylesInitialized;

        private Texture2D? _penIconTex;
        private Texture2D? _eraserIconTex;

        private GUIStyle? _panelStyle;
        private GUIStyle? _headerStyle;
        private GUIStyle? _toolBtnStyle;
        private GUIStyle? _toolBtnActiveStyle;
        private GUIStyle? _tileStyle;
        private GUIStyle? _tileActiveStyle;
        private GUIStyle? _labelStyle;
        private GUIStyle? _smallBtnStyle;
        private GUIStyle? _dangerBtnStyle;
        private GUIStyle? _tooltipStyle;
        private GUIStyle? _badgeLabelStyle;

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

        /// <summary>True if the mouse cursor is over any mod UI (tool panel or status badge)</summary>
        public bool IsMouseOverAnyUI()
        {
            Vector2 mouseGuiPos = _manager.GetMouseGuiPosition();
            if (_badgeRect.width > 0f && _badgeRect.Contains(mouseGuiPos))
                return true;

            return IsMouseOverPanel();
        }

        /// <summary>Draw the small status badge at bottom-left while the map is open</summary>
        public void DrawStatusBadge(bool isDrawingMode, bool hasCharcoal, string hotkeyText)
        {
            EnsureInitialized();

            float badgeW = 290f;
            float badgeH = 32f;
            float bx = 18f;
            float by = Screen.height - badgeH - 18f;
            _badgeRect = new Rect(bx, by, badgeW, badgeH);

            GUI.Box(_badgeRect, string.Empty, _panelStyle!);

            string statusText = isDrawingMode
                ? $"Drawing: ON ({hotkeyText})"
                : hasCharcoal
                    ? $"Paint: [{hotkeyText}] | Charcoal: OK"
                    : $"Paint: [{hotkeyText}] | No Charcoal";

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

        /// <summary>Hide badge rect tracking when map is closed</summary>
        public void ClearBadgeRect()
        {
            _badgeRect = Rect.zero;
        }

        /// <summary>Render the tool panel on the left-middle of the screen using Unity IMGUI</summary>
        public void Draw()
        {
            EnsureInitialized();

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

            // 3. Pen (Freehand) & Eraser buttons right above the 3x3 icon square
            float halfBtnW = (w - 6f) / 2f;
            float toolBtnH = 30f;

            bool isBrush = _manager.CurrentTool == DrawingTool.Brush;
            if (GUI.Button(
                new Rect(x, y, halfBtnW, toolBtnH),
                new GUIContent(" Pen", _penIconTex, string.Empty),
                isBrush ? _toolBtnActiveStyle! : _toolBtnStyle!))
            {
                _manager.CurrentTool = DrawingTool.Brush;
                _manager.SelectedStampIndex = -1;
            }

            bool isEraser = _manager.CurrentTool == DrawingTool.Eraser;
            if (GUI.Button(
                new Rect(x + halfBtnW + 6f, y, halfBtnW, toolBtnH),
                new GUIContent(" Eraser", _eraserIconTex, string.Empty),
                isEraser ? _toolBtnActiveStyle! : _toolBtnStyle!))
            {
                _manager.CurrentTool = DrawingTool.Eraser;
                _manager.SelectedStampIndex = -1;
            }
            y += toolBtnH + 8f;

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

            // 6. Undo + Clear row
            float utilBtnH = 24f;
            GUI.enabled = _manager.CanUndo;
            if (GUI.Button(new Rect(x, y, halfBtnW, utilBtnH), "Undo", _smallBtnStyle!))
                _manager.Undo();
            GUI.enabled = true;

            if (GUI.Button(new Rect(x + halfBtnW + 6f, y, halfBtnW, utilBtnH), "Clear", _dangerBtnStyle!))
                _manager.ClearCanvas();

            // 7. Tooltip for hovered stamp tile (shown to the RIGHT of the left-side panel)
            if (!string.IsNullOrEmpty(hoveredStampName))
            {
                Vector2 mouseGui = _manager.GetMouseGuiPosition();
                Rect tipRect = new(panelX + PanelWidth + 8f, mouseGui.y - 12f, 130f, 24f);
                GUI.Box(tipRect, hoveredStampName, _tooltipStyle!);
            }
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
                    GUI.Label(new Rect(x, y, w, 18f), $"Pen Size: {(int)_manager.BrushSize}", _labelStyle!);
                    y += 18f;
                    _manager.BrushSize = Mathf.Round(GUI.HorizontalSlider(new Rect(x, y, w, 16f), _manager.BrushSize, 1f, 15f));
                    return y + 22f;

                case DrawingTool.Stamp:
                    GUI.Label(new Rect(x, y, w, 18f), $"Icon Size: {(int)_manager.StampSize}", _labelStyle!);
                    y += 18f;
                    _manager.StampSize = Mathf.Round(GUI.HorizontalSlider(new Rect(x, y, w, 16f), _manager.StampSize, 10f, 64f));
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
                    {
                        _manager.SelectedStampIndex = idx;
                        _manager.CurrentTool = DrawingTool.Stamp;
                    }

                    Rect iconRect = new(tx + 7f, ty + 7f, TileSize - 14f, TileSize - 14f);
                    GUI.DrawTexture(iconRect, stamp.PreviewTexture, ScaleMode.ScaleToFit, true);

                    if (tileRect.Contains(mouseGui))
                        hoveredName = stamp.Name;
                }
            }

            return hoveredName;
        }

        private float CalculatePanelHeight()
        {
            float h = Padding;
            h += 24f; // Header
            h += 40f; // Slider row
            h += 38f; // Pen & Eraser buttons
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
            _eraserIconTex = CreateEraserButtonIcon();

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

            _tooltipStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter,
                normal = { background = _bgPanel, textColor = new Color(0.95f, 0.91f, 0.78f) }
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

        private static Texture2D CreatePenButtonIcon()
        {
            var c = new DrawingCanvas(18, 18);
            var light = new Color32(235, 228, 210, 255);
            c.DrawLine(3, 15, 14, 4, 1, light);
            c.DrawLine(2, 16, 5, 15, 1, light);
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

        private static Texture2D CreateEraserButtonIcon()
        {
            var c = new DrawingCanvas(18, 18);
            var light = new Color32(235, 228, 210, 255);
            c.DrawRect(3, 5, 12, 8, 1, light);
            c.FillRect(4, 6, 5, 6, light);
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
    }
}
