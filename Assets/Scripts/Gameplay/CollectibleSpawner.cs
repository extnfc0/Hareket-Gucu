using UnityEngine;

// Puan objelerini üretir. Sol / Orta / Sağ bölgelerde, belirli aralıklarla
// karakterin önünde spawn eder; objeler oyuncuya doğru akar (Collectible halleder).
// Prefab gerektirmez — küreyi koddan oluşturur (CourseManager'ın engel kurma mantığı gibi).
public class CollectibleSpawner : MonoBehaviour
{
    [Header("Referans")]
    [Tooltip("Karakter transformu (spawn ve despawn Z'sini hesaplamak için).")]
    public Transform player;

    [Header("Spawn Ayarları")]
    [Tooltip("Kaç saniyede bir yeni obje çıkar.")]
    public float spawnInterval = 1.2f;
    [Tooltip("Obje karakterin kaç metre önünde belirir.")]
    public float spawnDistance = 30f;
    [Tooltip("Sol/sağ bölge için X mesafesi. maxHorizontalOffset'ten BÜYÜK olmamalı (ulaşılabilsin).")]
    public float laneOffset = 3f;
    [Tooltip("Objenin yerden yüksekliği (karakter merkezine denk gelmeli).")]
    public float spawnHeight = 1f;
    [Tooltip("Objenin akma hızı.")]
    public float flowSpeed = 10f;
    [Tooltip("Obje boyutu.")]
    public float collectibleScale = 1f;
    [Tooltip("Karakterin kaç metre gerisinde kaçırılmış sayılır.")]
    public float despawnBehind = 3f;

    bool  _active;
    float _timer;

    public void BeginSpawning() { _active = true; _timer = 0f; }
    public void StopSpawning()  { _active = false; }

    void Update()
    {
        if (!_active) return;

        _timer += Time.deltaTime;
        if (_timer >= spawnInterval)
        {
            _timer = 0f;
            SpawnOne();
        }
    }

    void SpawnOne()
    {
        // Bölge seç: 0 = sol, 1 = orta, 2 = sağ
        int lane = Random.Range(0, 3);
        float x = lane == 0 ? -laneOffset : (lane == 2 ? laneOffset : 0f);

        float baseZ = player != null ? player.position.z : 0f;

        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Collectible";
        go.transform.SetParent(transform);
        go.transform.position   = new Vector3(x, spawnHeight, baseZ + spawnDistance);
        go.transform.localScale = Vector3.one * collectibleScale;

        // Trigger collider — temas tespiti için
        var col = go.GetComponent<Collider>();
        col.isTrigger = true;

        // Kinematik Rigidbody — transformla hareket eden trigger'ın OnTriggerEnter üretmesi için
        var rb = go.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity  = false;

        // GÖRSEL: küre collider host'u görünmez yap; yerine dönen parlak ALTIN COIN child ekle.
        // (Collider/trigger/skor mantığı host'ta korunur — yalnızca görünüm değişir.)
        var hostRend = go.GetComponent<MeshRenderer>();
        if (hostRend != null) hostRend.enabled = false;

        var coin = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        coin.name = "CoinVisual";
        var coinCol = coin.GetComponent<Collider>();
        if (coinCol != null) Destroy(coinCol);                 // collider yalnızca host'ta
        coin.transform.SetParent(go.transform, false);
        coin.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // disk kameraya bakar
        coin.transform.localScale    = new Vector3(0.55f, 0.06f, 0.55f);
        coin.GetComponent<MeshRenderer>().sharedMaterial = CoinMaterial();
        coin.AddComponent<CollectibleSpinner>();

        var c = go.AddComponent<Collectible>();
        c.flowSpeed = flowSpeed;
        c.despawnZ  = baseZ - despawnBehind;
    }

    // Paylaşılan parlak altın coin materyali (bir kez oluşturulur).
    static Material _coinMat;
    static Material CoinMaterial()
    {
        if (_coinMat != null) return _coinMat;
        var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        _coinMat = new Material(sh);
        var gold = new Color(1f, 0.82f, 0.22f);
        _coinMat.color = gold;
        if (_coinMat.HasProperty("_BaseColor"))     _coinMat.SetColor("_BaseColor", gold);
        if (_coinMat.HasProperty("_Metallic"))      _coinMat.SetFloat("_Metallic", 0.7f);
        if (_coinMat.HasProperty("_Smoothness"))    _coinMat.SetFloat("_Smoothness", 0.7f);
        _coinMat.EnableKeyword("_EMISSION");
        if (_coinMat.HasProperty("_EmissionColor")) _coinMat.SetColor("_EmissionColor", gold * 0.45f);
        return _coinMat;
    }
}
