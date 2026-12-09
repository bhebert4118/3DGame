Low-Poly Prisoner
=================

low-poly-prisoner.glb is the prisoner character used for both prisoners (2,404 triangles in 45 parts,
flat-colour materials, no textures).

Source:   https://shuriken.studio/models/characters/low-poly-prisoner  (downloaded 2026-12-08)
License:  Shuriken Studio free model license, version 2026-11-13: https://shuriken.studio/legal/models
          Free to use and change in any project, no credit needed. It may ship inside this game and
          its source, but must not be shared on its own or as part of an asset pack.
          The license page states the models are made with AI tools.

Importing .glb files needs Unity's glTFast package (com.unity.cloud.gltfast), which is listed in
Packages/manifest.json.

Unlike the guard, this model has no joints and no animation clips: it is 45 loose parts in one
standing pose with the hands in the pockets. Assets/Scripts/Prisoner/PrisonerAnimator.cs groups the
parts under joints it makes itself (hips, upper body with the arms, head, and a thigh, shin and foot
for each leg) when the level starts, gives each trouser leg a knee, and moves those joints from code.
The arms stay in the pockets: the model has no hands, only the bulge they make in the pockets.
It is 5.33 units tall as authored; Tools > Prisoner > Build Prisoners In Open Scene scales it to 1.78 m.
