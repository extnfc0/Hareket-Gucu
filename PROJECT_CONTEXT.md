# Hareket Gücü — Project Context

**Date:** 2026-06-11 (güncel)  
**Engine:** Unity 3D, URP 17.4.0  
**Platform:** Windows 11, Legacy Input System (activeInputHandler=0)  
**Language:** Turkish throughout (UI, feedback, cues)

> **ÖNEMLİ — Yol haritası `MILESTONES.md` dosyasında.** Rehab dönüşümü 6 milestone halinde
> planlandı (rubrik eşlemesiyle). **M1 tamamlandı (2026-06-11)**, sıradaki adım **M2:
> Kişisel ROM kalibrasyonu**. Yeni oturuma başlarken önce MILESTONES.md'yi oku.

---

## Product Vision

A rehabilitation-inspired exergame prototype for a university software engineering course. Upper-body physical movements (detected via webcam) map directly to gameplay actions in a 3D obstacle course. The goal is to show how repetitive rehab exercises can become engaging gameplay.

**Not** a medical device or physiotherapy replacement. Evaluated by university professors on clarity, playability, social impact, and demonstration value — not technical complexity.

---

## Scene Structure

| Index | Scene Name | Purpose |
|-------|-----------|---------|
| 0 | AnaMenu | Main menu → session selection → calibration → loads Oyun |
| 1 | Oyun | 3D obstacle course gameplay (session-filtered) |
| 2 | SeansTamamlandi | Results screen with session + calibration data |

### Game Flow (as of 2026-06-10)

```
AnaMenu
  AnaMenuPanel         → Oyuna Başla / Çıkış
  SeansSecimiPanel     → Omuz / Gövde / Karma
  KalibrasyonPanel     → Hareket kapasitesi kaydı (webcam, 3s/adım)
        ↓ LoadScene("Oyun")
Oyun                   → SessionData.SessionType'a göre engel dizisi
        ↓ 15 rep complete
SeansTamamlandi        → Seans tipi, rep, süre, başarı %, kalibrasyon özeti
```

### Session Types

| Tür | Engeller | Tekrar |
|-----|----------|--------|
| Omuz | RightGate, LeftGate, Barrier (×5) | 15 |
| Gövde | RightHazard, LeftHazard (×7+1) | 15 |
| Karma | Tüm 5 tip (mevcut dizi) | 15 |

### Oyun — Editor-Visible Hierarchy (as of 2026-06-10, fully visual)

The following objects are **persistent in the scene** before Play mode:

- `ObstacleCourse` — 15 named children (01_SagGecit … 15_SolEngel), each with `ObstacleController` + full primitive mesh children (gate walls, barriers, hazard blocks)
- `Environment/Ground` — long green Cube (10×0.3×220), centered at Z=100
- `Environment/LaneMarkers` — 2 white stripe Cubes at X=±1.25
- `Environment/Decorations` — 16 trees (8 pairs) along Z axis at X=±5.2
- `Environment/FinishLine` — 2 white posts + yellow crossbar at Z=196
- `Player` — has `PlayerMesh` Capsule child (blue, visible in scene)
- `CameraRig/Main Camera` — positioned at (0, 5, -6), Euler(18, 0, 0)
- `WebcamPreviewPanel/ZoneOverlayContainer` — 4 zone child GOs; components added at runtime by WebcamZoneOverlay

Scene is **fully visible in Scene view before Play mode** — verified with screenshot.

### Runtime Builders — Fallback Mode

| Builder | Behaviour after scene conversion |
|---|---|
| `CourseManager.SpawnObstacles()` | Uses pre-built `ObstacleCourse` children (Karma); hides them for Omuz/Gövde and spawns session sequence under CourseManager GO |
| `EnvironmentBuilder.Awake()` | `GetComponentInChildren<Renderer>() != null` → skips entirely |
| `ObstacleController.Awake()` | Populates `_visuals` from existing children → Clear animation works for editor-placed obstacles |
| `WebcamZoneOverlay.Start()` | Reuses `ZoneOverlayContainer` if found; adds Image/TMP components to existing GOs |
| `HUDManager.MakeDemoText()` | Creates TMP GOs at runtime if not found; existing named GOs get TMP added |

