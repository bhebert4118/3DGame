# Prisoners (Person 3, Daniel)

Two prisoners for `PrisonLevel`. Both use the Low-Poly Prisoner model in `Assets/ThirdParty/06_Prisoner`.

- **Prisoner_Idle** lives in the decoy cell and never leaves it. He sits on the stool with his back to the desk, stands at the bars looking out, has a stretch in the middle of the cell and perches on the edge of his bunk, in any order, for the whole level.
- **Prisoner_Escapee** is the one the player helps out. He waits at the bars of the target cell, walking to the back of the cell and returning now and then, until he is let out.

What happens when he is let out:

- **The way out.** His cell door slides open, he walks out, along the lobby and through the escape door, which opens for him and shuts behind him. It takes about 5.5 seconds from the moment he is let out.
- **Caught = restart.** From the moment he is let out until he is gone, a guard who sees him catches him and the level restarts. The CAUGHT screen says it was the prisoner. Guards who are answering the alarm see nothing, so the order to play it in is: alarm first, then his cell.
- **Collision.** He stops and waits if the player or a guard is standing in his way.
- **Gone.** Once he is through the escape door `onEscaped` is raised and he is removed from the level.

## Two stand-ins, to be replaced

- **Letting him out.** Nothing in `PrisonLevel` opens the cell yet, so there is a red button on the lobby wall, just left of the target cell door as you face it. Press **E** on it. It is the object `Prisoners/CellSwitch_StandIn`.
- **Winning.** There is no win screen yet, so `EscapedNotice` (on the `Prisoners` object) shows ESCAPED for a few seconds.

**Connecting the cell door puzzle.** Have it call `Release()` when it is solved, then delete `Prisoners/CellSwitch_StandIn`:

- from code, which works from another scene: `EscapingPrisoner.ReleaseAll();`
- or in the Inspector, if the puzzle is in `PrisonLevel`: add `Prisoners/Prisoner_Escapee` to the puzzle's `onPuzzleCompleted` and pick `EscapingPrisoner > Release`.

**Connecting the win screen.** Listen to `EscapingPrisoner.onEscaped` in the Inspector or `EscapingPrisoner.AnyEscaped` from code, then remove the `EscapedNotice` component.

Neither stand-in comes back when the setup tool is run again.

## Setting it up

Everything in the scene lives under one object called **Prisoners**. To build or repair it, open `PrisonLevel` and run **Tools > Prisoner > Build Prisoners In Open Scene**. It is safe to run again; if the scene ever conflicts in git, take the other version and run the tool.

- **Where they go.** `Prisoners/Spots` holds the places they stand and sit, `Prisoners/WayOut` the points the escapee walks through. Move those objects to change it. A standing spot is a point on the floor and he faces the way its blue arrow points. A seat spot sits in the middle of the seat at the height of its top, blue arrow pointing the way he faces once seated.
- **How long he stays.** The **Prisoner Routine** component on each prisoner lists his stops and how many seconds he stays at each.
- **Straight lines.** They walk straight from one point to the next and do not steer round furniture. If a cell is rearranged, move the spots so the lines between them stay clear. If a whole cell moves, delete `Prisoners` and run the tool again.

To try the escape without playing up to it: in Play mode, right-click the **Escaping Prisoner** title in the Inspector and choose *Release (play mode)*.

## How the model moves

The model has no joints and no animation clips: it is 45 loose parts in one standing pose. When the level starts `PrisonerAnimator` groups the parts under joints it makes itself, gives each trouser leg a knee, and from then on poses the joints in code (walking, standing, sitting, turning the head, a stretch). In the editor, outside Play mode, he therefore stands in the model's own pose wherever he will start. His hands stay in his pockets: the model has no hands, only the bulge they make there.

How he sits depends on the height of the seat. On the stool his thighs are close to level; the bunk is high for his legs, so he perches on its edge.

## Hooks for sound and UI

| Moment | Inspector event | Code event |
|---|---|---|
| He is let out and his cell door starts to open | `EscapingPrisoner.onReleased` | `EscapingPrisoner.AnyReleased` |
| He has got away | `EscapingPrisoner.onEscaped` | `EscapingPrisoner.AnyEscaped` |
| His cell door or the escape door starts to open, has shut | `GuardDoor.onOpened`, `onShut` (on `Prisoners/Doors/...`) | `GuardDoor.AnyDoorOpened`, `AnyDoorShut` |
| A prisoner's foot comes down | `PrisonerAnimator.onFootstep` | `PrisonerAnimator.AnyFootstep` |
| A guard catches him | `CaughtRestart.onCaught` | `GuardController.AnyGuardSpotted` |

## What this touches outside its own files

- **`Assets/Scripts/Guard/CaughtRestart.cs`** (also mine): a second line of text for when it was the prisoner who was seen.
- Nothing of anyone else's. The cells, their furniture, the target cell's sliding door and the escape door are only pointed at. The two doors are moved while the game runs; the objects in the scene are not changed.

## Not done yet

- **The cell door puzzle and the win screen** are stand-ins, as above.
- **The escape door is open to the player too** while the prisoner goes through it. That stops mattering once the win screen ends the level at that moment.
- **The idle prisoner cannot be let out.** The decoy cell's door never opens.
