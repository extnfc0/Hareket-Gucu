using UnityEngine;

// Tek bir puan objesi. Oyuncuya doğru akar; temas edince skor ekler.
// Oyuncuyu geçip giderse "kaçırıldı" sayılır. Trigger collider kullanır.
[RequireComponent(typeof(Collider))]
public class Collectible : MonoBehaviour
{
    [Tooltip("Objenin oyuncuya doğru akma hızı (-Z yönünde).")]
    public float flowSpeed = 10f;

    [Tooltip("Bu Z değerinin gerisine düşerse kaçırılmış sayılır ve yok edilir.")]
    public float despawnZ = -3f;

    bool _resolved; // toplandı veya kaçırıldı → tekrar sayma

    void Update()
    {
        // Oyuncuya doğru ak (dünya -Z yönünde)
        transform.position += Vector3.back * flowSpeed * Time.deltaTime;

        // Oyuncuyu geçtiyse: kaçırıldı
        if (!_resolved && transform.position.z < despawnZ)
        {
            _resolved = true;
            ScoreManager.Instance?.AddMissed();
            Destroy(gameObject);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (_resolved) return;
        if (!other.CompareTag("Player")) return;

        _resolved = true;
        ScoreManager.Instance?.AddCollected();
        CollectPop.Spawn(transform.position, new Color(1f, 0.9f, 0.4f)); // yalnız görsel parlama
        Destroy(gameObject);
    }
}
