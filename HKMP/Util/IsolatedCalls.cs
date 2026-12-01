using System;
using System.Collections.Generic;

namespace Hkmp.Util;

/// <summary>
/// Calls every subscriber of an event on its own, so one that fails does not keep the others from running. Called
/// together, a subscriber failing every frame kept every later one from ever running again, without a word in the
/// session log.
/// </summary>
internal sealed class IsolatedCalls {
    /// <summary>The subscribers whose failure was already reported; a failing one fails again every frame.</summary>
    private readonly HashSet<Delegate> _reported = new HashSet<Delegate>();

    /// <summary>Where a subscriber's first failure is reported.</summary>
    private readonly Action<Delegate, Exception> _report;

    public IsolatedCalls(Action<Delegate, Exception> report) {
        _report = report;
    }

    /// <summary>Calls each subscriber of the event, reporting the first failure of each.</summary>
    public void Call(Action subscribers) {
        if (subscribers == null) return;

        foreach (var subscriber in subscribers.GetInvocationList()) {
            try {
                ((Action) subscriber)();
            } catch (Exception exception) {
                if (_reported.Add(subscriber)) _report(subscriber, exception);
            }
        }
    }
}
