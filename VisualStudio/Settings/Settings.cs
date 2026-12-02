namespace PaintInMap
{
    /// <summary>Determines whether drawing on the map requires charcoal in inventory</summary>
    public enum CharcoalMode
    {
        /// <summary>Requires at least one piece of charcoal in inventory (not consumed)</summary>
        Realistic = 0,
        /// <summary>Allows drawing freely without needing charcoal in inventory</summary>
        Simplified = 1
    }

#pragma warning disable CS1591
    /// <summary>Mod settings accessible through the in-game ModSettings menu</summary>
    public class Settings : JsonModSettings
    {
        internal static Settings Instance { get; } = new();

        [Section("Gameplay")]

        [Name("Charcoal Requirement")]
        [Description("Realistic: requires charcoal in your inventory to draw with Pen/Stamps/Text. Simplified: draw freely without charcoal.")]
        [Choice("Realistic", "Simplified")]
        public CharcoalMode charcoalMode = CharcoalMode.Realistic;

        [Name("Marker Requirement")]
        [Description("Realistic: requires a spray paint can in your inventory to use Marker. Simplified: use Marker freely without spray paint.")]
        [Choice("Realistic", "Simplified")]
        public CharcoalMode markerMode = CharcoalMode.Realistic;

        [Name("Pen Color Requirement")]
        [Description("Realistic: requires a spray paint can in your inventory to unlock colored Pen inks (Charcoal black remains available). Simplified: use all Pen colors freely without spray paint.")]
        [Choice("Realistic", "Simplified")]
        public CharcoalMode penColorMode = CharcoalMode.Realistic;

        [Section("Hotkey")]

        [Name("Toggle Drawing Key")]
        [Description("Main key used to toggle drawing mode while the map is open. Default: P")]
        public KeyCode toggleDrawingKey = KeyCode.P;

        [Name("Modifier Key")]
        [Description("Optional second key for a key combination (e.g. LeftControl or LeftShift). Set to None for a single-key bind.")]
        public KeyCode modifierKey = KeyCode.None;

        [Section("Brush")]

        [Name("Default Brush Size")]
        [Description("Default pen thickness for freehand drawing (in pixels, min 1).")]
        [Slider(1f, 15f, 15)]
        public float defaultBrushSize = 2f;

        [Section("Eraser")]

        [Name("Default Eraser Size")]
        [Description("Default eraser size (in pixels, min 1).")]
        [Slider(1f, 50f, 50)]
        public float defaultEraserSize = 8f;

        [Section("Stamps")]

        [Name("Default Stamp Size")]
        [Description("Default stamp icon size (in pixels, min 10).")]
        [Slider(10f, 64f, 55)]
        public float defaultStampSize = 20f;

        [Section("Text")]

        [Name("Default Text Size")]
        [Description("Default font size for map text labels (in canvas pixels, 2-80).")]
        [Slider(2f, 80f, 79)]
        public float defaultTextSize = 16f;

        [Section("Highlighter")]

        [Name("Default Marker Size")]
        [Description("Default highlighter marker diameter for shading map areas (in canvas pixels, 12-120).")]
        [Slider(12f, 120f, 109)]
        public float defaultHighlightSize = 36f;

#pragma warning restore CS1591

        private float _confirmedBrushSize;
        private float _confirmedEraserSize;
        private float _confirmedStampSize;
        private float _confirmedTextSize;
        private float _confirmedHighlightSize;

        /// <summary>
        /// Called when the user confirms and saves changes in the Mod Settings menu.
        /// </summary>
        protected override void OnConfirm()
        {
            base.OnConfirm();

            bool brushChanged = Math.Abs(defaultBrushSize - _confirmedBrushSize) > 0.001f;
            bool eraserChanged = Math.Abs(defaultEraserSize - _confirmedEraserSize) > 0.001f;
            bool highlightChanged = Math.Abs(defaultHighlightSize - _confirmedHighlightSize) > 0.001f;
            bool stampChanged = Math.Abs(defaultStampSize - _confirmedStampSize) > 0.001f;
            bool textChanged = Math.Abs(defaultTextSize - _confirmedTextSize) > 0.001f;

            SnapshotConfirmedDefaults();
            Main.DrawingMgr?.SyncDefaultSizesFromSettings(
                brushChanged,
                eraserChanged,
                highlightChanged,
                stampChanged,
                textChanged);
        }

        private void SnapshotConfirmedDefaults()
        {
            _confirmedBrushSize = defaultBrushSize;
            _confirmedEraserSize = defaultEraserSize;
            _confirmedStampSize = defaultStampSize;
            _confirmedTextSize = defaultTextSize;
            _confirmedHighlightSize = defaultHighlightSize;
        }

        /// <summary>
        /// Called whenever a setting value is modified in the Mod Settings UI.
        /// </summary>
        protected override void OnChange(FieldInfo field, object? oldValue, object? newValue)
        {
            base.OnChange(field, oldValue, newValue);
        }

        /// <summary>Load settings into ModSettings menu</summary>
        internal static void OnLoad()
        {
            Instance.AddToModSettings(BuildInfo.GUIName);
            Instance.RefreshGUI();
            Instance.SnapshotConfirmedDefaults();
        }
    }
}
