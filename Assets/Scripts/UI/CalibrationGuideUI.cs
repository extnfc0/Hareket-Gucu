using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Kalibrasyon ekranına iki sütunlu hareket rehberi ekler.
// Sol sütun: canlı webcam önizleme (veya "kamera yok" yer tutucu).
// Sağ sütun: prosedürel silüet, talimat metinleri, durum, butonlar.
// CalibrationGuideUI, KalibrasyonPanel'e eklenir ve eski UI elemanlarını gizler.
public class CalibrationGuideUI : MonoBehaviour
{
    public event Action OnBaslatTiklandi;
    public event Action OnAnaMenuTiklandi;
    public event Action OnHareketAlgilandi;

    // Dışarıdan güncellenir
    public void AdimGoster(int stepIndex, string egzersizAdi, string talimat, string oyunEylemi)
    {
        EnsureInitialized();
        _currentStepIndex = stepIndex;
        _hareketAlgilandi = false;
        _manualHintShown  = false;

        if (_egzersizAdiText   != null) _egzersizAdiText.text   = egzersizAdi;
        if (_talimatText       != null) _talimatText.text       = talimat;
        // Not: emoji LiberationSans'ta yok — düz metin ön ek kullanılır.
        if (_oyunEylemiText    != null) _oyunEylemiText.text    = "Oyunda: " + oyunEylemi;
        if (_keyHintText       != null) _keyHintText.text       = KeyHintForStep(stepIndex);

        SetDurum("Kameranın karşısına geç ve hareketi dene.", false);
        UpdateSilhouette(stepIndex);
        if (_poseDetector != null) _poseDetector.SetWatchStep(stepIndex);

        SetBaslatGorunum(false);
    }

    public void SetDurum(string mesaj, bool basarili)
    {
        if (_statusText == null) return;
        _statusText.text  = mesaj;
        _statusText.color = basarili
            ? new Color(0.2f, 0.9f, 0.2f)
            : new Color(1f, 1f, 0.6f);
    }

    public void SetBaslatGorunum(bool goster)
    {
        if (_baslatBtn != null) _baslatBtn.gameObject.SetActive(goster);
        // KalibHazirButton her zaman gizli — hareket otomatik kaydeder
    }

    // Kalibrasyon bitince geri sayım başlatır, onTamamlandi çağrıldığında oyun yüklenir.
    public void StartCountdown(Action onTamamlandi)
    {
        _currentStepIndex = -1;
        SetBaslatGorunum(false);
        if (_talimatText    != null) _talimatText.text    = "";
        if (_oyunEylemiText != null) _oyunEylemiText.text = "";
        if (_keyHintText    != null) _keyHintText.text    = "";
        StartCoroutine(GeriSayimCoroutine(onTamamlandi));
    }

    // Mevcut KalibrasyonPanel'deki eski UI elemanlarını gizler
    public void GizleEskiUI(GameObject panel)
    {
        string[] gizlenecek = {
            "KalibIlerlemeText", "KalibBaslikText", "KalibAciklamaText",
            "KalibDurumText",    "KalibSlider",     "KalibHazirButton",
            "PanelTitle",        "Line_4",          "Line_0",
            "Line_1",            "Line_2",          "Line_3",
            "Line_5",            "Line_7"
        };
        foreach (var n in gizlenecek)
        {
            var t = FindT(panel.transform, n);
            if (t != null) t.gameObject.SetActive(false);
        }
        // KalibGeriButton yerini koru; sadece taşı
        _kalibHazirBtn = FindT(panel.transform, "KalibHazirButton")?.gameObject;
    }

    // ─── Private ────────────────────────────────────────────────────

    int  _currentStepIndex = -1;
    bool _hareketAlgilandi;
    bool _initialized;

    // Silüet nesneleri
    RectTransform _silRoot;
    Image         _head, _torso, _armR, _armL, _legR, _legL;

    // Metin alanları
    TextMeshProUGUI _egzersizAdiText;
    TextMeshProUGUI _talimatText;
    TextMeshProUGUI _oyunEylemiText;
    TextMeshProUGUI _keyHintText;
    TextMeshProUGUI _statusText;

