using UnityEngine;

// Yol kenarındaki egzersiz/seyirci figürlerine hafif "canlı" hareket verir.
// Mod 0: gövde hafif sallanır (idle). Mod 1: kollar yukarı-aşağı (egzersiz/el sallama).
// Yalnızca görsel; gameplay alanının dışında dururlar.
public class SideFigureIdle : MonoBehaviour
{
    public int   mode  = 0;          // 0=sway, 1=kol egzersizi
    public float rate  = 2f;
    public float amount = 8f;        // derece
    public Transform armR, armL;     // mode 1 için kol pivotları

    float _phase;

    void Start() { _phase = Random.value * 6.28f; }

    void Update()
    {
        _phase += rate * Time.deltaTime;
        float s = Mathf.Sin(_phase);

        if (mode == 0)
        {
            // Hafif yana salınım (gövdeden)
            transform.localRotation = Quaternion.Euler(0f, 0f, s * amount);
        }
        else
        {
            // Kolları yukarı-aşağı (egzersiz). Pivotlar omuzda.
            float a = (s * 0.5f + 0.5f) * amount; // 0..amount
            if (armR != null) armR.localRotation = Quaternion.Euler(0f, 0f, -a);
            if (armL != null) armL.localRotation = Quaternion.Euler(0f, 0f,  a);
        }
    }
}
