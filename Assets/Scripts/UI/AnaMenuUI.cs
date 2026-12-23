using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// Ana menü panel navigasyonu ve seans/kalibrasyon akışını yönetir.
// ÖNEMLİ: Paneller başlangıçta inactive olabilir.
// GameObject.Find() inactive objeleri bulamaz — FindDeep() kullanılır.
public class AnaMenuUI : MonoBehaviour
{
    GameObject      _anaMenuPanel;
    GameObject      _seansSecimiPanel;
    GameObject      _kalibrasyonPanel;

    TextMeshProUGUI _kalibBaslikText;
    TextMeshProUGUI _kalibAciklamaText;
    TextMeshProUGUI _kalibIlerlemeText;
    TextMeshProUGUI _kalibDurumText;
    Slider          _kalibSlider;

    KalibrasyonManager  _kalib;
    CalibrationGuideUI  _guide;

    // Hızlı demo/test: açıkken mod seçilince kalibrasyon atlanıp doğrudan oyun yüklenir.
    Button          _kalibAtlaBtn;
    TextMeshProUGUI _kalibAtlaLabel;
    bool            _kalibAtla;

    void Start()
    {
        SessionData.ResetSession();

        // Canvas her zaman active — inactive alt nesneleri bulmak için köke iner
        var canvas = GameObject.Find("Canvas");
        if (canvas == null)
        {
            Debug.LogError("[AnaMenuUI] Canvas bulunamadı! AnaMenuUI doğru sahnede mi?");
            return;
        }

        // Panelleri bul (inactive olsalar bile Transform traversal çalışır)
        _anaMenuPanel     = FindDeep(canvas, "AnaMenuPanel");
        _seansSecimiPanel = FindDeep(canvas, "SeansSecimiPanel");
        _kalibrasyonPanel = FindDeep(canvas, "KalibrasyonPanel");

        Debug.Log($"[AnaMenuUI] Paneller — AnaMenu:{_anaMenuPanel != null} " +
                  $"Seans:{_seansSecimiPanel != null} Kalib:{_kalibrasyonPanel != null}");

        // Kalibrasyon metinleri ve slider
        _kalibBaslikText   = FindDeepComp<TextMeshProUGUI>(canvas, "KalibBaslikText");
        _kalibAciklamaText = FindDeepComp<TextMeshProUGUI>(canvas, "KalibAciklamaText");
        _kalibIlerlemeText = FindDeepComp<TextMeshProUGUI>(canvas, "KalibIlerlemeText");
        _kalibDurumText    = FindDeepComp<TextMeshProUGUI>(canvas, "KalibDurumText");
        _kalibSlider       = FindDeepComp<Slider>(canvas, "KalibSlider");

        // Butonları bağla — inactive panellerin içindeki butonlar dahil
        BindBtn(canvas, "BaslaButton",      OnOyunaBaslaClick);  // sahne uyumluluğu
        BindBtn(canvas, "OyunaBaslaButton", OnOyunaBaslaClick);
        BindBtn(canvas, "CikisButton",      OnCikisClick);
        BindBtn(canvas, "OmuzButton",       OnOmuzClick);
        BindBtn(canvas, "GovdeButton",      OnGovdeClick);
        BindBtn(canvas, "KarmaButton",      OnKarmaClick);
        BindBtn(canvas, "SeansGeriButton",  OnSeansGeriClick);
        BindBtn(canvas, "KalibHazirButton", OnKalibHazirClick);
        BindBtn(canvas, "KalibGeriButton",  OnKalibGeriClick);

        // Kalibrasyonsuz test toggle butonu (Seans panelinde) — opsiyonel, yoksa sorun değil
        var atlaT = FindT(canvas.transform, "KalibAtlaButton");
        if (atlaT != null)
        {
            _kalibAtlaBtn   = atlaT.GetComponent<Button>();
            _kalibAtlaLabel = atlaT.GetComponentInChildren<TextMeshProUGUI>();
            if (_kalibAtlaBtn != null) _kalibAtlaBtn.onClick.AddListener(OnKalibAtlaToggle);
            GuncelleKalibAtlaLabel();
        }

        // KalibrasyonManager — aynı GameObject üzerinde
        _kalib = GetComponent<KalibrasyonManager>()
               ?? gameObject.AddComponent<KalibrasyonManager>();
        _kalib.OnStepComplete += OnKalibAdimTamamlandi;
        _kalib.OnAllComplete  += OnKalibTamamlandi;

        // CalibrationGuideUI — KalibrasyonPanel'e eklenir
        if (_kalibrasyonPanel != null)
        {
            _guide = _kalibrasyonPanel.GetComponent<CalibrationGuideUI>()
                  ?? _kalibrasyonPanel.AddComponent<CalibrationGuideUI>();
            _guide.OnBaslatTiklandi    += OyunuYukle;
            _guide.OnAnaMenuTiklandi   += () => PanelGoster(_anaMenuPanel);
            _guide.OnHareketAlgilandi  += OnGuideHareketAlgilandi;
        }

        // Yalnızca AnaMenuPanel göster, diğerlerini kapat
        ShowOnly(_anaMenuPanel);
    }

