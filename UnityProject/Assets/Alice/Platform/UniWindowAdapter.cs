using System;
using System.IO;
using System.Runtime.InteropServices;
using Alice.Core;
using Kirurobo;
using UnityEngine;

namespace Alice.Platform
{
    /// <summary>
    /// 대화 창과 상주 창을 전환한다.
    /// Windows는 별도의 레이어드 창을 쓰고, macOS는 UniWindowController로 같은 창을 투명하게 바꾼다.
    /// </summary>
    public sealed class UniWindowAdapter : IWindowAdapter, IDisposable
    {
        private const UniWindowController.ModifierKey RecoveryKeys =
            UniWindowController.ModifierKey.Control |
            UniWindowController.ModifierKey.Alt |
            UniWindowController.ModifierKey.Shift;

        private readonly UniWindowController _window;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private readonly Camera _camera;
        private LayeredDesktopWindow _desktop;
        private bool _desktopShown;
#else
        private static readonly Vector2 DesktopSize = new Vector2(360f, 640f);
        private Rect? _conversationRect;
#endif

        /// <param name="camera">배경을 투명하게 바꿀 카메라. 씬에 먼저 있어야 한다.</param>
        public UniWindowAdapter(Camera camera)
        {
            _window = new GameObject("Window").AddComponent<UniWindowController>();
            _window.SetCamera(camera);
            _window.allowDropFiles = true;
            _window.OnDropFiles += files => FilesDropped?.Invoke(files);
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            _camera = camera;
#endif
        }

        public event Action<string[]> FilesDropped;

        public Vector2 Position => _window.windowPosition;
        public Vector2 Size => _window.windowSize;
        public bool IsClickThroughLocked { get; private set; }

        /// <summary>다른 앱이 앞에 있어도 읽을 수 있는 복구 키(Ctrl+Alt+Shift).</summary>
        public bool IsRecoveryPressed =>
            (UniWindowController.GetModifierKeys() & RecoveryKeys) == RecoveryKeys;

        public static Vector2 CursorPosition => UniWindowController.GetCursorPosition();

        /// <summary>OS 파일 창을 연다. 닫힐 때까지 반환하지 않으며, 취소하면 null이다.</summary>
        /// <param name="lastPath">이 파일이 있는 폴더에서 시작한다. 비어 있어도 된다.</param>
        public static string PickVrmFile(string lastPath)
        {
            string picked = null;
            var settings = new FilePanel.Settings
            {
                title = "아바타 선택",
                filters = new[] { new FilePanel.Filter("VRM 아바타 (*.vrm)", "vrm") },
                initialDirectory = string.IsNullOrEmpty(lastPath) ? null : Path.GetDirectoryName(lastPath),
                flags = FilePanel.Flag.FileMustExist,
            };
            FilePanel.OpenFilePanel(settings, files =>
            {
                if (files.Length > 0) picked = files[0];
            });
            return picked;
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        /// <summary>상주 창이 메뉴와 끌기를 직접 처리하면 참. 아니면 화면 안에 버튼을 그려야 한다.</summary>
        public bool HasNativeDesktopControls => true;

        public bool IsTopmost => _desktopShown && _desktop.IsTopmost;
        public int DesktopFrames => _desktop?.PresentedFrames ?? 0;

        public void Apply(DisplayMode mode)
        {
            if (mode == DisplayMode.Desktop)
            {
                // UniWindowController가 대화 창을 찾은 뒤에 만들어야 상주 창을 자기 창으로 잘못 잡지 않는다.
                if (Size == Vector2.zero) throw new InvalidOperationException("창을 아직 찾지 못했습니다.");
                _desktop ??= new LayeredDesktopWindow(_camera, FindMainWindow());
                SetClickThroughLocked(false);
                _desktop.Show();
                _desktopShown = true;
            }
            else
            {
                _desktopShown = false;
                _desktop?.Hide();
            }
        }

        public void SetTopmost(bool enabled) => _desktop?.SetTopmost(enabled);

        public void MoveBy(Vector2 delta) =>
            _desktop?.MoveBy(Mathf.RoundToInt(delta.x), -Mathf.RoundToInt(delta.y));

        /// <summary>켜면 아바타 위의 클릭도 뒤 창으로 보낸다. 끄면 투명한 곳만 통과한다.</summary>
        public void SetClickThroughLocked(bool locked)
        {
            IsClickThroughLocked = locked;
            _desktop?.SetClickThrough(locked);
        }

        /// <summary>상주 창을 갱신한다. 표시할 수 없으면 예외를 던진다. 장면 갱신이 끝난 뒤 매 프레임 부른다.</summary>
        public void RenderDesktop() => _desktop?.Render();

        public bool TryTakeCommand(out DesktopCommand command)
        {
            command = default;
            return _desktop != null && _desktop.TryTakeCommand(out command);
        }

        /// <summary>상주 창의 실제 화면을 검사할 도구. 지원하지 않으면 null이다.</summary>
        public ScreenProbe CreateDesktopProbe() => _desktop == null ? null : new ScreenProbe(_desktop.Handle);

        public void Dispose() => _desktop?.Dispose();

        private static IntPtr FindMainWindow()
        {
            var window = FindWindow("UnityWndClass", Application.productName);
            if (window == IntPtr.Zero) throw new InvalidOperationException("대화 창을 찾지 못했습니다.");
            return window;
        }

        [DllImport("user32.dll", EntryPoint = "FindWindowW", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string className, string title);
#else
        /// <summary>상주 창이 메뉴와 끌기를 직접 처리하면 참. 아니면 화면 안에 버튼을 그려야 한다.</summary>
        public bool HasNativeDesktopControls => false;

        public bool IsTopmost => _window.isTopmost;
        public int DesktopFrames => 0;

        public void Apply(DisplayMode mode)
        {
#if !UNITY_EDITOR
            if (Size == Vector2.zero) throw new InvalidOperationException("창을 아직 찾지 못했습니다.");
#endif
            SetClickThroughLocked(false);

            if (mode == DisplayMode.Desktop)
            {
                _conversationRect = new Rect(Position, Size);
                _window.isTransparent = true;
                _window.isTopmost = true;
                _window.windowSize = DesktopSize;
            }
            else
            {
                _window.isTopmost = false;
                _window.isTransparent = false;
                if (_conversationRect.HasValue)
                {
                    _window.windowSize = _conversationRect.Value.size;
                    _window.windowPosition = _conversationRect.Value.position;
                }
            }
        }

        public void SetTopmost(bool enabled) => _window.isTopmost = enabled;

        public void MoveBy(Vector2 delta) => _window.windowPosition += delta;

        /// <summary>켜면 아바타 위의 클릭도 뒤 창으로 보낸다. 끄면 투명한 곳만 통과한다.</summary>
        public void SetClickThroughLocked(bool locked)
        {
            IsClickThroughLocked = locked;
            _window.isHitTestEnabled = !locked;
            _window.isClickThrough = locked;
        }

        /// <summary>상주 창을 갱신한다. 이 환경에서는 Unity가 직접 그린다.</summary>
        public void RenderDesktop()
        {
        }

        public bool TryTakeCommand(out DesktopCommand command)
        {
            command = default;
            return false;
        }

        /// <summary>상주 창의 실제 화면을 검사할 도구. 지원하지 않으면 null이다.</summary>
        public ScreenProbe CreateDesktopProbe() => null;

        public void Dispose()
        {
        }
#endif
    }
}
