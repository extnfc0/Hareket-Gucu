using UnityEngine;

// Klavye girişini okur ve InputRouter'a iletir.
// İleride webcam kaynağı da aynı InputRouter'ı besleyecek.
public class KeyboardInputSource : MonoBehaviour
{
    void Update()
    {
        if (InputRouter.Instance == null) return;

        // D veya Sağ Ok → Sağ Kolu Yana Kaldırma → Sağa Geç
        if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow))
            InputRouter.Instance.TriggerMoveRight();

        // A veya Sol Ok → Sol Kolu Yana Kaldırma → Sola Geç
        if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow))
            InputRouter.Instance.TriggerMoveLeft();

        // Boşluk / W / Yukarı Ok → İki Kolu Yukarı Kaldırma → Zıpla
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
            InputRouter.Instance.TriggerJump();

        // E → Gövdeyi Sağa Eğme → Sağa Kaç
        if (Input.GetKeyDown(KeyCode.E))
            InputRouter.Instance.TriggerDodgeRight();

        // Q → Gövdeyi Sola Eğme → Sola Kaç
        if (Input.GetKeyDown(KeyCode.Q))
            InputRouter.Instance.TriggerDodgeLeft();
    }
}
