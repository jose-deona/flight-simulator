# Downtown Dogfight

**A jet fighter dogfight over a city that is new every match, built in Unity 6.** The fighter flies on real aerodynamics through a fly-by-wire flight computer, the enemy pilots learned to fight by reinforcement learning with ML-Agents, the buildings come down where they are hit, and it is made to be played with a PlayStation controller that rumbles, lights up and stiffens its triggers with the plane.

<p align="center">
  <img src="Docs/showcase-dogfight.gif" width="800" alt="Chasing a drone over the city and shooting it down">
</p>

Final project for Programming Paradigms and Techniques at ICAI, Universidad Pontificia Comillas, by José de Oña and José Herrera Ortiz.

## Highlights

- **Real controls, or easy ones.** The stick pitches and rolls the plane, as in a real fighter. For anyone who has never flown, one option lets them point with the mouse or the stick and the plane flies there. See [Easy controls](#easy-controls).
- **A real flight model.** Lift, drag and the stall come from the angle of attack and the air density, and the fly-by-wire turns the stick into g, up to 9 g. A hard turn bleeds speed, and the fighter's energy-manoeuvrability diagram was checked by flying the model itself. See [Architecture](#architecture).
- **Enemy pilots trained with ML-Agents.** They learned through a curriculum and then by self-play duels against earlier versions of themselves, and the three difficulties fly snapshots of that training. See [Training the AI](#training-the-ai) and [Difficulty](#difficulty).
- **Four game modes.** A mission alone against everyone, a three against three team battle with AI wingmen, a free for all where the AI pilots fight each other too, and a free flight with nobody to fight. See [Game modes](#game-modes).
- **Take-offs and landings.** In the free flight the plane starts on a runway next to the city, with its wheels, brakes and lights, and every landing gets a mark. See [Free flight](#free-flight).
- **A procedural, destructible city.** Every match and every retry builds a different city from a random seed, at a random time of day, and a crash or a missile brings a building down. See [Playing a match](#playing-a-match).
- **A fighter cockpit with a head-up display at infinity.** The flight path marker, pitch ladder and target box are projected on the glass and stay on the world behind it, and the pilot can look around and padlock a target. See [The cockpit view](#the-cockpit-view).
- **Online from home.** One player creates a game, the others join with a six-character code and a nickname, and everyone takes off at once over the same city. There is no server to rent and no port to open. They fight each other or team up against the AI, with lives, a scoreboard and a winner. See [Playing online](#playing-online).
- **Made for the DualSense.** Rumble, lightbar, player LEDs and adaptive triggers, written straight to the controller's output report. See [Architecture](#architecture).
- **No asset files.** The planes are generated in code and every sound is synthesized, with 3D Doppler and sound delayed by its distance.

<table>
  <tr>
    <td><img src="Docs/showcase-cockpit.gif" alt="Locking an enemy in the head-up display and shooting it down with a missile, seen from the cockpit"></td>
    <td><img src="Docs/showcase-city.gif" alt="Flying low between the towers of the city at sunset"></td>
  </tr>
</table>

## How to play

1. Install Git LFS (`git lfs install`), clone the repository and open it in Unity `6000.6.7f1`.
2. Open the `MainMenu` scene and press Play.

| Action | PlayStation controller | Keyboard and mouse |
|---|---|---|
| Nose down and up | Left stick forward / back | W / S |
| Roll | Left stick left / right | A / D |
| Throttle down and up (held at idle, down opens the air brake) | L2 / R2 | Z / Shift |
| Gun | Square | Space |
| Missile (once locked) | Circle | F |
| Flares (they also go off on their own). In a free flight, landing gear | Cross | X |
| Rudder | L1 / R1 | Q / E |
| Look around | Right stick | Arrows, or the mouse with the right button held in the cockpit |
| Padlock the target (with a VR headset, recentre the view) | R3 | C |
| Cockpit or chase view | Triangle | V |
| Pause | Options | Esc |

The game starts without aids. With **Easy controls** on in the Options, the left stick, the mouse or W / A / S / D point where to fly and the plane goes there, L2 / R2 (or Z / Shift) fly slower and faster, and the mouse buttons shoot: the left one the gun, the right one the missile. See [Easy controls](#easy-controls).

In the mission, shoot down the two trained pilots and the five drones before your three lives run out. **Mode**, in the main menu, changes to a team battle, a free for all or a [free flight](#free-flight), with nobody to fight. To fly with friends, pick **Play online**.

## Requirements

- Unity 6 (`6000.6.7f1`)
- Git and Git LFS (run `git lfs install` once per machine)
- To train the AI, Python 3.10 with `mlagents` in a `.venv` at the repository root (see [Training the AI](#training-the-ai))

## Packages

Installed through the Unity Package Manager and listed in `Packages/manifest.json`, so Unity downloads them automatically when the project is opened.

| Package | Version | Used for |
|---|---|---|
| Input System (`com.unity.inputsystem`) | 1.20.1 | Keyboard and PlayStation controller input |
| Cinemachine (`com.unity.cinemachine`) | 6.6.0 | Chase and cockpit cameras |
| ML-Agents (`com.unity.ml-agents`) | 4.2.0 | Training and running the enemy AI |
| Netcode for GameObjects (`com.unity.netcode.gameobjects`) | 2.14.0 | Online play: the players and their planes (3.x needs Unity 6000.7) |
| Multiplayer Services (`com.unity.services.multiplayer`) | 2.6.0 | Online play: the game codes and Unity Relay |
| Multiplayer Play Mode (`com.unity.multiplayer.playmode`) | 3.0.0 | Testing several players on one PC |
| XR Plug-in Management (`com.unity.xr.management`) | 4.7.0 | Starting and stopping the VR headset |
| OpenXR Plugin (`com.unity.xr.openxr`) | 1.18.0 | Playing with a VR headset, whatever its maker |
| Universal RP (`com.unity.render-pipelines.universal`) | 17.6.0 | Rendering pipeline |

Active Input Handling is set to the new Input System in Project Settings → Player.

## Project structure

```
Assets/
  _Project/
    Scripts/
      Flight/    flight model, player controls and control surface animation
      Cameras/   Cinemachine camera helpers (chase, look-around, cockpit view) and the minimap camera
      Cockpit/   3D cockpit, its instruments and the head-up display
      City/      city generator and destructible buildings
      Combat/    health, weapons, missiles and flares
      AI/        scripted pilots (target drones) and ML-Agents agents
      Modes/     gets the scene ready for each game mode: which planes there are, their teams and where they start
      Game/      match rules: the player's lives, the enemies and the end of the match
      Online/    online play: the session, the shared world and the other players' planes
      XR/        VR headsets: starting them, the seat in the cockpit and the screen with the menus and the HUD
      Web/       what is different when the game is a web page
      UI/        HUD (flight data, combat, minimap) and menus
      Audio/     engine, weapon, explosion and cockpit sounds, all synthesized in code
      Haptics/   controller rumble, lightbar and DualSense adaptive triggers
      Model/     the fighter's meshes, generated in code
      Effects/   afterburner, wing vapour and damage smoke
      Sky/       time of day and clouds
      Settings/  the player's options, kept between sessions, and the seed of the next match's world
    Tests/
      EditMode/  tests of the maths and the rules that need no scene
      PlayMode/  tests that fly the real planes, play matches and open the scenes of the game
    Scenes/
    Prefabs/            PlayerPlane, TargetDrone, EnemyDrone, AgentPlane, TrainingArena, PlayerCamera (main camera + Cinemachine chase camera), HUD, and for online play OnlineSession, OnlineMatch, OnlinePlane and RemotePlane, with the variants of the last two for the AI pilots, OnlineBot and RemoteBot
    Materials/
    Shaders/            HudProjection, which draws the head-up display at infinity through its glass
    Models/
    Audio/
    Input/              Input System actions
    ML/                 trained ML-Agents models (ONNX, stored with Git LFS)
    UI/                 HUD layout (UXML), style (USS) and panel settings
    ScriptableObjects/  building templates and plane stats
    Settings/           URP pipeline asset, renderer, global volume profile and the list of network prefabs
    Plugins/            the JavaScript the game uses in a browser
  ThirdParty/   external assets
  WebGLTemplates/  the web page around the game, in the place Unity expects it
  XR/           settings of the OpenXR plugin, in the place Unity expects them
Training/       ML-Agents YAML configs
Docs/           architecture design document (PDF + Word) and UML class diagrams (draw.io + PNG)
```

All of our own code and assets live inside `Assets/_Project`, kept apart from packages and downloaded content.

## Architecture

The design is described in the **[architecture design document (PDF)](Docs/Primera%20parte%20-%20Diseno%20de%20arquitectura.pdf)**, in Spanish, the first deliverable of the project, with its editable [Word version](Docs/Primera%20parte%20-%20Diseno%20de%20arquitectura.docx). It covers the game description, user stories split into tasks, requirements and constraints, architecture and design patterns. Its [class diagram](Docs/UML/uml-clases.png) shows what was planned at the start.

The class diagrams below show the code as it is today: first the modules and which ones use which, and then the main classes of each part. All five are pages of [`Docs/UML/class-diagram.drawio`](Docs/UML/class-diagram.drawio), editable with [draw.io](https://app.diagrams.net/).

![The modules of the game and which ones use which](Docs/UML/class-diagram-overview.png)

| Diagram | What it shows |
|---|---|
| [The plane](Docs/UML/class-diagram-plane.png) | `Flight` and `Combat`: the controls, the two flight models, damage, weapons and decoys |
| [The match](Docs/UML/class-diagram-match.png) | `Game`, `Modes`, `City` and `AI`: the rules, the score, the buildings and the trained pilots |
| [Online play](Docs/UML/class-diagram-online.png) | `Online`: how the computers connect and how each one shows the planes of the others |
| [Screens and headset](Docs/UML/class-diagram-screens.png) | `UI`, `Cameras` and `XR`: the menus, the information on screen and the VR headset |

The code is split into modules layered on top of Unity's component model. `UI` reads `Game` and `Flight`, `Audio` reads `Flight`, `Combat` and `City`, `Haptics` reads `Flight`, `Combat` and `Game`, `Model` only draws the planes and reads nothing, `Effects` reads `Flight` and `Combat`, `City` reads `Settings` and `Combat`, `Sky` reads `Settings` and `City`, `Settings` reads nothing and is read by `UI`, `Flight`, `Haptics` and `Game` too, `Game` reads `Flight`, `Combat` and `City` (the score needs to know who brought down each enemy and building), `Modes` sits on top of `AI`, `Combat`, `Game` and `Settings` and nothing knows about it, and `Flight`, `Combat`, `City` and `AI` know nothing about the match rules or the screens. `Online` sits on top of `Flight`, `Combat`, `City`, `AI`, `Game` and `Settings`, and only `UI`, for the main menu and two parts of the HUD, knows that it exists. Lower modules tell the upper ones what happened through C# events (`PlaneCrash.Crashed`, `MachineGun.Fired`, `MissileLauncher.Fired`, `ExplosionEffect.Spawned`, `Enemy.ShotDown`, `Building.Collapsed`, `PlayerLives.OutOfLives`, `MatchManager.Decided`, `MatchManager.Ended`), so the plane works the same in `TrainingScene`, with no match around it, as in `CityScene`.

The player (`PlayerPlaneInput`) and the AI (`PlaneAgent`) both write into the same `PlaneInput`, which `PlaneController` turns into forces through a flight model, an `IFlightModel` picked by the plane's `PlaneStats`. There are two:

- `ArcadeFlightModel` turns the plane at fixed rates and turns its velocity towards the nose, so a turn never costs speed. The drones fly it (`DefaultPlaneStats`).
- `AerodynamicFlightModel` flies the fighter (`FighterPlaneStats`), the player's and the trained agents', with real aerodynamics. With the dynamic pressure q = ½ρV², the wing gives a lift q·S·CL(α) that grows with the angle of attack α up to the stall at 25° and then falls away, and a drag q·S·(CD0 + k·CL² + wave drag): the induced drag k·CL² makes a hard turn bleed speed, and the wave drag walls the plane in below the speed of sound. The air thins with height and the engine takes a second to spool. Nothing turns the velocity by hand: the plane goes where the forces push it. On top sits a fly-by-wire flight computer, as in a modern fighter. The stick asks for g, not for a rotation: the computer works out the angle of attack that gives it and moves the nose there, never past 9 g or 22° of angle of attack, rolling about the direction of travel so a roll never swaps angle of attack for sideslip. With the stick centred it holds the flight path and the bank (2 g in a 60° bank, -1 g upside down), and when the wing cannot hold the path, at the top of a zoom say, it drops the nose and levels off. The maths is in `Aerodynamics`, a static class with no Unity objects, and the numbers in the `Airframe` of the stats.

The fighter stalls at 43 m/s (156 km/h), tops out at 304 m/s (Mach 0.89) near the ground and turns fastest, 39 degrees per second at 9 g, at its corner speed of 130 m/s. Slower, the wing runs out of lift; faster, the flight computer stops at 9 g. Its energy-manoeuvrability diagram, worked out from the model's equations and checked by flying the model itself:

![Energy-manoeuvrability diagram of the fighter](Docs/flight-model-em.png)

A fighter has so little drag that closing the throttle hardly slows it down: from 160 to 110 m/s it takes about 25 seconds. The air brake, a panel on the back of the plane, adds about four times the drag it has in level flight, and does it in under 6. It takes half a second to open, and the HUD shows `BRK` next to the throttle meanwhile. The AI planes do not use it, because the agent was trained without one.

The same `PlaneInput` moves each plane's control surfaces: `ControlSurfaces` turns the ailerons with the roll, the elevator with the pitch, the rudder with the yaw and the air brake, at up to 90 degrees per second like a real actuator, so the stick shows on the wings and the tail and an enemy's next turn can be seen coming. Each surface is a `ControlSurface` (a hinge object, the command it follows, its hinge axis and its largest deflection), so a new surface is set up in the inspector without new code. The surfaces and the horizontal stabilizer live under a `ControlSurfaces` child with no colliders, so they change neither the flight model nor the mass and inertia the agent was trained with; they are hidden when the plane crashes and come back on respawn.

Every plane is drawn as a jet fighter that `PlaneMeshBuilder` generates in code, so the project ships no model files either. The fuselage is lofted through a table of cross-sections, from the radome to the nozzle, with a bubble canopy and its frame on top and the intake below. The wings, the fin and the stabilizers have symmetric NACA airfoils, the wings have leading-edge extensions along the fuselage, and a missile sits on each wingtip. The ailerons, the elevator and the rudder are separate meshes cut from the surfaces in front of them, and the air brake is a panel that follows the back of the body, so they turn on the hinges `ControlSurfaces` already moves. The prefabs keep their boxes, which is what the editor shows; when the game starts, `PlaneModel` gives each box its part of the fighter and sets its scale back to 1, growing its box collider by the old scale so it covers the same space. The colliders, the mass and the pieces `PlaneCrash` breaks off do not change, so neither do the flight model nor the agent trained on it. The meshes are built once and shared by every plane (Flyweight). Each plane keeps its own colour, and `PlanePaintwork` adds the same metal panels, rivets and worn paint to all of them, with three small textures also made in code. The radome, the canopy glass, the metal of the nozzle and the dark intake are materials shared by all. The cockpit sits inside the new canopy, around the pilot's eye at `PlaneMeshBuilder.EyePosition`, where the cockpit camera is too; from inside, the canopy glass is not drawn, so it never hides the view.

The planes also carry visual effects, built in code like the sound and the model. `Afterburner` draws the exhaust: a faint heat at normal thrust and, near full throttle, a long flame with four shock diamonds that flickers and follows the throttle with the same lag as the engine sound. The flame and the diamonds are meshes from `GlowMesh`, coloured by their vertices and drawn with one additive material without a texture (`EffectGlow`); on the player's plane the afterburner also lights its surroundings. `WingVapor` measures the load factor from the change in velocity and trails white vapour from the wing tips above 5 g, densest at 9 g, so a hard turn draws two white lines in the sky. `DamageSmoke` makes a plane trail grey smoke below 60% health and black smoke with fire below 30%, so the player can see from afar which enemy is nearly finished; the smoke is emitted per metre flown, so the trail stays even at any speed. Both clear themselves when the plane respawns, so they never draw a line across the map. Missiles leave a three-second trail that starts as the rocket's glow, turns white and spreads, and `ExplosionEffect` throws burning sparks that arc down while the smoke spreads as it rises.

Every match is also flown at a different time of day, under a different sky. `TimeOfDay` picks morning, noon, afternoon, golden hour or dusk at random (or the one set on it), turns and colours the sun, tints Unity's procedural sky, sets the haze and refreshes the ambient light from the new sky. `CloudField` scatters about 60 cumulus clouds over the map, with their bases between 420 and 620 m, just above the fighting. Each cloud is a heap of soft puffs laid out by `CloudShape`: a third of them along the base, which keeps it flat, the rest piled up in a few towers. They are drawn by one particle system that never emits, with four pictures of lumpy puffs made in code (`PuffTexture`) and the `CloudPuff` material, whose soft particles blend the puffs into each other and whose camera fading thins them as the camera gets close. The puffs are lit like the time of day, bright on top and shaded at the base, and drift with the wind. When the camera enters a cloud, the haze thickens and turns the colour of the cloud, so the world whites out around the plane while the cockpit stays clear, and it clears again on the way out. Both components sit on the `Sky` object in `CityScene` and change only the scene's render settings.

Every sound in the game is synthesized in code by `SoundSynth`, out of noise, sine waves, filters and envelopes, so the project ships no audio files. The long ones take a moment to make, so `WorldSounds` asks for them while the match loads and the first explosion does not stop the game. Each plane has an `EngineSound` (a turbine whine that spools up and down with the throttle, the roar of the exhaust and wind that grows with the airspeed, muffled by the canopy in the cockpit view) and `CombatSounds` (every cannon round, missile launches, the rocket motor riding on each missile, flares and hits). Everything is 3D with the Doppler effect, so an enemy or a missile passing by drops in pitch. `WorldSounds`, on the `City` object, plays explosions and collapsing buildings through `SoundPlayer.PlayAt`, which delays them by their distance at the speed of sound and muffles them the farther away they are: a blast 1 km away flashes 3 seconds before it is heard. The player's plane also has `CockpitTones`: the missile seeker's growl while locking, a steady tone once locked and a stall horn. The pause and the end screen stop every sound through `AudioListener.pause`. The sound components build nothing when the scene has no `AudioListener`, which is the case of `TrainingScene`, so the many planes of a training run do not mix dozens of sources nobody hears.

The player's plane also has `ControllerFeedback`, which lets the player feel the plane through the controller. The two rumble motors carry an engine hum that follows the throttle, the wheels on the runway, buffeting as the plane slows towards the stall and a hard shake once stalled, a kick for every cannon round, missile and flare, hits scaled by the damage, the crash, explosions nearby (felt when their sound arrives, like in `WorldSounds`) and a heartbeat while a missile is chasing the player, faster as it closes in. These are mixed by `Rumble`, a plain class with no Unity calls. On a DualSense or a DualShock 4 the lightbar shows the plane's health from green to red, flashes white on every hit, blinks amber while an enemy locks on and red in time with the heartbeat while a missile is coming. A DualSense also gets its adaptive triggers: R2 grows harder towards full throttle and L2 towards idle, like the stops of a throttle lever, and both shake in a stall. Its five player LEDs show the lives left. The Input System only sends output to a DualSense over USB and has no adaptive triggers, so `DualSenseOutput` writes the controller's output report itself (rumble, triggers, lightbar and LEDs in one message, with the CRC-32 that Bluetooth needs), following the layout documented by the Linux `hid-playstation` driver. `TriggerEffect` builds the 11 bytes of each trigger. Any other gamepad gets the rumble alone. Everything stops while time is frozen (pause and end screen), and the controller goes back to still triggers and a blue light when the plane goes away. If Steam is open with Steam Input on for PlayStation controllers, it can take the controller over and hand the game a generic gamepad instead; turning Steam Input off for the game avoids it. Each effect can be tuned or turned off on the component.

Design patterns in use:

| Pattern | Where |
|---|---|
| Observer | C# events between modules (crashes, shot-down enemies, lives, end of the match) |
| Strategy | `PlaneController` flies with the `IFlightModel` its stats pick (`ArcadeFlightModel` or `AerodynamicFlightModel`), or with a `RemoteFlightModel` when another player is flying it; `OnlineSession` connects through an `IMatchConnector` (`RelayConnector` or `LocalConnector`); `MissileLauncher` gets its target from an `ITargetProvider` (`TargetLock` in the game); the plane takes its orders from either the player or the agent; `PlayerPlaneInput` reads the controls through an `IControlScheme` (`AimControls` or `DirectControls`) |
| Object Pool | `MachineGun` reuses its `Bullet`s through `ObjectPool<Bullet>` |
| Factory Method | `Missile.Launch` builds a ready missile; `CityGenerator` creates each `Building` from a `BuildingTemplate` |
| Flyweight | ScriptableObjects (`PlaneStats`, `WeaponStats`, `MissileStats`, `HealthStats`, `BuildingTemplate`) share the data common to many instances, and every plane shares the meshes `PlaneModel` builds once |
| State | `MatchManager` moves between playing, victory and game over (`MatchResult`) |

Small interfaces (`IDamageable`, `IRespawnable`, `ITargetProvider`, `IDecoy`) let a bullet damage a plane and a building the same way and let `PlaneRespawn` reset every part of the plane without knowing them. There is no Singleton on purpose: references are set in the inspector, which keeps dependencies visible and leaves no global state behind between matches. The exception is `Online`: a session has to outlive the menu scene it is created in, so `OnlineSession.Current` gives access to it, and it is destroyed when the player leaves the game.

The `XR` module, for [VR headsets](#vr-headsets), sits on top of `Flight`, `Cameras`, `Game` and the panel of the UI in the same way: the flight model, combat, the match rules and the screens know nothing about it. The one thing the UI uses from it is `VrHeadset`, for the Options to say whether there is a headset.

### Easy controls

The easy controls are off until the player turns them on in the Options, which keep the choice. With them the player points and the plane flies there. `PlayerPlaneInput` hands the controls to an `IControlScheme`: `DirectControls`, the stick of a plane, or `AimControls`. Both write into the same `PlaneInput`, so the plane flies under the same physics either way, also online.

- **Pointing.** The aim is a direction in the world, drawn as a white ring. The mouse moves it along the screen. The stick (or W / A / S / D) turns and climbs while it is pushed, up for up, and let go it comes back to level flight. **Invert pitch** turns up and down over.
- **Flying there.** `AimSteering` works out the lift that bends the flight path towards the aim and also holds the plane up, banks until the wings pull along it, and asks the flight computer for that many g, up to 7. The throttle holds 160 m/s, or 230 and 100 with the faster and slower buttons. The slower one also opens the air brake, which closes by itself close to that speed.
- **Not crashing.** `SafeCourse` allows a dive only as steep as the height left to pull out of it, and a climb only as steep as the speed allows. It checks the curve the plane is about to fly, and with a building in the way it takes the nearest way past it. It makes a crash rare, not impossible.
- **Help with the weapons.** With a target within 900 m and the aim within 7 degrees of where the gun has to point to hit it, the plane goes most of the way there. A missile closer than 700 m sets off the flares.

The chase view keeps the horizon level (`ChaseHorizon`), so the plane leans and the world does not. All the numbers are on `PlayerPlaneInput` in the `PlayerPlane` prefab (`AimSettings`). With a VR headset the stick works the same, and the ring is on the [screen in front of the pilot](#vr-headsets).

## Playing a match

The game starts on the `MainMenu` scene, the first one in the Build Settings, followed by `CityScene` and `FlightTest`. Its **Play** button loads `CityScene`, **Play online** opens the [online screen](#playing-online), **Controls** shows every action for the controller and the keyboard, and **Quit** closes the game (or stops Play mode in the editor). It works with the controller alone, the keyboard or the mouse. To jump straight into a match while developing, open `CityScene` and press Play.

Every match, and every **Retry**, is flown over a different city. `CityGenerator` (on the `City` object) picks a new random seed each time it builds the city and writes it to the Console (`City: building the city from seed 1234567.`). The streets are always in the same place, so the spawn points and the drone routes still work: three of the target drones go around the city, and the other two cross it at 120 m along two of its streets and turn outside, because between the skyscrapers there is no room to turn; only the lots, the buildings, the parks and the land around the city change. To build one city again, for example to look into a problem, turn off **Random Seed** and type that number in **Seed**.

The walls are drawn in code too. Each `BuildingTemplate` says how its kind of building looks: the colour of the walls and the glass, the size of the windows, how much they reflect, and whether it has bricks or balconies. From that, `FacadeTexture` makes four textures when the match starts: the colour, what is metal or polished, the relief, and the light of the lit windows. So a skyscraper is a glass tower, and a block of flats is brick with balconies. The flat roofs have a parapet, a lift house, machines and, on some of the tallest, a mast. `CityLight`, on the `Sky` object, makes the city match the time of day: the windows are lit at dusk and almost dark at noon, and the glass reflects a picture of the sky and the city that is taken once, when the match starts, so it costs nothing while flying.

![The city in the afternoon and at dusk, the plane from close and one of the streets](Docs/city-buildings.jpg)

What is under and around the buildings is made by `CityGround`, in code as well. `GroundTextures` draws the streets with their lanes and zebra crossings, the pavements and the parks. `Countryside` says what the land is like at each point: fields and woods around the city, short grass around the [runway](#free-flight), flat as far as the fighting goes, and from 3.7 km on hills that rise to the horizon. `LandMesh` turns it into three pieces of ground, one inside the other, with less detail the further away. All of it is solid, so a plane can crash into a hill. `TreeField` draws about ten thousand trees, along the streets, in the parks and in the woods, as one mesh for each square of land. The trees are only for show: planes go through them. At dusk the street lamps come on with the windows.

The buildings are drawn together, not one by one: `BuildingGroup` holds a single mesh for every 3 x 3 blocks, and a building that falls is taken out of it with everything on its roof. Drawing hundreds of separate buildings took about half of each frame in a browser.

The player has 3 lives: after each crash the plane comes back at its starting point a few seconds later, with 3 seconds in which it cannot be hurt. The match is won by shooting down every plane marked with the `Enemy` component (the two trained agents and the five target drones) and lost when the lives run out. The HUD panel shows the lives left (`LIV`), the enemies still flying (`ENY`, for example `5/7`) and the score (`SCR`). Every enemy the player shoots down is worth 100 points and every building brought down with the guns or missiles 25. Kills are credited through the damage source, so enemies that crash on their own and buildings hit by a crashing plane give nothing. A victory adds 200 points for each life left and 2 for each second under 5 minutes. All of these are set on `ScoreManager`, on the `Match` object, which also keeps the best score with `PlayerPrefs`. A moment after the match is won or lost, time stops and the end screen shows the final score, the best score (or NEW BEST) and the time played, and offers **Retry** (plays `CityScene` again) and **Main menu**, chosen with the stick, the d-pad or the arrows and pressed with Cross or Enter. *Main menu* goes back to `MainMenu`, and stays greyed out if that scene is ever taken out of the Build Settings.

The match can be paused at any moment with Options (Start on other controllers) or Esc, the `Pause` action of the `Game` map in `PlaneControls`. Time and sound stop, the flight and camera controls are switched off so the buttons used on the menu do not move the plane, and the pause menu offers **Resume**, **Restart** and **Main menu**. Restart and Main menu throw the match away, so they ask first ("Restart the mission?") in the same box, with **No** selected: No, Circle, Esc or Options go back to the pause menu on the same button, and only **Yes** restarts or leaves. Pressing Pause again also resumes. When Resume is picked with Cross or Space, which also drop flares and fire the gun, the plane only gets its controls back once the button is let go. The pause screen also shows the mission status: time flown, enemies left, lives, score and the seed of the city. The match pauses on its own when the game window loses focus (an Alt+Tab, say), which the player can turn off in the Options (a scene can also turn it off with **Pause On Focus Loss** on `MatchManager`). The pause cannot be opened on top of the end screen. `MatchManager` owns the pause (`Pause`, `Resume`, `IsPaused` and the `Paused` and `Resumed` events) and `PauseMenu` only reads the button and shows the screen.

The three menus share `MenuNavigator`, a plain C# class (not a component) that owns the navigate and submit actions and the selected button. It keeps its own selection instead of UI Toolkit's focus, so the stick, the d-pad, the arrows and the mouse move the same highlight, and it runs on unscaled time so it also works on the frozen pause and end screens. A new menu only adds its buttons with `Add` and calls `Open` and `Tick`. The Controls screen, also in the pause menu, is one template (`ControlsPanel.uxml`) placed in both menus with an `Instance`, driven by `ControlsPanel`, another plain class with its own `MenuNavigator`. While it is open the menu stops reading the buttons, and Back, Circle or Esc return to it. Each row of its table is named after an action (`action-FireGun`, say) and `ControlsPanel` fills in the keys from the bindings of `PlaneControls`, naming the controller's buttons as on a PlayStation pad, so the table follows any change of the controls. Some rows show only with the easy controls and some only without them. The text in the template is only a fallback for a menu with no actions asset.

The Options screen, in both menus too, is built the same way (`OptionsPanel.uxml` and `OptionsPanel`). It has the difficulty (Easy, Normal or Hard, see [Difficulty](#difficulty)), the graphics quality, the master volume, from 0 to 100 % in steps of 10, controller vibration (rumble and adaptive triggers, while the lightbar stays), [easy controls](#easy-controls), invert pitch, pause when the window loses focus and [VR headset](#vr-headsets). Up and down move between them, left and right change the selected one (through the optional `adjust` callback of `MenuNavigator.Add`), and Cross, Enter or a click change it too. The values live in `GameSettings`, a static class in its own `Settings` module with nothing under it, so the input, the controller feedback and the match read it without depending on the UI. It keeps them in `PlayerPrefs` between sessions, applies each change at once (also in a paused match), except the difficulty and the VR headset, which a match reads when it starts, and sets the saved volume on the `AudioListener` before the first scene loads. The graphics quality is Low, Medium or High, and starts at High. `GraphicsDetail` applies it to the render pipeline: the lower levels draw fewer pixels, smooth fewer edges and keep the shadows closer to the camera. The HUD stays sharp, and every level shows the same planes, clouds and buildings, so it gives no advantage online.

### Playing online

**Play online**, on the main menu, creates a game or joins one, and asks for a nickname, which is remembered. **Create game** gives a six-character code to share with friends, and **Join game** asks for it. Code and nickname can be typed, pasted with Ctrl+V, or chosen with the controller, up and down for the letter and left and right for the place.

Everyone then waits in the same lobby, which lists the players as they come in, up to 8. The host picks the **Mode**, and with at least two players presses **Start game** when they want. Each computer builds the city and waits for the slowest one (20 seconds at most), and after a countdown of three all the planes start flying at the same moment, each from a different side of the city and towards the middle. Whoever joins after that goes straight in: the code stays at the bottom of the screen. When someone joins, leaves or goes down the HUD says so, and when the host leaves in the middle of it, the game is over and everyone goes back to the menu, which tells them why.

| Mode | Sides | AI pilots |
| --- | --- | --- |
| Free for all | everyone against everyone | they fill the game up to six planes |
| Players vs AI | all the players against the AI | two more than there are players, up to eight |
| Team battle | two teams: each player picks theirs in the lobby | they fill both teams up to three planes, or up to the size of the bigger one |

In a team battle the lobby shows both teams, and **Your team** changes to the other one until the game starts. Everyone comes in on the smaller team, and friends can all be on the same one, against the AI. Whoever joins a game that has started goes to the smaller team.

Every player has three lives and every AI two. The list at the top right shows how many planes each pilot has shot down and the lives they have left, with the other side in orange. A player with no lives left watches someone who still flies, an ally if there is one. The game is over when only one side is left or no player is. The end screen says who has won, and stays there even if the host leaves. There is no rematch yet: to play again the host creates another game.

Everyone has the same gun, missiles, flares, lock and warnings as when playing alone. The AI pilots, in blue and called AI something, fight as well as the [difficulty](#difficulty) the host has chosen lets them. In the free for all and the teams, when a player joins, the next AI to go down does not come back, and when one leaves, another AI takes their place, unless the player had no lives left. Against the AI they are all there from the start. While there are lives left, the plane comes back a few seconds after going down, protected for a moment. Whoever goes down within five seconds of being hit has been shot down by whoever hit them, even if a building finishes the job. Each of the other planes carries a tag with the player's nickname and distance, and shows on the minimap. The menu (Options or Esc) does not stop time, because the others keep flying (and shooting), and has no Restart. The buildings that fall do so for everyone, and whoever joins later finds them already gone. The planes of two players do not collide with each other yet.

One of the players is the host and their computer runs the game, so there is no server to rent. Everyone connects through Unity Relay, so nobody has to open ports on their router. How it works:

- **The same world without sending it.** The host picks one seed and sends that number. `MatchWorld` holds it, and `CityGenerator`, `CloudField` and `TimeOfDay` build the same city, sky and time of day from it on each computer. When there is no seed there, each picks its own, as when playing alone.
- **Each player flies their own plane.** The controls answer at once however far the host is. `OnlinePlane`, one per player, sends the plane's `PlaneState` 25 times a second: place, speed, acceleration, turn rate, controls, health and whether the gun is firing. A lost one is never sent again, because the next is newer.
- **The others are drawn where they are now, not where they were.** At 300 m/s, 100 ms of delay is 30 m. `OnlineClock` keeps a time shared by all, so whoever receives a state knows how old it is, and `RemoteMotion` carries it on from there (dead reckoning). When the guess was a bit off, the difference fades out instead of being a jump.
- **They are normal planes.** `RemotePlane` is a variant of `PlayerPlane` without the pilot and the cockpit. Its `RemoteFlightModel` moves the body at the speed the plane really has, so the engine sound, the Doppler effect, the afterburner, the control surfaces, the vapour trails and the smoke of a damaged plane work without knowing about the network.
- **Whoever fires decides, whoever is hit takes the damage.** A player aims at what they see, so their computer decides whether a round or a missile hits. `OnlineDamage` sends the hit to the computer of the plane's pilot, the only one that takes the health away and says when the plane goes down, so everyone sees the same end. The host counts each player's kills and losses.
- **The host flies the AIs.** `OnlineBots` adds the same `AgentPlane` that flies the enemies when playing alone, with an `OnlinePlane` of its own (the `OnlineBot` prefab). Everything above works for it as for a player, so the other computers run no neural network and do not know who is flying. The number of planes is set on the `Online` object of `CityScene`.
- **The host is the referee.** `OnlineRules` holds the mode and decides the result, so it is the same for everyone. Players ask the host to change their team, and `OnlinePlane` holds it. The lives are not sent, as they come from the losses the host already counts. The sides are the same `Team` as when playing alone. `OnlineSpectator` takes what is left of the plane of a player with no lives along with the plane they watch, so the cameras need no change.
- **The same buildings fall.** As the city is the same on every computer, a building is just its place in the list. `OnlineCity` sends the damage of everyone's weapons to the host, which adds it up and keeps the list of the buildings that are down, with the impact that did it, so two players can bring one down between them. A plane, or its wreck, only brings buildings down on the computer where it is flown, which tells the host. The debris is not sent: each computer throws its own.
- **Everyone sees every shot.** The other planes fire harmless rounds while their pilot holds the trigger. `OnlineWeapons` announces each missile and flare once, and the others put a copy in the air, moved forward by the delay, which flies by itself after the same plane. The copy decides nothing: the real missile says when a flare fools it and where it explodes. The lock is not even sent: each computer works out who the other planes are aiming at, so the missile warning just works.
- **Everyone starts at the same moment.** `OnlineMatch` holds what the players share. The host presses start and it sends the seed; each computer says when its city is built, and then the host sets the shared time at which the planes start flying. Until then `MatchManager` holds the match with time stopped (`WaitToStart` and `Begin`).
- **The city does not know either.** `OnlineArena`, on the `Online` object of `CityScene`, gets the scene ready before anything else starts: it turns off the enemies, the score and the setup of the [game modes](#game-modes), puts the plane on its side of the city, and tells `MatchManager` that the match is shared. Playing alone it does nothing.

To play over the internet the project has to be linked to a Unity Cloud project, once: **Edit → Project Settings → Services**. The link is stored in `ProjectSettings.asset`, so only one of us has to do it. To test on one computer, without internet or Unity Cloud, set **Connection** to **This Computer** on the `OnlineSession` prefab (do not commit it) and add a second editor in **Window → Play Mode → Scenarios**. One creates a game and the other joins with any code.

### The cockpit view

Triangle (or V) switches between the chase camera and the cockpit. The cockpit is framed like a fighter's: the edge of the glare shield is 15 degrees below the line of sight and the instruments sit under it in the lower third of the view, so the pilot sees mostly sky, with the glass of the head-up display on top of the glare shield. `PlaneCockpit` builds it from primitives (`CockpitModel`) and draws the instruments with UI Toolkit into one texture (`InstrumentPanel`), at twice its layout size and with mipmaps so the small labels stay sharp.

![The cockpit view over the city](Docs/cockpit-view.png)

#### The head-up display

The HUD works like a fighter's: its symbols are focused at infinity and seen only through the glass on the glare shield. Each symbol lies on what it marks, whichever way the pilot's head moves. It shows:

- the gun cross straight ahead of the nose;
- the flight path marker where the plane is really going, below the nose by the angle of attack and to the side in a skid;
- the pitch ladder, a rung every 5 degrees, solid above the horizon and dashed below it, turning with the roll;
- the speed (km/h) and altitude (m) in boxes, with the g, Mach number and angle of attack under the speed and the throttle under the altitude;
- the heading tape, and the missiles, flares and gun state;
- the most urgent warning (MISSILE, LOCKED, LOCK, STALL or OVERHEAT);
- a box on the plane being locked. The box closes in while the lock builds, has a diamond once locked and shows the range in km under it. When that plane is off the glass, a line from the gun cross points to it, with how many degrees away it is.

![The head-up display in level flight, with the target box on an enemy 1.4 km away, and pulling 4 g in a climbing turn](Docs/cockpit-hud.png)

`HudSymbology` draws the symbols with UI Toolkit into a texture. The texture is a window of the sky 22 degrees around the nose, so a direction a degrees right of and b degrees above the nose lands at (tan a, tan b). `HeadUpDisplay` puts that texture on a quad 1 km ahead of the plane, in the plane's own axes. The `HudProjection` shader keeps only the pixels whose line from the eye crosses the glass. The glass is given in the same axes as the quad, so it never has to be updated. The shader works for each eye on its own, so the display is ready for VR as it is. In the cockpit view the screen HUD keeps only what a pilot would not see on the glass: health, lives, enemies and score.

`CockpitHead` moves the pilot's head, which the cockpit camera follows:

- **Look around.** The right stick (or the arrow keys) turns the head up to 160 degrees to each side, far enough to check the six over the shoulder, and it comes back to the front when released. With the easy controls off, holding the right mouse button and moving the mouse does the same.
- **Padlock.** R3 (or C) keeps the eyes on the plane the target lock is on, wherever it flies, until it is pressed again or the target is gone.
- **The head feels the flight.** The acceleration the pilot feels pushes the head: it sinks when pulling g, slides sideways in a skid and goes back when the engine pushes. It lags behind a quick roll, and it shakes with the buffet near the stall (the same rule as the controller's rumble) and with every gun round.

`GForceVision` shows what high g does to the pilot's eyes, in the cockpit only. Above 6 g the blood slowly drains from the head: the colours fade, the view closes into a tunnel and then goes black. Held at 9 g, the view greys out after about 3 seconds, is a tunnel at 5 and black at 8. Below −1.5 g the view turns red instead (redout). Both clear in about 3 seconds once the g goes away. It is a URP post-processing volume (vignette and colour adjustments) that the script makes and drives.

![Holding 9 g: the view greys out, closes into a tunnel and then blacks out](Docs/cockpit-g-effects.png)

### VR headsets

Tried only with OpenXR's simulated headset, never with a real one. With **VR headset** on in the Options, the main menu looks for a headset. If there is one, it goes on right there and stays on for the matches, so the player can start a mission, pause it, finish it and go back to the menu without taking it off. In a match they sit in the cockpit, look around with their own head and fly with the controller or the keyboard as always. If there is none, the game goes on on the monitor and the Options say that none was found.

The game talks to OpenXR and not to one brand, so the same Windows build is meant for any headset connected to a PC with an OpenXR runtime (the Meta Quest Link app or SteamVR, for example), which has to be the active one on that PC. Headsets that run the game on their own need an Android build, which does not exist yet.

`VrHeadset` starts and stops the headset by hand, only when the option is on. `VrCockpit`, on the `PlayerCamera` prefab, puts the main camera inside two objects: Cinemachine moves the outer one, a rig that stays at the pilot's eyes, the headset moves the camera, and a seat between the two (`VrSeat`) is shifted so that the player starts in the pilot's place looking at the nose. R3 (or C) does that again at any moment, in the main menu too, where `VrMenu` does the same without a plane. There is only the cockpit view, and the head does not sway or shake with the flight, because a view that moves on its own makes people sick.

What is drawn flat over a monitor cannot be seen in a headset, so `VrScreen` puts it in the world. All the menus and the HUD share one panel: it is drawn on a texture, and the texture on a screen 70 degrees wide in front of the player, fixed to the plane and not to their head. The screens themselves do not change; a `headset` class on the panel lets the style sheets make the small letters bigger and move what the instruments would cover.

- **Flying**, the screen is 60 m away, so both eyes see the names of the other planes and the ring of the easy controls out where the planes are, and not double. The cockpit still covers it, but a building closer than that does not: the `HeadsetScreen` shader counts the screen as 5 m away when it compares depths.
- **Paused, and at the end**, it comes to 0.6 m, in front of the glass of the head-up display.
- **The marks** over the planes are measured from `HudView`: the main camera on a monitor, and with a headset an eye that sees just what the screen covers, because the player's head turns and the screen does not.

Still to come: the frame rate has not been measured in a headset, the menus are moved with the controller or the keyboard and not by pointing, and the motion controllers do nothing. A `VRPlaneInput` for them would write into the same `PlaneInput`.

### Playing in a browser

The game also runs as a web page, so it can be opened with a link. It is the same game, with the AI pilots and online play, and a player in a browser can share a match with players on Windows.

To build it, install the **Web Build Support** module of Unity `6000.6.7f1`, pick **Web** in **File → Build Profiles**, switch to it and build. The first build takes about 20 minutes and the next ones a few. The project already has the settings it needs:

- **Emscripten arguments**, `-lembind -sERROR_ON_UNDEFINED_SYMBOLS=0`. One of the packages ML-Agents brings with it, App UI, has a library that does not link without them. The game does not use that library.
- **Decompression fallback**, on, so the page works on any web server, also on those that cannot be told how the files are compressed.
- **Template**, `FlightSimulator`, our own page: the game fills the window, and on a phone it says that it needs a computer before downloading anything. While it loads it shows the main keys, and tells anyone new to flying about the [easy controls](#easy-controls).

A web page has to be opened from a web server, not from the folder. **Build And Run** starts one.

What changes in a browser, all of it behind `Browser.IsPage`:

- **Esc gives the mouse back**, whatever the game does. The mouse only flies the plane with the [easy controls](#easy-controls): then `PlayerPlaneInput` notices, and `MatchManager` pauses the match.
- **There is no VR headset option**, because VR goes through OpenXR, which is only in the Windows version.
- **There is no Quit**, as a page is closed from the browser. No key of the game uses Ctrl either: with W it closes the tab.
- **It connects through web sockets**, the only way a page can. Relay joins them with the players that connect in the usual way.
- **The controller has no adaptive triggers, lightbar or rumble**, because the game talks to the DualSense in a way browsers do not allow.

### Game modes

**Mode**, under **Play** in the main menu, picks who fights whom. It is remembered, and each mode keeps its own best score for each difficulty.

| Mode | Planes | Who is an enemy |
| --- | --- | --- |
| Mission | the player, two trained pilots and five target drones | everyone, for the player; the pilots only go after the player |
| Team battle | the player and two AI wingmen against three AI pilots | the other team |
| Free for all | the player and five AI pilots | everyone |
| [Free flight](#free-flight) | only the player | nobody |

In every mode with enemies the player has three lives. In the mission the enemies have one. In the team battle and the free for all every AI pilot, wingmen included, has two: the first time it goes down it comes back where it started three seconds later, so the battles last longer. The enemies on the HUD count every life, so three rivals are `6/6`, and each time the player brings one down gives points. The match is won when every enemy is down for good, whoever did it, and lost when the player's lives run out, even with wingmen still flying. Only the player's own kills give points.

- **Teams.** `Team` puts a number on a plane, and planes with the same number are allies: bullets and missiles do not hurt them and the target lock skips them. Crashing into one still hurts. In the mission the trained pilots and the drones are one team, so the pilots do not shoot down the drones that cross in front of them. A plane with no `Team`, as the player in the mission and the planes in training, has no allies.
- **Choosing a target.** The brain knows how to fight one plane at a time, so it did not need more training: `TargetPicker` gives it one. It takes the closest rival, prefers one that is aiming at it, and avoids one that an ally is already after. It looks again every second and as soon as the target goes down, and changes only to a clearly better one.
- **Setting up the scene.** `MatchSetup`, on the `Match` object of `CityScene`, runs before anything else starts. In the mission it only puts the enemies on the same team. In the modes with more pilots it takes the drones away, copies the pilots it needs and places them. In a free flight it takes everyone away. How many planes there are, how many lives the pilots have (**Pilot Lives**) and where they start are set there. The lives are the same `PlaneLives` the player has, as `PlayerLives`.
- **Telling them apart.** Wingmen carry a blue tag with their name and distance, in both views, and are blue on the minimap (`AlliesHud`, `MinimapHud`).

### Free flight

Nobody to fight and no weapons: the plane waits stopped on the runway next to the city, takes off, flies for as long as the player wants and comes back to land. It is also a calm first flight for anyone new, or for trying a VR headset. One line on the screen says what to do next. A crash takes the plane back to the start, as many times as it takes.

![The plane waiting on the runway, its landing gear, the runway next to the city and the gates that show the way down](Docs/free-flight.jpg)

- **The runway.** `Runway` is 1600 m long, in the fields to the south-east, and can be used both ways. It is always there, whatever the mode. `RunwayTexture` paints the asphalt and `RunwayLights` lights it. The four lamps to the left of the touchdown work as on a real runway: two red and two white is the right height, more red is too low and more white too high.
- **The landing gear.** `LandingGear` is added to the plane only in this mode, so the planes that fight fly as before. It goes up and down with the button of the flares, rolls without sliding sideways, steers with the rudder or the stick and brakes with the same button as the air brake. With the gear up, the plane lands on its belly and goes back to the start.
- **The way down.** `LandingApproach` has the maths: a path of 3.5 degrees that the plane leaves over the last metres to level off. In the air it is drawn as gates to fly through, and a mark on the screen shows where it starts.
- **The mark.** When the plane stops, `LandingJudge` gives the landing up to 100 points: 40 for how softly it touched down, 30 for how close to the middle and 30 for how close to the marks. The best one is kept.
- **With the easy controls** the gear moves on its own, and the plane lands by itself when it flies towards the runway on the way down and the player lets go. Moving the stick or the mouse, or asking for more speed, takes it back.

### Difficulty

The difficulty picks how good the AI pilots are, wingmen included. They do not cheat at any level: there are no extra lives or damage, the same planes and weapons fly by the same physics. Each level is the same network taken from a different point of its training, an ONNX model in `Assets/_Project/ML` that `EnemyBrains`, on the `Match` object of `CityScene`, gives every agent when the match starts:

| Level | Brain | Training it had |
| --- | --- | --- |
| Easy | `PlaneAgent-Easy.onnx` | the end of `aero-4` (5 M steps): it flies well and has fought drones, but never another pilot |
| Normal | `PlaneAgent-Normal.onnx` | `duel-2` at 1.5 M steps, halfway through the self-play duels |
| Hard | `PlaneAgent.onnx` | the end of `duel-2` (2.5 M steps), the same brain as before there were levels |

To pick them, the checkpoints of both runs were flown in `CityScene` against a scripted player that turns hard at full throttle and reverses its turn every 3 to 8 seconds, in 3-minute fights:

| Level | Fights | Player's lives taken (of 3) | Player out of lives | Enemy crashes |
| --- | --- | --- | --- | --- |
| Easy | 7 | 0.7 per fight | never | 0 |
| Normal | 7 | 1.9 per fight | 2 times, in about 2:40 | 2 |
| Hard | 7 | 2.7 per fight | 6 times, in about 2:00 | 2 |

Earlier snapshots of `duel-2` (0.25 M and 0.75 M steps) did no better than Easy, which matches the ELO rating, flat for the first 0.4 M steps. A player who flies straight loses at every level, in about 90 seconds, so the levels only show once the player fights back.

The pause and end screens show the level of the match, and each level keeps its own best score, so a score on Easy never stands as the record for Hard. Normal keeps the best score from before there were levels. Changing the level from the pause menu counts from the next mission, and the Options screen says so next to it.

## Training the AI

The enemy planes are ML-Agents agents. Training runs in Python and talks to the Unity editor while it plays the training scene.

### Set up the environment (once per machine)

`com.unity.ml-agents` 4.2.0 works with the `mlagents` 1.1.0 Python package, which needs **Python 3.10** (3.10.1 to 3.10.12) and **PyTorch 2.1.1 to 2.8.0**. The environment lives in `.venv` at the repository root, which Git ignores.

With Conda (Anaconda or Miniconda), from the repository root:

```bash
conda create -p ./.venv python=3.10.12 -y
```

```bash
./.venv/python.exe -m pip install "torch>=2.1.1,<=2.8.0" --index-url https://download.pytorch.org/whl/cpu
```

```bash
./.venv/python.exe -m pip install -r requirements.txt
```

PyTorch is installed first, from the CPU index, so pip does not pick a newer version that breaks the model export. With an NVIDIA GPU, use `https://download.pytorch.org/whl/cu121` instead to train faster. Without Conda, a Python 3.10 `venv` works the same way (`py -3.10 -m venv .venv`, then the same two `pip install` lines with `.venv/Scripts/python.exe`).

### Run a training

1. From the repository root, start the trainer with a trainer configuration from `Training/` and a name for the run:

   ```bash
   ./.venv/Scripts/mlagents-learn.exe Training/PlaneAgent.yaml --run-id=first-try
   ```

2. When it prints that it is waiting for the editor, open `Assets/_Project/Scenes/TrainingScene` and press **Play**.
3. Stop with `Ctrl + C` in the terminal; the trained model is saved as `results/<run-id>/PlaneAgent.onnx`. Add `--resume` to continue a run or `--force` to overwrite it.

The project has **Run In Background** on (Player settings), so training keeps its speed while another window has the focus. If the editor stops answering for longer than the trainer waits, the trainer saves the model and stops; start it again with `--resume`. Use `--timeout-wait 600` to give the editor more time when pressing Play. The editor still draws every frame while it trains: with the screen locked, `duel-1` ran about three times faster.

### The training scene

`TrainingScene` holds only a sun, an overview camera and a `TrainingGrid`, which copies the `TrainingArena` prefab into four arenas 8 km apart when the scene plays, so four agents train at once. Each arena builds its own ground, a few blocks to avoid and a circuit for the drones.

Every episode the arena spawns a fresh `AgentPlane` and the lesson's opponents at random places and headings, and points the agent at the closest living opponent. The episode ends when the agent crashes or is shot down, leaves the arena (too far or above the ceiling), brings every opponent down, or after 2 minutes (sent to ML-Agents as interrupted, not as a failure). Then the planes, missiles and flares of that arena are removed and the next episode starts.

The lesson is read from the trainer's environment parameters at the start of every episode, so a curriculum can change it while training runs:

| Parameter | Values | Default without a trainer |
|---|---|---|
| `opponent_type` | 0 nobody, 1 target drones, 2 armed enemy drones, 3 a rival agent (a duel, for self-play) | 1 |
| `opponent_count` | how many opponents | 1 |
| `arena_size` | scale of the bounds and the circuit (1 = 3 km square, up to 1.5) | 1 |

`TrainingArena` raises `EpisodeStarted` and `EpisodeEnding` (with why it ended), which the rewards hook into.

### Self-play duels

Drones only fly a circuit, so an agent that beats them has not met anyone who fights back as well as it does. In a duel (`opponent_type` 3) the opponent is a second `AgentPlane` with the same brain on the other team: each is the other's target, and the episode ends for both as soon as either is shot down, crashes or leaves the arena. The one still flying has won.

`Training/PlaneAgentSelfPlay.yaml` runs only duels. ML-Agents trains one team while the other flies a frozen copy of the brain, picked from the last ten snapshots (half the time the latest one), and swaps the roles every 200,000 steps. Beating older copies of itself keeps the agent from learning a trick that only works against one opponent. Every finished duel updates an **ELO rating**, as in chess: a duel cut short by the 2-minute limit does not count.

Duels need a brain that already flies and shoots, so they start from a curriculum run:

```bash
./.venv/Scripts/mlagents-learn.exe Training/PlaneAgent.yaml --run-id=aero-4
```

```bash
./.venv/Scripts/mlagents-learn.exe Training/PlaneAgentSelfPlay.yaml --run-id=duel-2 --initialize-from=aero-4
```

Press **Play** in `TrainingScene` after each one. TensorBoard shows the rating under *Self-play/ELO*; the run can be stopped once it stops rising.

### Follow the training

```bash
./.venv/Scripts/tensorboard.exe --logdir results
```

Then open http://localhost:6006 to see the reward and loss curves of every run. `results/` is ignored by Git; models that are kept are copied into the project.

### The trained enemy

![Learning curves of the enemy pilots: the curriculum against drones and the ELO rating of the self-play duels](Docs/ai-training.png)

`Assets/_Project/ML/PlaneAgent.onnx` is the brain of the enemy pilots on Hard; Easy and Normal fly earlier snapshots of the same training (see [Difficulty](#difficulty)). It was trained in two runs on the fighter's aerodynamic model, with four arenas training at once:

1. **`aero-4`, 5 million steps of the curriculum** in `Training/PlaneAgent.yaml`. The agent learned to stay in the air in 0.77 M steps, chased and shot down one drone by 2.2 M, two by 2.5 M, and spent the rest of the run fighting two armed drones that fire back, at a mean reward of about 2.
2. **`duel-2`, 2.5 million steps of self-play duels**, started from `aero-4`. The rating stays at 1200 for the first 0.4 M steps, while the agent meets for the first time an opponent as good as itself, and then climbs steadily to about 1,400. The run was stopped there and the game uses its last snapshot.

The first brains (`aero-1` and `duel-1`) learned to fly slowly with the nose held up at the angle-of-attack limit. That kept them in the air in the arena, but in the city, where the ground is closer, they sank into it. Three changes to the training fixed that:

- **Rewards.** Flying slower than the combat speed of 100 m/s costs reward, as does flying below 100 m. A fighter without speed cannot turn or climb, so it loses the fight.
- **Observations** (45 values). The agent sees which way the centre of its area is and how far, so the edge of the arena is no longer a wall it runs into without seeing it. Nine rays of 800 m (ahead, above, below, to both sides and along the velocity) tell it how far the nearest obstacle is.
- **The arena.** Its blocks are now as tall as the city's skyscrapers (up to 280 m), and the drones fly above them.

In `CityScene`, with the player not touching the controls, `duel-1` lost both enemies to the ground in under 40 seconds, at about 55 m/s. In ten fights of up to 2 minutes, the two enemies of `duel-2` never crashed, flew at about 100 m/s, and took the player's three lives in every fight, in about 90 seconds. In the training arena against target drones, `duel-2` shot them down in 50 of 68 episodes and crashed in 2; `duel-1` crashed in 39 of 44.

The `AgentPlane` prefab uses the model whenever no trainer is connected, so pressing Play in `TrainingScene` on its own shows the trained agents. In `CityScene` the enemies are two of these agents, `EnemyAgent 1` and `EnemyAgent 2`: `AgentPlane`s set to *Inference Only* that target the player. They replace the scripted `EnemyDrone`s, which are still used as opponents in the training arena.

## Automated tests

The flight physics and the rules of the match are checked by tests made with Unity's Test Framework, so a change that breaks them is found before it reaches `develop`:

| Tests | What they check |
|---|---|
| `AerodynamicsTests`, `PlaneInputTests` | air density, lift, stall, drag, the g the stick asks for and the limits of the controls |
| `FlightTests` | the real fighter flies straight and level, climbs, turns, speeds up, brakes, stalls and recovers, and never goes past its g and angle-of-attack limits; the drones' simple model flies and stalls too |
| `CombatTests`, `DamageTests` | health, teams, the gun, target lock, missiles and the reload of the stock |
| `MatchTests` | victory and game over, lives and respawn, the pause, matches shared online, the score and the best score of each difficulty |
| `LandingTests`, `FreeFlightTests` | the way down to the runway and the mark of a landing; a whole free flight: taking off, steering, braking, landing with the easy controls from both sides, on its belly, and crashing |
| `OnlineTests` | how the plane of another player is drawn from late or lost states, and what travels in each one |
| `SettingsTests`, `SavedSettingsTests` | the options, the nicknames and the seed of the world |
| `SceneTests` | the main menu and the mission open without errors, the same seed builds the same city, and only the buildings the player brings down give points |

To run them, open *Window > General > Test Runner* and press *Run All* in the *EditMode* and *PlayMode* tabs. With the project closed in the editor they also run from a terminal (here in PowerShell):

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe" -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults results.xml -logFile tests.log | Out-Null
```

The Play Mode tests move the game clock one physics step per frame, so they always see the same flight, however fast the computer is. They change the options and the best scores, and put back the ones of the player after each test.

The tests can use the game's code because it has its own assembly, `FlightSimulator` (`Assets/_Project/Scripts/FlightSimulator.asmdef`). A script that uses a new package has to add the package's assembly to its references. What the tests do not cover, and still has to be tried by hand, is how the game looks and sounds, the controllers, the VR headsets and a real match over the internet.

## Branching workflow

- `main` is the stable, deliverable version. No direct commits, it only receives Pull Requests from `develop`.
- `develop` is the integration branch where finished tasks are merged.
- `feature/<task>` branches off `develop` for each task (for example `feature/flight-model`) and goes back into `develop` through a Pull Request.
- `fix/<bug>` for bug fixes.

```bash
git checkout develop
git pull
git checkout -b feature/flight-model
# ...commits...
git push -u origin feature/flight-model
# open a PR feature/flight-model -> develop on GitHub
```

To avoid scene merge conflicts, each person works in their own scene or in prefabs, and shared scenes are only edited in coordination.

### Pull Requests and reviews

- Every change reaches `develop` and `main` through a Pull Request, never with a direct push.
- **Nobody merges their own Pull Request.** The other team member reviews it, tests it in the editor and approves it before merging.
- A Pull Request marked as draft is not reviewed or merged until it is marked as ready for review.
- Each Pull Request links its issue (`Closes #n`, or `Refs #n` if it only covers part of it) and has the milestone and a label.

GitHub protects `develop` and `main`: a Pull Request needs one approval before it can be merged. The rest of these rules are an agreement within the team.

## Roadmap

1. Flight model and PlayStation controller support
2. Procedural destructible city
3. Combat (machine gun and missiles)
4. Enemy AI with ML-Agents trained through a curriculum
5. Full game loop (main menu, lives and respawn, end screens, pause and score)
6. Online play, against the AI together or against each other (free for all, teams and players against the AI; a rematch is missing)
7. VR headset support, for every kind of headset (started: the cockpit view, the menus and the HUD, through OpenXR)

## License

The code is released under the [MIT License](LICENSE).
