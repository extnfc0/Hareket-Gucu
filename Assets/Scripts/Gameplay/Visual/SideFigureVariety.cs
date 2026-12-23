using UnityEngine;

// Yan figür başa sarıldığında (RoadScroller → IScrollRecyclable) görünümünü çeşitlendirir:
// rastgele tişört rengi, mod (sway/kol egzersizi), tempo ve hafif X kayması.
// Yalnız görsel — gameplay'e dokunmaz; figür yol dışındaki bandında kalır.
public class SideFigureVariety : MonoBehaviour, IScrollRecyclable
{
    public SideFigureIdle idle;
    public Renderer body;
    public Material[] shirtPalette;
    [Tooltip("Başa sarılınca X = tabanX ± xJitter (yoldan uzak kalır).")]
    public float xJitter = 0.7f;

    float _baseX;

    void Awake() { _baseX = transform.position.x; }

    public void OnScrollRecycled()
    {
        if (idle != null)
        {
            // Mod değişmeden önce eski salınım/kol dönüşlerini sıfırla (yamuk kalmasın).
            transform.localRotation = Quaternion.identity;
            if (idle.armR != null) idle.armR.localRotation = Quaternion.identity;
            if (idle.armL != null) idle.armL.localRotation = Quaternion.identity;

            idle.mode   = Random.value < 0.5f ? 0 : 1;
            idle.rate   = Random.Range(1.4f, 2.4f);
            idle.amount = idle.mode == 0 ? Random.Range(6f, 10f) : Random.Range(55f, 80f);
        }

        if (body != null && shirtPalette != null && shirtPalette.Length > 0)
            body.sharedMaterial = shirtPalette[Random.Range(0, shirtPalette.Length)];

        var p = transform.position;
        p.x = _baseX + Random.Range(-xJitter, xJitter);
        transform.position = p;
    }
}
