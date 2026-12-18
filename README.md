# ⚓ Battleship Hybrid

**The main game console for a two-team Battleship escape room.**

Players place real ship blocks on a sensor board, then fight another team in the next room. This WPF app runs the screen for one team. It reads the board over MQTT, tracks the game, plays the animations, and talks to the other team's console, the room controller and the board's LEDs.

---

## 🎬 See it in action

> ⚠️ **Disclaimer:** these recordings are a demonstration of the effects used during play. They are **not the final animations**, and they do **not necessarily show how the game flows** in the room.

The recordings were made with the sensor board, the room controller and the Red team all simulated over MQTT.

### 1. Intro and ship placement
Standby screen → "open the board" prompt → placement video (sped up 4×) while the sensors report the ships → "close the board" → the game screen opens.

![Intro and ship placement](docs/gifs/1-ship-placement.gif)

### 2. The battle and the result
Our attacks land on the Red team's board: 🟥 miss, 🟩 hit, 🟦 ship sunk, 🛡️ the enemy's shield absorbed the hit. The score and clock update live (the jump from 54:34 to 56:34 is the room controller adding 2 minutes). When the game ends, the scores are compared and the winner screen appears.

![Battle and result](docs/gifs/2-battle-and-result.gif)

### 3. The clues
- **Repair, nothing to repair yet:** the medal is kept and flies into its slot on the board (top-left corner).
- **Shield:** the team picks one of its own ship parts (blue) to protect.
- **Repair:** after the enemy hits our ships, clicking the stored medal opens the repair window, where a hit part (red) can be fixed.
- **Spy satellites:** after the message is confirmed, the enemy board is shown for a few seconds.

![Clue windows](docs/gifs/3-clues.gif)

---

## 🔄 How a game runs

| # | Phase | What happens |
|---|-------|--------------|
| 1 | **Standby** | The app connects to the MQTT broker, shows the start screen and sends a heartbeat every 10 s. |
| 2 | **Intro** | The room controller sends `MovieTime` to play the instructions video. `skip` jumps to the "open the board" prompt. |
| 3 | **Ship placement** | `placement_ships` starts the placement video. Players place 17 blocks (ships of 5, 4, 3, 3, 2). The board sends every block put down or lifted (`y12`, `n12`). Every 15 s the app sends `ship_done` to cue the next ship. |
| 4 | **Board lock** | When the video ends with all 17 blocks down, the blocks are grouped into ships, the board goes to the other team, and the room controller is told the team is ready. If blocks are missing, a warning shows and an error sound plays until the board is complete. |
| 5 | **Battle** | `GameStarting` opens the game screen and starts the clock (55 min). The app handles attacks on its own board and shows what its attacks did on the enemy board. |
| 6 | **Clues** | Puzzles solved in the room unlock help: a shield, a spy view of the enemy board, and a repair (see below). |
| 7 | **End** | When the clock reaches 0, or on `End_game`, each team sends its score. Once both scores are in, the app decides the result, plays the transition and shows **win** or **lose**. |

---

## 🧠 Game rules in the code

### Ship detection
The sensors only report *which squares are taken*, not which ship a block belongs to. [`ShipPlacement`](BattleShipApp/Game/ShipPlacement.cs) works the ships out:

1. **Exact fit first.** A backtracking search splits the 17 squares into straight ships of exactly 5, 4, 3, 3 and 2, even when ships touch.
2. **Fallback.** If no exact split exists, touching squares are grouped into ships (flood fill), largest first.

### Attacks on our board
[`AttackResolver`](BattleShipApp/Game/AttackResolver.cs) decides what each incoming attack does. The result goes back to the other team, and the matching LED square lights up:

| Square | Result | Sent to the other team | LED |
|--------|--------|------------------------|-----|
| Ship | Hit, the part is destroyed | `u\|100,<block>,green` (0 points if the part was repaired) | 🔴 |
| Shielded ship | The shield absorbs the hit and is used up | `u\|0,<block>,orange` | 🟢 |
| Water | Miss | `u\|0,<block>,red` | 🔴 |
| Already destroyed | No effect | the block number, to the attack panel | — |

When the last part is destroyed, the app sends `Fleet_destroyed` to the room controller.

### Scoring
- **100** points for each hit (`AttackScore`)
- **50 + 250** points for sinking a ship (`DestroyScore`)
- Hitting a part the enemy repaired gives **0**

### Deciding the winner
[`EndGameResolver`](BattleShipApp/Game/EndGameResolver.cs): the higher score wins. On a tie:
1. The team whose fleet was destroyed **earlier** loses.
2. Otherwise the team that reached its final score **first** wins.
3. Otherwise it's a draw.

### Clues
| Clue | Trigger | Effect |
|------|---------|--------|
| 🛡️ **Shield** | `shield` (or `shield\|<block>` to place it directly) | Pick one living ship part; the next hit on it is absorbed. |
| 🛰️ **Strategy** | `strategy` | Shows the enemy board for `StrategyClueDurationSeconds` (4 s). One use. |
| 🔧 **Repair** | `destroyed_fix` | Pick a destroyed part of a ship that is still afloat to repair it. With nothing to repair, the repair medal is kept on screen for later. |
| 🎥 **Captain** | `captain_video` | Plays the captain video over everything, then brings back any open windows. |
| ⏱️ **Extra time** | `Extra-2` / `Extra:2` / `Extra_2` | Adds minutes to the clock. |

