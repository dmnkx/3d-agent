using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Alice.Platform
{
    /// <summary>창의 좌우 가장자리에 실제로 보이는 화면 색과 클릭을 받을 창을 읽는다. Windows 빌드에서만 동작한다.</summary>
    public sealed class ScreenProbe
    {
        private const int Rows = 8;
        private const int Tolerance = 24;
        private const uint InvalidColor = 0xFFFFFFFF;

        private readonly IntPtr _window;
        private readonly Vector2Int[] _points;

        internal ScreenProbe(IntPtr window)
        {
            _window = window;
            _points = new Vector2Int[Rows * 2];
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            GetWindowRect(window, out var rect);
            var width = rect.Right - rect.Left;
            var height = rect.Bottom - rect.Top;

            // 가운데에는 아바타가 있으므로 피한다. 앞쪽 절반이 창의 위쪽 절반이다.
            for (var row = 0; row < Rows; row++)
            {
                var y = rect.Top + Mathf.RoundToInt(height * Mathf.Lerp(0.08f, 0.92f, row / (Rows - 1f)));
                _points[row * 2] = new Vector2Int(rect.Left + Mathf.RoundToInt(width * 0.03f), y);
                _points[row * 2 + 1] = new Vector2Int(rect.Left + Mathf.RoundToInt(width * 0.97f), y);
            }
#endif
        }

        public int Count => _points.Length;

        /// <summary>기억한 자리의 현재 화면 색. 화면 밖이면 null이 들어간다.</summary>
        public Color32?[] ReadColors()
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

        /// <summary>start부터 count개 자리 중 이 창이 클릭을 받는 자리의 수.</summary>
        public int CountClickable(int start, int count)
        {
            var clickable = 0;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            for (var i = start; i < start + count; i++)
                if (WindowFromPoint(new Win32Point { X = _points[i].x, Y = _points[i].y }) == _window) clickable++;
#endif
            return clickable;
        }

        public static int CountMatches(Color32?[] a, Color32?[] b, int start, int count)
        {
            var matches = 0;
            for (var i = start; i < start + count; i++)
                if (b[i] is Color32 color && Matches(a[i], color)) matches++;
            return matches;
        }

        public static int CountMatches(Color32?[] a, Color32 color, int start, int count)
        {
            var matches = 0;
            for (var i = start; i < start + count; i++)
                if (Matches(a[i], color)) matches++;
            return matches;
        }

        private static bool Matches(Color32? a, Color32 b)
        {
            return a is Color32 x && Math.Abs(x.r - b.r) <= Tolerance && Math.Abs(x.g - b.g) <= Tolerance &&
                   Math.Abs(x.b - b.b) <= Tolerance;
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr window, out Win32Rect rect);

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(Win32Point point);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr window);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr window, IntPtr dc);

        [DllImport("gdi32.dll")]
        private static extern uint GetPixel(IntPtr dc, int x, int y);
#endif
    }
}
