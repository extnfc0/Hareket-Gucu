using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// [ESKİ SAHNE — Oyun.unity] Aktif oyunun HUD'unu RunnerSessionManager günceller.
// Oyun içi HUD elemanlarını günceller.
// Elemanları isme göre bulur — sahnede sabit isimler kullanılır.
public class HUDManager : MonoBehaviour
{
    [Header("Demo Modu")]
    [Tooltip("true = demo metinleri göster (Beklenen/Algılanan Hareket, Kamera durumu)")]
    public bool demoMode = true;

    TextMeshProUGUI _repText;
    TextMeshProUGUI _cueText;
    TextMeshProUGUI _cdText;
    Slider           _progressBar;
    GameObject       _cdPanel;

    // Demo HUD — sahne yoksa Start() içinde otomatik oluşturulur
    TextMeshProUGUI _demoExpectedText;
    TextMeshProUGUI _demoDetectedText;
    TextMeshProUGUI _demoCameraText;
    TextMeshProUGUI _demoDebugText;    // canlı webcam yoğunluk/eşik diagnostiği

    // Algılanan hareket görüntüleme zamanlayıcısı
    float _detectedTimer;
    const float DETECTED_HOLD = 1.5f;

    WebcamInputSource _webcam;

    // InputRouter aboneliklerini kaldırabilmek için lambda referansları
    Action _onMoveRightDemo, _onMoveLeftDemo, _onJumpDemo, _onDodgeRightDemo, _onDodgeLeftDemo;

    void Start()
    {
        _repText     = Find("RepCounterText");
        _cueText     = Find("ExerciseCueText");
        _cdText      = Find("CountdownText");
        _progressBar = GameObject.Find("ProgressBar")?.GetComponent<Slider>();
        _cdPanel     = GameObject.Find("CountdownPanel");

        // Demo metin elemanları — sahnede yoksa dinamik oluştur
        _demoExpectedText = Find("DemoExpectedText") ?? MakeDemoText("DemoExpectedText", new Vector2(10f, -170f));
        _demoDetectedText = Find("DemoDetectedText") ?? MakeDemoText("DemoDetectedText", new Vector2(10f, -200f));
        _demoCameraText   = Find("DemoCameraText")   ?? MakeDemoText("DemoCameraText",   new Vector2(10f, -230f));
        _demoDebugText    = Find("DemoDebugText")    ?? MakeDemoText("DemoDebugText",     new Vector2(10f, -260f), 12f, new Vector2(520f, 90f));

        _webcam = UnityEngine.Object.FindAnyObjectByType<WebcamInputSource>();

        // ROM (hareket açıklığı) çubukları — ayrı bileşen, kendi UI'sını kurar
        if (UnityEngine.Object.FindAnyObjectByType<RomBarUI>() == null)
            gameObject.AddComponent<RomBarUI>();

        if (SessionManager.Instance != null)
        {
            SessionManager.Instance.OnRepCompleted  += OnRepUpdate;
            SessionManager.Instance.OnCountdownTick += OnCountdown;
        }

        // InputRouter'dan algılanan hareket bilgisi al
        if (InputRouter.Instance != null)
        {
            _onMoveRightDemo  = () => ShowDetected("Sağa Git");
            _onMoveLeftDemo   = () => ShowDetected("Sola Git");
            _onJumpDemo       = () => ShowDetected("Zıpla");
            _onDodgeRightDemo = () => ShowDetected("Sağa Kaç");
            _onDodgeLeftDemo  = () => ShowDetected("Sola Kaç");

            InputRouter.Instance.OnMoveRight  += _onMoveRightDemo;
            InputRouter.Instance.OnMoveLeft   += _onMoveLeftDemo;
            InputRouter.Instance.OnJump       += _onJumpDemo;
            InputRouter.Instance.OnDodgeRight += _onDodgeRightDemo;
            InputRouter.Instance.OnDodgeLeft  += _onDodgeLeftDemo;
        }

        OnRepUpdate(0);
        if (_cdPanel != null) _cdPanel.SetActive(true);

        // Başlangıç demo metinlerini ayarla
        if (_demoDetectedText != null) _demoDetectedText.text = "Algılanan Hareket: —";
    }

