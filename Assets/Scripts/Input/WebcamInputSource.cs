using System;
using System.Collections;
using Unity.InferenceEngine;
using UnityEngine;

// Webcam tabanlı hareket algılama — MoveNet ML pose tespiti ile.
// Kalibrasyon ekranındaki CalibPoseDetector ile aynı algoritmayı kullanır:
//   • Aynı MoveNet Lightning modeli (Resources/moveNet)
//   • Aynı EMA smoothing (SmoothAlpha)
//   • Aynı açı/güven eşikleri
// Kullanıcı kalibrasyonda öğrendiği jesti oyunda aynen tetikler.
public class WebcamInputSource : MonoBehaviour, IPoseInputProvider
{
    [Header("Webcam Ayarları")]
    public int requestedWidth  = 320;
    public int requestedHeight = 240;
    public int requestedFPS    = 30;

    [Header("ML Model  (boş bırakılırsa Assets/Resources/moveNet otomatik yüklenir)")]
    [SerializeField] ModelAsset _modelAsset;

    [Header("Kol Algılama")]
    [Tooltip("Bir kol bu açının üstüne çıktığında tetiklenir (0° = yatay).")]
    [Range(10f, 60f)]  public float raisedAngleDeg = 30f;
    [Tooltip("Tetiklenmeden önce pozisyon kaç saniye tutulmalı (0 = anlık; smoothing zaten debounce sağlar).")]
    [Range(0f, 0.6f)] public float holdTime    = 0f;
    [Tooltip("Tetikleme sonrası bekleme (çift sayım engeli).")]
    [Range(0.4f, 2.5f)] public float cooldownTime = 1.2f;
    [Tooltip("Zıpla sonrası kilit (saniye). Eşlik eden kolun ikinci kez Zıpla üretmesini engeller.")]
    [Range(0.1f, 0.5f)] public float disambiguationWindow = 0.22f;
    [Tooltip("MoveNet keypoint güven eşiği.")]
    [Range(0.10f, 0.80f)] public float minConfidence = 0.25f;

    [Header("Analog Eşleme")]
    [Tooltip("Kişisel aralığın bu oranına ulaşınca tam giriş (1.0) verilir. <1 olması, max'a " +
             "dayanmadan/aşmadan uca ulaşmayı sağlar (konfor toleransı). 0.85 = aralığın %85'i tam.")]
    [Range(0.6f, 1f)] public float reachFraction = 0.85f;

    [Header("Gövde Eğimi")]
    [Tooltip("Omuz-kalça yatay normalize farkının kaçında tetiklenir (~0.05 = hafif, ~0.15 = belirgin).")]
    [Range(0.04f, 0.25f)] public float leanShiftThreshold = 0.08f;
    [Tooltip("Gövde eğimi tetiklemesi sonrası bekleme.")]
    [Range(0.5f, 2.5f)] public float leanCooldownTime = 1.2f;

    [Header("Seçenekler")]
    public bool enableWebcamInput = true;
    [Tooltip("Eski ayrık olayları (Sağa Geç/Zıpla vb.) InputRouter'a gönder. " +
             "Yeni analog oyun sahnesinde KAPAT — sadece sürekli pose verisi (GetFrame) kullanılır.")]
    public bool emitTriggerEvents = true;
    [Tooltip("Öne bakan (selfie) kamera — oyuncunun sağı kameranın solunda görünür.")]
    public bool mirrorZones   = true;
    public bool showDebugLogs = true;

    // Dışarıdan okunabilir özellikler (HUDManager / WebcamPreviewUI ile uyumlu)
    public WebCamTexture WebcamTexture { get; private set; }
    public bool IsWebcamReady { get; private set; }
    public bool IsCalibrated  { get; private set; }
    // Görüntü uzun süredir karanlık — ışık/kapak/başka uygulama sorunu; HUD uyarı gösterir
    public bool ImageTooDark  { get; private set; }

    // Diagnostic — HUDManager bu alanları kullanır
    // ML modunda "yoğunluk" yerine açı tutuluyor, "eşik" yerine kişisel tetik açısı.
    public float  DbgIntUL       => LeftAngle;
    public float  DbgIntUR       => RightAngle;
    public float  DbgThrUL       => LeftThreshold;
    public float  DbgThrUR       => RightThreshold;
    public float  DbgCentX       => _shoulderX;
    public float  DbgShift       => _leanShift;
    public string LastFiredAction { get; private set; } = "—";
    public string DbgZoneUR => _rZone.State.ToString();
    public string DbgZoneUL => _lZone.State.ToString();

