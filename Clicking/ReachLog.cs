using System.Globalization;

namespace SimpleClickIt.Clicking;

/// <summary>
/// Writes down what happens after each click: how far away the target was, and when the character walks or starts to interact. It is
/// there to find out from how far away the game lets the player interact, which it does not tell anywhere. Off until its hotkey is pressed.
/// </summary>
internal sealed class ReachLog(GameController gameController, SimpleClickItSettings settings, string folder, Action<string> logError)
{
    private const int FollowMs = 3_000;
    private const int MostGridSteps = 200;

    private const string Columns = "Click,Ms,Event,Type,Path,RenderName,ClickOn,DistancePlayer,Player.GridPos,GridPos,Player.Positioned.Size,Positioned.Size,"
        + "Render.Bounds,Render.InteractCenter,Pos,Action,CurrentAction.Skill.Name,CurrentAction.Target.Id,Id,isMoving,IsTargetable,IsOpened,isTargeted,"
        + "Currency,Count,Aims,Reason,PathfindingValues,TerrainTargetingValues,TextureNames";

    /// <summary>A click that is still being followed.</summary>
    private sealed record Click(int Number, long At, ClickTarget Target, string Type, string Path, string Name,
        string? Currency, Func<int?>? Count)
    {
        public int? FirstCount { get; } = Count?.Invoke();
        public string? LastState { get; set; }
        public List<string> Lines { get; } = [];
    }

    private readonly ToggleKey _key = new();
    private readonly List<Click> _following = [];
    private string? _file;
    private int _clicks;

    /// <summary>For the screen, or null while it is off.</summary>
    public string? Status => _file != null ? $"Reach log: {_clicks} clicks" : null;

    /// <summary>Call this every frame.</summary>
    public void Update()
    {
        bool on = _key.Update(HeldKey.IsDown(settings.ReachLogKey), gameController.Window.IsForeground());
        if (on && _file == null)
        {
            (_file, _clicks) = (Path.Combine(folder, $"reach-{DateTime.Now:yyyyMMdd-HHmmss}.csv"), 0);
            Write([Columns]);
        }
        else if (!on && _file != null)
            Stop();

        foreach (Click click in _following.ToArray())
        {
            string? end = Environment.TickCount64 - click.At >= FollowMs ? "Timeout" : Follow(click);
            if (end != null)
                Finish(click, end);
        }
    }

    /// <param name="currency">For a click on a currency button: which one.</param>
    /// <param name="count">How many of it are in the inventory.</param>
    public void Clicked(ClickTarget target, ClickAttempt attempt, string? currency = null, Func<int?>? count = null)
    {
        if (_file == null)
            return;
        // Clicking the same thing again before it reacted starts over.
        if (_following.Find(other => other.Target.Id == target.Id) is { } last)
            Finish(last, "ClickedAgain");
        try
        {
            Entity thing = target.Entity;
            Entity item = thing.TryGetComponent(out WorldItem worldItem) && worldItem.ItemEntity is { Path: not null } inside ? inside : thing;
            Click click = new(++_clicks, Environment.TickCount64, target, thing.Type.ToString(), item.Path ?? "", thing.RenderName ?? "", currency, count);
            _following.Add(click);
            Add(click, "Clicked", attempt);
            click.Lines[^1] += "," + Surroundings(click);
        }
        catch (Exception)
        {
            // The target was gone at once, so there is nothing to follow.
        }
    }

    /// <summary>For when the mouse went to something, but nothing was clicked.</summary>
    public void Failed(ClickTarget target, ClickAttempt attempt, string? currency = null)
    {
        if (_file == null)
            return;
        try
        {
            Entity thing = target.Entity;
            Click click = new(0, Environment.TickCount64, target, thing.Type.ToString(), thing.Path ?? "", thing.RenderName ?? "", currency, null);
            Add(click, attempt.Result.ToString(), attempt);
            Write(click.Lines);
        }
        catch (Exception)
        {
            // The target is gone, so there is nothing to write down.
        }
    }

    /// <summary>Writes what is still being followed. Call this when the area changes or the plugin closes.</summary>
    public void Flush()
    {
        foreach (Click click in _following.ToArray())
            Finish(click, "Stopped");
    }

    private void Stop()
    {
        Flush();
        _file = null;
    }

