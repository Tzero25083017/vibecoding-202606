using System;
using UnityEngine;

namespace WordRpg.Magic
{
    /// <summary>One bounded pixel canvas for all particles, rings and animation frames.</summary>
    public class PixelMagicEffect : MonoBehaviour
    {
        private MagicVisualSettings settings;
        private MagicVisualStage stage;
        private Texture2D texture;
        private Sprite sprite;
        private SpriteRenderer canvas;
        private Color32[] pixels;
        private Color32[] core;
        private int coreWidth;
        private int coreHeight;
        private Color32[][] impact;
        private int[] impactWidths;
        private float charge = 1f;
        private float age;
        private int lastFrame = -1;
        private Vector2 direction = Vector2.right;

        public static GameObject Create(MagicVisualSettings settings, MagicVisualStage stage)
        {
            GameObject root = settings.effectPrefab != null
                ? Instantiate(settings.effectPrefab)
                : new GameObject("Pixel Magic");
            root.name = settings.element + " " + settings.rarity + " " + stage;
            PixelMagicEffect effect = root.GetComponent<PixelMagicEffect>();
            if (effect == null) effect = root.AddComponent<PixelMagicEffect>();
            effect.Initialize(settings, stage);
            return root;
        }

        public void SetCharge(float value)
        {
            charge = Mathf.Clamp01(value);
            lastFrame = -1;
        }

        public void SetDirection(Vector3 value)
        {
            if (value.sqrMagnitude > 0.001f) direction = new Vector2(value.x, value.y).normalized;
        }

        private Color32[] ReadSprite(Sprite source)
        {
            if (source == null) return Array.Empty<Color32>();
            Rect rect = source.rect;
            Color[] colors = source.texture.GetPixels((int)rect.x, (int)rect.y, (int)rect.width, (int)rect.height);
            Color32[] result = new Color32[colors.Length];
            for (int i = 0; i < colors.Length; i++) result[i] = colors[i];
            return result;
        }

        private void Initialize(MagicVisualSettings value, MagicVisualStage visualStage)
        {
            settings = value;
            settings.canvasSize = Mathf.Clamp(value.canvasSize, 24, 128);
            settings.particleCount = Mathf.Clamp(value.particleCount, 0, 128);
            settings.logicalPixelsPerUnit = Mathf.Max(1f, value.logicalPixelsPerUnit);
            stage = visualStage;
            pixels = new Color32[settings.canvasSize * settings.canvasSize];
            texture = new Texture2D(settings.canvasSize, settings.canvasSize, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.name = "Runtime Pixel Magic Canvas";
            sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * 0.5f, 100f);
            GameObject visual = new GameObject("Pixel Canvas");
            visual.transform.SetParent(transform, false);
            visual.transform.localScale = Vector3.one * (100f / settings.logicalPixelsPerUnit);
            canvas = visual.AddComponent<SpriteRenderer>();
            canvas.sprite = sprite;
            canvas.sortingOrder = stage == MagicVisualStage.Impact ? 12 : 9;
            core = ReadSprite(settings.coreSprite);
            coreWidth = settings.coreSprite != null ? (int)settings.coreSprite.rect.width : 0;
            coreHeight = settings.coreSprite != null ? (int)settings.coreSprite.rect.height : 0;
            int count = stage == MagicVisualStage.Impact && settings.impactFrames != null ? settings.impactFrames.Length : 0;
            impact = new Color32[count][];
            impactWidths = new int[count];
            for (int i = 0; i < count; i++)
            {
                Sprite frame = settings.impactFrames[i];
                impact[i] = ReadSprite(frame);
                impactWidths[i] = frame != null ? (int)frame.rect.width : 0;
            }
            RenderFrame(0);
        }

        private void LateUpdate()
        {
            if (texture == null) return;
            age += Time.deltaTime;
            float fps = stage == MagicVisualStage.Impact
                ? Mathf.Max(settings.framesPerSecond, 8f / Mathf.Max(0.01f, settings.impactLifetime))
                : settings.framesPerSecond;
            int frame = Mathf.FloorToInt(age * Mathf.Max(1f, fps));
            Vector3 position = transform.position;
            float ppu = settings.logicalPixelsPerUnit;
            canvas.transform.position = new Vector3(Mathf.Round(position.x * ppu) / ppu,
                Mathf.Round(position.y * ppu) / ppu, position.z);
            if (frame == lastFrame) return;
            RenderFrame(frame);
        }

        private void RenderFrame(int frame)
        {
            lastFrame = frame;
            Array.Clear(pixels, 0, pixels.Length);
            if (stage == MagicVisualStage.Impact) DrawImpact(frame);
            else DrawMagic(frame);
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
        }

