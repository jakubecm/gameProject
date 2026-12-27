# COLD SHUTDOWN — implementation plan

Oct 13, 2026 · @Milan

## Overview

The plan has **five two-week phases over 10 weeks**, and each one ends with something you can play. **Rule of thumb: Claude writes the code and the generator tools; you two decide, look, tune and test.** Claude can't see or play the game, so you are its eyes.

```mermaid
flowchart LR
    P1["1 Prototype<br/>weeks 1–2"] --> P2["2 First playable run<br/>weeks 3–4"]
    P2 --> P3["3 All systems<br/>weeks 5–6"]
    P3 --> P4["4 Content<br/>weeks 7–8"]
    P4 --> P5["5 Polish + submit<br/>weeks 9–10"]
```

| Milestone | End of week | What you can play |
| --- | --- | --- |
| M1 Prototype | 2 | Walk through a random grid of grey rooms; F1 changes the seed |
| M2 First playable run | 4 | A whole run in grey boxes: briefing, clues, two minigames, infection, disconnect, report |
| M3 All systems | 6 | All four minigames, AI messages, lore reader and archive, difficulties |
| M4 Content | 8 | Final rooms, lighting, sound and texts; no placeholders left |
| M5 Submitted | 10 | Balanced, tested on another PC, documentation and video done |

### How to read the task tables

- **Owner:** **You** = Developer A (systems). **Colleague** = Developer B (space and content). **Both** = do it together.
- **How:**
  - **Claude** — Claude Code writes it; the owner reviews, runs it in Unity and commits.
  - **Claude + tune** — Claude writes it; the owner adjusts values, look or feel by hand.
  - **By hand** — done in Unity or another tool without Claude, because it needs eyes, ears or a decision.

## How to work with Claude Code

Every task goes through the same loop. **One task = one branch = one Claude session.** Small tasks work much better than "build me the minigame system".

```mermaid
flowchart LR
    A["Pull main,<br/>new branch"] --> B["Prompt:<br/>what, where, done when"]
    B --> C["Claude writes<br/>code + tests"]
    C --> D["Unity: compile,<br/>run, look"]
    D -->|error or looks wrong| B
    D --> E["Read the diff,<br/>ask why"]
    E --> F["Commit with .meta,<br/>push, PR"]
```

1. **Pull `main` and create a branch**, e.g. `feature/map-generator`.
2. **Start `claude` in the project folder.** It reads `CLAUDE.md` on its own, so you don't need to explain the project again.
3. **Write the prompt in three parts:** what to build, where it goes (folder, assembly), and how you'll know it works. For logic in `Core`, always ask for EditMode tests.
4. **Switch to Unity** and wait for it to compile. If the Console shows errors, paste them to Claude as they are.
5. **Run it:** Play mode, Test Runner, or the menu command Claude created. If something looks wrong, take a screenshot and paste it into Claude Code — it can read images. Otherwise describe what you see.
6. **Read the diff before committing.** Ask Claude to explain anything you don't understand; you'll need to explain it at the defense.
7. **Commit the files together with their `.meta` files,** push, open a pull request. The other person takes a quick look and merges.

**Habits that help:**

- Use `/clear` between unrelated tasks so the old context doesn't get in the way.
- When a design decision changes, ask Claude to update `CLAUDE.md` in the same branch.
- Claude changes scenes and prefabs through **editor scripts** (a menu command you click), never by editing the YAML files by hand. That's already a rule in `CLAUDE.md`.
- You each own different folders and prefabs, so your two Claude sessions don't edit the same files. If you both need the same file, agree on who goes first.
- Connecting Claude Code to the Unity Editor (MCP) is optional. The editor-script approach is enough for this project.

## Phase 1 — Prototype (weeks 1–2)

**Goal (M1): press Play and walk through a random grid of grey rooms; F1 generates a new map.** Do task 1.2 first: once the room contract is agreed, you build the generator and your colleague builds the rooms without waiting for each other.

