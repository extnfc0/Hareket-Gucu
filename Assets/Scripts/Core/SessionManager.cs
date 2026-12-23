using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// [ESKİ SAHNE — Oyun.unity] Aktif akış OyunRealtime + RunnerSessionManager kullanır.
// Seans durumunu yönetir: geri sayım, toplama sayımı, tamamlama.
// Seans, sabit tekrar hedefiyle değil parkurun sonuna ulaşınca biter —
// kaçırılan kapı seansı uzatmaz, ceza üretmez (rehab: cezasız akış).
public class SessionManager : MonoBehaviour
{
    public static SessionManager Instance { get; private set; }

    public enum State { Idle, Countdown, Active, Complete }
    public State CurrentState { get; private set; } = State.Idle;

    // Toplanan küre sayısı (pozitif sayaç — "kaçırılan" hiçbir yerde gösterilmez)
    public int TotalReps { get; private set; } = 0;

    public event Action<int> OnRepCompleted;      // kaçıncı küre toplandı
    public event Action      OnMilestoneReached;  // parkurun yarısı geçildi
    public event Action      OnSessionComplete;
    public event Action<int> OnCountdownTick;     // 3,2,1 → 0 = "Başla!"

    float _startTime;
    int   _resolvedObstacles; // toplanan + geçilen — yarı yol tespiti için

    void Awake() => Instance = this;

    void Start()
    {
        if (CourseManager.Instance != null)
        {
            CourseManager.Instance.OnObstacleCleared += HandleObstacleCleared;
            CourseManager.Instance.OnObstaclePassed  += HandleObstaclePassed;
            CourseManager.Instance.OnCourseFinished  += HandleCourseFinished;
        }
        StartCoroutine(RunCountdown());
    }

    void OnDestroy()
    {
        if (CourseManager.Instance != null)
        {
            CourseManager.Instance.OnObstacleCleared -= HandleObstacleCleared;
            CourseManager.Instance.OnObstaclePassed  -= HandleObstaclePassed;
            CourseManager.Instance.OnCourseFinished  -= HandleCourseFinished;
        }
    }

    IEnumerator RunCountdown()
    {
        CurrentState = State.Countdown;
        SetPlayerActive(false);

        for (int i = 3; i >= 1; i--)
        {
            OnCountdownTick?.Invoke(i);
            yield return new WaitForSeconds(1f);
        }
        OnCountdownTick?.Invoke(0); // "Başla!"
        yield return new WaitForSeconds(0.8f);

        _startTime   = Time.time;
        CurrentState = State.Active;
        SetPlayerActive(true);
    }

    void HandleObstacleCleared(int _)
    {
        if (CurrentState != State.Active) return;
        TotalReps++;
        OnRepCompleted?.Invoke(TotalReps);
        TrackHalfway();
    }

    void HandleObstaclePassed(int _)
    {
        if (CurrentState != State.Active) return;
        TrackHalfway();
    }

    // Yarı yol mesajı parkur konumuna bağlı — toplanan sayısına değil.
    // Böylece kaçıran oyuncu da cesaretlendirilir.
    void TrackHalfway()
    {
        _resolvedObstacles++;
        int total = CourseManager.Instance != null ? CourseManager.Instance.TotalObstacles : 0;
        if (total > 0 && _resolvedObstacles == total / 2)
            OnMilestoneReached?.Invoke();
    }

    void HandleCourseFinished(int collected, int total)
    {
        if (CurrentState != State.Active) return;
        StartCoroutine(CompleteSession(collected, total));
    }

    IEnumerator CompleteSession(int collected, int total)
    {
        CurrentState = State.Complete;
        SetPlayerActive(false);

        // Veriyi SeansTamamlandi sahnesine aktar
        SessionData.CompletedReps   = collected;
        SessionData.TargetReps      = total;
        SessionData.DurationSeconds = Time.time - _startTime;

        // Zafer animasyonu
        var player = GameObject.FindWithTag("Player")?.GetComponent<PlayerController>();
        player?.PlayVictory();

        OnSessionComplete?.Invoke();
        yield return new WaitForSeconds(2.5f);
        SceneManager.LoadScene("SeansTamamlandi");
    }

    void SetPlayerActive(bool active)
    {
        var player = GameObject.FindWithTag("Player")?.GetComponent<PlayerController>();
        if (player != null) player.SessionActive = active;
    }
}
