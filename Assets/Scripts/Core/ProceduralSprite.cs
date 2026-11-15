using UnityEngine;

namespace HillyWings
{
    // 플레이스홀더 아트용 범용 런타임 도형→텍스처 헬퍼(임포트 에셋 없음).
    // 규약: pixelsPerUnit = 1, 즉 텍스처 픽셀 1개 = 월드 유닛 1 —
    // 텍스처 크기를 월드 유닛 단위로 직접 추론 가능(다른 곳에서 쓰는 canvas-space 반지름과 일치).
    public static class ProceduralSprite
    {
        public static Sprite CreateCircle(int diameter, Color color) => CreateEllipse(diameter, diameter, color);

        public static Sprite CreateEllipse(int width, int height, Color color)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            float rx = width / 2f, ry = height / 2f;
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = (x + 0.5f - rx) / rx;
                    float dy = (y + 0.5f - ry) / ry;
                    pixels[y * width + x] = (dx * dx + dy * dy <= 1f) ? color : Color.clear;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 1f);
        }
    }
}
