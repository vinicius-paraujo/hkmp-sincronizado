<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/readme/wordmark-dark.png">
    <img src="assets/readme/wordmark-light.png" alt="Sincroniza" width="440">
  </picture>
</p>

<p align="center"><i>“Whoever has a friend, even a single one, no matter where they find themselves, will never suffer from loneliness.”</i><br><sub>Amyr Klink</sub></p>

<p align="center">
  <a href="https://github.com/vinicius-paraujo/sincroniza">Sincroniza</a> ·
  <a href="https://sincroniza.markineo.com.br">Documentation</a> ·
  <a href="https://discord.gg/HVKdkHvQ9t">Discord</a> ·
  <a href="https://github.com/Extremelyd1/HKMP">Original HKMP</a>
</p>

---

# HKMP Sincronizado

A version of [HKMP](https://github.com/Extremelyd1/HKMP) 3.0.0 for [Sincroniza](https://github.com/vinicius-paraujo/sincroniza), a mod that turns Hollow Knight into a shared playthrough: fights, abilities, inventory and progress belong to the whole group. The Sincroniza installer installs this build, so players never build or install it by hand.

If you don't use Sincroniza, use the [original HKMP](https://github.com/Extremelyd1/HKMP).

## Why a fork, and not a contribution to HKMP?

It's the first question everyone asks, so it comes first.

HKMP was built on a simple premise: the player who walks into a room first, the *scene host*, runs that room's enemies, and that hardly ever changes. Everyone else sees copies that follow what the scene host sends. Handing the room over exists, but only when the scene host leaves, and the code treats it as a rare event. The same goes for the network: the connection *is* the player, and when it drops, the player goes back to the menu.

Sincroniza starts from the opposite premise. In a shared fight, the scene host can die, disconnect or go quiet at any moment, and the fight has to carry on exactly where it was, in the middle of an attack if that's where things were. A player whose network drops for a few seconds has to stay in the game. That isn't one more feature on top of HKMP. It changes the ground HKMP stands on: the transport, how players get into the server, the threads, the entity system, and what addons can expect from all of them.

A few of the fixes here are small and self-contained, and they also break the original HKMP. Those are marked **upstream** below, and we want to offer them to the HKMP author one by one. The rest only make sense together, and together they change assumptions other HKMP addons rely on. Sending them as pull requests would mean asking HKMP to adopt Sincroniza's premise, which isn't our call to make.

There's also the timing. HKMP 3.0.0 lives on the main branch of the original repository but was never released; the latest release is still 2.4.3. Between October 2025 and late November 2026 the repository received one small fix. Sincroniza needs 3.0.0 working now.

All credit for HKMP goes to [Extremelyd1](https://github.com/Extremelyd1) and its contributors.

## At a glance

The first commit of this repository is an exact copy of upstream commit [`f7c35d9`](https://github.com/Extremelyd1/HKMP/commit/f7c35d96f84c3d7b671fc4283795a07b4df97227) (HKMP 3.0.0). Every change since then is its own commit, with a message that explains why it was made.

| Area | What changed | Read more |
|---|---|---|
| [Connection and session](#connection-and-session) | A dropped connection no longer drops the player; reconnection without leaving the game | [How Sincroniza handles the network](https://sincroniza.markineo.com.br/internals/network/) |
| [Packet delivery](#packet-delivery) | Framed fragments, one resend per lost packet, a reliable channel that survives reconnection | [How Sincroniza handles the network](https://sincroniza.markineo.com.br/internals/network/) |
| [Threads and the scene host](#threads-and-the-scene-host) | One owner for each piece of state; the server decides who runs each room, with epochs | [Threads and scene host](https://sincroniza.markineo.com.br/internals/network-threads/) |
| [Entities](#entities) | Roles as objects, a two-phase handover, one body state, two authority models | [How Sincroniza handles entities](https://sincroniza.markineo.com.br/internals/entities/) |
| [Shared world](#shared-world) | Inventory, map and world progress belong to the group; enemies come back at benches | [Shared progress](https://sincroniza.markineo.com.br/game/shared-progress/) |
| [Joining, hosting and the menu](#joining-hosting-and-the-menu) | Clean sessions, clear refusals, a translated menu | [Host and connect](https://sincroniza.markineo.com.br/play/host-and-connect/) |
| [For addons](#for-addons) | Thread contract, connection events, log sinks, reentrant actions | |

The packet format changed, so a client and a server must run the same build of this fork. The assembly keeps the version number 3.0.0, and the Sincroniza installer tells builds apart by their SHA-256.

## What changed

What follows is an overview. Each area has a full article in the [documentation](https://sincroniza.markineo.com.br), with the reasoning and more diagrams.

### Connection and session

HKMP treated the connection and the player as the same thing. Four things kept a game from surviving a shaky network: the server did one handshake at a time for everyone, with no deadline; the session was tied to the address and port, so a tunnel that changed the port made the player look like a stranger with a name already in use; five seconds without packets sent the player back to the menu; and data that arrived before its handler existed was confirmed and then thrown away.

The fork pulls apart three ideas HKMP treated as one:

- the **peer** is the encrypted connection with an address;
- the **session** is the player's presence in the game, identified by a token the server hands out on entry;
- the **player** is identified by their authentication key.

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Admitting
    Admitting --> Active: accepted
    Admitting --> Refusing: refused
    Refusing --> Ended: reason delivered
    Active --> Suspended: 5 s of silence
    Suspended --> Active: packet or resume
    Suspended --> Ended: 30 s, leave or game reopened
    Active --> Ended: leave
```

A silent session is **suspended**, not dropped. The rooms it ran go to another player, so no fight waits for it, and the client tries to resume over a new connection with its token. After 30 seconds the server ends the session, and a late attempt gets in as a new player in the same answer. A player who reopens a closed or crashed game replaces their own suspended session instead of being refused as "name in use".

Getting in goes through a stateless cookie filter, one peer per address, up to four handshakes at once with a deadline each, and an admission step that always says why a player was refused. Every network deadline lives in a single table, `ConnectionTimeouts`, and the relations between them are tested.

### Packet delivery

- **Upstream:** a packet larger than 1200 bytes was cut into datagrams with no fragment header, and the receiver joined them assuming none was lost or reordered. One lost fragment misaligned every packet after it until the client reconnected. Each fragment now carries the packet's identifier, its index and the total, and an incomplete packet is dropped after one second like any other lost packet.
- Lost reliable data is resent once per packet, in rounds of limited size. Before, every resend was added to the next packet, and a burst of losses built ever larger packets that were easier to lose again.
- A lost packet whose data arrived through a resend no longer confirms the older data it carried. The send timer no longer runs two sends at once, which gave two packets the same number.
- The reliable channel belongs to the session, not the connection. When resuming switches connections, the numbering, the record of what arrived and what still needs confirming all come along, so no reliable data is lost or handled twice.
- **Upstream:** the chunk sender resets its state at the start of each chunk. A second large transfer in the same process used to overflow the index and leave the connection in `Connecting` forever.
- **Upstream:** a client reused its update state across connections, so after a reconnection its acknowledgements pointed to the previous session's packets.

### Threads and the scene host

In HKMP 3.0.0, Unity's main thread, the packet thread and the timers all changed the server's state with no coordination. The fork follows one rule: each piece of state has a single thread that owns it, and the others hand it messages.

- On the **server**, a dedicated core thread owns sessions, admission, rooms and server addons. The network thread runs under a supervisor that restarts it and gives up, with a reason, after five crashes in a row.
- On the **client**, Unity's main thread owns everything, and the other threads post to a mailbox it empties once per frame. A message that fails no longer takes the rest of the round with it.
- Hosting a game is a sequence of states: the save only loads once the server is open and the local client is in, and any failure undoes everything before returning to the menu.

The server now decides the scene host of every room in one place, `RoomHostAssignment`. Every reason for a handover, whether the scene host left, went silent or disconnected, goes through the same method. The pick prefers players who are answering, then the host of the game, then the lowest id.

```mermaid
sequenceDiagram
    participant A as Player A (epoch 3)
    participant S as Server
    participant B as Player B
    S->>B: you are the scene host, epoch 4, dead enemies
    S->>A: you are no longer the scene host
    A-->>S: late state from epoch 3
    Note over S: epoch 3 is not 4: state dropped
    A-->>S: death from epoch 3
    Note over S: deaths are facts: accepted and passed on
```

Each stretch of a room under the same scene host has an **epoch**, and every message about its enemies carries one. A late message from the previous scene host can no longer undo what the new one did. Deaths are the exception: the server keeps the list of dead enemies for every room, and the new scene host receives it with the handover.

- **Upstream:** when a player disconnected, they were removed before the handover, which then found nobody to hand over to, and every enemy in the room froze.
- **Upstream:** the "already in scene" packet referenced live state-machine data, and the send thread could read it while it was being merged. The player entering the room then got no initial state for its enemies.

### Entities

Every synced enemy is an `Entity` with two objects: the **original**, the game's own enemy, which runs on the scene host, and the **replica**, which repeats what comes over the network on everyone else's game. In Sincroniza the switch between them happens all the time, so most of this fork is about that moment.

The original `Entity` class had about 1,770 lines and answered "am I the scene host?" with booleans everywhere. It's now split by job (publishing, replication, handover, game hooks, hierarchy), and the role is an object, using the *State* pattern:

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Undetermined
    Undetermined --> Host: this player hosts
    Undetermined --> Replica: someone else hosts
    Host --> Replica: MakeClient
    Replica --> Host: MakeHost
```

Becoming the scene host happens in two phases. First every entity in the room gets ready: its body is placed, what's switched on is restored, the physics come back and the state machines receive the previous host's values. Only then do all the machines re-enter their states, in the same frame, so a projectile that reports back to its boss never finds the boss still waiting.

Re-entering a state means running its actions again, and some actions can't happen twice. A table of action categories decides what runs again: deciding, waiting, detecting and moving do; creating, notifying, accumulating and effects don't. Addons can mark their own actions with an attribute.

Other changes in the same area:

- **Body state.** Visibility, life, collision, animation and damage now travel together in one `BodyState`, sent whole on every change and periodically. A lost message no longer leaves a replica half drawn.
- **Drawn the same for everyone.** The body state also carries how the body and its own children are drawn: sprite, colours and the clip under way, with how far it got. A replica shows exactly what the scene host shows, also when it sits inside another entity, and a body taken back keeps its look, so a mask faded to clear doesn't come back dark.
- **Velocity.** The scene host sends its body's velocity when it changes. A new host goes on moving as the body did, even in the first frames of a dash, which positions alone couldn't show.
- **Two authority models.** A *followed* entity, such as an enemy, runs only on the scene host. A *local* entity, such as an arena or a controller, runs on every player, and a handover only gives it the host role. An arena that brings in a wave on this player keeps that wave where it put it.
- **Placing the body.** The new host places the body where the previous host last reported it, or where the room placed it when nothing was ever sent. A replica can fall while a boss stands still during an intro.
- **Initialization once.** An entity's initialization runs once across every change of scene host, and its scale and the references it found are kept.
- **Children.** Hornet's needle and its tink are child entities that change owners with her. A Spiny Husk corpse is its own entity, so its spines are the same for everyone.
- **Boss scenes.** The objects of a boss scene loaded on top of the room are taken over at a handover too.
- **Camera locks** are no longer synced. Each player runs the room's locks themselves, so a lock the room switches on by itself, as after the Soul Master's floor breaks, works for everyone.
- **Loose parts.** Parts an enemy takes out of its body, such as a Mawlurk's cover or a Moss Charger's attack range, are shown once, alongside the original, and keep their machine's state when shown or hidden. Parts that leave the body as it starts go back where the room put them, also when the body starts in the middle of a fight.
- **Walkers.** Tiktiks and crawlers begin walking only once, when they start. A new scene host begins the walk again, heading the way the body was handed over.
- **Initialization.** An entity's initialization no longer sends events to other machines. Broken Vessel's corpse used to switch off the Parasite Balloons in its room for every player.
- **Registry lookups.** An object is matched against the entity registry once, not every frame, so a room with hundreds of parts no longer slows the scene host down.
- **Upstream:** an entity whose original had been destroyed threw an exception that stopped the handover, and the entities after it, often the boss, never got a host. Each entity is now handed over on its own.

### Shared world

These changes are mostly data, in `Resource/save-data.json`, which says for each save field whether it belongs to the server or to each player.

- 158 inventory fields are shared, such as abilities, charms, masks, vessels, notches, keys and consumables, including seven HKMP didn't sync.
- Area maps, placed markers and the NPC progress that changes the world are shared; journal notices stay per player.
- **Upstream:** 832 room objects that reset at benches are semi-persistent, and the server forgets them on request. Before, an enemy killed by anyone stayed dead for the whole group until the end of the save.
- The two-stop lifts of the Stag stations and Crystal Peak are synced entities, like the City lifts.
- Geo rocks and new persistent values are accepted from any player.

### Joining, hosting and the menu

- **Upstream:** a login completed before its response was queued, and a rejected client kept its session, so a retry couldn't connect.
- **Upstream:** the server save lived as long as the game, so hosting again kept the previous session's players. Each hosted session now starts empty.
- **Upstream:** receiving the save enabled the dash for every player who joined, with or without the Mothwing Cloak.
- **Upstream:** stopping the server cleared the player list without telling addons that each player left.
- Update packets received while joining wait until their handlers exist.
- The multiplayer menu was redesigned, with its text and errors translated into the game's language. A refusal says why, such as a name already in use, the same key in another game or a different Sincroniza version. The quick map shows each player's ping.

### For addons

HKMP addons should keep working, but we haven't tested any yet. What's new for them:

- **Thread contract.** Server addon handlers, player events and commands run on the server core; `Schedule`, `RunInBackground` and `Post` move work on and off it. Client addon handlers and events run on Unity's main thread.
- **Connection events.** The client reports when the server goes silent and when it answers again, so an addon can pause the game during a reconnection.
- **Log sinks.** `Hkmp.Logging.LogSinks.Add` lets an addon receive HKMP's own messages. Repetitive detail moved to the debug level: a ten-minute session went from about 1.5 MB of log to about 130 kB.
- **Reentrant actions.** An addon's state-machine action can declare how it behaves when a new scene host re-enters its state.

## Working with the fork

The full guide, including when a change belongs here and when it belongs in the mod, is in [The HKMP fork](https://sincroniza.markineo.com.br/contributing/hkmp-fork/).

### Building

Requirements: the .NET SDK and a Hollow Knight 1.5 install with the [Modding API](https://github.com/hk-modding/api).

1. Clone the repository:

   ```
   git clone https://github.com/vinicius-paraujo/hkmp-sincronizado.git
   ```

2. Copy `HKMP/LocalBuildProperties_example.props` to `HKMP/LocalBuildProperties.props` and fill in both properties. That file is ignored by git, and the game's assemblies are never part of this repository.

   | Property | What to set |
   |---|---|
   | `References` | The game's `hollow_knight_Data\Managed` folder, with the Modding API installed |
   | `OutputDirectory` | The `Mods\HKMP` folder of the game copy you test with |

3. Build in Release:

   ```
   dotnet build HKMP/HKMP.csproj -c Release
   ```

Each build copies `HKMP.dll` to `OutputDirectory`. Close the game first, because Windows locks the files it has loaded.

### Tests

```
dotnet test -c Release
```

The tests go from the cheapest layer to the most expensive:

1. **`HKMP.Tests`** covers the parts that run without the game: state tables, the handover's choices (position, activity, clips, re-entry), fragment reassembly, pending resends, the order of scene host decisions and the copy of state-machine data across threads. It compiles those source files against small doubles of the Unity types, so it needs no game assemblies.
2. **`HKMP.NetworkTests`** runs the real transport of the built `HKMP.dll` behind a proxy that delays, drops, duplicates, reorders and silences datagrams: admission, reconnection, resends and the scene host assignment.
3. **In the game**, the Sincroniza development mod drives two or three game copies through automated scenarios: boss fights with bursts of scene host changes, silence in both directions, expired sessions and games closed by force, on the same machine and through an internet tunnel.

### Testing with Sincroniza

The mod builds against the HKMP installed in the game's `Mods\HKMP` folder, so once the fork is built there, the next mod build uses it. To test with two game copies, both need the same `HKMP.dll`.

Players never build the fork. The installer carries a fixed HKMP build and accepts only the hash registered in its code, so a change reaches players when a Sincroniza version is released: the maintainer builds the accepted commit from a clean export and registers its hash in the installer. If you install Sincroniza over a copy with your own build, the installer asks before replacing it.

## Contributing

Before starting something big, open an [issue](https://github.com/vinicius-paraujo/hkmp-sincronizado/issues) or talk to us on [Discord](https://discord.gg/HVKdkHvQ9t). Sincroniza is in beta, and the way the mod and the fork talk to each other still changes between versions.

- **Where it goes.** If an enemy freezes, disappears or comes back to life after the scene host changes, or the connection misbehaves, the cause is almost always here. Group rules, such as the wait, the difficulty or the Geo, belong in the [mod](https://github.com/vinicius-paraujo/sincroniza).
- **Code style.** The fork follows the original HKMP style, described in [CONTRIBUTING.md](CONTRIBUTING.md) and applied by `.editorconfig`. Comments explain why, in English.
- **Commits.** One change per commit, with an English message that explains why it was made. The history is what lets fixes be offered to the original HKMP one at a time.
- **Tests.** Cover a change in the cheapest layer that can show it. Behaviour that only the game can show goes through the mod's scenarios.
- **Changes in both repositories.** Open a pull request in each, say in each description which depends on which, and make sure the mod still builds against the current fork. The fork's pull request is reviewed first.

## Known issues

- Compatibility with other HKMP addons has not been tested.
- The game's host is still a single point of failure: if their game closes, the session ends for everyone.
- Through a tunnel, every player arrives with the same address, so banning by address bans everyone using it. Ban by key instead.

## License

HKMP is licensed under the [GNU Lesser General Public License v2.1](LICENSE), and so is this fork. All credit for HKMP goes to [Extremelyd1](https://github.com/Extremelyd1) and the HKMP contributors.

Hollow Knight is a trademark of Team Cherry. This project is not affiliated with or endorsed by Team Cherry.
