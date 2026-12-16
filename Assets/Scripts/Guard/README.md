# Guard system (Person 3, Daniel)

Two guards for `PrisonLevel`:

- **Guard** patrols the hallway and the cell block lobby.
- **Guard_Room** stands in the guard room with the player, facing the alarm switch on the monitor wall. He sees every spot the switch can be pressed from; the CCTV screens are still in his view, to his left. If the alarm puzzle is moved again, he needs turning to face it (the post is `Guards/Waypoints/Post_GuardRoom`).

What they do:

- **Caught = restart.** If a guard has line of sight to the player while the alarm's wire puzzle or the cell keypad is open, the level restarts (`CaughtRestart`). The same happens if a guard sees the escaping prisoner out of his cell; the prisoners have their own notes in `Assets/Scripts/Prisoner/README.md`.
- **Guards on the move.** A guard who is running to the distraction room or walking back from it does not catch the player, so setting off the alarm in front of the room guard is safe. He does catch the escaping prisoner. Inside the distraction room a guard sees nothing. What a guard on the move reacts to is the **Seen By Guards On The Move** tick on a `GuardDetectable`.
- **Thrown rubbish.** Press **E** on the guard-room bin to take a ball of crumpled paper, left-click to throw it. The ball shows in the corner of the view while it is held; its shape is made in code (`PaperBall.cs`), so there is no model file. The room guard walks to where it lands, stands there puzzled for 8 seconds, then goes back. The bin's click box moves itself onto the `Bin` prop in `GuardRoom_Set` when the level starts, so the bin can be moved freely; it only breaks if the prop is renamed or deleted.
- **Alarm.** When the alarm computer raises `onSolved`, both guards run to the distraction room and wait 15 seconds. The wires only need cutting once: after the wire puzzle has been solved, pressing **E** on the computer sounds the alarm straight away, as often as the player likes. Pressed while the guards wait, their 15 seconds start over; pressed while they walk back, they turn round; pressed after they are back, they run off again. No puzzle opens for those presses, so they cannot get the player caught, even in front of the room guard. Getting caught reloads the level, and then the wires need cutting again.
- **Doors.** Guards open the guard-room door and the distraction-room door as they reach them and shut them behind them.
- **Collision.** The player cannot walk through a guard, and a guard stops and waits if the player stands in his way.

## Setting it up

Everything in the scene lives under one object called **Guards**. To build or repair it, open `PrisonLevel` and run **Tools > Guard > Build Guard In Open Scene**. It is safe to run again; if the scene ever conflicts in git, take the other version and run the tool.

The guard model is a `.glb`, which needs Unity's glTFast package. It is in `Packages/manifest.json`, so Unity downloads it the first time you open the project on this branch.

## Watching the guards (editor only)

In Play mode press **Tab** for a top-down guard camera (corner picture, then full screen, then off) and **G** to switch guard. To trigger things without playing, right-click the **Guard Controller** title in the Inspector: *Test: Distract Now*, *Test: Make Noise 3 m Behind Him*, *Test: Reset Guard*.

## Hooks for sound and UI

Each moment has an event in the Inspector on the object it happens to, and most also have a code event that fires for every guard or door at once.

| Moment | Inspector event | Code event |
|---|---|---|
| A guard hears a noise and starts walking over | `GuardController.onHeardNoise` | `GuardController.AnyGuardHeardNoise` |
| He reaches it and starts scratching his head | `GuardController.onPuzzled` | `GuardController.AnyGuardPuzzled` |
| A guard catches the player or the escaping prisoner | `GuardController.onPrisonerSpotted`, `CaughtRestart.onCaught` | `GuardController.AnyGuardSpotted` |
| The alarm sends the guards off | `GuardAlarmLink.onAlarmSounded` (on the Guards object) | |
| A guard sets off, arrives in the distraction room, is back | `GuardController.onLeftPost`, `onReachedDistraction`, `onReturnedToPost` | |
| A guard's door starts to open, has shut | `GuardDoor.onOpened`, `onShut` | `GuardDoor.AnyDoorOpened`, `AnyDoorShut` |
| A guard's foot comes down | `GuardLimbAnimator.onFootstep` | `GuardLimbAnimator.AnyFootstep` |
| The player takes rubbish, throws it | `PlayerThrow.onPickedUp`, `onThrown` (on the Player) | |
| Thrown rubbish lands | | `ThrownNoise.AnyLanded` (gives the point) |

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
- Nothing else. The doors, the alarm computer object, the bin and the distraction-room marker are only pointed at, not changed.

## Not done yet

- **Restart in a built game.** `CaughtRestart` reloads the scene, which works in the editor. A build also needs `PrisonLevel` in the Build Settings scene list.
- **Other puzzles.** To make another action count as suspicious, call `MarkSuspicious(seconds)` on the player's `PlayerSuspicion`.
