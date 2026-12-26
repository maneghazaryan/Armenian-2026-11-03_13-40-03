using UnityEngine;

namespace Aib.UI
{
    /// <summary>
    /// Short vibrations: a light tick for a right answer, two for a wrong one. Android phones and
    /// Android browsers only; elsewhere nothing happens.
    /// </summary>
    public static class Haptics
    {
        public static bool Enabled = true;

        public static bool Supported =>
#if UNITY_ANDROID && !UNITY_EDITOR
            true;
#elif UNITY_WEBGL && !UNITY_EDITOR
            AibCanVibrate() != 0;
#else
            false;
#endif

        public static void Right() => Play(20, 0, 0, 90);
        public static void Wrong() => Play(35, 70, 35, 160);

        /// <summary>Vibrate, and after an optional pause once more. Times in ms, strength 1..255.</summary>
        static void Play(int first, int pause, int second, int strength)
        {
            if (!Enabled) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                _vibrator ??= Vibrator();
                if (_vibrator == null) return;
                var times = second > 0 ? new long[] { 0, first, pause, second } : new long[] { 0, first };
                if (_sdk >= 26)
                {
                    var strengths = second > 0 ? new[] { 0, strength, 0, strength } : new[] { 0, strength };
                    using var effects = new AndroidJavaClass("android.os.VibrationEffect");
                    using var effect = effects.CallStatic<AndroidJavaObject>("createWaveform", times, strengths, -1);
                    _vibrator.Call("vibrate", effect);
                }
                else _vibrator.Call("vibrate", times, -1);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Vibration failed: " + e.Message);
                Enabled = false; // for this run
            }
#elif UNITY_WEBGL && !UNITY_EDITOR
            AibVibrate(first, pause, second);
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject _vibrator;
        static int _sdk;

        static AndroidJavaObject Vibrator()
        {
            // Never true. Unity adds the VIBRATE permission to the manifest when this call is in the code.
            if (Application.targetFrameRate == int.MinValue) Handheld.Vibrate();
            using (var version = new AndroidJavaClass("android.os.Build$VERSION")) _sdk = version.GetStatic<int>("SDK_INT");
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            return activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
        }
#elif UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern int AibCanVibrate();
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern void AibVibrate(int first, int pause, int second);
#endif
    }
}
