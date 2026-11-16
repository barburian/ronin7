namespace Ronin7.Core
{
    /// <summary>High-level game contexts the player can be in. Drives the flow manager.</summary>
    public enum GameMode
    {
        Boot = 0,
        OnFoot = 4 // explicit: scenes serialise GameState.startMode by index
    }

    /// <summary>Published whenever the active <see cref="GameMode"/> changes.</summary>
    public readonly struct GameModeChanged
    {
        public readonly GameMode Previous;
        public readonly GameMode Current;
        public GameModeChanged(GameMode previous, GameMode current)
        {
            Previous = previous;
            Current = current;
        }
    }
}
