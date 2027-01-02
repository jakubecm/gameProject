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

## Clue sources (target design; built so far: network, power and cooling as prototype stations, hall)

| Room | What the player does | Clue |
| --- | --- | --- |
| Network (MeetMeRoom) | On the room's **notebook** (the existing prop): the uplink status (exfiltration %) and the **Trace** minigame (follow the outgoing stream back through the switches). **Throttle** is a gamble on the patch panel of the switch rack: pull the right cable and the copy slows for 60 s; pull a wrong one and a customer link drops, the AI notices and the copy speeds up | Hall row of the rogue node |
| Power (PowerRoom) | The feeder cabinet's cables are **not labelled by node**; the wiring diagram (random order each run) is on the cabinet door. Put the **clamp meter** (a tool the player must find) on a cable and hold until the reading settles (2-3 s, the needle swings). The tablet logs "Cable 4: 412 A"; the player maps cables to nodes with the diagram. The panel display says all nominal (the lie) | Two high cables, i.e. rogue node + relay node (same band, can't be ranked) |
| Cooling (CoolingPlant) | The **existing gauge panel** gets 12 dials (two rows of six), one per aisle return line, showing live values; hot needles creep up as the copy progresses. The digital controller display next to it lies | Two hot aisles (rogue aisle + relay aisle) |
| Break room PC (Office) | Knowledge Base articles (procedures, how to tell rogue / relay / decoy, the failover rule, codes such as the workshop cage code). **Security app**: log in as the missing technician. His password can be found in the building (his dog's name on the locker photo plus the day ringed in his calendar, "bruno0312"); the Password minigame is the slower fallback. Behind the login: the door log (aisles sealed, i.e. exclusions), his last messages (where he went) and his access to the aisle doors (locked until then) | Exclusions, a hint, aisle access |
| Workshop (replaces one StorageRoom) | The technician's bench and locker; the tools are in a cage with a keypad (code from the Knowledge Base, new each run) | IR thermometer, clamp meter; lore |
| Security (SecurityOffice) | **Footage** minigame: scrub recordings, find the loop the AI hid, or the technician entering an aisle. Lockers (later) | Aisle, by another route |
| Hall | Sweep with the **IR thermometer** (hold `T` / right mouse), open the 2-3 hot racks (`F`), inspect them (`E`: fans and load), connect the tablet to the management port: **Breach** runs on the tablet (the clock keeps running), then hold to cut network and power | The rack; win |

**The player does the deduction.** The game records facts in raw form (tablet, Case app); it does not cross out
candidates by itself. `CandidateSet` stays for the tests, the case generator's invariants and the F1 debug view.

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
  looked at (thermometer temperature, fans, load) and the trace's hall row; the tablet shows it.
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
- Racks: a rack's **temperature comes only from the IR thermometer** (`IrThermometer`: with it in the hand, lifted by holding
  `T` or the right mouse button; the front temperature of the hall rack under the crosshair, a normal rack temperature for the security
  office's racks, the room temperature (`RunTuning.RoomTemperature`) for anything else; a rack held in view is written to
  the tablet's log). `E` on a rack works only with its door open (`F` opens it): the first `E` is Inspect (fans and load,
  also written to the tablet's log, never the temperature), after that `E` Connect to management port -> the tablet's Link app with the upload puzzle (Breach, below) ->
  hold `E` 3 s "Cut network", then hold 5 s "Cut power". Closed racks offer nothing on `E`.
  Rogue rack -> Won. Any other rack -> `WrongDisconnect` and a terminal-style message from the AI.
- Network room (MeetMeRoom; replaced by the console and the cross-connect in C2 and C5, below): a placeholder **Trace station** (placeholder minigame -> `HallRowClue`), an **uplink
  display** showing exfiltration %, and a **throttle** switch (uses `Throttle()`, shows cooldown).
- Power room (PowerRoom): step 1 had six feeder kiosks and a panel display; task C1 (below) replaced them with the
  switchgear puzzle. Reading both high cables gives `PowerClue`.
- Cooling plant (CoolingPlant): the **return-line board** (`ReturnLineBoard`, 12 `AnalogGauge` dials, north aisles on the top
  row, one column per node; the needles show the real values, normal band 26-36 °C, hot 46-56 °C on a 20-60 °C scale)
  and the lying panel plate. One `E` reads the whole board: all twelve readings go to the tablet's log and the player gets
  `AisleClue` (both hot aisles, in random order).
- The Tab notes of step 1 were replaced by the service tablet (below, task A1).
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

### Debug (F1, development only)

Show the solution (with the remaining candidates of `CandidateSet`), set the seed, +10 % exfiltration, freeze the clock, solve the current placeholder.

### Tests

Core: case determinism per seed; the invariant over 1000 seeds; reading bands; clock math (base rate, throttle and
cooldown, wrong-disconnect stacking, end at 100 %); state transitions. Keep Runtime tests light (EditMode where possible).

### Out of scope for step 1

Real minigames (Trace, Breach, Footage), break-room PC clues, storage, security office, thermal camera, AI
message pool, audio, the technician.

## Service tablet (replaces the Tab notes)

- A held item the player carries from the start. A key raises and lowers it. While raised: the mouse drives a pointer on
  the tablet screen, **the game is paused** (clock and world stand still, so the player can think; Case, Status and
  Chat alike), the player cannot move or look, E/F are off. **The one exception is a live session with a rack (Link):
  the clock keeps running while the tablet is plugged in.**
- Built on the existing terminal app framework (`Desktop` / `ITerminalApp`, `UiFactory`, `DesktopTheme`) on a world-space
  canvas on the tablet model, not a new UI system.
- Apps:
  - **Case**: a map of the hall (the nodes from `HallPlan`, each with its N and S aisle) that the player marks by hand
    (unknown / suspect / ruled out), and the facts log in raw form ("Row 2", "Cable 4: 412 A", "Return line B2-N 51 °C",
    rack readouts) from `RunLog`.
  - **Status**: exfiltration %, throttle state, wrong disconnects.
  - **Chat**: the operator upstairs (see below).
  - **Link**: active while the tablet is connected to a rack's management port; the Breach minigame runs here.

**Built (task A1): the tablet, Case and Status.** `Tab` raises and lowers it; `Esc` lowers it too. It lowers itself when
the run ends and when the pause menu, a minigame panel or a document opens; `Tab` does nothing in the briefing and on the
end screen. While it is up the thermometer is off as well. The pause goes through `GamePause`, which the pause menu and
the end screen use too, so letting go of the tablet never unfreezes them. Case map: a click on an aisle cycles
that aisle, a click on a node's label cycles both. The log groups the facts: "Trace: row 2", "Cable 4: 152 A" (cables,
never nodes, since C1), "Return line B2-N: 51.0 °C", "B2-N07: 47.1 °C · fans stopped, load low"; every rack
looked at is listed, the game filters nothing. The clue pop-ups still word the clues as sentences.

