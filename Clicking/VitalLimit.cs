namespace SimpleClickIt.Clicking;

/// <summary>How low life, energy shield or mana may get before lazy mode pauses.</summary>
internal static class VitalLimit
{
    /// <summary>Of the limits that are set, the lower one counts. A limit of 0 is not set. Something that is full, or that the character does not have, is never low.</summary>
    public static bool IsLow(int current, int max, int percent, int flat)
    {
        double byPercent = percent > 0 ? max * percent / 100.0 : double.MaxValue;
        double byAmount = flat > 0 ? flat : double.MaxValue;
        double limit = Math.Min(byPercent, byAmount);
        return limit < double.MaxValue && current < max && current < limit;
    }
}
