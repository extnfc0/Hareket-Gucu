using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Kalibrasyon ekranında kullanıcının hareket kapasitesini webcam'den kaydeder.
// Webcam yoksa veya izin verilmezse sessizce atlar — klavye modu etkilenmez.
public class KalibrasyonManager : MonoBehaviour
{
    public event Action<int, int> OnStepComplete; // (tamamlanan adım, toplam adım)
    public event Action           OnAllComplete;

    public int  CurrentStep  { get; private set; }
    public bool IsRecording  { get; private set; }

    // Adım başına kayıt süresi (saniye)
    const float KAYIT_SURESI = 3f;

    // Hangi kalibrasyon indeksleri bu seansta sorulur
    // 0=SağKol, 1=SolKol, 2=SağaEğilme, 3=SolaEğilme, 4=İkiKol(Zıpla)
    static readonly string[] TumBasliklar = {
        "Sağ Kol",
        "Sol Kol",
        "Sağa Eğilme",
        "Sola Eğilme",
        "İki Kol Yukarı"
    };
    static readonly string[] TumAciklamalar = {
        "Sağ kolunu kaldırabildiğin kadar kaldır ve bu pozisyonu koru",
        "Sol kolunu kaldırabildiğin kadar kaldır ve bu pozisyonu koru",
        "Gövdeni sağa eğebildiğin kadar eğ ve bu pozisyonu koru",
        "Gövdeni sola eğebildiğin kadar eğ ve bu pozisyonu koru",
        "İki kolunu birden yavaşça yukarı kaldır ve bu pozisyonu koru"
    };

    // Kalibrasyon önizleme kamerası — CalibrationGuideUI tarafından okunur
    public WebCamTexture PreviewTexture => _cam;
    public bool          PreviewHazir   => _camHazir;

    int[]         _adimler;
    Slider        _ilerlemeCubugu;

    WebCamTexture _cam;
    bool          _camHazir;

    // M2 — kayıt sırasında canlı kol açısı/eğim bu detector'dan okunur.
    // CalibrationGuideUI ile aynı kamerayı (PreviewTexture) işler; ayrı piksel
    // farkı hesabına gerek kalmaz. Atanmazsa (kamerasız) tepe değer 0 kaydedilir.
    CalibPoseDetector _detector;
    public void SetPoseDetector(CalibPoseDetector detector) => _detector = detector;

    // --- Dışarıdan çağrılan API ---

    // Mevcut adımın gerçek kalibrasyon indeksini döndürür (0=SağKol,1=SolKol,2=SağaEğilme,3=SolaEğilme)
    public int GetCurrentRealStepIndex()
    {
        if (_adimler == null || CurrentStep >= _adimler.Length) return 0;
        return _adimler[CurrentStep];
    }

    public void Baslat(SessionType tip, Slider ilerlemeCubugu)
    {
        _adimler        = GetAdimlarForTip(tip);
        _ilerlemeCubugu = ilerlemeCubugu;
        CurrentStep     = 0;
        StartCoroutine(KameraBaslat());
    }

    public void KaydetVeIlerle()
    {
        if (!IsRecording)
            StartCoroutine(AdimKaydet());
    }

    // Geri tuşu: aktif kaydı iptal et, durumu sıfırla
    public void Durdur()
    {
        StopAllCoroutines();
        IsRecording  = false;
        CurrentStep  = 0;
        _cam?.Stop();
        if (_ilerlemeCubugu != null) _ilerlemeCubugu.value = 0f;
    }

    public string[] AdimBasliklari()
    {
        var r = new string[_adimler.Length];
        for (int i = 0; i < _adimler.Length; i++)
            r[i] = TumBasliklar[_adimler[i]];
        return r;
    }

    public string[] AdimAciklamalari()
    {
        var r = new string[_adimler.Length];
        for (int i = 0; i < _adimler.Length; i++)
            r[i] = TumAciklamalar[_adimler[i]];
        return r;
    }

    // --- Kamera başlatma ---

    IEnumerator KameraBaslat()
    {
        yield return Application.RequestUserAuthorization(UserAuthorization.WebCam);
        if (!Application.HasUserAuthorization(UserAuthorization.WebCam)) yield break;

        var cihazlar = WebCamTexture.devices;
        if (cihazlar.Length == 0) yield break;

        _cam = new WebCamTexture(cihazlar[0].name, 320, 240, 30);
        _cam.Play();

        float bekleme = 5f;
        while (_cam.width <= 16 && bekleme > 0f)
        {
            bekleme -= Time.deltaTime;
            yield return null;
        }

        if (_cam.width <= 16) { _cam.Stop(); _cam = null; yield break; }

        _camHazir = true;
    }