    /// <summary>Adds a line when something changed. Returns how it ended, or null while it goes on.</summary>
    private string? Follow(Click click)
    {
        try
        {
            Entity thing = click.Target.Entity;
            if (!thing.IsValid || thing.Id != click.Target.Id)
                return "Gone";
            if (State(click) != click.LastState)
                Add(click, "Changed");
            if (click.Count?.Invoke() < click.FirstCount)
                return "Used";
            return thing.IsOpened ? "Opened" : null;
        }
        catch (Exception)
        {
            return "Unreadable";
        }
    }

    private string State(Click click)
    {
        Entity thing = click.Target.Entity;
        Actor? actor = gameController.Player.GetComponent<Actor>();
        return Row(actor?.Action, actor?.CurrentAction?.Skill?.Name, actor?.CurrentAction?.Target?.Id, thing.Id, actor?.isMoving, thing.IsTargetable, thing.IsOpened,
            thing.GetComponent<Targetable>()?.isTargeted, click.Currency, click.Count?.Invoke());
    }

    private void Add(Click click, string name, ClickAttempt? attempt = null)
    {
        Entity thing = click.Target.Entity, player = gameController.Player;
        click.LastState = State(click);
        Render? render = thing.GetComponent<Render>();
        string line = string.Join(',', Start(click, name), Row(click.Target.Entry.ClickOn, thing.DistancePlayer, player.GridPos, thing.GridPos,
            player.GetComponent<Positioned>()?.Size, thing.GetComponent<Positioned>()?.Size, render?.Bounds, render?.InteractCenter, thing.Pos), click.LastState);
        click.Lines.Add(attempt is { } made ? $"{line},{Row(made.Aims, made.Reason)}" : line);
    }

    /// <summary>What lies between the player and the target, and what its label is made of.</summary>
    private string Surroundings(Click click)
    {
        Vector2 from = gameController.Player.GridPos, to = click.Target.Entity.GridPos;
        IngameData data = gameController.IngameState.Data;
        return Row(ValuesBetween(from, to, data.GetPathfindingValueAt), ValuesBetween(from, to, data.GetTerrainTargetingValueAt),
            click.Target is { IsItem: false, Label.Label: { } label } ? string.Join('|', LabelReader.Textures(label)) : "");
    }

    private void Finish(Click click, string end)
    {
        _following.Remove(click);
        string line = Start(click, end);
        try
        {
            // Where the player ended up, also when the target is gone.
            line += $",,,{Row(gameController.Player.GridPos)}";
        }
        catch (Exception)
        {
            // Between two areas there is no player.
        }
        Write([.. click.Lines, line]);
    }

    private static string Start(Click click, string name) => Row(click.Number, Environment.TickCount64 - click.At, name, click.Type, click.Path, click.Name);

    /// <summary>The value of each grid cell on a straight line, from the first point to the second.</summary>
    internal static string ValuesBetween(Vector2 from, Vector2 to, Func<Vector2, int> read)
    {
        int steps = Math.Clamp((int)MathF.Ceiling(Vector2.Distance(from, to)), 1, MostGridSteps);
        return string.Join(' ', Enumerable.Range(0, steps + 1).Select(step => read(Vector2.Lerp(from, to, step / (float)steps))));
    }

    internal static string Row(params ReadOnlySpan<object?> values)
    {
        List<string> cells = [];
        foreach (object? value in values)
        {
            string text = value switch
            {
                Vector2 at => string.Create(CultureInfo.InvariantCulture, $"{at.X:0.##} {at.Y:0.##}"),
                Vector3 at => string.Create(CultureInfo.InvariantCulture, $"{at.X:0.##} {at.Y:0.##} {at.Z:0.##}"),
                float number => number.ToString("0.##", CultureInfo.InvariantCulture),
                _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""
            };
            cells.Add(text.AsSpan().IndexOfAny(",\"\r\n") >= 0 ? $"\"{text.Replace("\"", "\"\"")}\"" : text);
        }
        return string.Join(',', cells);
    }

    private void Write(IEnumerable<string> lines)
    {
        if (_file == null)
            return;
        try
        {
            Directory.CreateDirectory(folder);
            File.AppendAllLines(_file, lines);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logError($"The reach log was not written: {e.Message}");
        }
    }
}
