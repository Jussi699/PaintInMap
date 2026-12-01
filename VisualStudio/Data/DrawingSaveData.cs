namespace PaintInMap.Data
{
    /// <summary>Serializable placed stamp entry</summary>
    [Serializable]
    public class PlacedStampSaveData
    {
        /// <summary>Stamp name identifier</summary>
        public string StampName { get; set; } = "";
        /// <summary>Normalized X coordinate [0..1]</summary>
        public float NormX { get; set; }
        /// <summary>Normalized Y coordinate [0..1]</summary>
        public float NormY { get; set; }
        /// <summary>Size in canvas pixels</summary>
        public float Size { get; set; } = 20f;
        /// <summary>Clockwise rotation in degrees [0..360)</summary>
        public float Rotation { get; set; }
        /// <summary>Optional PNG override if partially erased</summary>
        public string? CustomPngBase64 { get; set; }
    }

    /// <summary>Serializable placed text label entry</summary>
    [Serializable]
    public class PlacedTextSaveData
    {
        /// <summary>Label text content</summary>
        public string Text { get; set; } = "";
        /// <summary>Normalized X coordinate [0..1]</summary>
        public float NormX { get; set; }
        /// <summary>Normalized Y coordinate [0..1]</summary>
        public float NormY { get; set; }
        /// <summary>Font size in reference canvas pixels</summary>
        public float FontSize { get; set; } = 16f;
    }

    /// <summary>
    /// Data structure for serializing drawing data per save slot and region.
    /// </summary>
    [Serializable]
    public class DrawingSaveData
    {
        /// <summary>Scene/region name this drawing belongs to</summary>
        public string SceneName { get; set; } = "";

        /// <summary>PNG-encoded freehand canvas data as Base64 string</summary>
        public string CanvasDataBase64 { get; set; } = "";

        /// <summary>PNG-encoded translucent highlighter layer data as Base64 string</summary>
        public string HighlightDataBase64 { get; set; } = "";

        /// <summary>Canvas width</summary>
        public int Width { get; set; } = 2560;

        /// <summary>Canvas height</summary>
        public int Height { get; set; } = 2560;

        /// <summary>Mod version that created this data</summary>
        public string ModVersion { get; set; } = BuildInfo.Version;

        /// <summary>Placed high-resolution stamps</summary>
        public List<PlacedStampSaveData>? Stamps { get; set; }

        /// <summary>Placed text annotations</summary>
        public List<PlacedTextSaveData>? TextLabels { get; set; }
    }
}
