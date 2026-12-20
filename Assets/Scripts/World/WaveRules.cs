namespace ResortEmpire.World
{
    /// <summary>Player actions that only some wave states allow.</summary>
    public enum WaveAction
    {
        /// <summary>The <c>Start Wave</c> call to action.</summary>
        StartWave,

        /// <summary>Unlocking a plot, which builds its building.</summary>
        BuyPlot,

        /// <summary>Raising a building by one level.</summary>
        Upgrade,

        /// <summary>Moving a worker to another building.</summary>
        MoveWorker,

        /// <summary>Speeding up a building with Energy.</summary>
        Boost,

        /// <summary>Hiring a manager for a building with Coins.</summary>
        HireManager
    }

    /// <summary>
    /// The one place that says which player actions the current wave state allows (build document
    /// §4.3). Systems and UI ask it instead of checking wave states themselves.
    /// </summary>
    public static class WaveRules
    {
        public static bool Allows(WaveState state, WaveAction action) => action switch
        {
            WaveAction.StartWave => state == WaveState.AwaitingWave,
            // WR6: plots and upgrades are for the time between waves.
            WaveAction.BuyPlot or WaveAction.Upgrade => state is WaveState.AwaitingWave or WaveState.Upgrade,
            // Managers are hired between waves only, like upgrades (build document §5.3.2).
            WaveAction.HireManager => state is WaveState.AwaitingWave or WaveState.Upgrade,
            // Moving is free at any time, but in WAVE_PAUSED the player is not in the game (§4.5).
            WaveAction.MoveWorker => state != WaveState.WavePaused,
            // The boost speeds up a running wave only (§4.6).
            WaveAction.Boost => state == WaveState.WaveActive,
            _ => false
        };
    }
}
