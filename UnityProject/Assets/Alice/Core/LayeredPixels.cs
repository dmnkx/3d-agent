using System;

namespace Alice.Core
{
    /// <summary>
    /// 렌더링 결과를 Windows 투명 창(UpdateLayeredWindow)이 받는 형식으로 바꾼다.
    /// 입력은 아래 줄부터 저장된 sRGB RGBA, 출력은 위 줄부터 저장된 알파 곱 BGRA다.
    /// </summary>
    public static class LayeredPixels
    {
        private const int BytesPerPixel = 4;
        private static readonly float[] EdgeScale = BuildEdgeScale();

        public static void Convert(byte[] source, byte[] destination, int width, int height)
        {
            var stride = width * BytesPerPixel;
            if (source.Length < stride * height || destination.Length < stride * height)
                throw new ArgumentException("버퍼가 이미지보다 작습니다.");

            for (var row = 0; row < height; row++)
            {
                var from = (height - 1 - row) * stride;
                var to = row * stride;
                for (var end = to + stride; to < end; to += BytesPerPixel, from += BytesPerPixel)
                {
                    var alpha = source[from + 3];
                    destination[to] = Premultiply(source[from + 2], alpha);
                    destination[to + 1] = Premultiply(source[from + 1], alpha);
                    destination[to + 2] = Premultiply(source[from], alpha);
                    destination[to + 3] = alpha;
                }
            }
        }

        private static byte Premultiply(byte value, byte alpha)
        {
            if (alpha == 255) return value;
            return (byte)Math.Min(alpha, (int)(value * EdgeScale[alpha] + 0.5f));
        }

        // 렌더러는 선형 공간에서 알파를 곱한 뒤 sRGB로 저장하지만 Windows는 sRGB 값에 곱한 결과를 기대한다.
        // 그대로 넘기면 윤곽이 밝게 번지므로 그 차이만큼 줄인다.
        private static float[] BuildEdgeScale()
        {
            var scale = new float[256];
            for (var i = 0; i < scale.Length; i++) scale[i] = (float)Math.Pow(i / 255.0, 1.0 - 1.0 / 2.2);
            return scale;
        }
    }
}
