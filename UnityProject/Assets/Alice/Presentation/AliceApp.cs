using System;
using System.Collections;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Alice.Avatar;
using Alice.Core;
using Alice.Platform;
using UnityEngine;

namespace Alice.Presentation
{
    /// <summary>P0 검증용 화면. 아바타, 창 전환, 복구 키를 연결한다.</summary>
    // UniVRM이 머리카락 흔들림까지 계산한 뒤에 상주 창을 그리도록 가장 늦게 실행한다.
    [DefaultExecutionOrder(20000)]
    public sealed class AliceApp : MonoBehaviour
    {
        private const float RecoveryHoldSeconds = 0.5f;
        private static readonly Emotion[] Emotions =
        {
            Emotion.Neutral, Emotion.Happy, Emotion.Sad, Emotion.Angry, Emotion.Surprised, Emotion.Relaxed,
        };

        private static readonly string[] EmotionLabels = { "기본", "기쁨", "슬픔", "화남", "놀람", "편안" };

        private const string LastAvatarKey = "avatar.lastPath";
        private const int ConversationFps = 60;
        private const int DesktopFps = 30;

        private readonly AgentSession _session = new AgentSession();
        private readonly HoldTrigger _recovery = new HoldTrigger(RecoveryHoldSeconds);

        private Camera _camera;
        private UniWindowAdapter _window;
        private ModeSwitcher _switcher;
        private CancellationTokenSource _loading;
        private VrmAvatar _avatar;
        private bool _pickRequested;
        private string _status = "아바타 파일(.vrm)을 선택하세요.";
        private Vector2? _dragCursor;
        private GUIStyle _label;

        private void Awake()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = ConversationFps;

            _camera = Camera.main;
            _window = new UniWindowAdapter(_camera);
            _window.FilesDropped += files =>
            {
                if (files.Length > 0) _ = BeginLoad(files[0]);
            };
            _switcher = new ModeSwitcher(_session, _window);
            _session.ModeChanged += OnModeChanged;
            FrameCamera();
        }

        private IEnumerator Start()
        {
            var options = P0Options.Parse(Environment.GetCommandLineArgs());
            Task load = null;
            var path = options.VrmPath ?? PlayerPrefs.GetString(LastAvatarKey);
            if (!string.IsNullOrEmpty(path)) load = BeginLoad(path);
            if (!options.SelfTest) yield break;

            while (load != null && !load.IsCompleted) yield return null;
            yield return P0SelfTest.Run(_switcher, _session, _window, _avatar, _status, options.RoundTrips);
        }

        private void Update()
        {
            _avatar?.Tick(Time.deltaTime);

            // 파일 창은 닫힐 때까지 실행을 막으므로 OnGUI가 아닌 여기서 연다.
            if (_pickRequested)
            {
                _pickRequested = false;
                var picked = UniWindowAdapter.PickVrmFile(PlayerPrefs.GetString(LastAvatarKey));
                if (picked != null) _ = BeginLoad(picked);
            }

            if (_session.Mode == DisplayMode.Desktop &&
                _recovery.Tick(_window.IsRecoveryPressed, Time.unscaledDeltaTime))
            {
                Switch(DisplayMode.Conversation);
            }

            while (_window.TryTakeCommand(out var command)) Execute(command);
        }

        private void LateUpdate()
        {
            if (_session.Mode != DisplayMode.Desktop) return;
            try
            {
                _window.RenderDesktop();
            }
            catch (Exception e)
            {
                // 상주 창이 보이지 않으면 조작할 방법이 없으므로 대화 창으로 돌아간다.
                Debug.LogException(e);
                Switch(DisplayMode.Conversation);
                _status = "상주 모드를 유지하지 못했습니다: " + e.Message;
            }
        }

