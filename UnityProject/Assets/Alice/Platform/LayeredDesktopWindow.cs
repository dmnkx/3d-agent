#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Alice.Core;
using AOT;
using UnityEngine;
using UnityEngine.Rendering;

namespace Alice.Platform
{
    /// <summary>
    /// Windows의 상주 창. 카메라 그림을 읽어 와 레이어드 창에 직접 넘긴다.
    /// 그래픽 카드의 화면 출력 경로를 거치지 않으므로 Windows 그래픽 설정이나 드라이버 설정에 영향받지 않는다.
    /// 완전히 투명한 픽셀의 클릭은 Windows가 뒤 창으로 보낸다.
    /// </summary>
    internal sealed class LayeredDesktopWindow : IDisposable
    {
        private const int Width = 360;
        private const int Height = 640;
        private const int Antialiasing = 4;
        private const int MaxPendingReads = 4; // 읽기에 몇 프레임이 걸리므로 2로 줄이면 30fps를 유지하지 못한다.
        private const float FirstFrameTimeoutSeconds = 3f;
        private const string ClassName = "AliceDesktopWindow";

        private static LayeredDesktopWindow _current;
        private static readonly WindowProcedure Procedure = OnMessage;

        private readonly Queue<DesktopCommand> _commands = new Queue<DesktopCommand>();
        private readonly Camera _camera;
        private readonly IntPtr _main;
        private readonly RenderTexture _target;
        private readonly byte[] _pixels = new byte[Width * Height * 4];
        private readonly byte[] _converted = new byte[Width * Height * 4];
        private readonly Color _cameraBackground;
        private IntPtr _window;
        private IntPtr _memoryDc;
        private IntPtr _bitmap;
        private IntPtr _previousBitmap;
        private IntPtr _bits;
        private Win32Point? _dragOffset;
        private int _pendingReads;
        private float _openedAt;
        private bool _visible;
        private bool _disposed;
        private string _error;

        public LayeredDesktopWindow(Camera camera, IntPtr mainWindow)
        {
            _camera = camera;
            _cameraBackground = camera.backgroundColor;
            _main = mainWindow;
            _current = this;
            _target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                antiAliasing = Antialiasing,
            };