---

## 📡 MQTT

The broker and every topic name are set in [`config.json`](BattleShipApp/config.json). The values below are for **Team A (Blue)**; the Red team runs the same app with its own config.

| Config key | Topic | Direction | Used for |
|------------|-------|-----------|----------|
| `PlayFlow` | `Main_Console_A_out` | in / out | Room controller commands; `Fleet_destroyed` |
| `BlockRecive` | `/INPUT_BATTLEHIPS_GRID_A_in` | in | Sensor board: `y<block>` / `n<block>`, several joined with `:` |
| `MessagesReceive` | `Blue_pc_out` | in | From the Red team: board, attacks, results, score |
| `EnemyTeam` | `Red_pc_out` | out | To the Red team: our board, attack results, score |
| `EnemyTeamTablet` | `redAttackPanel` | out | Red team's attack tablet: shield, repair, already-hit notices |
| `PluginTopic` | `Plugin_in` | out | Room controller: sounds, team ready, final result |
| `Led` | `/ADDR_A_out` | out | LED colour of each board square (JSON) |
| `I_am_alive` | `Main_Console_A_in` | out | Heartbeat every 10 s |

### Message formats

| Message | Meaning |
|---------|---------|
| `b\|<board json>\|<ships json>` | A team's board: a 5×10 grid of `" "` / `ship` / `shield` / `destroyed`, plus the block ids of each ship |
| `f\|12_30` | Attack on one or two blocks |
| `u\|<score>,<block>,<green\|red\|orange\|repair>` | Result of an attack, or a repaired part |
| `score:<score>:<fleetDestroyedSec>:<lastScoreSec>` | Final score; `-1` means "never happened" |
| `End_game` | End the game now |
| `english` / `hebrew` | Switch the UI language |
| `ACTION,reset@` | Reset: show standby and restart the app |

**Block ids.** The board is 5 rows × 10 columns, and ids run down each column: `column = id / 5`, `row = id % 5` (id 0 = A1, id 1 = B1, id 5 = A2 …).

---

## 🗂 Project structure

```
BattleShipApp/
├── MainWindow.xaml(.cs)    Game screen. Only displays things (implements IGameView) and wires everything together
├── config.json             Broker, topics, messages, scores and timings
├── Game/                   Rules, no UI code
│   ├── GameState.cs            Boards, ships, score, clock, clue flags
│   ├── PlacementController.cs  Placement videos, sensor blocks, board lock
│   ├── ShipPlacement.cs        Groups squares into ships
│   ├── CombatController.cs     Incoming attacks and results of our attacks
│   ├── AttackResolver.cs       What one attack does to a board
│   ├── ClueController.cs       Shield, strategy and repair clues
│   ├── EndGameController.cs    Score exchange and result screen
│   ├── EndGameResolver.cs      Win / lose / tie rules
│   ├── GameClock.cs            Countdown and extra time
│   ├── Fleet.cs, Cell.cs       Ship sizes and square values
│   └── IGameView.cs            What the rules need from the screen
├── Messaging/
│   ├── MqttService.cs          MQTTnet client (connect, subscribe, publish)
│   ├── BrokerSession.cs        Connects, subscribes to the game topics, heartbeat
│   ├── MessageDispatcher.cs    Routes each message to the right controller
│   ├── MessageRouter.cs        Parses the raw message strings safely
│   └── LedCommands.cs          LED JSON payloads
├── Views/                  Pop-up windows: shield picker, spy board, repair picker, legend
├── Animation/              SpriteAnimator (pre-cached explosion/miss frames), UI fades and pops
├── Services/               Language paths, pop-up placement, app restart
├── Config/                 AppConfig model and loader
└── resources/              Images, videos and animation frames (eng/ = English set)
```

The controllers in `Game/` never touch XAML. They talk to the screen only through `IGameView`, so the rules can change without touching the UI.

---

## 🚀 Running it

**Requirements:** Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet run --project BattleShipApp
```

The app opens full-screen and connects to the broker in `config.json`:
- **Testing:** the public HiveMQ broker (`broker.hivemq.com`). Anyone can read messages on it, so use it for testing only.
- **In the room:** a local MQTT broker.

The app is driven only by MQTT messages from the room controller; it has no keyboard shortcuts (close it with `Alt+F4`). If `GameStarting` arrives before any ships were placed, the board is filled with a default fleet so the battle can be tested without the sensor board.

---

## 🛠 Tech stack

| Layer | Technology |
|-------|------------|
| Language | C# / .NET 10 |
| UI | WPF |
| Messaging | MQTT ([MQTTnet](https://github.com/dotnet/MQTTnet)) |
| Broker | HiveMQ public broker (testing), local broker (in the room) |
| Animation | Sprite sheets cached as frozen `ImageBrush` frames |
