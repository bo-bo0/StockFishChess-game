using System;

namespace StockFishChess.Chess
{
    public enum StrengthMode { BeginnerCandidates, Skill, Elo }
    public enum ColorChoice { White, Black, Random }

    [Serializable]
    public sealed class DifficultyPreset
    {
        public string Name;
        public string Description;
        public StrengthMode Mode;
        public int Skill = 20;
        public int Elo = 1320;
        public int ThinkMilliseconds = 500;
        public int DepthLimit;
        public int CandidateCount = 12;
        public float WeakerCandidateChance = .85f;
        public DifficultyPreset Copy() => (DifficultyPreset)MemberwiseClone();
        public static DifficultyPreset[] Defaults() => new[]
        {
            new DifficultyPreset { Name = "Beginner", Description = "A relaxed opponent for learning the moves.", Mode = StrengthMode.BeginnerCandidates, ThinkMilliseconds = 80, DepthLimit = 1, CandidateCount = 16 },
            new DifficultyPreset { Name = "Easy", Description = "Gentle practice with Stockfish's lowest skill.", Mode = StrengthMode.Skill, Skill = 0, ThinkMilliseconds = 100, DepthLimit = 3 },
            new DifficultyPreset { Name = "Normal", Description = "A balanced challenge for regular players.", Mode = StrengthMode.Elo, Elo = 1320, ThinkMilliseconds = 250 },
            new DifficultyPreset { Name = "Hard", Description = "A stronger, more accurate opponent.", Mode = StrengthMode.Elo, Elo = 1800, ThinkMilliseconds = 500 },
            new DifficultyPreset { Name = "Expert", Description = "A demanding tactical challenge.", Mode = StrengthMode.Elo, Elo = 2300, ThinkMilliseconds = 800 },
            new DifficultyPreset { Name = "Master", Description = "Very strong play for experienced players.", Mode = StrengthMode.Elo, Elo = 2850, ThinkMilliseconds = 1200 },
            new DifficultyPreset { Name = "Max", Description = "Stockfish at full strength, with no Elo limit.", Mode = StrengthMode.Skill, Skill = 20, ThinkMilliseconds = 30000 }
        };
    }

    [Serializable]
    public sealed class TimePreset
    {
        public string Name;
        public int StartingSeconds;
        public int IncrementSeconds;
        public static TimePreset[] Defaults() => new[]
        {
            new TimePreset { Name = "Unlimited" },
            new TimePreset { Name = "Bullet — 1 minute", StartingSeconds = 60 },
            new TimePreset { Name = "Blitz — 3 minutes", StartingSeconds = 180 },
            new TimePreset { Name = "Blitz — 5 minutes", StartingSeconds = 300 },
            new TimePreset { Name = "Rapid — 10 minutes", StartingSeconds = 600 },
            new TimePreset { Name = "Rapid — 15 minutes", StartingSeconds = 900 },
            new TimePreset { Name = "Classical — 30 minutes", StartingSeconds = 1800 }
        };
    }

    [Serializable]
    public sealed class PlayerPreferences
    {
        public int Version = 1;
        public int DifficultyIndex = 1;
        public ColorChoice Color = ColorChoice.White;
        public int TimeIndex;
        public int CustomMinutes = 10;
        public int IncrementSeconds;
        public bool ShowMoves = true;
        public bool HighlightLastMove = true;
        public bool HighlightSelection = true;
        public bool HighlightCheck = true;
        public bool Animations = true;
        public bool Sound = true;
        public bool AllowUndo = true;
        public bool AutoQueen;
        public PlayerPreferences Copy() => (PlayerPreferences)MemberwiseClone();
    }

    public sealed class MatchSettings
    {
        public Side HumanSide { get; }
        public DifficultyPreset Difficulty { get; }
        public double StartingSeconds { get; }
        public double IncrementSeconds { get; }
        public bool AllowUndo { get; }
        public string StartingFen { get; }
        public MatchSettings(Side humanSide, DifficultyPreset difficulty, double seconds, double increment, bool allowUndo, string fen = Position.StartingFen)
        {
            if (humanSide != Side.White && humanSide != Side.Black) throw new ArgumentOutOfRangeException(nameof(humanSide));
            HumanSide = humanSide; Difficulty = (difficulty ?? throw new ArgumentNullException(nameof(difficulty))).Copy();
            StartingSeconds = seconds; IncrementSeconds = increment; AllowUndo = allowUndo; StartingFen = fen;
        }
    }
}
