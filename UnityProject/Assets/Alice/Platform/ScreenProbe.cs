using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Alice.Platform
{
    /// <summary>창의 좌우 가장자리에 실제로 보이는 화면 색을 읽는다. Windows 빌드에서만 동작한다.</summary>
    public sealed class ScreenProbe
    {
        private const int Rows = 8;
        private const int Tolerance = 24;
        private const uint InvalidColor = 0xFFFFFFFF;

        private readonly Vector2Int[] _points;

        private ScreenProbe(Vector2Int[] points)
        {
            _points = points;
        }

        public int Count => _points.Length;

        /// <summary>지금 창이 있는 자리를 기억한다. 지원하지 않는 환경이면 null이다.</summary>
        public static ScreenProbe Create()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            var window = FindWindow("UnityWndClass", Application.productName);
            var origin = new Point();
            if (window == IntPtr.Zero || !GetClientRect(window, out var client) || !ClientToScreen(window, ref origin))
                return null;

            // 왼쪽 위에는 버튼이, 가운데에는 아바타가 있으므로 피한다.
            var points = new Vector2Int[Rows * 2];
            for (var row = 0; row < Rows; row++)
            {
                var y = origin.Y + Mathf.RoundToInt(client.Bottom * Mathf.Lerp(0.25f, 0.95f, row / (Rows - 1f)));
                points[row * 2] = new Vector2Int(origin.X + Mathf.RoundToInt(client.Right * 0.03f), y);
                points[row * 2 + 1] = new Vector2Int(origin.X + Mathf.RoundToInt(client.Right * 0.97f), y);
            }

            return new ScreenProbe(points);
#else
            return null;
#endif
        }

        /// <summary>기억한 자리의 현재 화면 색. 화면 밖이면 null이 들어간다.</summary>
        public Color32?[] Read()
        {
            var colors = new Color32?[_points.Length];
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            var screen = GetDC(IntPtr.Zero);
            try
            {
                for (var i = 0; i < _points.Length; i++)
                {
                    var c = GetPixel(screen, _points[i].x, _points[i].y);
                    if (c != InvalidColor) colors[i] = new Color32((byte)c, (byte)(c >> 8), (byte)(c >> 16), 255);
                }
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, screen);
            }
#endif
            return colors;
        }

        public static int CountMatches(Color32?[] a, Color32?[] b)
        {
            var matches = 0;
            for (var i = 0; i < a.Length; i++)
            {
                if (!(a[i] is Color32 x) || !(b[i] is Color32 y)) continue;
                if (Math.Abs(x.r - y.r) <= Tolerance && Math.Abs(x.g - y.g) <= Tolerance &&
                    Math.Abs(x.b - y.b) <= Tolerance) matches++;
            }

            return matches;
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [StructLayout(LayoutKind.Sequential)]
        private struct Point
        {
            public int X, Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ClientRect
        {
            public int Left, Top, Right, Bottom;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string className, string title);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr window, out ClientRect rect);

        [DllImport("user32.dll")]
        private static extern bool ClientToScreen(IntPtr window, ref Point point);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr window);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr window, IntPtr dc);

        [DllImport("gdi32.dll")]
        private static extern uint GetPixel(IntPtr dc, int x, int y);
#endif
    }
}