    void OnDestroy()
    {
        if (SessionManager.Instance != null)
        {
            SessionManager.Instance.OnRepCompleted  -= OnRepUpdate;
            SessionManager.Instance.OnCountdownTick -= OnCountdown;
        }

        if (InputRouter.Instance != null)
        {
            InputRouter.Instance.OnMoveRight  -= _onMoveRightDemo;
            InputRouter.Instance.OnMoveLeft   -= _onMoveLeftDemo;
            InputRouter.Instance.OnJump       -= _onJumpDemo;
            InputRouter.Instance.OnDodgeRight -= _onDodgeRightDemo;
            InputRouter.Instance.OnDodgeLeft  -= _onDodgeLeftDemo;
        }
    }

    void Update()
    {
        // ExerciseCueText her zaman güncellenir (demoMode bağımsız)
        if (_cueText != null && CourseManager.Instance != null)
            _cueText.text = CourseManager.Instance.HasCurrentObstacle
                ? CueFor(CourseManager.Instance.GetCurrentObstacleType())
                : "Bitişe doğru koş!";

        // İlerleme çubuğu parkur konumunu gösterir — toplamadan bağımsız hep ilerler
        if (_progressBar != null && CourseManager.Instance != null)
            _progressBar.value = CourseManager.Instance.CourseProgress01;

        // Demo elemanlarını göster / gizle
        bool show = demoMode;
        if (_demoExpectedText != null) _demoExpectedText.gameObject.SetActive(show);
        if (_demoDetectedText != null) _demoDetectedText.gameObject.SetActive(show);
        if (_demoCameraText   != null) _demoCameraText.gameObject.SetActive(show);
        if (_demoDebugText    != null) _demoDebugText.gameObject.SetActive(show);

        if (!demoMode) return;

        // Beklenen hareket
        if (_demoExpectedText != null && CourseManager.Instance != null)
            _demoExpectedText.text = "Beklenen Hareket: " +
                ActionLabel(CourseManager.Instance.GetCurrentObstacleType());

        // Algılanan hareket zamanlayıcı — süre dolunca tire göster
        if (_detectedTimer > 0f)
        {
            _detectedTimer -= Time.deltaTime;
            if (_detectedTimer <= 0f && _demoDetectedText != null)
                _demoDetectedText.text = "Algılanan Hareket: —";
        }

        // Kamera durumu
        if (_demoCameraText != null)
            _demoCameraText.text = CameraStatusText();

        // Canlı webcam diagnostiği
        if (_demoDebugText != null)
            _demoDebugText.text = WebcamDiagText();
    }

    // --- Demo yardımcıları ---

    void ShowDetected(string label)
    {
        if (_demoDetectedText == null) return;
        _demoDetectedText.text = "Algılanan Hareket: " + label;
        _detectedTimer = DETECTED_HOLD;
    }

    // WebcamInputSource'un mevcut public durumundan Türkçe durum metni üretir
    string CameraStatusText()
    {
        if (_webcam == null || !_webcam.enableWebcamInput)
            return "Kamera: Bulunamadı - klavye ile devam et";
        if (!_webcam.IsWebcamReady)
            return "Kamera: Bağlanıyor...";
        if (_webcam.ImageTooDark)
            return "Kamera: GÖRÜNTÜ KARANLIK! Işığı aç / kamera kapağını ve kamerayı kullanan diğer uygulamaları (OBS vb.) kontrol et";
        if (!_webcam.IsCalibrated)
            return "Kamera: Kalibrasyon yapılıyor";
        return "Kamera: Hazır";
    }

