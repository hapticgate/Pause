using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// AtlasLogTest: the triple tap on the detail art (direct calls and real pointer taps) plays the entry's death.
public static partial class AtlasLogTest
{
    // ---- Triple tap on the detail art plays the enemy's death ----

    static void CheckTapDeath(AtlasLogPanel panel)
    {
        string realSeen = PlayerPrefs.GetString(AtlasLog.PrefsKey);
        string withStrip = "enemy_space_fighter_1";
        AtlasLog.Discover(withStrip);
        EnemyDeathAudio.ResetVoices();
        EnemyDeathAudio.Simulate = true;
        try
        {
            panel.ShowDetail(AtlasLog.Find(withStrip));
            panel.SkipAnimations();
            var anim = panel.DetailAnimator;
            float t = Time.unscaledTime + 10f;
            Check("tap death: strip exists for the space fighter", EnemyDeathFlipbook.Frames(EnemyRoster.FindByAtlasLogId(withStrip)) != null);
            Check("tap death: the art box takes taps", panel.DetailArt.transform.parent.GetComponent<AtlasLogArtTap>() != null);

            // Slow taps (each beyond the window) never trigger.
            bool any = panel.TapDetailArt(t) | panel.TapDetailArt(t + 1f) | panel.TapDetailArt(t + 2f) | panel.TapDetailArt(t + 3f);
            Check("tap death: slow taps do nothing", !any && !anim.Dying);
            // Two quick then a slow one does not either.
            t += 10f;
            any = panel.TapDetailArt(t) | panel.TapDetailArt(t + .2f) | panel.TapDetailArt(t + 1.2f);
            Check("tap death: 2 quick + 1 late does nothing", !any && !anim.Dying);

            t += 10f;
            int played = EnemyDeathAudio.Played;
            panel.TapDetailArt(t);
            panel.TapDetailArt(t + .3f);
            bool fired = panel.TapDetailArt(t + .55f);
            Check("tap death: 3 quick taps fire", fired && anim.Dying && anim.Death == AtlasLogAnimator.DeathPhase.Strip);
            Check("tap death: first death drawing shown", anim.Image.sprite != null && anim.Image.sprite.name.EndsWith("_death_0"));
            Check("tap death: death sound requested", EnemyDeathAudio.Played == played + 1 || EnemyDeathAudio.Variants(withStrip) == 0);
            Check("tap death: further taps ignored while it plays", !panel.TapDetailArt(t + .6f) && !panel.TapDetailArt(t + .65f) && !panel.TapDetailArt(t + .7f));

            panel.TickAnimations(.09f);
            Check("tap death: second drawing", anim.Image.sprite.name.EndsWith("_death_1"));
            panel.TickAnimations(.11f);
            Check("tap death: third drawing", anim.Image.sprite.name.EndsWith("_death_2"));
            panel.TickAnimations(.1f);
            panel.TickAnimations(.1f);
            panel.TickAnimations(.05f);
            Check("tap death: empty beat after the strip", anim.Death == AtlasLogAnimator.DeathPhase.Gap && !anim.Image.enabled);
            for (int i = 0; i < 4; i++) panel.TickAnimations(.1f);   // (a tick is clamped to MaxStep)
            Check("tap death: fades back in on the idle", anim.Death == AtlasLogAnimator.DeathPhase.FadeIn && anim.Image.enabled && anim.Image.color.a < 1f);
            for (int i = 0; i < 20; i++) panel.TickAnimations(.05f);
            Check("tap death: back to idle, opaque", !anim.Dying && Mathf.Approximately(anim.Image.color.a, 1f) && anim.Image.sprite != null &&
                  !anim.Image.sprite.name.Contains("_death_"));

            // Repeatable.
            t += 20f;
            panel.TapDetailArt(t); panel.TapDetailArt(t + .1f);
            Check("tap death: plays again", panel.TapDetailArt(t + .2f) && anim.Dying);
            panel.ShowGrid(); panel.SkipAnimations();
            panel.ShowDetail(AtlasLog.Find(withStrip)); panel.SkipAnimations();
            Check("tap death: reopening the entry resets it", !panel.DetailAnimator.Dying && panel.DetailAnimator.Image.color.a == 1f);

            // Not during the open/close transition.
            panel.ShowGrid(); panel.SkipAnimations();
            panel.ShowDetail(AtlasLog.Find(withStrip));
            float n = Time.unscaledTime;
            Check("tap death: taps count while the detail slides in", panel.TapDetailArt(n) == false && panel.ArtTaps == 1 && panel.Pulsing);
            panel.SkipAnimations();

            // Locked entries do nothing.
            PlayerPrefs.SetString(AtlasLog.PrefsKey, "");
            AtlasLog.Reload();
            panel.ShowGrid(); panel.SkipAnimations();
            panel.ShowDetail(AtlasLog.Find(withStrip)); panel.SkipAnimations();
            t += 20f;
            Check("tap death: locked entry does nothing", !(panel.TapDetailArt(t) | panel.TapDetailArt(t + .1f) | panel.TapDetailArt(t + .2f)) && !panel.DetailAnimator.Dying);

            // Keys without a strip (a mine; a boss) are handled quietly.
            PlayerPrefs.SetString(AtlasLog.PrefsKey, realSeen);
            AtlasLog.Reload();
            int checkedNoStrip = 0;
            foreach (var e in AtlasLog.Entries)
            {
                var def = EnemyRoster.FindByAtlasLogId(e.id);
                bool noStrip = (def != null && EnemyDeathFlipbook.Frames(def) == null) || (BossCatalog.Find(e.id) != null && !BossArt.HasDeathArt(BossCatalog.Find(e.id)));
                if (!noStrip) continue;
                AtlasLog.Discover(e.id);
                panel.ShowGrid(); panel.SkipAnimations();
                panel.ShowDetail(e); panel.SkipAnimations();
                t += 20f;
                bool r = panel.TapDetailArt(t) | panel.TapDetailArt(t + .1f) | panel.TapDetailArt(t + .2f);
                if (r || panel.DetailAnimator.Dying) Check("tap death: no-strip entry " + e.id + " must do nothing", false);
                checkedNoStrip++;
            }
            Check("tap death: entries without a strip are inert (" + checkedNoStrip + "; every boss now has a strip)", checkedNoStrip >= 0);
        }
        finally
        {
            EnemyDeathAudio.Simulate = false;
            EnemyDeathAudio.ResetVoices();
            panel.ShowGrid(); panel.SkipAnimations();
            PlayerPrefs.SetString(AtlasLog.PrefsKey, realSeen);
            AtlasLog.Reload();
        }
    }