    // --- Adım kaydı ---

    IEnumerator AdimKaydet()
    {
        IsRecording = true;

        int   realIndex = _adimler[CurrentStep];
        // KRİTİK: kol açısı yataya göre ölçülür → kolu yatayın ALTINDA tutan kullanıcıda
        // (45° abduksiyon ≈ -45°) tepe NEGATİF olur. zirve 0'dan başlarsa negatif tepe hiç
        // yakalanmaz ve max=0 (yatay) kaydedilir → oyun kolu yataya kadar kaldırmayı bekler.
        // Bu yüzden çok düşük başlat; gerçek tepeyi (negatif olsa bile) yakala.
        float zirve      = float.NegativeInfinity;
        float gecen      = 0f;

        while (gecen < KAYIT_SURESI)
        {
            gecen += Time.deltaTime;

            if (_ilerlemeCubugu != null)
                _ilerlemeCubugu.value = gecen / KAYIT_SURESI;

            // Canlı metriğin tepesini izle — kol açısı (derece) veya gövde eğimi.
            float anlik = SampleMetric(realIndex);
            if (anlik > zirve) zirve = anlik;

            yield return null;
        }

        if (float.IsNegativeInfinity(zirve)) zirve = 0f; // hiç örnek alınmadıysa güvenli varsayılan

        // Dinlenme tabanı (oyun göreli normalizasyonu için). Detector adımın başında ölçtü.
        float taban = (_detector != null && _detector.RestReady) ? _detector.RestSignal : 0f;
        KalibDegeriniKaydet(realIndex, zirve, taban);

        CurrentStep++;
        IsRecording = false;

        if (_ilerlemeCubugu != null) _ilerlemeCubugu.value = 0f;

        if (CurrentStep >= _adimler.Length)
        {
            _cam?.Stop();
            OnAllComplete?.Invoke();
        }
        else
        {
            OnStepComplete?.Invoke(CurrentStep, _adimler.Length);
        }
    }

    // Adıma uygun canlı kalibrasyon metriği. Kamera/detector yoksa 0 → kalibrasyonsuz
    // varsayılan eşik (oyunda 30°) devreye girer.
    float SampleMetric(int realIndex)
    {
        if (_detector == null || !_detector.IsReady) return 0f;
        switch (realIndex)
        {
            case 0: return _detector.RightAngle;
            case 1: return _detector.LeftAngle;
            case 4: return (_detector.RightAngle + _detector.LeftAngle) * 0.5f;
            case 2:
            case 3: return Mathf.Abs(_detector.LeanShift);
            default: return 0f;
        }
    }

    // deger = tepe (max), taban = dinlenme. Kol adımlarında ikisi de kaydedilir;
    // oyun normalizasyonu (açı-rest)/(max-rest) yapar (kısıtlı ROM negatif açılarda da çalışır).
    static void KalibDegeriniKaydet(int indeks, float deger, float taban)
    {
        switch (indeks)
        {
            case 0: SessionData.CalibRightMaxAngle  = deger; SessionData.CalibRightRestAngle = taban; break;
            case 1: SessionData.CalibLeftMaxAngle   = deger; SessionData.CalibLeftRestAngle  = taban; break;
            case 2: SessionData.CalibRightLeanShift = deger; break;
            case 3: SessionData.CalibLeftLeanShift  = deger; break;
            case 4: SessionData.CalibBothMaxAngle   = deger; break;
        }
    }

    // Adım setleri analog oyunun GERÇEKTE okuduğu eksenlere göre hizalıdır:
    //   ShoulderArms (Omuz) = sağKol−solKol   → adım 0,1
    //   BodyLean     (Govde) = gövde eğimi      → adım 2,3
    //   Mixed        (Karma) = ikisi birden     → adım 0,1,2,3
    // Adım 4 (İki Kol/Zıpla → CalibBothMaxAngle) eski ayrık sistemdendi; analog oyun bu değeri
    // HİÇ okumuyor → kaldırıldı (gereksiz kalibrasyon adımı, demo akışı kısaldı).
    static int[] GetAdimlarForTip(SessionType tip)
    {
        switch (tip)
        {
            case SessionType.Omuz:  return new[] { 0, 1 };       // sağ kol, sol kol
            case SessionType.Govde: return new[] { 2, 3 };       // sağa eğil, sola eğil
            default:                return new[] { 0, 1, 2, 3 }; // hepsi (iki kol hariç)
        }
    }

    void OnDestroy() => _cam?.Stop();
}