    // Butonlar
    Button _baslatBtn;

    // Webcam önizleme — KalibrasyonManager'ın kendi kamerası kullanılır
    RawImage           _webcamImage;
    RawImage           _poseOverlayImage;
    TextMeshProUGUI    _webcamStatusText;
    KalibrasyonManager _kalibManager;
    CalibPoseDetector  _poseDetector;

    // Eski UI referansı
    GameObject _kalibHazirBtn;

    // InputRouter lambdaları
    Action _onRight, _onLeft, _onJump, _onDodgeRight, _onDodgeLeft;

    static readonly Color COL_BODY    = new Color(0.75f, 0.75f, 0.75f, 1f);
    static readonly Color COL_ACTIVE  = new Color(0.3f, 0.95f, 0.4f, 1f);
    static readonly Color COL_DIM     = new Color(0.4f, 0.4f, 0.4f, 0.5f);

    void Awake()
    {
        EnsureInitialized();
    }

    void Start()
    {
        _kalibManager = UnityEngine.Object.FindAnyObjectByType<KalibrasyonManager>();
        SubscribeInput();
        InitPoseDetector();
    }

    void InitPoseDetector()
    {
        _poseDetector = gameObject.AddComponent<CalibPoseDetector>();
        _poseDetector.OnRightArmDetected  += OnPoseRight;
        _poseDetector.OnLeftArmDetected   += OnPoseLeft;
        _poseDetector.OnBothArmsDetected  += OnPoseBoth;
        _poseDetector.OnLeanRightDetected += OnPoseLeanRight;
        _poseDetector.OnLeanLeftDetected  += OnPoseLeanLeft;

        // M2 — kayıt sırasında KalibrasyonManager bu detector'dan canlı açı okur
        if (_kalibManager != null) _kalibManager.SetPoseDetector(_poseDetector);

        // Webcam henüz açılmamış olabilir — UpdateWebcam bağlantıyı kuracak
    }

    void OnPoseRight()     { if (_currentStepIndex == 0 && !_hareketAlgilandi) TetiklendiGoster(); }
    void OnPoseLeft()      { if (_currentStepIndex == 1 && !_hareketAlgilandi) TetiklendiGoster(); }
    void OnPoseBoth()      { if (_currentStepIndex == 4 && !_hareketAlgilandi) TetiklendiGoster(); }
    void OnPoseLeanRight() { if (_currentStepIndex == 2 && !_hareketAlgilandi) TetiklendiGoster(); }
    void OnPoseLeanLeft()  { if (_currentStepIndex == 3 && !_hareketAlgilandi) TetiklendiGoster(); }

