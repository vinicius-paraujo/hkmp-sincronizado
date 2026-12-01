namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Tells how long a state entered again at a handover keeps only the actions chosen to run again: for its own entry
/// alone. The first state the machine enters after it, whatever it is, is ordinary play.
/// </summary>
/// <remarks>
/// A state that ends at once without the actions left out can lead the machine back into it within the same frame,
/// before the handover gives the state its actions back. The Mantis Lords' Battle Sub entered 'High Throw' without
/// the delayed message that holds it there, went through 'Set Subs' and 'Choose Move' back into it, and looped until
/// PlayMaker switched the machine off; the next host found no state to resume and started the fight's second phase
/// over, waiting for a signal that had already come.
/// </remarks>
/// <typeparam name="TState">The type of the machine's states.</typeparam>
internal sealed class ReentryScope<TState> where TState : class {
    private readonly TState _state;
    private bool _stateEntered;

    public ReentryScope(TState state) => _state = state;

    /// <summary>Whether the entry again is over, so the state has all of its actions again.</summary>
    public bool Ended { get; private set; }

    /// <summary>Notes a state the machine enters.</summary>
    public void Entered(TState entered) {
        if (Ended) return;
        if (!_stateEntered && ReferenceEquals(entered, _state)) {
            _stateEntered = true;
            return;
        }

        Ended = true;
    }
}
