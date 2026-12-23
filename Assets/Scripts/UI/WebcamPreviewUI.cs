using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Webcam görüntüsünü HUD'da gösterir.
// WebcamInputSource'u otomatik bulur ve WebCamTexture'ı RawImage'a bağlar.
public class WebcamPreviewUI : MonoBehaviour
{
    [SerializeField] RawImage        feedImage;
    [SerializeField] TextMeshProUGUI statusLabel;

    WebcamInputSource _src;
    bool              _textureSet;

    void Start()
    {
        // Bölge kaplamasını bu panele ekle (henüz eklenmemişse)
        if (GetComponent<WebcamZoneOverlay>() == null)
            gameObject.AddComponent<WebcamZoneOverlay>();

        _src = Object.FindAnyObjectByType<WebcamInputSource>();
        UpdateLabel();
    }

    void Update()
    {
        if (_src == null) return;

        // WebCamTexture'ı bir kez RawImage'a bağla
        if (!_textureSet && _src.WebcamTexture != null && feedImage != null)
        {
            feedImage.texture = _src.WebcamTexture;

            // Dikey çevirme: bazı kameralar ters gelir
            if (_src.WebcamTexture.videoVerticallyMirrored)
            {
                var r    = feedImage.uvRect;
                r.y      = 1f;
                r.height = -1f;
                feedImage.uvRect = r;
            }

            // Yatay ayna: kullanıcı kendisini ayna gibi görür
            feedImage.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            _textureSet = true;
        }

        UpdateLabel();
    }

    void UpdateLabel()
    {
        if (statusLabel == null) return;

        if (_src == null)
            { statusLabel.text = "Kamera yok";              return; }
        if (!_src.IsWebcamReady)
            { statusLabel.text = "Kamera bağlanıyor...";    return; }
        if (!_src.IsCalibrated)
            { statusLabel.text = "Kalibre ediliyor...";     return; }

        statusLabel.text = "Kamera Görünümü";
    }
}