    // ─── Ana Menü ───────────────────────────────────────────────

    void OnOyunaBaslaClick()
    {
        Debug.Log("[AnaMenuUI] Oyuna Başla tıklandı");
        PanelGoster(_seansSecimiPanel);
    }

    void OnCikisClick() => Application.Quit();

    // ─── Seans Seçimi ────────────────────────────────────────────

    void OnOmuzClick()  => SeansSecildi(SessionType.Omuz);
    void OnGovdeClick() => SeansSecildi(SessionType.Govde);
    void OnKarmaClick() => SeansSecildi(SessionType.Karma);

    // Mod seçildi: kalibrasyonsuz test açıksa doğrudan oyuna gir, değilse kalibrasyona geç.
    void SeansSecildi(SessionType tip)
    {
        SessionData.SessionType = tip;
        Debug.Log($"[AnaMenuUI] Seans seçildi: {tip} (kalibAtla={_kalibAtla})");

        if (_kalibAtla)
        {
            SessionData.StartedFromMenu = true;   // oyun, menüden gelindiğini bilsin
            OyunuYukle();                          // kalibrasyonsuz: varsayılan ROM kullanılır
        }
        else
        {
            KalibrasyonuBaslat();
        }
    }

    // Kalibrasyonsuz test toggle'ı
    void OnKalibAtlaToggle()
    {
        _kalibAtla = !_kalibAtla;
        GuncelleKalibAtlaLabel();
    }

    void GuncelleKalibAtlaLabel()
    {
        if (_kalibAtlaLabel != null)
            _kalibAtlaLabel.text = _kalibAtla
                ? "Kalibrasyonsuz Test: AÇIK"
                : "Kalibrasyonsuz Test: Kapalı";
    }

    void OnSeansGeriClick() => PanelGoster(_anaMenuPanel);

    // ─── Kalibrasyon ─────────────────────────────────────────────

    void KalibrasyonuBaslat()
    {
        PanelGoster(_kalibrasyonPanel);

        if (_guide != null)
            _guide.GizleEskiUI(_kalibrasyonPanel);

        _kalib.Baslat(SessionData.SessionType, _kalibSlider);
        KalibUIGuncelle();
        SetDurum("Hareketi yap — otomatik kaydedilecek.");
    }

    void OnGuideHareketAlgilandi()
    {
        if (_kalib.IsRecording) return;
        _kalib.KaydetVeIlerle();
    }

    void OnKalibHazirClick()
    {
        if (_kalib.IsRecording) return;
        SetDurum("Kaydediliyor... (3 saniye)");
        _kalib.KaydetVeIlerle();
    }

    void OnKalibGeriClick()
    {
        _kalib.Durdur();
        PanelGoster(_seansSecimiPanel);
    }

    void OnKalibAdimTamamlandi(int adim, int toplam)
    {
        KalibUIGuncelle();
    }

    void OnKalibTamamlandi()
    {
        SessionData.StartedFromMenu = true;
        if (_guide != null)
            _guide.StartCountdown(OyunuYukle);
        else
            OyunuYukle();
    }

    // Yeni analog kamera kontrollü sahneye geç (eski "Oyun" endless-runner sahnesi değil).
    void OyunuYukle() => SceneManager.LoadScene("OyunRealtime");