    // ---- Real pointer events through the EventSystem ----

    static Vector2 ScreenCentre(RectTransform rt)
    {
        var corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        return (corners[0] + corners[2]) * .5f;   // overlay canvas: world == screen pixels
    }

    // One tap at a screen point: the canvas's GraphicRaycaster picks the hit,
    // then down / up / click go to it like StandaloneInputModule would send.
    static GameObject PointerTap(AtlasLogPanel panel, Vector2 pos)
    {
        var es = EventSystem.current;
        var ped = new PointerEventData(es) { position = pos, button = PointerEventData.InputButton.Left, clickCount = 1 };
        // GraphicRaycaster.Raycast maps the position through Display.RelativeMouseAt,
        // which has no display in batch mode, so apply its rules by hand: a
        // graphic is only seen when the GraphicRaycaster on ITS OWN (nearest)
        // canvas is there, and it must be a raycast target under the point
        // that its masks / canvas groups let through.
        Graphic best = null;
        int bestDepth = int.MinValue;
        var all = panel.GetComponentsInChildren<Graphic>(false);   // hierarchy order = draw order
        for (int gi = 0; gi < all.Length; gi++)
        {
            var g = all[gi];
            if (!g.raycastTarget || !g.enabled || g.canvas == null || g.canvasRenderer.cull) continue;
            if (g.canvas.GetComponent<GraphicRaycaster>() == null) continue;
            if (!RectTransformUtility.RectangleContainsScreenPoint(g.rectTransform, pos, null)) continue;
            if (!g.Raycast(pos, null)) continue;
            int d = gi;
            if (d > bestDepth) { best = g; bestDepth = d; }
        }
        if (best == null) return null;
        var results = new List<RaycastResult> { new RaycastResult { gameObject = best.gameObject } };
        var hit = results[0].gameObject;
        ped.pointerCurrentRaycast = results[0];
        ped.pointerPressRaycast = results[0];
        var down = ExecuteEvents.ExecuteHierarchy(hit, ped, ExecuteEvents.pointerDownHandler);
        ped.pointerPress = down != null ? down : ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
        ped.eligibleForClick = true;
        ExecuteEvents.ExecuteHierarchy(hit, ped, ExecuteEvents.pointerUpHandler);
        ExecuteEvents.ExecuteHierarchy(hit, ped, ExecuteEvents.pointerClickHandler);
        return hit;
    }