    public float RightAngle { get; private set; }
    public float LeftAngle  { get; private set; }

    // M2 — kişisel ROM + uyarlanabilir eşik. RomBarUI ve HUD bunları okur.
    public float RightRaiseMax  => _rightMax;          // kişisel tepe açısı (derece)
    public float LeftRaiseMax    => _leftMax;
    // Tetik açısı = kişisel maks·oran, ama TAVANLI: kalibrasyonda kolu sonuna kadar
    // kaldıran kullanıcıda eşik dik açıya çıkıp oyunu zorlaştırmasın diye [10°, 25°].
    public float RightThreshold => Mathf.Clamp(_rightMax * _rightFrac, MIN_TRIG, MAX_TRIG);
    public float LeftThreshold   => Mathf.Clamp(_leftMax  * _leftFrac, MIN_TRIG, MAX_TRIG);
    float LeanThreshold          => Mathf.Max(_leanMax * _leanFrac, 0.04f);
    const float MIN_TRIG = 10f, MAX_TRIG = 25f;

    // Kişisel maksimumlar (kalibrasyondan) ve güncel hedef oranları (uyarlanır).
    float _rightMax, _leftMax, _leanMax;
    // Kişisel DİNLENME açıları (derece). Oyun GÖRELİ normalizasyonu için:
    // input = (açı - rest) / (max - rest). Kalibre yoksa 0 (eski mutlak davranışla uyumlu).
    float _rightRest, _leftRest;
    float _rightFrac = SessionData.TargetFraction;
    float _leftFrac  = SessionData.TargetFraction;
    float _leanFrac  = SessionData.TargetFraction;

    // Uyarlanabilir zorluk: üst üste başarı → eşik yükselir, üst üste kaçırma → düşer.
    int _successStreak, _missStreak;
    const int   SUCCESS_FOR_HARDER = 3;
    const int   MISS_FOR_EASIER    = 2;
    const float FRAC_MIN  = 0.50f, FRAC_MAX = 0.90f, FRAC_STEP = 0.05f;
    bool _courseHooked;

    // --- Özel: kamera & buffer ---
    Color32[] _pix;
    int _w, _h;

    // --- Özel: MoveNet ---
    Worker        _worker;
    Tensor<float> _inputTensor;
    readonly float[]  _inputBuf = new float[192 * 192 * 3]; // toplu Upload — tekil indexer yazımından çok daha hızlı
    readonly float[,] _kp       = new float[17, 3];
    readonly float[,] _kpSmooth = new float[17, 3];
    bool _kpInitialized;
    bool _inferencePending; // önceki Schedule sonucu henüz okunmadı
    int  _mlFrame;
    const int   InferenceInterval = 2; // CPU+Burst asenkron — 2 frame'de bir okumak güvenli
    const float SmoothAlpha = 0.70f;   // daha çevik EMA — gecikmeyi azaltır (anlık tepki)
    const float DeadZone    = 0.005f;

    // --- Özel: durum makineleri ---
    class ZoneDet
    {
        public enum St { Idle, Rising, Detected, Cooldown }
        public St    State = St.Idle;
        public float HoldT, CoolT;
    }
    readonly ZoneDet _rZone = new ZoneDet();
    readonly ZoneDet _lZone = new ZoneDet();

    // Zıpla sonrası kısa kilit — eşlik eden kolun ikinci kez Zıpla üretmesini yutar
    float _jumpLock;

    // Gövde eğimi
    float _shoulderX = 0.5f;
    float _hipX      = 0.5f;
    float _leanShift;
    float _lrCD, _llCD;

    bool _mlReady;

    // === Unity Yaşam Döngüsü ===

    void Start()
    {
        LoadCalibration();
        HookCourse();
        if (enableWebcamInput)
            StartCoroutine(InitWebcam());
    }

    void OnDestroy()
    {
        WebcamTexture?.Stop();
        _worker?.Dispose();
        _inputTensor?.Dispose();
        if (_courseHooked && CourseManager.Instance != null)
        {
            CourseManager.Instance.OnObstacleCleared -= OnObstacleCleared;
            CourseManager.Instance.OnObstaclePassed  -= OnObstaclePassed;
        }
    }