| # | Task | Owner | How | Done when |
| --- | --- | --- | --- | --- |
| 1.1 | Folder structure, assembly definitions, first EditMode test | You | Claude | The test is green in the Test Runner |
| 1.2 | **Room contract:** cell size (12 × 12 m), size and position of the openings, where racks and terminals can stand | Both | By hand (decide), then Claude writes it into `CLAUDE.md` and a `RoomDefinition` asset | You both agree and it's written down |
| 1.3 | Interaction: raycast, on-screen prompt, press and hold to use | You | Claude | You can press E on a test cube and hold E on another |
| 1.4 | `MapGenerator` core: grid, random spanning tree, extra loops, seed in, plain data out | You | Claude | Tests pass; the same seed always gives the same map |
| 1.5 | `LevelBuilder`: places room prefabs from the map data and closes unused openings with wall plugs | You | Claude | Play mode builds a random map from the grey rooms |
| 1.6 | Debug menu (F1): seed field, regenerate, show the map as text | You | Claude | You can change the seed during Play mode |
| 1.7 | First-person controller: walk, look, crouch, head bob, footstep hook (Input System) | Colleague | Claude + tune | Walking feels right to both of you |
| 1.8 | Room shell tool: editor menu command that creates a 12 × 12 room with four openings, floor, ceiling and a matching wall plug | Colleague | Claude | The menu command creates a room prefab |
| 1.9 | Three grey rooms: corridor, server aisle, office | Colleague | By hand, starting from the generated shells (ProBuilder) | Three prefabs in `Prefabs/Rooms` |
| 1.10 | Lighting test: URP Forward+, shadows only on 1–2 lights, check FPS with the whole map loaded | Colleague | By hand | FPS noted; you know whether realtime light is fast enough |

Task 1.10 checks the biggest technical risk in the concept: lighting a map that only exists at runtime. Do it in week 1, not later.

## Phase 2 — First playable run (weeks 3–4)

**Goal (M2): one whole run is playable in grey boxes, from the briefing to the report.** This is the most important milestone. Everything after it improves something that already works.

| # | Task | Owner | How | Done when |
| --- | --- | --- | --- | --- |
| 2.1 | Room types and quotas, entry and gateway placement, choice of the rogue rack | You | Claude | Tests check the quotas and that the rogue rack is never next to the entry |
| 2.2 | Clue system: list of candidate racks + four filters (sector, row, temperature, exclusion) | You | Claude | Tests: each filter removes the right racks |
| 2.3 | Solver + "1000 seeds" test: every map is reachable and the clues narrow it down to exactly one rack | You | Claude | The test runs in seconds and passes |
| 2.4 | Terminal framework: walk up, the camera moves to the screen, world-space UI, a common minigame interface, the game keeps running | You | Claude | A dummy minigame opens and closes on a terminal |
| 2.5 | Minigame **Password** (guess the word, likeness feedback, 4 tries) | You | Claude + tune | Playable; difficulty feels right |
| 2.6 | Minigame **Breach** (hex grid, alternate row and column, build the sequence) | You | Claude + tune | Playable; difficulty feels right |
| 2.7 | Infection: steps over time, distance-to-gateway meter, penalty for disconnecting the wrong rack, events for other systems | You | Claude | Tests for the timing; the meter moves in Play mode |
| 2.8 | Disconnect: rack code from Breach, hold to cut network (3 s) and power (5 s), win or lose | You | Claude | You can win and lose a run |
| 2.9 | Rack generator tool + rack labels (sector, row, number, e.g. B3-07) | Colleague | Claude + tune | Server aisles are filled with labelled racks |
| 2.10 | Terminal model (screen surface for the UI) | Colleague | By hand | One terminal prefab used by all minigames |
| 2.11 | Tablet: raise and lower, map with candidates, infection meter | Colleague | Claude + tune (layout and look by hand) | The tablet shows the live state of the run |
| 2.12 | Briefing window at the start, report screen at the end (time, infection, seed) | Colleague | Claude | Both screens appear and pause the game |
| 2.13 | **First full playtest** | Both | By hand | A list of problems, each one a task for Claude |

## Phase 3 — All systems (weeks 5–6)

**Goal (M3): every system from the concept works, still in grey boxes.** After this phase no new mechanics are added, only content and polish.