        private void Execute(DesktopCommand command)
        {
            switch (command)
            {
                case DesktopCommand.Conversation:
                    Switch(DisplayMode.Conversation);
                    break;
                case DesktopCommand.ToggleTopmost:
                    _window.SetTopmost(!_window.IsTopmost);
                    break;
                case DesktopCommand.ClickThrough:
                    _window.SetClickThroughLocked(true);
                    break;
                case DesktopCommand.Quit:
                    Application.Quit();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(command));
            }
        }

        private void OnDestroy()
        {
            _window?.Dispose();
            _loading?.Cancel();
            _avatar?.Dispose();
        }

        private void Switch(DisplayMode mode)
        {
            var result = _switcher.SwitchTo(mode);
            if (result.Succeeded) return;
            _status = "모드 전환 실패: " + result.Error;
            Debug.LogError(_status);
        }

        private void OnModeChanged(DisplayMode mode)
        {
            Application.targetFrameRate = mode == DisplayMode.Desktop ? DesktopFps : ConversationFps;
            FrameCamera();
        }

        private async Task BeginLoad(string path)
        {
            _loading?.Cancel();
            var loading = new CancellationTokenSource();
            _loading = loading;
            _status = "불러오는 중입니다.";

            try
            {
                var next = await VrmAvatar.LoadAsync(path, loading.Token);
                if (loading.IsCancellationRequested)
                {
                    next.Dispose();
                    return;
                }

                // 새 아바타가 준비된 뒤에만 기존 아바타를 치운다.
                _avatar?.Dispose();
                _avatar = next;
                _avatar.LookAt(_camera.transform);
                FrameCamera();
                _status = $"{next.Title} (VRM {next.SourceVersion}, 표정 {next.ExpressionCount}개)";
                Debug.Log("아바타 로딩 완료: " + _status);

                PlayerPrefs.SetString(LastAvatarKey, Path.GetFullPath(path));
                PlayerPrefs.Save();
            }
            catch (OperationCanceledException)
            {
                Debug.Log("아바타 로딩을 취소했습니다.");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (_loading == loading) _status = "불러오지 못했습니다: " + e.Message;
            }
        }

        private void FrameCamera()
        {
            var head = _avatar?.HeadHeight ?? 1.4f;
            var fullBody = _session.Mode == DisplayMode.Desktop;
            var visibleHeight = fullBody ? head * 1.35f : head * 0.6f;
            var centerY = fullBody ? head * 0.58f : head * 0.92f;
            var distance = visibleHeight / (2f * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad));

            // VRM 1.0은 +Z를 바라보므로 카메라를 앞쪽에 둔다.
            _camera.transform.SetPositionAndRotation(
                new Vector3(0f, centerY, distance),
                Quaternion.Euler(0f, 180f, 0f));
        }

        private void OnGUI()
        {
            _label ??= new GUIStyle(GUI.skin.label) { wordWrap = true };

            if (_session.Mode == DisplayMode.Conversation) DrawConversation();
            else if (!_window.HasNativeDesktopControls) DrawDesktop();
        }

        private void DrawConversation()
        {
            GUILayout.BeginArea(new Rect(12f, 12f, 320f, Screen.height - 24f), GUI.skin.box);
            GUILayout.Label(_status, _label);

            if (GUILayout.Button(_avatar == null ? "아바타 선택" : "아바타 바꾸기", GUILayout.Height(32f)))
                _pickRequested = true;

            if (_avatar != null)
            {
                GUILayout.BeginHorizontal();
                for (var i = 0; i < Emotions.Length; i++)
                    if (GUILayout.Button(EmotionLabels[i])) _avatar.SetEmotion(Emotions[i]);
                GUILayout.EndHorizontal();
            }

            if (GUILayout.Button("상주 모드로 전환")) Switch(DisplayMode.Desktop);
            if (_window.HasNativeDesktopControls)
                GUILayout.Label("상주 모드에서는 아바타를 끌어 옮기고, 오른쪽 버튼으로 메뉴를 엽니다.", _label);
            GUILayout.Label("Ctrl+Alt+Shift를 0.5초 누르면 대화 모드로 돌아옵니다.", _label);
            GUILayout.EndArea();
        }

        private void DrawDesktop()
        {
            GUILayout.BeginArea(new Rect(4f, 4f, 130f, 90f));
            if (GUILayout.Button("대화 모드")) Switch(DisplayMode.Conversation);
            if (GUILayout.Button(_window.IsTopmost ? "항상 위 끄기" : "항상 위 켜기"))
                _window.SetTopmost(!_window.IsTopmost);
            if (GUILayout.Button("클릭 통과")) _window.SetClickThroughLocked(true);
            GUILayout.EndArea();

            DragWindow(Event.current);
        }

        private void DragWindow(Event e)
        {
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                _dragCursor = UniWindowAdapter.CursorPosition;
            }
            else if (e.type == EventType.MouseDrag && _dragCursor.HasValue)
            {
                var cursor = UniWindowAdapter.CursorPosition;
                _window.MoveBy(cursor - _dragCursor.Value);
                _dragCursor = cursor;
            }
            else if (e.rawType == EventType.MouseUp)
            {
                _dragCursor = null;
            }
        }
    }
}
