using UnityEngine;

namespace ParryRivals
{
    public static class GameConfig
    {
        public const float MatchDuration = 90f;
        public const float ComboWindow = 2.5f;
        public const float SlowTimeScale = 0.28f;
        public const float ArenaRadius = 17f;
        public const float FighterBoundaryRadius = 15.5f;
        public const int EnemyCount = 22;
        public const float EnemyRespawnDelay = 0.8f;

        public const float PlayerMoveSpeed = 7.2f;
        public const float RivalMoveSpeed = 6.4f;
        public const float AttackRange = 2.75f;
        public const float AttackArc = 92f;
        public const float AttackCooldown = 0.34f;
        public const float ParryWindow = 0.32f;
        public const float ParryCooldown = 0.75f;
    }

    public enum MatchOutcome
    {
        PlayerWin,
        RivalWin,
        Draw
    }

    public static class MatchRules
    {
        public static MatchOutcome Decide(int playerBest, int rivalBest)
        {
            if (playerBest > rivalBest)
            {
                return MatchOutcome.PlayerWin;
            }

            if (rivalBest > playerBest)
            {
                return MatchOutcome.RivalWin;
            }

            return MatchOutcome.Draw;
        }
    }
}
