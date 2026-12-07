using System;
using UnityEngine;

namespace LegoPuzzle.Runtime
{
    /// <summary>
    /// Single entry point for rewarded video ads. No ad SDK is integrated yet, so by default
    /// the ad is simulated and always succeeds. When a real SDK (AdMob / Unity Ads / ...) is added,
    /// assign <see cref="CustomHandler"/> once at startup — every caller keeps working unchanged.
    /// </summary>
    public static class RewardedAdBridge
    {
        /// <summary>
        /// Optional SDK hook: (placement, onFinished(success)). When null the ad is simulated.
        /// </summary>
        public static Action<string, Action<bool>> CustomHandler;

        public static void Show(string placement, Action<bool> onFinished)
        {
            if (CustomHandler != null)
            {
                CustomHandler(placement, onFinished);
                return;
            }

            Debug.Log($"<color=cyan>[RewardedAd] Simulated rewarded ad watched (placement: {placement}).</color>");
            onFinished?.Invoke(true);
        }
    }
}
