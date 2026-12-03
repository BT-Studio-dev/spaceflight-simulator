# Multiplayer astronauts: investigation, not implemented

The supplied SFS 1.6 game has `WorldSave.Astronauts` with a crew roster,
world crew, EVA, flags and collected-rock entries; `AstronautManager` creates
and removes EVA actors and flags. The supplied Astronautas mod also maintains
separate appearance and flag-choice state. The current multiplayer world-load
patch replaces `AstronautState.main.state` with a new empty state, and the
existing world state and packets only initialize and synchronize rockets.
Therefore installing Astronautas on two clients does **not** establish shared
crew, EVA, flags, ownership, collision, movement or persistence.

A safe implementation requires an explicit, versioned protocol for roster and
spawn/board/exit/flag events, identifiers and authority checks, snapshot/join
and disconnect/reconnect handling, state/save migration, asset-name handling,
UI for failure, and test coverage for loss, out-of-order messages, conflicting
names and server/client version mismatches. It needs gameplay verification with
at least two real clients and both the in-game host and dedicated server.
Do not change the released network protocol, overwrite saves, or claim astronaut
multiplayer support until those paths are implemented and validated.

The display-only timestamp policy in this update does not implement astronaut
packets or any of these requirements, and it cannot fix all sources of jitter.
