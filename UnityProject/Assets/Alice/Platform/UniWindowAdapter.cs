using System;
using System.IO;
using Alice.Core;
using Kirurobo;
using UnityEngine;

namespace Alice.Platform
{
    /// <summary>UniWindowController로 대화 창과 상주 창을 전환한다.</summary>
    public sealed class UniWindowAdapter : IWindowAdapter
    {
        private const UniWindowController.ModifierKey RecoveryKeys =
            UniWindowController.ModifierKey.Control |
            UniWindowController.ModifierKey.Alt |
            UniWindowController.ModifierKey.Shift;

        private static readonly Vector2 DesktopSize = new Vector2(360f, 640f);

        private readonly UniWindowController _window;
        private Rect? _conversationRect;

        /// <param name="camera">배경을 투명하게 바꿀 카메라. 씬에 먼저 있어야 한다.</param>
        public UniWindowAdapter(Camera camera)
        {
            _window = new GameObject("Window").AddComponent<UniWindowController>();
            _window.SetCamera(camera);
            _window.allowDropFiles = true;
            _window.OnDropFiles += files => FilesDropped?.Invoke(files);
        }

        public event Action<string[]> FilesDropped;

        public bool IsTopmost => _window.isTopmost;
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

        public void SetTopmost(bool enabled)
        {
            _window.isTopmost = enabled;
        }

        public void MoveBy(Vector2 delta)
        {
            _window.windowPosition += delta;
        }

        /// <summary>켜면 아바타 위의 클릭도 뒤 창으로 보낸다. 끄면 투명한 곳만 통과한다.</summary>
        public void SetClickThroughLocked(bool locked)
        {
            IsClickThroughLocked = locked;
            _window.isHitTestEnabled = !locked;
            _window.isClickThrough = locked;
        }
    }
}
