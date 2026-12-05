namespace ModpackHarmonizer.KillMoney
{
    /// <summary>Her choice (2026-12-04), "Any real death": whether one KillEnemy call is a real death that MoneyForKills may pay for.
    /// No game types here, so tools/killmoney/sim compiles this very file.</summary>
    internal static class Rule
    {
        /// <summary>What we know about one KillEnemy call, read as it starts (before every other patch) and as MoneyForKills is about to pay.</summary>
        internal struct Call
        {
            /// <summary>isEnemyDead as the call started.</summary>
            internal bool WasDead;
            /// <summary>isEnemyDead when MoneyForKills is about to pay (KillEnemy's death code sets it).</summary>
            internal bool DeadNow;
            /// <summary>KillEnemy(destroy: true) on an enemy type that can be destroyed: the game only despawns it.</summary>
            internal bool Despawn;
            /// <summary>The despawn comes from something that kills: the Earth Leviathan eating it (SandWormAI.OnCollideWithEnemy) or a
            /// kill trigger (KillLocalPlayer with destroyEnemies, e.g. falling off the map).</summary>
            internal bool KilledBySomething;
            /// <summary>Its owner asked for the despawn itself (KillEnemyOnOwnerClient(overrideDestroy: true)) on this game: leaving, or a
            /// clean-up. Only known when the host owns the enemy.</summary>
            internal bool OverrideDestroy;
            /// <summary>Its enemy type is despawned instead of dying (EnemyType.destroyOnDeath): its real deaths look like despawns.</summary>
            internal bool DestroyOnDeath;
            /// <summary>A daytime enemy past its time to leave (daytimeEnemyLeaving, or the same test the game makes).</summary>
            internal bool Leaving;
            /// <summary>MoneyForKills already paid for this enemy on this game.</summary>
            internal bool AlreadyPaid;
        }

        /// <summary>Null if it pays; otherwise why not (for the log).</summary>
        internal static string WhyNot(Call c)
        {
            if (c.AlreadyPaid) return "it was already paid for";
            if (c.WasDead) return "it was already dead";
            if (c.DeadNow) return null;                                   // KillEnemy's death code ran: a real death, any cause
            if (!c.Despawn) return "it didn't die (an enemy that can't die)";
            if (c.KilledBySomething) return null;                         // eaten by the Earth Leviathan, or a kill trigger
            if (c.Leaving) return "it's a daytime enemy leaving";
            if (c.DestroyOnDeath && !c.OverrideDestroy) return null;     // its type is despawned when it dies
            return "it was only despawned";
        }
    }
}