    void KalibUIGuncelle()
    {
        if (_kalib == null) return;
        var basliklar   = _kalib.AdimBasliklari();
        var aciklamalar = _kalib.AdimAciklamalari();
        int step        = _kalib.CurrentStep;
        int toplam      = basliklar.Length;

        if (step >= toplam) return;

        // Eski metin alanları (gizlenmiş olabilir ama güvenli çağrı)
        if (_kalibBaslikText   != null) _kalibBaslikText.text   = basliklar[step];
        if (_kalibAciklamaText != null) _kalibAciklamaText.text = aciklamalar[step];
        if (_kalibIlerlemeText != null) _kalibIlerlemeText.text = $"Adım {step + 1} / {toplam}";

        // Rehber güncelleme — adım indeksi ile eşleşen oyun eylemi
        if (_guide != null)
        {
            int realStepIndex = _kalib.GetCurrentRealStepIndex();
            string oyunEylemi = OyunEylemiForStep(realStepIndex);
            _guide.AdimGoster(realStepIndex, basliklar[step], aciklamalar[step], oyunEylemi);
        }
    }

    // Adım indeksini analog oyun eylemine çevirir (kalibrasyon rehberinde gösterilir)
    static string OyunEylemiForStep(int stepIndex)
    {
        switch (stepIndex)
        {
            case 0: return "Karakter sağa akar.";
            case 1: return "Karakter sola akar.";
            case 2: return "Karakter sağa akar (gövde eğimiyle).";
            case 3: return "Karakter sola akar (gövde eğimiyle).";
            default: return "";
        }
    }

    void SetDurum(string mesaj)
    {
        if (_kalibDurumText != null) _kalibDurumText.text = mesaj;
    }

    // ─── Panel Yönetimi ──────────────────────────────────────────

    // Tüm panelleri kapatır, yalnızca hedef paneli açar.
    // Tüm navigasyon bu metot üzerinden geçer.
    void ShowOnly(GameObject hedef)
    {
        if (hedef == null)
        {
            Debug.LogWarning("[AnaMenuUI] ShowOnly: hedef null");
            return;
        }
        if (_anaMenuPanel     != null) _anaMenuPanel.SetActive(false);
        if (_seansSecimiPanel != null) _seansSecimiPanel.SetActive(false);
        if (_kalibrasyonPanel != null) _kalibrasyonPanel.SetActive(false);
        hedef.SetActive(true);
        Debug.Log($"[AnaMenuUI] Gösteriliyor: {hedef.name}");
    }

    // Eski adla geriye dönük uyumluluk
    void PanelGoster(GameObject hedef) => ShowOnly(hedef);

    // ─── Yardımcı: Inactive nesneler dahil derin arama ───────────

    // Tüm hiyerarşide isimle GO arar (inactive dahil)
    static GameObject FindDeep(GameObject root, string name)
    {
        var t = FindT(root.transform, name);
        return t?.gameObject;
    }

    // Tüm hiyerarşide isimle bileşen arar (inactive dahil)
    static T FindDeepComp<T>(GameObject root, string name) where T : Component
    {
        var t = FindT(root.transform, name);
        return t != null ? t.GetComponent<T>() : null;
    }

    // Recursive Transform arama — inactive GO'lar da bulunur
    static Transform FindT(Transform parent, string name)
    {
        if (parent.name == name) return parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            var result = FindT(parent.GetChild(i), name);
            if (result != null) return result;
        }
        return null;
    }

    // Canvas hiyerarşisinde buton bul ve dinleyici ekle
    static void BindBtn(GameObject canvas, string name, UnityEngine.Events.UnityAction action)
    {
        var t = FindT(canvas.transform, name);
        if (t == null) { Debug.LogWarning($"[AnaMenuUI] Buton yok: {name}"); return; }
        var btn = t.GetComponent<Button>();
        if (btn == null) { Debug.LogWarning($"[AnaMenuUI] Button bileşeni yok: {name}"); return; }
        btn.onClick.AddListener(action);
        Debug.Log($"[AnaMenuUI] Buton bağlandı: {name}");
    }
}
