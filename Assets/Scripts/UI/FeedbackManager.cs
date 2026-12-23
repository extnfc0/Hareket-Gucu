using System.Collections;
using TMPro;
using UnityEngine;

// Pozitif geri bildirim mesajlarını yönetir.
// Negatif hiçbir mesaj göstermez.
public class FeedbackManager : MonoBehaviour
{
    static readonly string[] Messages =
        { "Harika!", "Süper!", "Bravo!", "Çok iyi!", "Mükemmel!" };

    int _msgIdx = 0;

    TextMeshProUGUI _feedbackTmp;
    TextMeshProUGUI _milestoneTmp;

    void Start()
    {
        _feedbackTmp  = Find("FeedbackText");
        _milestoneTmp = Find("MilestoneText");

        if (SessionManager.Instance != null)
        {
            SessionManager.Instance.OnRepCompleted     += ShowFeedback;
            SessionManager.Instance.OnMilestoneReached += ShowMilestone;
        }

        Hide(_feedbackTmp);
        Hide(_milestoneTmp);
    }

    void OnDestroy()
    {
        if (SessionManager.Instance != null)
        {
            SessionManager.Instance.OnRepCompleted     -= ShowFeedback;
            SessionManager.Instance.OnMilestoneReached -= ShowMilestone;
        }
    }

    void ShowFeedback(int _)
    {
        if (_feedbackTmp == null) return;
        _feedbackTmp.text = Messages[_msgIdx++ % Messages.Length];
        StopCoroutine("FeedFade");
        StartCoroutine(FadeOut(_feedbackTmp, 0.75f, 0.4f));
    }

    void ShowMilestone()
    {
        if (_milestoneTmp == null) return;
        _milestoneTmp.text = "Harika gidiyorsun! Yarı yoldasın!";
        StopCoroutine("MileFade");
        StartCoroutine(FadeOut(_milestoneTmp, 2.5f, 0.8f));
    }

    IEnumerator FadeOut(TextMeshProUGUI tmp, float hold, float fadeDur)
    {
        tmp.gameObject.SetActive(true);
        tmp.alpha = 1f;
        yield return new WaitForSeconds(hold);
        float t = 0f;
        while (t < fadeDur)
        {
            t += Time.deltaTime;
            tmp.alpha = 1f - t / fadeDur;
            yield return null;
        }
        tmp.gameObject.SetActive(false);
    }

    static TextMeshProUGUI Find(string name) =>
        GameObject.Find(name)?.GetComponent<TextMeshProUGUI>();

    static void Hide(TextMeshProUGUI t)
    {
        if (t != null) t.gameObject.SetActive(false);
    }
}
