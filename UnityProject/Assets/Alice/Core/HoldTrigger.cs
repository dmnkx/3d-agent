namespace Alice.Core
{
    /// <summary>입력을 일정 시간 누르고 있으면 한 번만 발동한다.</summary>
    public sealed class HoldTrigger
    {
        private readonly float _seconds;
        private float _held;
        private bool _fired;

        public HoldTrigger(float seconds)
        {
            _seconds = seconds;
        }

        public bool Tick(bool pressed, float deltaSeconds)
        {
            if (!pressed)
            {
                _held = 0f;
                _fired = false;
                return false;
            }

            _held += deltaSeconds;
            if (_fired || _held < _seconds) return false;
            _fired = true;
            return true;
        }
    }
}