**Built (task A2): Chat and Link.** Link: after the look inside an open rack, `E` plugs the tablet in: it comes up without
pausing, a placeholder (replaced by the upload puzzle in C6) runs on it, Tab or Esc pulls the cable (no result, no lock), SOLVE puts
the tablet away and offers the cuts, FAIL locks the rack for 30 s. The Chat of A2 was replaced in A3 (below).

The night begins at **00:35** (`RunTuning.NightStartMinutes`); the clocks on the screens run at twice the time played (one
minute on the clock every 30 s, `RunTuning.SecondsPerNightMinute`). Only the clocks: the copy and every other timer count
real seconds.

## Operator chat and the AI

- Text only, no voice. The operator ("Dispatch", upstairs) is a person on a bad night shift: dry, tired, a bit funny,
  never corny. One or two lines a message, with a few exceptions.
- **Dispatch only knows what the player sends.** His screens are fed by the AI too, so he sees everything green and asks
  for real readings. No line of his states a live fact the player did not send (D2: the spoof gives itself away by
  knowing more).
- Data: a conversation graph in `Data/Run/operator_chat.json` (conversations of nodes with alternative wordings, a sender,
  conditions and effects; a player turn has exactly three replies, light / matter-of-fact / worried). Logic in pure C#
  (`DispatchChat`). `ChatScriptTests` fails on anything broken in the file.
