using SimpleClickIt.Mechanics;

namespace SimpleClickIt.Clicking;

/// <summary>Finds everything in view that a mechanic wants clicked.</summary>
internal sealed class TargetFinder(GameController gameController, SimpleClickItSettings settings, MechanicStore store, InventoryReader inventory)
{
    /// <summary>Half the size of the square around an object that is clicked itself.</summary>
    private const float ObjectSize = 6f;

    private readonly ItemDataCache _itemData = new(gameController);
    private MechanicMatcher _matcher = new([], _ => []);
    private int _revision = -1;
    private bool _followsEssenceHelper;

    /// <summary>Where .ifl files are looked for.</summary>
    public string FiltersFolder { get; init; } = "";

    /// <summary>Errors of the item filters in use, by the text of the query or the name of the file.</summary>
    public Dictionary<string, string> FilterErrors { get; } = [];

    private readonly Dictionary<string, CompiledFilter> _filters = [];

    public int ItemLabels { get; private set; }

    public void Clear() => _itemData.Clear();

    /// <summary>Reads the filter files again, after they were edited.</summary>
    public void ReloadFilters()
    {
        _filters.Clear();
        _revision = -1;
    }

    public List<ClickTarget> Find()
    {
        MechanicMatcher matcher = Matcher();
        List<(LabelOnGround Label, Element Element, RectangleF Rect)> labels = [];
        ItemLabels = 0;
        foreach (LabelOnGround label in gameController.IngameState.IngameUi.ItemsOnGroundLabelsVisible ?? [])
        {
            if (label is not { IsVisible: true, Label: { IsValid: true, IsVisible: true } element } || element.GetClientRect() is not { Width: > 0, Height: > 0 } rect)
                continue;
            labels.Add((label, element, rect));
            if (label.ItemOnGround?.Type == EntityType.WorldItem)
                ItemLabels++;
        }

        List<ClickTarget> targets = [];
        foreach ((LabelOnGround label, Element element, RectangleF rect) in labels)
        {
            if (label.ItemOnGround is not { IsValid: true } entity || !IsInRange(entity) || !CanBeClicked(entity))
                continue;
            Entity? item = ItemOf(entity);
            if (entity.Type == EntityType.WorldItem && item == null)
                continue;
            if (matcher.Match(new GameFacts(gameController, entity, item, label, _itemData)) is not { } match || item != null && !inventory.Fits(item))
                continue;
            // Not every strongbox calls itself one.
            if (match.Mechanic.Kind == MechanicKind.Strongboxes && entity.TryGetComponent(out Chest box) && box.IsLocked)
                continue;

            Element? part = match.Entry.ClickOn == ClickOn.LabelPart ? LabelReader.Part(element, match.Entry.LabelPart) : element;
            if (part == null || part.GetClientRect() is not { Width: > 0, Height: > 0 } partRect)
                continue;
            RectangleF[] covers = [.. labels.Where(other => other.Element.Address != element.Address && other.Rect.Intersects(partRect)).Select(other => other.Rect),
                .. match.Mechanic.Kind == MechanicKind.Normal ? [] : LabelReader.ButtonAreas(element, match.Mechanic.Kind)];
            targets.Add(new ClickTarget(label, part, entity, partRect, covers, match, item != null));
        }

        if (matcher.HasObjectRules)
            targets.AddRange(FindObjects(matcher, [.. labels.Select(label => label.Rect)]));
        return targets;
    }

    private IEnumerable<ClickTarget> FindObjects(MechanicMatcher matcher, RectangleF[] labels)
    {
        foreach (Entity entity in gameController.EntityListWrapper.OnlyValidEntities)
        {
            // Matching comes first because it goes by what is already known about an entity, while the rest is read from the game.
            if (!IsInRange(entity) || matcher.Match(new GameFacts(gameController, entity, null, null, _itemData)) is not { } match
                || entity is not { IsValid: true, IsHidden: false, IsTargetable: true, IsOpened: false })
                continue;
            Vector2 at = gameController.IngameState.Camera.WorldToScreen(entity.Pos);
            yield return new ClickTarget(null, null, entity, new RectangleF(at.X - ObjectSize, at.Y - ObjectSize, 2 * ObjectSize, 2 * ObjectSize), labels, match, false);
        }
    }

    private bool IsInRange(Entity entity) => !settings.ClickDistanceEnabled.Value || entity.DistancePlayer <= settings.ClickDistance.Value;

    /// <summary>Whether it is still closed, for something that is a chest.</summary>
    private static bool CanBeClicked(Entity entity)
        => entity.Type != EntityType.Chest || !entity.TryGetComponent(out Chest chest)
            || !chest.IsOpened && !chest.OpenOnDamage && !(chest.IsStrongbox && chest.IsLocked);

    private static Entity? ItemOf(Entity ground)
        => ground.Type == EntityType.WorldItem && ground.TryGetComponent(out WorldItem worldItem) && worldItem.ItemEntity is { Address: not 0, Path: not null } item
            ? item : null;

    private MechanicMatcher Matcher()
    {
        if (_revision != store.Revision || _followsEssenceHelper != settings.UseEssenceHelperBridge.Value)
        {
            _revision = store.Revision;
            _followsEssenceHelper = settings.UseEssenceHelperBridge.Value;
            FilterErrors.Clear();
            _matcher = new MechanicMatcher(store.Mechanics, LoadFilters, _followsEssenceHelper);
        }
        return _matcher;
    }

    private IItemFilter[] LoadFilters(MechanicEntry entry)
    {
        List<IItemFilter> filters = [];
        if (!string.IsNullOrWhiteSpace(entry.ItemFilter))
            filters.Add(Load(entry.ItemFilter, CompiledFilter.FromQuery));
        if (!string.IsNullOrWhiteSpace(entry.ItemFilterFile))
            filters.Add(Load(entry.ItemFilterFile, name => CompiledFilter.FromFile(Path.Combine(FiltersFolder, Path.GetFileName(name)))));
        return [.. filters];

        CompiledFilter Load(string source, Func<string, CompiledFilter> compile)
        {
            if (!_filters.TryGetValue(source, out CompiledFilter? filter))
                _filters[source] = filter = compile(source);
            if (filter.Error != null)
                FilterErrors[source] = filter.Error;
            return filter;
        }
    }
}
