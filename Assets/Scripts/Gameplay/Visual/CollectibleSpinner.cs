using UnityEngine;

// Toplanabilir objenin görselini döndürür + hafif yukarı-aşağı süzülür.
// Yalnızca görsel: collider/skor mantığına dokunmaz (ayrı child objede çalışır).
public class CollectibleSpinner : MonoBehaviour
{
    [Tooltip("Saniyedeki dönüş derecesi (dünya Y ekseni — coin gibi döner).")]
    public float spinSpeed = 200f;
    [Tooltip("Süzülme genliği (birim).")]
    public float bobAmp = 0.12f;
    [Tooltip("Süzülme frekansı.")]
    public float bobRate = 3f;

    float   _phase;
    Vector3 _baseLocal;

    void Start()
    {
        _baseLocal = transform.localPosition;
        _phase     = Random.value * 6.28f; // her obje farklı fazda
    }

    void Update()
    {
        // Dünya Y çevresinde dön → coin "çevirme" görünümü
        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);

        _phase += bobRate * Time.deltaTime;
        transform.localPosition = _baseLocal + Vector3.up * (Mathf.Sin(_phase) * bobAmp);
    }
}
