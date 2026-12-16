# Guard system (Person 3, Daniel)

Two guards for `PrisonLevel`:

- **Guard** patrols the hallway and the cell block lobby.
- **Guard_Room** stands in the guard room with the player, facing the alarm switch on the monitor wall. He sees every spot the switch can be pressed from; the CCTV screens are still in his view, to his left. If the alarm puzzle is moved again, he needs turning to face it (the post is `Guards/Waypoints/Post_GuardRoom`).

What they do:

- **Caught = restart.** If a guard has line of sight to the player while the alarm's wire puzzle or the cell keypad is open, the level restarts (`CaughtRestart`). The same happens if a guard sees the escaping prisoner out of his cell; the prisoners have their own notes in `Assets/Scripts/Prisoner/README.md`.
- **Guards on the move.** A guard who is running to the distraction room or walking back from it does not catch the player, so setting off the alarm in front of the room guard is safe. He does catch the escaping prisoner. Inside the distraction room a guard sees nothing. What a guard on the move reacts to is the **Seen By Guards On The Move** tick on a `GuardDetectable`.
- **Thrown rubbish.** Press **E** on the guard-room bin to take a ball of crumpled paper, left-click to throw it. The ball shows in the corner of the view while it is held; its shape is made in code (`PaperBall.cs`), so there is no model file. The ball bounces and rolls on from where it first hits; the room guard follows it, stands by the place it came to rest looking at it, puzzled, for 8 seconds, then goes back. The **E** press is on the bin prop itself (`TrashCanInteractable` sits on it), so the bin can be moved freely.
- **Alarm.** When the alarm computer raises `onSolved`, both guards run to the distraction room and wait 15 seconds. The wires only need cutting once: after the wire puzzle has been solved, pressing **E** on the computer sounds the alarm straight away, as often as the player likes. Pressed while the guards wait, their 15 seconds start over; pressed while they walk back, they turn round; pressed after they are back, they run off again. No puzzle opens for those presses, so they cannot get the player caught, even in front of the room guard. Getting caught reloads the level, and then the wires need cutting again.
- **Doors.** Guards open the guard-room door and the distraction-room door as they reach them and shut them behind them.
- **Collision.** The player cannot walk through a guard, and a guard stops and waits if the player stands in his way.

## Setting it up

Everything in the scene lives under one object called **Guards**. To build or repair it, open `PrisonLevel` and run **Tools > Guard > Build Guard In Open Scene**. It is safe to run again; if the scene ever conflicts in git, take the other version and run the tool.

The guard model is a `.glb`, which needs Unity's glTFast package. It is in `Packages/manifest.json`, so Unity downloads it the first time you open the project on this branch.

## Watching the guards (editor only)

In Play mode press **Tab** for a top-down guard camera (corner picture, then full screen, then off) and **G** to switch guard. To trigger things without playing, right-click the **Guard Controller** title in the Inspector: *Test: Distract Now*, *Test: Make Noise 3 m Behind Him*, *Test: Reset Guard*.

## Sounds

`GuardSounds` plays two of the clips in `Assets/Audio`: the alarm siren and thrown rubbish hitting things. Nothing is placed in the level for it: it makes itself when the game starts and listens to the code events in the table further down.

| Sound | Clip | Played when |
|---|---|---|
| Alarm siren | `Alarm/Alarm_Siren` | The alarm sends the guards off. It keeps going round until the last guard gives up waiting and starts back (`GuardController.IsAnsweringAlarm`), then fades away. The clip's wind-up is heard once; the rest goes round. Sounding the alarm while it is going keeps the one siren going. Being caught cuts it off, and it is hushed while the game is stopped (pause menu, end screens). |
| Rubbish hits something | `Guard/Ball_Distraction` | Each time thrown rubbish really hits something, louder for a harder hit. The clip is a recording of a ball bouncing nine times; only its first bounce is used. |

To swap a clip or change a volume, select `Assets/Scripts/Guard/Resources/GuardSounds.asset` and use the Inspector. An empty slot plays nothing. The siren is heard the same everywhere; the rubbish is quieter the further away it hits and comes from its own side, and the same file sets by how much. The same file has the siren's fade and wind-up times and the switch for one bounce per hit.

If that file goes missing, or a clip in `Assets/Audio` is renamed, run **Tools > Guard > Build Guard Sounds**: it makes the file again and fills the empty slots.

The other sounds are not played from here. Doors and the cell door are `DoorSoundController` (it listens to `GuardDoor.AnyDoorOpened` and `AnyDoorShut`), being caught is the `AudioSource` on the `CaughtRestart` object, the confused guard is the `AudioSource` on `Guard_Room`, and footsteps are `NPCFootstepAudio` and `PlayerFootstepAudio`.

