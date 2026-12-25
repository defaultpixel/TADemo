using UnityEngine;

namespace GeminiGames.Diablo
{
    public static class DiabloProceduralAssets
    {
        private static float Smoothstep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        public static Texture2D CreateCobblestoneTexture(int size = 512)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "T_Diablo_Cobblestone",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            var colors = new Color[size * size];
            int tilesX = 8;
            int tilesY = 8;
            float tileW = size / (float)tilesX;
            float tileH = size / (float)tilesY;

            for (int y = 0; y < size; y++)
            {
                int row = Mathf.FloorToInt(y / tileH);
                float rowFrac = (y - row * tileH) / tileH;
                float xOffset = (row % 2 == 0) ? 0f : tileW * 0.5f;

                for (int x = 0; x < size; x++)
                {
                    float sx = (x + xOffset) % size;
                    int col = Mathf.FloorToInt(sx / tileW);
                    float colFrac = (sx - col * tileW) / tileW;

                    float edgeDistX = Mathf.Min(colFrac, 1f - colFrac);
                    float edgeDistY = Mathf.Min(rowFrac, 1f - rowFrac);
                    float edge = Mathf.Min(edgeDistX, edgeDistY);

                    float seed = Mathf.Sin((col * 12.9898f + row * 78.233f)) * 43758.5453f;
                    float tileRand = seed - Mathf.Floor(seed);
                    float micro = Mathf.PerlinNoise(x * 0.08f + 13.7f, y * 0.08f + 5.1f);
                    float grit = Mathf.PerlinNoise(x * 0.28f + 41.2f, y * 0.28f + 17.9f);

                    // Dark wet gothic slate stones
                    float mortarMask = Smoothstep01(0.03f, 0.085f, edge);
                    float tone = Mathf.Lerp(0.16f, 0.30f, tileRand * 0.55f + micro * 0.35f + grit * 0.1f);
                    Color stone = new Color(tone * 0.94f, tone * 0.95f, tone * 1.06f, 1f);
                    Color mortar = new Color(0.04f, 0.038f, 0.05f, 1f);
                    colors[y * size + x] = Color.Lerp(mortar, stone, mortarMask);
                }
            }

            tex.SetPixels(colors);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D CreateRuneCircleTexture(int size = 512)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "T_Diablo_AltarRune",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var colors = new Color[size * size];
            float half = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);

                    float ring1 = 1f - Smoothstep01(0.015f, 0.035f, Mathf.Abs(r - 0.92f));
                    float ring2 = 1f - Smoothstep01(0.01f, 0.025f, Mathf.Abs(r - 0.72f));
                    float ring3 = 1f - Smoothstep01(0.012f, 0.028f, Mathf.Abs(r - 0.42f));

                    // 6-point star geometric lines
                    float starMask = 0f;
                    for (int k = 0; k < 3; k++)
                    {
                        float a = k * Mathf.PI / 3f;
                        float d = Mathf.Abs(dx * Mathf.Cos(a) + dy * Mathf.Sin(a));
                        float line = 1f - Smoothstep01(0.009f, 0.022f, d);
                        if (r < 0.72f && r > 0.14f) starMask = Mathf.Max(starMask, line * 0.8f);
                    }

                    // Rune ticks between ring1 and ring2
                    float ticks = 0f;
                    if (r > 0.74f && r < 0.90f)
                    {
                        float seg = Mathf.Abs(Mathf.Sin(ang * 12f));
                        ticks = seg > 0.82f ? 0.75f : 0f;
                    }