---

## Exercise-to-Action Mapping

| Exercise | Action | Keyboard |
|----------|--------|---------|
| Sağ Kolu Yana Kaldırma | Sağa Geç | D / Right Arrow |
| Sol Kolu Yana Kaldırma | Sola Geç | A / Left Arrow |
| İki Kolu Yukarı Kaldırma | Zıpla | Space / W / Up Arrow |
| Gövdeyi Sağa Eğme | Sağa Kaç | E |
| Gövdeyi Sola Eğme | Sola Kaç | Q |

---

## Obstacle Course

- 15 obstacles at Z=16, 32, …, 240 (16-unit spacing)
- Sequence (×3): RightGate, Barrier, LeftGate, RightHazard, LeftHazard
- **M1 (2026-06-11): Karakter HİÇ DURMAZ** — kapıya yaklaşırken yavaşlar (6 → 3.5) ama akış kesilmez
- Her kapıda **toplanabilir altın küre** (`Resources/CollectibleOrb.prefab`): doğru hareket
  toplama penceresi içinde yapılırsa küre oyuncuya uçar; kaçırılırsa sessizce söner — **ceza yok**
- Toplama penceresi: kapı root'unda BoxCollider trigger (10×6×10, kapıdan 9 birim önce başlar)
  + kinematik Rigidbody; mesafe kontrolü güvenlik ağı
- Kapı görsellerinde katı collider yok — kaçırılan kapının içinden geçilir
- No time pressure, no game over, positive-only feedback ("Toplanan: X" sayacı, kaçırılan gösterilmez)

### Obstacle Visuals

| Type | Color | Required Action |
|------|-------|----------------|
| RightGate | Orange/gold — wall on left | MoveRight |
| LeftGate | Blue — wall on right | MoveLeft |
| Barrier | Green horizontal bar | Jump |
| RightHazard | Red block on left + yellow stripe | DodgeRight |
| LeftHazard | Red block on right + yellow stripe | DodgeLeft |

---

## Architecture

### Input Flow

```
KeyboardInputSource  ─┐
                       ├─► InputRouter (singleton) ─► PlayerController (visuals)
WebcamInputSource    ─┘                            └─► CourseManager (validation)
```

- `InputRouter` exposes 5 C# events: `OnMoveRight`, `OnMoveLeft`, `OnJump`, `OnDodgeRight`, `OnDodgeLeft`
- **M1:** `CourseManager.TryAction()` doğru tip + toplama penceresi (trigger `PlayerInZone` veya mesafe
  -1..9 birim) ister → `Collect()` + `OnObstacleCleared`. `IsWaitingAtObstacle` SİLİNDİ.
- `CourseManager` events: `OnObstacleCleared(int)`, `OnObstaclePassed(int)` (sessiz), `OnCourseFinished(collected, total)`
- Wrong action / pencere dışı: ignored (no penalty, no feedback)
- `SessionManager`: parkur bitince tamamlar (15/15 şartı YOK); yarı yol mesajı parkur konumuna bağlı;
  `TARGET_REPS` sabiti kaldırıldı
- HUD: "Toplanan: X" + parkur-konumu ilerleme çubuğu + `RomBarUI.cs` (canlı kol açısı çubukları, alt orta)

### Session State Machine

```
Idle → Countdown (3-2-1-Başla!, 3.8s) → Active → Complete
```

- `SessionManager` counts reps via `CourseManager.OnObstacleCleared` event
- Milestone fires `OnMilestoneReached` at rep 8
- At rep 15: stores `SessionData`, calls `PlayVictory()`, waits 2.5s, loads SeansTamamlandi

---

## All Scripts

### Core

**`Assets/Scripts/Core/ObstacleType.cs`**
- `ObstacleType` enum: RightGate, LeftGate, Barrier, RightHazard, LeftHazard
- `ActionType` enum: None, MoveRight, MoveLeft, Jump, DodgeRight, DodgeLeft

**`Assets/Scripts/Core/SessionData.cs`**
- Static class for cross-scene data: `CompletedReps`, `TargetReps`, `DurationSeconds`

