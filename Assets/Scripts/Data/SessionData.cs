// Sahneler arası veri aktarımı için statik sınıf.
// SessionManager bu sınıfı doldurur; SeansTamamlandiUI ve diğerleri okur.
public static class SessionData
{
    // Temel seans sonuçları
    public static int   CompletedReps   = 0;
    public static int   TargetReps      = 15;
    public static float DurationSeconds = 0f;

    // Seans yapılandırması (AnaMenuUI tarafından ayarlanır)
    public static SessionType SessionType = SessionType.Karma;

    // M2 — Kişisel ROM (hareket açıklığı). Kalibrasyonda 3 sn pencerede ölçülen
    // TEPE değerler: kollar derece cinsinden, gövde eğimi normalize omuz-kalça kayması.
    // Varsayılan 0 = kalibrasyon yapılmadı (klavye modu / kamerasız için güvenli).
    public static float CalibRightMaxAngle  = 0f;  // sağ kol tepe açısı (derece, yataya göre — negatif olabilir)
    public static float CalibLeftMaxAngle   = 0f;  // sol kol tepe açısı (derece)
    public static float CalibBothMaxAngle   = 0f;  // iki kol ortalama tepe (derece)
    public static float CalibRightLeanShift = 0f;  // sağa eğilme tepe kayması (0-1)
    public static float CalibLeftLeanShift  = 0f;  // sola eğilme tepe kayması (0-1)

    // KRİTİK: Kol açısı YATAYA göre ölçülür → kol aşağıda ≈ -90°, yatay = 0°, yukarı = +90°.
    // Kısıtlı ROM'lu kullanıcıda hem dinlenme hem tepe NEGATİF olabilir (örn. -90° → -70°).
    // Bu yüzden dinlenme tabanı da kaydedilir; oyun normalizasyonu MUTLAK değil GÖRELİ yapılır:
    //   input = (açı - rest) / (max - rest)  → dinlenme=0, kişisel max=1.
    public static float CalibRightRestAngle = 0f;  // sağ kol dinlenme açısı (derece)
    public static float CalibLeftRestAngle  = 0f;  // sol kol dinlenme açısı (derece)

    // Kalibre sayılması için kol DİNLENME→MAKS aralığı en az bu kadar (derece) olmalı.
    const float MinCalibRange = 6f;

    public static float RightArmRange => CalibRightMaxAngle - CalibRightRestAngle;
    public static float LeftArmRange  => CalibLeftMaxAngle  - CalibLeftRestAngle;

    public static bool IsCalibrated =>
        RightArmRange > MinCalibRange || LeftArmRange > MinCalibRange ||
        CalibRightLeanShift > 0.04f   || CalibLeftLeanShift > 0.04f;

    // Kalibrasyonsuz varsayılan tetikleme açısı (rehab dostu, yatayın hafif üstü).
    public const float DefaultRaiseAngle = 30f;
    // Kişisel oyun eşiği = ölçülen maksimumun bu oranı. Rehab teorisi %75 önerir ama
    // oynanabilirlik için %55: kolu sonuna kadar kaldıran kullanıcı dik açıya zorlanmasın.
    // (WebcamInputSource ayrıca eşiği [10°,25°] tavanına kısıtlar.)
    public const float TargetFraction = 0.55f;

    // Kişisel kol eşiği = maksimumun %75'i, makul sınırlar içinde.
    // Kalibre edilmemişse (max çok küçük) sabit varsayılana döner.
    public static float RightRaiseThreshold => RaiseThreshold(CalibRightMaxAngle);
    public static float LeftRaiseThreshold  => RaiseThreshold(CalibLeftMaxAngle);

    // (Eski Oyun sahnesi / ayrık-olay sistemi için — OyunRealtime analog normalizasyon kullanır.)
    static float RaiseThreshold(float maxAngle)
    {
        if (maxAngle < 10f) return DefaultRaiseAngle;
        return UnityEngine.Mathf.Clamp(maxAngle * TargetFraction, 10f, 25f);
    }

    public static string SessionTypeName()
    {
        switch (SessionType)
        {
            case SessionType.Omuz:  return "Omuz Seansı";
            case SessionType.Govde: return "Gövde Seansı";
            default:                return "Karma Seans";
        }
    }

    // Yeni gerçek zamanlı oyun için: seans tipini kontrol moduna çevirir.
    //   Omuz  → ShoulderArms (kol hareketi)
    //   Govde → BodyLean     (gövde eğimi)
    //   Karma → Mixed        (ikisi birden)
    public static ExerciseControlMode ControlMode()
    {
        switch (SessionType)
        {
            case SessionType.Omuz:  return ExerciseControlMode.ShoulderArms;
            case SessionType.Govde: return ExerciseControlMode.BodyLean;
            default:                return ExerciseControlMode.Mixed;
        }
    }

    // HUD ve raporda gösterilecek kısa, kullanıcı dostu mod adı.
    public static string ControlModeName()
    {
        switch (ControlMode())
        {
            case ExerciseControlMode.BodyLean:     return "Gövde Denge";
            case ExerciseControlMode.ShoulderArms: return "Omuz/Kol";
            default:                               return "Karma";
        }
    }

    // AnaMenu'den Oyun sahnesine geçildiğini işaretler (doğrudan Play kontrolü için)
    public static bool StartedFromMenu = false;

    // Bir sonraki seans için kalibrasyon dışı değerleri sıfırla
    public static void ResetSession()
    {
        CompletedReps   = 0;
        TargetReps      = 15;
        DurationSeconds = 0f;
        StartedFromMenu = false;
    }
}
