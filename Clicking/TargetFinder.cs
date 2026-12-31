using SimpleClickIt.Mechanics;

namespace SimpleClickIt.Clicking;

/// <summary>Finds everything in view that a mechanic wants clicked.</summary>
internal sealed class TargetFinder(GameController gameController, MechanicStore store, InventoryReader inventory, Ranges ranges)
{
    private readonly ItemDataCache _itemData = new(gameController);
    private MechanicMatcher _matcher = new([], _ => []);
    private int _revision = -1;

    /// <summary>Where .ifl files are looked for.</summary>
    public string FiltersFolder { get; init; } = "";

    // By whether it is a file, and its name or the text of the query.
    private readonly Dictionary<(bool IsFile, string Source), CompiledFilter> _filters = [];

    /// <summary>Whether anything is set to be clicked during a pause that it can bypass.</summary>
    public bool HasBypass => Matcher().HasBypass;

    public void Clear() => _itemData.Clear();

    /// <summary>Reads the filter files again, after they were edited.</summary>
    public void ReloadFilters()
    {
        _filters.Clear();
        _revision = -1;
    }

    /// <summary>What is wrong with an item filter, or null. It is compiled for this if it was not used yet.</summary>
    public string? FilterError(string? source, bool isFile) => string.IsNullOrWhiteSpace(source) ? null : Filter(source, isFile).Error;

    /// <summary>Everything in reach that a mechanic wants clicked. How far it is comes first, because that is the quickest to tell.</summary>
    public List<ClickTarget> Find()
    {
        MechanicMatcher matcher = Matcher();
        int widest = ranges.Widest(store.Mechanics);
        IList<LabelOnGround> labels = gameController.IngameState.IngameUi.ItemsOnGroundLabelsVisible ?? [];
        LabelAreas areas = new(() => ReadAreas(labels));
        List<ClickTarget> targets = [];
        foreach (LabelOnGround label in labels)
        {
            if (label?.ItemOnGround is not { IsValid: true } entity || entity.DistancePlayer > widest || !CanBeClicked(entity)
                || label is not { IsVisible: true, Label: { IsValid: true, IsVisible: true } element })
                continue;
            Entity? item = ItemOf(entity);
            if (entity.Type == EntityType.WorldItem && item == null)
                continue;
            if (matcher.Match(new GameFacts(gameController, entity, item, label, _itemData)) is not { } match
                || !ranges.IsWorthwhile(match, entity.DistancePlayer, hasLabel: item == null) || item != null && !inventory.Fits(item))
                continue;
            // Not every strongbox calls itself one.
            if ((match.Mechanic.Kind == MechanicKind.Strongboxes || IsStrongbox(entity)) && entity.TryGetComponent(out Chest box) && box.IsLocked)
                continue;

            Element? part = match.Entry.ClickOn == ClickOn.LabelPart ? LabelReader.Part(element, match.Entry.LabelPart) : element;
            if (part?.GetClientRect() is { Width: > 0, Height: > 0 })
                targets.Add(new ClickTarget(label, part, entity, element.Address, areas, ToScreen, match, item != null));
        }

        if (matcher.HasObjectRules)
            targets.AddRange(FindObjects(matcher, areas, widest));
        return targets;
    }

    private static LabelArea[] ReadAreas(IList<LabelOnGround> labels)
    {
        List<LabelArea> areas = [];
        foreach (LabelOnGround label in labels)
        {
            if (label is { IsVisible: true, Label: { IsValid: true, IsVisible: true } element } && element.GetClientRect() is { Width: > 0, Height: > 0 } rect)
                areas.Add(new LabelArea(element.Address, rect));
        }
        return [.. areas];
    }

    private IEnumerable<ClickTarget> FindObjects(MechanicMatcher matcher, LabelAreas labels, int widest)
    {
        foreach (Entity entity in gameController.EntityListWrapper.OnlyValidEntities)
        {
            // Matching comes first because it goes by what is already known about an entity, while the rest is read from the game.
            if (entity.DistancePlayer > widest || matcher.Match(new GameFacts(gameController, entity, null, null, _itemData)) is not { } match
                || !ranges.IsWorthwhile(match, entity.DistancePlayer, hasLabel: false)
                || entity is not { IsValid: true, IsHidden: false, IsTargetable: true, IsOpened: false })
                continue;
            yield return new ClickTarget(null, null, entity, 0, labels, ToScreen, match, false);
        }
    }

    private Vector2 ToScreen(Vector3 position) => gameController.IngameState.Camera.WorldToScreen(position);

    public static bool IsStrongbox(Entity entity) => entity.Type == EntityType.Chest
        && (entity.Path?.Contains("strongbox", StringComparison.OrdinalIgnoreCase) == true || entity.TryGetComponent(out Chest chest) && chest.IsStrongbox);

    /// <summary>Whether it is still closed, for something that is a chest.</summary>
    private static bool CanBeClicked(Entity entity)
        => entity.Type != EntityType.Chest || !entity.TryGetComponent(out Chest chest)
            || !chest.IsOpened && !chest.OpenOnDamage && !(chest.IsStrongbox && chest.IsLocked);

    private static Entity? ItemOf(Entity ground)
        => ground.Type == EntityType.WorldItem && ground.TryGetComponent(out WorldItem worldItem) && worldItem.ItemEntity is { Address: not 0, Path: not null } item
            ? item : null;

    private MechanicMatcher Matcher()
    {
        if (_revision != store.Revision)
        {
            _revision = store.Revision;
            _matcher = new MechanicMatcher(store.Mechanics, LoadFilters);
        }
        return _matcher;
    }

    private IItemFilter[] LoadFilters(MechanicEntry entry)
    {
        List<IItemFilter> filters = [];
        if (!string.IsNullOrWhiteSpace(entry.ItemFilter))
            filters.Add(Filter(entry.ItemFilter, isFile: false));
        if (!string.IsNullOrWhiteSpace(entry.ItemFilterFile))
            filters.Add(Filter(entry.ItemFilterFile, isFile: true));
        return [.. filters];
    }

    private CompiledFilter Filter(string source, bool isFile)
    {
        if (!_filters.TryGetValue((isFile, source), out CompiledFilter? filter))
            _filters[(isFile, source)] = filter = isFile
                ? CompiledFilter.FromFile(Path.Combine(FiltersFolder, Path.GetFileName(source))) : CompiledFilter.FromQuery(source);
        return filter;
    }
}
