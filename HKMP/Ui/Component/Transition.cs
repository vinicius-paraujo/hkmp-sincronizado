using System;
using UnityEngine;

namespace Hkmp.Ui.Component;

/// <summary>
/// Eases values between their resting state and their full state, such as a part under the mouse or a chosen option.
/// Values change at once while the object is hidden, so a part never appears halfway through a change.
/// </summary>
internal class Transition : MonoBehaviour {
    private const float Seconds = 0.15f;

    private readonly float[] _values = new float[2];
    private readonly float[] _targets = new float[2];
    private Action _changed;

    /// <summary>
    /// Adds a transition to an object.
    /// </summary>
    /// <param name="target">The object, whose visibility the transition follows.</param>
    /// <param name="changed">Called whenever a value changed, to draw it.</param>
    public static Transition Add(GameObject target, Action changed) {
        var transition = target.AddComponent<Transition>();
        transition._changed = changed;
        return transition;
    }

    /// <summary>
    /// How much the mouse is over the part, from 0 to 1.
    /// </summary>
    public float Hover => Mathf.SmoothStep(0f, 1f, _values[0]);

    /// <summary>
    /// How much the part is on or chosen, from 0 to 1.
    /// </summary>
    public float On => Mathf.SmoothStep(0f, 1f, _values[1]);

    /// <summary>
    /// Sets whether the mouse is over the part.
    /// </summary>
    public void SetHover(bool hover) => SetTarget(0, hover);

    /// <summary>
    /// Sets whether the part is on or chosen.
    /// </summary>
    public void SetOn(bool on) => SetTarget(1, on);

    private void SetTarget(int index, bool full) {
        _targets[index] = full ? 1f : 0f;
        if (!isActiveAndEnabled) {
            Finish();
        }
    }

    private void OnDisable() {
        _targets[0] = 0f;
        Finish();
    }

    private void Update() {
        if (_values[0] == _targets[0] && _values[1] == _targets[1]) {
            return;
        }

        // The menu can be open while the game's time is stopped
        for (var i = 0; i < _values.Length; i++) {
            _values[i] = Mathf.MoveTowards(_values[i], _targets[i], Time.unscaledDeltaTime / Seconds);
        }

        _changed();
    }

    private void Finish() {
        _targets.CopyTo(_values, 0);
        _changed();
    }
}
