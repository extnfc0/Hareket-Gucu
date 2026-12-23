using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Unity.InferenceEngine;

// Kalibrasyon sırasında webcam görüntüsünden kol açısını hesaplar ve iskelet çizer.
// ML modu  : Unity AI Inference (Sentis 2.6+) + MoveNet Lightning — 17 gerçek keypoint.
// Fallback : Optik akış (frame diff) — model Inspector'a atanmazsa devreye girer.
// CalibrationGuideUI tarafından AddComponent ile oluşturulur.
public class CalibPoseDetector : MonoBehaviour
{
    // ─── Olaylar ────────────────────────────────────────────────────────────
    public event Action OnRightArmDetected;
    public event Action OnLeftArmDetected;
    public event Action OnBothArmsDetected;
    public event Action OnLeanRightDetected;   // M2: gövde sağa eğilme adımı
    public event Action OnLeanLeftDetected;    // M2: gövde sola eğilme adımı

    // ─── Durum ─────────────────────────────────────────────────────────────
    public bool  IsReady      { get; private set; }
    public bool  IsMLActive   { get; private set; }
    public bool  ImageTooDark { get; private set; } // görüntü karanlık — UI uyarı göstersin
    public float RightAngle   { get; private set; }
    public float LeftAngle    { get; private set; }
    // Gövde eğimi: omuz ortası − kalça ortası yatay kayması (normalize, -0.5..0.5).
    // KalibrasyonManager gövde eğilme adımlarında bunun tepe büyüklüğünü kaydeder.
    public float LeanShift    { get; private set; }

    float _darkTimer;
    float _shoulderX = 0.5f, _hipX = 0.5f;

    // ─── Inspector: ML Model (opsiyonel geçersizleme — boş bırakılırsa Resources/moveNet otomatik yüklenir)
    [Header("ML Model  (bos birakılırsa Assets/Resources/moveNet otomatik yuklenir)")]
    [SerializeField] ModelAsset _modelAsset;

    // ─── Algılama Eşikleri ──────────────────────────────────────────────────
    [Header("Algılama Eşikleri")]
    [Range(10f,  75f)]        public float raisedAngleDeg = 30f;   // yalnızca silüet yeşil rengi için
    [Range(0.05f, 0.8f)]     public float holdTime       = 0.12f;
    [Range(1.5f, 5f)]         public float cooldownTime   = 2.0f;
    [Range(0.10f, 0.80f)]    public float minConfidence  = 0.25f;

    // ─── M2: Göreli tetik (kişisel ROM'dan bağımsız erişilebilirlik) ──────────
    // Tetik artık sabit mutlak açıyı (30°) GEÇMEYİ değil, kişinin DİNLENME tabanından
    // belirgin şekilde yükselmesini bekler. Böylece kolunu en fazla ~20° açabilen biri de
    // kalibrasyonu geçer; kaydedilen 3s tepe değeri onun kişisel max'ı olur.
    [Header("M2 Göreli Tetik")]
    [Tooltip("Adım başında dinlenme tabanı ölçüm süresi (sn).")]
    [Range(0.3f, 2f)]   public float baselineDuration   = 0.8f;
    [Tooltip("Kol/açı adımlarında tabandan kaç derece yükselince tetiklenir.")]
    [Range(3f, 20f)]    public float relDeltaDeg        = 8f;
    [Tooltip("Gövde eğilme adımlarında taban üstü normalize eşik.")]
    [Range(0.02f, 0.2f)] public float relDeltaLean      = 0.05f;
    [Tooltip("Bu süre boyunca tetik gelmezse otomatik kaydet (kimse takılmasın).")]
    [Range(4f, 20f)]    public float autoTriggerTimeout = 10f;
    [Tooltip("Bu süreden sonra 'zorlanıyorsan bekle' ipucu göster.")]
    [Range(2f, 10f)]    public float manualHintTime     = 5f;

