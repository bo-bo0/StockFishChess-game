using UnityEngine;

namespace StockFishChess
{
    public sealed class BootStrap : MonoBehaviour
    {
        public static BootStrap Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null)
            {
                throw new System.InvalidOperationException($"There should only be one " +
                    $"{nameof(BootStrap)}");
            }

            Instance = this;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void OnBoot()
        {
            SetMaxFrameRate();
        }

        private static void SetMaxFrameRate()
        {
            Application.targetFrameRate =
                Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
            {
                SetMaxFrameRate();
            }
        }
    }
}