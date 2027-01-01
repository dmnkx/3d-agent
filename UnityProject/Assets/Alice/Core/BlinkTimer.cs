using System;

namespace Alice.Core
{
    /// <summary>불규칙한 간격의 눈 깜빡임 가중치(0~1)를 계산한다.</summary>
    public sealed class BlinkTimer
    {
        private const float CloseSeconds = 0.07f;
        private const float HoldSeconds = 0.04f;
        private const float OpenSeconds = 0.12f;
        private const float MinInterval = 2f;
        private const float MaxInterval = 6f;

        private readonly Random _random;
        private float _untilBlink;
        private float _elapsed;
        private bool _blinking;

        public BlinkTimer(int seed)
        {
            _random = new Random(seed);
            _untilBlink = NextInterval();
        }

        public float Tick(float deltaSeconds)
        {
            if (!_blinking)
            {
                _untilBlink -= deltaSeconds;
                if (_untilBlink > 0f) return 0f;
                _blinking = true;
                _elapsed = 0f;
                return 0f;
            }

            _elapsed += deltaSeconds;
            if (_elapsed < CloseSeconds) return _elapsed / CloseSeconds;
            if (_elapsed < CloseSeconds + HoldSeconds) return 1f;

            var opening = (_elapsed - CloseSeconds - HoldSeconds) / OpenSeconds;
            if (opening < 1f) return 1f - opening;

            _blinking = false;
            _untilBlink = NextInterval();
            return 0f;
        }

        private float NextInterval()
        {
            return MinInterval + (float)_random.NextDouble() * (MaxInterval - MinInterval);
        }
    }
}
