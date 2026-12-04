using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Procedural mip-less UI surface textures providing recessed socket bevels, portrait contrast scrims,
    /// soft radial bloom halos, and atmospheric lobby backdrop gradients without external asset bloat.
    /// </summary>
    internal static class HudSurfaceTextures
    {
        static Texture2D socketVignette;
        static Texture2D portraitScrim;
        static Texture2D radialBloom;
        static Texture2D lobbyBackdropScrim;

        public static Texture2D SocketVignette => socketVignette != null ? socketVignette : (socketVignette = BuildSocketVignette(64));
        public static Texture2D PortraitScrim => portraitScrim != null ? portraitScrim : (portraitScrim = BuildPortraitScrim(96));
        public static Texture2D RadialBloom => radialBloom != null ? radialBloom : (radialBloom = BuildRadialBloom(96));
        public static Texture2D LobbyBackdropScrim => lobbyBackdropScrim != null ? lobbyBackdropScrim : (lobbyBackdropScrim = BuildLobbyScrim(256, 64));

        static Texture2D CreateUiTexture(int w, int h, string name)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            return tex;
        }

        static Texture2D BuildSocketVignette(int size)
        {
            var tex = CreateUiTexture(size, size, "HudSocketVignette");
            var pixels = new Color32[size * size];
            float inv = 1f / (size - 1);

            for (int y = 0; y < size; y++)
            {
                float ny = y * inv; // 0 = bottom, 1 = top in Texture2D
                for (int x = 0; x < size; x++)
                {
                    float nx = x * inv;
                    float edgeDist = Mathf.Min(Mathf.Min(nx, 1f - nx), Mathf.Min(ny, 1f - ny));

                    // Recessed inner shadow around edges + subtle bottom darkening for keycap/counter legibility
                    float edgeShadow = Mathf.Clamp01(1f - edgeDist / 0.16f);
                    edgeShadow *= edgeShadow * 0.62f;
                    float bottomShade = Mathf.Clamp01((0.30f - ny) / 0.30f) * 0.42f;
                    float cornerDist = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.5f, 0.5f));
                    float radial = Mathf.Clamp01((cornerDist - 0.38f) / 0.34f) * 0.28f;

                    // Crisp 1px inner top highlight just inside the outer border
                    bool innerTopRim = y == size - 2 && x >= 2 && x <= size - 3;
                    if (innerTopRim)
                    {
                        pixels[y * size + x] = new Color32(255, 250, 236, 48);
                    }
                    else
                    {
                        float darkA = Mathf.Clamp01(Mathf.Max(edgeShadow, Mathf.Max(bottomShade, radial)));
                        pixels[y * size + x] = new Color32(4, 6, 11, (byte)Mathf.RoundToInt(darkA * 255f));
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        static Texture2D BuildPortraitScrim(int size)
        {
            var tex = CreateUiTexture(size, size, "HudPortraitScrim");
            var pixels = new Color32[size * size];
            float inv = 1f / (size - 1);

            for (int y = 0; y < size; y++)
            {
                float ny = y * inv;
                for (int x = 0; x < size; x++)
                {
                    float nx = x * inv;
                    float bottomGrad = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0.44f - ny) / 0.44f)) * 0.84f;
                    float topGrad = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((ny - 0.82f) / 0.18f)) * 0.32f;
                    float edgeDist = Mathf.Min(Mathf.Min(nx, 1f - nx), Mathf.Min(ny, 1f - ny));
                    float rim = Mathf.Clamp01(1f - edgeDist / 0.08f) * 0.36f;
                    float alpha = Mathf.Clamp01(Mathf.Max(bottomGrad, Mathf.Max(topGrad, rim)));
                    pixels[y * size + x] = new Color32(6, 8, 14, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        static Texture2D BuildRadialBloom(int size)
        {
            var tex = CreateUiTexture(size, size, "HudRadialBloom");
            var pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float falloff = Mathf.Clamp01(1f - d);
                    falloff = falloff * falloff * (3f - 2f * falloff);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(falloff * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        static Texture2D BuildLobbyScrim(int w, int h)
        {
            var tex = CreateUiTexture(w, h, "HudLobbyScrim");
            var pixels = new Color32[w * h];
            float invW = 1f / (w - 1);
            float invH = 1f / (h - 1);

            for (int y = 0; y < h; y++)
            {
                float ny = y * invH; // 0 = bottom, 1 = top
                // Bottom dock shelf gradient (bottom 28% of screen) + light top vignette
                float bottomDock = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0.30f - ny) / 0.30f)) * 0.88f;
                float topEdge = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((ny - 0.84f) / 0.16f)) * 0.42f;

                for (int x = 0; x < w; x++)
                {
                    float nx = x * invW;
                    // Left editorial menu gradient (left 34% of screen) + soft right showcase backing
                    float leftEditorial = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0.34f - nx) / 0.30f)) * 0.86f;
                    float rightCallout = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((nx - 0.68f) / 0.32f))
                        * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((ny - 0.42f) / 0.32f)) * 0.52f;

                    float alpha = Mathf.Clamp01(1f - (1f - leftEditorial) * (1f - bottomDock) * (1f - topEdge) * (1f - rightCallout));
                    pixels[y * w + x] = new Color32(5, 8, 15, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }
    }
}
