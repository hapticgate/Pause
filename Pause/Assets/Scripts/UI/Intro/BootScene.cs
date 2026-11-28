using UnityEngine;
using UnityEngine.SceneManagement;

// The build's first scene (bootS0): an empty black frame that arms the home
// intro and loads the home screen. It exists so the home screen is always a
// LOADED scene: every sceneLoaded listener that dresses it (MenuBackdrop,
// MenuStyler, MenuMusic, TitleScreenTraffic, the intro itself) registers after
// the first scene is already up and would never hear about a home screen that
// was the first scene.
public class BootScene : MonoBehaviour
{
    // Scene change, replaceable so tests can count loads without leaving the scene.
    public static System.Action<string> LoadScene = name => SceneManager.LoadScene(name);

    public int LoadCount { get; private set; }

    void Awake()
    {
        if (!Application.isPlaying) return;
        FrameRateBootstrap.Apply();
        IntroLaunch.Arm();
    }

    void Start() { Go(); }

    public void Go()
    {
        if (LoadCount > 0) return;
        LoadCount++;
        Time.timeScale = 1f;
        LoadScene(IntroLaunch.HomeScene);
    }
}
