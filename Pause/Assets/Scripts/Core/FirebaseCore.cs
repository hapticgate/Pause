#if PAUSE_FIREBASE
using System;
using System.Collections.Generic;
using Firebase;
using Firebase.AppCheck;
using Firebase.Extensions;
using UnityEngine;

// Starts Firebase once for everything that uses it (the shared leaderboard, FirebaseSharedBoard; the forced-update
// check, FirestoreAppConfigSource): App Check's provider first, before any other Firebase service is touched, then
// CheckAndFixDependenciesAsync and the default app (which throws without the platform config file). Whoever asks
// first starts it; everyone is answered on the main thread, once: true = ready, false = Firebase is unavailable
// (fail soft: no SDK natives in the Mac editor, no config file, a dependency problem).
public static class FirebaseCore
{
    enum State { Idle, Starting, Ready, Failed }

    static State state;
    static readonly List<Action<bool>> waiting = new List<Action<bool>>();

    public static bool IsReady { get { return state == State.Ready; } }

    public static void WhenReady(Action<bool> done)
    {
        if (state == State.Ready || state == State.Failed) { Answer(done, state == State.Ready); return; }
        if (done != null) waiting.Add(done);
        if (state == State.Starting) return;
        state = State.Starting;
        try
        {
            // App Check first, before any other Firebase service is used.
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PAUSE_DEV
            // Debug provider: dev builds only (its token is registered in the console, never committed).
            FirebaseAppCheck.SetAppCheckProviderFactory(DebugAppCheckProviderFactory.Instance);
#elif UNITY_ANDROID
            FirebaseAppCheck.SetAppCheckProviderFactory(PlayIntegrityProviderFactory.Instance);
#elif UNITY_IOS
            FirebaseAppCheck.SetAppCheckProviderFactory(AppAttestProviderFactory.Instance);
#endif
            FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(t =>
            {
                bool ok = false;
                try
                {
                    if (!t.IsFaulted && !t.IsCanceled && t.Result == DependencyStatus.Available)
                        ok = FirebaseApp.DefaultInstance != null;   // throws without the config file
                }
                catch (Exception e) { Debug.Log("[Firebase] unavailable: " + e.Message); }
                Finish(ok);
            });
        }
        catch (Exception e) { Debug.Log("[Firebase] unavailable: " + e.Message); Finish(false); }
    }

    static void Finish(bool ok)
    {
        state = ok ? State.Ready : State.Failed;
        var calls = waiting.ToArray();
        waiting.Clear();
        foreach (var c in calls) Answer(c, ok);
    }

    static void Answer(Action<bool> done, bool ok)
    {
        if (done == null) return;
        try { done(ok); } catch (Exception e) { Debug.LogWarning("[Firebase] ready handler threw: " + e.Message); }
    }
}
#endif
