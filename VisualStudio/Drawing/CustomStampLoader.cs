using System.IO;

namespace PaintInMap.Drawing
{
    /// <summary>
    /// Discovers and loads custom user stamp images (.png, .jpg, .jpeg) from Mods/PaintInMap_Stamps/
    /// </summary>
    public sealed class CustomStampLoader
    {
        private const int MaxStampDimension = 128;

        private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg"
        };

        /// <summary>Full path to Mods/PaintInMap_Stamps/</summary>
        public string StampsDirectory { get; }

        private readonly Dictionary<string, (DateTime LastWriteUtc, StampDefinition Def)> _cache = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Constructor — ensures the PaintInMap_Stamps folder exists</summary>
        public CustomStampLoader()
        {
            string modDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? ".";
            StampsDirectory = Path.Combine(modDir, "PaintInMap_Stamps");
            EnsureDirectoryExists();
        }

        /// <summary>Create the custom stamps folder if missing</summary>
        public void EnsureDirectoryExists()
        {
            try
            {
                if (!Directory.Exists(StampsDirectory))
                {
                    Directory.CreateDirectory(StampsDirectory);
                    MelonLogger.Msg($"[PaintInMap] Created custom stamps folder: {StampsDirectory}");
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[PaintInMap] Could not create custom stamps folder: {ex.Message}");
            }
        }

        /// <summary>
        /// Scan Mods/PaintInMap_Stamps/ and reload added/modified images.
        /// Returns true if the active custom stamp list changed.
        /// </summary>
        public bool RefreshCustomStamps(
            IReadOnlyCollection<string> reservedNames,
            out List<StampDefinition> customStamps,
            out List<StampDefinition> retiredDefinitions)
        {
            customStamps = new List<StampDefinition>();
            retiredDefinitions = new List<StampDefinition>();
            EnsureDirectoryExists();

            if (!Directory.Exists(StampsDirectory))
                return false;

            string[] files;
            try
            {
                files = Directory.GetFiles(StampsDirectory)
                    .Where(f => SupportedExtensions.Contains(Path.GetExtension(f)))
                    .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[PaintInMap] Failed to scan custom stamps folder: {ex.Message}");
                return false;
            }

            var currentSet = new HashSet<string>(files, StringComparer.OrdinalIgnoreCase);
            bool changed = false;

            foreach (string stalePath in _cache.Keys.Where(k => !currentSet.Contains(k)).ToList())
            {
                if (_cache.TryGetValue(stalePath, out var stale))
                    retiredDefinitions.Add(stale.Def);
                _cache.Remove(stalePath);
                changed = true;
            }

            var usedNames = new HashSet<string>(reservedNames, StringComparer.OrdinalIgnoreCase);

            foreach (string filePath in files)
            {
                try
                {
                    DateTime mtime = File.GetLastWriteTimeUtc(filePath);
                    string baseName = Path.GetFileNameWithoutExtension(filePath).Trim();
                    if (string.IsNullOrEmpty(baseName))
                        baseName = "Custom";

                    string uniqueName = MakeUniqueName(baseName, usedNames);

                    if (_cache.TryGetValue(filePath, out var existing))
                    {
                        if (existing.LastWriteUtc == mtime)
                        {
                            if (!string.Equals(existing.Def.Name, uniqueName, StringComparison.OrdinalIgnoreCase))
                            {
                                existing.Def.Name = uniqueName;
                                changed = true;
                            }
                            usedNames.Add(existing.Def.Name);
                            customStamps.Add(existing.Def);
                            continue;
                        }

                        retiredDefinitions.Add(existing.Def);
                        _cache.Remove(filePath);
                        changed = true;
                    }

                    StampDefinition? loaded = LoadStampFromFile(filePath, uniqueName);
                    if (loaded == null) continue;

                    usedNames.Add(loaded.Name);
                    _cache[filePath] = (mtime, loaded);
                    customStamps.Add(loaded);
                    changed = true;
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[PaintInMap] Could not load custom stamp '{Path.GetFileName(filePath)}': {ex.Message}");
                }
            }

            if (changed && customStamps.Count > 0)
                MelonLogger.Msg($"[PaintInMap] Loaded {customStamps.Count} custom stamp(s) from PaintInMap_Stamps.");

            return changed;
        }

        private static string MakeUniqueName(string baseName, HashSet<string> usedNames)
        {
            if (!usedNames.Contains(baseName))
                return baseName;

            string withTag = $"{baseName} (Custom)";
            if (!usedNames.Contains(withTag))
                return withTag;

            int suffix = 2;
            while (usedNames.Contains($"{baseName} ({suffix})"))
                suffix++;
            return $"{baseName} ({suffix})";
        }

        private static StampDefinition? LoadStampFromFile(string filePath, string stampName)
        {
            byte[] bytes = File.ReadAllBytes(filePath);
            if (bytes.Length == 0) return null;

            var srcTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(srcTex, bytes))
                    return null;

                int srcW = srcTex.width;
                int srcH = srcTex.height;
                if (srcW <= 0 || srcH <= 0)
                    return null;

                float downscale = Math.Min(1f, (float)MaxStampDimension / Math.Max(srcW, srcH));
                int dstW = Math.Max(1, (int)MathF.Round(srcW * downscale));
                int dstH = Math.Max(1, (int)MathF.Round(srcH * downscale));

                Color32[]? topDown = ReadTopDownPixelsScaled(srcTex, dstW, dstH);
                if (topDown == null) return null;

                AnalyzeCustomBitmap(topDown, out bool preserveOriginalColors, out bool convertDarkToWhiteMask);
                if (convertDarkToWhiteMask)
                {
                    for (int i = 0; i < topDown.Length; i++)
                    {
                        byte a = topDown[i].a;
                        topDown[i] = a == 0 ? new Color32(0, 0, 0, 0) : new Color32(255, 255, 255, a);
                    }
                }

                return new StampDefinition(stampName, topDown, dstW, dstH, preserveOriginalColors);
            }
            finally
            {
                UnityEngine.Object.Destroy(srcTex);
            }
        }

        private static Color32[]? ReadTopDownPixelsScaled(Texture2D source, int dstW, int dstH)
        {
            RenderTexture? prev = RenderTexture.active;
            RenderTexture? rt = null;
            Texture2D? readable = null;
            try
            {
                rt = RenderTexture.GetTemporary(dstW, dstH, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;

                readable = new Texture2D(dstW, dstH, TextureFormat.RGBA32, false);
                readable.ReadPixels(new Rect(0, 0, dstW, dstH), 0, 0);
                readable.Apply(false);

                var bottomUp = readable.GetPixels32();
                var topDown = new Color32[dstW * dstH];
                for (int y = 0; y < dstH; y++)
                {
                    int srcRow = (dstH - 1 - y) * dstW;
                    int dstRow = y * dstW;
                    for (int x = 0; x < dstW; x++)
                        topDown[dstRow + x] = bottomUp[srcRow + x];
                }
                return topDown;
            }
            catch
            {
                return null;
            }
            finally
            {
                RenderTexture.active = prev;
                if (readable != null)
                    UnityEngine.Object.Destroy(readable);
                if (rt != null)
                    RenderTexture.ReleaseTemporary(rt);
            }
        }

        private static void AnalyzeCustomBitmap(Color32[] pixels, out bool preserveOriginalColors, out bool convertDarkToWhiteMask)
        {
            int transparentCount = 0;
            int opaqueCount = 0;
            int darkMonoCount = 0;
            int coloredCount = 0;

            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 p = pixels[i];
                if (p.a < 200) transparentCount++;
                if (p.a < 32) continue;

                opaqueCount++;
                int maxC = Math.Max(p.r, Math.Max(p.g, p.b));
                int minC = Math.Min(p.r, Math.Min(p.g, p.b));
                int chroma = maxC - minC;

                if (chroma >= 28)
                    coloredCount++;
                else if (maxC <= 64)
                    darkMonoCount++;
            }

            bool hasTransparentBackground = transparentCount > pixels.Length * 0.05f;
            bool isMonochrome = opaqueCount > 0 && coloredCount <= opaqueCount * 0.1f;

            if (hasTransparentBackground && isMonochrome)
            {
                preserveOriginalColors = false;
                convertDarkToWhiteMask = darkMonoCount >= opaqueCount * 0.75f;
            }
            else
            {
                preserveOriginalColors = true;
                convertDarkToWhiteMask = false;
            }
        }
    }
}
