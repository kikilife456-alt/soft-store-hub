using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace FiveMLauncher.UI
{
    public interface IAnimatable
    {
        void StepAnimation();
        bool IsAnimating { get; }
    }

    public class AnimationManager
    {
        private static AnimationManager _instance;
        public static AnimationManager Instance
        {
            get { return _instance ?? (_instance = new AnimationManager()); }
        }

        private readonly Timer _timer;
        private readonly List<IAnimatable> _targets = new List<IAnimatable>();

        private AnimationManager()
        {
            _timer = new Timer();
            _timer.Interval = 24; // ~40 FPS is enough for subtle WinForms hover transitions.
            _timer.Tick += OnTick;
        }

        public void Register(IAnimatable target)
        {
            if (target == null) return;
            lock (_targets)
            {
                if (!_targets.Contains(target))
                {
                    _targets.Add(target);
                }
                CheckTimerState();
            }
        }

        public void Unregister(IAnimatable target)
        {
            if (target == null) return;
            lock (_targets)
            {
                _targets.Remove(target);
                CheckTimerState();
            }
        }

        public void RequestAnimation()
        {
            CheckTimerState();
        }

        private void CheckTimerState()
        {
            bool anyAnimating = false;
            lock (_targets)
            {
                for (int i = _targets.Count - 1; i >= 0; i--)
                {
                    Control control = _targets[i] as Control;
                    if (control != null && control.IsDisposed)
                    {
                        _targets.RemoveAt(i);
                        continue;
                    }

                    var target = _targets[i];
                    if (target.IsAnimating)
                    {
                        anyAnimating = true;
                        break;
                    }
                }
            }

            if (anyAnimating && !_timer.Enabled)
            {
                _timer.Start();
            }
            else if (!anyAnimating && _timer.Enabled)
            {
                _timer.Stop();
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            bool stillAnimating = false;
            lock (_targets)
            {
                for (int i = _targets.Count - 1; i >= 0; i--)
                {
                    var target = _targets[i];
                    Control control = target as Control;
                    if (control != null && control.IsDisposed)
                    {
                        _targets.RemoveAt(i);
                        continue;
                    }

                    if (target.IsAnimating)
                    {
                        target.StepAnimation();
                        if (target.IsAnimating)
                        {
                            stillAnimating = true;
                        }
                    }
                }
            }

            if (!stillAnimating)
            {
                _timer.Stop();
            }
        }
    }
}
