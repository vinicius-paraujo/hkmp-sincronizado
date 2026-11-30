# Contributing to HKMP Sincronizado

Thanks for wanting to help. This fork exists so [Sincroniza](https://github.com/vinicius-paraujo/sincroniza) can run on HKMP 3.0.0, and every change here has to keep that playthrough working while the scene host changes and the network drops. The [README](README.md) explains why the fork exists and what it changes; [The HKMP fork](https://sincroniza.markineo.com.br/contributing/hkmp-fork/) in the documentation covers the same ground as this file, in more detail.

Sincroniza is in beta. The way the mod and the fork talk to each other still changes between versions, so before starting something big, open an issue or talk to us on [Discord](https://discord.gg/HVKdkHvQ9t) to agree on the approach.

## Is it the fork or the mod?

Most changes belong in the [Sincroniza repository](https://github.com/vinicius-paraujo/sincroniza). A change comes here when the problem is inside HKMP itself:

- **the connection:** silence, reconnection, resends, admission and packet reading;
- **the scene host:** who runs each room and how the room passes to another player;
- **entities:** how enemies are initialized, handed over, re-entered and kept dead;
- **the save:** which fields are shared and which belong to each player, in `Resource/save-data.json`.

If an enemy freezes, disappears or comes back to life after the scene host changes, the cause is almost always here. If the problem is a group rule, such as the wait, the difficulty or the Geo, it's in the mod.

If the bug also happens in the [original HKMP](https://github.com/Extremelyd1/HKMP), say so. Those fixes are marked **upstream**, so they can be offered to the HKMP author.

## Issues

Search the existing issues before opening one. An issue can be:

- **a bug:** what you did, what happened and what you expected. Attach the logs of every game copy involved, say who was the scene host if you know, and whether you played on the same machine, the same network or through a tunnel;
- **an enhancement:** what you want and which parts of the fork would have to change for it;
- **a question** about the code or the way something works.

## Pull requests

- **One change per pull request.** If it's too big, split it by subsystem.
- **One change per commit,** with an English message that explains why it was made, not only what. The history is what lets fixes be offered to the original HKMP one at a time.
- **Describe the change** so someone can understand what broke, what you changed and how you tested it, without reading the diff first.
- **Find the cause before the fix.** A change that hides a symptom, such as a retry or a delay, needs to say why the cause can't be fixed instead.
- **Changes in both repositories.** When a fix needs a part here and a part in the mod, open a pull request in each, say in each description which depends on which, and make sure the mod still builds against the current fork, or say that it only builds with the new one. The fork's pull request is reviewed first.

You don't need to touch the Sincroniza installer or its hashes. The maintainer builds the accepted commit and registers it when a version is released.

## Tests

Cover a change in the cheapest layer that can show it:

1. **`HKMP.Tests`** for logic that runs without the game: rules, tables and choices. It compiles the fork's source files against small doubles of the Unity types. Pull the decision out of the game code into a small class if that's what it takes to test it.
2. **`HKMP.NetworkTests`** for the connection, admission and resends, against the real transport behind a fault proxy.
3. **In the game,** through the scenarios of the Sincroniza development mod, for what only the game can show, such as a handover in the middle of a boss fight.

Run the tests before opening the pull request:

```
dotnet test -c Release
```

## Code style

The fork keeps the original HKMP style, applied by [`.editorconfig`](.editorconfig) (exported from JetBrains Rider, so some settings may not carry over to other editors).

**Comments.** In English. Explain why the code does what it does, especially when it works around something in the game. Document public members; trivial code needs no comment.

**Structure.** Prefer small classes with one job and names that say what they do. Code is read far more often than it's written, and a handover bug is much easier to find in a class that does one thing.

**Indentation.** Spaces, 4 per level.

**Naming.**

| Element | Style |
|---|---|
| Types, namespaces, methods, properties, events, enum members, local functions | `UpperCamelCase` |
| Interfaces | `IUpperCamelCase` |
| Type parameters | `TUpperCamelCase` |
| Non-private fields, constants, static readonly fields | `UpperCamelCase` |
| Private instance and static fields | `_lowerCamelCase` |
| Local variables, local constants, parameters | `lowerCamelCase` |

**Syntax.**

- Use `var` where the type is clear from the context.
- Write `private` for type members and `internal` for types explicitly where it applies.
- Always use braces for `if`, `for`, `while` and similar statements, at the end of the line (K&R style).
- Put a space before the parentheses of `if`, `for` and `while`, but none inside them.
- Put spaces around binary operators and after commas, never before commas.

For anything else, follow the code around the change.
