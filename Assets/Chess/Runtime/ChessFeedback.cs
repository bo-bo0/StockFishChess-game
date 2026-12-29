using UnityEngine;

namespace StockFishChess.Chess
{
    internal sealed class ChessFeedback
    {
        private readonly AudioSource source;
        private readonly ChessConfiguration configuration;
        private readonly PlayerPreferences preferences;
        internal ChessFeedback(AudioSource audioSource, ChessConfiguration config, PlayerPreferences prefs)
        {
            configuration = config; preferences = prefs; source = audioSource;
            source.playOnAwake = false; source.spatialBlend = 0; source.volume = config.SoundVolume;
        }
        internal void Move(MoveRecord record)
        {
            AudioClip clip = record.San.EndsWith("+") || record.San.EndsWith("#") ? configuration.CheckSound
                : record.Move.Promotion != PieceType.None ? configuration.PromotionSound
                : record.San.StartsWith("O-O") ? configuration.CastleSound
                : record.Captured != 0 ? configuration.CaptureSound : configuration.MoveSound;
            Play(clip);
        }
        internal void End() => Play(configuration.GameOverSound);
        internal void Stop() => source.Stop();
        private void Play(AudioClip clip) { if (preferences.Sound && clip != null) source.PlayOneShot(clip); }
    }
}
