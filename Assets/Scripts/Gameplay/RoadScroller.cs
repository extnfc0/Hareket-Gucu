using System.Collections.Generic;
using UnityEngine;

// Başa sarılan öğeye haber vermek için (ör. yan figür görünümünü çeşitlendirme).
public interface IScrollRecyclable { void OnScrollRecycled(); }

// Dünya dekorunu (ağaç, çalı, çit, şerit çizgisi, yan figür...) oyuncuya doğru (-Z) kaydırır
// ve recycleZ gerisine geçince resetZ tarafına başa sarar → karakter yerinde koşarken
// "ileri akan dünya" hissi verir. YALNIZ Z değişir; Y/X'e dokunulmaz (havada obje olmaz).
// containers'taki kapsayıcıların tüm doğrudan çocukları Start'ta otomatik kaydedilir.
// Yalnız görsel; CharacterController/oynanış etkilenmez.
public class RoadScroller : MonoBehaviour
{
    [Tooltip("Akış hızı (birim/sn). Küre akış hızına yakın tutmak iyi durur.")]
    public float speed = 9f;
    [Tooltip("Bu Z'nin gerisine geçen öğe başa sarılır (kameranın arkası).")]
    public float recycleZ = -12f;
    [Tooltip("Başa sarınca taşınacağı en uzak Z.")]
    public float resetZ = 44f;
    [Tooltip("Doğrudan çocukları Start'ta otomatik kaydedilecek dekor kapsayıcıları.")]
    public Transform[] containers;

    readonly List<Transform> _items = new List<Transform>();
    readonly List<IScrollRecyclable> _recycles = new List<IScrollRecyclable>();

    void Start()
    {
        if (containers == null) return;
        foreach (var c in containers)
        {
            if (c == null) continue;
            foreach (Transform child in c)
                Register(child);
        }
    }

    public void Register(Transform t)
    {
        if (t == null) return;
        _items.Add(t);
        _recycles.Add(t.GetComponent<IScrollRecyclable>());
    }

    void Update()
    {
        float span = resetZ - recycleZ;
        float dz   = speed * Time.deltaTime;
        for (int i = 0; i < _items.Count; i++)
        {
            var t = _items[i];
            if (t == null) continue;
            var p = t.position;
            p.z -= dz;                 // yalnız Z — Y/X korunur
            if (p.z < recycleZ)
            {
                p.z += span;           // başa sar
                t.position = p;
                if (_recycles[i] != null) _recycles[i].OnScrollRecycled();
            }
            else t.position = p;
        }
    }
}
