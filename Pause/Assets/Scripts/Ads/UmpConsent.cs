using System;
using UnityEngine;
#if (UNITY_ANDROID || UNITY_IOS)
using System.Runtime.InteropServices;
using GoogleMobileAds.Ump.Api;
#endif

// Consent and tracking, shared by every ad provider (docs/monetization/levelplay.md, "Consent").
//
// Google's User Messaging Platform (UMP) stays the consent UI for both LevelPlay and AdMob: it shows the GDPR (EEA /
// UK / Switzerland) and US-state messages configured in the AdMob console's Privacy & messaging page and writes the
// IAB TCF / GPP strings and Google's Additional Consent string to the device's standard preferences. UMP is a
// consent SDK only: it never initialises the Google Mobile Ads SDK and never requests an ad. LevelPlay reads the UMP
// result by itself ("GDPR consent collected from Google's CMP solution (Google UMP) is automatically shared with the
// LevelPlay SDK", LevelPlay regulation docs, SDK 7.7.0+), so the GDPR answer is not re-derived here. After UMP:
// the iOS App Tracking Transparency prompt (PauseATT.mm), exactly as before.
public interface IConsentFlow
{
    // UMP: refresh the consent state and show the form when one is required. done(canRequestAds).
    void GatherConsent(Action<bool> done);
    bool PrivacyOptionsRequired { get; }
    bool ConsentFormShowing { get; }
    void ShowPrivacyOptions(Action done);
    // iOS ATT prompt (after UMP); completes at once elsewhere.
    void RequestTracking(Action done);
}

// What LevelPlay is told before its init (LevelPlayPrivacySettings, SDK 9.4.0+).
public struct LevelPlayPrivacy
{
    public bool? doNotSell;   // CCPA / US states: true = the user opted out of sale or sharing. null = not known: not set.
    public bool childDirected; // COPPA: Pause is a general-audience game (store listings and both dashboards say so).
}

public static class ConsentSignals
{
    // The IAB US Privacy string key a CMP writes to the standard preferences ("1YYN": version, notice, opt-out, LSPA).
    public const string UsPrivacyKey = "IABUSPrivacy_String";

    // Pure: the opt-out-of-sale answer in a US Privacy string, or null when there is none / it is malformed.
    public static bool? DoNotSellFromUsPrivacy(string usp)
    {
        if (string.IsNullOrEmpty(usp) || usp.Length != 4 || usp[0] != '1') return null;
        char optOut = char.ToUpperInvariant(usp[2]);
        if (optOut == 'Y') return true;
        if (optOut == 'N') return false;
        return null;   // '-': not applicable
    }

    // Pure: everything LevelPlay is told before init.
    public static LevelPlayPrivacy ForLevelPlay(string usPrivacy)
    {
        return new LevelPlayPrivacy { doNotSell = DoNotSellFromUsPrivacy(usPrivacy), childDirected = false };
    }

    // The US Privacy string from the device's standard preferences (Android default SharedPreferences, iOS
    // NSUserDefaults), or null.
    public static string ReadUsPrivacy()
    {
        try
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var pm = new AndroidJavaClass("android.preference.PreferenceManager"))
            using (var prefs = pm.CallStatic<AndroidJavaObject>("getDefaultSharedPreferences", activity))
                return prefs.Call<string>("getString", UsPrivacyKey, (string)null);
#elif UNITY_IOS && !UNITY_EDITOR
            string s = PlayerPrefs.GetString(UsPrivacyKey, "");   // iOS PlayerPrefs is NSUserDefaults.standardUserDefaults
            return s.Length > 0 ? s : null;
#else
            return null;
#endif
        }
        catch (Exception e) { Debug.Log("[ADS] US privacy string unreadable: " + e.Message); return null; }
    }
}

#if (UNITY_ANDROID || UNITY_IOS)
// Google UMP + the ATT prompt. Moved here unchanged from AdMobProvider so LevelPlay uses the same consent flow.
public sealed class UmpConsentFlow : IConsentFlow
{
    bool consentFormShowing;
    public bool ConsentFormShowing { get { return consentFormShowing; } }

    public void GatherConsent(Action<bool> done)
    {
        try
        {
            var parameters = new ConsentRequestParameters { TagForUnderAgeOfConsent = false };
            ConsentInformation.Update(parameters, updateError =>
            {
                if (updateError != null)
                {
                    Debug.Log("[ADS] consent update: " + updateError.Message);
                    done(SafeCanRequest());
                    return;
                }
                // Load (network, bounded by the controller's timeout), then show (the player's time, unbounded).
                if (ConsentInformation.ConsentStatus != ConsentStatus.Required || !ConsentInformation.IsConsentFormAvailable())
                {
                    done(SafeCanRequest());
                    return;
                }
                ConsentForm.Load((form, loadError) =>
                {
                    if (loadError != null || form == null)
                    {
                        Debug.Log("[ADS] consent form load: " + (loadError != null ? loadError.Message : "null"));
                        done(SafeCanRequest());
                        return;
                    }
                    consentFormShowing = true;
                    form.Show(showError =>
                    {
                        consentFormShowing = false;
                        if (showError != null) Debug.Log("[ADS] consent form: " + showError.Message);
                        done(SafeCanRequest());
                    });
                });
            });
        }
        catch (Exception e)
        {
            Debug.Log("[ADS] consent threw: " + e.Message);
            done(false);
        }
    }

    static bool SafeCanRequest()
    {
        try { return ConsentInformation.CanRequestAds(); } catch (Exception) { return false; }
    }

    public bool PrivacyOptionsRequired
    {
        get
        {
            try { return ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required; }
            catch (Exception) { return false; }
        }
    }

    public void ShowPrivacyOptions(Action done)
    {
        try
        {
            ConsentForm.ShowPrivacyOptionsForm(error =>
            {
                if (error != null) Debug.Log("[ADS] privacy options: " + error.Message);
                if (done != null) done();
            });
        }
        catch (Exception e)
        {
            Debug.Log("[ADS] privacy options threw: " + e.Message);
            if (done != null) done();
        }
    }

#if UNITY_IOS
    [DllImport("__Internal")] static extern void PauseATTRequest();
    [DllImport("__Internal")] static extern int PauseATTStatus();   // 0 not determined / pending, 1 restricted, 2 denied, 3 authorized, 99 unavailable
#endif

    public void RequestTracking(Action done)
    {
#if UNITY_IOS
        // The system prompt is answered later; AdManager polls AdTracking.Pending until it settles.
        try { PauseATTRequest(); } catch (Exception e) { Debug.Log("[ADS] ATT threw: " + e.Message); }
        AdTracking.WaitForAnswer(() => { try { return PauseATTStatus(); } catch (Exception) { return 99; } }, done);
#else
        done();
#endif
    }
}
#endif
