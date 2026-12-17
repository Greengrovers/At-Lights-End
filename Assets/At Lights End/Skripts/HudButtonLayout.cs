using System;
using UnityEngine;

namespace AtLightsEnd
{
    [Serializable]
    public sealed class HudButtonLayout
    {
        [Tooltip("Horizontal distance from the screen edge to the center of the sprite.")]
        [Range(0f, 960f)] public float distanceFromSide = 224f;
        [Tooltip("Vertical distance from the bottom of the screen to the caption.")]
        [Range(0f, 900f)] public float distanceFromBottom = 26f;
        [Tooltip("Length of the longest sprite edge. The proportions are preserved.")]
        [Range(24f, 600f)] public float spriteSize;
        [Tooltip("Caption size. Long labels can shrink to fit the available space.")]
        [Range(8f, 100f)] public float fontSize = 36f;
        [Tooltip("Sprite position offset in canvas pixels. Positive values move right and up.")]
        public Vector2 spriteOffset;
        [Tooltip("Caption position offset in canvas pixels. Positive values move right and up.")]
        public Vector2 captionOffset;

        public const float CaptionGap = 5f;

        public HudButtonLayout(float spriteSize)
        {
            this.spriteSize = spriteSize;
        }

        public Vector2 CaptionSize(bool rightAligned)
        {
            return new Vector2(rightAligned ? 204f : 420f, rightAligned ? 48f : 96f) * (fontSize / 36f);
        }

        public Rect IconRect(Vector2 spriteDimensions, bool rightAligned)
        {
            Vector2 size = spriteDimensions * (spriteSize / Mathf.Max(1f, spriteDimensions.x, spriteDimensions.y));
            float centerX = rightAligned ? -distanceFromSide : distanceFromSide;
            float bottom = CaptionTop + CaptionGap;
            return new Rect(centerX - size.x * 0.5f, bottom, size.x, size.y);
        }

        public float CaptionTop => distanceFromBottom + 48f * (fontSize / 36f);

        public static Rect VisibleSpriteRect(Sprite source)
        {
            if (source.packed) return source.rect;

            var textureSize = new Vector2(source.texture.width, source.texture.height);
            Vector2 min = textureSize;
            Vector2 max = Vector2.zero;
            // Fit to the imported tight mesh without modifying the source artwork.
            foreach (Vector2 uv in source.uv)
            {
                Vector2 pixel = Vector2.Scale(uv, textureSize);
                min = Vector2.Min(min, pixel);
                max = Vector2.Max(max, pixel);
            }

            const float padding = 4f;
            float left = Mathf.Max(source.rect.xMin, Mathf.Floor(min.x - padding));
            float bottom = Mathf.Max(source.rect.yMin, Mathf.Floor(min.y - padding));
            float right = Mathf.Min(textureSize.x, source.rect.xMax, Mathf.Ceil(max.x + padding));
            float top = Mathf.Min(textureSize.y, source.rect.yMax, Mathf.Ceil(max.y + padding));
            return right > left && top > bottom ? Rect.MinMaxRect(left, bottom, right, top) : source.rect;
        }
    }
}
