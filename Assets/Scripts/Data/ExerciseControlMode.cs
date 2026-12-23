// Karakterin hangi vücut hareketiyle kontrol edileceğini belirler.
public enum ExerciseControlMode
{
    // Gövde eğimine göre: sağa eğil → sağa, sola eğil → sola.
    BodyLean,

    // Kol hareketine göre: sağ kol → sağa, sol kol → sola.
    ShoulderArms,

    // İkisi birlikte (ortalama). Hem gövde hem kol kullanılabilir.
    Mixed
}
