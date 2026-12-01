using System;
using System.Collections.Generic;
using Hkmp.Util;
using Xunit;

namespace HKMP.Tests;

public class IsolatedCallsTests {
    [Fact]
    public void A_failing_subscriber_does_not_keep_the_later_ones_from_running() {
        var reports = new List<Exception>();
        var calls = new IsolatedCalls((_, exception) => reports.Add(exception));
        var ran = new List<string>();
        Action subscribers = () => ran.Add("first");
        subscribers += () => throw new NullReferenceException("particle system gone");
        subscribers += () => ran.Add("entity");

        calls.Call(subscribers);

        Assert.Equal(new[] { "first", "entity" }, ran);
        Assert.Single(reports);
    }

    [Fact]
    public void A_subscriber_failing_every_frame_is_reported_once() {
        var reports = 0;
        var calls = new IsolatedCalls((_, _) => reports++);
        Action subscribers = () => throw new NullReferenceException();

        calls.Call(subscribers);
        calls.Call(subscribers);
        calls.Call(subscribers);

        Assert.Equal(1, reports);
    }

    [Fact]
    public void An_event_without_subscribers_calls_nothing() =>
        new IsolatedCalls((_, _) => throw new InvalidOperationException()).Call(null);
}