        private void DrawMagic(int frame)
        {
            int level = stage == MagicVisualStage.Charge ? Mathf.CeilToInt(charge * 4f) : 4;
            if (level <= 0) return;
            float progress = level / 4f;
            int radius = Mathf.RoundToInt((5f + settings.sizeMultiplier * 3f) * progress);
            if (coreWidth > 0)
            {
                int limit = level == 4 ? 100 : radius;
                Blit(core, coreWidth, coreHeight, limit, stage == MagicVisualStage.Flight ? Mathf.FloorToInt(frame * settings.rotationSpeed / 4f) % 4 : 0);
            }
            else Disc(0, 0, radius, settings.orange);
            // Fixed palette bands and square flame tongues preserve the same pixel size at every tier.
            int tongues = 3 + (int)settings.rarity;
            for (int i = 0; i < tongues; i++)
            {
                int x = -radius + 2 + i * Mathf.Max(2, radius * 2 / tongues);
                int h = 2 + ((frame * 7 + i * 5) % 5);
                for (int j = 0; j < h; j++) Pixel(x + (j / 3), radius - 1 + j, j > h - 2 ? settings.yellow : settings.orange);
            }

            int ringCount = Mathf.Min(settings.ringCount, Mathf.FloorToInt(settings.ringCount * progress + 0.25f));
            for (int ring = 0; ring < ringCount; ring++)
            {
                float rotation = frame * settings.rotationSpeed * 0.04f * (ring % 2 == 0 ? 1 : -1);
                int ringRadius = radius + 5 + ring * 5;
                for (int i = 0; i < 72; i++)
                {
                    if ((i + frame + ring) % 9 > 5) continue;
                    float angle = i * Mathf.PI * 2f / 72f + rotation;
                    int r = ringRadius + ((i / 6 + frame / 2) % 2);
                    int x = Mathf.RoundToInt(Mathf.Cos(angle) * r);
                    int y = Mathf.RoundToInt(Mathf.Sin(angle) * r * 0.72f);
                    Pixel(x, y, i % 3 == 0 ? settings.yellow : settings.orange);
                    Pixel(x, y + 1, settings.red);
                }
            }

            int count = Mathf.RoundToInt(settings.particleCount * progress);
            for (int i = 0; i < count; i++)
            {
                float angle = i * 2.399963f + frame * 0.12f;
                int r = radius + 3 + (i * 7 % (8 + ringCount * 4));
                int x = Mathf.RoundToInt(Mathf.Cos(angle) * r);
                int y = Mathf.RoundToInt(Mathf.Sin(angle) * r);
                Pixel(x, y, i % 4 == 0 ? settings.highlight : settings.yellow);
                if (i % 5 == 0) Pixel(x + 1, y, settings.orange);
            }
            if (stage == MagicVisualStage.Flight)
            {
                for (int layer = 0; layer < settings.trailLayers; layer++)
                for (int i = 0; i < settings.trailLength; i++)
                {
                    int x = Mathf.RoundToInt(-direction.x * (radius + i));
                    int y = Mathf.RoundToInt(-direction.y * (radius + i)) +
                        Mathf.RoundToInt(Mathf.Sin((i + frame) * 0.6f + layer * 2f) * (layer + 1));
                    if ((i + frame + layer) % 4 != 0)
                        Pixel(x, y, layer % 2 == 0 ? settings.orange : settings.red);
                }
            }
            if (settings.rarity == MagicRarity.SSR)
            {
                int outer = radius + 20;
                for (int i = 0; i < 12; i++)
                {
                    float angle = i * Mathf.PI / 6f + frame * 0.035f;
                    int x = Mathf.RoundToInt(Mathf.Cos(angle) * outer);
                    int y = Mathf.RoundToInt(Mathf.Sin(angle) * outer);
                    Pixel(x, y, settings.highlight);
                    Pixel(x - 1, y, settings.yellow);
                    Pixel(x + 1, y, settings.yellow);
                    Pixel(x, y + 1, settings.yellow);
                    Pixel(x, y - 1, settings.orange);
                }
            }
        }

        private void DrawImpact(int frame)
        {
            float t = Mathf.Clamp01(age / Mathf.Max(0.01f, settings.impactLifetime));
            int index = Mathf.Min(7, Mathf.FloorToInt(t * 8));
            if (impact.Length > index && impactWidths[index] > 0)
                Blit(impact[index], impactWidths[index], impact[index].Length / impactWidths[index], 1000);
            for (int ring = 0; ring < settings.shockwaveLayers; ring++)
            {
                int radius = Mathf.RoundToInt(5 + t * (18 + ring * 5));
                for (int i = 0; i < 90; i++)
                {
                    if (t > 0.65f && (i + frame) % 3 == 0) continue;
                    float angle = i * Mathf.PI * 2f / 90f;
                    Pixel(Mathf.RoundToInt(Mathf.Cos(angle) * radius),
                        Mathf.RoundToInt(Mathf.Sin(angle) * radius * 0.65f),
                        ring % 2 == 0 ? settings.yellow : settings.orange);
                }
            }
        }

        private void Blit(Color32[] source, int width, int height, int radius, int quarterTurns = 0)
        {
            int startX = -width / 2;
            int startY = -height / 2;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                Color32 color = source[y * width + x];
                int px = startX + x;
                int py = startY + y;
                if (color.a > 0 && px * px + py * py <= radius * radius)
                {
                    for (int turn = 0; turn < quarterTurns; turn++) { int oldX = px; px = -py; py = oldX; }
                    Pixel(px, py, color);
                }
            }
        }

        private void Disc(int x, int y, int radius, Color32 color)
        {
            for (int py = -radius; py <= radius; py++)
            for (int px = -radius; px <= radius; px++)
                if (px * px + py * py <= radius * radius) Pixel(x + px, y + py, color);
        }

        private void Pixel(int x, int y, Color32 color)
        {
            x += settings.canvasSize / 2;
            y += settings.canvasSize / 2;
            if (x < 0 || y < 0 || x >= settings.canvasSize || y >= settings.canvasSize) return;
            pixels[y * settings.canvasSize + x] = color;
        }

        private void OnDestroy()
        {
            if (sprite != null) Destroy(sprite);
            if (texture != null) Destroy(texture);
        }
    }
}
