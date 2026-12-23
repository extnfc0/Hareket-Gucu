using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Kol açısı ROM (hareket açıklığı) çubukları.
// Rehab ilkesi: kısmi efor görünür olmalı — eşiğin altındaki hareket de
// ekranda doluluk olarak karşılık bulur, "az kaldı!" hissi verir.
// HUDManager tarafından AddComponent ile eklenir; UI'sını HUDCanvas altında kendisi kurar.
public class RomBarUI : MonoBehaviour
{
    const float BAR_WIDTH  = 26f;
    const float BAR_HEIGHT = 140f;

    static readonly Color C_BG   = new Color(0f, 0f, 0f, 0.35f);
    static readonly Color C_LOW  = new Color(0.60f, 0.60f, 0.60f, 0.95f);
    static readonly Color C_MID  = new Color(1f, 0.85f, 0.20f, 0.95f);
    static readonly Color C_FULL = new Color(0.25f, 0.95f, 0.35f, 1f);

    WebcamInputSource _webcam;
    GameObject        _root;
    RectTransform     _leftFill, _rightFill;
    RectTransform     _leftLine, _rightLine;
    Image             _leftImg,  _rightImg;

    void Start()
    {
        _webcam = Object.FindAnyObjectByType<WebcamInputSource>();
        BuildBars();
    }

    void Update()
    {
        if (_root == null) return;

        // Kamera yoksa çubuklar gizli — klavye oyuncusuna gereksiz UI gösterme
        bool show = _webcam != null && _webcam.IsWebcamReady;
        if (_root.activeSelf != show) _root.SetActive(show);
        if (!show) return;

        // Çubuk doluluğu = açının kişisel maksimuma oranı (kısmi efor görünür).
        // Hedef çizgisi = kişisel tetik eşiğinin maksimuma oranı (uyarlanınca kayar).
        float lMax = Mathf.Max(1f, _webcam.LeftRaiseMax);
        float rMax = Mathf.Max(1f, _webcam.RightRaiseMax);
        UpdateBar(_leftFill,  _leftImg,  _leftLine,
                  _webcam.LeftAngle  / lMax, _webcam.LeftThreshold  / lMax);
        UpdateBar(_rightFill, _rightImg, _rightLine,
                  _webcam.RightAngle / rMax, _webcam.RightThreshold / rMax);
    }

    void UpdateBar(RectTransform fill, Image img, RectTransform line, float fillT, float threshFrac)
    {
        if (fill == null) return;
        fillT      = Mathf.Clamp01(fillT);
        threshFrac = Mathf.Clamp01(threshFrac);
        fill.localScale = new Vector3(1f, fillT, 1f);

        // Eşiğe ulaşınca yeşil; altında griden sarıya eşiğe göre normalize.
        img.color = fillT >= threshFrac
            ? C_FULL
            : Color.Lerp(C_LOW, C_MID, threshFrac > 0.01f ? fillT / threshFrac : fillT);

        // Hedef çizgisini eşik konumuna kaydır.
        if (line != null)
        {
            line.anchorMin = new Vector2(0f, threshFrac);
            line.anchorMax = new Vector2(1f, threshFrac);
        }
    }

    void BuildBars()
    {
        var canvas = GameObject.Find("HUDCanvas");
        if (canvas == null) return;

        _root = new GameObject("RomBars");
        _root.transform.SetParent(canvas.transform, false);
        var rootRt = _root.AddComponent<RectTransform>();
        rootRt.anchorMin = rootRt.anchorMax = new Vector2(0.5f, 0f); // alt-orta
        rootRt.pivot            = new Vector2(0.5f, 0f);
        rootRt.anchoredPosition = new Vector2(0f, 18f);
        rootRt.sizeDelta        = new Vector2(220f, BAR_HEIGHT + 30f);

        BuildOneBar("Sol Kol",  -70f, out _leftFill,  out _leftImg,  out _leftLine);
        BuildOneBar("Sağ Kol",   70f, out _rightFill, out _rightImg, out _rightLine);
    }

    void BuildOneBar(string label, float x, out RectTransform fillRt, out Image fillImg,
                     out RectTransform lineRt)
    {
        // Arka plan
        var bg = new GameObject(label + "Bg");
        bg.transform.SetParent(_root.transform, false);
        var bgRt = bg.AddComponent<RectTransform>();
        bgRt.anchorMin = bgRt.anchorMax = new Vector2(0.5f, 0f);
        bgRt.pivot            = new Vector2(0.5f, 0f);
        bgRt.anchoredPosition = new Vector2(x, 24f);
        bgRt.sizeDelta        = new Vector2(BAR_WIDTH, BAR_HEIGHT);
        var bgImg = bg.AddComponent<Image>();
        bgImg.color         = C_BG;
        bgImg.raycastTarget = false;

        // Dolum — pivot altta, localScale.y ile dolar (sprite gerektirmez)
        var fill = new GameObject(label + "Fill");
        fill.transform.SetParent(bg.transform, false);
        fillRt           = fill.AddComponent<RectTransform>();
        fillRt.anchorMin = new Vector2(0f, 0f);
        fillRt.anchorMax = new Vector2(1f, 1f);
        fillRt.pivot     = new Vector2(0.5f, 0f);
        fillRt.offsetMin = new Vector2(3f, 3f);
        fillRt.offsetMax = new Vector2(-3f, -3f);
        fillRt.localScale = new Vector3(1f, 0f, 1f);
        fillImg = fill.AddComponent<Image>();
        fillImg.color         = C_LOW;
        fillImg.raycastTarget = false;

        // Hedef çizgisi: konumu = kişisel tetik eşiği (Update'te kaydırılır)
        var line = new GameObject(label + "Hedef");
        line.transform.SetParent(bg.transform, false);
        lineRt = line.AddComponent<RectTransform>();
        lineRt.anchorMin = new Vector2(0f, SessionData.TargetFraction);
        lineRt.anchorMax = new Vector2(1f, SessionData.TargetFraction);
        lineRt.pivot            = new Vector2(0.5f, 0.5f);
        lineRt.anchoredPosition = Vector2.zero;
        lineRt.sizeDelta        = new Vector2(6f, 2f);
        var lineImg = line.AddComponent<Image>();
        lineImg.color         = Color.white;
        lineImg.raycastTarget = false;

        // Etiket
        var txt = new GameObject(label + "Label");
        txt.transform.SetParent(_root.transform, false);
        var txtRt = txt.AddComponent<RectTransform>();
        txtRt.anchorMin = txtRt.anchorMax = new Vector2(0.5f, 0f);
        txtRt.pivot            = new Vector2(0.5f, 0f);
        txtRt.anchoredPosition = new Vector2(x, 2f);
        txtRt.sizeDelta        = new Vector2(80f, 20f);
        var tmp = txt.AddComponent<TextMeshProUGUI>();
        tmp.text      = label;
        tmp.fontSize  = 13f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color     = new Color(1f, 1f, 1f, 0.85f);
    }
}
