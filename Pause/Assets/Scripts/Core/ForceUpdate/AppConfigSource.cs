using System;
using System.Collections.Generic;
using UnityEngine;
#if PAUSE_FIREBASE
using Firebase.Extensions;
using Firebase.Firestore;
#endif

// Where the forced-update check reads `config/app` from (docs/force-update.md): Firestore in a build with the SDK,
// nothing elsewhere (the editor, the Mac build: the check then never asks for an update), a fake in ForceUpdateTest.
// The callback arrives on the main thread, exactly once, also on failure; nothing here may throw into the game.
public interface IAppConfigSource
{
    // done(Ok, the parsed document) / done(Missing, null) / done(Failed, null)
    void Fetch(Action<ConfigFetch, AppVersionConfig> done);
}

public static class AppConfigSources
{
    public static IAppConfigSource CreateForPlatform()
    {
#if PAUSE_FIREBASE
        if (Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer)
            return new FirestoreAppConfigSource();
#endif
        return new NullAppConfigSource();
    }

    public static long UnixNow() { return DateTimeOffset.UtcNow.ToUnixTimeSeconds(); }
}

public sealed class NullAppConfigSource : IAppConfigSource
{
    public void Fetch(Action<ConfigFetch, AppVersionConfig> done) { if (done != null) done(ConfigFetch.Failed, null); }
}

#if PAUSE_FIREBASE
// One public, sign-in-free document read from the server (never Firestore's offline cache: ForceUpdate keeps its own,
// which only ever holds what the server said). The rules allow `get` on config/app to anyone and writes to no client.
// Firebase is started by FirebaseCore, which registers App Check first, so the read carries an App Check token.
public sealed class FirestoreAppConfigSource : IAppConfigSource
{
    public void Fetch(Action<ConfigFetch, AppVersionConfig> done)
    {
        bool answered = false;
        Action<ConfigFetch, AppVersionConfig> once = (s, c) =>
        {
            if (answered) return;
            answered = true;
            try { done(s, c); } catch (Exception e) { Debug.LogWarning("[ForceUpdate] result handler threw: " + e.Message); }
        };
        try
        {
            FirebaseCore.WhenReady(ok =>
            {
                if (!ok) { once(ConfigFetch.Failed, null); return; }
                try
                {
                    var db = FirebaseFirestore.DefaultInstance;
                    db.Collection(ForceUpdateRules.Collection).Document(ForceUpdateRules.Document)
                      .GetSnapshotAsync(Source.Server).ContinueWithOnMainThread(t =>
                      {
                          try
                          {
                              if (t.IsFaulted || t.IsCanceled || t.Result == null)
                              {
                                  Debug.Log("[ForceUpdate] config read failed: " + (t.Exception != null ? t.Exception.GetBaseException().Message : "canceled"));
                                  once(ConfigFetch.Failed, null);
                                  return;
                              }
                              if (!t.Result.Exists) { once(ConfigFetch.Missing, null); return; }
                              Dictionary<string, object> data = t.Result.ToDictionary();
                              once(ConfigFetch.Ok, ForceUpdateRules.Parse(data, AppConfigSources.UnixNow()));
                          }
                          catch (Exception e) { Debug.Log("[ForceUpdate] config unreadable: " + e.Message); once(ConfigFetch.Failed, null); }
                      });
                }
                catch (Exception e) { Debug.Log("[ForceUpdate] Firestore unavailable: " + e.Message); once(ConfigFetch.Failed, null); }
            });
        }
        catch (Exception e) { Debug.Log("[ForceUpdate] Firebase unavailable: " + e.Message); once(ConfigFetch.Failed, null); }
    }
}
#endif
