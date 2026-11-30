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

        private static bool ShouldBlockMapKeyboard()
        {
            return Main.DrawingMgr != null && Main.DrawingMgr.IsBlockingGameKeyboardInput();
        }

        private static bool AllowKeyboardQuery(ref bool result)
        {
            if (ShouldBlockMapKeyboard())
            {
                result = false;
                return false;
            }
            return true;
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

        /// <summary>Patch: Block map/NGUI/InputManager keyboard actions while typing a map label</summary>
        [HarmonyPatch]
        public static class KeyboardBlock_VoidMethods_Patch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                var candidates = new MethodBase?[]
                {
                    AccessTools.Method(typeof(Panel_Map), nameof(Panel_Map.OnCancel)),
                    AccessTools.Method(typeof(Panel_Map), nameof(Panel_Map.DoGamepadControls)),
                    AccessTools.Method(typeof(Panel_Map), nameof(Panel_Map.ProcessFilterButtons)),
                    AccessTools.Method(typeof(Panel_Map), nameof(Panel_Map.HandleMiniTopNavPrevious)),
                    AccessTools.Method(typeof(UICamera), nameof(UICamera.ProcessOthers)),
                    AccessTools.Method(typeof(InputManager), nameof(InputManager.ProcessInput), new[] { typeof(MonoBehaviour) }),
                    AccessTools.Method(typeof(InputManager), nameof(InputManager.MaybeClosePanelDueToHotkey))
                };

                foreach (var m in candidates)
                {
                    if (m != null)
                        yield return m;
                }
            }

            /// <summary>Prefix</summary>
            public static bool Prefix() => !ShouldBlockMapKeyboard();
        }

        /// <summary>Patch: Return false for boolean input queries while typing a map label</summary>
        [HarmonyPatch]
        public static class KeyboardBlock_BoolMethods_Patch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                string[] contextBoolMethods =
                {
                    nameof(InputManager.GetEscapePressed),
                    nameof(InputManager.GetOpenMapPressed),
                    nameof(InputManager.GetPauseMenuTogglePressed),
                    nameof(InputManager.GetTabLeftPressed),
                    nameof(InputManager.GetTabRightPressed),
                    nameof(InputManager.GetMenuToolSelectPressed),
                    nameof(InputManager.GetOpenInventoryPressed),
                    nameof(InputManager.GetOpenClothingPressed),
                    nameof(InputManager.GetOpenFirstAidPressed),
                    nameof(InputManager.GetOpenJournalPressed),
                    nameof(InputManager.GetCraftingPressed),
                    nameof(InputManager.GetQuickSavePressed),
                    nameof(InputManager.GetQuickLoadPressed),
                    nameof(InputManager.GetDeletePressed),
                    nameof(InputManager.GetRenamePressed)
                };

                string[] noArgInputManagerBools =
                {
                    nameof(InputManager.CanInvokePauseMenu),
                    nameof(InputManager.AnyButtonsOrKeysPressed),
                    nameof(InputManager.AnyInput),
                    nameof(InputManager.HasPressedKey),
                    nameof(InputManager.GetDebugMenuTogglePressed)
                };

                string[] rewiredBools =
                {
                    nameof(InputSystemRewired.AnyButtonsOrKeysPressed),
                    nameof(InputSystemRewired.GetEscapePressed),
                    nameof(InputSystemRewired.GetOpenMapPressed),
                    nameof(InputSystemRewired.GetPauseMenuTogglePressed),
                    nameof(InputSystemRewired.GetTabLeftPressed),
                    nameof(InputSystemRewired.GetTabRightPressed),
                    nameof(InputSystemRewired.GetMenuToolSelectPressed),
                    nameof(InputSystemRewired.GetOpenInventoryPressed),
                    nameof(InputSystemRewired.GetOpenClothingPressed),
                    nameof(InputSystemRewired.GetOpenFirstAidPressed),
                    nameof(InputSystemRewired.GetOpenJournalPressed),
                    nameof(InputSystemRewired.GetCraftingPressed),
                    nameof(InputSystemRewired.GetQuickSavePressed),
                    nameof(InputSystemRewired.GetQuickLoadPressed),
                    nameof(InputSystemRewired.GetDebugMenuTogglePressed),
                    nameof(InputSystemRewired.GetDeletePressed),
                    nameof(InputSystemRewired.GetRenamePressed)
                };

                foreach (string name in contextBoolMethods)
                {
                    var m = AccessTools.Method(typeof(InputManager), name, new[] { typeof(MonoBehaviour) });
                    if (m != null) yield return m;
                }

                foreach (string name in noArgInputManagerBools)
                {
                    var m = AccessTools.Method(typeof(InputManager), name, Type.EmptyTypes);
                    if (m != null) yield return m;
                }

                var keyDownMethod = AccessTools.Method(typeof(InputManager), nameof(InputManager.GetKeyDown), new[] { typeof(MonoBehaviour), typeof(KeyCode) });
                if (keyDownMethod != null) yield return keyDownMethod;

                foreach (string name in rewiredBools)
                {
                    var m = AccessTools.Method(typeof(InputSystemRewired), name, Type.EmptyTypes);
                    if (m != null) yield return m;
                }
            }

            /// <summary>Prefix</summary>
            public static bool Prefix(ref bool __result) => AllowKeyboardQuery(ref __result);
        }

        /// <summary>Patch: Return zero navigation vectors while typing a map label</summary>
        [HarmonyPatch]
        public static class KeyboardBlock_Vector2Methods_Patch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                var candidates = new MethodBase?[]
                {
                    AccessTools.Method(typeof(InputManager), nameof(InputManager.GetMenuNavigationPrimary), new[] { typeof(MonoBehaviour) }),
                    AccessTools.Method(typeof(InputManager), nameof(InputManager.GetMenuNavigationSecondary), new[] { typeof(MonoBehaviour) }),
                    AccessTools.Method(typeof(InputSystemRewired), nameof(InputSystemRewired.GetMenuNavigationPrimary), Type.EmptyTypes),
                    AccessTools.Method(typeof(InputSystemRewired), nameof(InputSystemRewired.GetMenuNavigationSecondary), Type.EmptyTypes)
                };

                foreach (var m in candidates)
                {
                    if (m != null)
                        yield return m;
                }
            }

            /// <summary>Prefix</summary>
            public static bool Prefix(ref Vector2 __result)
            {
                if (ShouldBlockMapKeyboard())
                {
                    __result = Vector2.zero;
                    return false;
                }
                return true;
            }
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
