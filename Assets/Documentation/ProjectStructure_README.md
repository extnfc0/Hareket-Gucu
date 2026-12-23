# EXERGAME Proje Yapısı

Webcam kontrollü egzersiz oyunu (üniversite final projesi).
Oyuncu, kameradan algılanan kol kaldırma / gövde eğme hareketleriyle koşucu karakteri
sağa-sola yönlendirir ve ona doğru akan altın coinleri toplar. Klavye fallback'i (A/D)
kamera olmayan ortamlar ve hızlı test için her zaman çalışır.

> NOT: Projede İKİ nesil oyun sahnesi vardır. **Aktif akış: AnaMenu → OyunRealtime.**
> `Oyun.unity` + `SeansTamamlandi.unity` eski engel-parkuru prototipidir; bozulmamaları
> için yerinde bırakıldı, aktif akıştan erişilmezler. Eski sahneye ait scriptlerin
> başında `[ESKİ SAHNE — Oyun.unity]` notu vardır.

## 1. Ana Sistemler

| Script | Görevi |
|---|---|
| `RunnerSessionManager` (Core) | Aktif oyunun "GameManager"ı: geri sayım → seansı başlat → süre → bitir → rapor akışını yönetir; HUD metinlerini günceller. |
| `AnaMenuUI` (UI) | Ana menü panel navigasyonu (Ana Menü → Seans Seçimi → Kalibrasyon), buton bağlama, oyun sahnesini yükleme. |
| `WebcamInputSource` (Input) | Webcam görüntüsünden hareket sinyali üretir; kalibrasyon değerlerini (`SessionData`) okuyup kişisel ROM'a göre 0..1 normalize input verir. |
| `MockPoseInputProvider` (Input) | **Klavye fallback**: A/D (sol/sağ) tuşlarını webcam'mış gibi poz verisine çevirir; kamera yoksa oyun yine oynanır. |
| `ExerciseInputInterpreter` (Input) | Seçilen moda göre (Omuz-Kol / Gövde Denge / Karma) poz verisini tek bir yatay girdiye (-1..+1) çevirir. |
| `RealtimeRunnerController` (Player) | Yatay girdiyi CharacterController hareketine uygular; karakteri şeritler arasında analog kaydırır. |
| `ScoreManager` (Gameplay) | Skor + toplanan/kaçırılan sayaçları; `OnScoreChanged` olayı ile HUD'u besler. |
| `CollectibleSpawner` / `Collectible` (Gameplay) | Coin üretimi (kendi transform'u altında, runtime container) ve toplama/kaçırma tespiti. |
| `SessionReportUI` (UI) | "Oyun Bitti" paneli: seans raporunu basar; **Tekrar Oyna** (sahneyi yeniden yükler) ve **Ana Menüye Dön** (AnaMenu'yu yükler) butonlarının hedefi. |
| `KalibrasyonManager` + `CalibPoseDetector` (Input) | Kalibrasyon adımlarını yürütür; kişinin dinlenme tabanını ve hareket tepe noktasını ölçüp `SessionData`ya yazar. |
| `SessionDataLogger` (Data) | Seans boyunca girdi örnekleri toplar, bitince JSON dosyasına kaydeder. |

Eski sahneye ait karşılıklar: `SessionManager`→RunnerSessionManager, `PlayerController`→RealtimeRunnerController,
`InputRouter`→ExerciseInputInterpreter, `HUDManager`→RunnerSessionManager (HUD kısmı).

## 2. Klasör Yapısı

```
Assets/Scripts/
  Core/      → Oyun akışı orkestratörleri: RunnerSessionManager (aktif),
               SessionManager (eski), GameBootstrapper (eski)
  Input/     → Tüm girdi katmanı: WebcamInputSource, KeyboardInputSource (eski),
               MockPoseInputProvider (klavye fallback), IPoseInputProvider,
               ExerciseInputInterpreter, InputRouter (eski),
               KalibrasyonManager, CalibPoseDetector (kalibrasyon/poz algılama)
  Player/    → Karakter: RealtimeRunnerController, RunnerCharacterAnimator
               (prosedürel koşu animasyonu), PlayerController (eski)
  Camera/    → CameraFollow (eski sahnede takip; aktif sahnede kamera sabittir)
  Gameplay/  → Oyun mekanikleri: CollectibleSpawner, Collectible, ScoreManager,
               RoadScroller (akan dünya), CourseManager/ObstacleController/
               EnvironmentBuilder (eski engel sistemi)
  Gameplay/Visual/ → Yalnız görsel dekor scriptleri: CollectibleSpinner, CollectPop,
               CloudDrift, SideFigureIdle, SideFigureVariety, MountainApproach
  UI/        → AnaMenuUI, CalibrationGuideUI, SessionReportUI, FeedbackManager (eski),
               HUDManager (eski), RomBarUI (eski), WebcamPreviewUI, WebcamZoneOverlay,
               SeansTamamlandiUI (eski)
  Data/      → Veri tipleri ve kayıt: SessionData (kalibrasyon/mod statikleri),
               SessionType, ExerciseControlMode, PoseFrameData, ObstacleType (eski),
               SessionDataLogger (JSON kayıt)
Assets/Editor/        → PlayFromMenu (Play'e basınca hep AnaMenu'den başlatır)
Assets/Scenes/        → AnaMenu, OyunRealtime (aktif) + Oyun, SeansTamamlandi (eski)
Assets/Materials/Realtime/ → Oyun dünyasının tüm materyalleri
Assets/Documentation/ → Bu dosya
```

## 3. Sahne Hiyerarşisi (OyunRealtime)

| Grup | İçerik |
|---|---|
| `_OyunSistemleri` | GameSystems (ScoreManager + CollectibleSpawner + SessionDataLogger + RunnerSessionManager bileşenleri), PoseProvider (webcam/klavye girdi kaynağı). Spawn edilen coinler runtime'da GameSystems altında toplanır. |
| `_Player` | Player (CharacterController + controller scriptleri) → Player_Visual (prosedürel koşucu model + animator). |
| `_KameraIsik` | Main Camera, Directional Light (sıcak güneş, soft gölge), Fill Light (dolgu). |
| `_Cevre` | Ground, Road, Lane_Sol/Orta/Sag (eski düz çizgiler, kapalı), Environment_Polish (ağaçlar, dağlar, tepeler, çalılar, çit, figürler, bulutlar — RoadScroller ile akar). |
| `_UI` | Canvas (HUD + ReportPanel "Oyun Bitti") ve EventSystem. |

AnaMenu sahnesi zaten sadeydi (Main Camera, EventSystem, Canvas+AnaMenuUI) — dokunulmadı.
Eski `Oyun.unity` sahnesi bilerek YENİDEN DÜZENLENMEDİ (scriptleri isimle obje bulur,
taşımak referans kırardı).

## 4. Oyun Akışı

```
AnaMenu (Başla)
  → Seans Seçimi (Omuz-Kol / Gövde Denge / Karma; istenirse "Kalibrasyonsuz Test")
  → Kalibrasyon (kişinin hareket aralığı ölçülür; atlanabilir)
  → OyunRealtime (3-2-1 geri sayım → 60 sn seans → coin toplama)
  → "Oyun Bitti!" raporu → [Tekrar Oyna] aynı ayarlarla yeni seans
                          → [Ana Menüye Dön] AnaMenu'ye temiz dönüş
```

- "Tekrar Oyna": aktif sahneyi yeniden yükler; kalibrasyon korunur, skor sıfırlanır.
- "Ana Menüye Dön": `AnaMenu` yüklenir; `AnaMenuUI.Start` → `SessionData.ResetSession()`.

## 5. Input Sistemi

İki kaynak, tek arayüz (`IPoseInputProvider` → `PoseFrameData`):

1. **Webcam** (`WebcamInputSource`): kamera karesinden kol açısı / gövde eğimi çıkarır.
   Kalibrasyon yapıldıysa kişinin DİNLENME tabanı ve TEPE noktası arasında göreli
   normalize eder: `input = (açı - rest) / ((max - rest) * 0.85)` → kısıtlı hareket
   açıklığı olan kullanıcı da tam girdiye (1.0) ulaşır (erişilebilirlik).
2. **Klavye fallback** (`MockPoseInputProvider`): A/D tuşları aynı `PoseFrameData`
   yapısını üretir. Kamera yoksa veya test ederken oyun aynen çalışır.

`ExerciseInputInterpreter` seçilen moda göre hangi sinyalin (kol/gövde) kullanılacağını
belirler; `RealtimeRunnerController` bu tek değeri karakter hareketine çevirir.
HUD'daki "Kaynak: Webcam / Klavye" yazısı hangi kaynağın aktif olduğunu gösterir.

## 6. Sunumda Anlatılabilecek Teknik Noktalar

- **Component tabanlı yapı:** her sorumluluk ayrı MonoBehaviour (skor ≠ spawn ≠ akış ≠ UI).
- **Tek orkestratör:** `RunnerSessionManager` yalnız oyun akışını yönetir; skoru
  ScoreManager'a, kaydı SessionDataLogger'a, raporu SessionReportUI'ye devreder.
- **Input soyutlaması:** oyun kodu kameradan habersizdir — `IPoseInputProvider`
  arayüzü sayesinde webcam ve klavye aynı kapıdan girer (fallback bedava gelir).
- **Erişilebilirlik odağı:** kalibrasyon kişinin KENDİ hareket aralığını ölçer;
  20°'lik kısıtlı omuz hareketi de tam oyun girdisi üretir (rehabilitasyon hedefi).
- **Veri kaydı:** her seans JSON olarak saklanır (ilerleme takibi için altyapı).
- **Sahne hiyerarşisi:** `_OyunSistemleri / _Player / _KameraIsik / _Cevre / _UI`
  grupları; dekor tek kökte (Environment_Polish), spawn objeleri container altında.
- **Yalnız-görsel katman ayrımı:** `Gameplay/Visual/` scriptleri oynanışa hiç dokunmaz;
  kapatılsalar oyun aynı oynanır (akan dünya, animasyon, efektler).
