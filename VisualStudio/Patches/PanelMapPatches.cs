namespace PaintInMap.Patches
{
    /// <summary>
    /// Harmony patches for integrating with the game's map panel and blocking map panning/clicking during drawing.
    /// </summary>
    public static class PanelMapPatches
    {
        private static bool ShouldBlockMapMouse()
        {
            return Main.DrawingMgr != null &&
                   Main.DrawingMgr.IsMapOpen &&
                   (Main.DrawingMgr.IsDrawingMode || Main.DrawingMgr.IsPointerOverModUI());
        }

        /// <summary>Patch: Panel_Map.Enable(bool)</summary>
        [HarmonyPatch(typeof(Panel_Map), nameof(Panel_Map.Enable), new[] { typeof(bool) })]
        public static class PanelMap_Enable1_Patch
        {
            /// <summary>Postfix: notify DrawingManager of map open/close</summary>
            public static void Postfix(Panel_Map __instance, bool enable) => HandleMapEnable(__instance, enable);
        }

        /// <summary>Patch: Panel_Map.Enable(bool, bool)</summary>
        [HarmonyPatch(typeof(Panel_Map), nameof(Panel_Map.Enable), new[] { typeof(bool), typeof(bool) })]
        public static class PanelMap_Enable2_Patch
        {
            /// <summary>Postfix: notify DrawingManager of map open/close</summary>
            public static void Postfix(Panel_Map __instance, bool enable) => HandleMapEnable(__instance, enable);
        }

        /// <summary>Patch: Block Panel_Map mouse panning/zooming while drawing</summary>
        [HarmonyPatch(typeof(Panel_Map), nameof(Panel_Map.DoMouseControls))]
        public static class PanelMap_DoMouseControls_Patch
        {
            /// <summary>Prefix</summary>
            public static bool Prefix() => !ShouldBlockMapMouse();
        }

        /// <summary>Patch: Block Panel_Map crosshair drag/follow while drawing</summary>
        [HarmonyPatch(typeof(Panel_Map), nameof(Panel_Map.MaybeFollowMouseWithCrosshair))]
        public static class PanelMap_Crosshair_Patch
        {
            /// <summary>Prefix</summary>
            public static bool Prefix() => !ShouldBlockMapMouse();
        }

        /// <summary>Patch: Block map clicks while drawing</summary>
        [HarmonyPatch(typeof(Panel_Map), nameof(Panel_Map.OnMapClicked))]
        public static class PanelMap_OnMapClicked_Patch
        {
            /// <summary>Prefix</summary>
            public static bool Prefix() => !ShouldBlockMapMouse();
        }

        /// <summary>Patch: Block NGUI mouse processing when drawing mode is active or clicking mod UI</summary>
        [HarmonyPatch(typeof(UICamera), nameof(UICamera.ProcessMouse))]
        public static class UICamera_ProcessMouse_Patch
        {
            /// <summary>Prefix</summary>
            public static bool Prefix() => !ShouldBlockMapMouse();
        }

        /// <summary>Patch: Block NGUI touch processing when drawing mode is active or clicking mod UI</summary>
        [HarmonyPatch(typeof(UICamera), nameof(UICamera.ProcessTouches))]
        public static class UICamera_ProcessTouches_Patch
        {
            /// <summary>Prefix</summary>
            public static bool Prefix() => !ShouldBlockMapMouse();
        }

        /// <summary>Patch: Block NGUI UIDragObject.OnDrag while drawing</summary>
        [HarmonyPatch(typeof(UIDragObject), nameof(UIDragObject.OnDrag), new[] { typeof(Vector2) })]
        public static class UIDragObject_OnDrag_Patch
        {
            /// <summary>Prefix</summary>
            public static bool Prefix() => !ShouldBlockMapMouse();
        }

        /// <summary>Patch: Block NGUI UIDragObject.OnPress while drawing</summary>
        [HarmonyPatch(typeof(UIDragObject), nameof(UIDragObject.OnPress), new[] { typeof(bool) })]
        public static class UIDragObject_OnPress_Patch
        {
            /// <summary>Prefix</summary>
            public static bool Prefix() => !ShouldBlockMapMouse();
        }

        private static void HandleMapEnable(Panel_Map instance, bool enable)
        {
            try
            {
                if (Main.DrawingMgr == null) return;

                if (enable)
                    Main.DrawingMgr.OnMapOpened(instance);
                else
                    Main.DrawingMgr.OnMapClosed();
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[PaintInMap] HandleMapEnable error: {ex.Message}");
            }
        }
    }
}
