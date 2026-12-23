using UnityEngine;

// Her kamera/pose frame'i için normalize edilmiş vücut verisini taşır.
// Tüm değerler normalize: kollar 0..1, gövde eğimi -1..+1.
// Bu struct sayesinde hareket algılama (WebcamInputSource/MoveNet) ile
// oyun mantığı (interpreter, controller) birbirinden ayrışır.
[System.Serializable]
public struct PoseFrameData
{
    // Gövde eğimi: sola eğim negatif (-1), sağa eğim pozitif (+1), nötr 0.
    public float bodyLeanNormalized;

    // Sağ kol kaldırma/yana açma miktarı (0 = aşağıda, 1 = kişisel maksimumda).
    public float rightArmRaiseNormalized;

    // Sol kol kaldırma/yana açma miktarı (0..1).
    public float leftArmRaiseNormalized;

    // Pose tespitinin ne kadar güvenilir olduğu (0..1). Kamera yoksa/karanlıksa düşer.
    public float poseConfidence;

    // Bu verinin üretildiği an (Time.time).
    public float timestamp;

    // Veri yokken kullanılacak boş frame.
    public static PoseFrameData Empty => new PoseFrameData
    {
        bodyLeanNormalized      = 0f,
        rightArmRaiseNormalized = 0f,
        leftArmRaiseNormalized  = 0f,
        poseConfidence          = 0f,
        timestamp               = 0f
    };
}
