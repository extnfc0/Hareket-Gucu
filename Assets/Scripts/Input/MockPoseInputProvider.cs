using UnityEngine;

// Kamera yokken klavye ile sahte PoseFrameData üretir (test amaçlı).
// RealtimeRunnerController'a "Pose Provider" olarak atanabilir; ya da kamera
// hazır değilse controller zaten kendi klavye fallback'ini kullanır.
//   A / Sol Ok  → sola (sol kol + sola eğim)
//   D / Sağ Ok  → sağa (sağ kol + sağa eğim)
//   W / Space   → iki kol birden (bonus/test)
public class MockPoseInputProvider : MonoBehaviour, IPoseInputProvider
{
    [Tooltip("Klavye basışının analog değere ulaşma hızı (büyük = daha hızlı).")]
    public float rampSpeed = 4f;

    public bool IsReady => true;

    // Tuşlar basılı tutuldukça 0'dan 1'e doğru yumuşakça artan analog değerler.
    float _lean, _right, _left;

    void Update()
    {
        bool right = Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow);
        bool left  = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow);
        bool both  = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.Space);

        float rTarget    = (right || both) ? 1f : 0f;
        float lTarget    = (left  || both) ? 1f : 0f;
        float leanTarget = (right ? 1f : 0f) - (left ? 1f : 0f);

        _right = Mathf.MoveTowards(_right, rTarget, rampSpeed * Time.deltaTime);
        _left  = Mathf.MoveTowards(_left,  lTarget, rampSpeed * Time.deltaTime);
        _lean  = Mathf.MoveTowards(_lean,  leanTarget, rampSpeed * Time.deltaTime);
    }

    public PoseFrameData GetFrame() => new PoseFrameData
    {
        bodyLeanNormalized      = _lean,
        rightArmRaiseNormalized = _right,
        leftArmRaiseNormalized  = _left,
        poseConfidence          = 1f,
        timestamp               = Time.time
    };
}
