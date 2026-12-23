using System.Collections;
using UnityEngine;
using TMPro;

// Yeni gerçek zamanlı oyunun akışını yöneten orkestratör:
//   geri sayım → seansı başlat (spawn + kayıt + hareket) → süre → bitir → rapor.
// Eski SessionManager/CourseManager yerine bu sahnede çalışır.
public class RunnerSessionManager : MonoBehaviour
{
    [Header("Seans Ayarları")]
    [Tooltip("Seansın saniye cinsinden süresi.")]
    public float sessionDuration = 60f;
    public int   countdownFrom   = 3;

    [Header("Bileşenler")]
    public RealtimeRunnerController runner;
    public ExerciseInputInterpreter interpreter;
    public CollectibleSpawner       spawner;
    public SessionDataLogger        logger;
    public SessionReportUI          reportUI;

    [Header("HUD (opsiyonel)")]
    public TMP_Text countdownText;
    public TMP_Text timerText;
    public TMP_Text scoreText;
    public TMP_Text modeText;
    public TMP_Text feedbackText;
    public TMP_Text collectedText;
    public TMP_Text missedText;
    public TMP_Text inputText;       // anlık yatay input
    public TMP_Text confidenceText;  // pose güveni
    public TMP_Text sourceText;      // Webcam / Klavye
    [Tooltip("Küçük debug alanı: ham pose verisinin inputa dönüşümünü gösterir (sunum kanıtı).")]
    public TMP_Text debugText;

    // Yalnızca olumlu geri bildirim — "yanlış yaptın" mesajı yok.
    static readonly string[] Praise = { "Harika!", "Devam et!", "Süper!", "Çok iyi!", "Mükemmel!" };

    void Start()
    {
        // Modu seçilen seans tipine göre ayarla (Omuz/Gövde/Karma)
        if (interpreter != null) interpreter.mode = SessionData.ControlMode();
        if (modeText != null)
        {
            // M2.3: kişisel kalibrasyon mu, varsayılan ROM mu — HUD rozeti (TMP renkli).
            // Kalibrasyonsuz oturumda (Kalibrasyonsuz Test toggle / kalibrasyon atlandı) makul
            // varsayılan ROM kullanılır; kullanıcı bunu HUD'dan görür.
            string rozet = SessionData.IsCalibrated
                ? "  <color=#4DE08C>[Kişisel kalibrasyon]</color>"
                : "  <color=#FFD24D>[Kalibre edilmedi - varsayılan]</color>";
            modeText.text = "Mod: " + SessionData.ControlModeName() + rozet;
        }

        if (ScoreManager.Instance != null)
            ScoreManager.Instance.OnScoreChanged += HandleScoreChanged;

        StartCoroutine(RunSession());
    }

    void OnDestroy()
    {
        if (ScoreManager.Instance != null)
            ScoreManager.Instance.OnScoreChanged -= HandleScoreChanged;
    }

    IEnumerator RunSession()
    {
        if (runner != null) runner.SetActive(false);
        ScoreManager.Instance?.ResetScore();

        // --- Geri sayım ---
        for (int i = countdownFrom; i >= 1; i--)
        {
            if (countdownText != null) countdownText.text = i.ToString();
            yield return new WaitForSeconds(1f);
        }
        if (countdownText != null) countdownText.text = "BAŞLA!";
        yield return new WaitForSeconds(0.6f);
        if (countdownText != null) countdownText.gameObject.SetActive(false);

        // --- Başlat ---
        if (runner != null) runner.SetActive(true);
        spawner?.BeginSpawning();
        logger?.StartLogging();

        // --- Süre boyunca çalış ---
        float t = sessionDuration;
        while (t > 0f)
        {
            t -= Time.deltaTime;
            if (timerText != null) timerText.text = $"{Mathf.CeilToInt(t)} sn";

            var sm = ScoreManager.Instance;
            if (sm != null)
            {
                if (scoreText     != null) scoreText.text     = $"Skor: {sm.Score}";
                if (collectedText != null) collectedText.text = $"Toplanan: {sm.CollectedCount}";
                if (missedText    != null) missedText.text    = $"Kaçırılan: {sm.MissedCount}";
            }
            if (runner != null)
            {
                var f = runner.LastFrame;
                if (inputText      != null) inputText.text      = $"Input: {runner.HorizontalInput:+0.00;-0.00; 0.00}";
                if (confidenceText != null) confidenceText.text = $"Güven: {f.poseConfidence:F2}";
                if (sourceText     != null) sourceText.text     = runner.UsingProvider ? "Kaynak: Webcam" : "Kaynak: Klavye (Mock)";
                if (debugText      != null)
                    debugText.text =
                        $"input={runner.HorizontalInput:0.00}  x={runner.PlayerX:0.0}\n" +
                        $"lean={f.bodyLeanNormalized:0.00}  sagKol={f.rightArmRaiseNormalized:0.00}  solKol={f.leftArmRaiseNormalized:0.00}\n" +
                        $"guven={f.poseConfidence:0.00}";
            }
            yield return null;
        }

        // --- Bitir ---
        if (runner != null) runner.SetActive(false);
        spawner?.StopSpawning();
        logger?.StopAndSave();

        string src = (runner != null && runner.UsingProvider) ? "Webcam" : "Klavye (Mock)";
        reportUI?.ShowReport(sessionDuration, logger, SessionData.ControlModeName(), src);
    }

    void HandleScoreChanged(int score)
    {
        if (feedbackText != null)
            feedbackText.text = Praise[Random.Range(0, Praise.Length)];
    }
}
