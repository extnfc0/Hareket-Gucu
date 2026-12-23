#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Editör konforu: hangi sahne açık olursa olsun Play'e basınca her zaman AnaMenu'den başlatır.
// Demo sırasında "OyunRealtime açıkken Play'e basınca ana menü gelmiyor" sorununu kökten çözer.
// "RehabRunner" menüsünden açılıp kapatılabilir; tercih EditorPrefs ile kalıcıdır.
// (Bir sahneyi doğrudan test etmek istersen menüden kapat.)
[InitializeOnLoad]
public static class PlayFromMenu
{
    const string PrefKey   = "RR_PlayFromMenu";
    const string MenuPath  = "RehabRunner/Play Her Zaman AnaMenu'den";
    const string ScenePath = "Assets/Scenes/AnaMenu.unity";

    static PlayFromMenu()
    {
        // Domain reload sonrası playModeStartScene sıfırlanır → her yüklemede yeniden uygula.
        EditorApplication.delayCall += Apply;
    }

    static bool Enabled
    {
        get => EditorPrefs.GetBool(PrefKey, true);
        set => EditorPrefs.SetBool(PrefKey, value);
    }

    static void Apply()
    {
        EditorSceneManager.playModeStartScene = Enabled
            ? AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)
            : null;
    }

    [MenuItem(MenuPath)]
    static void Toggle()
    {
        Enabled = !Enabled;
        Apply();
    }

    [MenuItem(MenuPath, true)]
    static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return true;
    }
}
#endif