                    float glow = Mathf.Clamp01(ring1 + ring2 + ring3 + starMask + ticks);
                    float alpha = glow * (r <= 0.98f ? 1f : 0f);
                    colors[y * size + x] = new Color(1.0f, 0.34f, 0.08f, alpha);
                }
            }

            tex.SetPixels(colors);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D CreateRadialGlowTexture(int size = 128)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "T_Diablo_Glow",
                wrapMode = TextureWrapMode.Clamp
            };
            var colors = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float a = Mathf.Pow(1f - d, 2.2f);
                    colors[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(colors);
            tex.Apply(false);
            return tex;
        }

        public static Texture2D CreateCracksTexture(int size = 512)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "T_Diablo_Cracks",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var colors = new Color[size * size];
            float half = size * 0.5f;
            int rays = 14;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);

                    float radialFalloff = 1f - Smoothstep01(0.18f, 0.96f, r);
                    float coreGlow = (1f - Smoothstep01(0.05f, 0.40f, r)) * 0.92f;

                    float crack = 0f;
                    for (int k = 0; k < rays; k++)
                    {
                        float baseA = (k / (float)rays) * Mathf.PI * 2f + Mathf.Sin(k * 12.7f) * 0.16f;
                        float zig = Mathf.Sin(r * 16f + k * 4.3f) * 0.055f + Mathf.Cos(r * 29f + k * 7.1f) * 0.025f;
                        float da = Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, (baseA + zig) * Mathf.Rad2Deg) * Mathf.Deg2Rad);
                        float width = Mathf.Lerp(0.07f, 0.015f, r);
                        float line = 1f - Smoothstep01(width * 0.25f, width, da);
                        float rayLen = 0.65f + (Mathf.Sin(k * 43.1f) * 0.5f + 0.5f) * 0.30f;
                        float mask = r < rayLen ? 1f : 0f;
                        crack = Mathf.Max(crack, line * mask * radialFalloff);
                    }

                    // Inner fractured ring
                    float ring = (1f - Smoothstep01(0.015f, 0.055f, Mathf.Abs(r - 0.38f + Mathf.Sin(ang * 8f) * 0.04f))) * 0.72f;
                    float intensity = Mathf.Clamp01(Mathf.Max(coreGlow, Mathf.Max(crack, ring)));
                    Color col = Color.Lerp(new Color(0.95f, 0.28f, 0.04f, 1f), new Color(1.0f, 0.86f, 0.38f, 1f), intensity);
                    col.a = intensity;
                    colors[y * size + x] = col;
                }
            }
            tex.SetPixels(colors);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D CreateGlobeMaskTexture(int size = 256)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "T_Diablo_GlobeMask",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var colors = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = 1f - Smoothstep01(0.95f, 1.0f, r);
                    // Subtle spherical shading
                    float shade = Mathf.Lerp(1.0f, 0.42f, Smoothstep01(0.35f, 0.96f, r));
                    colors[y * size + x] = new Color(shade, shade, shade, edge);
                }
            }
            tex.SetPixels(colors);
            tex.Apply(false);
            return tex;
        }

        public static Texture2D CreateGlobeRingTexture(int size = 256)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "T_Diablo_GlobeRing",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var colors = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);

                    // Ornate dark-iron & aged-bronze bezel
                    float ringOuter = Smoothstep01(0.84f, 0.87f, r) * (1f - Smoothstep01(0.98f, 1.0f, r));
                    float highlight = (1f - Smoothstep01(0.01f, 0.03f, Mathf.Abs(r - 0.91f))) * 0.65f;
                    // Glass specular arc top-left
                    float specDist = Mathf.Sqrt((dx + 0.34f) * (dx + 0.34f) + (dy - 0.36f) * (dy - 0.36f));
                    float spec = (1f - Smoothstep01(0.08f, 0.28f, specDist)) * 0.35f * (r < 0.84f ? 1f : 0f);

                    Color bezel = Color.Lerp(new Color(0.24f, 0.19f, 0.12f, 1f), new Color(0.76f, 0.58f, 0.30f, 1f), highlight);
                    Color outCol = new Color(bezel.r, bezel.g, bezel.b, ringOuter);
                    if (spec > outCol.a)
                    {
                        outCol = new Color(1f, 0.96f, 0.88f, spec);
                    }
                    colors[y * size + x] = outCol;
                }
            }
            tex.SetPixels(colors);
            tex.Apply(false);
            return tex;
        }

        public static Texture2D CreateHotAIconTexture(int size = 128)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var colors = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x / (float)size) * 2f - 1f;
                    float v = (y / (float)size) * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    // Fiery golden background glow
                    Color bg = Color.Lerp(new Color(0.68f, 0.22f, 0.04f, 1f), new Color(0.10f, 0.05f, 0.04f, 1f), Mathf.Clamp01(r * 0.9f));
                    // Tilted Warhammer silhouette
                    float ang = -0.58f;
                    float rx = u * Mathf.Cos(ang) - v * Mathf.Sin(ang);
                    float ry = u * Mathf.Sin(ang) + v * Mathf.Cos(ang);
                    bool handle = Mathf.Abs(rx) < 0.08f && ry > -0.68f && ry < 0.36f;
                    bool head = Mathf.Abs(rx) < 0.44f && ry > 0.14f && ry < 0.54f;
                    bool band = Mathf.Abs(rx) < 0.48f && Mathf.Abs(ry - 0.34f) < 0.06f;
                    if (head || band) bg = new Color(1.0f, 0.84f, 0.36f, 1f);
                    else if (handle) bg = new Color(0.76f, 0.54f, 0.26f, 1f);
                    colors[y * size + x] = bg;
                }
            }
            tex.SetPixels(colors);
            tex.Apply(false);
            return tex;
        }

        public static Material CreateLitMaterial(string name, Color color, float metallic = 0.2f, float smoothness = 0.35f, Color? emission = null, Texture2D baseMap = null, Vector2? tiling = null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = Shader.Find("Standard");
            var mat = new Material(s) { name = name };
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            if (baseMap != null)
            {
                mat.SetTexture("_BaseMap", baseMap);
                if (tiling.HasValue) mat.SetTextureScale("_BaseMap", tiling.Value);
            }
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            }
            return mat;
        }
    }
}