            try
            {
                CreateBitmap();
                CreateWindow();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public IntPtr Handle => _window;
        public bool IsTopmost { get; private set; }
        public int PresentedFrames { get; private set; }

        public void Show()
        {
            _error = null;
            PresentedFrames = 0;
            _openedAt = Time.realtimeSinceStartup;
            _visible = true;
            _camera.enabled = false;
            _camera.targetTexture = _target;
            _camera.backgroundColor = Color.clear;
            ShowWindow(_window, SwShowNoActivate);
            SetTopmost(true);
            ShowWindow(_main, SwHide);
        }

        public void Hide()
        {
            if (!_visible) return;
            _visible = false;
            _commands.Clear();
            _camera.targetTexture = null;
            _camera.backgroundColor = _cameraBackground;
            _camera.enabled = true;
            ShowWindow(_main, SwShow);
            SetForegroundWindow(_main);
            ShowWindow(_window, SwHide);
        }

        /// <summary>현재 장면을 그려 창에 반영한다. 화면을 만들 수 없으면 예외를 던진다.</summary>
        public void Render()
        {
            if (!_visible) return;
            if (_error != null) throw new InvalidOperationException(_error);
            if (PresentedFrames == 0 && Time.realtimeSinceStartup - _openedAt > FirstFrameTimeoutSeconds)
                throw new InvalidOperationException("상주 창에 그림을 표시하지 못했습니다.");
            if (_pendingReads >= MaxPendingReads) return;

            _camera.SubmitRenderRequest(new RenderPipeline.StandardRequest { destination = _target });
            _pendingReads++;
            AsyncGPUReadback.Request(_target, 0, OnRead);
        }

        public bool TryTakeCommand(out DesktopCommand command)
        {
            return _commands.TryDequeue(out command);
        }

        public void SetTopmost(bool enabled)
        {
            IsTopmost = enabled;
            SetWindowPos(_window, enabled ? HwndTopmost : HwndNotTopmost, 0, 0, 0, 0,
                SwpNoSize | SwpNoMove | SwpNoActivate);
        }

        public void SetClickThrough(bool enabled)
        {
            var style = GetWindowLongPtr(_window, GwlExStyle).ToInt64();
            style = enabled ? style | WsExTransparent : style & ~WsExTransparent;
            SetWindowLongPtr(_window, GwlExStyle, new IntPtr(style));
        }

        public void MoveBy(int x, int y)
        {
            GetWindowRect(_window, out var rect);
            MoveTo(rect.Left + x, rect.Top + y);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _visible = false;
            if (_window != IntPtr.Zero) DestroyWindow(_window);
            UnregisterClass(ClassName, GetModuleHandle(null));
            if (_memoryDc != IntPtr.Zero)
            {
                SelectObject(_memoryDc, _previousBitmap);
                DeleteObject(_bitmap);
                DeleteDC(_memoryDc);
            }

            if (_camera != null) _camera.targetTexture = null;
            _target.Release();
            UnityEngine.Object.Destroy(_target);
            _current = null;
        }

        private void OnRead(AsyncGPUReadbackRequest request)
        {
            _pendingReads--;
            if (!_visible) return;
            if (request.hasError)
            {
                _error = "아바타 그림을 읽지 못했습니다.";
                return;
            }

            request.GetData<byte>().CopyTo(_pixels);
            LayeredPixels.Convert(_pixels, _converted, Width, Height);
            Marshal.Copy(_converted, 0, _bits, _converted.Length);

            var size = new Win32Point { X = Width, Y = Height };
            var source = new Win32Point();
            var blend = new BlendFunction { SourceConstantAlpha = 255, AlphaFormat = AcSrcAlpha };
            if (UpdateLayeredWindow(_window, IntPtr.Zero, IntPtr.Zero, ref size, _memoryDc, ref source, 0, ref blend,
                    UlwAlpha))
            {
                PresentedFrames++;
            }
            else
            {
                _error = "상주 창을 갱신하지 못했습니다: " + new Win32Exception(Marshal.GetLastWin32Error()).Message;
            }
        }

        private void CreateBitmap()
        {
            _memoryDc = CreateCompatibleDC(IntPtr.Zero);
            if (_memoryDc == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());

            var info = new BitmapInfoHeader
            {
                Size = Marshal.SizeOf<BitmapInfoHeader>(),
                Width = Width,
                Height = -Height, // 음수면 위 줄부터 저장한다.
                Planes = 1,
                BitCount = 32,
            };
            _bitmap = CreateDIBSection(_memoryDc, ref info, 0, out _bits, IntPtr.Zero, 0);
            if (_bitmap == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
            _previousBitmap = SelectObject(_memoryDc, _bitmap);
        }

        private void CreateWindow()
        {
            var windowClass = new WindowClass
            {
                Size = Marshal.SizeOf<WindowClass>(),
                Procedure = Marshal.GetFunctionPointerForDelegate(Procedure),
                Instance = GetModuleHandle(null),
                Icon = GetClassLongPtr(_main, GclpIcon),
                Cursor = LoadCursor(IntPtr.Zero, new IntPtr(IdcArrow)),
                ClassName = ClassName,
            };
            if (RegisterClassEx(ref windowClass) == 0) throw new Win32Exception(Marshal.GetLastWin32Error());

            // 대화 창의 오른쪽 아래에 맞춰 연다.
            GetWindowRect(_main, out var main);
            _window = CreateWindowEx(WsExLayered | WsExAppWindow, ClassName, Application.productName, WsPopup,
                main.Right - Width, main.Bottom - Height, Width, Height,
                IntPtr.Zero, IntPtr.Zero, windowClass.Instance, IntPtr.Zero);
            if (_window == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        private void MoveTo(int x, int y)
        {
            SetWindowPos(_window, IntPtr.Zero, x, y, 0, 0, SwpNoSize | SwpNoZOrder | SwpNoActivate);
        }

        [MonoPInvokeCallback(typeof(WindowProcedure))]
        private static IntPtr OnMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam)
        {
            // 예외가 Windows 쪽으로 넘어가면 앱이 종료되므로 여기서 막는다.
            try
            {
                if (_current != null && _current._visible && _current._window == window && _current.Process(message))
                    return IntPtr.Zero;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }

            return DefWindowProc(window, message, wParam, lParam);
        }

        private bool Process(uint message)
        {
            switch (message)
            {
                case WmLButtonDown:
                    GetCursorPos(out var start);
                    GetWindowRect(_window, out var rect);
                    _dragOffset = new Win32Point { X = rect.Left - start.X, Y = rect.Top - start.Y };
                    SetCapture(_window);
                    return true;

                case WmMouseMove:
                    if (_dragOffset.HasValue)
                    {
                        GetCursorPos(out var cursor);
                        MoveTo(cursor.X + _dragOffset.Value.X, cursor.Y + _dragOffset.Value.Y);
                    }

                    return true;

                case WmLButtonUp:
                    ReleaseCapture();
                    return true;

                case WmCaptureChanged:
                    _dragOffset = null;
                    return true;

                case WmRButtonUp:
                    ShowMenu();
                    return true;

                case WmClose:
                    _commands.Enqueue(DesktopCommand.Quit);
                    return true;

                default:
                    return false;
            }
        }

        private void ShowMenu()
        {
            var menu = CreatePopupMenu();
            AppendMenu(menu, 0, (int)DesktopCommand.Conversation, "대화 모드");
            AppendMenu(menu, IsTopmost ? MfChecked : 0, (int)DesktopCommand.ToggleTopmost, "항상 위");
            AppendMenu(menu, 0, (int)DesktopCommand.ClickThrough, "클릭 통과 (Ctrl+Alt+Shift로 복귀)");
            AppendMenu(menu, 0, (int)DesktopCommand.Quit, "종료");

            // 앞으로 가져오지 않으면 메뉴 밖을 눌러도 메뉴가 닫히지 않는다.
            SetForegroundWindow(_window);
            GetCursorPos(out var cursor);
            var chosen = TrackPopupMenu(menu, TpmReturnCommand, cursor.X, cursor.Y, 0, _window, IntPtr.Zero);
            DestroyMenu(menu);
            if (chosen != 0) _commands.Enqueue((DesktopCommand)chosen);
        }

        private const int SwHide = 0;
        private const int SwShowNoActivate = 4;
        private const int SwShow = 5;
        private const uint SwpNoSize = 0x1;
        private const uint SwpNoMove = 0x2;
        private const uint SwpNoZOrder = 0x4;
        private const uint SwpNoActivate = 0x10;
        private const uint WsPopup = 0x80000000;
        private const uint WsExTransparent = 0x20;
        private const uint WsExAppWindow = 0x40000;
        private const uint WsExLayered = 0x80000;
        private const int GwlExStyle = -20;
        private const int GclpIcon = -14;
        private const int IdcArrow = 32512;
        private const int UlwAlpha = 2;
        private const byte AcSrcAlpha = 1;
        private const uint MfChecked = 0x8;
        private const uint TpmReturnCommand = 0x100;
        private const uint WmClose = 0x10;
        private const uint WmMouseMove = 0x200;
        private const uint WmLButtonDown = 0x201;
        private const uint WmLButtonUp = 0x202;
        private const uint WmRButtonUp = 0x205;
        private const uint WmCaptureChanged = 0x215;
        private static readonly IntPtr HwndTopmost = new IntPtr(-1);
        private static readonly IntPtr HwndNotTopmost = new IntPtr(-2);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate IntPtr WindowProcedure(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct BlendFunction
        {
            public byte Operation, Flags, SourceConstantAlpha, AlphaFormat;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapInfoHeader
        {
            public int Size, Width, Height;
            public short Planes, BitCount;
            public int Compression, ImageSize, XPixelsPerMeter, YPixelsPerMeter, ColorsUsed, ColorsImportant;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WindowClass
        {
            public int Size;
            public uint Style;
            public IntPtr Procedure;
            public int ClassExtra, WindowExtra;
            public IntPtr Instance, Icon, Cursor, Background;
            public string MenuName, ClassName;
            public IntPtr SmallIcon;
        }

        [DllImport("user32.dll", EntryPoint = "RegisterClassExW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern ushort RegisterClassEx(ref WindowClass windowClass);

        [DllImport("user32.dll", EntryPoint = "UnregisterClassW", CharSet = CharSet.Unicode)]
        private static extern bool UnregisterClass(string className, IntPtr instance);

        [DllImport("user32.dll", EntryPoint = "CreateWindowExW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowEx(uint exStyle, string className, string title, uint style,
            int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr parameter);

        [DllImport("user32.dll")]
        private static extern bool DestroyWindow(IntPtr window);

        [DllImport("user32.dll", EntryPoint = "DefWindowProcW")]
        private static extern IntPtr DefWindowProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screenDc, IntPtr position,
            ref Win32Point size, IntPtr sourceDc, ref Win32Point source, int colorKey, ref BlendFunction blend, int flags);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr window, int command);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr window);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr window, out Win32Rect rect);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);

        [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")]
        private static extern IntPtr GetClassLongPtr(IntPtr window, int index);

        [DllImport("user32.dll", EntryPoint = "LoadCursorW")]
        private static extern IntPtr LoadCursor(IntPtr instance, IntPtr name);

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out Win32Point point);

        [DllImport("user32.dll")]
        private static extern IntPtr SetCapture(IntPtr window);

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr CreatePopupMenu();

        [DllImport("user32.dll", EntryPoint = "AppendMenuW", CharSet = CharSet.Unicode)]
        private static extern bool AppendMenu(IntPtr menu, uint flags, UIntPtr id, string text);

        private static void AppendMenu(IntPtr menu, uint flags, int id, string text)
        {
            AppendMenu(menu, flags, new UIntPtr((uint)id), text);
        }

        [DllImport("user32.dll")]
        private static extern int TrackPopupMenu(IntPtr menu, uint flags, int x, int y, int reserved, IntPtr window, IntPtr rect);

        [DllImport("user32.dll")]
        private static extern bool DestroyMenu(IntPtr menu);

        [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string name);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern IntPtr CreateCompatibleDC(IntPtr dc);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr dc);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfoHeader info, uint usage,
            out IntPtr bits, IntPtr section, uint offset);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr dc, IntPtr item);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr item);
    }
}
#endif
