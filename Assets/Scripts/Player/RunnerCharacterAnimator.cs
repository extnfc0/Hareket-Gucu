using UnityEngine;

// Prosedürel "yerinde koşu" + yana eğilme animasyonu — Animator asset'i GEREKMEZ.
// Bacaklar ve kollar zıt fazda kalçadan/omuzdan salınır, üst gövde hafif zıplar,
// karakter yatay input yönüne eğilir/döner. RealtimeRunnerController.HorizontalInput okunur.
// Uzuvlar pivot GameObject'lerden döndürülür (kalça/omuz ekseni), küpün merkezinden değil.
public class RunnerCharacterAnimator : MonoBehaviour
{
    [Header("Uzuv pivotları (kalça/omuz)")]
    public Transform legR, legL, armR, armL;
    [Tooltip("Zıplayan üst gövde kabı (torso+kafa+kollar).")]
    public Transform upperBody;
    [Tooltip("Eğilmeyi sürmek için yatay input kaynağı (boşsa ebeveynden alınır).")]
    public RealtimeRunnerController runner;

    [Header("Koşu")]
    [Tooltip("Adım frekansı (rad/sn).")]
    public float stepRate  = 9f;
    public float legSwing  = 32f;    // bacak salınım açısı (derece)
    public float armSwing  = 38f;    // kol salınım açısı (derece)
    public float bobHeight = 0.05f;  // üst gövde zıplama yüksekliği

    [Header("Eğilme")]
    public float leanAngle  = 16f;   // tam inputta Z eğimi
    public float turnAngle  = 12f;   // tam inputta Y dönüş
    public float leanSmooth = 9f;

    float   _phase;
    float   _lean;
    Vector3 _upperBase;

    void Awake()
    {
        if (runner == null) runner = GetComponentInParent<RealtimeRunnerController>();
        if (upperBody != null) _upperBase = upperBody.localPosition;
    }

    void Update()
    {
        _phase += stepRate * Time.deltaTime;
        float s = Mathf.Sin(_phase);

        // Bacaklar zıt fazda salınır
        if (legR != null) legR.localRotation = Quaternion.Euler( s * legSwing, 0f, 0f);
        if (legL != null) legL.localRotation = Quaternion.Euler(-s * legSwing, 0f, 0f);
        // Kollar bacaklara zıt salınır (doğal koşu)
        if (armR != null) armR.localRotation = Quaternion.Euler(-s * armSwing, 0f, 0f);
        if (armL != null) armL.localRotation = Quaternion.Euler( s * armSwing, 0f, 0f);

        // Üst gövde adım başına iki kez hafif zıplar (mutlak sinüs)
        if (upperBody != null)
            upperBody.localPosition = _upperBase + Vector3.up * (Mathf.Abs(s) * bobHeight);

        // Hareket yönüne eğil + hafif dön
        float input = runner != null ? runner.HorizontalInput : 0f;
        _lean = Mathf.Lerp(_lean, Mathf.Clamp(input, -1f, 1f), leanSmooth * Time.deltaTime);
        transform.localRotation = Quaternion.Euler(0f, _lean * turnAngle, -_lean * leanAngle);
    }
}
