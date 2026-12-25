using UnityEngine;
using System.Collections;
using UnityEngine.UI;

public class moveStarsBackground : MonoBehaviour {

    private float starBackgroundSpeed;
    //public Animator player;
    public GameObject pauseText;
    public Button replyB;
    public Button mainMenuB;
    private float speedCap;

    // "Paused" is a randomly picked one of two red-glow variants, re-rolled once per pause rather than every frame it
    // stays visible.
    private Sprite[] pauseGlowSprites;
    private SpriteRenderer pauseRenderer;
    private bool wasShowingPause;

    private Vector2 offset;
    private Material starMaterial;

    // Use this for initialization
    void Start()
    {
        speedCap = 1;
        // Null-safe lookups: a missing object must not abort Start() and take the whole pause menu down with it.
        GameObject replayGo = SceneUtil.FindAny("replayWhenPausedButton");
        GameObject menuGo = SceneUtil.FindAny("mainMenuWhenPausedButton");
        replyB = replayGo != null ? replayGo.GetComponent<Button>() : null;
        mainMenuB = menuGo != null ? menuGo.GetComponent<Button>() : null;
        pauseText = SceneUtil.FindAny("paused");
        pauseRenderer = pauseText != null ? pauseText.GetComponent<SpriteRenderer>() : null;
        pauseGlowSprites = PausedOverlayAnim.Glows();
        // Pop-in and idle glint flipbook for whichever variant is picked.
        if (pauseRenderer != null) PausedOverlayAnim.AddTo(pauseText);
        // Tiny logo-style "PAUSED" caption above it; a child, so it shows,
        // hides and pops with the icon.
        if (pauseRenderer != null) PausedLabel.AttachTo(pauseText);
        PauseSlam.Prewarm();   // the lift's "PAUSED!!" slam, built before it is first needed

        if (replyB != null) replyB.gameObject.SetActive(false);
        if (mainMenuB != null) mainMenuB.gameObject.SetActive(false);

        starBackgroundSpeed = .005f;
        var r = GetComponent<Renderer>();
        starMaterial = r != null ? r.material : null;
    }

    // Update is called once per frame
    void Update()
    {
        // These scene objects are templates for PauseQuickActions. Keeping
        // them hidden avoids duplicate controls and, crucially, leaves the
        // tappable copies above the death popup's blocking panel.
        if (replyB != null) replyB.gameObject.SetActive(false);
        if (mainMenuB != null) mainMenuB.gameObject.SetActive(false);

        if (buttonClicks.playerDied)
        {
            starBackgroundSpeed = .005f;
        }
        // pauses when there is no touch on the touchscreen
        if (TouchInput.IsPressed && !buttonClicks.playerDied)
        {
            showPaused(false);
            moveBackground();
        }
        else if (score.pauseCounter <= 0 && !buttonClicks.playerDied)
        {
            showPaused(false);
            moveBackground();
        }
        else
        {
            showPaused(true);
        }
    }

    // this function moves background in the 'y' direction for illustion of player moving.
    void moveBackground()
    {
        if(moveBackGround.speed >= .04f)
        {
            speedCap = .04f;
        }
        else
        {
            speedCap = moveBackGround.speed;
        }
        // Hidden behind WorldBackdrop in gameS1/tutorial; still cheap to run.
        offset.y = Mathf.Repeat(offset.y + Time.deltaTime * starBackgroundSpeed * (speedCap + 1), 1f);
        if (starMaterial != null) starMaterial.mainTextureOffset = offset;

    }

    // show pause or not
    void PickRandomPauseGlow()
    {
        if (pauseRenderer == null || pauseGlowSprites == null || pauseGlowSprites.Length == 0) return;
        pauseRenderer.sprite = pauseGlowSprites[Random.Range(0, pauseGlowSprites.Length)];
    }

    // Shows or hides the paused glow icon only. Replay/menu are handled entirely in Update(): they are a death-only
    // concern, not a pause-display one.
    void showPaused(bool show)
    {
        if (buttonClicks.playerDied || pauseText == null) return;
        // a drone pick or a chest opening holds the world for free: that is not a pause, so no PAUSED slam or icon
        if (DronePicks.HoldsWorld) show = false;
        // ... a boss's slow motion is not one either (the world still runs)
        if (BossSlowMo.Running) show = false;
        // ... and so does the revive card (ReviveOffer): the world is held for it, not paused
        if (ReviveOffer.HoldsWorld) show = false;

        // Roll a new glow only on the hidden -> shown transition, not every
        // frame the finger stays lifted.
        // The lift: "PAUSED!!" slams in at the ship first and holds the subtle
        // icon back until it has settled into it (PauseSlam). A touch cuts it.
        if (show && !wasShowingPause) { PickRandomPauseGlow(); PauseSlam.OnPaused(pauseText); }
        else if (!show && wasShowingPause) PauseSlam.OnResumed();
        wasShowingPause = show;

        pauseText.gameObject.SetActive(show && !PauseSlam.HoldsIcon);
    }

}
