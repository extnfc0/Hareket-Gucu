using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Webcam önizlemesinin üzerine algılama bölgesi kutularını çizer.
// "WebcamPreviewPanel" içinde WebcamFeed'in kardeşi olarak çalışma zamanında oluşturulur.
// WebcamFeed'in -1 X scale aynasını dikkate alarak ekran solunu oyuncunun solu olarak gösterir.
public class WebcamZoneOverlay : MonoBehaviour
{
    // Bölge sırası: Sol Kol, Sağ Kol, Sol Gövde, Sağ Gövde
    static readonly string[]  ZoneLabels  = { "Sol Kol", "Sağ Kol", "Sol Gövde", "Sağ Gövde" };

    // Overlay alanı içinde her kutu için anchor köşeleri (sol, sağ, alt, üst)
    // Ekran solu = oyuncunun sol kolu (ayna nedeniyle)
    static readonly Vector2[] AnchorMins =
    {
        new Vector2(0f,   0.5f), // Sol Kol — sol üst
        new Vector2(0.5f, 0.5f), // Sağ Kol — sağ üst
        new Vector2(0f,   0f),   // Sol Gövde — sol alt
        new Vector2(0.5f, 0f),   // Sağ Gövde — sağ alt
    };
    static readonly Vector2[] AnchorMaxs =
    {
        new Vector2(0.5f, 1f),   // Sol Kol
        new Vector2(1f,   1f),   // Sağ Kol
        new Vector2(0.5f, 0.5f), // Sol Gövde
        new Vector2(1f,   0.5f), // Sağ Gövde
    };

    static readonly Color NORMAL   = new Color(1f, 1f, 1f, 0.10f);           // çok saydam beyaz
    static readonly Color ACTIVE   = new Color(1f, 0.85f, 0.1f, 0.45f);      // parlak sarı
    const float HIGHLIGHT_DURATION = 0.55f;

    readonly Image[] _zones  = new Image[4];
    readonly float[] _timers = new float[4];

    // InputRouter abonelik referansları
    Action _onLeft, _onRight, _onJump, _onDodgeLeft, _onDodgeRight;

    void Start()
    {
        var panelGo = GameObject.Find("WebcamPreviewPanel");
        if (panelGo == null)
        {
            Debug.LogWarning("[ZoneOverlay] 'WebcamPreviewPanel' bulunamadı — bölge kaplaması oluşturulmadı.");
            enabled = false;
            return;
        }

        // Mevcut ZoneOverlayContainer varsa kullan, yoksa oluştur
        var existingT = panelGo.transform.Find("ZoneOverlayContainer");
        var container = existingT != null ? existingT.gameObject : CreateContainer(panelGo);

        // Container Image bileşenini ekle/doğrula
        var cImg           = container.GetComponent<Image>() ?? container.AddComponent<Image>();
        cImg.color         = Color.clear;
        cImg.raycastTarget = false;

        container.transform.SetAsLastSibling();

        // Her bölge için mevcut GO'yu bul veya oluştur, Image ve Label ekle/doğrula
        for (int i = 0; i < 4; i++)
        {
            var zoneName = "Zone_" + ZoneLabels[i];
            var zT       = container.transform.Find(zoneName);
            var zGo      = zT != null ? zT.gameObject : CreateZoneGo(zoneName, container.transform, i);

            // Editor'de oluşturulan GOs'ların RectTransform olmayabilir — ekle
            if (zGo.GetComponent<RectTransform>() == null)
            {
                var rt       = zGo.AddComponent<RectTransform>();
                rt.anchorMin = AnchorMins[i];
                rt.anchorMax = AnchorMaxs[i];
                rt.offsetMin = new Vector2(3f, 3f);
                rt.offsetMax = new Vector2(-3f, -3f);
            }

            var img          = zGo.GetComponent<Image>() ?? zGo.AddComponent<Image>();
            img.color        = NORMAL;
            img.raycastTarget = false;
            _zones[i]        = img;

            EnsureLabel(zGo, ZoneLabels[i]);
        }

        // InputRouter olaylarına abone ol
        if (InputRouter.Instance != null)
        {
            _onLeft       = () => Flash(0);
            _onRight      = () => Flash(1);
            _onJump       = () => { Flash(0); Flash(1); };
            _onDodgeLeft  = () => Flash(2);
            _onDodgeRight = () => Flash(3);

            InputRouter.Instance.OnMoveLeft   += _onLeft;
            InputRouter.Instance.OnMoveRight  += _onRight;
            InputRouter.Instance.OnJump       += _onJump;
            InputRouter.Instance.OnDodgeLeft  += _onDodgeLeft;
            InputRouter.Instance.OnDodgeRight += _onDodgeRight;
        }
    }

    GameObject CreateContainer(GameObject panelGo)
    {
        var c        = new GameObject("ZoneOverlayContainer");
        c.transform.SetParent(panelGo.transform, false);
        var rt       = c.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return c;
    }

    GameObject CreateZoneGo(string name, Transform parent, int idx)
    {
        var zGo      = new GameObject(name);
        zGo.transform.SetParent(parent, false);
        var rt       = zGo.AddComponent<RectTransform>();
        rt.anchorMin = AnchorMins[idx];
        rt.anchorMax = AnchorMaxs[idx];
        rt.offsetMin = new Vector2(3f, 3f);
        rt.offsetMax = new Vector2(-3f, -3f);
        return zGo;
    }

    void EnsureLabel(GameObject zGo, string text)
    {
        var lT  = zGo.transform.Find("Label");
        var lGo = lT != null ? lT.gameObject : new GameObject("Label");
        if (lT == null) lGo.transform.SetParent(zGo.transform, false);

        // GetComponent önce dene; yoksa AddComponent. Null guard ile devam et.
        var lRt = lGo.GetComponent<RectTransform>();
        if (lRt == null) lRt = lGo.AddComponent<RectTransform>();
        if (lRt == null) return; // güvenlik — AddComponent başarısız olursa geç

        lRt.anchorMin = Vector2.zero;
        lRt.anchorMax = Vector2.one;
        lRt.offsetMin = Vector2.zero;
        lRt.offsetMax = Vector2.zero;

        var tmp           = lGo.GetComponent<TextMeshProUGUI>() ?? lGo.AddComponent<TextMeshProUGUI>();
        if (tmp == null) return;
        tmp.text          = text;
        tmp.fontSize      = 11f;
        tmp.alignment     = TextAlignmentOptions.Center;
        tmp.color         = new Color(1f, 1f, 0.75f, 0.9f);
        tmp.raycastTarget = false;
    }

    void OnDestroy()
    {
        if (InputRouter.Instance == null) return;
        InputRouter.Instance.OnMoveLeft   -= _onLeft;
        InputRouter.Instance.OnMoveRight  -= _onRight;
        InputRouter.Instance.OnJump       -= _onJump;
        InputRouter.Instance.OnDodgeLeft  -= _onDodgeLeft;
        InputRouter.Instance.OnDodgeRight -= _onDodgeRight;
    }

    void Flash(int idx)
    {
        if ((uint)idx >= 4 || _zones[idx] == null) return;
        _zones[idx].color = ACTIVE;
        _timers[idx]      = HIGHLIGHT_DURATION;
    }

    void Update()
    {
        for (int i = 0; i < 4; i++)
        {
            if (_timers[i] <= 0f) continue;
            _timers[i] -= Time.deltaTime;
            if (_timers[i] <= 0f && _zones[i] != null)
                _zones[i].color = NORMAL;
        }
    }
}
