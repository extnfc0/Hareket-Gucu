using System.Collections;
using UnityEngine;

// [ESKİ SAHNE — Oyun.unity] Aktif oyunda karakteri RealtimeRunnerController sürer.
// Karakterin tüm fiziksel hareketlerini kontrol eder.
// InputRouter olaylarını dinler — doğrudan klavye veya webcam okumaz.
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("İleri Hareket")]
    public float normalSpeed   = 6f;
    [Tooltip("Kapıya yaklaşırken hız — hareketi yapmaya zaman tanır, ama akış asla durmaz.")]
    public float approachSpeed = 3.5f;

    [Header("Şerit Sistemi")]
    public float laneShiftSpeed   = 10f;
    public float laneMoveDuration = 0.55f; // Şerit animasyonu toplam süresi
    public float laneTiltAngle    = 12f;   // Şerit geçişi sırasında hafif eğim — dodge'dan küçük kalmalı
    const float LANE_LEFT   = -2.5f;
    const float LANE_CENTER =  0f;
    const float LANE_RIGHT  =  2.5f;
    // 0=sol, 1=orta, 2=sağ. Karakter geçtiği şeritte KALIR (ortaya geri dönmez).
    static readonly float[] LANE_X = { LANE_LEFT, LANE_CENTER, LANE_RIGHT };
    int _laneIndex = 1;

    [Header("Zıplama")]
    public float jumpHeight = 3.0f; // Metre cinsinden zıplama yüksekliği — jumpForce otomatik hesaplanır
    public float gravity    = -20f;

    [Header("Kaçış (Dodge)")]
    public float dodgeAngle    = 28f;  // Eğim açısı (derece) — laneTiltAngle'dan büyük olmalı
    public float dodgeDuration = 0.5f;

    CharacterController _cc;
    float     _targetX     = LANE_CENTER;
    float     _verticalVel = 0f;
    Coroutine _dodgeCo;
    Coroutine _laneCo;

    public bool SessionActive { get; set; } = false;

    void Awake() => _cc = GetComponent<CharacterController>();

    void Start()
    {
        if (InputRouter.Instance == null) return;
        InputRouter.Instance.OnMoveRight  += HandleMoveRight;
        InputRouter.Instance.OnMoveLeft   += HandleMoveLeft;
        InputRouter.Instance.OnJump       += HandleJump;
        InputRouter.Instance.OnDodgeRight += HandleDodgeRight;
        InputRouter.Instance.OnDodgeLeft  += HandleDodgeLeft;
    }

    void OnDestroy()
    {
        if (InputRouter.Instance == null) return;
        InputRouter.Instance.OnMoveRight  -= HandleMoveRight;
        InputRouter.Instance.OnMoveLeft   -= HandleMoveLeft;
        InputRouter.Instance.OnJump       -= HandleJump;
        InputRouter.Instance.OnDodgeRight -= HandleDodgeRight;
        InputRouter.Instance.OnDodgeLeft  -= HandleDodgeLeft;
    }

    void Update()
    {
        if (!SessionActive) return;

        // X: Şerit hareketi (smooth lerp)
        Vector3 pos = transform.position;
        float newX  = Mathf.Lerp(pos.x, _targetX, Time.deltaTime * laneShiftSpeed);
        float dX    = newX - pos.x;

        // Y: Yerçekimi
        if (_cc.isGrounded)
            _verticalVel = Mathf.Max(_verticalVel, -2f);
        else
            _verticalVel += gravity * Time.deltaTime;

        // Z: İleri hız — kapıya yaklaşırken yavaşlar ama HİÇ durmaz (rehab: akış kesilmez)
        float dist = CourseManager.Instance != null
            ? CourseManager.Instance.DistanceToNextObstacle() : -1f;
        bool approaching = dist > 0f && dist < 8f;
        float fwd = approaching ? approachSpeed : normalSpeed;

        _cc.Move(new Vector3(dX, _verticalVel * Time.deltaTime, fwd * Time.deltaTime));
    }

    // --- Aksiyon Handler'ları ---

    void HandleMoveRight()
    {
        if (!SessionActive) return;
        StopTiltCoroutines();
        _laneIndex = Mathf.Min(_laneIndex + 1, 2); // bir sağ şerit, sağ kenarda kalır
        _targetX   = LANE_X[_laneIndex];
        _laneCo    = StartCoroutine(LaneTilt(-laneTiltAngle));
    }

    void HandleMoveLeft()
    {
        if (!SessionActive) return;
        StopTiltCoroutines();
        _laneIndex = Mathf.Max(_laneIndex - 1, 0); // bir sol şerit, sol kenarda kalır
        _targetX   = LANE_X[_laneIndex];
        _laneCo    = StartCoroutine(LaneTilt(laneTiltAngle));
    }

    void HandleJump()
    {
        if (!SessionActive) return;
        // v = sqrt(2 * |g| * h) → yükseklikten hız hesapla
        if (_cc.isGrounded) _verticalVel = Mathf.Sqrt(2f * Mathf.Abs(gravity) * jumpHeight);
    }

    void HandleDodgeRight()
    {
        if (!SessionActive) return;
        StopTiltCoroutines();
        _dodgeCo = StartCoroutine(Dodge(-dodgeAngle));
    }

    void HandleDodgeLeft()
    {
        if (!SessionActive) return;
        StopTiltCoroutines();
        _dodgeCo = StartCoroutine(Dodge(dodgeAngle));
    }

    // Önceki eğim coroutine'lerini durdurur ve rotasyonu sıfırlar.
    // Şerit + dodge aynı anda tetiklenirse transform.rotation çatışması önlenir.
    void StopTiltCoroutines()
    {
        if (_dodgeCo != null) { StopCoroutine(_dodgeCo); _dodgeCo = null; }
        if (_laneCo  != null) { StopCoroutine(_laneCo);  _laneCo  = null; }
        transform.rotation = Quaternion.identity;
    }

    // Şerit eğimi: yalnızca kısa Z eğimi animasyonu — şerit POZİSYONUNU değiştirmez
    // (hedef şerit handler'da ayarlanır ve karakter orada kalır).
    // laneTiltAngle < dodgeAngle olmalı — dodge'dan görsel fark korunur.
    IEnumerator LaneTilt(float tiltZ)
    {
        float half = laneMoveDuration * 0.5f;
        float e = 0f;

        // Hareket yönüne doğru hafifçe eğil
        while (e < half)
        {
            e += Time.deltaTime;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, tiltZ, e / half));
            yield return null;
        }

        // Eğimi düzelt (pozisyon korunur — şerit değişmez)
        e = 0f;
        while (e < half)
        {
            e += Time.deltaTime;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(tiltZ, 0f, e / half));
            yield return null;
        }

        transform.rotation = Quaternion.identity;
        _laneCo  = null;
    }

    // Dodge: büyük Z eğimi, şerit değişmez — şerit geçişinden açıkça ayrışır.
    IEnumerator Dodge(float angle)
    {
        float half = dodgeDuration * 0.5f;
        float e = 0f;

        while (e < half)
        {
            e += Time.deltaTime;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, angle, e / half));
            yield return null;
        }
        e = 0f;
        while (e < half)
        {
            e += Time.deltaTime;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(angle, 0f, e / half));
            yield return null;
        }

        transform.rotation = Quaternion.identity;
        _dodgeCo = null;
    }

    // Tamamlama zaferini canlandır
    public void PlayVictory()
    {
        if (_cc.isGrounded) _verticalVel = Mathf.Sqrt(2f * Mathf.Abs(gravity) * jumpHeight) * 0.55f;
    }
}
