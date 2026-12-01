namespace PaintInMap.Drawing
{
    /// <summary>
    /// Procedural charcoal-style map stamp icons matching The Long Dark's map symbols
    /// plus classic Paint shapes. Rendered at 128x128 and auto-trimmed for crystal clarity at all sizes.
    /// </summary>
    public static class DrawStamps
    {
        private const int IconSize = 128;
        private static readonly Color32 White = new(255, 255, 255, 255);

        /// <summary>Create the full list of built-in charcoal preset stamps</summary>
        public static List<StampDefinition> CreateBuiltInStamps()
        {
            return new List<StampDefinition>
            {
                Build("House",    DrawHouse),
                Build("Deer",     DrawDeer),
                Build("Wolf",     DrawWolf),
                Build("Rabbit",   DrawRabbit),
                Build("Bear",     DrawBear),
                Build("Moose",    DrawMoose),
                Build("Campfire", DrawFire),
                Build("Cave",     DrawCave),
                Build("Fishing",  DrawFish),

                Build("Vehicle",  DrawCar),
                Build("Corpse",   DrawCorpse),
                Build("Rope",     DrawRope),
                Build("Lookout",  DrawTower),
                Build("Tree",     DrawTree),
                Build("Plant",    DrawPlant),
                Build("Cache",    DrawCache),
                Build("Shelter",  DrawShelter),
                Build("Vista",    DrawVista),

                Build("Danger",   DrawSkull),
                Build("Arrow",    DrawArrow),
                Build("Cross",    DrawCross),
                Build("Circle",   DrawCircle),
                Build("Star",     DrawStar),
                Build("Triangle", DrawTriangle),
                Build("Square",   DrawSquare),
                Build("Question", DrawQuestion),
                Build("Alert",    DrawExclamation),

                // In-game spray paint symbols
                Build("Clothing",     DrawClothing),
                Build("Avoid",        DrawAvoid),
                Build("Go Here",      DrawGoHere),
                Build("Hazard",       DrawHazard),
                Build("Searched",     DrawSearched),
                Build("Firestarting", DrawFirestarting),
                Build("First Aid",    DrawFirstAid),
                Build("Food & Drink", DrawFoodDrink),
                Build("Hunting",      DrawHunting),
                Build("Materials",    DrawMaterials),
                Build("Tools",        DrawTools),
            };
        }

        private static StampDefinition Build(string name, Action<DrawingCanvas, int, int, int, Color32> drawer)
        {
            var canvas = new DrawingCanvas(IconSize, IconSize);
            int center = IconSize / 2;
            drawer(canvas, center, center, IconSize - 16, White);
            Color32[] mask = canvas.ExportTopDownPixels();
            UnityEngine.Object.Destroy(canvas.Texture);
            return new StampDefinition(name, mask, IconSize, IconSize);
        }

        private static void DrawHouse(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            int h = s / 2;
            int roofBase = cy - 8;
            c.DrawLine(cx, cy - h, cx - h, roofBase, 5, col);
            c.DrawLine(cx, cy - h, cx + h, roofBase, 5, col);
            c.DrawLine(cx - h - 4, roofBase, cx + h + 4, roofBase, 5, col);
            c.FillRect(cx + h / 3, cy - h + 8, 10, 20, col);
            c.DrawRect(cx - h + 12, roofBase, s - 24, h + 8, 6, col);
            c.FillRect(cx - 8, cy + 8, 16, h - 8, col);
        }

        private static void DrawDeer(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            int h = s / 2;
            c.DrawCircle(cx, cy + 12, 16, col);
            c.DrawCircle(cx, cy + 24, 10, col);
            c.DrawLine(cx - 12, cy + 4, cx - 28, cy - 4, 4, col);
            c.DrawLine(cx + 12, cy + 4, cx + 28, cy - 4, 4, col);
            c.DrawLine(cx - 8, cy - 2, cx - 28, cy - h + 4, 4, col);
            c.DrawLine(cx - 18, cy - 20, cx - 8, cy - h + 8, 3, col);
            c.DrawLine(cx - 22, cy - 26, cx - 36, cy - 32, 3, col);
            c.DrawLine(cx + 8, cy - 2, cx + 28, cy - h + 4, 4, col);
            c.DrawLine(cx + 18, cy - 20, cx + 8, cy - h + 8, 3, col);
            c.DrawLine(cx + 22, cy - 26, cx + 36, cy - 32, 3, col);
        }

        private static void DrawWolf(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.FillRect(cx - 24, cy - 8, 40, 22, col);
            c.DrawCircle(cx + 24, cy - 16, 14, col);
            c.DrawLine(cx + 32, cy - 18, cx + 46, cy - 14, 6, col);
            c.DrawLine(cx + 18, cy - 28, cx + 14, cy - 44, 4, col);
            c.DrawLine(cx + 26, cy - 28, cx + 28, cy - 42, 4, col);
            c.DrawLine(cx - 24, cy - 4, cx - 44, cy + 8, 4, col);
            c.DrawLine(cx - 20, cy + 12, cx - 24, cy + 40, 4, col);
            c.DrawLine(cx - 8, cy + 12, cx - 6, cy + 40, 4, col);
            c.DrawLine(cx + 12, cy + 12, cx + 10, cy + 40, 4, col);
            c.DrawLine(cx + 20, cy + 12, cx + 26, cy + 40, 4, col);
        }

        private static void DrawRabbit(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.DrawCircle(cx - 6, cy + 16, 20, col);
            c.DrawCircle(cx + 12, cy - 6, 14, col);
            c.DrawLine(cx + 8, cy - 18, cx - 2, cy - 46, 4, col);
            c.DrawLine(cx + 16, cy - 18, cx + 12, cy - 46, 4, col);
            c.DrawCircle(cx - 28, cy + 24, 8, col);
            c.DrawLine(cx + 10, cy + 8, cx + 20, cy + 34, 4, col);
        }

        private static void DrawBear(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.DrawCircle(cx - 8, cy, 26, col);
            c.DrawCircle(cx + 12, cy - 6, 22, col);
            c.DrawCircle(cx + 34, cy + 2, 14, col);
            c.DrawCircle(cx + 26, cy - 14, 6, col);
            c.DrawCircle(cx + 38, cy - 12, 6, col);
            c.DrawLine(cx - 22, cy + 20, cx - 24, cy + 44, 6, col);
            c.DrawLine(cx - 6, cy + 20, cx - 6, cy + 44, 6, col);
            c.DrawLine(cx + 16, cy + 16, cx + 16, cy + 44, 6, col);
            c.DrawLine(cx + 28, cy + 16, cx + 30, cy + 44, 6, col);
        }

        private static void DrawMoose(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.DrawCircle(cx, cy + 16, 14, col);
            c.DrawCircle(cx, cy + 30, 10, col);
            c.DrawLine(cx - 10, cy + 4, cx - 36, cy - 8, 4, col);
            c.DrawCircle(cx - 32, cy - 20, 12, col);
            c.DrawLine(cx - 42, cy - 28, cx - 48, cy - 42, 4, col);
            c.DrawLine(cx - 32, cy - 32, cx - 32, cy - 46, 4, col);
            c.DrawLine(cx - 22, cy - 28, cx - 18, cy - 42, 4, col);

            c.DrawLine(cx + 10, cy + 4, cx + 36, cy - 8, 4, col);
            c.DrawCircle(cx + 32, cy - 20, 12, col);
            c.DrawLine(cx + 42, cy - 28, cx + 48, cy - 42, 4, col);
            c.DrawLine(cx + 32, cy - 32, cx + 32, cy - 46, 4, col);
            c.DrawLine(cx + 22, cy - 28, cx + 18, cy - 42, 4, col);
        }

        private static void DrawFire(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.DrawLine(cx - 36, cy + 40, cx + 36, cy + 24, 4, col);
            c.DrawLine(cx - 36, cy + 24, cx + 36, cy + 40, 4, col);
            c.DrawLine(cx, cy - 48, cx - 22, cy + 8, 4, col);
            c.DrawLine(cx, cy - 48, cx + 22, cy + 8, 4, col);
            c.DrawLine(cx - 22, cy + 8, cx - 8, cy + 24, 4, col);
            c.DrawLine(cx + 22, cy + 8, cx + 8, cy + 24, 4, col);
            c.DrawLine(cx - 24, cy - 16, cx - 32, cy + 12, 4, col);
            c.DrawLine(cx + 24, cy - 16, cx + 32, cy + 12, 4, col);
            c.DrawCircle(cx, cy + 6, 10, col);
        }

        private static void DrawCave(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            int h = s / 2;
            for (int deg = 0; deg <= 180; deg += 2)
            {
                float rad = deg * Mathf.Deg2Rad;
                int x = cx + (int)(Mathf.Cos(rad) * h * 0.9f);
                int y = cy + 24 - (int)(Mathf.Sin(rad) * h * 1.0f);
                c.DrawCircle(x, y, 4, col);
            }
            c.DrawLine(cx - h, cy + 24, cx + h, cy + 24, 4, col);
            for (int deg = 0; deg <= 180; deg += 2)
            {
                float rad = deg * Mathf.Deg2Rad;
                int x = cx + (int)(Mathf.Cos(rad) * 22f);
                int y = cy + 24 - (int)(Mathf.Sin(rad) * 28f);
                c.DrawLine(x, cy + 24, x, y, 2, col);
            }
        }

        private static void DrawFish(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            for (int dx = -30; dx <= 22; dx++)
            {
                float t = (dx + 4f) / 28f;
                int ry = (int)(20f * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t)));
                c.DrawLine(cx + dx, cy - ry, cx + dx, cy + ry, 2, col);
            }
            c.DrawLine(cx + 22, cy, cx + 44, cy - 22, 4, col);
            c.DrawLine(cx + 22, cy, cx + 44, cy + 22, 4, col);
            c.DrawLine(cx + 44, cy - 22, cx + 44, cy + 22, 4, col);
            c.DrawCircle(cx - 18, cy - 4, 4, col, true);
        }

        private static void DrawCar(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.DrawRect(cx - 42, cy, 84, 26, 5, col);
            c.DrawLine(cx - 28, cy, cx - 16, cy - 22, 4, col);
            c.DrawLine(cx - 16, cy - 22, cx + 20, cy - 22, 4, col);
            c.DrawLine(cx + 20, cy - 22, cx + 32, cy, 4, col);
            c.DrawCircleOutline(cx - 24, cy + 30, 11, 5, col);
            c.DrawCircleOutline(cx + 24, cy + 30, 11, 5, col);
        }

        private static void DrawCorpse(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.DrawCircleOutline(cx, cy - 28, 14, 5, col);
            c.DrawLine(cx, cy - 14, cx, cy + 16, 4, col);
            c.DrawLine(cx - 24, cy - 2, cx + 24, cy + 6, 4, col);
            c.DrawLine(cx, cy + 16, cx - 20, cy + 42, 4, col);
            c.DrawLine(cx, cy + 16, cx + 20, cy + 42, 4, col);
        }

        private static void DrawRope(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.DrawLine(cx - 40, cy - 32, cx + 12, cy - 32, 5, col);
            c.DrawLine(cx + 12, cy - 32, cx + 36, cy + 40, 5, col);
            c.FillRect(cx - 8, cy - 44, 10, 14, col);
            c.DrawLine(cx - 2, cy - 36, cx - 2, cy + 44, 4, col);
            c.DrawCircle(cx - 2, cy - 8, 6, col);
            c.DrawCircle(cx - 2, cy + 16, 6, col);
            c.DrawCircle(cx - 2, cy + 40, 6, col);
        }

        private static void DrawTower(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.DrawLine(cx - 28, cy - 28, cx, cy - 46, 4, col);
            c.DrawLine(cx + 28, cy - 28, cx, cy - 46, 4, col);
            c.DrawRect(cx - 24, cy - 28, 48, 20, 5, col);
            c.DrawLine(cx - 18, cy - 8, cx - 30, cy + 44, 4, col);
            c.DrawLine(cx + 18, cy - 8, cx + 30, cy + 44, 4, col);
            c.DrawLine(cx - 22, cy + 4, cx + 26, cy + 32, 3, col);
            c.DrawLine(cx + 22, cy + 4, cx - 26, cy + 32, 3, col);
        }

        private static void DrawTree(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.FillRect(cx - 6, cy + 24, 12, 24, col);
            c.DrawTriangle(cx, cy - 24, 48, col, 4);
            c.DrawTriangle(cx, cy - 2, 60, col, 4);
            c.DrawTriangle(cx, cy + 18, 72, col, 4);
        }

        private static void DrawPlant(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.DrawLine(cx, cy + 40, cx, cy - 32, 4, col);
            c.DrawLine(cx, cy + 12, cx - 26, cy - 6, 4, col);
            c.DrawLine(cx, cy + 12, cx + 26, cy - 6, 4, col);
            c.DrawLine(cx, cy - 8, cx - 22, cy - 26, 4, col);
            c.DrawLine(cx, cy - 8, cx + 22, cy - 26, 4, col);
            c.DrawCircle(cx, cy - 36, 8, col);
            c.DrawCircle(cx - 28, cy - 10, 6, col);
            c.DrawCircle(cx + 28, cy - 10, 6, col);
        }

        private static void DrawCache(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.DrawCircle(cx - 20, cy + 28, 14, col);
            c.DrawCircle(cx + 20, cy + 28, 14, col);
            c.DrawCircle(cx, cy + 24, 16, col);
            c.DrawCircle(cx - 10, cy + 4, 12, col);
            c.DrawCircle(cx + 10, cy + 4, 12, col);
            c.DrawCircle(cx, cy - 16, 10, col);
        }

        private static void DrawShelter(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.DrawLine(cx, cy - 36, cx - 44, cy + 36, 5, col);
            c.DrawLine(cx, cy - 36, cx + 44, cy + 36, 5, col);
            c.DrawLine(cx - 44, cy + 36, cx + 44, cy + 36, 5, col);
            c.DrawLine(cx, cy - 36, cx, cy + 36, 3, col);
        }

        private static void DrawVista(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            for (int deg = 0; deg <= 180; deg += 3)
            {
                float r = deg * Mathf.Deg2Rad;
                int x = cx + (int)(Mathf.Cos(r) * 44f);
                int yUp = cy - (int)(Mathf.Sin(r) * 24f);
                int yDn = cy + (int)(Mathf.Sin(r) * 24f);
                c.DrawCircle(x, yUp, 3, col);
                c.DrawCircle(x, yDn, 3, col);
            }
            c.DrawCircleOutline(cx, cy, 16, 5, col);
            c.DrawCircle(cx, cy, 6, col);
        }

        private static void DrawSkull(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.DrawCircleOutline(cx, cy - 8, 28, 5, col);
            c.DrawCircle(cx - 10, cy - 10, 6, col);
            c.DrawCircle(cx + 10, cy - 10, 6, col);
            c.DrawRect(cx - 16, cy + 16, 32, 20, 5, col);
            c.DrawLine(cx - 6, cy + 16, cx - 6, cy + 36, 3, col);
            c.DrawLine(cx + 6, cy + 16, cx + 6, cy + 36, 3, col);
        }

        private static void DrawArrow(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            // Bold, high-contrast up-right arrow filling the full frame
            c.DrawLine(cx - 40, cy + 40, cx + 36, cy - 36, 6, col);
            c.DrawLine(cx + 36, cy - 36, cx - 4, cy - 36, 6, col);
            c.DrawLine(cx + 36, cy - 36, cx + 36, cy + 4, 6, col);
        }

        private static void DrawCross(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.DrawLine(cx - 36, cy - 36, cx + 36, cy + 36, 6, col);
            c.DrawLine(cx - 36, cy + 36, cx + 36, cy - 36, 6, col);
        }

        private static void DrawCircle(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.DrawCircleOutline(cx, cy, 44, 7, col);
        }

        private static void DrawStar(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            float r = 46f;
            for (int i = 0; i < 5; i++)
            {
                float a1 = (i * 72 - 90) * Mathf.Deg2Rad;
                float a2 = ((i + 2) * 72 - 90) * Mathf.Deg2Rad;
                c.DrawLine(
                    cx + (int)(Mathf.Cos(a1) * r), cy + (int)(Mathf.Sin(a1) * r),
                    cx + (int)(Mathf.Cos(a2) * r), cy + (int)(Mathf.Sin(a2) * r),
                    5, col);
            }
        }

        private static void DrawTriangle(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.DrawTriangle(cx, cy, 86, col, 5);
        }

        private static void DrawSquare(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.DrawRect(cx - 40, cy - 40, 80, 80, 7, col);
        }

        private static void DrawQuestion(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            for (int deg = -30; deg <= 200; deg += 3)
            {
                float rad = deg * Mathf.Deg2Rad;
                int px = cx + (int)(Mathf.Cos(rad) * 20f);
                int py = cy - 18 - (int)(Mathf.Sin(rad) * 20f);
                c.DrawCircle(px, py, 5, col);
            }
            c.DrawLine(cx + 16, cy - 8, cx, cy + 8, 5, col);
            c.DrawLine(cx, cy + 8, cx, cy + 20, 5, col);
            c.DrawCircle(cx, cy + 36, 6, col);
        }

        private static void DrawExclamation(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.FillRect(cx - 7, cy - 42, 14, 56, col);
            c.DrawCircle(cx, cy + 34, 8, col);
        }

        private static void DrawPolyline(DrawingCanvas c, (int x, int y)[] pts, int radius, Color32 col, bool closed = false)
        {
            for (int i = 0; i < pts.Length - 1; i++)
                c.DrawLine(pts[i].x, pts[i].y, pts[i + 1].x, pts[i + 1].y, radius, col);

            if (closed && pts.Length > 2)
                c.DrawLine(pts[^1].x, pts[^1].y, pts[0].x, pts[0].y, radius, col);
        }

        private static float DistToSegment(float px, float py, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax;
            float dy = by - ay;
            float lenSq = dx * dx + dy * dy;
            float t = lenSq > 0.0001f ? Math.Clamp(((px - ax) * dx + (py - ay) * dy) / lenSq, 0f, 1f) : 0f;
            float rx = px - (ax + t * dx);
            float ry = py - (ay + t * dy);
            return MathF.Sqrt(rx * rx + ry * ry);
        }

        private static void DrawClothing(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            DrawPolyline(c, new[]
            {
                (cx - 12, cy - 36),
                (cx - 38, cy - 36),
                (cx - 38, cy - 12),
                (cx - 24, cy - 12),
                (cx - 28, cy + 38),
                (cx + 28, cy + 38),
                (cx + 24, cy - 12),
                (cx + 38, cy - 12),
                (cx + 38, cy - 36),
                (cx + 12, cy - 36),
                (cx + 6,  cy - 28),
                (cx - 6,  cy - 28),
            }, 5, col, closed: true);
        }

        private static void DrawAvoid(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.DrawCircleOutline(cx, cy + 16, 24, 7, col);
            c.DrawLine(cx, cy + 40, cx, cy - 42, 4, col);
            c.DrawLine(cx, cy - 42, cx - 20, cy - 22, 4, col);
            c.DrawLine(cx, cy - 42, cx + 20, cy - 22, 4, col);
        }

        private static void DrawGoHere(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.DrawLine(cx, cy + 40, cx, cy - 40, 5, col);
            c.DrawLine(cx, cy - 40, cx - 28, cy - 10, 5, col);
            c.DrawLine(cx, cy - 40, cx + 28, cy - 10, 5, col);
        }

        private static void DrawHazard(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            // Upper W-wave
            DrawPolyline(c, new[]
            {
                (cx - 36, cy - 30),
                (cx - 18, cy - 10),
                (cx,      cy - 26),
                (cx + 18, cy - 10),
                (cx + 36, cy - 30)
            }, 4, col);

            // Lower M-wave
            DrawPolyline(c, new[]
            {
                (cx - 38, cy + 30),
                (cx - 18, cy + 10),
                (cx,      cy + 26),
                (cx + 18, cy + 10),
                (cx + 38, cy + 30)
            }, 4, col);
        }

        private static void DrawSearched(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.DrawLine(cx - 30, cy - 38, cx + 30, cy + 38, 5, col);
            c.DrawLine(cx + 30, cy - 38, cx - 30, cy + 38, 5, col);
        }

        private static void DrawFirestarting(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            DrawPolyline(c, new[]
            {
                (cx,      cy + 40),
                (cx + 26, cy + 34),
                (cx + 34, cy + 14),
                (cx + 24, cy - 4),
                (cx + 8,  cy - 18),
                (cx + 10, cy - 42),
                (cx - 6,  cy - 28),
                (cx - 4,  cy - 10),
                (cx - 18, cy - 2),
                (cx - 32, cy + 14),
                (cx - 26, cy + 34)
            }, 5, col, closed: true);
        }

        private static void DrawFirstAid(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            float ax = cx - 18f, ay = cy + 18f;
            float bx = cx + 18f, by = cy - 18f;
            const float outerR = 23f;
            const float innerR = 14f;

            for (int y = cy - 48; y <= cy + 48; y++)
            {
                for (int x = cx - 48; x <= cx + 48; x++)
                {
                    float d = DistToSegment(x, y, ax, ay, bx, by);
                    if (d <= outerR && d >= innerR)
                        c.SetPixel(x, y, col);
                }
            }

            c.DrawLine(cx - 15, cy - 15, cx + 15, cy + 15, 4, col);
        }

        private static void DrawFoodDrink(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            const float rx = 28f;
            const float ry = 11f;
            int topY = cy - 26;
            int botY = cy + 24;

            for (int deg = 0; deg < 360; deg += 2)
            {
                float r = deg * Mathf.Deg2Rad;
                int x = cx + (int) MathF.Round(MathF.Cos(r) * rx);
                int y = topY + (int) MathF.Round(MathF.Sin(r) * ry);
                c.DrawCircle(x, y, 4, col);
            }

            c.DrawLine(cx - (int)rx, topY, cx - (int)rx, botY, 4, col);
            c.DrawLine(cx + (int)rx, topY, cx + (int)rx, botY, 4, col);

            for (int deg = 0; deg <= 180; deg += 2)
            {
                float r = deg * Mathf.Deg2Rad;
                int x = cx + (int) MathF.Round(MathF.Cos(r) * rx);
                int y = botY + (int) MathF.Round(MathF.Sin(r) * ry);
                c.DrawCircle(x, y, 4, col);
            }
        }

        private static void DrawHunting(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            c.DrawLine(cx - 42, cy, cx - 10, cy, 4, col);
            DrawPolyline(c, new[]
            {
                (cx - 10, cy),
                (cx + 16, cy - 24),
                (cx + 42, cy),
                (cx + 16, cy + 24)
            }, 4, col, closed: true);
        }

        private static void DrawMaterials(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            DrawPolyline(c, new[]
            {
                (cx,      cy - 36),
                (cx - 38, cy + 32),
                (cx + 38, cy + 32)
            }, 5, col, closed: true);
            c.DrawCircle(cx, cy + 12, 7, col);
        }

        private static void DrawTools(DrawingCanvas c, int cx, int cy, int s, Color32 col)
        {
            // Diagonal handle going up-right into the hammer head wall
            c.DrawLine(cx - 34, cy + 34, cx, cy, 5, col);

            // Hollow mallet head rotated 45 degrees centered around (cx + 12, cy - 12)
            float hx = cx + 12f;
            float hy = cy - 12f;
            const float invSqrt2 = 0.70710678f;

            for (int y = cy - 48; y <= cy + 48; y++)
            {
                for (int x = cx - 48; x <= cx + 48; x++)
                {
                    float dx = x - hx;
                    float dy = y - hy;
                    // u along top-left <-> bottom-right, v along handle axis
                    float u = MathF.Abs((dx + dy) * invSqrt2);
                    float v = MathF.Abs((dx - dy) * invSqrt2);
                    if (u <= 28f && v <= 16f && !(u <= 17f && v <= 6f))
                        c.SetPixel(x, y, col);
                }
            }
        }
    }
}
