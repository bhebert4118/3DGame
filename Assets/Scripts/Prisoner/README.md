# Prisoners (Person 3, Daniel)

Two prisoners for `PrisonLevel`. Both use the Low-Poly Prisoner model in `Assets/ThirdParty/06_Prisoner`.

- **Prisoner_Idle** lives in the decoy cell and never leaves it. He sits on the stool with his back to the desk, stands at the bars looking out, has a stretch in the middle of the cell and perches on the edge of his bunk, in any order, for the whole level.
- **Prisoner_Escapee** is the one the player helps out. He waits at the bars of the target cell, walking to the back of the cell and returning now and then, until he is let out.

What happens when he is let out:

- **The way out.** His cell door slides open, he walks out, along the lobby and through the escape door, then runs down the escape hallway and out through the door at its far end. Both doors open for him and shut behind him. The escape door has shut behind him about 6 seconds after he is let out; about 12 seconds after he is beyond the far door, where he turns round and waits for the player. The far door opens onto bright light: what is behind it looks like the way outside, not a room.
- **Caught = restart.** From the moment he is let out until the escape is over, a guard who sees him catches him and the level restarts. The CAUGHT screen says it was the prisoner. That includes guards who are running to the distraction room or walking back from it. Only while they are inside that room do they see nothing, so the order to play it in is: alarm first, wait for both guards to go in, then his cell. Once the escape door has shut behind him nobody in the lobby can see him.
- **Collision.** He stops and waits if the player or a guard is standing in his way.
- **Out together.** From the moment he is let out, both doors open for the player as well (from 3 m away). The escape is over when the player is 1.5 m beyond the far door with him: `onEscaped` is raised then, and not before. He does not leave without the player. The screen fades to white as the two of them walk out into the light.

## Cell-door keypad

The cell-side keypad target opens `CellDoorPuzzle` additively, pausing player movement and releasing the cursor for mouse input. The player enters four generated digits and submits with Enter; Clear resets the entry. A matching `Key: dddd` post-it is generated on the guard-room notice board. The code is generated when `MenuUIController.StartGame` starts a run and regenerated after `CaughtRestart` reloads it. A correct code releases the escapee.

**The ending.** There is no final win screen yet, so `EscapedNotice` (on the `Prisoners` object) stands in for it: it shows ESCAPED, stops the game underneath and, 6 seconds later, loads the title screen (the first scene in the build list). Untick **Ends The Game** on it to have it only show the message. **White Out Seconds** is how long the fade to white takes (0 for none).

**Connecting the win screen.** Listen to `EscapingPrisoner.onEscaped` in the Inspector or `EscapingPrisoner.AnyEscaped` from code, then remove the `EscapedNotice` component.

Neither stand-in comes back when the setup tool is run again.

## Setting it up

Everything in the scene lives under one object called **Prisoners**. To build or repair it, open `PrisonLevel` and run **Tools > Prisoner > Build Prisoners In Open Scene**. It is safe to run again; if the scene ever conflicts in git, take the other version and run the tool.

