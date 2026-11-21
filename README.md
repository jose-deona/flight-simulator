# Flight Simulator

Final project for Programming Paradigms and Techniques (ICAI). An aerial combat simulator built in Unity over a city generated from building templates, where crashing into a building destroys it and enemy planes are controlled by agents trained with ML-Agents.

## Requirements

- Unity 6 (`6000.6.7f1`)
- Git and Git LFS (run `git lfs install` once per machine)
- To train the AI, Python 3.10 with `mlagents` in a `.venv` at the repository root

## Packages

Installed through the Unity Package Manager and listed in `Packages/manifest.json`, so Unity downloads them automatically when the project is opened.

| Package | Version | Used for |
|---|---|---|
| Input System (`com.unity.inputsystem`) | 1.20.1 | Keyboard and PlayStation controller input |
| Cinemachine (`com.unity.cinemachine`) | 6.6.0 | Chase and cockpit cameras |
| ML-Agents (`com.unity.ml-agents`) | 4.2.0 | Training and running the enemy AI |
| Universal RP (`com.unity.render-pipelines.universal`) | 17.6.0 | Rendering pipeline |

Active Input Handling is set to the new Input System in Project Settings → Player.

## Project structure

```
Assets/
  _Project/
    Scripts/
      Flight/    flight model and player controls
      Cameras/   Cinemachine camera helpers (chase, look-around, cockpit view) and the minimap camera
      Cockpit/   3D cockpit and its instruments
      City/      city generator and destructible buildings
      Combat/    health, weapons, missiles and flares
      AI/        scripted pilots (target drones) and ML-Agents agents
      UI/        HUD (flight data, combat, minimap) and menus
    Scenes/
    Prefabs/            PlayerPlane, TargetDrone, PlayerCamera (main camera + Cinemachine chase camera) and HUD
    Materials/
    Models/
    Audio/
    Input/              Input System actions
    UI/                 HUD layout (UXML), style (USS) and panel settings
    ScriptableObjects/  building templates and plane stats
    Settings/           URP pipeline asset, renderer and global volume profile
  ThirdParty/   external assets
Training/       ML-Agents YAML configs
Docs/           UML diagrams and documentation
```

All of our own code and assets live inside `Assets/_Project`, kept apart from packages and downloaded content.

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

GitHub does not enforce branch protection on this private repository, so these rules are an agreement within the team.

## Roadmap

1. Flight model and PlayStation controller support
2. Procedural destructible city
3. Combat (machine gun and missiles)
4. Enemy AI with ML-Agents trained through a curriculum
5. Full game loop
