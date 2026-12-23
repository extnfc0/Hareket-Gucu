using System;
using System.Collections.Generic;
using UnityEngine;

// 15 toplama kapılı parkuru yönetir.
// Kapıları oyun başında oluşturur; doğru hareketi toplama penceresi içinde doğrular.
// Rehab ilkesi: akış asla durmaz — kaçırılan kapı sessizce geride kalır, ceza yok.
public class CourseManager : MonoBehaviour
{
    public static CourseManager Instance { get; private set; }

    // Bir küre toplandığında tetiklenir (parametre: kapı index 0-based)
    public event Action<int> OnObstacleCleared;
    // Kapı toplanamadan geçildiğinde — geri bildirim YOK, yalnızca iç akış
    public event Action<int> OnObstaclePassed;
    // Parkur bitti (toplanan, toplam)
    public event Action<int, int> OnCourseFinished;

    const float OBSTACLE_SPACING = 16f;
    // Toplama penceresi (mesafe güvenlik ağı — birincil sinyal trigger bölgesi)
    const float WINDOW_AHEAD  = 9f;
    const float WINDOW_BEHIND = 1f;
    // Kapı bu kadar geride kalınca "geçildi" sayılır
    const float PASS_MARGIN   = 1.5f;

    // Karma seans: 15 engel, tüm tipler
    static readonly ObstacleType[] Sequence =
    {
        ObstacleType.RightGate,    // 1
        ObstacleType.Barrier,      // 2
        ObstacleType.LeftGate,     // 3
        ObstacleType.RightHazard,  // 4
        ObstacleType.LeftHazard,   // 5
        ObstacleType.RightGate,    // 6
        ObstacleType.Barrier,      // 7
        ObstacleType.LeftGate,     // 8
        ObstacleType.RightHazard,  // 9
        ObstacleType.LeftHazard,   // 10
        ObstacleType.RightGate,    // 11
        ObstacleType.Barrier,      // 12
        ObstacleType.LeftGate,     // 13
        ObstacleType.RightHazard,  // 14
        ObstacleType.LeftHazard,   // 15
    };

    // Omuz seansı: yalnızca sağa geç, sola geç, zıpla (15 tekrar)
    static readonly ObstacleType[] OmuzSequence =
    {
        ObstacleType.RightGate, ObstacleType.LeftGate, ObstacleType.Barrier,
        ObstacleType.RightGate, ObstacleType.LeftGate, ObstacleType.Barrier,
        ObstacleType.RightGate, ObstacleType.LeftGate, ObstacleType.Barrier,
        ObstacleType.RightGate, ObstacleType.LeftGate, ObstacleType.Barrier,
        ObstacleType.RightGate, ObstacleType.LeftGate, ObstacleType.Barrier,
    };

    // Gövde seansı: yalnızca sağa kaç, sola kaç (15 tekrar)
    static readonly ObstacleType[] GovdeSequence =
    {
        ObstacleType.RightHazard, ObstacleType.LeftHazard, ObstacleType.RightHazard,
        ObstacleType.LeftHazard,  ObstacleType.RightHazard, ObstacleType.LeftHazard,
        ObstacleType.RightHazard, ObstacleType.LeftHazard, ObstacleType.RightHazard,
        ObstacleType.LeftHazard,  ObstacleType.RightHazard, ObstacleType.LeftHazard,
        ObstacleType.RightHazard, ObstacleType.LeftHazard, ObstacleType.RightHazard,
    };

    static ObstacleType[] GetSequenceForType(SessionType tip)
    {
        switch (tip)
        {
            case SessionType.Omuz:  return OmuzSequence;
            case SessionType.Govde: return GovdeSequence;
            default:                return Sequence;
        }
    }

    readonly List<ObstacleController> _obstacles = new List<ObstacleController>();
    int  _currentIndex = 0;
    bool _finished;

    public int CollectedCount { get; private set; }
    public int TotalObstacles => _obstacles.Count;

    PlayerController _player;
    Transform        _playerTf;

    // Lambda referansları — aboneliği kaldırabilmek için saklanır
    Action _onMoveRight, _onMoveLeft, _onJump, _onDodgeRight, _onDodgeLeft;

    void Awake() => Instance = this;

    void Start()
    {
        var p = GameObject.FindWithTag("Player");
        if (p != null)
        {
            _player   = p.GetComponent<PlayerController>();
            _playerTf = p.transform;
        }
        SpawnObstacles();
        SubscribeInput();
    }

    void OnDestroy() => UnsubscribeInput();

    void Update()
    {
        if (_playerTf == null || _finished || _obstacles.Count == 0) return;

        if (_currentIndex < _obstacles.Count)
        {
            // Toplanamadan geçilen kapıyı sessizce ilerlet — ceza yok, mesaj yok
            float dist = DistanceToNextObstacle();
            if (dist < -PASS_MARGIN)
            {
                OnObstaclePassed?.Invoke(_currentIndex);
                _currentIndex++;
            }
        }
        else
        {
            // Tüm kapılar geride — son kapıyı biraz geçince parkur biter
            float lastZ = _obstacles[_obstacles.Count - 1].transform.position.z;
            if (_playerTf.position.z > lastZ + 4f) FinishCourse();
        }
    }

    public float DistanceToNextObstacle()
    {
        if (_currentIndex >= _obstacles.Count || _playerTf == null) return -1f;
        return _obstacles[_currentIndex].transform.position.z - _playerTf.position.z;
    }

