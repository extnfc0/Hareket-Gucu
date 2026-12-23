# Hareket Gücü

A webcam-controlled exergame prototype built in Unity, where real-time human pose
estimation turns upper-body rehabilitation movements into the input for a 3D endless
runner. Developed as the final project for the **FET310 — Game Design and Programming**
course at **Istanbul Topkapi University**.

![Unity](https://img.shields.io/badge/Unity-6000.4.10f1-black?logo=unity)
![URP](https://img.shields.io/badge/Render%20Pipeline-URP%2017.4-blue)
![Sentis](https://img.shields.io/badge/Unity%20Sentis-2.2.0-orange)
![Platform](https://img.shields.io/badge/Platform-Windows-lightgrey)
![Language](https://img.shields.io/badge/UI%20Language-Turkish-red)
![Status](https://img.shields.io/badge/Status-Prototype-yellow)

---

## Table of Contents

- [Project Overview](#project-overview)
- [Motivation and Problem Statement](#motivation-and-problem-statement)
- [Key Features](#key-features)
- [Technologies Used](#technologies-used)
- [System Architecture](#system-architecture)
- [Motion Detection Pipeline](#motion-detection-pipeline)
- [Calibration System](#calibration-system)
- [Game Modes](#game-modes)
- [Exercise and Repetition Tracking](#exercise-and-repetition-tracking)
- [Project Structure](#project-structure)
- [Installation and Setup](#installation-and-setup)
- [How to Play](#how-to-play)
- [Technical Challenges and Solutions](#technical-challenges-and-solutions)
- [Known Limitations](#known-limitations)
- [Future Improvements](#future-improvements)
- [Author](#author)

---

## Project Overview

**Hareket Gücü** ("Power of Movement") is a Turkish-language 3D exergame in which
the player steers a runner character left and right using their own body — arm
raises or torso leaning, picked up by a standard webcam — instead of a keyboard or
gamepad. Coins flow toward the player along a looping road; collecting them is the
direct, visible result of performing an exercise rep.

The game is **not** a medical device or a physiotherapy replacement. It is a working
prototype demonstrating that repetitive rehabilitation-style exercises can be
reframed as engaging gameplay, with a measurement-driven, personalized difficulty
curve instead of a one-size-fits-all threshold.

A full keyboard fallback (`A` / `D` / `W` / `Space`) is always available, so the game
is playable without a camera for quick testing or in unsuitable environments.

## Motivation and Problem Statement

Physical rehabilitation exercises are repetitive and often perceived as tedious,
which hurts patient adherence and motivation. This project explores whether game
design — immediate positive feedback, a penalty-free failure state, and a
progression system tied to actual range of motion (ROM) — can make those same
movements more engaging, without changing what the movement itself is.

Two design decisions follow directly from that goal:

- **Personal calibration instead of a fixed threshold.** A user who can raise an
  arm to only 30° gets exactly as much full-strength input as a user who can
  raise it to 90°. The threshold is derived from the user's own measured ROM, not
  a hardcoded angle.
- **No punishment for missing.** A missed coin produces no negative feedback —
  only misses are silently counted for the session report. Feedback on screen is
  always a positive phrase ("Harika!", "Devam et!", ...), consistent with
  rehabilitation psychology that favors encouragement over correction.

## Key Features

- **Real-time pose-driven control** using a MoveNet pose-estimation model running
  entirely on-device via Unity Sentis (no cloud inference, no external API calls).
- **Personal ROM calibration** that measures each user's own rest position and
  peak range for shoulder abduction and lateral trunk lean, and derives a
  relative 0–1 input mapping from it.
- **Three exercise modes** — Shoulder/Arm, Body Lean, and Mixed — selectable from
  the main menu, each mapped to a different real physiotherapy movement.
- **Keyboard fallback** behind the same input interface, so the whole game loop
  (menu → calibration → gameplay → report) works identically without a webcam.
- **Session data logging** to a timestamped JSON file (`persistentDataPath`) for
  every play session, capturing sampled input, score, and mode — infrastructure
  for future progress tracking.
- **Procedural low-poly character and environment** (runner model, scrolling
  road/trees/mountains/clouds) built entirely from Unity primitives and code —
  no imported 3D character assets.
- **Accessibility-first trigger logic**: a user who cannot clear the nominal
  calibration threshold still auto-completes calibration after a timeout rather
  than being stuck on a step forever.

## Technologies Used

| Category | Technology |
|---|---|
| Engine | Unity 6000.4.10f1 |
| Render pipeline | Universal Render Pipeline (URP) 17.4.0 |
| ML inference | Unity Sentis (`com.unity.ai.inference`) 2.2.0, running a MoveNet Lightning pose-estimation model (ONNX) |
| Input | Unity Input System 1.19.0 (legacy input handler active for webcam/keyboard reads) |
| UI | Unity UGUI + TextMesh Pro |
| Navigation | `com.unity.ai.navigation` (declared dependency; not currently used by gameplay code) |
| Language | C# (Unity scripting), Turkish UI copy |
| Tooling | Unity MCP (`com.ivanmurzak.unity.mcp`) — an AI-assisted editor tooling plugin used during development |

No external REST APIs, backend services, or cloud ML endpoints are used at runtime —
the pose model runs locally through Sentis.

## System Architecture

The active gameplay loop is built around a small set of single-responsibility
components communicating through one interface (`IPoseInputProvider`) and one
shared static data holder (`SessionData`):

```mermaid
flowchart TD
    subgraph Input Layer
        Webcam["WebcamInputSource<br/>(camera + MoveNet)"]
        Keyboard["MockPoseInputProvider<br/>(A/D/W/Space fallback)"]
    end

    IFace(["IPoseInputProvider.GetFrame()<br/>→ PoseFrameData"])
    Webcam --> IFace
    Keyboard --> IFace

    Interp["ExerciseInputInterpreter<br/>mode-aware deadzone + smoothing"]
    IFace --> Interp

    Controller["RealtimeRunnerController<br/>horizontal input → CharacterController"]
    Interp --> Controller

    Session["RunnerSessionManager<br/>countdown → run → report"]
    Spawner["CollectibleSpawner / Collectible"]
    Score["ScoreManager"]
    Logger["SessionDataLogger → JSON"]
    Report["SessionReportUI"]

    Session --> Spawner
    Spawner -- OnTriggerEnter --> Score
    Score -- OnScoreChanged --> Session
    Session --> Logger
    Session --> Report
    Controller -. HUD read .-> Session

    Data[("SessionData (static)<br/>calibration + session type")]
    Webcam -. reads .-> Data
    Session -. reads .-> Data
```

Two generations of gameplay code currently coexist in the project (see
[Known Limitations](#known-limitations)): the active analog runner
(`OyunRealtime` scene, shown above) and an earlier discrete lane-jump
prototype (`Oyun` scene, built on `InputRouter` / `PlayerController` /
`CourseManager`). The old scene was intentionally left untouched rather than
refactored, to avoid breaking its `GameObject.Find`-based wiring.

## Motion Detection Pipeline

Pose estimation runs identically in the calibration screen and in gameplay, so a
gesture learned during calibration behaves the same way in the game:

```mermaid
flowchart LR
    Cam["WebCamTexture<br/>320×240 @ 30fps"] --> Pix["GetPixels32()"]
    Pix --> Tensor["Resize to 192×192×3<br/>float tensor, Y-flipped"]
    Tensor --> Worker["Sentis Worker (CPU backend)<br/>MoveNet Lightning (Resources/moveNet.onnx)"]
    Worker -- "Schedule(N), read N+2 frames later" --> KP["17 keypoints (x, y, confidence)"]
    KP --> EMA["EMA smoothing (α = 0.70)<br/>+ dead-zone filtering"]
    EMA --> Angle["Arm angle: atan2(shoulder→wrist)<br/>Lean: shoulder-center − hip-center (x)"]
    Angle --> Frame["PoseFrameData<br/>(bodyLean, rightArm, leftArm, confidence) normalized -1..1 / 0..1"]
```

Design choices worth noting:

- **CPU backend, deferred readback.** Inference runs on the CPU backend and is
  scheduled every 2 frames; the result is read back 2 frames later instead of
  blocking the main thread the same frame. This was a deliberate fix for a
  frame freeze caused by synchronous readback, and avoids GPU contention with
  rendering on lower-end hardware.
- **Anatomical keypoint mapping.** `WebCamTexture` output is not mirrored, so
  the player's right arm corresponds to MoveNet's right-side keypoints
  (shoulder=6, elbow=8, wrist=10); the left arm to keypoints 5/7/9. This was a
  source of a left/right swap bug during development and is now explicitly
  documented in code.
- **Confidence gating.** Trunk lean is only computed when both shoulder and hip
  keypoints exceed a confidence threshold at the same time — otherwise a
  seated user whose hips are out of frame previously produced spurious ±0.3
  lean spikes.
- **Low-light warning.** Average frame brightness is sampled every inference
  step; if it stays below a threshold for 2 seconds, `ImageTooDark` is raised so
  the HUD can tell the user to improve lighting instead of silently failing to
  detect any pose.

## Calibration System

Before (or instead of, via a skip toggle) playing, the user performs a short
camera-guided calibration so the game learns their actual range of motion:

```mermaid
sequenceDiagram
    participant U as User
    participant UI as CalibrationGuideUI
    participant Det as CalibPoseDetector
    participant Mgr as KalibrasyonManager
    participant Data as SessionData

    UI->>Det: SetWatchStep(stepIndex)
    Det->>Det: measure baseline (0.8s) → rest signal
    U->>Det: performs movement
    Det->>Det: signal > rest + delta → Fire()
    Det->>UI: OnPoseRight / OnPoseLeft / OnLeanRight / OnLeanLeft
    UI->>Mgr: KaydetVeIlerle()
    Mgr->>Mgr: record 3s peak value
    Mgr->>Data: write CalibXMaxAngle / CalibXRestAngle
    Mgr->>UI: OnStepComplete → next step
    Note over Det,Mgr: After 10s with no trigger,<br/>auto-fires (accessibility fallback)
    Mgr->>UI: OnAllComplete → countdown → load gameplay scene
```

Each exercise mode only asks for the steps it actually needs
(Shoulder/Arm → right+left arm raise; Body Lean → lean right+left; Mixed → all
four). In gameplay, `WebcamInputSource` turns the recorded rest/peak pair into a
**relative** normalization — `input = (angle − rest) / ((max − rest) × 0.85)` —
rather than an absolute one, which is what allows a restricted range of motion to
still produce a full (1.0) input value. The 0.85 "reach fraction" exists so the
player does not have to hit their exact calibrated maximum every rep to register
a full input.

## Game Modes

| Mode | Body movement used | Real exercise basis |
|---|---|---|
| Omuz-Kol (Shoulder/Arm) | Right arm raise → steer right, left arm raise → steer left | Shoulder abduction |
| Gövde Denge (Body Lean) | Lean torso right/left | Lateral trunk flexion |
| Karma (Mixed) | Weighted blend of lean and arm-difference signal | Combination of the above |

A **"Kalibrasyonsuz Test"** (skip calibration) toggle is available on the session
screen for quick iteration/testing without going through the full calibration flow;
the game then falls back to a fixed, rehab-oriented default ROM.

## Exercise and Repetition Tracking

Scoring in the active `OyunRealtime` scene is continuous rather than rep-counted:
`CollectibleSpawner` spawns coins in one of three lanes at a fixed interval, each
coin scrolls toward the player, and `Collectible` reports to `ScoreManager` whether
it was collected (trigger overlap) or missed (passed behind the player). Every
session logs, every 0.2s, the raw pose signal, interpreted input, and player
position to a JSON file via `SessionDataLogger`, and ends with a text report
(mode, success rate, calibration status) shown by `SessionReportUI`.

The earlier `Oyun` scene used discrete repetition counting instead (15 obstacles
per session, cleared/missed per obstacle via `CourseManager`) — that mechanic
still exists in the codebase but is not part of the active game flow.

## Project Structure

```
Assets/
  Scripts/
    Core/       Session orchestration: RunnerSessionManager (active),
                SessionManager / GameBootstrapper (legacy scene)
    Input/      WebcamInputSource, MockPoseInputProvider, IPoseInputProvider,
                ExerciseInputInterpreter, CalibPoseDetector, KalibrasyonManager,
                KeyboardInputSource / InputRouter (legacy scene)
    Player/     RealtimeRunnerController, RunnerCharacterAnimator (procedural run cycle),
                PlayerController (legacy scene)
    Camera/     CameraFollow (legacy scene only)
    Gameplay/   CollectibleSpawner, Collectible, ScoreManager, RoadScroller,
                CourseManager / ObstacleController / EnvironmentBuilder (legacy scene)
    Gameplay/Visual/  Purely cosmetic: CollectibleSpinner, CollectPop, CloudDrift,
                SideFigureIdle/Variety, MountainApproach
    UI/         AnaMenuUI, CalibrationGuideUI, SessionReportUI, WebcamPreviewUI,
                WebcamZoneOverlay, HUDManager / RomBarUI / FeedbackManager /
                SeansTamamlandiUI (legacy scene)
    Data/       SessionData (calibration + mode statics), SessionType,
                ExerciseControlMode, PoseFrameData, SessionDataLogger, ObstacleType (legacy)
  Scenes/
    AnaMenu.unity           Main menu → session type → calibration
    OyunRealtime.unity       Active gameplay scene (analog runner)
    Oyun.unity               Legacy obstacle-course prototype (kept, not wired into the active flow)
    SeansTamamlandi.unity    Legacy results screen (paired with Oyun.unity)
  Resources/moveNet.onnx     MoveNet Lightning pose model (Sentis)
  Materials/Realtime/        Materials for the active gameplay scene
  Documentation/             Additional internal architecture notes
Assets/Editor/PlayFromMenu.cs  Forces Play Mode to always start from AnaMenu
```

## Installation and Setup

**Requirements:** Unity Hub with Editor version **6000.4.10f1** (Unity 6), a webcam
(optional — keyboard fallback is always available), Windows (developed and tested
on Windows 11; not verified on other platforms).

```bash
git clone <this-repository-url>
```

1. Open Unity Hub → **Add** → select the cloned folder.
2. Unity will prompt to install `6000.4.10f1` if it isn't already installed; let
   it resolve packages on first open (Sentis, URP, Input System, etc. are all
   declared in `Packages/manifest.json`).
3. Open `Assets/Scenes/AnaMenu.unity`.
4. Press **Play**. An editor utility (`PlayFromMenu`) forces Play Mode to always
   start from `AnaMenu` regardless of which scene is open in the editor; it can
   be toggled from the `RehabRunner` menu if you need to test another scene
   directly.
5. Grant webcam permission when prompted (or decline and use the keyboard
   fallback).

## How to Play

1. **Başla** → choose a session type: **Omuz-Kol**, **Gövde Denge**, or **Karma**.
2. Complete the short camera-guided calibration (or enable **Kalibrasyonsuz Test**
   to skip it and use default thresholds).
3. In-game, raise the correct arm / lean your torso (or press `A`/`D`/`W`/`Space`)
   to steer the runner left or right and collect gold coins flowing toward you.
4. After the session timer ends, review the report screen, then **Tekrar Oyna**
   (replay with the same calibration) or **Ana Menüye Dön** (back to the menu).

## Technical Challenges and Solutions

| Challenge | Solution |
|---|---|
| Synchronous ML readback froze the main thread every frame | Scheduled inference every 2 frames, read back the *previous* result instead of blocking on the current one |
| Restricted ROM users could never reach "full" input under an absolute threshold | Calibration records both a rest baseline and a peak, and the game normalizes `(angle − rest) / (max − rest)` instead of `angle / max` |
| Calibrated peak angle was sometimes recorded as exactly 0° for users who never raised an arm above horizontal | Peak tracking initialized at `0f` instead of `float.NegativeInfinity`, so a user with an entirely negative-angle range (arm never above horizontal) could never update the peak; fixed by initializing the running maximum at negative infinity |
| Left/right arm confusion during testing | Traced to an incorrect mirroring assumption; keypoint-to-limb mapping and the non-mirrored `WebCamTexture` orientation were documented explicitly in code to prevent regressions |
| Users with a very restricted range still found the exact calibrated maximum hard to reproduce every rep | Added a `reachFraction` (default 0.85) so full input registers slightly before the historical peak, instead of requiring it to be matched or exceeded |
| Perceived input latency | Removed a fixed arm-disambiguation wait window in favor of immediate single-arm firing (with a short post-jump lock to prevent double-firing), and increased EMA/angle smoothing responsiveness |
| Flat-looking scene lighting | Replaced a single uniform light with a warm key light + a cool fill light, trilight ambient, and distance fog |

## Known Limitations

- **Two coexisting gameplay generations.** The repository contains both the
  active analog runner (`OyunRealtime`) and the original discrete obstacle-course
  prototype (`Oyun` + `SeansTamamlandi`), left in place rather than removed to
  avoid breaking the older scene's object-lookup-by-name wiring. This is useful
  history but adds dead weight for a reader looking only for the current game.
- **No animation system (Animator/Blend Trees).** Character motion is entirely
  procedural (sine-driven limb swing coded in `RunnerCharacterAnimator`), not an
  Animator Controller or Blend Tree.
- **No audio.** The project currently has no sound effects or music.
- **Single-camera, single-user assumption.** The pipeline assumes one person,
  centered, with shoulders and hips (for lean) both in frame; it does not
  attempt multi-person detection or re-identification.
- **Webcam-quality dependent.** Detection accuracy depends on lighting and
  camera framing; a low-light warning exists, but there is no automatic exposure
  correction.
- **Not clinically validated.** ROM calibration and thresholds are designed for
  engagement and demonstration, not diagnostic or therapeutic accuracy.
- **Windows-only testing.** The project has only been built and run on Windows;
  other platforms are untested.

## Future Improvements

- Add an Animator Controller / Blend Tree-driven character rig to satisfy a more
  conventional animation pipeline.
- Add audio feedback (collection sound, ambient music, calibration cues).
- Build a session history view on top of the existing JSON logging
  infrastructure (`SessionDataLogger`), so progress over multiple sessions is
  visible to the user.
- Decide whether to retire the legacy `Oyun`/`SeansTamamlandi` scene pair or
  keep it as an explicitly labeled alternate mode.
- Multiplayer / side-by-side session comparison (listed as a stretch goal in the
  course rubric, not implemented).

## Author

**Emir Ali Karakaya**
Computer Engineering Student, Istanbul Topkapi University
