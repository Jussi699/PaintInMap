namespace PaintInMap.Drawing
{
    /// <summary>
    /// Represents a placeable stamp icon (either extracted from game atlas or procedurally generated).
    /// Auto-trims empty margins and generates mipmapped textures so icons remain crisp at every size and zoom level.
    /// </summary>
    public class StampDefinition
    {
        private bool _disposed;

        /// <summary>Display name and persistent identifier</summary>
        public string Name { get; internal set; }

        /// <summary>Top-down RGBA bitmap (white/grayscale mask with alpha)</summary>
        public Color32[] Bitmap { get; }

        /// <summary>Bitmap width in pixels</summary>
        public int BitmapWidth { get; }

        /// <summary>Bitmap height in pixels</summary>
        public int BitmapHeight { get; }

        /// <summary>Preview texture rendered in the 3x3 UI grid (light ink)</summary>
        public Texture2D PreviewTexture { get; }

        /// <summary>Full charcoal texture rendered on the map</summary>
        public Texture2D CharcoalTexture { get; }

        /// <summary>Semi-transparent charcoal texture for cursor preview</summary>
        public Texture2D CharcoalPreviewTexture { get; }

        /// <summary>Create a stamp from a top-down mask or RGBA bitmap, auto-trimming excess transparent margins</summary>
        public StampDefinition(
            string name,
            Color32[] topDownMask,
            int width,
            int height,
            bool preserveOriginalColors = false)
        {
            Name = name;
            (Bitmap, BitmapWidth, BitmapHeight) = TrimToSquare(topDownMask, width, height, padding: 2);

            Color32 previewTint = preserveOriginalColors ? new Color32(255, 255, 255, 255) : new Color32(232, 224, 206, 255);
            Color32 mapTint = preserveOriginalColors ? new Color32(255, 255, 255, 255) : new Color32(28, 27, 25, 245);
            Color32 cursorTint = preserveOriginalColors ? new Color32(255, 255, 255, 180) : new Color32(28, 27, 25, 175);

            PreviewTexture = CreateTintedTexture(Bitmap, BitmapWidth, BitmapHeight, previewTint, mipBias: -0.5f);
            CharcoalTexture = CreateTintedTexture(Bitmap, BitmapWidth, BitmapHeight, mapTint, mipBias: -0.7f);
            CharcoalPreviewTexture = CreateTintedTexture(Bitmap, BitmapWidth, BitmapHeight, cursorTint, mipBias: -0.6f);
        }

        /// <summary>Release GPU textures owned by this stamp definition</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (PreviewTexture != null) UnityEngine.Object.Destroy(PreviewTexture);
            if (CharcoalTexture != null) UnityEngine.Object.Destroy(CharcoalTexture);
            if (CharcoalPreviewTexture != null) UnityEngine.Object.Destroy(CharcoalPreviewTexture);
        }

        private static (Color32[] pixels, int w, int h) TrimToSquare(Color32[] src, int srcW, int srcH, int padding)
        {
            int minX = srcW, minY = srcH, maxX = -1, maxY = -1;
            for (int y = 0; y < srcH; y++)
            {
                for (int x = 0; x < srcW; x++)
                {
                    if (src[y * srcW + x].a > 12)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            if (maxX < minX || maxY < minY)
                return (src, srcW, srcH);

            int contentW = maxX - minX + 1;
            int contentH = maxY - minY + 1;
            int outSize = Math.Max(contentW, contentH) + padding * 2;
            var result = new Color32[outSize * outSize];

            int offsetX = (outSize - contentW) / 2;
            int offsetY = (outSize - contentH) / 2;

            for (int y = 0; y < contentH; y++)
            {
                for (int x = 0; x < contentW; x++)
                {
                    result[(offsetY + y) * outSize + (offsetX + x)] = src[(minY + y) * srcW + (minX + x)];
                }
            }

            return (result, outSize, outSize);
        }

        private static Texture2D CreateTintedTexture(Color32[] topDownMask, int w, int h, Color32 tint, float mipBias)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                mipMapBias = mipBias,
                hideFlags = HideFlags.DontUnloadUnusedAsset
            };

            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                int texY = h - 1 - y;
                for (int x = 0; x < w; x++)
                {
                    Color32 m = topDownMask[y * w + x];
                    if (m.a == 0)
                    {
                        pixels[texY * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    byte r = (byte)((m.r * tint.r) / 255);
                    byte g = (byte)((m.g * tint.g) / 255);
                    byte b = (byte)((m.b * tint.b) / 255);
                    byte a = (byte)((m.a * tint.a) / 255);
                    pixels[texY * w + x] = new Color32(r, g, b, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(true);
            return tex;
        }
    }
}
