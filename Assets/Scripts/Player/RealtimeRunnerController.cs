using UnityEngine;

// Karakteri yatay eksende (X) yumuşak ve ANALOG hareket ettirir.
// Eski şerit-şerit atlamalı sistemden farklı: input -1..+1 arası sürekli bir
// değer; karakter de o oranda sola/sağa akar.
//   input -1 → maksimum sol,  input 0 → merkez,  input +1 → maksimum sağ
// İleri (Z) hareket yok; karakter "yerinde koşar", toplanabilir objeler ona akar.
[DisallowMultipleComponent]
public class RealtimeRunnerController : MonoBehaviour
{
    [Header("Girdi Kaynağı")]
    [Tooltip("IPoseInputProvider uygulayan bileşen: WebcamInputSource ya da MockPoseInputProvider.")]
    public MonoBehaviour poseProviderBehaviour;
    [Tooltip("Pose → yatay input çeviren interpreter (boşsa aynı GameObject'ten alınır).")]
    public ExerciseInputInterpreter interpreter;

    [Header("Klavye Fallback")]
    [Tooltip("Kamera hazır değilse klavye ile test (A/D analog).")]
    public bool useKeyboardFallback = true;
    [Tooltip("Açıksa kamera HAZIR olsa bile klavye kullanılır (sunumda kamera sorun çıkarırsa).")]
    public bool forceKeyboardFallback = false;
    public float keyboardRampSpeed = 4f;

    [Header("Yatay Hareket")]
    [Tooltip("Karakterin merkezden sapabileceği maksimum X mesafesi.")]
    public float maxHorizontalOffset = 3f;
    [Tooltip("Hedefe yaklaşma hızı (input varken).")]
    public float horizontalSmoothSpeed = 8f;
    [Tooltip("Input nötrken merkeze dönüş hızı.")]
    public float returnToCenterSpeed = 4f;

    IPoseInputProvider _provider;
    float _currentX;
    float _centerX;

    // Klavye fallback için analog durumlar
    float _kLean, _kRight, _kLeft;

    // Dışarıya açık veriler (logger/HUD okur)
    public bool   Active          { get; private set; }
    public float  HorizontalInput { get; private set; }
    public float  PlayerX         => transform.position.x;
    public PoseFrameData LastFrame { get; private set; }
    // O an veri kameradan mı (provider hazır) yoksa klavyeden mi geliyor? HUD gösterir.
    public bool   UsingProvider   { get; private set; }

    void Awake()
    {
        _provider = poseProviderBehaviour as IPoseInputProvider;
        if (interpreter == null) interpreter = GetComponent<ExerciseInputInterpreter>();
        _centerX  = transform.position.x;
        _currentX = _centerX;
    }

    public void SetActive(bool active) => Active = active;

    void Update()
    {
        if (!Active) return;

        // 1) Pose verisini al (kamera hazırsa kameradan, değilse klavyeden)
        PoseFrameData frame;
        // forceKeyboardFallback açıksa kamerayı yok say (klavyeye düş).
        bool providerReady = !forceKeyboardFallback && _provider != null && _provider.IsReady;
        UsingProvider = providerReady;
        if (providerReady)              frame = _provider.GetFrame();
        else if (useKeyboardFallback)   frame = BuildKeyboardFrame();
        else                            frame = PoseFrameData.Empty;

        LastFrame = frame;

        // 2) Yatay input üret (deadzone + smoothing interpreter'da)
        float input = interpreter != null ? interpreter.Interpret(frame) : 0f;
        HorizontalInput = input;

        // 3) Input'u pozisyona çevir — analog ve yumuşak
        float targetX = _centerX + input * maxHorizontalOffset;
        float speed   = Mathf.Abs(input) < 0.01f ? returnToCenterSpeed : horizontalSmoothSpeed;
        _currentX = Mathf.Lerp(_currentX, targetX, speed * Time.deltaTime);

        Vector3 p = transform.position;
        p.x = _currentX;
        transform.position = p;
    }

    // Kamera yokken klavye basışını analog PoseFrameData'ya çevirir.
    PoseFrameData BuildKeyboardFrame()
    {
        bool right = Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow);
        bool left  = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow);
        bool both  = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.Space);

        float rTarget    = (right || both) ? 1f : 0f;
        float lTarget    = (left  || both) ? 1f : 0f;
        float leanTarget = (right ? 1f : 0f) - (left ? 1f : 0f);

        _kRight = Mathf.MoveTowards(_kRight, rTarget, keyboardRampSpeed * Time.deltaTime);
        _kLeft  = Mathf.MoveTowards(_kLeft,  lTarget, keyboardRampSpeed * Time.deltaTime);
        _kLean  = Mathf.MoveTowards(_kLean,  leanTarget, keyboardRampSpeed * Time.deltaTime);

        return new PoseFrameData
        {
            bodyLeanNormalized      = _kLean,
            rightArmRaiseNormalized = _kRight,
            leftArmRaiseNormalized  = _kLeft,
            poseConfidence          = 1f,
            timestamp               = Time.time
        };
    }
}
