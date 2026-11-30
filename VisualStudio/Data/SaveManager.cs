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

        /// <summary>Save the current canvas and placed stamps for a given save slot and region</summary>
        public void SaveDrawing(string saveSlot, string regionName, DrawingCanvas canvas, List<PlacedStamp> placedStamps)
        {
            if (string.IsNullOrEmpty(regionName)) return;

            try
            {
                string filePath = GetSaveFilePath(saveSlot, regionName);
                string? dir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                bool hasCanvas = !canvas.IsEmpty();
                if (!hasCanvas && placedStamps.Count == 0)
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
                        CustomPngBase64 = customPng != null ? Convert.ToBase64String(customPng) : null
                    });
                }

                var saveData = new DrawingSaveData
                {
                    SceneName = regionName,
                    CanvasDataBase64 = hasCanvas ? Convert.ToBase64String(canvas.ToPNG()) : "",
                    Width = canvas.Width,
                    Height = canvas.Height,
                    ModVersion = BuildInfo.Version,
                    Stamps = serializedStamps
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

        /// <summary>Load saved canvas and placed stamps for a given save slot and region</summary>
        public void LoadDrawing(
            string saveSlot,
            string regionName,
            DrawingCanvas canvas,
            List<PlacedStamp> targetStamps,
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

                        var placed = new PlacedStamp(def, stData.NormX, stData.NormY, stData.Size);
                        if (!string.IsNullOrEmpty(stData.CustomPngBase64))
                        {
                            placed.LoadCustomPng(Convert.FromBase64String(stData.CustomPngBase64));
                        }
                        targetStamps.Add(placed);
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