| # | Task | Owner | How | Done when |
| --- | --- | --- | --- | --- |
| 3.1 | AI messages: triggers (after a minigame, at a terminal without a minigame, at the end of the run), message pool by candidates left, typewriter effect | You | Claude | Messages appear with placeholder texts from a data file |
| 3.2 | Lore reader: opening an article pauses the game and blocks the tablet | You | Claude | Reading pauses the game; the tablet can't be opened meanwhile |
| 3.3 | Lore archive: unlock order, prefer unread pieces, save between runs (JSON) | You | Claude | Found pieces survive a restart of the game |
| 3.4 | Difficulties, statistics, unlocking the hard difficulty | You | Claude | Three difficulties change map size and infection speed |
| 3.5 | Distance culling: rooms more than two cells away are hidden | You | Claude (your colleague checks FPS) | Measurably higher FPS on the large map |
| 3.6 | Minigame **Log** (scrolling log, mark the matching lines) | Colleague | Claude + tune | Playable; gives a temperature or exclusion clue |
| 3.7 | Minigame **Patch panel** (rotate tiles to connect the signal; generated so it's always solvable) | Colleague | Claude + tune | Playable on the cabinet; gives a row clue or slows the infection |
| 3.8 | All remaining room types in grey (10+ in total) | Colleague | By hand, with the room shell tool | The generator uses every room type |
| 3.9 | Infection visuals: flickering lights and louder fans in infected sectors | Colleague | Claude + tune | You can tell an infected sector from the corridor |
| 3.10 | Playtest with 2–3 classmates who haven't seen the game | Both | By hand | Notes on where they got stuck and how long a run took |

## Phase 4 — Content (weeks 7–8)

**Goal (M4): the game looks, sounds and reads like the final version; no placeholders left.** This phase has the most hand work, because it's about how things look and sound. Your colleague owns most of it; your tasks are the code that supports it.

| # | Task | Owner | How | Done when |
| --- | --- | --- | --- | --- |
| 4.1 | Decide the corporation name and what happened in the first incident | Both | By hand | Written into `CLAUDE.md`, so Claude uses it in texts |
| 4.2 | Texts in English: news articles, blogs, internal documents, AI messages, briefings | Both (colleague leads) | Claude drafts, you edit and approve every text | All texts in the data files; none sound like AI wrote them |
| 4.3 | State switching: healthy / infected / after shutdown changes lights, post-processing and sound | You | Claude | One event switches everything; your colleague only sets the values |
| 4.4 | Datacenter profiles (main customer changes materials, light colour and generator weights) | You | Claude | Two profiles at minimum look clearly different |
| 4.5 | Audio manager and mixer snapshots in code | You | Claude | Snapshots switch with the infection state |
| 4.6 | Materials from Poly Haven / ambientCG, imported and set up | Colleague | By hand (Claude can write an import script) | No grey materials left |
| 4.7 | Close-up props: terminal, rack door, patch panel, electrical cabinet | Colleague | By hand (download, ProBuilder or Blender) | The props the player looks at closely look finished |
| 4.8 | Lighting and post-processing for each state | Colleague | By hand | The three states are recognisable at a glance |
| 4.9 | Shaders: LED strips, light flicker, terminal screen effect | Colleague | Claude + tune | Running in all rooms |
| 4.10 | Choosing sounds (Sonniss, Freesound) and mixing | Colleague | By hand | Every action and room has a sound; nothing is too loud |
| 4.11 | `CREDITS.md`: every downloaded asset with author and license | Both | By hand, whenever you import something | Nothing in `ThirdParty/` is missing from the table |

Texts are the place where reading Claude's output really matters. Ask Claude for a draft, but the final wording should be yours. Readers notice text written by AI, and it weakens the atmosphere.

## Phase 5 — Polish and submission (weeks 9–10)

**Goal (M5): a balanced build that runs on another computer, plus documentation and a video.** Stop adding features at the start of week 9. From then on, only fix and tune.

| # | Task | Owner | How | Done when |
| --- | --- | --- | --- | --- |
| 5.1 | Run logging: time per clue, minigame failures, run length, win or lose (written to a file) | You | Claude | Each playtest leaves a log you can read |
| 5.2 | Balancing: infection speed, number of clues and racks per difficulty | You | Claude changes the numbers; **you decide them** from the logs | Normal difficulty takes 15–20 minutes for a new player |
| 5.3 | Performance pass with the Profiler | You | You record a capture, Claude reads it and suggests fixes | Stable FPS on the weaker of your two PCs |
| 5.4 | Build and test on a computer that has never had Unity | You | By hand | The build starts and a whole run works |
| 5.5 | Bug fixing | Both | Claude, with your steps to reproduce and the Console log | No known bug that breaks a run |
| 5.6 | Settings menu: volume, mouse sensitivity, head bob on/off | Colleague | Claude | Settings are saved between starts |
| 5.7 | Optional extras if time is left: Daily run, datacenter PA announcements | Either | Claude | — |
| 5.8 | School documentation: architecture, who did what, asset sources, use of AI | Both | Claude drafts it from the code; you rewrite it in your words | Submitted with the build |
| 5.9 | Gameplay video and presentation | Colleague (with you) | By hand (Claude can suggest the structure) | Ready for the defense |

## Who does what — summary

**Claude is fast at anything that can be written as text: code, tests, tools, shaders, drafts. It can't judge how the game looks, sounds or feels.** That judgement, and every decision, stays with you two.

| Area | Claude does it well | Do it by hand | Together |
| --- | --- | --- | --- |
| Game logic | Generator, solver, clues, infection, saving, all with tests | — | Deciding the rules and numbers |
| Minigames | Logic, puzzle generators, UI code | Whether it's fun and how hard it is | Tuning difficulty after playtests |
| Rooms and props | Editor tools that generate shells, racks, labels | Placing, dressing, close-up props | Agreeing on the room contract |
| Look | Shaders, state-switching code | Lighting, post-processing, materials | — |
| Sound | Audio manager, mixer snapshot code | Choosing sounds, mixing by ear | — |
| Texts | First drafts | Final wording | Story decisions (corporation, incident) |
| Quality | Reading Console errors and Profiler captures, fixing bugs | Playing, playtests with others, testing the build | Bug lists |
| School | Draft of the documentation | Rewriting it in your words, video, presentation | The defense |

**Your share as Developer A:** almost all of your tasks are code, so you'll be in the Claude loop most of the time. Your hand work is reviewing diffs, balancing from playtest data, the Profiler and the build. Plan for 30–40 % of your time to go into reviewing and understanding what Claude wrote, not into prompting.

## Starter prompts for Claude Code

Copy, adjust, send. Each one follows the same pattern: **what to build, where it goes, how you'll know it works.**

### 1.1 Project skeleton (you)

```
Read CLAUDE.md. Create the folder structure described there. Add three assembly
definitions: ColdShutdown.Core (no engine references), ColdShutdown.Runtime
(references Core) and ColdShutdown.Editor (Editor platform only, references both).
Add an EditMode test assembly in Assets/_Project/Tests/EditMode that references
Core, with one trivial passing test. Then tell me what to check in Unity.
```

### 1.2 Room contract (both, after you agree — the numbers are examples)

```
We agreed on the room contract: cells are 12 x 12 m, walls 3 m high, one opening
in the middle of each side, 2.4 m wide and 2.6 m high. Racks stand on slots along
the long walls, terminals on marked spots near the walls. Add a "Room contract"
section to CLAUDE.md with these numbers, and create a RoomDefinition
ScriptableObject in Runtime (room type, which sides can have an opening, rack slots,
terminal slots). Don't create any prefabs yet.
```

### 1.4 Map generator (you)

```
In ColdShutdown.Core, implement MapGenerator: input is a seed and grid size,
output is plain data - which cells are rooms and which sides are connected.
Use a random spanning tree (depth-first) so everything is reachable, then add
10-20 % extra connections as loops. Use System.Random(seed) only.
Write EditMode tests: every cell is reachable, the same seed gives the same map,
different seeds give different maps, and 1000 seeds run without errors.
```

### 1.8 Room shell tool (your colleague)

```
Read the room contract in CLAUDE.md. Write an editor tool in ColdShutdown.Editor,
menu Tools/Cold Shutdown/Create Room Shell, that creates a prefab in
Assets/_Project/Prefabs/Rooms with floor, ceiling and four walls, each with an
opening, plus a separate wall-plug prefab that fills one opening. Use ProBuilder
meshes so I can edit them by hand afterwards. Tell me how to run it.
```

### When something breaks

```
What I did: [steps]. What I expected: [...]. What happened: [...].
Console log: [paste]. Seed (if a run): [...].
Find the cause first and explain it before you change anything.
```

### Before you commit

```
Explain this diff to me as if I had to defend it at school: what each part does,
why it's built this way, and what could break.
```

## Rules for AI-written code

**Check your school's rules on AI tools before week 1, and write down how you used Claude in the documentation.** Many schools allow it if it's declared, and some don't. Finding out at the defense is the worst option.

1. **Don't merge code you can't explain.** At the defense you'll be asked about the generator and the solver, not about who typed them. Use the "Before you commit" prompt every time.
2. **Logic in `Core` always has tests.** They are your proof that the generator works, and a good thing to show at the defense (the 1000-seeds test).
3. **Small tasks, one branch each.** If Claude goes in a wrong direction, you throw away one branch, not a week of work.
4. **Keep `CLAUDE.md` up to date.** It's the only memory Claude has between sessions. Every decision you'd otherwise have to explain again belongs there.
5. **Claude doesn't play the game, you do.** Every task ends with you running it in Unity, not with Claude saying it's done.
6. **Write the final texts and the documentation in your own words.** Claude's drafts save time, but the voice of the game and of your report should be yours.