**`Assets/Scripts/Core/InputRouter.cs`**
- Singleton MonoBehaviour
- 5 events: `OnMoveRight`, `OnMoveLeft`, `OnJump`, `OnDodgeRight`, `OnDodgeLeft`
- 5 public trigger methods, each invoke the corresponding event

### Input

**`Assets/Scripts/Input/KeyboardInputSource.cs`**
- Reads `Input.GetKeyDown` in `Update()`
- Calls `InputRouter.Instance.TriggerXxx()` for each key

**`Assets/Scripts/Input/WebcamInputSource.cs`** *(2026-06-11 — MoveNet ML, performans revizyonlu)*
- MoveNet Lightning (Resources/moveNet.onnx) + Unity.InferenceEngine (Sentis 2.6), **Worker(CPU)**
  — CPU bilinçli: Burst job'ları asenkron; GPUCompute zayıf GPU'larda render ile çekişiyordu
- **Ertelenmiş okuma**: `Schedule(N)` → sonuç N+2 karede `ReadbackAndClone` — ana thread hiç beklemez
  (aynı karede okumak donmanın kök neseniydi). Girdi: float[] buffer + tek `tensor.Upload()`
- Kamera 320x240@30 (sahnede kayıtlı). Her 2 kamera karesinde inference
- Keypoint eşleme (ham aynasız görüntü, anatomik etiket): oyuncu sağ kol = kp[6]/[8]/[10], sol = kp[5]/[7]/[9]
- Açı: omuz-bilek atan2; EMA SmoothAlpha=0.40 + dead-zone 0.005 + LerpAngle 0.35
- Eşikler: `raisedAngleDeg=30`, `holdTime=0.12`, `cooldownTime=1.2`, `minConfidence=0.25`
- İki kol belirsizliği: tek-kol tetiğinden önce diğer kolun açısı kontrol edilir — ikisi de yukarıdaysa Zıpla
- Gövde eğimi: omuz-kalça X farkı, eşik 0.08 — **yalnızca omuz VE kalça güveni yeterliyken**
  (oturan kullanıcıda kalça kadraj dışı → sahte tetik üretiyordu, düzeltildi)
- `ImageTooDark`: ort. parlaklık <14/255 2sn sürerse true → HUD uyarı basar
  (gerçek vaka: OBS/ışık → 6/255 siyah görüntü → kamera 5fps, LED yanıp sönme)
- `Fire(int ev)` calls `InputRouter.Instance.TriggerXxx()` — same events as keyboard

Public debug properties: `DbgIntUL/UR` (=Left/RightAngle), `DbgThrUL/UR` (=raisedAngleDeg), `DbgShift` (=leanShift), `LastFiredAction`, `DbgZoneUL/UR`

### Player

**`Assets/Scripts/Player/PlayerController.cs`**
- `RequireComponent(CharacterController)`
- 3 lanes: LANE_LEFT(−2.5), LANE_CENTER(0), LANE_RIGHT(2.5)
- Subscribes to InputRouter in `Start()`, unsubscribes in `OnDestroy()`
- `HandleMoveRight/Left`: `LaneAndReturn` coroutine (shift lane, return after 0.6s)
- `HandleJump`: adds `jumpForce` to `_verticalVel` if grounded
- `HandleDodgeRight/Left`: `Dodge` coroutine (tilt Z ±22°, duration 0.5s)
- Public: `SessionActive`, `IsWaitingAtObstacle`
- Forward movement: `normalSpeed=6`, `approachSpeed=1.5`; slows within 8 units; stops when `IsWaitingAtObstacle`

**`Assets/Scripts/Player/CameraFollow.cs`**
- Follows player transform with configurable offset

### Course

**`Assets/Scripts/Course/ObstacleController.cs`**
- `BuildVisual()`: creates primitive geometry per type
- `Clear()`: ClearAnim coroutine (scale to zero in 0.22s, then deactivate)
- `GetRequiredAction()`: maps ObstacleType → ActionType