    // Kişisel ROM'u SessionData'dan al. Kalibre edilmemiş eksen için varsayılan:
    // max = DefaultRaise / TargetFraction → %75 oranı tam olarak 30°'yi verir.
    void LoadCalibration()
    {
        // Kalibre edilmemiş eksende rest=0 + varsayılan max → eski mutlak davranışla uyumlu.
        float defaultMax = raisedAngleDeg / SessionData.TargetFraction;

        // GÖRELİ ROM: kol açısı yataya göre ölçülür (aşağı ≈ -90°), kısıtlı ROM'da hem rest
        // hem max negatif olabilir. Aralık (max-rest) yeterliyse kalibre değerleri kullanılır;
        // oyun normalizasyonu GetFrame'de (açı-rest)/(max-rest) yapar → dinlenme=0, kişisel max=1.
        const float MIN_RANGE = 6f;
        if (SessionData.RightArmRange > MIN_RANGE)
        { _rightRest = SessionData.CalibRightRestAngle; _rightMax = SessionData.CalibRightMaxAngle; }
        else
        { _rightRest = 0f; _rightMax = defaultMax; }

        if (SessionData.LeftArmRange > MIN_RANGE)
        { _leftRest = SessionData.CalibLeftRestAngle; _leftMax = SessionData.CalibLeftMaxAngle; }
        else
        { _leftRest = 0f; _leftMax = defaultMax; }

        float leanPeak  = Mathf.Max(SessionData.CalibRightLeanShift, SessionData.CalibLeftLeanShift);
        float defaultLn = leanShiftThreshold / SessionData.TargetFraction;
        _leanMax = leanPeak > 0.04f ? leanPeak : defaultLn;

        if (showDebugLogs)
            Debug.Log($"[WebcamInputSource] Kişisel ROM → sağ: {_rightRest:F0}°→{_rightMax:F0}° " +
                      $"sol: {_leftRest:F0}°→{_leftMax:F0}° | lean max={_leanMax:F2}");
    }

    // CourseManager olaylarına bağlan (uyarlanabilir zorluk için). Awake'ler Start'tan
    // önce çalıştığı için Instance hazır; yine de güvenli kontrol.
    void HookCourse()
    {
        if (_courseHooked || CourseManager.Instance == null) return;
        CourseManager.Instance.OnObstacleCleared += OnObstacleCleared;
        CourseManager.Instance.OnObstaclePassed  += OnObstaclePassed;
        _courseHooked = true;
    }

    void OnObstacleCleared(int idx)
    {
        _successStreak++;
        _missStreak = 0;
        if (_successStreak >= SUCCESS_FOR_HARDER) { _successStreak = 0; NudgeThreshold(+FRAC_STEP); }
    }

    void OnObstaclePassed(int idx)
    {
        _missStreak++;
        _successStreak = 0;
        if (_missStreak >= MISS_FOR_EASIER) { _missStreak = 0; NudgeThreshold(-FRAC_STEP); }
    }

    // Hedef oranı kişisel maksimumun %50-%90 bandında kaydır. Başarı → zorlaş, kaçırma → kolaylaş.
    void NudgeThreshold(float delta)
    {
        _rightFrac = Mathf.Clamp(_rightFrac + delta, FRAC_MIN, FRAC_MAX);
        _leftFrac  = Mathf.Clamp(_leftFrac  + delta, FRAC_MIN, FRAC_MAX);
        _leanFrac  = Mathf.Clamp(_leanFrac  + delta, FRAC_MIN, FRAC_MAX);
        if (showDebugLogs)
            Debug.Log($"[WebcamInputSource] Eşik uyarlandı → oran %{_rightFrac*100:F0} " +
                      $"(sağ {RightThreshold:F0}° / sol {LeftThreshold:F0}°)");
    }