- Arc of a run: early the operator helps (follow-ups to the briefing, procedures). Around 40 % the connection becomes
  unstable (glitches). Then the AI **impersonates the operator**: messages that send the player to a wrong node or rack,
  or claim the copy has stopped. Every spoofed message can be disproved by a physical check. Late, the real operator
  writes: "I didn't send that." The rule "screens lie, physics doesn't" now covers people too.

**Wordings belong together.** A conversation picks one "take" when it starts and uses it for every line and reply: the
first wording of each line is one exchange, the second another. So an answer is written for the reply in the same
position, and every line has either one wording or as many as the others (`Takes`, checked by the tests).

**Built (task A3): the conversation**, shown on the tablet as **Messenger** (a contact bar, bubbles with the time, the
three replies where one would type). Three kinds:
- **Script** lines on a trigger (start, seconds played, copy progress, port linked / refused). At 25 / 50 / 75 % he asks for
  the copy number and the reply carries it.
- **Work**: a line of the Case log that is out of the ordinary has a **Send** button (`ChatFact.IsNotable`: the traced row,
  a high feeder, a hot return line, a rack that is warm or not working normally, a wrong disconnect, "pulled", recorded in
  the log). Normal readings stay in the log. Each fact is sent once; a rack seen more closely is a new fact. He never
  deduces for the player, and **he does not repeat the report back** ("50 degrees? That's a lot!"): he reacts to what it
  means, as a colleague would. What he has nothing particular to say about gets a short acknowledgement.
- **Rapport**: 8 topics with 2 variants each, one of each per run in an order chosen by the run seed, topics not seen in
  earlier runs first (seen = the player had the chat in front; saved in `chat_seen.json`; when all were seen it starts over).
  Exchanges have at most 3 player turns; replies move a rapport value (-5 to 5) and set flags that later conditions read.

Pace (in the file's `timing`): small talk only in a quiet moment (not in a Link session, not within 15 s of a clue,
60-90 s after the last conversation, not in the first 30 s). Unread messages do not hold him back. Unanswered for 40 s he
drops it with a short line. A
fact sent closes open small talk without a penalty. **Two clocks:** delays, cooldown and the reply timeout count played
time, which stands still while the tablet is up (the player can think); typing takes real time, so he still answers then.
Typing delay per sender; the spoof has none. The technician's name is `technician` in the file ("the night tech" for now).

## Room changes

