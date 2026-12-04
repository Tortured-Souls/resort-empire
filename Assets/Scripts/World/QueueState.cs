namespace ResortEmpire.World
{
    /// <summary>
    /// State of the queue in front of the buildings of one need during a wave. Only guests that
    /// wait in the queue count, not the ones already inside a building.
    /// </summary>
    public enum QueueState
    {
        /// <summary>Nothing to report: the queue is short or empty.</summary>
        Ok,

        /// <summary>The queue is long and not getting shorter.</summary>
        Bottleneck,

        /// <summary>The queue was long and is getting shorter.</summary>
        Recovering,

        /// <summary>A long queue was cleared, nobody waits any more.</summary>
        Satisfied
    }
}