**`Assets/Scripts/Course/CourseManager.cs`**
- Singleton; spawns 15 obstacles at `Start()`
- `Update()`: sets `player.IsWaitingAtObstacle = true` when distance ≤ 2.5
- `TryAction(ActionType)`: validates `IsWaitingAtObstacle` AND correct type, then clears obstacle and fires `OnObstacleCleared`
- `GetCurrentObstacleType()`: returns current obstacle's type
- `DistanceToNextObstacle()`: returns Z distance to next obstacle
- Lambda references stored for clean `UnsubscribeInput()`

**`Assets/Scripts/Course/EnvironmentBuilder.cs`**
- Runs in `Awake()`: ground plane, lane stripes, trees (16 pairs), finish arch at Z=264

### Session

**`Assets/Scripts/Session/SessionManager.cs`**
- State machine: Idle → Countdown → Active → Complete
- `RunCountdown()`: 3-2-1-Başla! (3.8s total), fires `OnCountdownTick`
- `HandleObstacleCleared()`: increments `TotalReps`, fires milestone at 8, fires complete at 15
- `CompleteSession()`: saves `SessionData`, calls `PlayVictory()`, waits 2.5s, loads SeansTamamlandi
- Events: `OnRepCompleted`, `OnMilestoneReached`, `OnSessionComplete`, `OnCountdownTick`

### Feedback

**`Assets/Scripts/Feedback/FeedbackManager.cs`**
- Rotating messages: "Harika!", "Süper!", "Bravo!", "Çok iyi!", "Mükemmel!"
- `ShowFeedback(int)`: triggered by `OnRepCompleted` — fade in/out over 0.75s hold + 0.4s fade
- `ShowMilestone()`: triggered by `OnMilestoneReached` — "Harika gidiyorsun! Yarı yoldasın!" for 2.5s + 0.8s fade
- Finds TMP elements by `GameObject.Find("FeedbackText")` / `"MilestoneText"`

### UI

**`Assets/Scripts/UI/HUDManager.cs`**
- Finds by name: `RepCounterText`, `ExerciseCueText`, `CountdownText`, `ProgressBar`, `CountdownPanel`
- `CueFor()`: returns Turkish exercise cue with keyboard hint (e.g. "D → Sağa git!")
- `Update()`: updates cue text every frame from `CourseManager.GetCurrentObstacleType()`
- Subscribes to `OnRepCompleted` and `OnCountdownTick`

**`Assets/Scripts/UI/WebcamPreviewUI.cs`**
- Finds `WebcamInputSource` via `FindAnyObjectByType`
- Assigns `WebCamTexture` to `feedImage` RawImage once ready
- Handles `videoVerticallyMirrored`: flips UV rect
- Sets `localScale = (-1, 1, 1)` for horizontal mirror effect
- `UpdateLabel()`: "Kamera bağlanıyor..." / "Kalibre ediliyor..." / "Kamera Görünümü"

**`Assets/Scripts/UI/AnaMenuUI.cs`**
- `OnBaslaClick()` → `LoadScene("Oyun")`

**`Assets/Scripts/UI/SeansTamamlandiUI.cs`**
- Iterates all `TextMeshProUGUI` by type (not `GameObject.Find`) to locate `RepStatText` and `DurationText`
- Displays `SessionData.CompletedReps` and `SessionData.DurationSeconds`
- `OnTekrarOynaClick()` → `LoadScene("Oyun")`
- `OnAnaMenuClick()` → `LoadScene("AnaMenu")`

---

## Scene Hierarchy

### Oyun.unity

```
Directional Light
Main Camera           ← CameraFollow component
Player                ← tag="Player", CharacterController, PlayerController
Managers              ← InputRouter, KeyboardInputSource, SessionManager,
                         HUDManager, FeedbackManager, WebcamInputSource
CourseManager         ← CourseManager (spawns 15 obstacles as children at runtime)
Environment           ← EnvironmentBuilder
EventSystem
HUDCanvas
  RepCounterText      ← TextMeshProUGUI
  ProgressBar         ← UI Slider
  ExerciseCueText     ← TextMeshProUGUI
  FeedbackText        ← TextMeshProUGUI (inactive by default)
  MilestoneText       ← TextMeshProUGUI (inactive by default)
  CountdownPanel
    CountdownText     ← TextMeshProUGUI
    CountdownSub      ← TextMeshProUGUI
  WebcamPreviewPanel
    WebcamFeed        ← RawImage (assigned by WebcamPreviewUI)
    WebcamStatusLabel ← TextMeshProUGUI
    WebcamPreviewUI   ← component on panel or child
```