## Hooks for sound and UI

Each moment has an event in the Inspector on the object it happens to, and most also have a code event that fires for every guard or door at once.

| Moment | Inspector event | Code event |
|---|---|---|
| A guard hears a noise and starts walking over | `GuardController.onHeardNoise` | `GuardController.AnyGuardHeardNoise` |
| He reaches it and starts scratching his head | `GuardController.onPuzzled` | `GuardController.AnyGuardPuzzled` |
| A guard catches the player or the escaping prisoner | `GuardController.onPrisonerSpotted`, `CaughtRestart.onCaught` | `GuardController.AnyGuardSpotted` |
| The alarm sends the guards off | `GuardAlarmLink.onAlarmSounded` (on the Guards object) | `GuardAlarmLink.AnyAlarmSounded` |
| A guard sets off, arrives in the distraction room, is back | `GuardController.onLeftPost`, `onReachedDistraction`, `onReturnedToPost` | |
| A guard's door starts to open, has shut | `GuardDoor.onOpened`, `onShut` | `GuardDoor.AnyDoorOpened`, `AnyDoorShut` |
| A guard's foot comes down | `GuardLimbAnimator.onFootstep` | `GuardLimbAnimator.AnyFootstep` |
| The player takes rubbish, throws it | `PlayerThrow.onPickedUp`, `onThrown` (on the Player) | |
| Thrown rubbish lands | | `ThrownNoise.AnyLanded` (gives the point) |
| Thrown rubbish hits something, the first landing included | | `ThrownNoise.AnyBounced` (gives the point and how hard, in m/s) |

From code, subscribe in `OnEnable` and unsubscribe in `OnDisable`:

```csharp
void OnEnable()  { GuardController.AnyGuardPuzzled += PlayConfused; }
void OnDisable() { GuardController.AnyGuardPuzzled -= PlayConfused; }
void PlayConfused(GuardController guard) { AudioSource.PlayClipAtPoint(confusedClip, guard.transform.position); }
```

## What this touches outside its own files

- **Player object:** three components added (`GuardDetectable`, `PlayerSuspicion`, `PlayerThrow`) and its start position moved into the guard room.
- **`CCTV Monitors` group:** moved back onto the monitor wall, because it was left outside the room when the room was resized.
- **`AlarmComputerInteractable.cs`:** the "already solved, ignore the press" check is replaced. The first press opens the wire puzzle; once it has been solved (`WiresCut`), every later press raises `onSolved` at once without opening the puzzle.
- **`AlarmPuzzleController.cs`, `CellDoorPuzzleController.cs`:** the puzzle-solved sound is played at 60% of the clip's level.
- **`Assets/Audio`:** two of the clips are pointed at from `GuardSounds.asset`. The clip files themselves are not changed.
- **`PlayerFootstepAudio.cs`, `NPCFootstepAudio.cs`:** each footstep plays one single step, cut out of the recording by `SoundCuts` (in this folder), instead of the whole file. One of the three footstep files holds two steps, and every file runs on in silence to 3.9 s. The player's first step after standing still is heard 0.2 m into the walk instead of a whole step (1.6 m) later.
- **`MenuUIController.cs`, `GameplayMenuController.cs`:** a button that loads or restarts (Start, Restart, Play Again, Quit) waits 0.3 s for its click instead of the whole 3.9 s click file.
- **Confused-guard sound, in `PrisonLevel`:** the call that starts it is moved from `PlayerThrow.onThrown` on `Player` to `GuardController.onPuzzled` on `Guard_Room`, so it is heard as he starts scratching his head, not at the throw. Its volume is halved, 0.35 to 0.175.
- **The `Guard`'s footstep AudioSource, in `PrisonLevel`:** Volume Rolloff is Linear instead of Logarithmic, so his steps fade to silence at the source's Max Distance (15 m). Logarithmic never dropped them below 13%, however far away he was.
- **`Guard_Room`, in `PrisonLevel`:** has footsteps too: a copy of the patrol guard's `NPCFootstepAudio` and footstep AudioSource (same clips, volume and distance settings), called from his `GuardLimbAnimator.onFootstep`. Before, only `Guard` had them.
- **`Player`, in `PrisonLevel`:** Mouse Sensitivity on `FirstPersonPlayerController` is 0.15 instead of 1.5. The script's own default is left at 1.5.
- Nothing else. The doors, the alarm computer object, the bin and the distraction-room marker are only pointed at, not changed.

## Not done yet

- **Restart in a built game.** `CaughtRestart` reloads the scene, which works in the editor. A build also needs `PrisonLevel` in the Build Settings scene list.
- **Other puzzles.** To make another action count as suspicious, call `MarkSuspicious(seconds)` on the player's `PlayerSuspicion`.
