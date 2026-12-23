using UnityEngine;

// Toplama anında küçük parlama/pop efekti. Kendini hızla büyütüp küçültür, sonra yok eder.
// Tamamen görsel; Spawn() statik olarak Collectible toplandığında çağrılır.
public class CollectPop : MonoBehaviour
{
    float        _t;
    float        _life = 0.30f;
    float        _maxScale = 1.7f;
    Vector3      _start = Vector3.one * 0.3f;
    static Material _sharedMat;

    public static void Spawn(Vector3 pos, Color color)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "CollectPop";
        var col = go.GetComponent<Collider>(); if (col) Destroy(col);
        go.transform.position   = pos;
        go.transform.localScale = Vector3.one * 0.3f;

        if (_sharedMat == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _sharedMat = new Material(sh);
            _sharedMat.EnableKeyword("_EMISSION");
        }
        var r = go.GetComponent<Renderer>();
        r.material = _sharedMat;
        r.material.color = color;
        if (r.material.HasProperty("_BaseColor")) r.material.SetColor("_BaseColor", color);
        if (r.material.HasProperty("_EmissionColor")) r.material.SetColor("_EmissionColor", color * 2.2f);

        go.AddComponent<CollectPop>();
    }

    void Update()
    {
        _t += Time.deltaTime;
        float k = _t / _life;
        if (k >= 1f) { Destroy(gameObject); return; }
        // 0→tepe→0 ölçek darbesi
        float scale = Mathf.Lerp(0.3f, _maxScale, Mathf.Sin(k * Mathf.PI));
        transform.localScale = Vector3.one * scale;
    }
}
