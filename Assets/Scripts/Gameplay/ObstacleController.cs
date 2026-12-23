using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Tek bir "toplama kapısını" temsil eder: kapı görselini ve toplanabilir küreyi oluşturur.
// Rehab ilkesi: engel değil ödül — doğru hareket küreyi toplar; kaçırılırsa
// hiçbir ceza yok, küre sessizce söner ve oyuncu akıp geçer.
public class ObstacleController : MonoBehaviour
{
    public ObstacleType obstacleType;

    public bool IsCollected  { get; private set; }
    // Oyuncu toplama bölgesinin (trigger) içinde mi — CourseManager pencereyi buna göre açar
    public bool PlayerInZone { get; private set; }

    // Toplama penceresi: kapıdan bu kadar önce başlar, hafif sonrasında biter
    const float ZONE_AHEAD  = 9f;
    const float ZONE_BEHIND = 1f;

    static GameObject _orbPrefab;
    static bool       _orbPrefabSearched;

    readonly List<GameObject> _visuals = new List<GameObject>();
    Transform _orb;
    Vector3   _orbBasePos;
    bool      _orbFading;

    void Awake()
    {
        // Editor'de önceden oluşturulmuş görsel çocuklar varsa listeye ekle
        if (_visuals.Count == 0 && transform.childCount > 0)
            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i).gameObject;
                if (child.name == "CollectibleOrb") continue;
                _visuals.Add(child);
            }

        // Oyuncu kapıların içinden geçebilmeli — görsellerde katı collider kalmamalı
        foreach (var col in GetComponentsInChildren<Collider>())
            if (!col.isTrigger) Destroy(col);
    }

    void Start()
    {
        EnsureOrb();
        EnsureZone();
    }

    void Update()
    {
        if (_orb == null || IsCollected || _orbFading) return;
        // Hafif süzülme + dönme — toplanabilir olduğunu hissettirir
        float bob = Mathf.Sin(Time.time * 2.5f + transform.position.z) * 0.15f;
        _orb.localPosition = _orbBasePos + new Vector3(0f, bob, 0f);
        _orb.Rotate(0f, 60f * Time.deltaTime, 0f, Space.World);
    }

    public ActionType GetRequiredAction()
    {
        switch (obstacleType)
        {
            case ObstacleType.RightGate:   return ActionType.MoveRight;
            case ObstacleType.LeftGate:    return ActionType.MoveLeft;
            case ObstacleType.Barrier:     return ActionType.Jump;
            case ObstacleType.RightHazard: return ActionType.DodgeRight;
            case ObstacleType.LeftHazard:  return ActionType.DodgeLeft;
            default:                       return ActionType.None;
        }
    }

    // Doğru hareket zamanında yapıldı: küre oyuncuya uçar, kapı açılma animasyonu oynar
    public void Collect(Transform player)
    {
        if (IsCollected) return;
        IsCollected = true;
        if (_orb != null) StartCoroutine(CollectAnim(player));
        StartCoroutine(ClearAnim());
    }

    // --- Toplama bölgesi (fizik trigger) ---

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        PlayerInZone = true;
    }

    void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        PlayerInZone = false;
        // Toplanmadan geçildi — küre sessizce söner, ceza/mesaj yok
        if (!IsCollected && _orb != null && !_orbFading)
            StartCoroutine(FadeOrbAnim());
    }

    // --- Küre ve bölge kurulumu ---

    void EnsureOrb()
    {
        if (_orb != null) return;
        var existing = transform.Find("CollectibleOrb");
        if (existing != null)
        {
            _orb        = existing;
            _orbBasePos = OrbLocalPos();
            _orb.localPosition = _orbBasePos;
            return;
        }

        if (!_orbPrefabSearched)
        {
            _orbPrefab         = Resources.Load<GameObject>("CollectibleOrb");
            _orbPrefabSearched = true;
        }

        GameObject go;
        if (_orbPrefab != null)
        {
            go = Instantiate(_orbPrefab, transform);
        }
        else
        {
            // Prefab bulunamazsa basit küre — oyun yine çalışır
            go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * 0.55f;
            var sh  = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            var mat = new Material(sh) { color = new Color(1f, 0.85f, 0.25f) };
            go.GetComponent<Renderer>().material = mat;
            Destroy(go.GetComponent<Collider>());
        }

        go.name     = "CollectibleOrb";
        _orbBasePos = OrbLocalPos();
        go.transform.localPosition = _orbBasePos;
        _orb = go.transform;
    }

    // Küre, doğru hareketin oyuncuyu götüreceği noktada durur:
    // geçitlerde açık tarafta, bariyerde zıplama yayının tepesinde, engelde güvenli tarafta.
    Vector3 OrbLocalPos()
    {
        switch (obstacleType)
        {
            case ObstacleType.RightGate:   return new Vector3( 2.0f, 1.5f, 0f);
            case ObstacleType.LeftGate:    return new Vector3(-2.0f, 1.5f, 0f);
            case ObstacleType.Barrier:     return new Vector3( 0f,   2.6f, 0f);
            case ObstacleType.RightHazard: return new Vector3( 1.5f, 1.5f, 0f);
            case ObstacleType.LeftHazard:  return new Vector3(-1.5f, 1.5f, 0f);
            default:                       return new Vector3( 0f,   1.5f, 0f);
        }
    }

    void EnsureZone()
    {
        if (GetComponent<BoxCollider>() != null) return;

        // Trigger bölge: kapıdan ZONE_AHEAD önce başlar, ZONE_BEHIND sonra biter.
        // Tüm şeritleri kapsar — oyuncu hangi şeritte olursa olsun pencere açılır.
        var box       = gameObject.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center    = new Vector3(0f, 2.5f, (ZONE_BEHIND - ZONE_AHEAD) * 0.5f);
        box.size      = new Vector3(10f, 6f, ZONE_AHEAD + ZONE_BEHIND);

        // CharacterController ile trigger olaylarının güvenilir çalışması için
        var rb         = gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity  = false;
    }

    // --- Animasyonlar ---

    // Küre oyuncuya uçar ve küçülerek kaybolur — "kazandın" hissi
    IEnumerator CollectAnim(Transform player)
    {
        float dur = 0.35f;
        float e   = 0f;
        Vector3 startPos   = _orb.position;
        Vector3 startScale = _orb.localScale;

        while (e < dur && player != null)
        {
            e += Time.deltaTime;
            float t = e / dur;
            _orb.position   = Vector3.Lerp(startPos, player.position + Vector3.up * 1.2f, t * t);
            _orb.localScale = Vector3.Lerp(startScale, Vector3.zero, t);
            yield return null;
        }
        Destroy(_orb.gameObject);
        _orb = null;
    }

    // Kaçırılan küre yumuşakça söner — dramatik değil, sessiz
    IEnumerator FadeOrbAnim()
    {
        _orbFading = true;
        float dur = 1.0f;
        float e   = 0f;
        Vector3 startScale = _orb.localScale;

        while (e < dur)
        {
            e += Time.deltaTime;
            _orb.localScale = Vector3.Lerp(startScale, Vector3.zero, e / dur);
            yield return null;
        }
        Destroy(_orb.gameObject);
        _orb = null;
    }

    // Kapı görselleri küçülerek "açılır" — yalnızca görseller kapanır,
    // root aktif kalır (küre animasyonu ve trigger yaşamaya devam eder)
    IEnumerator ClearAnim()
    {
        float dur = 0.22f;
        float e   = 0f;
        var starts = new Vector3[_visuals.Count];
        for (int i = 0; i < _visuals.Count; i++)
            starts[i] = _visuals[i] != null ? _visuals[i].transform.localScale : Vector3.one;

        while (e < dur)
        {
            e += Time.deltaTime;
            float t = e / dur;
            for (int i = 0; i < _visuals.Count; i++)
                if (_visuals[i] != null)
                    _visuals[i].transform.localScale = Vector3.Lerp(starts[i], Vector3.zero, t);
            yield return null;
        }
        for (int i = 0; i < _visuals.Count; i++)
            if (_visuals[i] != null) _visuals[i].SetActive(false);
    }

    // --- Görsel Yardımcı Metotlar ---

    Material MakeMat(Color c)
    {
        var sh  = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        var mat = new Material(sh);
        mat.color = c;
        return mat;
    }

    GameObject AddBlock(Vector3 lpos, Vector3 scale, Color color)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.transform.parent        = transform;
        go.transform.localPosition = lpos;
        go.transform.localScale    = scale;
        go.GetComponent<Renderer>().material = MakeMat(color);
        Object.Destroy(go.GetComponent<Collider>());
        _visuals.Add(go);
        return go;
    }

    // CourseManager bu metodu çağırarak görsel inşa eder
    public void BuildVisual()
    {
        switch (obstacleType)
        {
            case ObstacleType.RightGate:   BuildGate(true);   break;
            case ObstacleType.LeftGate:    BuildGate(false);  break;
            case ObstacleType.Barrier:     BuildBarrier();    break;
            case ObstacleType.RightHazard: BuildHazard(true); break;
            case ObstacleType.LeftHazard:  BuildHazard(false);break;
        }
    }

    void BuildGate(bool rightOpen)
    {
        // rightOpen=true  → sağ geçit (turuncu/altın): sol ve orta kapalı, sağ açık
        // rightOpen=false → sol geçit (mavi): sağ ve orta kapalı, sol açık
        Color c    = rightOpen ? new Color(1f, 0.6f, 0f) : new Color(0.2f, 0.5f, 1f);
        float wallX = rightOpen ? -1.5f : 1.5f;

        AddBlock(new Vector3(wallX,  2.0f, 0f), new Vector3(4.5f, 4.0f, 0.5f), c);
        AddBlock(new Vector3(0f,     4.3f, 0f), new Vector3(7.0f, 0.4f, 0.5f), c * 0.75f);
    }

    void BuildBarrier()
    {
        // Yeşil yatay bariyer — zıplanarak aşılır
        Color green = new Color(0.2f, 0.75f, 0.3f);
        AddBlock(new Vector3(0f,  0.65f, 0f), new Vector3(7.0f, 1.3f, 0.6f), green);
        // Sarı uyarı şeritleri
        AddBlock(new Vector3(-2f, 0.65f, -0.35f), new Vector3(0.3f, 1.3f, 0.1f), Color.yellow);
        AddBlock(new Vector3( 2f, 0.65f, -0.35f), new Vector3(0.3f, 1.3f, 0.1f), Color.yellow);
    }

    void BuildHazard(bool dodgeRight)
    {
        // dodgeRight=true  → Sağ Engel: tehlike sol tarafta, oyuncu sağa kaçar
        // dodgeRight=false → Sol Engel: tehlike sağ tarafta, oyuncu sola kaçar
        Color red = new Color(0.9f, 0.2f, 0.1f);
        float xPos = dodgeRight ? -2.2f : 2.2f;

        AddBlock(new Vector3(xPos, 1.5f, 0f), new Vector3(2.0f, 3.0f, 0.6f), red);
        // Zemin uyarı şeridi
        AddBlock(new Vector3(xPos, 0.05f, 0f), new Vector3(2.0f, 0.1f, 1.8f), Color.yellow);
    }
}
