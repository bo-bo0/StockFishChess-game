using UnityEngine;
using UnityEngine.UI;

namespace StockFishChess.Chess
{
    internal static class ChessLocalizationRuntime
    {
        internal static void Initialize(Transform root)
        {
            ChessLocalization.SetLanguage(GameLanguage.EnglishUS);
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var localeClass = new AndroidJavaClass("java.util.Locale"))
                using (var locale = localeClass.CallStatic<AndroidJavaObject>("getDefault"))
                    ChessLocalization.SetLanguage(ChessLocalization.Detect(locale.Call<string>("getLanguage"), locale.Call<string>("getCountry")));
            }
            catch (System.Exception ex) { Debug.LogWarning("Could not detect the device language; using US English: " + ex.Message); }
#endif
            Apply(root);
        }

        internal static void Apply(Transform root)
        {
            foreach (Text label in root.GetComponentsInChildren<Text>(true))
            {
                label.text = ChessLocalization.Text(label.text);
                if (label.name == "SAN moves" || label.name == "Time" || label.name == "Value" || label.name == "Fallback") continue;
                if (label.resizeTextForBestFit) continue;
                label.resizeTextForBestFit = true;
                label.resizeTextMaxSize = label.fontSize;
                label.resizeTextMinSize = Mathf.Max(10, Mathf.RoundToInt(label.fontSize * .65f));
            }
        }
    }
}