---

## Technical Notes

- **Render pipeline:** URP — use `"Universal Render Pipeline/Lit"` shader; fallback `"Standard"`
- **Input system:** Legacy (`activeInputHandler=0` in `ProjectSettings/ProjectSettings.asset`)
- **TMP:** `com.unity.ugui 2.0.0` — Essential Resources imported
- **Webcam verified:** "USB2.0 HD UVC WebCam", `IsWebcamReady=True`, `IsCalibrated=True`
- **sensitivityMultiplier bumped 3.5→5.0** after UR zone measured at 0.99× threshold at rest (false positive risk)
- **Deprecated API replacements:**
  - `FindObjectOfType<T>()` → `Object.FindAnyObjectByType<T>()`
  - `FindObjectsOfType<T>()` → `Object.FindObjectsByType<T>(FindObjectsSortMode.None)`

---

## Verified Working (as of 2026-06-10)

- Full game loop: AnaMenu → Oyun (countdown) → 15 reps → SeansTamamlandi (results display)
- All 5 obstacle types clear with correct keyboard input
- Wrong input ignored, obstacle stays in place
- Rep counter and progress bar update correctly
- Feedback messages rotate and fade correctly
- Milestone message appears at rep 8
- SessionData transfers CompletedReps and DurationSeconds correctly
- Webcam initialises, calibrates, and fires InputRouter events
- WebcamPreviewPanel shows live feed with mirror effect
- **[2026-06-10]** Webcam `Fire()` gate REMOVED — webcam fires freely, CourseManager validates reps
- **[2026-06-10]** Webcam sensitivity fixed: `sensitivityMultiplier=2.5` (was 5.0), `holdTime=0.15` (was 0.28), `showDebugLogs=true` — saved to scene
- **[2026-06-10]** HUDManager demo diagnostic: `DemoDebugText` shows live UL/UR intensity+threshold+zone state+last action every frame
- **[2026-06-10]** `GameBootstrapper` editor bypass: `#if UNITY_EDITOR` allows pressing Play on Oyun directly; production builds still enforce menu flow
- **[2026-06-10]** `WebcamZoneOverlay` exception fixed: null-guard in `EnsureLabel`, RectTransform added to editor-created zone GOs before Image/Label
- **[2026-06-10]** All 5 player actions visually distinct: lane tilt (12°), jump (~3 m arc), dodge tilt (28°)
- **[2026-06-10]** Inspector fields: `laneMoveDuration`, `laneTiltAngle`, `jumpHeight`, `dodgeAngle`, `dodgeDuration`
- **[2026-06-10]** Demo mode HUD: "Beklenen Hareket", "Algılanan Hareket" (1.5 s hold), "Kamera: ..." status — toggled by `HUDManager.demoMode`
- **[2026-06-10]** AnaMenuUI: full menu flow fixed — FindT() recursive search finds inactive panels/buttons; AnaMenu→Seans→Kalibrasyon→Oyun confirmed working
- **[2026-06-10]** AnaMenu scene restructured: Background/TitleText/SubtitleText/InstructionsPanel/BaslaButton moved into AnaMenuPanel; SeansSecimiPanel and KalibrasyonPanel got PanelBG+PanelTitle; ShowOnly() replaces PanelGoster(); Canvas now has exactly 3 direct children
- **[2026-06-10]** Webcam zone overlay: 4 semi-transparent quadrants over webcam feed (Sol Kol, Sağ Kol, Sol Gövde, Sağ Gövde); highlights yellow 0.55 s on InputRouter event

### PlayerController Inspector Defaults (as of 2026-06-10)

| Field | Value | Notes |
|-------|-------|-------|
| `laneMoveDuration` | 0.55s | Şerit animasyonu süresi |
| `laneTiltAngle` | 12° | Şerit geçişi Z eğimi |
| `jumpHeight` | 3.0 m | Zıplama yüksekliği; force = sqrt(2·\|g\|·h) |
| `dodgeAngle` | 28° | Dodge Z eğimi — laneTiltAngle'dan büyük |
| `dodgeDuration` | 0.5s | Dodge animasyon süresi |

