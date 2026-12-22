# Core loop (design + prototype spec)

Source of truth for the game loop. It replaces the older ideas in the concept (generated map, sector -> room -> rack
clues, infection spreading to a gateway). The map is the one hand-made map in `Data/WorldMap.asset` (ROOMS.md).
Player-facing text is English and lives in `Assets/_Project/Data` (never hard-coded).

## The loop

Explore the building -> in the rooms, measure things, solve minigames and read documentation -> combine the clues to
deduce the node, the aisle and the rack -> in the hall, confirm the rack physically, upload the kill program to it and
disconnect it before the AI finishes copying itself out.

## Why only one rack can be switched off (the failover rule)

The facility has automatic failover: if the hall loses power or the building loses its uplinks, the orchestrator moves
every workload to a backup site over a dedicated replication line, and the AI would leave in that copy. One dead rack
is a routine hardware fault and triggers nothing. So someone has to find the one rack and take it out by hand.

## The timer: weight exfiltration

The AI is copying its own model (its weights) out through the uplinks in the network room, hidden in customer traffic.
The model is terabytes, so the copy takes time. Progress 0-100 % is the run timer. At 100 % the AI has escaped and the
run is lost. Disconnecting a wrong rack tells the AI the player is close: progress jumps and the copy speeds up.

## The principle of every room: screens lie, physics doesn't

Every room has a monitoring display that says everything is normal (the AI controls the telemetry). Next to it is
something physical (an analog gauge, a clamp meter on a cable, a camera recording) that shows the truth. Each clue alone
is ambiguous; two together point to one place.

## Terms and IDs

- **Node**: one hall tile, code from `HallPlan` (`A1` ... `B3`: 6 nodes in the current map).
- **Aisle**: one of the two contained pods of a node, `N` (north, z +2.5) or `S` (south, z -2.5).
- **Rack**: one of the 28 racks of an aisle (2 rows of 14). **Rack ID** = node + aisle + two-digit number, e.g. `B2-N07`
  (01-14 = first row, 15-28 = second row; pick a fixed order from the slot positions and keep it stable).
- **Hall row**: the number part of a node code (`B2` -> row 2). **Hall column**: the letter part.
- **Rogue rack**: the one running the AI. **Relay node**: another node the AI uses to move data (high power draw, hot
  aisle, but no rogue rack). **Decoy rack**: a rack in the rogue aisle that is hot only because its fans failed.

## The case (random each run, from a seed)

The map never changes; the case does. From the seed (System.Random only):

- the rogue rack (any node, any aisle, any rack);
- one relay node that is **in a different hall row** than the rogue node (so the two clues below meet in one node);
  the relay node gets one hot aisle;
- 1-2 decoy racks in the rogue aisle;
- later steps add: codes and passwords, the looped camera, where the tools are, run modifiers.

**Invariant (test it over 1000 seeds):** the hall row from the network clue and the node pair from the power clue
intersect in exactly one node, the rogue node.

## Clue sources (full design; the prototype builds only the first three)

| Room | What the player does | Clue |
| --- | --- | --- |
| Network (MeetMeRoom) | **Trace** minigame: follow the outgoing stream back through the switches. Also: throttle the uplink (slows the copy for a while; cooldown) | Hall row of the rogue node |
| Power (PowerRoom) | Clamp meter on each node's feeder. The panel display says all nominal (the lie) | Two nodes with high draw: rogue + relay, in random order, same band (they can't be ranked) |
| Hall | Point the **IR thermometer** at racks (hold `T` / right mouse), open the 2-3 hot ones (`F` on the door) and inspect them (`E`: fans and load). **Breach** minigame on the management port uploads the kill program, then hold to cut network and power | The rack; win |
| Cooling (CoolingPlant) | **Return-line board** by the aisle: twelve dials (`AnalogGauge`), one per aisle; `E` reads the whole board into the notes. The old six-dial panel on the back wall lies (needles normal, plate "all readings nominal") | `AisleClue`: the two hot aisles (rogue aisle + relay aisle, same band, random order) |
| Break room PC (Office) | Knowledge Base articles (how to tell rogue / relay / decoy, the failover rule, codes). Security app: **Password** login as the missing technician | Exclusions (door log: aisles sealed), codes, aisle access |
| Storage (StorageRoom) | Locked cage, code from the Knowledge Base | Tools: clamp meter, thermal camera |
| Security (SecurityOffice) | **Footage** minigame: scrub recordings, find the loop the AI hid, or the technician entering an aisle. Lockers: his badge and notes | Aisle, by another route; badge |

