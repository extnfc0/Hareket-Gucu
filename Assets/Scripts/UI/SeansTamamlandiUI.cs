using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// Seans tamamlama ekranı: sonuçları gösterir ve navigasyonu yönetir.
public class SeansTamamlandiUI : MonoBehaviour
{
    void Start()
    {
        int   tamamlanan = SessionData.CompletedReps;
        int   hedef      = SessionData.TargetReps;
        int   sure       = Mathf.FloorToInt(SessionData.DurationSeconds);
        float basariOrani = hedef > 0 ? (float)tamamlanan / hedef * 100f : 0f;

        Yaz("SeansTypeText",    SessionData.SessionTypeName());
        Yaz("RepStatText",      $"{tamamlanan} / {hedef} tekrar tamamlandı");
        Yaz("DurationText",     $"Süre: {sure} saniye");
        Yaz("SuccessText",      $"Başarı Oranı:  %{basariOrani:F0}");
        Yaz("CalibSummaryText", KalibrasyonOzeti());
        Yaz("FeedbackText",     OlumluMesaj(basariOrani));
    }

    static string KalibrasyonOzeti()
    {
        if (!SessionData.IsCalibrated)
            return "Kalibrasyon: Varsayılan değerler kullanıldı (klavye modu)";

        switch (SessionData.SessionType)
        {
            case SessionType.Omuz:
                return "Kalibrasyon: Omuz hareketleri kaydedildi ✓";
            case SessionType.Govde:
                return "Kalibrasyon: Gövde hareketleri kaydedildi ✓";
            default:
                return "Kalibrasyon: Tüm hareketler kaydedildi ✓";
        }
    }

    static string OlumluMesaj(float oran)
    {
        if (oran >= 100f) return "Harika! Mükemmel bir performans gösterdin!";
        if (oran >= 80f)  return "Çok iyi! Egzersizlerinde gerçekten güçlüsün!";
        if (oran >= 50f)  return "Güzel iş! Her seans daha da iyiye gidecek!";
        return "Harika bir başlangıç! Düzenli egzersiz ile gelişim kaçınılmaz!";
    }

    static void Yaz(string isim, string deger)
    {
        var go = GameObject.Find(isim);
        if (go == null) return;
        var tmp = go.GetComponent<TextMeshProUGUI>();
        if (tmp != null) tmp.text = deger;
    }

    public void OnTekrarOynaClick() => SceneManager.LoadScene("Oyun");
    public void OnAnaMenuClick()    => SceneManager.LoadScene("AnaMenu");
}
