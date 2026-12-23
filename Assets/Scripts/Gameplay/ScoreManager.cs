using System;
using UnityEngine;

// Skoru ve toplanan/kaçırılan obje sayısını tutan basit merkezi sayaç.
// Collectible ve CollectibleSpawner buraya bildirim yapar; HUD ve rapor okur.
public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance { get; private set; }

    [Tooltip("Her toplanan obje kaç puan değer.")]
    public int pointsPerCollectible = 10;

    public int Score          { get; private set; }
    public int CollectedCount { get; private set; }
    public int MissedCount    { get; private set; }

    // Skor değişince HUD'u güncellemek için
    public event Action<int> OnScoreChanged;

    // Başarı oranı 0..1 (toplanan / toplam çıkan)
    public float SuccessRate
    {
        get
        {
            int total = CollectedCount + MissedCount;
            return total > 0 ? (float)CollectedCount / total : 0f;
        }
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    public void AddCollected()
    {
        CollectedCount++;
        Score += pointsPerCollectible;
        OnScoreChanged?.Invoke(Score);
    }

    public void AddMissed() => MissedCount++;

    public void ResetScore()
    {
        Score = 0;
        CollectedCount = 0;
        MissedCount = 0;
        OnScoreChanged?.Invoke(Score);
    }
}