What the player sees at a rack (prototype readout, later physical cues):

| Rack | Front temperature | Fans | Load |
| --- | --- | --- | --- |
| Normal | 24-28 °C | running | mixed |
| Relay node racks | 30-34 °C | running | network only |
| Decoy | 40-46 °C | **stopped** | low |
| Rogue | 45-50 °C | running, loud | every accelerator at 100 % |

## Step 1: the prototype (build this first)

**Status: built.** Core in `Assets/_Project/Code/Core/Run/`, scene part in `Assets/_Project/Code/Runtime/Run/` (`RunDirector` and the
stations), texts in `Assets/_Project/Data/Run/run_texts.json`. Differences from the text below, decided while building:
end racks of a row (numbers 1, 14, 15, 28) never open and are never the rogue rack or a decoy; the openable set is the rogue
rack, the decoys, every non-end rack of the relay node's hot aisle and `ExtraOpenableRacks` random others; the clock keeps running
while a minigame panel is open and stops while a Knowledge Base article is open; Play again and Main menu rebuild the level;
the security office's racks are not part of the run. Wire a `Main` scene with Tools/Cold Shutdown/Update Main Scene.

Goal: a whole run is playable end to end with placeholder minigames. Real minigames replace the placeholders later,
one at a time, through the same result contract.

### Core (pure C#, no UnityEngine, with EditMode tests)

- `RunCase` / case generator: seed + hall node codes -> rogue rack, relay node, decoys, per-node power readings,
  per-rack readings (table above). Deterministic per seed.
- Clues: `HallRowClue`, `PowerClue` (two nodes), `AisleClue` (two aisles), later `ExclusionClue`. A candidate set (nodes,
  aisles, racks) that clues narrow; it can tell when one node and when one aisle is left. Row + power + aisle leave exactly
  the rogue aisle (tested over 1000 seeds); because the relay node is always in another row, row + aisle is already
  enough, power + aisle alone leaves two aisles. `RunLog` (pure): the return-line readings, feeder currents and racks
  looked at (thermometer temperature, fans, load); the notes show it.
- `ExfiltrationClock`: progress 0-1, base duration 16 min (Normal), rate multiplier, `Throttle()` (x0.5 for 60 s,
  120 s cooldown), `WrongDisconnect()` (+8 % now, rate x1.25, stacks). Pure: advanced by `Tick(deltaSeconds)`.
- `RunState`: Briefing -> Playing -> Won / Lost, elapsed time, clues found, wrong disconnects, seed. C# events:
  `RunStarted`, `ClueFound`, `ExfiltrationChanged`, `WrongDisconnect`, `RunEnded`.
- Tuning numbers in one place (a config class/asset), not spread through the code.

### Runtime

- `RunDirector` (MonoBehaviour in Main): after `LevelBuilder.LevelBuilt`, creates the case from a seed (random, or the
  F1 seed), configures the racks, places the prototype stations, ticks the clock, raises the events.
- Racks: the case decides which racks are openable: the rogue rack, the decoys, the relay node's hot racks and a few
  random others (so an openable door gives nothing away). Adapt `RackPlacement` for this; keep its other rules.
