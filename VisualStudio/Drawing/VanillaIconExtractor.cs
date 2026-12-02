namespace PaintInMap.Drawing
{
    /// <summary>
    /// Extracts real charcoal map icon sprites from Panel_Map's UIAtlas at runtime,
    /// falling back gracefully if atlas access is unavailable.
    /// </summary>
    public static class VanillaIconExtractor
    {
        private static readonly string[] ExcludedKeywords =
        {
            "bg", "frame", "border", "highlight", "button", "bar", "gradient",
            "gamepad", "xbox", "ps4", "ps5", "switch", "key_", "glow", "shadow",
            "line", "divider", "fill", "box", "slider", "check", "tab", "scroll",
            "cursor", "crosshair", "vignette", "panel", "overlay", "hud"
        };

        /// <summary>
        /// Extract vanilla map icons from Panel_Map's icon prefabs.
        /// Returns an empty list if extraction fails or isn't ready.
        /// </summary>
        public static List<StampDefinition> ExtractFromMapPanel(
            Panel_Map panelMap,
            IReadOnlyCollection<string>? reservedNames = null)
        {
            var results = new List<StampDefinition>();
            if (panelMap == null) return results;

            try
            {
                var seenSprites = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var assignmentSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var usedDisplayNames = reservedNames != null
                    ? new HashSet<string>(reservedNames, StringComparer.OrdinalIgnoreCase)
                    : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                if (panelMap.m_SpriteAssignments != null)
                {
                    foreach (string s in panelMap.m_SpriteAssignments)
                    {
                        if (!string.IsNullOrEmpty(s))
                            assignmentSet.Add(s);
                    }
                }

                ExtractFromPrefab(panelMap.m_SmallSpritePrefab, assignmentSet, seenSprites, usedDisplayNames, results);
                ExtractFromPrefab(panelMap.m_BigSpritePrefab, assignmentSet, seenSprites, usedDisplayNames, results);

                if (results.Count > 0)
                    MelonLogger.Msg($"[PaintInMap] Extracted {results.Count} vanilla map icons from game atlas.");
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[PaintInMap] Could not extract vanilla map icons (using built-in presets): {ex.Message}");
            }

            return results;
        }

        private static void ExtractFromPrefab(
            GameObject? prefab,
            HashSet<string> assignmentSet,
            HashSet<string> seenSprites,
            HashSet<string> usedDisplayNames,
            List<StampDefinition> results)
        {
            if (prefab == null) return;

            var mapIcon = prefab.GetComponent<MapIcon>();
            var sprite = mapIcon?.m_MainSprite;
            var atlas = sprite?.atlas;
            var atlasTex = atlas?.texture;
            if (atlas == null || atlasTex == null || atlas.spriteList == null) return;

            Texture2D? readableAtlas = MakeTextureReadable(atlasTex);
            if (readableAtlas == null) return;

            try
            {
                int atlasW = readableAtlas.width;
                int atlasH = readableAtlas.height;

                foreach (var sd in atlas.spriteList)
                {
                    if (sd == null || string.IsNullOrEmpty(sd.name)) continue;
                    if (seenSprites.Contains(sd.name)) continue;

                    if (!IsMapIconCandidate(sd, assignmentSet))
                        continue;

                    int unityY = atlasH - sd.y - sd.height;
                    if (sd.x < 0 || unityY < 0 || sd.x + sd.width > atlasW || unityY + sd.height > atlasH)
                        continue;

                    seenSprites.Add(sd.name);

                    var rawPixels = readableAtlas.GetPixels(sd.x, unityY, sd.width, sd.height);
                    // Convert bottom-up GetPixels into top-down white/grayscale mask preserving alpha
                    var mask = ConvertSpriteToSquareMask(rawPixels, sd.width, sd.height, out int outSize);
                    string displayName = MakeUniqueName(CleanSpriteDisplayName(sd.name), usedDisplayNames);
                    usedDisplayNames.Add(displayName);
                    results.Add(new StampDefinition(displayName, mask, outSize, outSize));
                }
            }
            finally
            {
                UnityEngine.Object.Destroy(readableAtlas);
            }
        }

        private static string MakeUniqueName(string baseName, HashSet<string> usedNames)
        {
            if (string.IsNullOrWhiteSpace(baseName))
                baseName = "Map Icon";
            if (!usedNames.Contains(baseName))
                return baseName;

            string withTag = $"{baseName} (Map)";
            if (!usedNames.Contains(withTag))
                return withTag;

            int suffix = 2;
            while (usedNames.Contains($"{baseName} (Map {suffix})"))
                suffix++;
            return $"{baseName} (Map {suffix})";
        }

        private static bool IsMapIconCandidate(UISpriteData sd, HashSet<string> assignmentSet)
        {
            if (sd.width < 16 || sd.height < 16 || sd.width > 256 || sd.height > 256)
                return false;

            string n = sd.name;

            if (assignmentSet.Contains(n))
                return true;

            if (!(n.StartsWith("ico_Map", StringComparison.OrdinalIgnoreCase) ||
                  n.StartsWith("ico_map", StringComparison.OrdinalIgnoreCase) ||
                  n.Contains("MapIcon", StringComparison.OrdinalIgnoreCase) ||
                  n.Contains("_map_", StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            foreach (string bad in ExcludedKeywords)
            {
                if (n.IndexOf(bad, StringComparison.OrdinalIgnoreCase) >= 0)
                    return false;
            }

            return true;
        }

        private static Color32[] ConvertSpriteToSquareMask(
            Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color> bottomUpPixels,
            int w,
            int h,
            out int squareSize)
        {
            squareSize = Math.Max(w, h);
            var mask = new Color32[squareSize * squareSize];
            int offsetX = (squareSize - w) / 2;
            int offsetY = (squareSize - h) / 2;

            for (int y = 0; y < h; y++)
            {
                int srcRow = (h - 1 - y) * w; // flip bottom-up to top-down
                int dstRow = (offsetY + y) * squareSize + offsetX;
                for (int x = 0; x < w; x++)
                {
                    Color c = bottomUpPixels[srcRow + x];
                    // Convert sprite brightness to uniform light mask so charcoal/UI tinting works evenly
                    float lum = Mathf.Clamp01(0.65f + 0.35f * Mathf.Max(c.r, Mathf.Max(c.g, c.b)));
                    byte v = (byte)(lum * 255f);
                    byte a = (byte)Math.Clamp(c.a * 255f, 0f, 255f);
                    mask[dstRow + x] = new Color32(v, v, v, a);
                }
            }

            return mask;
        }

        private static string CleanSpriteDisplayName(string spriteName)
        {
            string s = spriteName;
            foreach (string prefix in new[] { "ico_Map_", "ico_map_", "ico_Map", "ico_map", "ico_" })
            {
                if (s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    s = s.Substring(prefix.Length);
                    break;
                }
            }
            return s.Replace('_', ' ').Trim();
        }

        private static Texture2D? MakeTextureReadable(Texture source)
        {
            RenderTexture? prev = RenderTexture.active;
            RenderTexture? rt = null;
            try
            {
                rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;

                var readable = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
                readable.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
                readable.Apply(false);
                return readable;
            }
            catch
            {
                return null;
            }
            finally
            {
                RenderTexture.active = prev;
                if (rt != null)
                    RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}