    // CalibrationGuideUI okur: kullanıcı zorlanıyor, otomatik kayıt yaklaşıyor.
    public bool  ShowManualHint { get; private set; }
    public float StepElapsed    => _stepTimer;

    // Oyun GÖRELİ normalizasyonu için: aktif adımda ölçülen dinlenme taban sinyali
    // (kol açısı / |gövde eğimi|). KalibrasyonManager tepeyle birlikte bunu da kaydeder.
    public float RestSignal => _restSignal;
    public bool  RestReady  => _baseReady;

    [Header("Optik Akış Eşikleri (model yoksa)")]
    [Range(0.0001f, 0.005f)]  public float motionThr    = 0.0006f;
    [Range(0.002f,  0.04f)]  public float minZoneWeight  = 0.006f;

    // ─── Renkler ───────────────────────────────────────────────────────────
    static readonly Color32 C_JOINT  = new Color32(255, 240,  40, 230);
    static readonly Color32 C_BONE   = new Color32( 60, 210,  90, 180);
    static readonly Color32 C_ARM_R  = new Color32(255, 130,  30, 210);
    static readonly Color32 C_ARM_L  = new Color32( 80, 150, 255, 210);
    static readonly Color32 C_RAISED = new Color32( 40, 255,  80, 240);
    static readonly Color32 C_CLEAR  = new Color32(  0,   0,   0,   0);

    // ─── Özel: Genel ───────────────────────────────────────────────────────
    WebCamTexture _cam;
    RawImage      _overlayImage;
    Texture2D     _overlayTex;
    Color32[]     _pix;
    int _w, _h;
    int   _watchStep = -1;

    // M2 göreli tetik durumu (aktif adım için tek takım)
    float _stepTimer;      // adım başlayalı geçen süre
    float _baseTimer;      // dinlenme tabanı toplama süresi
    float _restSignal;     // ölçülen dinlenme taban değeri
    bool  _baseReady;      // taban ölçümü tamamlandı mı
    float _hold;           // tetik hold sayacı
    bool  _fired;          // bu adımda tetiklendi mi (tek atış)

    // ─── Özel: ML ──────────────────────────────────────────────────────────
    Worker        _worker;
    Tensor<float> _inputTensor;
    readonly float[]  _inputBuf = new float[192 * 192 * 3]; // toplu Upload buffer'ı
    // Ham ML çıkışı — her InferenceInterval frame'de güncellenir
    readonly float[,] _kp       = new float[17, 3];
    // EMA yumuşatılmış keypoint'ler — çizim ve açı hesabında kullanılır
    readonly float[,] _kpSmooth = new float[17, 3];
    bool _kpInitialized;
    bool _inferencePending;
    bool _poseDirty; // yeni pose verisi geldi — overlay yeniden çizilmeli
    int  _mlFrame;
    const int InferenceInterval = 2;

    // EMA alpha: düşük = daha yumuşak ama gecikir, yüksek = titrek ama hızlı
    const float SmoothAlpha = 0.40f;
    // Dead-zone: bu eşiğin altındaki keypoint hareketleri yok sayılır (titreme bastırma)
    const float DeadZone    = 0.005f;

    // ─── Özel: Optik akış ──────────────────────────────────────────────────
    Color32[] _curr, _prev;

    // ─── Public API ────────────────────────────────────────────────────────

    public void Init(WebCamTexture cam, RawImage overlayTarget)
    {
        _cam          = cam;
        _overlayImage = overlayTarget;
        StartCoroutine(WaitAndInit());
    }

    public void SetWatchStep(int step)
    {
        _watchStep     = step;
        _stepTimer     = 0f;
        _baseTimer     = 0f;
        _restSignal    = 0f;
        _baseReady     = false;
        _hold          = 0f;
        _fired         = false;
        ShowManualHint = false;
    }

    // ─── Unity ─────────────────────────────────────────────────────────────