    void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;
        Build();
    }

    void OnDestroy()
    {
        UnsubscribeInput();
        if (_poseDetector != null)
        {
            _poseDetector.OnRightArmDetected  -= OnPoseRight;
            _poseDetector.OnLeftArmDetected   -= OnPoseLeft;
            _poseDetector.OnBothArmsDetected  -= OnPoseBoth;
            _poseDetector.OnLeanRightDetected -= OnPoseLeanRight;
            _poseDetector.OnLeanLeftDetected  -= OnPoseLeanLeft;
        }
    }

    void Update()
    {
        UpdateWebcam();
        CheckKlavyeTesti();
        CheckManualHint();
    }

    // M2: kullanıcı hareketi tetikleyemiyorsa (kısıtlı ROM / kamera zorlanıyor) yönlendir.
    // CalibPoseDetector autoTriggerTimeout dolunca zaten otomatik kaydeder.
    bool _manualHintShown;
    void CheckManualHint()
    {
        if (_poseDetector == null || _currentStepIndex < 0 || _hareketAlgilandi)
        {
            _manualHintShown = false;
            return;
        }
        if (_poseDetector.ShowManualHint && !_manualHintShown)
        {
            _manualHintShown = true;
            SetDurum("Zorlanıyorsan elinden geldiğince yap ve BEKLE —\notomatik kaydedilecek.", false);
        }
    }

    // ─── Layout inşası ──────────────────────────────────────────────

    void Build()
    {
        var selfRT = (RectTransform)transform;
        // Kapsayıcı — KalibrasyonPanel'i tamamen kaplar
        var container = MakeRT("KalibGuideContainer", selfRT,
                               Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // Sol sütun — webcam
        var leftCol  = MakeRT("LeftCol", container,
                              new Vector2(0, 0), new Vector2(0.42f, 1),
                              new Vector2(8, 50), new Vector2(-4, -8));
        BuildWebcamPanel(leftCol);

        // Sağ sütun — silüet + metin
        var rightCol = MakeRT("RightCol", container,
                              new Vector2(0.42f, 0), Vector2.one,
                              new Vector2(4, 50), new Vector2(-8, -8));
        BuildGuidePanel(rightCol);

        // Geri butonu konumunu koru (hala KalibrasyonPanel'in bir alt objesi)
    }

    void BuildWebcamPanel(RectTransform parent)
    {
        // Arka plan
        var bg = MakeRT("WebcamBG", parent, Vector2.zero, Vector2.one,
                        Vector2.zero, new Vector2(0, -60));
        AddImage(bg, new Color(0.05f, 0.05f, 0.1f, 1f));

        // Webcam RawImage
        var feedRT  = MakeRT("WebcamFeedGuide", bg, Vector2.zero, Vector2.one,
                             new Vector2(4, 30), new Vector2(-4, -4));
        _webcamImage = feedRT.gameObject.AddComponent<RawImage>();

        // Pose iskelet overlay (webcam'in tam üstünde, şeffaf)
        var overlayRT = MakeRT("PoseOverlay", bg, Vector2.zero, Vector2.one,
                               new Vector2(4, 30), new Vector2(-4, -4));
        _poseOverlayImage              = overlayRT.gameObject.AddComponent<RawImage>();
        _poseOverlayImage.color        = Color.white;
        _poseOverlayImage.raycastTarget = false;

        // Durum etiketi
        var labelRT = MakeRT("WebcamGuideLabel", parent,
                             new Vector2(0, 0), new Vector2(1, 0),
                             new Vector2(0, 4), new Vector2(0, 52));
        _webcamStatusText = AddTMP(labelRT, "Kamera bağlanıyor...", 12f,
                                   TextAlignmentOptions.Center, Color.white);
    }

    void BuildGuidePanel(RectTransform parent)
    {
        // Egzersiz adı
        var nameRT = MakeRT("EgzAdiText", parent,
                            new Vector2(0, 1), new Vector2(1, 1),
                            new Vector2(0, -56), new Vector2(0, -16));
        _egzersizAdiText = AddTMP(nameRT, "", 18f, TextAlignmentOptions.Center,
                                  new Color(1f, 0.87f, 0.2f));

        // Silüet alanı
        var silArea = MakeRT("SilhouetteArea", parent,
                             new Vector2(0, 0.35f), new Vector2(1, 0.88f),
                             new Vector2(8, 4), new Vector2(-8, -4));
        AddImage(silArea, new Color(0.08f, 0.1f, 0.15f, 0.8f));
        _silRoot = MakeRT("SilRoot", silArea,
                          new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                          new Vector2(-80, -120), new Vector2(80, 120));
        BuildSilhouette();

        // Talimat metni
        var talRT = MakeRT("TalimatText", parent,
                           new Vector2(0, 0.22f), new Vector2(1, 0.35f),
                           new Vector2(4, 2), new Vector2(-4, -2));
        _talimatText = AddTMP(talRT, "", 13f, TextAlignmentOptions.Center, Color.white);
        _talimatText.enableWordWrapping = true;

        // Oyun eylemi
        var eyRT = MakeRT("OyunEylemiText", parent,
                          new Vector2(0, 0.14f), new Vector2(1, 0.22f),
                          new Vector2(4, 0), new Vector2(-4, 0));
        _oyunEylemiText = AddTMP(eyRT, "", 11f, TextAlignmentOptions.Center,
                                 new Color(0.6f, 0.9f, 1f));

        // Klavye ipucu
        var khRT = MakeRT("KeyHintText", parent,
                          new Vector2(0, 0.06f), new Vector2(1, 0.14f),
                          new Vector2(4, 0), new Vector2(-4, 0));
        _keyHintText = AddTMP(khRT, "", 11f, TextAlignmentOptions.Center,
                              new Color(0.7f, 0.7f, 0.7f));

        // Durum metni
        var durRT = MakeRT("KalibStatusText", parent,
                           new Vector2(0, 0), new Vector2(1, 0.06f),
                           new Vector2(4, 52), new Vector2(-4, 0));
        _statusText = AddTMP(durRT, "Kameranın karşısına geç.", 12f,
                             TextAlignmentOptions.Center, new Color(1f, 1f, 0.6f));
        _statusText.enableWordWrapping = true;

        // Başlat butonu (başlangıçta gizli)
        var baslatRT = MakeRT("BaslatOyunBtn", parent,
                              new Vector2(0.05f, 0), new Vector2(0.95f, 0),
                              new Vector2(0, 6), new Vector2(0, 46));
        var baslatImg = baslatRT.gameObject.AddComponent<Image>();
        baslatImg.color = new Color(0.2f, 0.7f, 0.25f);
        _baslatBtn = baslatRT.gameObject.AddComponent<Button>();
        _baslatBtn.targetGraphic = baslatImg;
        var baslatLbl = MakeRT("Lbl", baslatRT,
                               Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        AddTMP(baslatLbl, "Başlat", 16f, TextAlignmentOptions.Center, Color.white);
        _baslatBtn.onClick.AddListener(() => OnBaslatTiklandi?.Invoke());
        _baslatBtn.gameObject.SetActive(false);
    }

    // ─── Silüet oluşturma ───────────────────────────────────────────

    void BuildSilhouette()
    {
        // Pozisyonlar silRoot merkezine göre (px)
        _head  = SilPart("Head",  new Vector2(  0, 85), new Vector2(34, 34));
        _torso = SilPart("Torso", new Vector2(  0, 25), new Vector2(22, 64));
        _armR  = SilPart("ArmR",  new Vector2( 34, 32), new Vector2(16, 52));
        _armL  = SilPart("ArmL",  new Vector2(-34, 32), new Vector2(16, 52));
        _legR  = SilPart("LegR",  new Vector2( 13,-52), new Vector2(16, 60));
        _legL  = SilPart("LegL",  new Vector2(-13,-52), new Vector2(16, 60));

        SetAllBodyColor(COL_BODY);
    }

    Image SilPart(string n, Vector2 pos, Vector2 size)
    {
        var rt = new GameObject(n).AddComponent<RectTransform>();
        rt.SetParent(_silRoot, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot     = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta        = size;
        return rt.gameObject.AddComponent<Image>();
    }

    void UpdateSilhouette(int step)
    {
        EnsureInitialized();
        if (_silRoot == null)
        {
            Debug.LogWarning("[CalibrationGuideUI] UpdateSilhouette: _silRoot is null after init — skipping.");
            return;
        }
        // Silüet kökünü sıfırla
        _silRoot.localRotation = Quaternion.identity;
        _armR.rectTransform.localRotation = Quaternion.identity;
        _armL.rectTransform.localRotation = Quaternion.identity;
        _armR.rectTransform.anchoredPosition = new Vector2( 34, 32);
        _armL.rectTransform.anchoredPosition = new Vector2(-34, 32);

        SetAllBodyColor(COL_BODY);

        switch (step)
        {
            case 0: // Sağ kolu yana kaldırma
                _armR.color = COL_ACTIVE;
                _armR.rectTransform.anchoredPosition = new Vector2(58, 60);
                _armR.rectTransform.localRotation    = Quaternion.Euler(0, 0, -60);
                _armL.color = COL_DIM;
                break;

            case 1: // Sol kolu yana kaldırma
                _armL.color = COL_ACTIVE;
                _armL.rectTransform.anchoredPosition = new Vector2(-58, 60);
                _armL.rectTransform.localRotation    = Quaternion.Euler(0, 0, 60);
                _armR.color = COL_DIM;
                break;

            case 2: // Gövdeyi sağa eğme
                _torso.color = COL_ACTIVE;
                _head.color  = COL_ACTIVE;
                _silRoot.localRotation = Quaternion.Euler(0, 0, -22);
                break;

            case 3: // Gövdeyi sola eğme
                _torso.color = COL_ACTIVE;
                _head.color  = COL_ACTIVE;
                _silRoot.localRotation = Quaternion.Euler(0, 0, 22);
                break;

            case 4: // İki kolu yukarı kaldırma → Zıpla
                _armR.color = COL_ACTIVE;
                _armL.color = COL_ACTIVE;
                _armR.rectTransform.anchoredPosition = new Vector2(52, 68);
                _armR.rectTransform.localRotation    = Quaternion.Euler(0, 0, -60);
                _armL.rectTransform.anchoredPosition = new Vector2(-52, 68);
                _armL.rectTransform.localRotation    = Quaternion.Euler(0, 0, 60);
                break;
        }
    }

    void SetAllBodyColor(Color c)
    {
        if (_head  != null) _head.color  = c;
        if (_torso != null) _torso.color = c;
        if (_armR  != null) _armR.color  = c;
        if (_armL  != null) _armL.color  = c;
        if (_legR  != null) _legR.color  = c;
        if (_legL  != null) _legL.color  = c;
    }

    // ─── Webcam önizleme ────────────────────────────────────────────
    // KalibrasyonManager'ın kayıt kamerası aynı zamanda önizleme olarak kullanılır.
    // Oyun sahnesindeki WebcamInputSource'a bağımlılık yoktur.

    void UpdateWebcam()
    {
        if (_webcamImage == null || _webcamStatusText == null) return;

        if (_kalibManager == null)
        {
            _webcamStatusText.text = "Kamera bulunamadı.\nKlavye ile devam edebilirsin.";
            return;
        }

        var tex = _kalibManager.PreviewTexture;

        if (tex == null)
        {
            // Kamera henüz başlatılmadı veya izin verilmedi
            _webcamStatusText.text = "Kamera bulunamadı.\nKlavye ile devam edebilirsin.";
            return;
        }

        // Kamera mevcut ama henüz hazır değil
        if (!tex.isPlaying || tex.width <= 16)
        {
            _webcamStatusText.text = "Kamera bağlanıyor...";
            return;
        }

        // İlk frame geldiğinde texture'ı bağla
        if (_webcamImage.texture == null)
        {
            _webcamImage.texture = tex;
            _webcamImage.rectTransform.localScale = new Vector3(-1f, 1f, 1f); // ayna

            // Overlay da aynı scale — webcam aynasıyla hizalanır
            if (_poseOverlayImage != null)
                _poseOverlayImage.rectTransform.localScale = new Vector3(-1f, 1f, 1f);

            // Detector'ı şimdi başlat (kamera hazır)
            if (_poseDetector != null && !_poseDetector.IsReady)
            {
                _poseDetector.Init(tex, _poseOverlayImage);
                if (_currentStepIndex >= 0)
                    _poseDetector.SetWatchStep(_currentStepIndex);
            }
        }

        if (_poseDetector != null && _poseDetector.IsReady && _poseDetector.ImageTooDark)
            _webcamStatusText.text = "GÖRÜNTÜ KARANLIK!\nIşığı aç, kamera kapağını ve\nkamerayı kullanan diğer uygulamaları\n(OBS vb.) kontrol et.";
        else
            _webcamStatusText.text = _poseDetector != null && _poseDetector.IsReady
                ? "" : "Kamera hazırlanıyor...";
    }

    // ─── Klavye testi ───────────────────────────────────────────────

    void CheckKlavyeTesti()
    {
        if (_currentStepIndex < 0 || _hareketAlgilandi) return;

        bool tetiklendi = false;
        switch (_currentStepIndex)
        {
            case 0: tetiklendi = Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow); break;
            case 1: tetiklendi = Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow);  break;
            case 2: tetiklendi = Input.GetKeyDown(KeyCode.E); break;
            case 3: tetiklendi = Input.GetKeyDown(KeyCode.Q); break;
            case 4: tetiklendi = Input.GetKeyDown(KeyCode.Space)
                               || Input.GetKeyDown(KeyCode.W)
                               || Input.GetKeyDown(KeyCode.UpArrow); break;
        }
        if (tetiklendi) TetiklendiGoster();
    }

    void TetiklendiGoster()
    {
        _hareketAlgilandi = true;
        SetDurum("Hareket algılandı! Kaydediliyor...", true);
        SetAllBodyColor(COL_ACTIVE);
        OnHareketAlgilandi?.Invoke();
    }

    System.Collections.IEnumerator GeriSayimCoroutine(Action onTamamlandi)
    {
        SetAllBodyColor(COL_ACTIVE);
        if (_egzersizAdiText != null) _egzersizAdiText.text = "Kalibrasyon Tamam!";
        SetDurum("Oyun basliyor...", true);
        yield return new WaitForSeconds(0.6f);

        for (int i = 3; i >= 1; i--)
        {
            if (_egzersizAdiText != null) _egzersizAdiText.text = i.ToString();
            yield return new WaitForSeconds(1f);
        }

        onTamamlandi?.Invoke();
    }

    // ─── InputRouter abonelikleri (webcam algılama için) ────────────

    void SubscribeInput()
    {
        if (InputRouter.Instance == null) return;

        _onRight      = () => { if (_currentStepIndex == 0) TetiklendiGoster(); };
        _onLeft       = () => { if (_currentStepIndex == 1) TetiklendiGoster(); };
        _onDodgeRight = () => { if (_currentStepIndex == 2) TetiklendiGoster(); };
        _onDodgeLeft  = () => { if (_currentStepIndex == 3) TetiklendiGoster(); };
        _onJump       = () => { if (_currentStepIndex == 4) TetiklendiGoster(); };

        InputRouter.Instance.OnMoveRight  += _onRight;
        InputRouter.Instance.OnMoveLeft   += _onLeft;
        InputRouter.Instance.OnDodgeRight += _onDodgeRight;
        InputRouter.Instance.OnDodgeLeft  += _onDodgeLeft;
        InputRouter.Instance.OnJump       += _onJump;
    }

    void UnsubscribeInput()
    {
        if (InputRouter.Instance == null) return;
        InputRouter.Instance.OnMoveRight  -= _onRight;
        InputRouter.Instance.OnMoveLeft   -= _onLeft;
        InputRouter.Instance.OnDodgeRight -= _onDodgeRight;
        InputRouter.Instance.OnDodgeLeft  -= _onDodgeLeft;
        InputRouter.Instance.OnJump       -= _onJump;
    }

    // ─── Adım eşleme yardımcıları ──────────────────────────────────

    static string KeyHintForStep(int step)
    {
        switch (step)
        {
            case 0: return "Klavye testi: D veya → tuşu";
            case 1: return "Klavye testi: A veya ← tuşu";
            case 2: return "Klavye testi: E tuşu";
            case 3: return "Klavye testi: Q tuşu";
            case 4: return "Klavye testi: Boşluk / W / ↑ tuşu";
            default: return "";
        }
    }

    // ─── UI fabrika yardımcıları ────────────────────────────────────

    static RectTransform MakeRT(string name, RectTransform parent,
                                Vector2 anchorMin, Vector2 anchorMax,
                                Vector2 offsetMin, Vector2 offsetMax)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt       = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        return rt;
    }

    static Image AddImage(RectTransform rt, Color color)
    {
        var img   = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static TextMeshProUGUI AddTMP(RectTransform rt, string text,
                                  float size, TextAlignmentOptions align, Color color)
    {
        var tmp              = rt.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text             = text;
        tmp.fontSize         = size;
        tmp.alignment        = align;
        tmp.color            = color;
        tmp.raycastTarget    = false;
        return tmp;
    }

    static Transform FindT(Transform p, string n)
    {
        if (p.name == n) return p;
        for (int i = 0; i < p.childCount; i++)
        {
            var r = FindT(p.GetChild(i), n);
            if (r != null) return r;
        }
        return null;
    }
}
