using System.Collections.Generic;
using Hkmp.Api.Client;

namespace Hkmp.Networking.Client.Connection;

/// <summary>
/// The events the client connection reacts to.
/// </summary>
internal enum ClientConnectionEvent
{
    /// <summary>The player asks to connect.</summary>
    Connect,

    /// <summary>The handshake of the current attempt ended well.</summary>
    HandshakeSucceeded,

    /// <summary>The handshake of the current attempt failed, for any reason.</summary>
    HandshakeFailed,

    /// <summary>The server admitted the player, or took its session back.</summary>
    Accepted,

    /// <summary>
    /// The server no longer had the session of the token and admitted the player as a new one in the same answer.
    /// </summary>
    AcceptedAsNew,

    /// <summary>The server refused the player.</summary>
    Refused,

    /// <summary>The answer to the admission did not arrive in time.</summary>
    AdmissionDeadline,

    /// <summary>No packet arrived from the server for the silence deadline.</summary>
    Silence,

    /// <summary>A packet arrived through the connection that had gone silent.</summary>
    Packet,

    /// <summary>The reconnect policy allows the next attempt.</summary>
    RetryDue,

    /// <summary>The client tried to take its session back for the whole give-up deadline.</summary>
    GiveUp,

    /// <summary>The server ended the session, by a kick or because it stopped.</summary>
    Ended,

    /// <summary>The player leaves.</summary>
    Leave,
}

/// <summary>
/// What the connection does when a transition happens. Every transition is also raised as an event, whatever its
/// action, so the actions only say what changes inside the connection and on the transport.
/// </summary>
internal enum ClientConnectionAction
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>Starts a handshake on a new connection, counted as an attempt while resuming.</summary>
    StartAttempt,

    /// <summary>Records the reason and forgets the session token.</summary>
    RecordFailure,

    /// <summary>Cancels the attempt and drops the deadlines.</summary>
    CancelAttempt,

    /// <summary>Sends the client's data through the new connection and arms the admission deadline.</summary>
    SendClientInfo,

    /// <summary>Disarms the admission deadline and clears the last failure.</summary>
    Admit,

    /// <summary>
    /// Disarms the admission deadline, closes the connection, records the reason and forgets the session token.
    /// </summary>
    CloseAndRecordFailure,

    /// <summary>Disarms the admission deadline and closes the connection.</summary>
    Close,

    /// <summary>Tells the server the player leaves, closes the connection and forgets the session token.</summary>
    SendLeaveAndClose,

    /// <summary>Schedules the first attempt by the policy and arms the give-up deadline.</summary>
    BeginResuming,

    /// <summary>Drops the scheduled attempt and the give-up deadline.</summary>
    EndResumingOnOldConnection,

    /// <summary>Disarms the admission deadline and schedules the next attempt by the policy.</summary>
    ScheduleRetry,

    /// <summary>
    /// Disarms the admission and give-up deadlines: the server took the session back, and the reliable channel
    /// goes on where the old connection left it.
    /// </summary>
    Resume,

    /// <summary>
    /// Disarms the admission and give-up deadlines: the server opened a new session instead. The old session's
    /// reliable channel was already dropped on the receive thread when the answer arrived, before any packet of the
    /// new session could be confirmed, so this action finds a fresh channel.
    /// </summary>
    Reenter,

    /// <summary>
    /// Cancels the attempt, drops the deadlines, closes the connection, records the reason and forgets the session
    /// token.
    /// </summary>
    CancelAndRecordFailure,

    /// <summary>Cancels the attempt, drops the deadlines and closes the connection.</summary>
    CancelAndClose,

    /// <summary>Clears the failure the player was shown.</summary>
    AcknowledgeFailure,
}

/// <summary>
/// The next state and the action of one transition.
/// </summary>
/// <param name="Next">The state after the transition.</param>
/// <param name="Action">The action the connection performs.</param>
internal readonly record struct ClientConnectionTransition(ConnectionState Next, ClientConnectionAction Action);