    IEnumerator WaitAndInit()
    {
        float timeout = 10f;
        while ((_cam == null || !_cam.isPlaying || _cam.width <= 16) && timeout > 0f)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }

        if (_cam == null || !_cam.isPlaying || _cam.width <= 16)
        {
            Debug.LogWarning("[CalibPoseDetector] Kamera başlatılamadı.");
            yield break;
        }

        _w = _cam.width;
        _h = _cam.height;
        _pix  = new Color32[_w * _h];
        _curr = new Color32[_w * _h];
        _prev = new Color32[_w * _h];

        _cam.GetPixels32(_prev);
        Array.Copy(_prev, _curr, _curr.Length);

        _overlayTex            = new Texture2D(_w, _h, TextureFormat.RGBA32, false);
        _overlayTex.filterMode = FilterMode.Bilinear;
        _overlayTex.wrapMode   = TextureWrapMode.Clamp;
        if (_overlayImage != null)
        {
            _overlayImage.texture = _overlayTex;
            _overlayImage.color   = Color.white;
        }

        // ML yükleme: Inspector'da atanmamışsa Resources/moveNet dosyasını dene
        if (_modelAsset == null)
            _modelAsset = Resources.Load<ModelAsset>("moveNet");

        if (_modelAsset != null)
        {
            try
            {
                var model = ModelLoader.Load(_modelAsset);
                // CPU backend: Burst job'ları arka planda asenkron çalışır; sonuç
                // ertelenmiş okunur — ana thread beklemez. GPU bilinçli kullanılmıyor
                // (zayıf GPU'larda render ile çekişip takılma yaratıyordu).
                _worker = new Worker(model, BackendType.CPU);
                // MoveNet Lightning girdi: [1, 192, 192, 3]  float32  değerler 0-255
                _inputTensor = new Tensor<float>(new TensorShape(1, 192, 192, 3));
                IsMLActive   = true;
                Debug.Log("[CalibPoseDetector] MoveNet ML hazır (CPU, asenkron).");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CalibPoseDetector] ML yüklenemedi → optik akış: {ex.Message}");
            }
        }
        else
        {
            Debug.Log("[CalibPoseDetector] Model atanmadı — optik akış kullanılıyor.");
        }

        IsReady = true;
        Debug.Log($"[CalibPoseDetector] Hazır: {_w}x{_h} | ML={IsMLActive}");
    }

    void Update()
    {
        if (!IsReady || _cam == null || !_cam.isPlaying) return;
        if (!_cam.didUpdateThisFrame) return;

        _cam.GetPixels32(_curr);
        CheckBrightness();

        if (IsMLActive) RunMLDetect();
        else            RunOpticalFlow();

        // ML modunda overlay yalnızca YENİ pose geldiğinde yeniden çizilir —
        // her kamera karesinde 76k piksel temizle/yükle maliyeti yarıya iner.
        if (!IsMLActive || _poseDirty)
        {
            Array.Clear(_pix, 0, _pix.Length);
            DrawSkeleton();
            if (!IsMLActive) DrawMotionHint();
            _overlayTex.SetPixels32(_pix);
            _overlayTex.Apply(false);
            _poseDirty = false;
        }

        Array.Copy(_curr, _prev, _curr.Length);
    }

    void OnDestroy()
    {
        _worker?.Dispose();
        _inputTensor?.Dispose();
    }

    // Karanlık görüntüde pose tespiti imkansız — sessiz başarısızlık yerine uyarı bayrağı
    void CheckBrightness()
    {
        long sum = 0; int n = 0;
        for (int i = 0; i < _curr.Length; i += 997) { var c = _curr[i]; sum += (c.r + c.g + c.b) / 3; n++; }
        float avg = n > 0 ? (float)sum / n : 255f;

        if (avg < 14f) _darkTimer += Time.deltaTime;
        else           _darkTimer  = 0f;
        ImageTooDark = _darkTimer > 2f;
    }

    // ─── ML Tespiti ────────────────────────────────────────────────────────

    void RunMLDetect()
    {
        // Ertelenmiş inference: önce bir önceki Schedule'ın sonucunu oku (GPU çoktan
        // bitirdi — bekleme yok), sonra yeni kareyi gönder. Donma düzeltmesi.
        if (++_mlFrame % InferenceInterval == 0)
        {
            if (_inferencePending) ReadInferenceResult();

            FillInputTensor();
            try
            {
                _worker.Schedule(_inputTensor);
                _inferencePending = true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CalibPoseDetector] Inference hatası → optik akış: {ex.Message}");
                IsMLActive = false;
                return;
            }
        }

        // Yumuşatılmış keypoint'lerden açı + gövde eğimi güncelle (her frame)
        UpdateAnglesFromKeypoints();
        UpdateLean();

        TickDetections();
    }

    // Önceki Schedule'ın çıktısını oku ve EMA + dead-zone uygula
    void ReadInferenceResult()
    {
        var output = _worker.PeekOutput() as Tensor<float>;
        var cpu    = output.ReadbackAndClone();

        // MoveNet çıkış şekli: [1, 1, 17, 3] — flat indeks = k*3 + c
        for (int k = 0; k < 17; k++)
        {
            _kp[k, 0] = cpu[k * 3 + 0]; // y  (0=en üst)
            _kp[k, 1] = cpu[k * 3 + 1]; // x  (0=sol)
            _kp[k, 2] = cpu[k * 3 + 2]; // güven
        }
        cpu.Dispose();
        _inferencePending = false;
        _poseDirty        = true;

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
                // Dead-zone: küçük dalgalanmaları yok say, yalnızca anlamlı hareket EMA'ya girsin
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
        float sx = (float)_w  / 192f;
        float sy = (float)_h  / 192f;

        for (int y = 0; y < 192; y++)
        {
            // _curr: y=0 alt satır. MoveNet'e üstten-alta sıraya göre beslenmeli → flip Y.
            int srcY = _h - 1 - Mathf.Clamp((int)(y * sy), 0, _h - 1);
            int row  = y * 192 * 3;

            for (int x = 0; x < 192; x++)
            {
                int srcX  = Mathf.Clamp((int)(x * sx), 0, _w - 1);
                Color32 c = _curr[srcY * _w + srcX];
                int flat  = row + x * 3;  // NHWC
                _inputBuf[flat + 0] = c.r;  // 0-255 float
                _inputBuf[flat + 1] = c.g;
                _inputBuf[flat + 2] = c.b;
            }
        }
        // Tek seferde yükle — tekil indexer yazımından çok daha hızlı
        _inputTensor.Upload(_inputBuf);
    }

    void UpdateAnglesFromKeypoints()
    {
        // MoveNet keypoint indeksleri:
        //   5=sol omuz, 6=sağ omuz, 7=sol dirsek, 8=sağ dirsek, 9=sol bilek, 10=sağ bilek
        //
        // WebCamTexture ham görüntüsü aynalı DEĞİL ve MoveNet anatomik etiketler;
        // kişi görüntünün neresinde olursa olsun sağ bileği kp[10] olarak verir.
        //   Oyuncunun sağ kolu → kp[6](sağ omuz) / kp[10](sağ bilek)
        //   Oyuncunun sol kolu → kp[5](sol omuz) / kp[9](sol bilek)
        // _kpSmooth kullan — yumuşatılmış değerler titreme olmadan açı verir
        float rShY = _kpSmooth[6, 0],  rShC = _kpSmooth[6, 2];
        float rWrY = _kpSmooth[10, 0], rWrX = _kpSmooth[10, 1], rWrC = _kpSmooth[10, 2];
        float rShX = _kpSmooth[6, 1];

        float lShY = _kpSmooth[5, 0],  lShC = _kpSmooth[5, 2];
        float lWrY = _kpSmooth[9, 0],  lWrX = _kpSmooth[9, 1],  lWrC = _kpSmooth[9, 2];
        float lShX = _kpSmooth[5, 1];

        if (rShC > minConfidence && rWrC > minConfidence)
        {
            float dy     = rShY - rWrY;
            float dx     = Mathf.Abs(rWrX - rShX) + 0.001f;
            float target = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
            RightAngle   = Mathf.LerpAngle(RightAngle, target, 0.35f); // ekstra yumuşatma katmanı
        }
        else
            RightAngle = Mathf.MoveTowards(RightAngle, 0f, Time.deltaTime * 40f);

        if (lShC > minConfidence && lWrC > minConfidence)
        {
            float dy     = lShY - lWrY;
            float dx     = Mathf.Abs(lWrX - lShX) + 0.001f;
            float target = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
            LeftAngle    = Mathf.LerpAngle(LeftAngle, target, 0.35f);
        }
        else
            LeftAngle = Mathf.MoveTowards(LeftAngle, 0f, Time.deltaTime * 40f);
    }

    // Gövde eğimi — WebcamInputSource ile aynı omuz/kalça yatay kayması mantığı.
    // Oturan kullanıcıda kalça kadraj dışı olabilir → omuz VE kalça güveni şartı.
    void UpdateLean()
    {
        float lSh = _kpSmooth[5, 2],  rSh = _kpSmooth[6, 2];
        float lHp = _kpSmooth[11, 2], rHp = _kpSmooth[12, 2];
        bool shOk = lSh > minConfidence && rSh > minConfidence;
        bool hpOk = lHp > minConfidence && rHp > minConfidence;

        if (shOk) _shoulderX = (_kpSmooth[5, 1]  + _kpSmooth[6, 1])  * 0.5f;
        if (hpOk) _hipX      = (_kpSmooth[11, 1] + _kpSmooth[12, 1]) * 0.5f;

        if (shOk && hpOk) LeanShift = _shoulderX - _hipX;
        else              LeanShift = Mathf.MoveTowards(LeanShift, 0f, Time.deltaTime * 0.5f);
    }

    // ─── Optik Akış (Fallback) ─────────────────────────────────────────────

    void RunOpticalFlow()
    {
        int halfW = _w / 2, halfH = _h / 2;
        float rSX = 0, rSY = 0, rW = 0;
        float lSX = 0, lSY = 0, lW = 0;

        for (int y = halfH; y < _h; y += 2)
            for (int x = 0; x < _w; x += 2)
            {
                int   i = y * _w + x;
                float m = Motion(i);
                if (m < motionThr) continue;
                if (x < halfW) { rSX += x * m; rSY += y * m; rW += m; }
                else           { lSX += x * m; lSY += y * m; lW += m; }
            }

        float shY  = _h * 0.70f;
        float rShX = _w * 0.26f;
        float lShX = _w * 0.74f;

        bool rActive = rW >= minZoneWeight;
        bool lActive = lW >= minZoneWeight;

        if (rActive)
        {
            float dy = rSY / rW - shY;
            float dx = Mathf.Max(Mathf.Abs(rSX / rW - rShX), 1f);
            RightAngle = Mathf.LerpAngle(RightAngle, Mathf.Atan2(dy, dx) * Mathf.Rad2Deg, 0.3f);
        }
        else RightAngle = Mathf.MoveTowards(RightAngle, 0f, Time.deltaTime * 80f);

        if (lActive)
        {
            float dy = lSY / lW - shY;
            float dx = Mathf.Max(Mathf.Abs(lSX / lW - lShX), 1f);
            LeftAngle = Mathf.LerpAngle(LeftAngle, Mathf.Atan2(dy, dx) * Mathf.Rad2Deg, 0.3f);
        }
        else LeftAngle = Mathf.MoveTowards(LeftAngle, 0f, Time.deltaTime * 80f);

        TickDetections();
    }

    // ─── Ortak Tetikleme ───────────────────────────────────────────────────

    // M2 göreli tetik: kişinin dinlenme tabanından belirgin yükselmesini bekler.
    // Mutlak açı kapısı YOK → kısıtlı ROM'lu kullanıcı da tetikler ve kişisel max'ı kaydedilir.
    // Emniyet ağı: autoTriggerTimeout süresinde tetik gelmezse otomatik kaydeder (kimse takılmaz).
    void TickDetections()
    {
        if (_watchStep < 0 || _fired) return;

        _stepTimer += Time.deltaTime;

        bool  confOk = CurrentConfOk();
        float signal = CurrentSignal();

        if (!_baseReady)
        {
            // Dinlenme tabanı: adımın başında kol/gövde dinlenmedeyken en düşük sinyali ölç.
            if (confOk)
            {
                _restSignal = _baseTimer <= 0f ? signal : Mathf.Min(_restSignal, signal);
                _baseTimer += Time.deltaTime;
                if (_baseTimer >= baselineDuration) _baseReady = true;
            }
        }
        else
        {
            float delta  = IsLeanStep() ? relDeltaLean : relDeltaDeg;
            bool  raised = confOk && signal > _restSignal + delta;
            if (raised)
            {
                _hold += Time.deltaTime;
                if (_hold >= holdTime) { Fire(); return; }
            }
            else _hold = Mathf.Max(0f, _hold - Time.deltaTime * 0.5f);
        }

        // Zorlanan kullanıcıya ipucu + emniyet ağı otomatik kaydı
        ShowManualHint = _stepTimer >= manualHintTime;
        if (_stepTimer >= autoTriggerTimeout) Fire();
    }

    void Fire()
    {
        if (_fired) return;
        _fired          = true;
        ShowManualHint  = false;
        switch (_watchStep)
        {
            case 0: OnRightArmDetected?.Invoke();  break;
            case 1: OnLeftArmDetected?.Invoke();   break;
            case 2: OnLeanRightDetected?.Invoke(); break;
            case 3: OnLeanLeftDetected?.Invoke();  break;
            case 4: OnBothArmsDetected?.Invoke();  break;
        }
    }

    bool IsLeanStep() => _watchStep == 2 || _watchStep == 3;

    // Adıma uygun canlı sinyal (kaldırma açısı veya |gövde eğimi|)
    float CurrentSignal()
    {
        switch (_watchStep)
        {
            case 0: return RightAngle;
            case 1: return LeftAngle;
            case 4: return Mathf.Min(RightAngle, LeftAngle); // iki kol da yükselmeli
            case 2:
            case 3: return Mathf.Abs(LeanShift);
            default: return 0f;
        }
    }

    // ML modunda ilgili keypoint güvenleri yeterli mi? Optik akışta güven kavramı yok → true.
    bool CurrentConfOk()
    {
        if (!IsMLActive) return true;
        switch (_watchStep)
        {
            case 0: return _kpSmooth[6, 2] > minConfidence && _kpSmooth[10, 2] > minConfidence;
            case 1: return _kpSmooth[5, 2] > minConfidence && _kpSmooth[9,  2] > minConfidence;
            case 4: return _kpSmooth[5, 2] > minConfidence && _kpSmooth[9,  2] > minConfidence
                        && _kpSmooth[6, 2] > minConfidence && _kpSmooth[10, 2] > minConfidence;
            case 2:
            case 3: return _kpSmooth[5,  2] > minConfidence && _kpSmooth[6,  2] > minConfidence
                        && _kpSmooth[11, 2] > minConfidence && _kpSmooth[12, 2] > minConfidence;
            default: return false;
        }
    }

    float Motion(int idx)
    {
        if ((uint)idx >= (uint)_curr.Length) return 0f;
        float dr = (_curr[idx].r - _prev[idx].r) / 255f;
        float dg = (_curr[idx].g - _prev[idx].g) / 255f;
        float db = (_curr[idx].b - _prev[idx].b) / 255f;
        return dr * dr + dg * dg + db * db;
    }

    // ─── İskelet Çizimi ────────────────────────────────────────────────────

    void DrawSkeleton()
    {
        bool rUp = RightAngle > raisedAngleDeg;
        bool lUp = LeftAngle  > raisedAngleDeg;
        Color32 rCol = rUp ? C_RAISED : C_ARM_R;
        Color32 lCol = lUp ? C_RAISED : C_ARM_L;

        int headX, headY, neckX, neckY;
        int rShPx, rShPy, lShPx, lShPy;
        int rElbX, rElbY, rWrPx, rWrPy;
        int lElbX, lElbY, lWrPx, lWrPy;
        int rHipX, rHipY, lHipX, lHipY;

        if (IsMLActive)
        {
            // MoveNet y=0 en üst; _curr y=0 en alt → çizim için Y flip.
            // X: ham (aynasız) girdi, ek flip yok.
            //
            // MoveNet anatomik etiketler:
            //   oyuncunun sağı → kp[6] (sağ omuz), kp[8](sağ dirsek), kp[10](sağ bilek)
            //   oyuncunun solu → kp[5] (sol omuz), kp[7](sol dirsek), kp[9](sol bilek)
            headX = KpPx(0);  headY = KpPy(0);
            rShPx = KpPx(6);  rShPy = KpPy(6);   // oyuncu sağ
            lShPx = KpPx(5);  lShPy = KpPy(5);   // oyuncu sol
            rElbX = KpPx(8);  rElbY = KpPy(8);
            lElbX = KpPx(7);  lElbY = KpPy(7);
            rWrPx = KpPx(10); rWrPy = KpPy(10);
            lWrPx = KpPx(9);  lWrPy = KpPy(9);
            rHipX = KpPx(12); rHipY = KpPy(12);
            lHipX = KpPx(11); lHipY = KpPy(11);
            neckX = (rShPx + lShPx) / 2;
            neckY = (rShPy + lShPy) / 2 - (int)(_h * 0.04f);
        }
        else
        {
            int hW = _w / 2;
            headX = hW;                  headY = (int)(_h * 0.91f);
            neckX = hW;                  neckY = (int)(_h * 0.80f);
            rShPx = (int)(_w * 0.30f);  rShPy = (int)(_h * 0.70f);
            lShPx = (int)(_w * 0.70f);  lShPy = (int)(_h * 0.70f);
            rHipX = (int)(_w * 0.36f);  rHipY = (int)(_h * 0.44f);
            lHipX = (int)(_w * 0.64f);  lHipY = (int)(_h * 0.44f);

            float rRad = RightAngle * Mathf.Deg2Rad;
            float lRad = LeftAngle  * Mathf.Deg2Rad;
            int upper  = (int)(_h * 0.21f);
            int lower  = (int)(_h * 0.18f);

            rElbX = rShPx - (int)(Mathf.Cos(rRad) * upper);
            rElbY = rShPy + (int)(Mathf.Sin(rRad) * upper);
            rWrPx = rElbX - (int)(Mathf.Cos(rRad) * lower);
            rWrPy = rElbY + (int)(Mathf.Sin(rRad) * lower);
            lElbX = lShPx + (int)(Mathf.Cos(lRad) * upper);
            lElbY = lShPy + (int)(Mathf.Sin(lRad) * upper);
            lWrPx = lElbX + (int)(Mathf.Cos(lRad) * lower);
            lWrPy = lElbY + (int)(Mathf.Sin(lRad) * lower);
        }

        // Gövde
        DrawLine(headX, headY, neckX, neckY, C_BONE, 2);
        DrawLine(neckX, neckY, rShPx, rShPy, C_BONE, 2);
        DrawLine(neckX, neckY, lShPx, lShPy, C_BONE, 2);
        DrawLine(neckX, neckY, (rHipX + lHipX) / 2, (rHipY + lHipY) / 2, C_BONE, 2);
        DrawLine(rShPx, rShPy, rHipX, rHipY, C_BONE, 2);
        DrawLine(lShPx, lShPy, lHipX, lHipY, C_BONE, 2);
        DrawLine(rHipX, rHipY, lHipX, lHipY, C_BONE, 2);
        // Kollar
        DrawLine(rShPx, rShPy, rElbX, rElbY, rCol, 3);
        DrawLine(rElbX, rElbY, rWrPx, rWrPy, rCol, 3);
        DrawLine(lShPx, lShPy, lElbX, lElbY, lCol, 3);
        DrawLine(lElbX, lElbY, lWrPx, lWrPy, lCol, 3);
        // Eklemler
        FillCircle(headX, headY, 8, C_JOINT);
        FillCircle(neckX, neckY, 5, C_BONE);
        FillCircle(rShPx, rShPy, 6, rCol);   FillCircle(lShPx, lShPy, 6, lCol);
        FillCircle(rElbX, rElbY, 5, rCol);   FillCircle(lElbX, lElbY, 5, lCol);
        FillCircle(rWrPx, rWrPy, 4, rCol);   FillCircle(lWrPx, lWrPy, 4, lCol);
        FillCircle(rHipX, rHipY, 5, C_BONE); FillCircle(lHipX, lHipY, 5, C_BONE);
    }

    // _kpSmooth kullan — yumuşatılmış pozisyonlar titremeden çizer
    int KpPx(int k) => (int)(_kpSmooth[k, 1] * _w);
    int KpPy(int k) => _h - 1 - (int)(_kpSmooth[k, 0] * _h);

    void DrawMotionHint()
    {
        for (int y = _h / 2; y < _h; y += 4)
            for (int x = 0; x < _w; x += 4)
            {
                float m = Motion(y * _w + x);
                if (m > motionThr * 4f)
                {
                    byte a = (byte)Mathf.Clamp(m / (motionThr * 4f) * 50f, 0f, 80f);
                    SetPx(x, y, new Color32(255, 255, 200, a));
                }
            }
    }

    // ─── Çizim Yardımcıları ────────────────────────────────────────────────

    void DrawLine(int x0, int y0, int x1, int y1, Color32 c, int t = 1)
    {
        int dx = Mathf.Abs(x1 - x0), dy = Mathf.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1,  sy = y0 < y1 ? 1 : -1;
        int err = dx - dy;
        while (true)
        {
            for (int oy = -(t - 1); oy <= (t - 1); oy++)
                for (int ox = -(t - 1); ox <= (t - 1); ox++)
                    SetPx(x0 + ox, y0 + oy, c);
            if (x0 == x1 && y0 == y1) break;
            int e2 = err * 2;
            if (e2 > -dy) { err -= dy; x0 += sx; }
            if (e2 <  dx) { err += dx; y0 += sy; }
        }
    }

    void FillCircle(int cx, int cy, int r, Color32 c)
    {
        for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
                if (dx * dx + dy * dy <= r * r)
                    SetPx(cx + dx, cy + dy, c);
    }

    void SetPx(int x, int y, Color32 c)
    {
        if ((uint)x >= (uint)_w || (uint)y >= (uint)_h) return;
        int i = y * _w + x;
        if (c.a >= 200) { _pix[i] = c; return; }
        float fa = c.a / 255f;
        float fb = _pix[i].a / 255f * (1f - fa);
        float ft = fa + fb;
        _pix[i] = ft > 0.002f
            ? new Color32(
                (byte)((c.r * fa + _pix[i].r * fb) / ft),
                (byte)((c.g * fa + _pix[i].g * fb) / ft),
                (byte)((c.b * fa + _pix[i].b * fb) / ft),
                (byte)(ft * 255f))
            : C_CLEAR;
    }
}
