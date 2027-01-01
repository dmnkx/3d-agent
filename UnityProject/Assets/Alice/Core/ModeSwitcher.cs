using System;

namespace Alice.Core
{
    /// <summary>OS 창 제어의 경계. 실패하면 예외를 던진다.</summary>
    public interface IWindowAdapter
    {
        void Apply(DisplayMode mode);
    }

    public readonly struct ModeSwitchResult
    {
        public ModeSwitchResult(bool succeeded, string error)
        {
            Succeeded = succeeded;
            Error = error;
        }

        public bool Succeeded { get; }
        public string Error { get; }
    }

    /// <summary>창 전환이 성공했을 때만 모드를 바꾼다. 실패하면 원래 창으로 되돌린다.</summary>
    public sealed class ModeSwitcher
    {
        private readonly AgentSession _session;
        private readonly IWindowAdapter _window;

        public ModeSwitcher(AgentSession session, IWindowAdapter window)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _window = window ?? throw new ArgumentNullException(nameof(window));
        }

        public ModeSwitchResult SwitchTo(DisplayMode target)
        {
            var previous = _session.Mode;
            if (previous == target) return new ModeSwitchResult(true, null);

            try
            {
                _window.Apply(target);
            }
            catch (Exception e)
            {
                var error = e.Message;
                try
                {
                    _window.Apply(previous);
                }
                catch (Exception rollback)
                {
                    error += " / 복구 실패: " + rollback.Message;
                }

                return new ModeSwitchResult(false, error);
            }

            _session.CommitMode(target);
            return new ModeSwitchResult(true, null);
        }

        public ModeSwitchResult Toggle()
        {
            return SwitchTo(_session.Mode == DisplayMode.Conversation
                ? DisplayMode.Desktop
                : DisplayMode.Conversation);
        }
    }
}
