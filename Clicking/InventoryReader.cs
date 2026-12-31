namespace SimpleClickIt.Clicking;

/// <summary>What is in the player's inventory, and whether something more fits in it.</summary>
internal sealed class InventoryReader(GameController gameController)
{
    private const int RefreshMs = 100;

    private ServerInventory? _inventory;
    private bool[,] _taken = new bool[0, 0];
    private long _refreshedAt = long.MinValue / 2;

    /// <summary>An inventory or item that cannot be read counts as having room, since the game refuses what does not fit anyway.</summary>
    public bool Fits(Entity item)
    {
        try
        {
            if (item.Path.Contains("Items/Gold/", StringComparison.OrdinalIgnoreCase) || item.Path.Contains("GoldCoin", StringComparison.OrdinalIgnoreCase))
                return true;
            Refresh();
            if (_inventory == null || !item.TryGetComponent(out Base shape))
                return true;
            return HasRoom(_taken, shape.ItemCellsSizeX, shape.ItemCellsSizeY) || StacksOnto(item);
        }
        catch (Exception)
        {
            return true;
        }
    }

    /// <summary>How many of an item there are, over all stacks, or null when the inventory cannot be read.</summary>
    /// <param name="path">The whole path, because the paths of other orbs can start with the same text.</param>
    public int? Count(string path)
    {
        try
        {
            Refresh();
            return _inventory?.Items?.Where(item => item?.Path == path).Sum(item => item.TryGetComponent(out Stack stack) ? stack.Size : 1);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private ServerInventory? Read() => gameController.IngameState?.ServerData?.PlayerInventories is { Count: > 0 } inventories ? inventories[0].Inventory : null;

    private void Refresh()
    {
        if (Environment.TickCount64 - _refreshedAt < RefreshMs)
            return;
        _refreshedAt = Environment.TickCount64;
        _inventory = Read() is { Columns: > 0, Rows: > 0 } inventory ? inventory : null;
        if (_inventory == null)
            return;
        _taken = new bool[_inventory.Columns, _inventory.Rows];
        foreach (var slot in _inventory.InventorySlotItems)
        {
            for (int x = Math.Max(0, slot.PosX); x < Math.Min(_inventory.Columns, slot.PosX + slot.SizeX); x++)
            {
                for (int y = Math.Max(0, slot.PosY); y < Math.Min(_inventory.Rows, slot.PosY + slot.SizeY); y++)
                    _taken[x, y] = true;
            }
        }
    }

    /// <summary>Whether at least a part of it goes onto a stack that is already there.</summary>
    private bool StacksOnto(Entity item)
        => item.HasComponent<Stack>() && _inventory!.Items.Any(held => held.Path == item.Path && held.TryGetComponent(out Stack other)
            && other.Info != null && other.Size < other.Info.MaxStackSize);

    internal static bool HasRoom(bool[,] taken, int width, int height)
    {
        for (int x = 0; x + width <= taken.GetLength(0); x++)
        {
            for (int y = 0; y + height <= taken.GetLength(1); y++)
            {
                if (IsFree(x, y))
                    return true;
            }
        }
        return false;

        bool IsFree(int left, int top)
        {
            for (int x = left; x < left + width; x++)
            {
                for (int y = top; y < top + height; y++)
                {
                    if (taken[x, y])
                        return false;
                }
            }
            return true;
        }
    }
}
