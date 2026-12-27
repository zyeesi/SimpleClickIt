using SimpleClickIt.Mechanics;
using ItemFilterLibrary;

namespace SimpleClickIt.Clicking;

/// <summary>Reads what the matcher asks for from the game, and only when it asks.</summary>
/// <param name="ground">The entity on the ground.</param>
/// <param name="item">The item inside of it, or null when it is not an item.</param>
internal sealed class GameFacts(GameController gameController, Entity ground, Entity? item, LabelOnGround? label, ItemDataCache items) : IClickFacts
{
    private string? _labelText;
    private bool _hasLabelText;

    public string Path { get; } = (item ?? ground).Path ?? "";
    public bool IsItem => item != null;
    public bool HasLabel => label != null;
    public string EntityType => ground.Type.ToString();
    public string GameName => (item != null ? item.TryGetComponent(out Base shape) ? shape.Name : null : ground.RenderName) ?? "";
    public int AreaLevel => gameController.Area.CurrentArea?.RealLevel ?? 0;

    public string? Rarity => item != null ? ReadItemRarity(item) : ground.TryGetComponent(out ObjectMagicProperties magic) ? NameOf(magic.Rarity) : null;

    public string? LabelText
    {
        get
        {
            if (!_hasLabelText)
                (_labelText, _hasLabelText) = (label?.Label is { } element ? LabelReader.ReadText(element) : null, true);
            return _labelText;
        }
    }

    public bool IsUnblocked => ground.TryGetComponent(out TriggerableBlockage blockage) ? blockage.IsOpened : ground.IsTargetable && !ground.IsOpened;

    public bool HasComponent(string name) => (item ?? ground).CacheComp?.Keys.Any(key => string.Equals(key, name, StringComparison.OrdinalIgnoreCase)) == true;

    public bool MatchesFilter(IItemFilter filter) => item != null && items.Get(ground, item) is { } data && ((CompiledFilter)filter).Matches(data);

    /// <summary>An item without modifiers, such as currency, is normal.</summary>
    private static string? ReadItemRarity(Entity item)
        => !item.HasComponent<Mods>() ? "Normal" : item.TryGetComponent(out Mods mods) ? mods.ItemRarity.ToString() : null;

    public static string? NameOf(MonsterRarity rarity) => rarity switch
    {
        MonsterRarity.White => "Normal",
        MonsterRarity.Magic => "Magic",
        MonsterRarity.Rare => "Rare",
        MonsterRarity.Unique => "Unique",
        _ => null
    };
}

/// <summary>Reading an item for a filter is slow, and an item on the ground does not change, so each is read once.</summary>
internal sealed class ItemDataCache(GameController gameController)
{
    private const int MostItems = 1000;

    private readonly Dictionary<(uint Id, long Address), ItemData> _items = [];

    public void Clear() => _items.Clear();

    public ItemData? Get(Entity ground, Entity item)
    {
        if (_items.TryGetValue((ground.Id, item.Address), out ItemData? data))
            return data;
        if (_items.Count >= MostItems)
            _items.Clear();
        try
        {
            return _items[(ground.Id, item.Address)] = new ItemData(item, ground, gameController);
        }
        catch (Exception)
        {
            return null;
        }
    }
}

internal sealed class CompiledFilter : IItemFilter
{
    private readonly Func<ItemData, bool> _matches = _ => false;

    public string? Error { get; }

    private CompiledFilter(Func<ItemData, bool> matches) => _matches = matches;

    private CompiledFilter(string error) => Error = error;

    public static CompiledFilter FromQuery(string query)
    {
        try
        {
            ItemQuery compiled = ItemQuery.Load(query);
            return compiled.FailedToCompile ? new CompiledFilter(compiled.Error ?? "The filter does not compile") : new CompiledFilter(compiled.Matches);
        }
        catch (Exception e)
        {
            return new CompiledFilter(e.Message);
        }
    }

    public static CompiledFilter FromFile(string file)
    {
        try
        {
            ItemFilter compiled = ItemFilter.LoadFromPath(file);
            string[] errors = [.. compiled.Queries.Where(query => query.Item1.FailedToCompile).Select(query => query.Item1.Error)];
            return errors.Length > 0 ? new CompiledFilter(errors[0] ?? "The filter does not compile") : new CompiledFilter(compiled.Matches);
        }
        catch (Exception e)
        {
            return new CompiledFilter(e.Message);
        }
    }

    public bool Matches(ItemData item)
    {
        try
        {
            return _matches(item);
        }
        catch (Exception)
        {
            return false;
        }
    }
}
