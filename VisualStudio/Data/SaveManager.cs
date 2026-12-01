using System.IO;
using System.Text.Json;

namespace PaintInMap.Data
{
    /// <summary>
    /// Handles saving and loading drawing data (freehand PNG + high-res placed stamps) per save slot and region.
    /// </summary>
    public class SaveManager
    {
        private static readonly Dictionary<string, string> LegacyStampAliases = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Дом"] = "House", ["Олень"] = "Deer", ["Волк"] = "Wolf", ["Заяц"] = "Rabbit",
            ["Медведь"] = "Bear", ["Лось"] = "Moose", ["Костёр"] = "Campfire", ["Пещера"] = "Cave",
            ["Рыбалка"] = "Fishing", ["Машина"] = "Vehicle", ["Труп"] = "Corpse", ["Верёвка"] = "Rope",
            ["Вышка"] = "Lookout", ["Дерево"] = "Tree", ["Растение"] = "Plant", ["Тайник"] = "Cache",
            ["Укрытие"] = "Shelter", ["Обзор"] = "Vista", ["Опасность"] = "Danger", ["Стрелка"] = "Arrow",
            ["Крест"] = "Cross", ["Круг"] = "Circle", ["Звезда"] = "Star", ["Треугольник"] = "Triangle",
            ["Квадрат"] = "Square", ["Вопрос"] = "Question", ["Внимание"] = "Alert"
        };

        private readonly string _baseDirectory;

        /// <summary>Constructor - ensures the base drawings directory exists</summary>
        public SaveManager()
        {
            string modDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? ".";
            _baseDirectory = Path.Combine(modDir, "PaintInMap_Drawings");

            if (!Directory.Exists(_baseDirectory))
            {
                Directory.CreateDirectory(_baseDirectory);
                MelonLogger.Msg($"[PaintInMap] Created save directory: {_baseDirectory}");
            }
        }

        /// <summary>Save the current canvas, highlight layer, placed stamps, and text labels for a given save slot and region</summary>
        public void SaveDrawing(
            string saveSlot,
            string regionName,
            DrawingCanvas canvas,
            DrawingCanvas highlightCanvas,
            List<PlacedStamp> placedStamps,
            List<PlacedTextLabel> textLabels)
        {
            if (string.IsNullOrEmpty(regionName)) return;

            try
            {
                string filePath = GetSaveFilePath(saveSlot, regionName);
                string? dir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                bool hasCanvas = !canvas.IsEmpty();
                bool hasHighlight = !highlightCanvas.IsEmpty();
                if (!hasCanvas && !hasHighlight && placedStamps.Count == 0 && textLabels.Count == 0)
                {
                    if (File.Exists(filePath))
                        File.Delete(filePath);
                    return;
                }

                var serializedStamps = new List<PlacedStampSaveData>(placedStamps.Count);
                foreach (var st in placedStamps)
                {
                    byte[]? customPng = st.ExportCustomPng();
                    serializedStamps.Add(new PlacedStampSaveData
                    {
                        StampName = st.StampName,
                        NormX = st.NormX,
                        NormY = st.NormY,
                        Size = st.Size,
                        Rotation = st.Rotation,
                        CustomPngBase64 = customPng != null ? Convert.ToBase64String(customPng) : null
                    });
                }

                var serializedLabels = new List<PlacedTextSaveData>(textLabels.Count);
                foreach (var lbl in textLabels)
                {
                    if (string.IsNullOrWhiteSpace(lbl.Text))
                        continue;

                    serializedLabels.Add(new PlacedTextSaveData
                    {
                        Text = lbl.Text,
                        NormX = lbl.NormX,
                        NormY = lbl.NormY,
                        FontSize = lbl.FontSize
                    });
                }

                var saveData = new DrawingSaveData
                {
                    SceneName = regionName,
                    CanvasDataBase64 = hasCanvas ? Convert.ToBase64String(canvas.ToPNG()) : "",
                    HighlightDataBase64 = hasHighlight ? Convert.ToBase64String(highlightCanvas.ToPNG()) : "",
                    Width = canvas.Width,
                    Height = canvas.Height,
                    ModVersion = BuildInfo.Version,
                    Stamps = serializedStamps,
                    TextLabels = serializedLabels
                };

                string json = JsonSerializer.Serialize(saveData, new JsonSerializerOptions
                {
                    WriteIndented = false
                });

                File.WriteAllText(filePath, json);
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[PaintInMap] Failed to save drawing for {saveSlot}/{regionName}: {ex.Message}");
            }
        }

