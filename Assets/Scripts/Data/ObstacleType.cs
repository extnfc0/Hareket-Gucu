// Engel türleri ve aksiyon türleri
public enum ObstacleType
{
    RightGate,    // Sağ Geçit  — D ile sağa geç
    LeftGate,     // Sol Geçit  — A ile sola geç
    Barrier,      // Bariyer    — Boşluk ile zıpla
    RightHazard,  // Sağ Engel  — E ile sağa kaç
    LeftHazard    // Sol Engel  — Q ile sola kaç
}

public enum ActionType
{
    None,
    MoveRight,
    MoveLeft,
    Jump,
    DodgeRight,
    DodgeLeft
}