    // Canlı webcam diagnostiği — Her karede yoğunluk/eşik/durum gösterir
    string WebcamDiagText()
    {
        if (_webcam == null)
            return "Webcam: yok | enableWebcamInput: N/A";

        bool   rdy    = _webcam.IsWebcamReady;
        bool   cal    = _webcam.IsCalibrated;
        string enable = _webcam.enableWebcamInput ? "ON" : "OFF";

        if (!rdy)
            return $"enableWebcamInput:{enable}  Hazır:HAYIR  Kalibrasyon:HAYIR";

        float lAng = _webcam.DbgIntUL, rAng = _webcam.DbgIntUR;
        float thr  = _webcam.DbgThrUL;
        float lean = _webcam.DbgShift;
        string stateR = _webcam.DbgZoneUR;
        string stateL = _webcam.DbgZoneUL;
        string last   = _webcam.LastFiredAction;

        return $"Sol Kol Açı: {lAng:F1}°/{thr:F0}° [{stateL}]\n" +
               $"Sağ Kol Açı: {rAng:F1}°/{thr:F0}° [{stateR}]\n" +
               $"Gövde Eğim: {lean:+0.00;-0.00}\n" +
               $"Son Aksiyon: {last}  |  Kalibrasyon:{(cal ? "OK" : "...")}  enable:{enable}";
    }

    // Sahnede yoksa HUDCanvas altında TMP metin objesi oluşturur
    TextMeshProUGUI MakeDemoText(string objName, Vector2 anchoredPos,
                                 float fontSize = 15f, Vector2 sizeDelta = default)
    {
        var canvas = GameObject.Find("HUDCanvas");
        if (canvas == null) return null;

        var go = new GameObject(objName);
        go.transform.SetParent(canvas.transform, false);

        if (sizeDelta == default) sizeDelta = new Vector2(420f, 28f);

        var rt              = go.AddComponent<RectTransform>();
        rt.anchorMin        = new Vector2(0f, 1f);
        rt.anchorMax        = new Vector2(0f, 1f);
        rt.pivot            = new Vector2(0f, 1f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta        = sizeDelta;

        var tmp         = go.AddComponent<TextMeshProUGUI>();
        tmp.fontSize    = fontSize;
        tmp.color       = new Color(1f, 1f, 0.6f); // açık sarı — HUD üzerinde okunabilir
        return tmp;
    }

    // --- Mevcut HUD ---

    // Yalnızca pozitif sayaç — kaçırılanlar hiçbir yerde gösterilmez (rehab ilkesi)
    void OnRepUpdate(int reps)
    {
        if (_repText != null)
            _repText.text = string.Format("Toplanan: {0}", reps);
    }

    void OnCountdown(int val)
    {
        if (_cdText == null) return;
        _cdText.text = val == 0 ? "Başla!" : val.ToString();
        if (val == 0) Invoke(nameof(HideCountdown), 0.8f);
    }

    void HideCountdown()
    {
        if (_cdPanel != null) _cdPanel.SetActive(false);
    }

    static string CueFor(ObstacleType t)
    {
        switch (t)
        {
            case ObstacleType.RightGate:   return "D  →  Sağa git!";
            case ObstacleType.LeftGate:    return "A  →  Sola git!";
            case ObstacleType.Barrier:     return "Boşluk  →  Zıpla!";
            case ObstacleType.RightHazard: return "E  →  Sağa kaç!";
            case ObstacleType.LeftHazard:  return "Q  →  Sola kaç!";
            default:                       return "";
        }
    }

    static string ActionLabel(ObstacleType t)
    {
        switch (t)
        {
            case ObstacleType.RightGate:   return "Sağa Git";
            case ObstacleType.LeftGate:    return "Sola Git";
            case ObstacleType.Barrier:     return "Zıpla";
            case ObstacleType.RightHazard: return "Sağa Kaç";
            case ObstacleType.LeftHazard:  return "Sola Kaç";
            default:                       return "—";
        }
    }

    static TextMeshProUGUI Find(string n) =>
        GameObject.Find(n)?.GetComponent<TextMeshProUGUI>();
}
