using System;
using System.Threading;
using Hkmp.Networking.Client;
using Hkmp.Networking.Server;
using Hkmp.Networking.Timing;
using Xunit;

namespace Hkmp.NetworkTests;

/// <summary>
/// The server drops a silent client by its update manager; the client decides that the server is gone by the
/// deadlines of its connection, so its update manager keeps no drop timer.
/// </summary>
public class DropWatchTests {
    private static readonly ConnectionTimeouts Short = new(
        TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(50), TimeSpan.FromSeconds(5)
    );

    [Fact]
    public void The_server_raises_the_drop_when_the_client_goes_silent() {
        var updates = new ServerUpdateManager(SystemUpdateTimerFactory.Instance, Short);
        using var dropped = new ManualResetEventSlim();
        updates.TimeoutEvent += dropped.Set;

        updates.StartUpdates();

        Assert.True(dropped.Wait(TimeSpan.FromSeconds(2)));
        updates.StopUpdates();
    }

    [Fact]
    public void The_client_never_raises_the_drop() {
        var updates = new ClientUpdateManager(Short);
        using var dropped = new ManualResetEventSlim();
        updates.TimeoutEvent += dropped.Set;

        updates.StartUpdates();

        Assert.False(dropped.Wait(TimeSpan.FromMilliseconds(300)));
        updates.StopUpdates();
    }
}