- Three conference rooms become one: the break room (coffee machine and the PC).
- Two storage rooms become one storage room and the **Workshop** (technician's bench, locker, tool cage).
- New: **Fire suppression control** (inert gas for the hall; for now atmosphere and lore, later the AI's weapon against
  the player and the manual lockout) and **UPS / battery room** next to the power room (atmosphere; optional second
  power clue).

## Build phases (after step 1; one branch per numbered task)

Step 1 (prototype) and the funnel step (aisle clue, return-line board, IR thermometer, rack inspection) are built on
`feature/core-loop`. Then:

**Phase A - Service tablet**
- A1: tablet prop and held-item raise/lower; Case and Status apps; the Tab notes overlay removed.
- A2: Chat app with the operator script (data-driven triggers); Link app: connect the tablet to a rack's management port,
  the placeholder Breach moves onto the tablet.

**Phase B - Tools, workshop, coffee**
- B1: item system (pick up, hold, switch: tablet always; IR thermometer and clamp meter must be found) with tool props;
  the thermometer only works while held.

  **Built (B1).** A run starts with empty hands. The IR thermometer and the clamp meter lie on a bench in a storage room
  (made at run time; if no storage room has floor for it, the player is given both, so a run can always be finished).
  `E` takes a tool into the hand, where it is carried and walks along; holding the right mouse button or `T` lifts it in
  front of the eyes (only then does the thermometer read). `1` / `2` take it out or put it away, the mouse wheel goes round; the tablet keeps its
  own key and hides the tool while it is up. Core: `ToolBelt` (`RunState.Tools`). The thermometer measures only when held;
  a feeder's prompt says what is missing and `E` does nothing without the clamp meter. Dispatch mentions the bench early.
  Holding the clamp on a cable until it settles is C1; the Workshop's locked tool cage replaces the bench in B2.
- B2: Workshop room (one StorageRoom cell becomes a new room type with its template; ROOMS.md / PROPS.md) with the tool
  cage and keypad; the code is new each run and appears in a Knowledge Base article.
- B3: coffee gives a stamina buff (e.g. +60 % capacity and faster recovery for 3 minutes); a subtle stamina bar shown only
  while sprinting or recovering; brewing takes real time from the run.

  **Built (B3).** A cup from the break room's machine works once it has been drunk: for 180 s of play a full stamina bar
  lasts 1.6 times longer and refills 1.5 times faster (`RunTuning.Coffee*`, `CaffeineBuff`); another cup only starts the
  time again. The bar at the bottom of the view shows only while sprinting or recovering and fades out when full, with a
  small cup beside it during the buff; there is no other body HUD. Brewing and drinking pause nothing.

**Phase C - Active rooms and the real minigames**
- C1: power room: feeder cabinet with unlabelled cables, per-run wiring diagram on its door, clamp meter hold-to-settle,
  raw readings in the Case log; the spawned feeder kiosks and panel are removed.

  **Built (C1).** The two switchgear sections are the cabinet: six breaker doors (`F`), Q1-Q3 top to bottom on the left
  section and Q4-Q6 on the right, cable n out of breaker Qn with a tag. Only the node each cable feeds is shuffled, per
  run from the seed (`FeederWiring`, its own random stream). Both instrument doors carry the single-line diagram (busbar,
  Q1-Q6, cables, "HALL A2" ...); `E` on it takes a photo, which the Case app shows as a picture (click to enlarge), never
  as text. With the clamp meter in the hand, within 1 m along the floor, holding `E` on a cable closes the clamp: the
  meter hangs on the cable, its display climbs, swings and settles in 2-3 s (`ClampReading`); letting go or looking away
  cancels. A settled reading is logged as "Cable 4: 152 A" (whole amperes; normal 40-70, high 140-170). `PowerClue`
  still names nodes inside the game (tests, F1, chat conditions); everything the player reads names cables. The kW panel
  on the back wall is the lie. Dispatch has no diagram and says so.
- C2: network room: the existing notebook hosts the uplink status and Trace; throttle becomes the patch-panel gamble on the
  switch rack; the spawned kiosks are removed.

  **Built (C2).** The stream has a **burst rhythm** per run (12 half-second slots, 5 with a burst; `BurstRhythm`). The
  room's computer is the pull-out **console** of the console rack: `E` slides it out and seats the player (dark console look,
  always on, the clock runs; `Esc` stands up and the drawer shuts). **Uplink** shows the copy %, the throttle, dropped
  links and a 12 s graph of the outgoing traffic with the rhythm (half height while throttled); **Trace** is below (C5). The **throttle gamble** is at the cross-connect cabinet next to the console (FXC-1): `F` opens the glass door,
  ten jumpers have LEDs; one blinks in the stream's rhythm, the others each in their own (never like it, shifted or not);
  hold `E` 1 s to pull. Right: the throttle (x0.5 for 60 s, 120 s cooldown); no LED shows the rhythm until the switch is
  ready, then it is on another jumper and the cord is back. Wrong: a customer link drops (+3 %, x1.15 for 60 s, not
  stacking; `RunTuning.LinkDrop*`), that jumper stays out and Dispatch hears from the customers. The upload's THROTTLE
  sequence is **the same throttle and cooldown**: while cooling down it does nothing.
