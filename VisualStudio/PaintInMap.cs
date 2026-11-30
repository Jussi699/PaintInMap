#region System Directives
global using System;
global using System.Collections.Generic;
global using System.Linq;
#endregion
#region Il2Cpp Directives
global using Il2CppInterop.Runtime;
#endregion
#region Mod Directives
global using PaintInMap.Drawing;
global using PaintInMap.UI;
global using PaintInMap.Data;
#endregion

namespace PaintInMap
{
    /// <summary>
    /// Paint in Map — main mod entry point.
    /// Allows drawing on the in-game map like MS Paint, requiring charcoal.
    /// </summary>
    public class Main : MelonMod
    {
        /// <summary>Static reference to the mod instance</summary>
        public static Main? Instance { get; private set; }

        /// <summary>The drawing manager that controls all drawing operations</summary>
        internal static DrawingManager? DrawingMgr { get; private set; }

        /// <summary>
        /// Initializes mod settings and creates the drawing manager when MelonLoader loads the mod.
        /// </summary>
        public override void OnInitializeMelon()
        {
            Instance = this;
            Settings.OnLoad();
            DrawingMgr = new DrawingManager();
            LoggerInstance.Msg("Paint in Map initialized! Press the configured hotkey while the map is open to start drawing.");
        }

        /// <summary>
        /// Updates map state, hotkeys, and mouse drawing input once per frame.
        /// </summary>
        public override void OnUpdate()
        {
            DrawingMgr?.Update();
        }

        /// <summary>
        /// Handles IMGUI event capture and renders the drawing overlay, toolbar, and cursor.
        /// </summary>
        public override void OnGUI()
        {
            DrawingMgr?.OnGUI();
        }

        /// <summary>
        /// Notifies the drawing manager when a new game scene finishes loading.
        /// </summary>
        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            base.OnSceneWasLoaded(buildIndex, sceneName);
            DrawingMgr?.OnSceneLoaded(sceneName);
        }

        /// <summary>
        /// Saves any unsaved map drawings before the game exits.
        /// </summary>
        public override void OnApplicationQuit()
        {
            DrawingMgr?.SaveCurrentDrawing();
        }
    }
}
