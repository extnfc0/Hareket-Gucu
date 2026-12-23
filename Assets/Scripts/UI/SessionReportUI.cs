using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

// Oyun sonunda basit seans raporu gösterir.
// Tek bir TMP_Text alanını çok satırlı raporla doldurur ve paneli açar.
// Panelde ayrıca "Tekrar Oyna" ve "Ana Menüye Dön" butonları bu script'in
// public metodlarına bağlıdır (Inspector OnClick).
public class SessionReportUI : MonoBehaviour
{
    [Tooltip("Rapor paneli (başta kapalı olmalı, seans sonunda açılır).")]
    public GameObject panelRoot;
    [Tooltip("Raporun yazılacağı metin alanı.")]
    public TMP_Text reportText;

    // Panel başta kapalı olduğundan Awake, ShowReport paneli AKTİVE ettiği an ilk kez
    // tetiklenir; bu koruma olmadan Awake paneli yeniden gizlerdi (rapor görünmezdi).
    bool _shown;

    void Awake()
    {
        if (!_shown && panelRoot != null) panelRoot.SetActive(false);
    }

    // modeName: "Gövde Denge"/"Omuz/Kol"/"Karma" — sourceName: "Webcam"/"Klavye (Mock)"
    public void ShowReport(float duration, SessionDataLogger logger, string modeName, string sourceName)
    {
        _shown = true;

        var sm        = ScoreManager.Instance;
        int score     = sm != null ? sm.Score : 0;
        int collected = sm != null ? sm.CollectedCount : 0;
        int missed    = sm != null ? sm.MissedCount : 0;
        int total     = collected + missed;

        // Sıfıra bölme koruması: hiç obje çıkmadıysa "Veri yok".
        string rateText = total > 0 ? $"%{(100f * collected / total):F0}" : "Veri yok";

        float avgLean  = logger != null ? logger.AvgLean  : 0f;
        float avgRight = logger != null ? logger.AvgRight : 0f;
        float avgLeft  = logger != null ? logger.AvgLeft  : 0f;
        string jsonPath = logger != null ? logger.LastSavedPath : null;

        // Uzun dosya yolu paneli taşırıyor — yalnızca dosya adı gösterilir.
        string kayitAdi = string.IsNullOrEmpty(jsonPath) ? "-" : System.IO.Path.GetFileName(jsonPath);

        // <b> etiketleri TMP zengin metniyle etiket/değer hiyerarşisi verir.
        string rapor =
            $"<b>Toplam Skor:</b> {score}\n" +
            $"<b>Toplanan:</b> {collected}    <b>Kaçırılan:</b> {missed}\n" +
            $"<b>Başarı Oranı:</b> {rateText}\n\n" +
            $"<b>Mod:</b> {modeName}\n" +
            $"<b>Kaynak:</b> {sourceName}\n" +
            $"<b>Süre:</b> {duration:F0} sn\n\n" +
            $"<b>Ort. Gövde Eğimi:</b> {avgLean:F2}\n" +
            $"<b>Ort. Sağ Kol:</b> {avgRight:F2}    <b>Ort. Sol Kol:</b> {avgLeft:F2}\n" +
            $"<b>Kayıt:</b> {kayitAdi}";

        if (reportText != null) reportText.text = rapor;
        if (panelRoot  != null) panelRoot.SetActive(true);

        // Oyun bitti ekranında imleç mutlaka görünür ve tıklanabilir olsun.
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;
    }

    // ─── Oyun sonu butonları (Inspector OnClick bağlantıları) ───

    // "Tekrar Oyna": aktif oyun sahnesini baştan yükler.
    // Skor RunnerSessionManager.RunSession başında sıfırlanır; kalibrasyon
    // değerleri (SessionData statikleri) korunur → aynı ayarlarla yeni seans.
    public void TekrarOyna()
    {
        Time.timeScale = 1f; // güvenlik: durmuş zaman yeni sahneye taşınmasın
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    // "Ana Menüye Dön": menü sahnesine temiz dönüş.
    // AnaMenuUI.Start() SessionData.ResetSession() çağırır → eski seans
    // durumu (mod, kalibrasyon) menüde sıfırlanır.
    public void AnaMenuyeDon()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("AnaMenu");
    }
}
