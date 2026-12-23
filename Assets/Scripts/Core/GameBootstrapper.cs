using UnityEngine;
using UnityEngine.SceneManagement;

// Oyun sahnesinin doğrudan başlatılmasını önler.
// Editor'de Oyun sahnesi açıkken Play basılırsa AnaMenu'ye yönlendirir.
// Normal akış: AnaMenuUI, SessionData.StartedFromMenu = true yaparak buraya gelir.
public class GameBootstrapper : MonoBehaviour
{
    void Awake()
    {
        if (!SessionData.StartedFromMenu)
        {
            Debug.Log("[Bootstrapper] AnaMenu yükleniyor");
            SceneManager.LoadScene("AnaMenu");
        }
    }
}