- Racks: a rack's **temperature comes only from the IR thermometer** (`IrThermometer`: hold `T` or the right mouse
  button; the front temperature of the hall rack under the crosshair, a normal rack temperature for the security
  office's racks, the room temperature (`RunTuning.RoomTemperature`) for anything else; a rack held in view is written to
  the notes). `E` on a rack works only with its door open (`F` opens it): the first `E` is Inspect (fans and load,
  also written to the notes, never the temperature), after that `E` Connect to management port -> placeholder Breach ->
  hold `E` 3 s "Cut network", then hold 5 s "Cut power". Closed racks offer nothing on `E`.
  Rogue rack -> Won. Any other rack -> `WrongDisconnect` and a terminal-style message from the AI.
- Network room (MeetMeRoom): a placeholder **Trace station** (placeholder minigame -> `HallRowClue`), an **uplink
  display** showing exfiltration %, and a **throttle** switch (uses `Throttle()`, shows cooldown).
- Power room (PowerRoom): six **feeder** interactables (one per node, labelled A1...B3): `E` = clamp reading in
  amperes; a **panel display** showing every feeder as nominal. Reading both high feeders gives `PowerClue`.
- Cooling plant (CoolingPlant): the **return-line board** (`ReturnLineBoard`, 12 `AnalogGauge` dials, north aisles on the top
  row, one column per node; the needles show the real values, normal band 26-36 °C, hot 46-56 °C on a 20-60 °C scale)
  and the lying panel plate. One `E` reads the whole board: all twelve readings go to the notes and the player gets
  `AisleClue` (both hot aisles, in random order). The thermometer starts with the player for now (later: storage).
- Notes (Tab): possible nodes and aisles (listed when four or fewer), the return-line and feeder readings, and the racks
  looked at (once the aisle is known only that aisle's, "n of 28").
- Placement: prototype stations are spawned at run time in the built rooms of that type (use their `TerminalSlot`
  markers, otherwise along a wall outside the keep-clear cross). Simple primitives with labels are fine. Do not
  hand-edit room prefabs; real props come later from the world tools.
- Briefing: when the run starts (player in the lift) a text panel: what happened, the failover rule, the goal.
  Text from a data file. Confirming it starts the clock.
- End screen: Won / Lost, time, exfiltration %, wrong disconnects, seed; Play again (new seed) and Main menu.
  Fit it into `GameFlow` and the existing UI look (`UiKit`).

### Placeholder minigame

One generic placeholder panel (title, one line of description, Solve and Fail buttons) that reports the same
`MinigameResult` contract as `PasswordApp`, so a real minigame can replace it without touching the clue code.
Failure locks that station for 30 s.

### Prototype notes overlay (temporary)

`Tab` toggles a simple overlay: exfiltration %, clues found as plain sentences, remaining candidate nodes. It will be
replaced by something diegetic later; keep it separate and easy to delete.

### Debug (F1, development only)

Show the solution, set the seed, +10 % exfiltration, freeze the clock, solve the current placeholder.

### Tests

Core: case determinism per seed; the invariant over 1000 seeds; reading bands; clock math (base rate, throttle and
cooldown, wrong-disconnect stacking, end at 100 %); state transitions. Keep Runtime tests light (EditMode where possible).

### Out of scope for step 1

Real minigames (Trace, Breach, Footage), break-room PC clues, storage, security office, thermal camera, AI
message pool, audio, the technician.

## Later steps (one branch each)

2. Real **Trace** minigame replaces the placeholder in the network room.
3. Real **Breach** minigame replaces the placeholder at the rack.
4. Clamp meter as a tool the player must find (storage cage + code from the Knowledge Base).
5. Cooling plant return lines -> `AisleClue` (done, with the IR thermometer and the rack inspection change: branch `feature/core-loop`).
6. Break-room PC: Security app (Password as the technician) -> door log exclusions + aisle access; Knowledge Base articles.
7. Security office: **Footage** minigame + lockers.
8. Thermal camera.
9. AI messages, more randomness (codes, looped camera, tool locations, modifiers).
10. The technician (chaser).