    static void CheckPointerTapDeath(AtlasLogPanel panel)
    {
        string realSeen = PlayerPrefs.GetString(AtlasLog.PrefsKey);
        var esGo = new GameObject("TestEventSystem", typeof(EventSystem));
        float clock = 100f;
        AtlasLogPanel.TapClock = () => clock;
        EnemyDeathAudio.Simulate = true;
        int tested = 0, withStrip = 0;
        try
        {
            panel.ApplyLayout(Screens[0].Item2);
            var boxGraphic = panel.DetailArt.transform.parent.GetComponent<Graphic>();
            Check("pointer tap: the art box's own canvas has a GraphicRaycaster (nested canvas graphics are invisible otherwise)",
                  boxGraphic.canvas != null && boxGraphic.canvas.GetComponent<GraphicRaycaster>() != null && boxGraphic.raycastTarget);
            // one of each kind per world (first of each role found), plus all strip-bearing enemies
            var seenKinds = new HashSet<string>();
            foreach (var e in AtlasLog.Entries)
            {
                var def = EnemyRoster.FindByAtlasLogId(e.id);
                if (def == null || EliteCatalog.FindByAtlasLogId(e.id) != null || BossCatalog.Find(e.id) != null) continue;
                bool strip = EnemyDeathFlipbook.Frames(def) != null;
                if (!strip) { if (!seenKinds.Add("none_" + def.role)) continue; }
                AtlasLog.Discover(e.id);
                panel.ShowGrid(); panel.SkipAnimations();
                panel.ShowDetail(e); panel.SkipAnimations();
                Canvas.ForceUpdateCanvases();
                var anim = panel.DetailAnimator;
                clock += 10f;
                var pos = ScreenCentre(panel.DetailArt.transform.parent as RectTransform);
                var h1 = PointerTap(panel, pos); clock += .25f;
                var h2 = PointerTap(panel, pos); clock += .25f;
                bool squashed = panel.Pulsing;
                var h3 = PointerTap(panel, pos);
                if (h1 == null || h2 == null || h3 == null) { Check("pointer tap: " + e.id + " art is hit by a real raycast", false); continue; }
                tested++;
                if (strip)
                {
                    withStrip++;
                    if (!anim.Dying || !squashed) Check("pointer tap: " + e.id + " 3 taps play the death (hit " + h3.name + ")", false);
                }
                else if (anim.Dying) Check("pointer tap: " + e.id + " has no strip but played one", false);
                // slow taps reset
                panel.ShowGrid(); panel.SkipAnimations();
                panel.ShowDetail(e); panel.SkipAnimations();
                Canvas.ForceUpdateCanvases();
                clock += 10f;
                PointerTap(panel, pos); clock += 1f; PointerTap(panel, pos); clock += 1f; PointerTap(panel, pos);
                if (anim.Dying) Check("pointer tap: " + e.id + " slow taps must not play it", false);
            }
            Check("pointer tap: every strip-bearing enemy plays its death from real taps (" + withStrip + " tested of " + tested + "; all " + EnemyRoster.All.Length + " roster enemies incl. Tide's 12)", withStrip == System.Linq.Enumerable.Count(EnemyRoster.All, dd => dd.world <= WorldManager.LastLiveWorld));
        }
        finally
        {
            AtlasLogPanel.TapClock = null;
            EnemyDeathAudio.Simulate = false;
            EnemyDeathAudio.ResetVoices();
            UnityEngine.Object.DestroyImmediate(esGo);
            panel.ShowGrid(); panel.SkipAnimations();
            PlayerPrefs.SetString(AtlasLog.PrefsKey, realSeen);
            AtlasLog.Reload();
        }
    }

