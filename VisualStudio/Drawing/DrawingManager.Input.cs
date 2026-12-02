using Il2CppRewired;

namespace PaintInMap.Drawing
{
    public partial class DrawingManager
    {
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

            if (_imguiHeldKeys.Contains(key))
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
    }
}