        /// <summary>Load saved canvas, highlight layer, placed stamps, and text labels for a given save slot and region</summary>
        public void LoadDrawing(
            string saveSlot,
            string regionName,
            DrawingCanvas canvas,
            DrawingCanvas highlightCanvas,
            List<PlacedStamp> targetStamps,
            List<PlacedTextLabel> targetTextLabels,
            IReadOnlyList<StampDefinition> availableDefinitions)
        {
            if (string.IsNullOrEmpty(regionName)) return;

            string filePath = GetSaveFilePath(saveSlot, regionName);
            if (!File.Exists(filePath))
                return;

            try
            {
                string json = File.ReadAllText(filePath);
                var saveData = JsonSerializer.Deserialize<DrawingSaveData>(json);
                if (saveData == null) return;

                if (!string.IsNullOrEmpty(saveData.CanvasDataBase64))
                {
                    byte[] pngData = Convert.FromBase64String(saveData.CanvasDataBase64);
                    canvas.LoadFromPNG(pngData);
                }

                if (!string.IsNullOrEmpty(saveData.HighlightDataBase64))
                {
                    byte[] hlData = Convert.FromBase64String(saveData.HighlightDataBase64);
                    highlightCanvas.LoadFromPNG(hlData);
                }

                if (saveData.Stamps != null && saveData.Stamps.Count > 0)
                {
                    var lookup = new Dictionary<string, StampDefinition>(StringComparer.OrdinalIgnoreCase);
                    foreach (var def in availableDefinitions)
                    {
                        if (!lookup.ContainsKey(def.Name))
                            lookup[def.Name] = def;
                    }

                    foreach (var stData in saveData.Stamps)
                    {
                        string resolvedName = LegacyStampAliases.TryGetValue(stData.StampName, out var alias)
                            ? alias
                            : stData.StampName;

                        if (!lookup.TryGetValue(resolvedName, out var def))
                            continue;

                        var placed = new PlacedStamp(def, stData.NormX, stData.NormY, stData.Size, stData.Rotation);
                        if (!string.IsNullOrEmpty(stData.CustomPngBase64))
                        {
                            placed.LoadCustomPng(Convert.FromBase64String(stData.CustomPngBase64));
                        }
                        targetStamps.Add(placed);
                    }
                }

                if (saveData.TextLabels != null && saveData.TextLabels.Count > 0)
                {
                    foreach (var lblData in saveData.TextLabels)
                    {
                        if (string.IsNullOrWhiteSpace(lblData.Text))
                            continue;

                        float size = lblData.FontSize >= 2f
                            ? Math.Clamp(lblData.FontSize, 2f, 80f)
                            : 16f;
                        targetTextLabels.Add(new PlacedTextLabel(lblData.Text, lblData.NormX, lblData.NormY, size));
                    }
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[PaintInMap] Failed to load drawing for {saveSlot}/{regionName}: {ex.Message}");
            }
        }

        private string GetSaveFilePath(string saveSlot, string regionName)
        {
            string safeSlot = SanitizeName(string.IsNullOrEmpty(saveSlot) ? "default" : saveSlot);
            string safeRegion = SanitizeName(regionName);
            return Path.Combine(_baseDirectory, safeSlot, $"{safeRegion}.json");
        }

        private static string SanitizeName(string value)
        {
            return string.Join("_", value.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries));
        }
    }
}