---

## M1 Sonrası Durum (2026-06-11) — YENİ OTURUM BURADAN BAŞLASIN

- **M1 ✅:** Cezasız akış + toplama mekaniği canlı testle doğrulandı (girdisiz tam tur →
  SeansTamamlandi yüklenir; doğru hareket küre toplar; ROM çubukları çalışır).
- **Sıradaki: M2 — Kişisel ROM kalibrasyonu** (detay MILESTONES.md):
  1. `KalibrasyonManager.AdimKaydet()` hâlâ ESKİ piksel-fark "yoğunluk" kaydediyor
     (`HareketYogunlugu()`) → `CalibPoseDetector`'ın gerçek tepe açılarıyla değiştirilecek
     (SessionData'ya RightMaxAngle/LeftMaxAngle/LeanMax gibi alanlar).
  2. Oyun eşiği = kişisel maksimumun %75'i (sabit 30° yerine).
  3. Dinamik zorluk: 3 başarı → eşik +%5 (tavan %90), 2 kaçırma → −%5 (taban %50).
- `GameBootstrapper`: menüden gelinmediyse HER ZAMAN AnaMenu'ye yönlendirir (editor bypass YOK —
  testte `SessionData.StartedFromMenu = true` set edip Oyun yükle).
- Editör testi notu: kamera testi öncesi OBS kapalı ve oda aydınlık olmalı; karanlık görüntüde
  HUD/kalibrasyon ekranı "GÖRÜNTÜ KARANLIK" uyarısı basar.
- Bilinen görsel eksik (M4'e ertelendi): kaçırılan kapının duvarı yerinde kalır, karakter içinden geçer.

## Known Issues / Pending Work

### Priority 1 — DONE (2026-06-10)

~~WebcamInputSource fires unconditionally~~ — Fixed: `Fire()` guarded by `_player.IsWaitingAtObstacle`.

### Priority 2 — DONE (2026-06-10)

~~Demo mode HUD~~ — Implemented in `HUDManager.cs`:
- `public bool demoMode = true` (Inspector toggle)
- `DemoExpectedText`: "Beklenen Hareket: [Sağa Git | Sola Git | Zıpla | Sağa Kaç | Sola Kaç]"
- `DemoDetectedText`: "Algılanan Hareket: [hareket]" — 1.5 s after any InputRouter event, then "—"
- `DemoCameraText`: derived from `WebcamInputSource.IsWebcamReady` / `IsCalibrated`
- All 3 objects auto-created at runtime under HUDCanvas if not already in scene (anchor top-left, yellow text, font 15)

### Priority 3 — DONE (2026-06-10)

~~Webcam zone overlay~~ — Implemented in `WebcamZoneOverlay.cs`:
- Spawned from `WebcamPreviewUI.Start()` (one-line bootstrap, no scene editing needed)
- Creates `ZoneOverlayContainer` as child of `WebcamPreviewPanel`, filling it via stretch anchors
- 4 Image zones: Sol Kol (top-left), Sağ Kol (top-right), Sol Gövde (bottom-left), Sağ Gövde (bottom-right)
- Normal state: white semi-transparent fill (alpha 0.10); active: yellow (alpha 0.45) for 0.55 s
- Highlights triggered by `InputRouter` events (keyboard and webcam both flash correct zone)
- All Images set `raycastTarget=false` — does not block UI interaction

### Priority 4 — Feedback Polish

- Confirmed: rotating positive Turkish messages work
- Confirmed: milestone at rep 8 works
- Potential additions: particle burst on rep clear, audio feedback

### Priority 5 — Final Test Checklist

- [ ] Keyboard full playthrough (all 15 reps, no errors)
- [ ] Webcam feed visible in HUD
- [ ] Webcam right arm only counts at correct obstacle type
- [ ] Wrong movement does not increment rep counter
- [ ] One obstacle cannot count twice
- [ ] No webcam available → keyboard-only play continues normally
- [ ] No compile errors or runtime exceptions in Console
