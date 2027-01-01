using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Alice.Platform
{
    /// <summary>
    /// 창의 좌우 가장자리에 실제로 보이는 화면 색과 클릭을 받을 창을 읽는다. Windows 빌드에서만 동작한다.
    /// 뒤 화면이 바뀌어도 결과가 흔들리지 않도록 창 바로 뒤에 단색 판을 깐다.
    /// </summary>
    public sealed class ScreenProbe : IDisposable
    {
        private const int Rows = 8;
        private const int Tolerance = 24;
        private const uint InvalidColor = 0xFFFFFFFF;

        private readonly IntPtr _window;
        private readonly Vector2Int[] _points;
        private IntPtr _backdrop;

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

            _backdrop = CreateWindowEx(WsExTopmost | WsExToolWindow | WsExNoActivate, "STATIC", "", WsPopup | SsWhiteRect,
                rect.Left, rect.Top, width, height, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            if (_backdrop == IntPtr.Zero) throw new InvalidOperationException("점검용 판을 만들지 못했습니다.");
            SetWindowPos(_backdrop, window, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoActivate | SwpShowWindow);
            BackdropColor = ToColor(GetSysColor(ColorWindow));
#endif
        }

        public int Count => _points.Length;

        /// <summary>창이 투명하면 보여야 하는 뒤 판의 색.</summary>
        public Color32 BackdropColor { get; }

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
                    if (c != InvalidColor) colors[i] = ToColor(c);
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

        public void Dispose()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (_backdrop != IntPtr.Zero) DestroyWindow(_backdrop);
#endif
            _backdrop = IntPtr.Zero;
        }

        private static Color32 ToColor(uint c)
        {
            return new Color32((byte)c, (byte)(c >> 8), (byte)(c >> 16), 255);
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private const uint WsPopup = 0x80000000;
        private const uint SsWhiteRect = 0x6;
        private const uint WsExTopmost = 0x8;
        private const uint WsExToolWindow = 0x80;
        private const uint WsExNoActivate = 0x08000000;
        private const uint SwpNoSize = 0x1;
        private const uint SwpNoMove = 0x2;
        private const uint SwpNoActivate = 0x10;
        private const uint SwpShowWindow = 0x40;
        private const int ColorWindow = 5;

        [DllImport("user32.dll", EntryPoint = "CreateWindowExW", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateWindowEx(uint exStyle, string className, string title, uint style,
            int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr parameter);

        [DllImport("user32.dll")]
        private static extern bool DestroyWindow(IntPtr window);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

        [DllImport("user32.dll")]
        private static extern uint GetSysColor(int index);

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