- **Where they go.** `Prisoners/Spots` holds the places they stand and sit, `Prisoners/WayOut` the points the escapee walks through. Move those objects to change it. A standing spot is a point on the floor and he faces the way its blue arrow points. A seat spot sits in the middle of the seat at the height of its top, blue arrow pointing the way he faces once seated.
- **How long he stays.** The **Prisoner Routine** component on each prisoner lists his stops and how many seconds he stays at each.
- **Doors.** `Prisoners/Doors` holds one object for each door on his way out. `Door_Escape` and `Door_EscapeFar` stand in the doorways of the two `Real_Escape_Door` models and each carries an invisible blocker of its own. The door models have no collision, so these blockers are what stops the player walking through them while they are shut. Before he is let out nothing opens them for the player. The tool puts them wherever the two door models are.
- **The bright way out.** `Prisoners/ExitLight` sits in the far doorway. Its five white panels line the small room beyond the door (floor, ceiling, both sides and the end), so the door opens onto plain light; they are not solid. Its `Spill` light floods into the hallway as the door opens and is off while the door is shut; **Brightness** on the **Exit Light** component is how bright it gets, and the light's own colour and range can be changed on `Spill`. The tool measures the room from its walls each time it runs, so the panels follow if the hallway is rebuilt.
- **Running.** He walks as far as the escape door and runs between it and the far door, at 3.4 m/s (the player moves at 4). **Hallway Run Speed** on his **Escaping Prisoner** component sets that; at or below the walking speed above it he walks all the way. The doors open for him from further off while he runs. How the run looks is set under **Running** on his **Prisoner Animator** component; keep **Run Speed** there the same as the hallway speed.
- **Guards on the move.** To have guards who are on their way to or from the distraction room ignore him again, untick **Caught By Guards On The Move** on his **Escaping Prisoner** component.
- **Leaving alone.** Untick **Escapes With Player** on the same component and he goes on his own: the doors never open for the player, and he is gone (and `onEscaped` raised) once the far door has shut behind him.
- **Straight lines.** They walk straight from one point to the next and do not steer round furniture. If a cell is rearranged, move the spots so the lines between them stay clear. If a whole cell moves, delete `Prisoners` and run the tool again.

To try the escape without playing up to it: in Play mode, right-click the **Escaping Prisoner** title in the Inspector and choose *Release (play mode)*.

## How the model moves

The model has no joints and no animation clips: it is 45 loose parts in one standing pose. When the level starts `PrisonerAnimator` groups the parts under joints it makes itself, gives each trouser leg a knee, and from then on poses the joints in code (walking, running, standing, sitting, turning the head, a stretch). In the editor, outside Play mode, he therefore stands in the model's own pose wherever he will start. His hands stay in his pockets except at a run, when his elbows bend and his arms swing: the model has no hands, only the bulge they make in the pockets, which then shows as a fist.

How he sits depends on the height of the seat. On the stool his thighs are close to level; the bunk is high for his legs, so he perches on its edge.

## Hooks for sound and UI

| Moment | Inspector event | Code event |
|---|---|---|
| He is let out and his cell door starts to open | `EscapingPrisoner.onReleased` | `EscapingPrisoner.AnyReleased` |
| The escape is over: he and the player are out | `EscapingPrisoner.onEscaped` | `EscapingPrisoner.AnyEscaped` |
| His cell door or the escape door starts to open, has shut | `GuardDoor.onOpened`, `onShut` (on `Prisoners/Doors/...`) | `GuardDoor.AnyDoorOpened`, `AnyDoorShut` |
| A prisoner's foot comes down | `PrisonerAnimator.onFootstep` | `PrisonerAnimator.AnyFootstep` |
| He is running | none | `PrisonerAnimator.RunAmount` (0 walking to 1 running), `EscapingPrisoner.IsInHallway` |
| A guard catches him | `CaughtRestart.onCaught` | `GuardController.AnyGuardSpotted` |

## What this touches outside its own files

- **`Assets/Scripts/Guard/CaughtRestart.cs`** (also mine): a second line of text for when it was the prisoner who was seen.
- **`Assets/Scripts/Guard/GuardVision.cs` and `GuardDetectable.cs`** (also mine): a guard on his way to or from the distraction room reacts to whatever is marked `SeenByGuardsOnTheMove`. The escapee marks himself when he is let out; the player is never marked.
- **`Assets/Materials/Prisoner_ExitLight_MAT.mat`**: a new plain white material for the exit light's panels, made by the tool.
- Nothing of anyone else's. The cells, their furniture, the target cell's sliding door and the two escape doors are only pointed at. The doors are moved while the game runs; the objects in the scene are not changed. The level's own `escapeDoor` box in `EscapeHallway` is no longer used by the prisoners.

## Not done yet

- **The win screen** is still a stand-in (`EscapedNotice`).
- **Guards do not react to the player leaving.** They catch the prisoner if they see him, but once he is beyond the far door the player can walk out through the escape door in front of a guard.
- **The idle prisoner cannot be let out.** The decoy cell's door never opens.