    void Update()
    {
        if (!enableWebcamInput || !IsWebcamReady) return;
        if (WebcamTexture == null || !WebcamTexture.didUpdateThisFrame) return;
        if (!_mlReady) return;

        if (++_mlFrame % InferenceInterval == 0) RunInferenceStep();

        UpdateAngles();
        UpdateLean();

        bool rUp = RightAngle > RightThreshold
                   && _kpSmooth[6, 2] > minConfidence && _kpSmooth[10, 2] > minConfidence;
        bool lUp = LeftAngle > LeftThreshold
                   && _kpSmooth[5, 2] > minConfidence && _kpSmooth[9, 2] > minConfidence;

        bool fR = TickZone(_rZone, rUp);
        bool fL = TickZone(_lZone, lUp);

        ArmDisambig(fR, fL);
        TrunkLean();

        if (_lrCD > 0f) _lrCD -= Time.deltaTime;
        if (_llCD > 0f) _llCD -= Time.deltaTime;
    }

    // === Başlatma ===

    IEnumerator InitWebcam()
    {
        yield return Application.RequestUserAuthorization(UserAuthorization.WebCam);
        if (!Application.HasUserAuthorization(UserAuthorization.WebCam))
        {
            Debug.LogWarning("[WebcamInputSource] Kamera izni verilmedi. Yalnızca klavye çalışır.");
            yield break;
        }

        var devices = WebCamTexture.devices;
        if (devices.Length == 0)
        {
            Debug.LogWarning("[WebcamInputSource] Webcam bulunamadı. Yalnızca klavye çalışır.");
            yield break;
        }

        WebcamTexture = new WebCamTexture(devices[0].name, requestedWidth, requestedHeight, requestedFPS);
        WebcamTexture.Play();

        float timeout = 5f;
        while (!WebcamTexture.didUpdateThisFrame && timeout > 0f)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }

        if (!WebcamTexture.isPlaying || WebcamTexture.width <= 16)
        {
            Debug.LogWarning("[WebcamInputSource] Webcam başlatılamadı. Yalnızca klavye çalışır.");
            yield break;
        }

        _w = WebcamTexture.width;
        _h = WebcamTexture.height;
        _pix = new Color32[_w * _h];

        IsWebcamReady = true;

        if (showDebugLogs)
            Debug.Log($"[WebcamInputSource] Hazır: {_w}x{_h}");

