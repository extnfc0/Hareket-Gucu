using System;
using UnityEngine;

// [ESKİ SAHNE — Oyun.unity] Aktif oyunda girdiyi ExerciseInputInterpreter yorumlar.
// Tüm girdi olaylarını yönlendiren merkezi sistem.
// Klavye (KeyboardInputSource) veya ileride eklenecek webcam kaynağından beslenir.
// PlayerController yalnızca bu sınıfı dinler — doğrudan klavye okumaz.
public class InputRouter : MonoBehaviour
{
    public static InputRouter Instance { get; private set; }

    public event Action OnMoveRight;
    public event Action OnMoveLeft;
    public event Action OnJump;
    public event Action OnDodgeRight;
    public event Action OnDodgeLeft;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    public void TriggerMoveRight()  => OnMoveRight?.Invoke();
    public void TriggerMoveLeft()   => OnMoveLeft?.Invoke();
    public void TriggerJump()       => OnJump?.Invoke();
    public void TriggerDodgeRight() => OnDodgeRight?.Invoke();
    public void TriggerDodgeLeft()  => OnDodgeLeft?.Invoke();
}
