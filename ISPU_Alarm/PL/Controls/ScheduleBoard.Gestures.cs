using ISPU_Alarm.PL.ViewModels;

namespace ISPU_Alarm.PL.Controls;

internal sealed partial class ScheduleBoard
{
    private readonly PointF[] _single = new PointF[1], _pair = new PointF[2];
    private PointF _origin, _last;
    private long _pressed;
    private float _span;
    private bool _moving, _tracking;

    private void AttachGestures()
    {
#if ANDROID
        HandlerChanged += (_, _) =>
        {
            if (Handler?.PlatformView is Android.Views.View view) view.Touch += OnTouch;
        };
        HandlerChanging += (_, e) =>
        {
            if (e.OldHandler?.PlatformView is Android.Views.View view) view.Touch -= OnTouch;
        };
#else
        StartInteraction += (_, e) => Begin(e.Touches);
        DragInteraction += (_, e) => Move(e.Touches);
        EndInteraction += (_, e) => Finish(e.Touches);
        CancelInteraction += (_, _) => _tracking = false;
#if WINDOWS
        HandlerChanged += (_, _) =>
        {
            if (Handler?.PlatformView is Microsoft.UI.Xaml.UIElement view) view.PointerWheelChanged += Wheel;
        };
        HandlerChanging += (_, e) =>
        {
            if (e.OldHandler?.PlatformView is Microsoft.UI.Xaml.UIElement view) view.PointerWheelChanged -= Wheel;
        };
#endif
#endif
    }

#if WINDOWS
    private void Wheel(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint((Microsoft.UI.Xaml.UIElement)sender);
        float delta = point.Properties.MouseWheelDelta;
        if (e.KeyModifiers.HasFlag(Windows.System.VirtualKeyModifiers.Control))
            ZoomAt(MathF.Pow(1.12f, delta / 120), (float)point.Position.X, (float)point.Position.Y);
        else
        {
            if (point.Properties.IsHorizontalMouseWheel) _x += delta / _zoom;
            else if (e.KeyModifiers.HasFlag(Windows.System.VirtualKeyModifiers.Shift)) _x -= delta / _zoom;
            else _y -= delta / _zoom;
            Clamp();
            Invalidate();
        }
        e.Handled = true;
    }
#endif
#if ANDROID
    private void OnTouch(object? sender, Android.Views.View.TouchEventArgs args)
    {
        if (args.Event is not { } e || sender is not Android.Views.View view) return;
        float density = view.Resources?.DisplayMetrics?.Density ?? 1;
        if (e.PointerCount == 0) return;
        var points = e.PointerCount == 1 ? _single : _pair;
        for (int i = 0; i < points.Length; i++) points[i] = new(e.GetX(i) / density, e.GetY(i) / density);
        switch (e.ActionMasked)
        {
            case Android.Views.MotionEventActions.Down: Begin(points); break;
            case Android.Views.MotionEventActions.PointerDown:
            case Android.Views.MotionEventActions.Move: Move(points); break;
            case Android.Views.MotionEventActions.PointerUp: _moving = true; _span = -1; break;
            case Android.Views.MotionEventActions.Up: Finish(points); break;
            case Android.Views.MotionEventActions.Cancel: _tracking = false; break;
        }
        args.Handled = true;
    }
#endif

    private void Begin(PointF[] points)
    {
        if (points.Length == 0) return;
        _tracking = true;
        _moving = points.Length > 1;
        _span = 0;
        _pressed = Environment.TickCount64;
        _last = _origin = points[0];
    }

    private void Move(PointF[] points)
    {
        if (!_tracking || points.Length == 0) return;
        var p = points[0];
        if (points.Length > 1)
        {
            _moving = true;
            var q = points[1];
            float span = MathF.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y));
            if (_span > 0 && span > 0) ZoomAt(span / _span, (p.X + q.X) / 2, (p.Y + q.Y) / 2);
            _span = span;
        }
        else
        {
            _moving |= Math.Abs(p.X - _origin.X) > 6 || Math.Abs(p.Y - _origin.Y) > 6;
            if (_moving && _span == 0)
            {
                float oldX = _x, oldY = _y;
                _x -= (p.X - _last.X) / _zoom;
                _y -= (p.Y - _last.Y) / _zoom;
                Clamp();
                if (_x != oldX || _y != oldY) Invalidate();
            }
            _span = 0;
        }
        _last = p;
    }

    private void Finish(PointF[] points)
    {
        if (!_tracking) return;
        Move(points);
        _tracking = false;
        if (_moving || Environment.TickCount64 - _pressed > 350 || DismissChoices?.Invoke() == true) return;
        if (_model.IsPreview || _model.Busy || _last.X < Rail || _last.Y < Header) return;
        foreach (var hit in _hits)
            if (_last.X >= hit.X && _last.X < hit.X + Target &&
                _last.Y >= hit.Y && _last.Y < hit.Y + Target)
            {
                var request = hit.Item;
                if (request == null) request = _model.Draft(hit.Day, hit.Row);
                else if (hit.Mode == EditorMode.DELETE) request = request with { Mode = EditorMode.DELETE };
                Edit?.Invoke(request);
                return;
            }

        EditorRequest? alarm = null;
        float nearest = float.MaxValue;
        foreach (var hit in _alarmHits)
        {
            if (_last.X < hit.Left || _last.X >= hit.Right) continue;
            float distance = Math.Abs(_last.Y - hit.Center);
            if (distance > hit.Radius || distance >= nearest) continue;
            nearest = distance;
            alarm = hit.Item;
        }
        if (alarm != null) Edit?.Invoke(alarm);
    }
}
