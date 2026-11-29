using UnityEngine;
using System.Collections;
public class leaderboard : MonoBehaviour {

	// Use this for 

	// The Options screen's CREDITS button (it took the old LeaderBoard
	// button's slot; the leaderboard moved to the home screen). The home
	// music plays on through (MenuMusic) and Back returns to Options.
	public const string CreditsScene = "creditsS7";
	public static System.Action<string> LoadScene = name => MenuNav.Load(name);
	public void credits () {
        LoadScene(CreditsScene);
	}
    // Options > Tutorial: the cold open plays again (the home screen's TAP TO START, then THE FIRST PAUSE, then a
    // real run), and every first-time hint fires again. Progress is untouched: the tutorial flag stays set.
    public void playTut()
    {
        ReplayTutorial();
    }

    public static void ReplayTutorial()
    {
        FirstTimeHints.ResetAll();
        ColdOpen.Launch();
    }
	
}