    public ObstacleType GetCurrentObstacleType()
    {
        if (_currentIndex >= _obstacles.Count) return ObstacleType.Barrier;
        return _obstacles[_currentIndex].obstacleType;
    }

    public bool HasCurrentObstacle => _currentIndex < _obstacles.Count;
    public bool IsCourseDone       => _finished;

    // İlerleme çubuğu için: oyuncunun parkur üzerindeki konumu (0..1)
    public float CourseProgress01
    {
        get
        {
            if (_obstacles.Count == 0 || _playerTf == null) return 0f;
            float endZ = _obstacles[_obstacles.Count - 1].transform.position.z + 4f;
            return Mathf.Clamp01(_playerTf.position.z / endZ);
        }
    }

    void TryAction(ActionType action)
    {
        if (_finished || _currentIndex >= _obstacles.Count) return;

        var obs = _obstacles[_currentIndex];
        if (obs.GetRequiredAction() != action) return; // yanlış hareket: sessizce yok say
        if (!InCollectWindow(obs))              return; // pencere dışı: ceza yok

        obs.Collect(_playerTf);
        CollectedCount++;
        OnObstacleCleared?.Invoke(_currentIndex);
        _currentIndex++;
    }

    // Birincil sinyal fizik trigger'ı (kapıdaki BoxCollider bölgesi);
    // mesafe kontrolü trigger kaçarsa devreye giren güvenlik ağı
    bool InCollectWindow(ObstacleController obs)
    {
        if (obs.PlayerInZone) return true;
        if (_playerTf == null) return false;
        float dist = obs.transform.position.z - _playerTf.position.z;
        return dist <= WINDOW_AHEAD && dist >= -WINDOW_BEHIND;
    }

    void FinishCourse()
    {
        if (_finished) return;
        _finished = true;
        OnCourseFinished?.Invoke(CollectedCount, _obstacles.Count);
    }

    void SpawnObstacles()
    {
        var dizi      = GetSequenceForType(SessionData.SessionType);
        bool isKarma  = SessionData.SessionType == SessionType.Karma;

        // Karma harici seanslar için önceden inşa edilmiş engelleri gizle
        if (!isKarma)
        {
            var prebuilt = GameObject.Find("ObstacleCourse");
            if (prebuilt != null) prebuilt.SetActive(false);
        }

        // Karma seansı: editor'de hazır ObstacleCourse varsa kullan
        if (isKarma)
        {
            var courseGo = GameObject.Find("ObstacleCourse");
            if (courseGo != null && courseGo.transform.childCount == dizi.Length)
            {
                bool valid = true;
                for (int i = 0; i < courseGo.transform.childCount; i++)
                {
                    var ctrl = courseGo.transform.GetChild(i).GetComponent<ObstacleController>();
                    if (ctrl == null) { valid = false; break; }
                    if (ctrl.transform.childCount == 0) ctrl.BuildVisual();
                    _obstacles.Add(ctrl);
                }
                if (valid && _obstacles.Count == dizi.Length) return;
                _obstacles.Clear();
            }
        }

        // Seans dizisini CourseManager altında oluştur
        for (int i = 0; i < dizi.Length; i++)
        {
            float z  = OBSTACLE_SPACING + i * OBSTACLE_SPACING;
            var   go = new GameObject($"{i + 1:D2}_{TurkishName(dizi[i])}");
            go.transform.parent   = transform;
            go.transform.position = new Vector3(0f, 0f, z);

            var ctrl = go.AddComponent<ObstacleController>();
            ctrl.obstacleType = dizi[i];
            ctrl.BuildVisual();
            _obstacles.Add(ctrl);
        }
    }

    static string TurkishName(ObstacleType t)
    {
        switch (t)
        {
            case ObstacleType.RightGate:   return "SagGecit";
            case ObstacleType.LeftGate:    return "SolGecit";
            case ObstacleType.Barrier:     return "Bariyer";
            case ObstacleType.RightHazard: return "SagEngel";
            case ObstacleType.LeftHazard:  return "SolEngel";
            default:                       return "Engel";
        }
    }

    void SubscribeInput()
    {
        if (InputRouter.Instance == null) return;
        _onMoveRight  = () => TryAction(ActionType.MoveRight);
        _onMoveLeft   = () => TryAction(ActionType.MoveLeft);
        _onJump       = () => TryAction(ActionType.Jump);
        _onDodgeRight = () => TryAction(ActionType.DodgeRight);
        _onDodgeLeft  = () => TryAction(ActionType.DodgeLeft);
        InputRouter.Instance.OnMoveRight  += _onMoveRight;
        InputRouter.Instance.OnMoveLeft   += _onMoveLeft;
        InputRouter.Instance.OnJump       += _onJump;
        InputRouter.Instance.OnDodgeRight += _onDodgeRight;
        InputRouter.Instance.OnDodgeLeft  += _onDodgeLeft;
    }

    void UnsubscribeInput()
    {
        if (InputRouter.Instance == null) return;
        InputRouter.Instance.OnMoveRight  -= _onMoveRight;
        InputRouter.Instance.OnMoveLeft   -= _onMoveLeft;
        InputRouter.Instance.OnJump       -= _onJump;
        InputRouter.Instance.OnDodgeRight -= _onDodgeRight;
        InputRouter.Instance.OnDodgeLeft  -= _onDodgeLeft;
    }
}
