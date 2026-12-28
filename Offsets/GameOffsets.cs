namespace SimpleClickIt.Offsets;
internal static class GameOffsets
{
    /// <summary>
    /// IngameData: two bytes that are both 1 while the game is paused, by the pause screen, the world map or a passive tree, and 0 where
    /// these do not pause it, such as in a hideout. They follow about 0.1 to 0.4 seconds after the screen.
    /// </summary>
    public const int IngameDataPaused = 0x8C0;
}