/// <summary>
/// The transition table of the client connection. Every pair of state and event that is not listed keeps the state
/// and does nothing, so the result of an attempt that was already cancelled can never move the connection.
/// </summary>
internal static class ClientConnectionAutomaton
{
    private static readonly Dictionary<(ConnectionState, ClientConnectionEvent), ClientConnectionTransition> Table = new()
    {
        [(ConnectionState.Disconnected, ClientConnectionEvent.Connect)] =
            new(ConnectionState.Connecting, ClientConnectionAction.StartAttempt),

        [(ConnectionState.Connecting, ClientConnectionEvent.HandshakeSucceeded)] =
            new(ConnectionState.Admitting, ClientConnectionAction.SendClientInfo),
        [(ConnectionState.Connecting, ClientConnectionEvent.HandshakeFailed)] =
            new(ConnectionState.Failed, ClientConnectionAction.RecordFailure),
        [(ConnectionState.Connecting, ClientConnectionEvent.Leave)] =
            new(ConnectionState.Disconnected, ClientConnectionAction.CancelAttempt),

        [(ConnectionState.Admitting, ClientConnectionEvent.Accepted)] =
            new(ConnectionState.Connected, ClientConnectionAction.Admit),
        [(ConnectionState.Admitting, ClientConnectionEvent.AcceptedAsNew)] =
            new(ConnectionState.Connected, ClientConnectionAction.Admit),
        [(ConnectionState.Admitting, ClientConnectionEvent.Refused)] =
            new(ConnectionState.Failed, ClientConnectionAction.CloseAndRecordFailure),
        [(ConnectionState.Admitting, ClientConnectionEvent.AdmissionDeadline)] =
            new(ConnectionState.Failed, ClientConnectionAction.CloseAndRecordFailure),
        [(ConnectionState.Admitting, ClientConnectionEvent.Leave)] =
            new(ConnectionState.Disconnected, ClientConnectionAction.Close),

        [(ConnectionState.Connected, ClientConnectionEvent.Silence)] =
            new(ConnectionState.Resuming, ClientConnectionAction.BeginResuming),
        [(ConnectionState.Connected, ClientConnectionEvent.Ended)] =
            new(ConnectionState.Failed, ClientConnectionAction.CloseAndRecordFailure),
        [(ConnectionState.Connected, ClientConnectionEvent.Leave)] =
            new(ConnectionState.Disconnected, ClientConnectionAction.SendLeaveAndClose),

        [(ConnectionState.Resuming, ClientConnectionEvent.Packet)] =
            new(ConnectionState.Connected, ClientConnectionAction.EndResumingOnOldConnection),
        [(ConnectionState.Resuming, ClientConnectionEvent.RetryDue)] =
            new(ConnectionState.Resuming, ClientConnectionAction.StartAttempt),
        [(ConnectionState.Resuming, ClientConnectionEvent.HandshakeSucceeded)] =
            new(ConnectionState.Resuming, ClientConnectionAction.SendClientInfo),
        [(ConnectionState.Resuming, ClientConnectionEvent.HandshakeFailed)] =
            new(ConnectionState.Resuming, ClientConnectionAction.ScheduleRetry),
        [(ConnectionState.Resuming, ClientConnectionEvent.AdmissionDeadline)] =
            new(ConnectionState.Resuming, ClientConnectionAction.ScheduleRetry),
        [(ConnectionState.Resuming, ClientConnectionEvent.Accepted)] =
            new(ConnectionState.Connected, ClientConnectionAction.Resume),
        [(ConnectionState.Resuming, ClientConnectionEvent.AcceptedAsNew)] =
            new(ConnectionState.Connected, ClientConnectionAction.Reenter),
        [(ConnectionState.Resuming, ClientConnectionEvent.Refused)] =
            new(ConnectionState.Failed, ClientConnectionAction.CancelAndRecordFailure),
        [(ConnectionState.Resuming, ClientConnectionEvent.GiveUp)] =
            new(ConnectionState.Failed, ClientConnectionAction.CancelAndRecordFailure),
        [(ConnectionState.Resuming, ClientConnectionEvent.Ended)] =
            new(ConnectionState.Failed, ClientConnectionAction.CancelAndRecordFailure),
        [(ConnectionState.Resuming, ClientConnectionEvent.Leave)] =
            new(ConnectionState.Disconnected, ClientConnectionAction.CancelAndClose),

        [(ConnectionState.Failed, ClientConnectionEvent.Leave)] =
            new(ConnectionState.Disconnected, ClientConnectionAction.AcknowledgeFailure),
    };

    /// <summary>
    /// The transition for the event in the state.
    /// </summary>
    /// <param name="state">The current state.</param>
    /// <param name="connectionEvent">The event.</param>
    /// <returns>The next state and the action to perform.</returns>
    public static ClientConnectionTransition Next(ConnectionState state, ClientConnectionEvent connectionEvent)
    {
        return Table.TryGetValue((state, connectionEvent), out ClientConnectionTransition transition)
            ? transition
            : new ClientConnectionTransition(state, ClientConnectionAction.None);
    }
}
