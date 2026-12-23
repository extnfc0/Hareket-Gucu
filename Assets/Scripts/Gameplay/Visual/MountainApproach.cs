using UnityEngine;

// Arka plan dağlarını seans boyunca YAVAŞÇA büyütüp hafifçe yaklaştırır → ilerleme hissi.
// growDuration sonunda maxGrowth'ta sabitlenir (resetlenip zıplamaz). Değerler mütevazı
// tutuldu ki dağlar oyun alanını/UI'yı kapatmasın. Bu bileşen dağ kapsayıcısına eklenir;
// tüm çocukları (Mtn0..N) etkiler. Yalnız görsel.
public class MountainApproach : MonoBehaviour
{
    [Tooltip("Son ölçek çarpanı (1.3 = %30 büyür).")]
    public float maxGrowth = 1.3f;
    [Tooltip("Toplam yaklaşma mesafesi (birim, -Z yönünde).")]
    public float approachZ = 6f;
    [Tooltip("Büyümenin tamamlanma süresi (sn).")]
    public float growDuration = 150f;

    Vector3[] _baseScale;
    Vector3[] _basePos;
    float _t;

    void Start()
    {
        int n = transform.childCount;
        _baseScale = new Vector3[n];
        _basePos   = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            var c = transform.GetChild(i);
            _baseScale[i] = c.localScale;
            _basePos[i]   = c.position;
        }
    }

    void Update()
    {
        _t += Time.deltaTime;
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_t / growDuration));
        float g = Mathf.Lerp(1f, maxGrowth, k);
        for (int i = 0; i < transform.childCount && i < _baseScale.Length; i++)
        {
            var c = transform.GetChild(i);
            c.localScale = _baseScale[i] * g;   // pivot tabanda → yukarı doğru büyür
            var p = _basePos[i];
            p.z -= approachZ * k;
            c.position = p;
        }
    }
}
