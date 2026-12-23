using UnityEngine;

// PoseFrameData'yı alıp karakter için tek bir yatay input (-1..+1) üretir.
// Seçilen moda göre hangi vücut hareketinin kullanılacağına karar verir.
// Deadzone + smoothing burada uygulanır; controller bu temiz değeri pozisyona çevirir.
public class ExerciseInputInterpreter : MonoBehaviour
{
    [Header("Kontrol Modu")]
    public ExerciseControlMode mode = ExerciseControlMode.Mixed;

    [Header("Filtreler")]
    [Tooltip("Bu eşiğin altındaki küçük hareketler yok sayılır (kamera titremesi/nötr duruş).")]
    [Range(0f, 0.3f)] public float deadzone = 0.08f;

    [Tooltip("Ham girdinin yumuşatma hızı (büyük = daha çevik, küçük = daha yumuşak).")]
    public float smoothSpeed = 12f;

    [Tooltip("Mixed modda gövde/kol dengesi. 0 = sadece gövde, 1 = sadece kol, 0.5 = ortalama.")]
    [Range(0f, 1f)] public float armWeight = 0.5f;

    float _smoothed;

    // Son hesaplanan (yumuşatılmış) yatay input.
    public float Current => _smoothed;

    public float Interpret(PoseFrameData f)
    {
        // 1) Moda göre ham yatay input
        float raw;
        switch (mode)
        {
            case ExerciseControlMode.BodyLean:
                raw = f.bodyLeanNormalized;
                break;

            case ExerciseControlMode.ShoulderArms:
                // Sağ kol sağa çeker, sol kol sola çeker.
                raw = f.rightArmRaiseNormalized - f.leftArmRaiseNormalized;
                break;

            default: // Mixed
                float arm = f.rightArmRaiseNormalized - f.leftArmRaiseNormalized;
                raw = Mathf.Lerp(f.bodyLeanNormalized, arm, armWeight);
                break;
        }

        // 2) Deadzone: çok küçük hareket = nötr
        if (Mathf.Abs(raw) < deadzone) raw = 0f;
        raw = Mathf.Clamp(raw, -1f, 1f);

        // 3) Smoothing: ani sıçramaları yumuşat
        _smoothed = Mathf.Lerp(_smoothed, raw, smoothSpeed * Time.deltaTime);
        return _smoothed;
    }
}