- C3: cooling plant: the existing gauge panel gets 12 live dials (two rows) and a lying controller display; the spawned
  return-line board is removed.

  **Built (C3).** The back-wall panel has six pipes, one per node, each with two dials: the north aisle above, the south
  below, labelled "B2-N". The needles are the truth, on the dials' printed 0-120 °C face (normal 26-36, hot 46-56); a hot
  needle creeps towards the top of its band as the copy progresses (`RunTuning.ReturnLineCreep`). `E` on the panel logs
  all twelve and gives the `AisleClue`. The lie is on the controller screens of the two heat exchangers ("RETURN LINES ALL
  NOMINAL").
- C4: security account: the technician's login (password findable in the world, Password minigame as fallback), door
  log exclusions, his last messages, aisle doors locked until his access is granted.

  **Built (C4).** The password is the dog's name and the ringed day of December as ddMM; both are drawn per run, the name
  as the caption under the photo in the workshop locker ("Bruno, 2024"), the day as a ring and a note on the calendar next
  to it (`TechnicianAccount`, its own random stream). The **Security** app of both office computers opens on a login: type
  the password (Enter logs in) or **Crack it** with the Password minigame. One account for both computers. Behind it:
  **Door log** (three aisles sealed since before tonight, never the rogue rack's nor the relay's hot aisle: `ExclusionClue`,
  logged in the tablet), **Messages** (they name the rogue node's hall row, the same `HallRowClue` as Trace; the corrupted
  line reads "?2-?"), **Access** (puts his access on the player's badge). The cold aisle doors are locked from the start of
  the run and say why when looked at; with access all open but the sealed ones, which stay shut. Without the account a run
  cannot be finished. F1 has "Grant aisle access". Dispatch knows the technician stopped answering, not the password (a
  second small-talk topic about them).
- C5: real **Trace** minigame (replaces the placeholder).

  **Built (C5).** On the console. Three picks: the edge router, the core switch (the two cores and customers), the row
  switch (one per hall row and customers). Every link shows its live graph on the same time axis as the uplink's, which
  stays on top; the stream's link has the same burst rhythm, the others cannot be taken for it however shifted. On Hard
  (not selectable yet) the relay node's row switch matches too but lags half a second: the source leads. A wrong pick:
  "stream lost", back one hop and a strike; three strikes fail and lock Trace for 30 s (then a new one). Success gives the
  hall-row clue ("Trace: row 2"). Core: `TraceHunt` (seeded; sizes in `RunTuning.Trace*`). The placeholder panel of step 1
  is gone.
- C6: real **Breach** minigame (replaces the placeholder).

  **Built (C6): the upload.** On screen it is titled UPLOAD. A square grid of hex bytes; the first pick is in the top row,
  then column and row of the last pick in turn; a cell is used once; picks fill the buffer. The **kill program** must appear
  as consecutive picks. The optional **throttle** sequence (it may share bytes) halves the copy's speed for 60 s the moment
  it is complete, even if the upload then fails (since C2 it is the cross-connect's throttle and cooldown: it does nothing while
  that cools down). Both in = success; kill in and no room left for the throttle, or "Upload now" = success; buffer full
  (or no cell left to pick) without the kill program = fail, the rack locks for 30 s. Pulling the cable keeps the puzzle:
  plugging in again continues it. Sizes per difficulty in `RunTuning` (Normal, the only one used: 5x5, buffer 6, kill 3,
  throttle 2). Core: `BreachPuzzle` (seeded from run, rack and attempt; a legal path with both sequences is laid first, so it
  can always be solved). UI: `LinkApp`. The clock runs throughout.

**Phase D - Atmosphere and the AI**
- D1: sound pass through the mixer: ambience per room, the hall, the rogue rack's loud fans, power hum, tablet
  notifications, a tension layer that rises with the exfiltration, an alarm near 100 %.
- D2: the AI in the chat (glitches, spoofed operator, the reveal) and in the building (cameras turn to follow the player, a
  networked door locks for a while, tablet glitches). Room lights still never flicker.

**Phase E - Map**: the room changes above (WorldMap.asset, room templates, ROOMS.md).

  **Built (E).** One break room, one storage room and three new rooms, looks only: the Workshop (its tool cage is empty and
  unlocked; the tools stay on the storage-room bench until B2), Fire suppression control (panel parts are named for later)
  and the UPS / battery room.

**Phase F - The technician** (the chaser).

After every task: play two or three full runs, time them (Normal should take 15-20 minutes) and write down what was boring
or confusing; each note becomes the next task.
