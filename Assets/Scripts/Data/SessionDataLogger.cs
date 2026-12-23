using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Seans boyunca veriyi belirli aralıklarla (her frame DEĞİL) örnekler ve
// seans sonunda JSON olarak diske kaydeder. Ayrıca rapor için ortalamaları tutar.
public class SessionDataLogger : MonoBehaviour
{
    [Header("Örnekleme")]
    [Tooltip("Veri kaç saniyede bir kaydedilsin (örn. 0.2 = saniyede 5 kez).")]
    public float sampleInterval = 0.2f;

    [Header("Referanslar")]
    public RealtimeRunnerController runner;
    public ExerciseInputInterpreter interpreter;

    // --- Diske yazılacak veri yapıları ---
    [Serializable]
    public class SampleRow
    {
        public float  timestamp;
        public string exerciseMode;
        public float  bodyLeanNormalized;
        public float  rightArmRaiseNormalized;
        public float  leftArmRaiseNormalized;
        public float  horizontalInput;
        public float  playerX;
        public int    score;
        public int    collectedCount;
        public int    missedCount;
        public float  poseConfidence;
    }

    [Serializable]
    public class SessionLog
    {
        public string sessionId;
        public string dateTime;       // okunabilir tarih-saat
        public string selectedMode;   // "Gövde Denge" / "Omuz/Kol" / "Karma"
        public string inputSource;    // "Webcam" / "Klavye (Mock)"
        public string exerciseMode;   // ham enum adı (BodyLean/ShoulderArms/Mixed)
        public float  durationSeconds;
        public int    finalScore;
        public int    collected;
        public int    missed;
        public float  successRate;    // % (0-100)
        public List<SampleRow> samples = new List<SampleRow>();
    }

    SessionLog _log;
    Coroutine  _co;
    float      _startTime;

    // Rapor ortalamaları için toplamlar
    int   _count;
    float _sumLean, _sumRight, _sumLeft;

    public float  AvgLean       => _count > 0 ? _sumLean  / _count : 0f;
    public float  AvgRight      => _count > 0 ? _sumRight / _count : 0f;
    public float  AvgLeft       => _count > 0 ? _sumLeft  / _count : 0f;
    public string LastSavedPath { get; private set; }

    public void StartLogging()
    {
        _log = new SessionLog
        {
            sessionId    = DateTime.Now.ToString("yyyyMMdd_HHmmss"),
            exerciseMode = interpreter != null ? interpreter.mode.ToString() : "Bilinmiyor"
        };
        _startTime = Time.time;
        _count = 0; _sumLean = _sumRight = _sumLeft = 0f;
        _co = StartCoroutine(SampleLoop());
    }

    IEnumerator SampleLoop()
    {
        var wait = new WaitForSeconds(sampleInterval);
        while (true)
        {
            RecordSample();
            yield return wait;
        }
    }

    void RecordSample()
    {
        if (runner == null) return;

        PoseFrameData f = runner.LastFrame;
        var sm = ScoreManager.Instance;

        _log.samples.Add(new SampleRow
        {
            timestamp               = Time.time - _startTime,
            exerciseMode            = _log.exerciseMode,
            bodyLeanNormalized      = f.bodyLeanNormalized,
            rightArmRaiseNormalized = f.rightArmRaiseNormalized,
            leftArmRaiseNormalized  = f.leftArmRaiseNormalized,
            horizontalInput         = runner.HorizontalInput,
            playerX                 = runner.PlayerX,
            score                   = sm != null ? sm.Score : 0,
            collectedCount          = sm != null ? sm.CollectedCount : 0,
            missedCount             = sm != null ? sm.MissedCount : 0,
            poseConfidence          = f.poseConfidence
        });

        _count++;
        _sumLean  += Mathf.Abs(f.bodyLeanNormalized);
        _sumRight += f.rightArmRaiseNormalized;
        _sumLeft  += f.leftArmRaiseNormalized;
    }

    // Örneklemeyi durdurur ve JSON dosyasını yazar. Kaydedilen dosya yolunu döndürür.
    public string StopAndSave()
    {
        if (_co != null) { StopCoroutine(_co); _co = null; }
        if (_log == null) return null;

        var sm = ScoreManager.Instance;
        _log.durationSeconds = Time.time - _startTime;
        _log.finalScore = sm != null ? sm.Score : 0;
        _log.collected  = sm != null ? sm.CollectedCount : 0;
        _log.missed     = sm != null ? sm.MissedCount : 0;

        // Mod + kaynak + başarı oranı (sıfıra bölme korumalı)
        _log.dateTime     = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        _log.selectedMode = SessionData.ControlModeName();
        _log.inputSource  = (runner != null && runner.UsingProvider) ? "Webcam" : "Klavye (Mock)";
        int total = _log.collected + _log.missed;
        _log.successRate = total > 0 ? 100f * _log.collected / total : 0f;

        try
        {
            string json = JsonUtility.ToJson(_log, true);
            string path = Path.Combine(Application.persistentDataPath, $"session_{_log.sessionId}.json");
            File.WriteAllText(path, json);
            LastSavedPath = path;
            Debug.Log($"[SessionDataLogger] Seans kaydedildi: {path}");
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[SessionDataLogger] Kayıt hatası: {ex.Message}");
        }
        return LastSavedPath;
    }
}
