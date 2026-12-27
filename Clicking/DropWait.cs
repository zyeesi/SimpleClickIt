namespace SimpleClickIt.Clicking;

/// <summary>After a chest is opened, holds back items until its drops have landed, so that their labels no longer move.</summary>
internal sealed class DropWait(SimpleClickItSettings settings)
{
    private const int MostTrackedMs = 10_000;
    private const int MostWaitMs = 5_000;

    private Func<bool>? _isOpened;
    private long _clickedAt;
    private long _openedAt;
    private long _changedAt;
    private int _itemLabels;

    /// <param name="isOpened">Whether the chest that was clicked is open by now. The player may still have to walk to it.</param>
    public void Clicked(Func<bool> isOpened, long now)
    {
        if (settings.PauseAfterOpeningBasicChests.Value)
            (_isOpened, _clickedAt, _openedAt) = (isOpened, now, 0);
    }

    public void Clear() => _isOpened = null;

    /// <summary>Whether items have to wait.</summary>
    /// <param name="itemLabels">How many items lie on the ground, which changes for as long as more are dropping.</param>
    public bool IsWaiting(int itemLabels, long now)
    {
        if (_isOpened == null)
            return false;
        if (_openedAt == 0)
        {
            // Checked first, because nobody may have asked for a long time.
            if (now - _clickedAt > MostTrackedMs)
                Clear();
            if (_isOpened?.Invoke() != true)
                return false;
            (_openedAt, _changedAt, _itemLabels) = (now, now, itemLabels);
        }

        if (itemLabels != _itemLabels)
            (_itemLabels, _changedAt) = (itemLabels, now);
        bool settled = now - _openedAt >= settings.PauseAfterOpeningBasicChestsInitialDelayMs.Value
            && now - _changedAt >= settings.PauseAfterOpeningBasicChestsQuietWindowMs.Value;
        if (settled || now - _openedAt >= MostWaitMs)
            Clear();
        return _isOpened != null;
    }
}
