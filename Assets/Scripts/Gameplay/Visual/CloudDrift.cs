using UnityEngine;

// Bulutu çok yavaş yatay (X) sürükler ve sınıra gelince başa sarar — dekoratif.
// Performans dostu: sadece transform günceller. Gameplay'i etkilemez.
public class CloudDrift : MonoBehaviour
{
    [Tooltip("Yatay sürüklenme hızı (birim/sn). Çok yavaş tutulmalı.")]
    public float speed = 0.4f;
    [Tooltip("Bu X'i geçince başa (minX) sarılır.")]
    public float maxX = 26f;
    public float minX = -26f;

    void Update()
    {
        var p = transform.position;
        p.x += speed * Time.deltaTime;
        if (p.x > maxX) p.x = minX;
        transform.position = p;
    }
}