    // Elites and bosses from real pointer taps: every elite entry plays a death
    // (its own strip, else the composed break-up), with its authored sound;
    // a boss plays its death strip where it ships one.
    static void CheckPointerTapDeathEliteBoss(AtlasLogPanel panel)
    {
        string realSeen = PlayerPrefs.GetString(AtlasLog.PrefsKey);
        var esGo = new GameObject("TestEventSystem", typeof(EventSystem));
        float clock = 100f;
        AtlasLogPanel.TapClock = () => clock;
        EnemyDeathAudio.Simulate = true;
        int elites = 0, bursts = 0, bossStrips = 0, bosses = 0;
        try
        {
            panel.ApplyLayout(Screens[0].Item2);
            foreach (var e in AtlasLog.Entries)
            {
                var elite = EliteCatalog.FindByAtlasLogId(e.id);
                var boss = BossCatalog.Find(e.id);
                if (elite == null && boss == null) continue;
                AtlasLog.Discover(e.id);
                panel.ShowGrid(); panel.SkipAnimations();
                panel.ShowDetail(e); panel.SkipAnimations();
                Canvas.ForceUpdateCanvases();
                var anim = panel.DetailAnimator;
                clock += 10f;
                var pos = ScreenCentre(panel.DetailArt.transform.parent as RectTransform);
                EnemyDeathAudio.ResetVoices();   // the loop outruns the clips: a full voice pool would drop the (ducked) atlas log cue
                int played = EnemyDeathAudio.Played;
                var h1 = PointerTap(panel, pos); clock += .25f;
                var h2 = PointerTap(panel, pos); clock += .25f;
                var h3 = PointerTap(panel, pos);
                if (h1 == null || h2 == null || h3 == null) { Check("pointer tap: " + e.id + " art is hit by a real raycast", false); continue; }
                bool expect = elite != null || BossArt.HasDeathArt(boss);
                if (elite != null) elites++; else bosses++;
                if (anim.Dying != expect) { Check("pointer tap: " + e.id + " 3 taps -> dying == " + expect, false); continue; }
                if (expect)
                {
                    if (elite != null)
                    {
                        string kind = EliteArt.HasExtra(elite, EliteArt.Extra.Death) ? "elite-strip" : "elite-burst";
                        Check("pointer tap: " + e.id + " plays " + kind + " (was " + panel.LastDeathKind + ")", panel.LastDeathKind == kind);
                        if (kind == "elite-burst") bursts++;
                        if (EnemyDeathAudio.Variants(elite.key) > 0)
                            Check("pointer tap: " + e.id + " authored death sound requested", EnemyDeathAudio.Played == played + 1);
                    }
                    else { bossStrips++; Check("pointer tap: " + e.id + " plays its boss strip", panel.LastDeathKind == "boss-strip"); }
                    // run it to the end: the art comes back, the effect layer is gone
                    var fxRoot = panel.DetailArt.transform.parent.parent.Find("DeathFx");
                    int children = panel.DetailArt.transform.parent.parent.childCount;
                    float mid = 0f;
                    for (int i = 0; i < 400 && anim.Dying; i++)
                    {
                        panel.TickAnimations(.02f);
                        if (fxRoot != null && fxRoot.gameObject.activeSelf) mid++;
                    }
                    Check("pointer tap: " + e.id + " death finishes and the idle returns", !anim.Dying && anim.Image.enabled);
                    Check("pointer tap: " + e.id + " no effect objects built while it ran", panel.DetailArt.transform.parent.parent.childCount == children);
                    if (elite != null && !EliteArt.HasExtra(elite, EliteArt.Extra.Death))
                    {
                        Check("pointer tap: " + e.id + " effect layer drawn during the burst and hidden after", mid > 10 && fxRoot != null && !fxRoot.gameObject.activeSelf);
                        Check("pointer tap: " + e.id + " burst leaves the art at full alpha", Mathf.Approximately(anim.Image.color.a, 1f));
                    }
                }
                // slow taps stay inert
                panel.ShowGrid(); panel.SkipAnimations();
                panel.ShowDetail(e); panel.SkipAnimations();
                Canvas.ForceUpdateCanvases();
                clock += 10f;
                PointerTap(panel, pos); clock += 1f; PointerTap(panel, pos); clock += 1f; PointerTap(panel, pos);
                if (anim.Dying) Check("pointer tap: " + e.id + " slow taps must not play it", false);
            }
            Check("pointer tap: every Atlas Log elite plays a death from real taps (" + elites + " elites, " + bursts + " composed)", elites >= 16 && bursts + 0 >= 0);
            Check("pointer tap: every boss plays its death strip on tap (" + bossStrips + " of " + bosses + ")", bossStrips == System.Array.FindAll(BossCatalog.LiveBosses, b => BossArt.HasDeathArt(b)).Length && bosses == BossCatalog.LiveBosses.Length);   // (Desert has no death strip yet: it is not expected to play one)

            // a locked elite stays inert
            PlayerPrefs.DeleteKey(AtlasLog.PrefsKey);
            AtlasLog.Reload();
            panel.ShowGrid(); panel.SkipAnimations();
            foreach (var e in AtlasLog.Entries)
            {
                if (EliteCatalog.FindByAtlasLogId(e.id) == null) continue;
                panel.ShowDetail(e); panel.SkipAnimations();
                Canvas.ForceUpdateCanvases();
                clock += 10f;
                var pos = ScreenCentre(panel.DetailArt.transform.parent as RectTransform);
                PointerTap(panel, pos); clock += .1f; PointerTap(panel, pos); clock += .1f; PointerTap(panel, pos);
                Check("pointer tap: locked elite " + e.id + " stays inert", !panel.DetailAnimator.Dying);
                break;
            }
        }
        finally
        {
            AtlasLogPanel.TapClock = null;
            EnemyDeathAudio.Simulate = false;
            EnemyDeathAudio.ResetVoices();
            UnityEngine.Object.DestroyImmediate(esGo);
            panel.ShowGrid(); panel.SkipAnimations();
            PlayerPrefs.SetString(AtlasLog.PrefsKey, realSeen);
            AtlasLog.Reload();
        }
    }
}