        InitML();
    }

    void InitML()
    {
        if (_modelAsset == null)
            _modelAsset = Resources.Load<ModelAsset>("moveNet");

        if (_modelAsset == null)
        {
            Debug.LogWarning("[WebcamInputSource] MoveNet modeli bulunamadı (Resources/moveNet). Webcam girdi devre dışı — klavye ile devam et.");
            IsCalibrated = true; // HUD'un "Kalibrasyon yapılıyor" sıkışmaması için
            return;
        }

        try
        {
            var model = ModelLoader.Load(_modelAsset);
            // CPU backend: Burst job'ları arka plan thread'lerinde ASENKRON çalışır.
            // Schedule(N) işi kuyruğa atar, sonuç N+Interval karesinde okunur —
            // ana thread hiç beklemez. GPU backend zayıf/paylaşımlı GPU'larda
            // render ile çekiştiği için bilinçli olarak CPU seçildi.
            _worker      = new Worker(model, BackendType.CPU);
            _inputTensor = new Tensor<float>(new TensorShape(1, 192, 192, 3));
            _mlReady     = true;
            IsCalibrated = true; // Kalibrasyon ekranında zaten kapasiteye bakıldı; burada hazır olunca yeterli
            Debug.Log("[WebcamInputSource] MoveNet ML hazır (CPU, asenkron).");
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[WebcamInputSource] ML yüklenemedi: {ex.Message}. Klavye ile devam et.");
            IsCalibrated = true;
        }
    }

    // === MoveNet inference ===

    // Ertelenmiş inference: önce bir ÖNCEKİ Schedule'ın sonucunu oku (GPU çoktan bitirdi,
    // beklemek gerekmez), sonra yeni kareyi gönder. Ana thread hiçbir zaman model bitişini beklemez.
    // Bedel: pose ~InferenceInterval frame gecikir (~100ms) — donmasız akışa değer.
    void RunInferenceStep()
    {
        if (_inferencePending) ReadInferenceResult();

        WebcamTexture.GetPixels32(_pix);
        CheckBrightness();
        FillInputTensor();
        try
        {
            _worker.Schedule(_inputTensor);
            _inferencePending = true;
        }
        catch (Exception ex)
        {
            // GPU backend'de desteklenmeyen op vb. → ML devre dışı, klavye sürer
            Debug.LogWarning($"[WebcamInputSource] Inference hatası: {ex.Message}");
            _mlReady = false;
        }
    }

    // Görüntü karanlıksa MoveNet hiçbir şey göremez — kullanıcı sessiz bir hayal
    // kırıklığı yaşamasın, HUD'da açık uyarı çıksın diye burada tespit ediyoruz.
    float _darkTimer;
    void CheckBrightness()
    {
        long sum = 0; int n = 0;
        for (int i = 0; i < _pix.Length; i += 997) { var c = _pix[i]; sum += (c.r + c.g + c.b) / 3; n++; }
        float avg = n > 0 ? (float)sum / n : 255f;

        if (avg < 14f) _darkTimer += Time.deltaTime * InferenceInterval;
        else           _darkTimer  = 0f;
        ImageTooDark = _darkTimer > 2f;
    }

    void ReadInferenceResult()
    {
        var output = _worker.PeekOutput() as Tensor<float>;
        var cpu    = output.ReadbackAndClone();

        for (int k = 0; k < 17; k++)
        {
            _kp[k, 0] = cpu[k * 3 + 0]; // y
            _kp[k, 1] = cpu[k * 3 + 1]; // x
            _kp[k, 2] = cpu[k * 3 + 2]; // güven
        }
        cpu.Dispose();
        _inferencePending = false;

        if (!_kpInitialized)
        {
            Array.Copy(_kp, _kpSmooth, _kp.Length);
            _kpInitialized = true;
        }
        else
        {
            float inv = 1f - SmoothAlpha;
            for (int k = 0; k < 17; k++)
            {
                float dy = _kp[k, 0] - _kpSmooth[k, 0];
                float dx = _kp[k, 1] - _kpSmooth[k, 1];
                if (Mathf.Abs(dy) > DeadZone)
                    _kpSmooth[k, 0] = SmoothAlpha * _kp[k, 0] + inv * _kpSmooth[k, 0];
                if (Mathf.Abs(dx) > DeadZone)
                    _kpSmooth[k, 1] = SmoothAlpha * _kp[k, 1] + inv * _kpSmooth[k, 1];
                _kpSmooth[k, 2] = _kp[k, 2];
            }
        }
    }

    void FillInputTensor()
    {
        float sx = (float)_w / 192f;
        float sy = (float)_h / 192f;

        for (int y = 0; y < 192; y++)
        {
            // _pix y=0 alt satır; MoveNet üstten alta bekliyor → Y flip
            int srcY = _h - 1 - Mathf.Clamp((int)(y * sy), 0, _h - 1);
            int row  = y * 192 * 3;
            for (int x = 0; x < 192; x++)
            {
                int srcX  = Mathf.Clamp((int)(x * sx), 0, _w - 1);
                Color32 c = _pix[srcY * _w + srcX];
                int flat  = row + x * 3;
                _inputBuf[flat + 0] = c.r;
                _inputBuf[flat + 1] = c.g;
                _inputBuf[flat + 2] = c.b;
            }
        }
        // Tek seferde yükle — 110k tekil tensor indexer yazımı yerine (donma düzeltmesi)
        _inputTensor.Upload(_inputBuf);
    }

    void UpdateAngles()
    {
        // WebCamTexture ham görüntüsü aynalı DEĞİL; MoveNet anatomik etiketler:
        //   oyuncunun sağ kolu = kp[6](sağ omuz)/kp[10](sağ bilek),
        //   oyuncunun sol kolu = kp[5](sol omuz)/kp[9](sol bilek).
        float rShY = _kpSmooth[6, 0], rShX = _kpSmooth[6, 1], rShC = _kpSmooth[6, 2];
        float rWrY = _kpSmooth[10, 0], rWrX = _kpSmooth[10, 1], rWrC = _kpSmooth[10, 2];

        float lShY = _kpSmooth[5, 0], lShX = _kpSmooth[5, 1], lShC = _kpSmooth[5, 2];
        float lWrY = _kpSmooth[9, 0], lWrX = _kpSmooth[9, 1], lWrC = _kpSmooth[9, 2];

        if (rShC > minConfidence && rWrC > minConfidence)
        {
            float dy     = rShY - rWrY;          // y=0 en üst → bilek üstte ise dy>0
            float dx     = Mathf.Abs(rWrX - rShX) + 0.001f;
            float target = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
            RightAngle   = Mathf.LerpAngle(RightAngle, target, 0.65f); // çevik — gecikme azaltıldı
        }
        else RightAngle = Mathf.MoveTowards(RightAngle, 0f, Time.deltaTime * 40f);

        if (lShC > minConfidence && lWrC > minConfidence)
        {
            float dy     = lShY - lWrY;
            float dx     = Mathf.Abs(lWrX - lShX) + 0.001f;
            float target = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
            LeftAngle    = Mathf.LerpAngle(LeftAngle, target, 0.65f); // çevik — gecikme azaltıldı
        }
        else LeftAngle = Mathf.MoveTowards(LeftAngle, 0f, Time.deltaTime * 40f);
    }

    void UpdateLean()
    {
        // Omuz ortası ile hip ortası arasındaki yatay kayma → gövde eğimi.
        float lSh = _kpSmooth[5, 2], rSh = _kpSmooth[6, 2];
        float lHp = _kpSmooth[11, 2], rHp = _kpSmooth[12, 2];

        bool shOk = lSh > minConfidence && rSh > minConfidence;
        bool hpOk = lHp > minConfidence && rHp > minConfidence;

        if (shOk) _shoulderX = (_kpSmooth[5, 1] + _kpSmooth[6, 1]) * 0.5f;
        if (hpOk) _hipX      = (_kpSmooth[11, 1] + _kpSmooth[12, 1]) * 0.5f;

        // Omuz VE kalça aynı anda güvenilir değilse eğim hesaplanamaz.
        // (Oturur pozisyonda kalça kadraj dışı → eski sahte lean ±0.3 tetikleri buradan geliyordu.)
        if (shOk && hpOk)
            _leanShift = _shoulderX - _hipX;
        else
            _leanShift = Mathf.MoveTowards(_leanShift, 0f, Time.deltaTime * 0.5f);
    }

    // === Durum makinesi ===

    bool TickZone(ZoneDet d, bool active)
    {
        bool fired = false;
        switch (d.State)
        {
            case ZoneDet.St.Idle:
                if (active) d.State = ZoneDet.St.Rising;
                break;

            case ZoneDet.St.Rising:
                if (active)
                {
                    d.HoldT += Time.deltaTime;
                    if (d.HoldT >= holdTime)
                    { d.HoldT = 0f; d.State = ZoneDet.St.Detected; fired = true; }
                }
                else { d.HoldT = 0f; d.State = ZoneDet.St.Idle; }
                break;

            case ZoneDet.St.Detected:
                d.CoolT = cooldownTime;
                d.State = ZoneDet.St.Cooldown;
                break;

            case ZoneDet.St.Cooldown:
                d.CoolT -= Time.deltaTime;
                if (d.CoolT <= 0f) d.State = ZoneDet.St.Idle;
                break;
        }
        return fired;
    }

    // === Sağ vs sol vs iki kol ayrımı — ANLIK ===
    // Bir kol tetiklendiğinde DİĞER kol da yukarıdaysa → Zıpla; değilse o tek kol HEMEN
    // tetiklenir. Eski 0.22s bekleme penceresi kaldırıldı (gecikmenin baş suçlusuydu).
    // Zıpla sonrası kısa kilit, eşlik eden kolun ikinci kez Zıpla üretmesini engeller.
    void ArmDisambig(bool rightFired, bool leftFired)
    {
        if (_jumpLock > 0f) _jumpLock -= Time.deltaTime;

        bool rUp = RightAngle > RightThreshold;
        bool lUp = LeftAngle  > LeftThreshold;

        if (_jumpLock > 0f) return; // zıpla az önce tetiklendi — eşlik eden kolu yut

        if (rightFired && leftFired)            { _jumpLock = disambiguationWindow; Fire(3); return; }
        if (rightFired) { if (lUp) { _jumpLock = disambiguationWindow; Fire(3); } else Fire(1); return; }
        if (leftFired)  { if (rUp) { _jumpLock = disambiguationWindow; Fire(3); } else Fire(2); return; }
    }

    // === Gövde eğimi ===

    void TrunkLean()
    {
        // Ham (aynasız) kamera görüntüsünde oyuncunun sağı görüntünün solundadır:
        //   oyuncu sağa eğilir → omuzlar görüntüde SOLA kayar → _leanShift < 0
        //   oyuncu sola eğilir → omuzlar görüntüde SAĞA kayar → _leanShift > 0
        // mirrorZones=true bu ham düzeni varsayar (varsayılan).
        float lean = LeanThreshold;
        bool lr, ll;
        if (mirrorZones)
        {
            lr = _leanShift < -lean;
            ll = _leanShift >  lean;
        }
        else
        {
            lr = _leanShift >  lean;
            ll = _leanShift < -lean;
        }

        if (lr && _lrCD <= 0f) { _lrCD = leanCooldownTime; Fire(4); }
        if (ll && _llCD <= 0f) { _llCD = leanCooldownTime; Fire(5); }
    }

    // === Olay tetikleme ===

    void Fire(int ev)
    {
        // Yeni analog sahnede ayrık olaylar kapalı — sürekli pose verisi (GetFrame) kullanılır.
        if (!emitTriggerEvents) return;

        if (InputRouter.Instance == null)
        {
            Debug.LogWarning("[WebcamInputSource] Fire: InputRouter.Instance null — olay tetiklenemiyor");
            return;
        }

        string[] labels = { "", "Sağa Geç", "Sola Geç", "Zıpla", "Sağa Kaç", "Sola Kaç" };
        if (ev >= 1 && ev <= 5)
        {
            LastFiredAction = labels[ev];
            if (showDebugLogs)
                Debug.Log($"[WebcamInputSource] ► {labels[ev]}  (R:{RightAngle:F1}° L:{LeftAngle:F1}° lean:{_leanShift:F3})");
        }

        switch (ev)
        {
            case 1: InputRouter.Instance.TriggerMoveRight();  break;
            case 2: InputRouter.Instance.TriggerMoveLeft();   break;
            case 3: InputRouter.Instance.TriggerJump();       break;
            case 4: InputRouter.Instance.TriggerDodgeRight(); break;
            case 5: InputRouter.Instance.TriggerDodgeLeft();  break;
        }
    }

    // === IPoseInputProvider — yeni gerçek zamanlı (analog) oyun için sürekli veri ===
    // Aynı MoveNet boru hattı; ayrık tetik yerine normalize edilmiş ham değerler döner.

    public bool IsReady => IsWebcamReady && _mlReady;

    public PoseFrameData GetFrame()
    {
        // Kol açılarını kişisel DİNLENME→MAKS aralığına göre 0..1'e normalize et.
        // Mutlak (açı/max) DEĞİL göreli: kısıtlı ROM'da açılar negatif olabildiğinden
        // (kol aşağıda ≈ -90°) dinlenme tabanı çıkarılır. rest=0 ise eski davranışa indirgenir.
        // reachFraction: aralığın %100'ü değil ~%85'i tam giriş verir → kullanıcı kalibrasyon
        // tepesine DAYANMADAN uca ulaşır (kayıtlı max gürültü/aşırı efor içerebilir).
        float rRange = Mathf.Max((_rightMax - _rightRest) * reachFraction, 1f);
        float lRange = Mathf.Max((_leftMax  - _leftRest)  * reachFraction, 1f);
        float rNorm  = Mathf.Clamp01((RightAngle - _rightRest) / rRange);
        float lNorm  = Mathf.Clamp01((LeftAngle  - _leftRest)  / lRange);

        // Gövde eğimini -1..+1'e normalize et. Ham (aynasız) görüntüde oyuncu sağa
        // eğilince _leanShift < 0 olur; PoseFrameData'da sağ = +1 istiyoruz → işaret çevrilir.
        float leanNorm = Mathf.Clamp(_leanShift / Mathf.Max(_leanMax * reachFraction, 0.001f), -1f, 1f);
        if (mirrorZones) leanNorm = -leanNorm;

        return new PoseFrameData
        {
            bodyLeanNormalized      = leanNorm,
            rightArmRaiseNormalized = rNorm,
            leftArmRaiseNormalized  = lNorm,
            poseConfidence          = AveragePoseConfidence(),
            timestamp               = Time.time
        };
    }

    // Omuz + bilek + kalça keypoint güvenlerinin ortalaması (0..1).
    float AveragePoseConfidence()
    {
        float sum = _kpSmooth[5, 2] + _kpSmooth[6, 2] + _kpSmooth[9, 2] +
                    _kpSmooth[10, 2] + _kpSmooth[11, 2] + _kpSmooth[12, 2];
        return sum / 6f;
    }
}
