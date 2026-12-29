using UnityEngine;

namespace StockFishChess.Chess
{
    public static class PreferencesStore
    {
        private const string Key = "Chess.PlayerPreferences.v1";
        private static bool saveWarningReported;
        public static PlayerPreferences Load(ChessConfiguration configuration)
        {
            PlayerPreferences result = configuration.DefaultPreferences.Copy();
            try
            {
                string json = PlayerPrefs.GetString(Key, "");
                if (!string.IsNullOrEmpty(json)) JsonUtility.FromJsonOverwrite(json, result);
            }
            catch (System.Exception ex) { Debug.LogWarning("Could not read chess preferences: " + ex.Message); }
            if (result.Version != 1) result = configuration.DefaultPreferences.Copy();
            result.DifficultyIndex = Mathf.Clamp(result.DifficultyIndex, 0, configuration.Difficulties.Length - 1);
            result.TimeIndex = Mathf.Clamp(result.TimeIndex, 0, configuration.TimeControls.Length);
            if ((int)result.Color < 0 || (int)result.Color > 2) result.Color = ColorChoice.White;
            result.CustomMinutes = Mathf.Clamp(result.CustomMinutes, 1, 180);
            result.IncrementSeconds = Mathf.Clamp(result.IncrementSeconds, 0, 60);
            return result;
        }
        public static void Save(PlayerPreferences preferences)
        {
            try { PlayerPrefs.SetString(Key, JsonUtility.ToJson(preferences)); PlayerPrefs.Save(); }
            catch (System.Exception ex)
            {
                if (!saveWarningReported) Debug.LogWarning("Chess preferences could not be saved; using session settings. " + ex.Message);
                saveWarningReported = true;
            }
        }
    }
}
