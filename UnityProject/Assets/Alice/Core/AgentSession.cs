using System;

namespace Alice.Core
{
    public enum DisplayMode
    {
        Conversation,
        Desktop,
    }

    public enum AgentState
    {
        Idle,
        Listening,
        Thinking,
        Speaking,
        Muted,
        Error,
    }

    /// <summary>표시 모드와 에이전트 상태의 단일 기준. UI와 아바타는 이벤트를 구독만 한다.</summary>
    public sealed class AgentSession
    {
        public Guid Id { get; } = Guid.NewGuid();
        public DisplayMode Mode { get; private set; } = DisplayMode.Conversation;
        public AgentState State { get; private set; } = AgentState.Idle;

        public event Action<DisplayMode> ModeChanged;
        public event Action<AgentState> StateChanged;

        public void SetState(AgentState state)
        {
            if (State == state) return;
            State = state;
            StateChanged?.Invoke(state);
        }

        internal void CommitMode(DisplayMode mode)
        {
            if (Mode == mode) return;
            Mode = mode;
            ModeChanged?.Invoke(mode);
        }
    }
}
