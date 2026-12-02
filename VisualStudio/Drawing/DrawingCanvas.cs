namespace PaintInMap.Drawing
{
    /// <summary>
    /// Lightweight rectangular pixel snapshot for instant, zero-lag Undo.
    /// Stores pixels in internal bottom-up texture row order for fast copy.
    /// </summary>
    public sealed class UndoPatch
    {
        /// <summary>Left X in canvas coordinates</summary>
        public int X { get; }
        /// <summary>Bottom texture Y (0 = bottom of Texture2D)</summary>
        public int TexBottomY { get; }
        /// <summary>Patch width</summary>
        public int Width { get; }
        /// <summary>Patch height</summary>
        public int Height { get; }
        /// <summary>Original bottom-up Color32 pixels before the edit</summary>
        public Color32[] Pixels { get; }

        /// <summary>Constructor</summary>
        public UndoPatch(int x, int texBottomY, int width, int height, Color32[] pixels)
        {
            X = x;
            TexBottomY = texBottomY;
            Width = width;
            Height = height;
            Pixels = pixels;
        }
    }

    /// <summary>
    /// Drawing canvas backed by a Texture2D and Color32[] buffer.
    /// Uses top-down (0,0 = top-left) coordinates in its public drawing API and
    /// uploads only the modified dirty rectangle to GPU on Apply() for smooth performance.
    /// </summary>
    public class DrawingCanvas
    {
        private readonly FilterMode _filterMode;
        private Texture2D _texture;
        private Color32[] _pixels;
        private Color32[]? _strokeCaptureBuffer;
        private uint[]? _strokeMask;
        private uint _strokeToken;

        private bool _dirty;
        private bool _fullDirty;
        private bool _hasAnyPixel;
        private bool _emptyCheckDirty;
        private int _dirtyMinX;
        private int _dirtyMinY;
        private int _dirtyMaxX;
        private int _dirtyMaxY;

        private bool _capturingStroke;
        private int _strokeMinX;
        private int _strokeMinY;
        private int _strokeMaxX;
        private int _strokeMaxY;

        /// <summary>Canvas width in pixels</summary>
        public int Width { get; }

        /// <summary>Canvas height in pixels</summary>
        public int Height { get; }

        /// <summary>The underlying Unity texture</summary>
        public Texture2D Texture => _texture;

        /// <summary>Create a new transparent canvas</summary>
        public DrawingCanvas(int width, int height, FilterMode filterMode = FilterMode.Point)
        {
            Width = width;
            Height = height;
            _filterMode = filterMode;
            _texture = CreateCanvasTexture(width, height, filterMode);
            _pixels = new Color32[width * height];
            Clear();
        }

        private static Texture2D CreateCanvasTexture(int width, int height, FilterMode filterMode)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = filterMode,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontUnloadUnusedAsset
            };
            return tex;
        }

        /// <summary>Check if the canvas is completely transparent</summary>
        public bool IsEmpty()
        {
            if (_emptyCheckDirty)
            {
                bool any = false;
                for (int i = 0; i < _pixels.Length; i++)
                {
                    if (_pixels[i].a != 0)
                    {
                        any = true;
                        break;
                    }
                }
                _hasAnyPixel = any;
                _emptyCheckDirty = false;
            }
            return !_hasAnyPixel;
        }

        /// <summary>
        /// Snapshot current pixel buffer into a reusable buffer before starting a stroke or stamp.
        /// Takes under 1 ms with zero allocations after the first call.
        /// </summary>
        public void BeginUndoCapture(bool enableSinglePassMask = false)
        {
            _strokeCaptureBuffer ??= new Color32[_pixels.Length];
            Array.Copy(_pixels, _strokeCaptureBuffer, _pixels.Length);
            if (enableSinglePassMask)
            {
                _strokeMask ??= new uint[_pixels.Length];
                _strokeToken++;
                if (_strokeToken == 0)
                {
                    Array.Clear(_strokeMask, 0, _strokeMask.Length);
                    _strokeToken = 1;
                }
            }
            _capturingStroke = true;
            _strokeMinX = Width;
            _strokeMinY = Height;
            _strokeMaxX = -1;
            _strokeMaxY = -1;
        }

        /// <summary>
        /// Extract only the modified rectangle from the pre-stroke buffer into a tiny UndoPatch.
        /// Returns null if nothing changed.
        /// </summary>
        public UndoPatch? EndUndoCapture()
        {
            if (!_capturingStroke || _strokeCaptureBuffer == null)
                return null;

            _capturingStroke = false;

            if (_strokeMaxX < _strokeMinX || _strokeMaxY < _strokeMinY)
                return null;

            int minX = Math.Clamp(_strokeMinX, 0, Width - 1);
            int maxX = Math.Clamp(_strokeMaxX, 0, Width - 1);
            int minY = Math.Clamp(_strokeMinY, 0, Height - 1);
            int maxY = Math.Clamp(_strokeMaxY, 0, Height - 1);

            int w = maxX - minX + 1;
            int h = maxY - minY + 1;
            if (w <= 0 || h <= 0) return null;

            int texBottomY = Height - 1 - maxY;
            var patchPixels = new Color32[w * h];
            for (int row = 0; row < h; row++)
            {
                Array.Copy(_strokeCaptureBuffer, (texBottomY + row) * Width + minX, patchPixels, row * w, w);
            }

            return new UndoPatch(minX, texBottomY, w, h, patchPixels);
        }

        /// <summary>Capture the whole non-empty canvas bounds before Clear()</summary>
        public UndoPatch? CaptureClearUndoPatch()
        {
            if (IsEmpty()) return null;

            var patchPixels = new Color32[_pixels.Length];
            Array.Copy(_pixels, patchPixels, _pixels.Length);
            return new UndoPatch(0, 0, Width, Height, patchPixels);
        }

        /// <summary>Restore pixels from an UndoPatch and upload only that patch to GPU</summary>
        public void ApplyUndoPatch(UndoPatch patch)
        {
            for (int row = 0; row < patch.Height; row++)
            {
                Array.Copy(patch.Pixels, row * patch.Width, _pixels, (patch.TexBottomY + row) * Width + patch.X, patch.Width);
            }

            _texture.SetPixels32(patch.X, patch.TexBottomY, patch.Width, patch.Height, patch.Pixels);
            _texture.Apply(false);
            _dirty = false;
            _fullDirty = false;
            _emptyCheckDirty = true;
        }

        /// <summary>Clear the entire canvas to transparent</summary>
        public void Clear()
        {
            Array.Clear(_pixels, 0, _pixels.Length);
            _capturingStroke = false;
            _hasAnyPixel = false;
            _emptyCheckDirty = false;
            _dirty = true;
            _fullDirty = true;
            Apply();
        }

        /// <summary>Draw a single pixel safely (top-down coordinates)</summary>
        public void SetPixel(int x, int y, Color32 color)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height) return;
            BlendPixelUnchecked(x, y, color);
            MarkDirtyRect(x, y, x, y);
        }

        /// <summary>Draw or erase a smooth dot with exact pixel diameter (1 px minimum)</summary>
        public void DrawBrushDot(int cx, int cy, float diameter, Color32 color, bool erase = false, bool singlePassStroke = false)
        {
            if (diameter <= 1.25f)
            {
                if (cx >= 0 && cx < Width && cy >= 0 && cy < Height)
                {
                    PaintOrEraseUnchecked(cx, cy, color, erase, singlePassStroke);
                    MarkDirtyRect(cx, cy, cx, cy);
                }
                return;
            }

            if (diameter <= 2.25f)
            {
                for (int dy = 0; dy <= 1; dy++)
                {
                    int py = cy + dy;
                    if (py < 0 || py >= Height) continue;
                    for (int dx = 0; dx <= 1; dx++)
                    {
                        int px = cx + dx;
                        if (px < 0 || px >= Width) continue;
                        PaintOrEraseUnchecked(px, py, color, erase, singlePassStroke);
                    }
                }
                MarkDirtyRect(cx, cy, cx + 1, cy + 1);
                return;
            }

            float r = (diameter - 0.4f) * 0.5f;
            float r2 = r * r;
            int ir = (int)MathF.Ceiling(r);

            for (int dy = -ir; dy <= ir; dy++)
            {
                int py = cy + dy;
                if (py < 0 || py >= Height) continue;

                for (int dx = -ir; dx <= ir; dx++)
                {
                    if (dx * dx + dy * dy > r2) continue;

                    int px = cx + dx;
                    if (px < 0 || px >= Width) continue;

                    PaintOrEraseUnchecked(px, py, color, erase, singlePassStroke);
                }
            }

            MarkDirtyRect(cx - ir, cy - ir, cx + ir, cy + ir);
        }

        /// <summary>Draw or erase a smooth line between two points using exact pixel diameter</summary>
        public void DrawBrushLine(int x0, int y0, int x1, int y1, float diameter, Color32 color, bool erase = false, bool singlePassStroke = false)
        {
            int dx = Math.Abs(x1 - x0);
            int dy = Math.Abs(y1 - y0);
            int steps = Math.Max(dx, dy);

            if (steps == 0)
            {
                DrawBrushDot(x0, y0, diameter, color, erase, singlePassStroke);
                return;
            }

            if (diameter <= 2.25f)
            {
                float stepX = (float)(x1 - x0) / steps;
                float stepY = (float)(y1 - y0) / steps;

                for (int i = 0; i <= steps; i++)
                {
                    int px = x0 + (int)MathF.Round(stepX * i);
                    int py = y0 + (int)MathF.Round(stepY * i);
                    DrawBrushDot(px, py, diameter, color, erase, singlePassStroke);
                }
                return;
            }

            // Single-pass capsule rasterization avoids redundant overlap checks on wide brushes
            float r = (diameter - 0.4f) * 0.5f;
            float r2 = r * r;
            int ir = (int)MathF.Ceiling(r);

            int minX = Math.Max(0, Math.Min(x0, x1) - ir);
            int maxX = Math.Min(Width - 1, Math.Max(x0, x1) + ir);
            int minY = Math.Max(0, Math.Min(y0, y1) - ir);
            int maxY = Math.Min(Height - 1, Math.Max(y0, y1) + ir);
            if (minX > maxX || minY > maxY)
                return;

            float abX = x1 - x0;
            float abY = y1 - y0;
            float invAbLenSq = 1f / (abX * abX + abY * abY);

            for (int py = minY; py <= maxY; py++)
            {
                float apY = py - y0;
                for (int px = minX; px <= maxX; px++)
                {
                    float apX = px - x0;
                    float t = Math.Clamp((apX * abX + apY * abY) * invAbLenSq, 0f, 1f);
                    float cdX = apX - abX * t;
                    float cdY = apY - abY * t;
                    if (cdX * cdX + cdY * cdY <= r2)
                        PaintOrEraseUnchecked(px, py, color, erase, singlePassStroke);
                }
            }

            MarkDirtyRect(minX, minY, maxX, maxY);
        }

        /// <summary>Draw or erase a filled circle (top-down coordinates)</summary>
        public void DrawCircle(int cx, int cy, int radius, Color32 color, bool erase = false)
        {
            int r2 = radius * radius;
            for (int dy = -radius; dy <= radius; dy++)
            {
                int py = cy + dy;
                if (py < 0 || py >= Height) continue;

                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (dx * dx + dy * dy > r2) continue;

                    int px = cx + dx;
                    if (px < 0 || px >= Width) continue;

                    if (erase)
                        ErasePixelUnchecked(px, py);
                    else
                        BlendPixelUnchecked(px, py, color);
                }
            }

            MarkDirtyRect(cx - radius, cy - radius, cx + radius, cy + radius);
        }

        /// <summary>Draw or erase a smooth line between two points (top-down coordinates)</summary>
        public void DrawLine(int x0, int y0, int x1, int y1, int radius, Color32 color, bool erase = false)
        {
            int dx = Math.Abs(x1 - x0);
            int dy = Math.Abs(y1 - y0);
            int steps = Math.Max(dx, dy);

            if (steps == 0)
            {
                DrawCircle(x0, y0, radius, color, erase);
                return;
            }

            float stepX = (float)(x1 - x0) / steps;
            float stepY = (float)(y1 - y0) / steps;

            for (int i = 0; i <= steps; i++)
            {
                int px = x0 + (int)MathF.Round(stepX * i);
                int py = y0 + (int)MathF.Round(stepY * i);
                DrawCircle(px, py, radius, color, erase);
            }
        }

        /// <summary>Draw a rectangle outline (top-down coordinates)</summary>
        public void DrawRect(int x, int y, int w, int h, int thickness, Color32 color)
        {
            for (int i = 0; i < thickness; i++)
            {
                for (int px = x; px < x + w; px++)
                {
                    BlendPixelSafe(px, y + i, color);
                    BlendPixelSafe(px, y + h - 1 - i, color);
                }
                for (int py = y; py < y + h; py++)
                {
                    BlendPixelSafe(x + i, py, color);
                    BlendPixelSafe(x + w - 1 - i, py, color);
                }
            }
            MarkDirtyRect(x, y, x + w, y + h);
        }

        /// <summary>Draw a filled rectangle (top-down coordinates)</summary>
        public void FillRect(int x, int y, int w, int h, Color32 color)
        {
            for (int py = y; py < y + h; py++)
                for (int px = x; px < x + w; px++)
                    BlendPixelSafe(px, py, color);

            MarkDirtyRect(x, y, x + w, y + h);
        }

        /// <summary>Draw a circle outline (top-down coordinates)</summary>
        public void DrawCircleOutline(int cx, int cy, int radius, int thickness, Color32 color)
        {
            int outerR2 = radius * radius;
            int innerR = Math.Max(0, radius - thickness);
            int innerR2 = innerR * innerR;

            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int dist2 = dx * dx + dy * dy;
                    if (dist2 > outerR2 || dist2 < innerR2) continue;
                    BlendPixelSafe(cx + dx, cy + dy, color);
                }
            }
            MarkDirtyRect(cx - radius, cy - radius, cx + radius, cy + radius);
        }

        /// <summary>Draw a triangle outline (top-down coordinates)</summary>
        public void DrawTriangle(int cx, int cy, int size, Color32 color, int thickness = 1)
        {
            int half = size / 2;
            DrawLine(cx, cy - half, cx - half, cy + half, thickness, color);
            DrawLine(cx - half, cy + half, cx + half, cy + half, thickness, color);
            DrawLine(cx + half, cy + half, cx, cy - half, thickness, color);
        }

        /// <summary>
        /// Stamp a top-down pixel bitmap centered at (cx, cy), scaled to targetSize.
        /// Uses pure area-average box downsampling with crisp contrast thresholding (no halo/blob smearing).
        /// </summary>
        public void DrawStampBitmap(int cx, int cy, int targetSize, Color32[] srcTopDown, int srcW, int srcH, Color32 tint)
        {
            if (srcW <= 0 || srcH <= 0 || targetSize <= 0) return;

            int half = targetSize / 2;
            int startX = cx - half;
            int startY = cy - half;
            bool downscaling = targetSize < srcW || targetSize < srcH;

            for (int dy = 0; dy < targetSize; dy++)
            {
                int dstY = startY + dy;
                if (dstY < 0 || dstY >= Height) continue;

                int sy0 = Math.Clamp((int)MathF.Floor((float)dy * srcH / targetSize), 0, srcH - 1);
                int sy1 = downscaling
                    ? Math.Clamp((int)MathF.Ceiling((float)(dy + 1) * srcH / targetSize), sy0 + 1, srcH)
                    : sy0 + 1;

                for (int dx = 0; dx < targetSize; dx++)
                {
                    int dstX = startX + dx;
                    if (dstX < 0 || dstX >= Width) continue;

                    if (!downscaling)
                    {
                        float u = (dx + 0.5f) / targetSize;
                        int sx = Math.Clamp((int)(u * srcW), 0, srcW - 1);
                        Color32 sp = srcTopDown[sy0 * srcW + sx];
                        if (sp.a < 32) continue;

                        byte outA = (byte)((sp.a * tint.a) / 255);
                        if (outA < 24) continue;

                        byte r = (byte)((sp.r * tint.r) / 255);
                        byte g = (byte)((sp.g * tint.g) / 255);
                        byte b = (byte)((sp.b * tint.b) / 255);
                        BlendPixelUnchecked(dstX, dstY, new Color32(r, g, b, outA));
                    }
                    else
                    {
                        int sx0 = Math.Clamp((int)MathF.Floor((float)dx * srcW / targetSize), 0, srcW - 1);
                        int sx1 = Math.Clamp((int)MathF.Ceiling((float)(dx + 1) * srcW / targetSize), sx0 + 1, srcW);

                        int sumA = 0, count = 0;
                        int sumR = 0, sumG = 0, sumB = 0, weightSum = 0;

                        for (int sy = sy0; sy < sy1; sy++)
                        {
                            for (int sx = sx0; sx < sx1; sx++)
                            {
                                Color32 sp = srcTopDown[sy * srcW + sx];
                                count++;
                                sumA += sp.a;
                                if (sp.a > 0)
                                {
                                    sumR += sp.r * sp.a;
                                    sumG += sp.g * sp.a;
                                    sumB += sp.b * sp.a;
                                    weightSum += sp.a;
                                }
                            }
                        }

                        if (count == 0 || weightSum == 0) continue;

                        float avgA = (float)sumA / count;
                        // Discard sparse fringe pixels so hollow interiors stay transparent instead of smudging
                        if (avgA < 42f) continue;

                        float crispA = Math.Clamp((avgA - 28f) * 1.65f, 0f, 255f);
                        byte outA = (byte)Math.Clamp((crispA * tint.a) / 255f, 0f, 255f);
                        if (outA < 24) continue;

                        byte r = (byte)(((sumR / weightSum) * tint.r) / 255);
                        byte g = (byte)(((sumG / weightSum) * tint.g) / 255);
                        byte b = (byte)(((sumB / weightSum) * tint.b) / 255);
                        BlendPixelUnchecked(dstX, dstY, new Color32(r, g, b, outA));
                    }
                }
            }

            MarkDirtyRect(startX, startY, startX + targetSize, startY + targetSize);
        }

        /// <summary>Upload modified pixels to the GPU texture</summary>
        public void Apply()
        {
            if (!_dirty) return;

            if (_fullDirty)
            {
                _texture.SetPixels32(_pixels);
                _texture.Apply(false);
                _dirty = false;
                _fullDirty = false;
                return;
            }

            int minX = Math.Clamp(_dirtyMinX, 0, Width - 1);
            int maxX = Math.Clamp(_dirtyMaxX, 0, Width - 1);
            int minY = Math.Clamp(_dirtyMinY, 0, Height - 1);
            int maxY = Math.Clamp(_dirtyMaxY, 0, Height - 1);

            int w = maxX - minX + 1;
            int h = maxY - minY + 1;
            if (w <= 0 || h <= 0)
            {
                _dirty = false;
                return;
            }

            int texBottomY = Height - 1 - maxY;
            var block = new Color32[w * h];
            for (int row = 0; row < h; row++)
            {
                int srcRowStart = (texBottomY + row) * Width + minX;
                Array.Copy(_pixels, srcRowStart, block, row * w, w);
            }

            _texture.SetPixels32(minX, texBottomY, w, h, block);
            _texture.Apply(false);
            _dirty = false;
        }

        /// <summary>Export canvas as PNG bytes</summary>
        public byte[] ToPNG()
        {
            return ImageConversion.EncodeToPNG(_texture);
        }

        /// <summary>Load canvas pixels from PNG bytes</summary>
        public void LoadFromPNG(byte[] pngData)
        {
            if (_texture == null)
                _texture = CreateCanvasTexture(Width, Height, _filterMode);

            if (ImageConversion.LoadImage(_texture, pngData))
            {
                _texture.filterMode = _filterMode;
                _texture.wrapMode = TextureWrapMode.Clamp;
                _texture.hideFlags = HideFlags.DontUnloadUnusedAsset;

                if (_texture.width == Width && _texture.height == Height)
                {
                    var loaded = _texture.GetPixels32();
                    for (int i = 0; i < _pixels.Length; i++)
                        _pixels[i] = loaded[i];
                }
                else
                {
                    Texture2D oldTex = _texture;
                    var src = oldTex.GetPixels32();
                    int sw = oldTex.width;
                    int sh = oldTex.height;
                    _texture = CreateCanvasTexture(Width, Height, _filterMode);
                    Array.Clear(_pixels, 0, _pixels.Length);
                    for (int y = 0; y < Height; y++)
                    {
                        int sy = Math.Clamp((y * sh) / Height, 0, sh - 1);
                        for (int x = 0; x < Width; x++)
                        {
                            int sx = Math.Clamp((x * sw) / Width, 0, sw - 1);
                            _pixels[y * Width + x] = src[sy * sw + sx];
                        }
                    }
                    _texture.SetPixels32(_pixels);
                    _texture.Apply(false);
                    UnityEngine.Object.Destroy(oldTex);
                }
                _emptyCheckDirty = true;
                _dirty = false;
                _fullDirty = false;
            }
        }

        /// <summary>Render the canvas onto the specified GUI screen rectangle</summary>
        public void Render(Rect screenGuiRect)
        {
            if (_texture == null) return;
            GUI.DrawTexture(screenGuiRect, _texture, ScaleMode.StretchToFill, true);
        }

        /// <summary>Export top-down pixels (used when rendering stamp previews)</summary>
        internal Color32[] ExportTopDownPixels()
        {
            var result = new Color32[Width * Height];
            for (int y = 0; y < Height; y++)
            {
                int texY = Height - 1 - y;
                Array.Copy(_pixels, texY * Width, result, y * Width, Width);
            }
            return result;
        }

        private void MarkDirtyRect(int minX, int minY, int maxX, int maxY)
        {
            if (!_dirty)
            {
                _dirtyMinX = minX;
                _dirtyMinY = minY;
                _dirtyMaxX = maxX;
                _dirtyMaxY = maxY;
                _dirty = true;
            }
            else
            {
                if (minX < _dirtyMinX) _dirtyMinX = minX;
                if (minY < _dirtyMinY) _dirtyMinY = minY;
                if (maxX > _dirtyMaxX) _dirtyMaxX = maxX;
                if (maxY > _dirtyMaxY) _dirtyMaxY = maxY;
            }

            if (_capturingStroke)
            {
                if (minX < _strokeMinX) _strokeMinX = minX;
                if (minY < _strokeMinY) _strokeMinY = minY;
                if (maxX > _strokeMaxX) _strokeMaxX = maxX;
                if (maxY > _strokeMaxY) _strokeMaxY = maxY;
            }
        }

        private void PaintOrEraseUnchecked(int x, int y, Color32 color, bool erase, bool singlePassStroke)
        {
            if (erase)
            {
                ErasePixelUnchecked(x, y);
                return;
            }

            if (singlePassStroke && _strokeMask != null)
            {
                int idx = (Height - 1 - y) * Width + x;
                if (_strokeMask[idx] == _strokeToken)
                    return;
                _strokeMask[idx] = _strokeToken;
            }

            BlendPixelUnchecked(x, y, color);
        }

        private void BlendPixelSafe(int x, int y, Color32 color)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height) return;
            BlendPixelUnchecked(x, y, color);
        }

        private void ErasePixelUnchecked(int x, int y)
        {
            int idx = (Height - 1 - y) * Width + x;
            if (_pixels[idx].a != 0)
            {
                _pixels[idx] = new Color32(0, 0, 0, 0);
                if (_hasAnyPixel)
                    _emptyCheckDirty = true;
            }
        }

        private void BlendPixelUnchecked(int x, int y, Color32 color)
        {
            if (color.a == 0) return;

            int idx = (Height - 1 - y) * Width + x;
            Color32 existing = _pixels[idx];

            if (color.a == 255 || existing.a == 0)
            {
                _pixels[idx] = color;
                _hasAnyPixel = true;
                _emptyCheckDirty = false;
                return;
            }

            float srcA = color.a / 255f;
            float dstA = existing.a / 255f;
            float outA = srcA + dstA * (1f - srcA);
            if (outA < 0.002f)
            {
                if (_pixels[idx].a != 0)
                {
                    _pixels[idx] = new Color32(0, 0, 0, 0);
                    if (_hasAnyPixel)
                        _emptyCheckDirty = true;
                }
                return;
            }

            float invOutA = 1f / outA;
            byte r = (byte)Math.Clamp((color.r * srcA + existing.r * dstA * (1f - srcA)) * invOutA, 0f, 255f);
            byte g = (byte)Math.Clamp((color.g * srcA + existing.g * dstA * (1f - srcA)) * invOutA, 0f, 255f);
            byte b = (byte)Math.Clamp((color.b * srcA + existing.b * dstA * (1f - srcA)) * invOutA, 0f, 255f);
            byte a = (byte)Math.Clamp(outA * 255f, 0f, 255f);

            _pixels[idx] = new Color32(r, g, b, a);
            if (a > 0)
            {
                _hasAnyPixel = true;
                _emptyCheckDirty = false;
            }
            else if (_hasAnyPixel)
            {
                _emptyCheckDirty = true;
            }
        }
    }
}
