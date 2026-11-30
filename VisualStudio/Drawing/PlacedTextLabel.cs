namespace PaintInMap.Drawing
{
    /// <summary>
    /// A text annotation placed on the map at normalized coordinates [0..1] inside the map canvas.
    /// Scales proportionally with map zoom and can be edited or erased.
    /// </summary>
    public class PlacedTextLabel
    {
        /// <summary>Text content displayed on the map</summary>
        public string Text { get; set; }

        /// <summary>Normalized X in [0..1] across mapGuiRect</summary>
        public float NormX { get; set; }

        /// <summary>Normalized Y in [0..1] across mapGuiRect</summary>
        public float NormY { get; set; }

        /// <summary>Font size in reference 2560x2560 canvas pixels</summary>
        public float FontSize { get; set; }

        /// <summary>Cached unscaled size at reference base font size for hit-testing and erasing</summary>
        internal Vector2 CachedBaseSize { get; set; }

        /// <summary>Constructor</summary>
        public PlacedTextLabel(string text, float normX, float normY, float fontSize)
        {
            Text = text;
            NormX = normX;
            NormY = normY;
            FontSize = fontSize;
        }

        /// <summary>Clone this text label (for Undo history)</summary>
        public PlacedTextLabel Clone()
        {
            return new PlacedTextLabel(Text, NormX, NormY, FontSize)
            {
                CachedBaseSize = CachedBaseSize
            };
        }

        /// <summary>
        /// Compute the bounding rectangle in 2560x2560 canvas pixels.
        /// </summary>
        public Rect GetCanvasBounds(int canvasResolution, float baseFontSize)
        {
            float scale = FontSize / Math.Max(1f, baseFontSize);
            Vector2 baseSize = CachedBaseSize.x > 0f && CachedBaseSize.y > 0f
                ? CachedBaseSize
                : new Vector2(Math.Max(1, Text.Length) * baseFontSize * 0.58f, baseFontSize * 1.25f);

            float w = Math.Max(FontSize, baseSize.x * scale);
            float h = Math.Max(FontSize, baseSize.y * scale);
            float cx = NormX * canvasResolution;
            float cy = NormY * canvasResolution;
            return new Rect(cx - w * 0.5f, cy - h * 0.5f, w, h);
        }

        /// <summary>
        /// True if the circle in 2560x2560 canvas coordinates intersects this text label's bounds.
        /// </summary>
        public bool IntersectsCanvasCircle(float cx, float cy, float radius, int canvasResolution, float baseFontSize)
        {
            Rect b = GetCanvasBounds(canvasResolution, baseFontSize);
            float closestX = Math.Clamp(cx, b.xMin, b.xMax);
            float closestY = Math.Clamp(cy, b.yMin, b.yMax);
            float dx = cx - closestX;
            float dy = cy - closestY;
            return dx * dx + dy * dy <= radius * radius;
        }
    }
}
