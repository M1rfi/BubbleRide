using System.Globalization;
using UnityEngine;

internal sealed class MotionPlatformDebugMenu
{
    internal readonly Setting PitchGain = new("Pitch gain", 1f, 0f, 2f);
    internal readonly Setting RollGain = new("Roll gain", 1f, 0f, 2f);
    internal readonly Setting TiltLimit = new("Tilt limit (deg)", 5f, 0f, 10f);
    internal readonly Setting ResponseTime = new("Response time (s)", .18f, .02f, 1f);
    internal readonly Setting MaxTiltSpeed = new("Max tilt speed (deg/s)", 0f, 0f, 60f);
    internal readonly Setting DeadZone = new("Acceleration dead zone (m/s²)", .15f, 0f, 2f);

    private readonly Setting[] _settings;
    private bool _open;
    private Vector2 _scroll;

    internal MotionPlatformDebugMenu()
    {
        _settings = new[] { PitchGain, RollGain, TiltLimit, ResponseTime, MaxTiltSpeed, DeadZone };
    }

    internal void HandleInput()
    {
        if (Input.GetKeyDown(KeyCode.F1)) _open = !_open;
    }

    internal void Draw()
    {
        if (!_open) return;

        var bounds = new Rect(8, 8, Mathf.Min(640, Screen.width - 16), Mathf.Min(285, Screen.height - 16));
        GUILayout.BeginArea(bounds, GUI.skin.box);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Motion Platform / 2DOF");
        if (GUILayout.Button("Close (F1)", GUILayout.ExpandWidth(false))) _open = false;
        GUILayout.EndHorizontal();

        _scroll = GUILayout.BeginScrollView(_scroll);
        foreach (Setting setting in _settings) setting.Draw();
        GUILayout.Label("Max tilt speed: 0 = unlimited");
        GUILayout.EndScrollView();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Reset to defaults", GUILayout.ExpandWidth(false)))
        {
            foreach (Setting setting in _settings) setting.Reset();
            GUI.FocusControl(null);
        }
        GUILayout.FlexibleSpace();
        GUILayout.Label("Enter to apply a number");
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }

    internal sealed class Setting
    {
        private readonly string _label;
        private readonly float _defaultValue;
        private readonly float _min;
        private readonly float _max;
        private string _text;

        internal float Value { get; private set; }

        internal Setting(string label, float defaultValue, float min, float max)
        {
            _label = label;
            _defaultValue = defaultValue;
            _min = min;
            _max = max;
            Reset();
        }

        internal void Reset() => SetValue(_defaultValue);

        internal void Draw()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(_label, GUILayout.Width(210));
            float sliderValue = GUILayout.HorizontalSlider(Value, _min, _max, GUILayout.MinWidth(45));
            if (sliderValue != Value)
            {
                SetValue(Mathf.Round(sliderValue * 100f) / 100f);
                GUI.FocusControl(null);
            }

            Event currentEvent = Event.current;
            if (GUI.GetNameOfFocusedControl() != _label)
            {
                _text = FormatValue();
            }
            else if (currentEvent.type == EventType.KeyDown &&
                     (currentEvent.keyCode == KeyCode.Return || currentEvent.keyCode == KeyCode.KeypadEnter))
            {
                if (float.TryParse(_text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture,
                        out float value) && !float.IsNaN(value) && !float.IsInfinity(value))
                {
                    SetValue(value);
                }
                else
                {
                    _text = FormatValue();
                }

                currentEvent.Use();
                GUI.FocusControl(null);
            }

            GUI.SetNextControlName(_label);
            _text = GUILayout.TextField(_text, 12, GUILayout.Width(76));
            GUILayout.EndHorizontal();
        }

        private string FormatValue() => Value.ToString("0.###", CultureInfo.InvariantCulture);

        private void SetValue(float value)
        {
            Value = Mathf.Clamp(value, _min, _max);
            _text = FormatValue();
        }
    }
}
