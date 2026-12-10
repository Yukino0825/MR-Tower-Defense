using System;

namespace Phantom
{
    internal sealed class ScoreBalanceBinding
    {
        private ScoreManager _score;
        private Action<int> _display;

        internal void Bind(ScoreManager score, Action<int> display)
        {
            if (_score != score)
            {
                Unbind();
                _score = score;
                if (_score != null) _score.OnPointsChanged += OnPointsChanged;
            }

            _display = display;
            _display?.Invoke(_score?.AvailablePoints ?? 0);
        }

        internal void Unbind()
        {
            if (_score != null) _score.OnPointsChanged -= OnPointsChanged;
            _score = null;
            _display = null;
        }

        private void OnPointsChanged(int available, int total) => _display?.Invoke(available);
    }
}
