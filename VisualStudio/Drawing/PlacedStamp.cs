namespace PaintInMap.Drawing
{
    /// <summary>
    /// A stamp placed on the map at normalized coordinates [0..1] inside the map canvas.
    /// Renders directly from the high-res mipmapped stamp texture so it stays sharp at any size/zoom,
    /// while also supporting per-pixel Paint-style erasing.
    /// </summary>
    public class PlacedStamp
    {
        private Texture2D? _customTexture;
        private Color32[]? _customPixelsBottomUp;
        private int _customW;
        private int _customH;

        /// <summary>Name of the StampDefinition</summary>
        public string StampName { get; }

        /// <summary>Normalized X in [0..1] across mapGuiRect</summary>
        public float NormX { get; }

        /// <summary>Normalized Y in [0..1] across mapGuiRect</summary>
        public float NormY { get; }

        /// <summary>Stamp size in canvas pixels (reference 2560x2560 space)</summary>
        public float Size { get; }

        /// <summary>Shared stamp definition</summary>
        public StampDefinition Definition { get; }

        /// <summary>True if the eraser has partially modified this stamp's pixels</summary>
        public bool HasCustomMask => _customTexture != null;

        /// <summary>Texture to render (custom erased texture if modified, otherwise shared crisp texture)</summary>
        public Texture2D RenderTexture => _customTexture != null ? _customTexture : Definition.CharcoalTexture;

        /// <summary>Constructor</summary>
        public PlacedStamp(StampDefinition definition, float normX, float normY, float size)
        {
            Definition = definition;
            StampName = definition.Name;
            NormX = normX;
            NormY = normY;
            Size = size;
        }

        /// <summary>Clone this stamp (for Undo history)</summary>
        public PlacedStamp Clone()
        {
            var copy = new PlacedStamp(Definition, NormX, NormY, Size);
            if (_customPixelsBottomUp != null)
            {
                copy._customW = _customW;
                copy._customH = _customH;
                copy._customPixelsBottomUp = new Color32[_customPixelsBottomUp.Length];
                Array.Copy(_customPixelsBottomUp, copy._customPixelsBottomUp, _customPixelsBottomUp.Length);
                copy.RebuildCustomTexture();
            }
            return copy;
        }

        /// <summary>Export custom erased pixels as PNG bytes (returns null if unedited)</summary>
        public byte[]? ExportCustomPng()
        {
            return _customTexture != null ? ImageConversion.EncodeToPNG(_customTexture) : null;
        }

        /// <summary>Restore custom erased pixels from PNG bytes</summary>
        public void LoadCustomPng(byte[] pngBytes)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                mipMapBias = -0.7f,
                hideFlags = HideFlags.DontUnloadUnusedAsset
            };
            if (ImageConversion.LoadImage(tex, pngBytes))
            {
                _customW = tex.width;
                _customH = tex.height;
                var loaded = tex.GetPixels32();
                _customPixelsBottomUp = new Color32[loaded.Length];
                for (int i = 0; i < loaded.Length; i++)
                    _customPixelsBottomUp[i] = loaded[i];
                tex.Apply(true);
                _customTexture = tex;
            }
            else
            {
                UnityEngine.Object.Destroy(tex);
            }
        }

        /// <summary>
        /// Erase pixels inside a circle given in canvas coordinates.
        /// Returns false if the stamp is now practically empty and should be removed.
        /// </summary>
        public bool EraseAtCanvasCircle(float eraserCanvasX, float eraserCanvasY, float eraserCanvasRadius, int canvasResolution)
        {
            float stampCenterX = NormX * canvasResolution;
            float stampCenterY = NormY * canvasResolution;
            float halfSize = Size * 0.5f;

            // Fast bounding box check
            if (eraserCanvasX + eraserCanvasRadius < stampCenterX - halfSize ||
                eraserCanvasX - eraserCanvasRadius > stampCenterX + halfSize ||
                eraserCanvasY + eraserCanvasRadius < stampCenterY - halfSize ||
                eraserCanvasY - eraserCanvasRadius > stampCenterY + halfSize)
            {
                return true;
            }

            EnsureCustomPixels();
            if (_customPixelsBottomUp == null) return true;

            // Map eraser circle into custom texture's top-down coordinates
            float localCX = ((eraserCanvasX - (stampCenterX - halfSize)) / Size) * _customW;
            float localCY = ((eraserCanvasY - (stampCenterY - halfSize)) / Size) * _customH;
            float localR = (eraserCanvasRadius / Size) * _customW;
            float localR2 = localR * localR;

            int minX = Math.Clamp((int)MathF.Floor(localCX - localR), 0, _customW - 1);
            int maxX = Math.Clamp((int)MathF.Ceiling(localCX + localR), 0, _customW - 1);
            int minY = Math.Clamp((int)MathF.Floor(localCY - localR), 0, _customH - 1);
            int maxY = Math.Clamp((int)MathF.Ceiling(localCY + localR), 0, _customH - 1);

            bool changed = false;
            for (int y = minY; y <= maxY; y++)
            {
                float dy = y + 0.5f - localCY;
                int texY = _customH - 1 - y;
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x + 0.5f - localCX;
                    if (dx * dx + dy * dy <= localR2)
                    {
                        int idx = texY * _customW + x;
                        if (_customPixelsBottomUp[idx].a != 0)
                        {
                            _customPixelsBottomUp[idx] = new Color32(0, 0, 0, 0);
                            changed = true;
                        }
                    }
                }
            }

            if (!changed) return true;

            int remainingAlpha = 0;
            for (int i = 0; i < _customPixelsBottomUp.Length; i++)
            {
                if (_customPixelsBottomUp[i].a > 20)
                    remainingAlpha++;
            }

            if (remainingAlpha < Math.Max(4, (_customW * _customH) / 250))
            {
                Dispose();
                return false;
            }

            _customTexture!.SetPixels32(_customPixelsBottomUp);
            _customTexture.Apply(true);
            return true;
        }

        /// <summary>Release per-instance GPU texture if any</summary>
        public void Dispose()
        {
            if (_customTexture != null)
            {
                UnityEngine.Object.Destroy(_customTexture);
                _customTexture = null;
            }
            _customPixelsBottomUp = null;
        }

        private void EnsureCustomPixels()
        {
            if (_customTexture != null && _customPixelsBottomUp != null) return;

            _customW = Definition.CharcoalTexture.width;
            _customH = Definition.CharcoalTexture.height;
            var src = Definition.CharcoalTexture.GetPixels32();
            _customPixelsBottomUp = new Color32[src.Length];
            for (int i = 0; i < src.Length; i++)
                _customPixelsBottomUp[i] = src[i];
            RebuildCustomTexture();
        }

        private void RebuildCustomTexture()
        {
            if (_customPixelsBottomUp == null) return;
            _customTexture ??= new Texture2D(_customW, _customH, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                mipMapBias = -0.7f,
                hideFlags = HideFlags.DontUnloadUnusedAsset
            };
            _customTexture.SetPixels32(_customPixelsBottomUp);
            _customTexture.Apply(true);
        }
    }
}
