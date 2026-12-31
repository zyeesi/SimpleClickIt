using System.Text;

namespace SimpleClickIt.Mechanics;

/// <summary>
/// The mechanics and their files: one JSON file each in the mechanics folder, plus whole setups in the profiles folder. A file
/// that cannot be read is reported, and moved aside before anything else is written in its place.
/// </summary>
internal sealed class MechanicStore
{
    private const int SaveDelayMs = 500;
    private const string Extension = ".json";

    /// <summary>Loading a profile replaces every mechanic, so what was there before is kept under this name.</summary>
    public const string ReplacedProfileName = "Before last load";

    private static readonly JsonSerializerSettings Json = new() { Formatting = Formatting.Indented };

    private readonly Func<long> _clock;
    private readonly HashSet<string> _changedIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _unreadableIds = new(StringComparer.OrdinalIgnoreCase);
    private long _saveAt;
    private List<string>? _profileNames;

    public string MechanicsFolder { get; }
    public string ProfilesFolder { get; }

    /// <summary>In priority order.</summary>
    public List<Mechanic> Mechanics { get; private set; } = [];

    /// <summary>Goes up with every change, so that what was built from the mechanics knows when to rebuild.</summary>
    public int Revision { get; private set; }

    /// <summary>What went wrong with the files, for the settings menu.</summary>
    public List<string> Problems { get; } = [];

    public MechanicStore(string configFolder, Func<long>? clock = null)
    {
        _clock = clock ?? (() => Environment.TickCount64);
        MechanicsFolder = Path.Combine(configFolder, "mechanics");
        ProfilesFolder = Path.Combine(configFolder, "profiles");
        Load();
    }

    /// <summary>Reads the folder again. Without a mechanics folder, one is made with the default mechanics.</summary>
    public void Load()
    {
        SaveNow();
        Problems.Clear();
        _unreadableIds.Clear();
        if (!Directory.Exists(MechanicsFolder))
        {
            Mechanics = DefaultMechanics.Create();
            MarkAllChanged();
            SaveNow();
            return;
        }

        string[] files = [];
        try
        {
            files = Directory.GetFiles(MechanicsFolder, "*" + Extension);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Problems.Add($"The mechanics folder was not read: {e.Message}");
        }

        List<Mechanic> mechanics = [];
        foreach (string file in files.Order(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                if (JsonConvert.DeserializeObject<Mechanic>(File.ReadAllText(file), Json) is not { } mechanic)
                    throw new JsonException("the file is empty");
                // The file name is the identity, which keeps it unique even for a copied file.
                mechanic.Id = Path.GetFileNameWithoutExtension(file);
                Repair(mechanic);
                mechanics.Add(mechanic);
            }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
            {
                _unreadableIds.Add(Path.GetFileNameWithoutExtension(file));
                Problems.Add($"{Path.GetFileName(file)} was not loaded: {e.Message}");
            }
        }

        Mechanics = InPriorityOrder(mechanics);
        Renumber();
        Revision++;
    }

    public void MarkChanged(Mechanic mechanic)
    {
        _changedIds.Add(mechanic.Id);
        _saveAt = _clock() + SaveDelayMs;
        Revision++;
    }

    /// <summary>Writes changes once there has been no new one for a moment. Call it every frame.</summary>
    public void SaveWhenIdle()
    {
        if (_changedIds.Count > 0 && _clock() >= _saveAt)
            SaveNow();
    }

    public void SaveNow()
    {
        foreach (string id in _changedIds.ToList())
        {
            if (Mechanics.Find(mechanic => SameId(mechanic.Id, id)) is { } mechanic && !TryWriteMechanic(id, mechanic))
            {
                // Try again later instead of losing the change.
                _saveAt = _clock() + 10 * SaveDelayMs;
                continue;
            }
            _changedIds.Remove(id);
        }
    }

    public Mechanic Add(string name)
    {
        Mechanic mechanic = new() { Id = NewId(name, id => Mechanics.Exists(other => SameId(other.Id, id)) || File.Exists(FileOf(id))), Name = name, Priority = Mechanics.Count };
        Mechanics.Add(mechanic);
        Renumber();
        MarkChanged(mechanic);
        return mechanic;
    }

    public void Delete(Mechanic mechanic)
    {
        if (!TryDelete(FileOf(mechanic.Id)))
            return;
        Mechanics.Remove(mechanic);
        _changedIds.Remove(mechanic.Id);
        Renumber();
        Revision++;
    }

    /// <summary>Moves a mechanic one place up or down the priority list, past its neighbour there.</summary>
    public void SwapPriority(Mechanic a, Mechanic b)
    {
        int first = Mechanics.IndexOf(a), second = Mechanics.IndexOf(b);
        if (first < 0 || second < 0)
            return;
        (Mechanics[first], Mechanics[second]) = (b, a);
        Renumber();
    }

    /// <summary>Puts the default mechanics back as they were made, and leaves the user's own ones alone.</summary>
    public void ResetToDefaults()
    {
        List<Mechanic> defaults = DefaultMechanics.Create();
        List<Mechanic> own = [.. Mechanics.Where(mechanic => !defaults.Exists(other => SameId(other.Id, mechanic.Id)))];
        Mechanics = InPriorityOrder([.. defaults, .. own.Select((mechanic, i) => WithPriority(mechanic, defaults.Count + i))]);
        Renumber();
        MarkAllChanged();
    }

    public void ResetPriorities()
    {
        Dictionary<string, Mechanic> defaults = DefaultMechanics.Create().ToDictionary(mechanic => mechanic.Id, StringComparer.OrdinalIgnoreCase);
        foreach (Mechanic mechanic in Mechanics)
        {
            Mechanic source = defaults.GetValueOrDefault(mechanic.Id) ?? new Mechanic { Priority = defaults.Count + mechanic.Priority };
            mechanic.Priority = source.Priority;
        }
        Mechanics = InPriorityOrder(Mechanics);
        Renumber();
        MarkAllChanged();
    }

    public IReadOnlyList<string> ProfileNames => _profileNames ??= ReadProfileNames();

    public void RefreshProfiles() => _profileNames = null;

    public string Export(string name) => JsonConvert.SerializeObject(new MechanicProfile { Name = name, Mechanics = Mechanics }, Json);

    /// <summary>The name that a new profile will really get, and why it cannot be saved under it, or null.</summary>
    public (string Name, string? Problem) CheckNewProfile(string name)
    {
        string clean = CleanFileName(name);
        return (clean, clean.Length == 0 ? "That name has no characters that a file name can have."
            : string.Equals(clean, ReplacedProfileName, StringComparison.OrdinalIgnoreCase) ? $"\"{ReplacedProfileName}\" is overwritten each time a profile is loaded."
            : ProfileNames.Contains(clean, StringComparer.OrdinalIgnoreCase) || File.Exists(ProfileFile(clean)) ? $"There already is a profile \"{clean}\"."
            : null);
    }

    /// <summary>Saves the current mechanics as a new profile. One that exists is never replaced.</summary>
    public bool SaveNewProfile(string name) => CheckNewProfile(name).Problem == null && SaveProfile(name);

    /// <summary>Saves the current mechanics as a profile, over the one that may already have this name.</summary>
    public bool SaveProfile(string name)
    {
        name = CleanFileName(name);
        bool saved = name.Length > 0 && TryWrite(ProfileFile(name), new MechanicProfile { Name = name, Mechanics = Mechanics });
        RefreshProfiles();
        return saved;
    }

    /// <summary>Saves an exported setup as a new profile, without using it yet. Returns its name, or null with the reason.</summary>
    public string? Import(string? text, out string problem)
    {
        if (ParseProfile(text, out problem) is not { } profile)
            return null;
        string wanted = CleanFileName(profile.Name) is { Length: > 0 } clean ? clean : "Imported";
        string name = wanted;
        for (int i = 2; File.Exists(ProfileFile(name)); i++)
            name = $"{wanted} ({i})";
        profile.Name = name;
        bool saved = TryWrite(ProfileFile(name), profile);
        RefreshProfiles();
        problem = saved ? "" : "the profile could not be saved";
        return saved ? name : null;
    }

    /// <summary>Replaces every mechanic with those of a profile.</summary>
    public bool LoadProfile(string name, out string problem)
    {
        string text;
        try
        {
            text = File.ReadAllText(ProfileFile(CleanFileName(name)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            problem = e.Message;
            return false;
        }

        if (ParseProfile(text, out problem) is not { } profile)
            return false;
        if (!SaveProfile(ReplacedProfileName))
        {
            problem = "the current mechanics could not be backed up first";
            return false;
        }

        foreach (Mechanic mechanic in Mechanics.Where(old => !profile.Mechanics.Exists(mechanic => SameId(mechanic.Id, old.Id))))
            TryDelete(FileOf(mechanic.Id));
        _changedIds.Clear();
        Mechanics = InPriorityOrder(profile.Mechanics);
        Renumber();
        MarkAllChanged();
        SaveNow();
        return true;
    }

    public void DeleteProfile(string name)
    {
        TryDelete(ProfileFile(CleanFileName(name)));
        RefreshProfiles();
    }

    private MechanicProfile? ParseProfile(string? text, out string problem)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(text) && JsonConvert.DeserializeObject<MechanicProfile>(text, Json) is { Mechanics.Count: > 0 } profile)
            {
                // The ids become file names, so they cannot be taken as they are.
                List<Mechanic> mechanics = [];
                foreach (Mechanic mechanic in profile.Mechanics.Where(mechanic => mechanic != null))
                {
                    mechanic.Id = NewId(string.IsNullOrWhiteSpace(mechanic.Id) ? mechanic.Name : mechanic.Id,
                        id => mechanics.Exists(other => SameId(other.Id, id)));
                    Repair(mechanic);
                    mechanics.Add(mechanic);
                }
                profile.Mechanics = mechanics;
                profile.Name ??= "";
                problem = "";
                if (mechanics.Count > 0)
                    return profile;
            }
            problem = "there are no mechanics in it";
        }
        catch (JsonException e)
        {
            problem = e.Message;
        }
        return null;
    }

    private List<string> ReadProfileNames()
    {
        try
        {
            return Directory.Exists(ProfilesFolder)
                ? [.. Directory.EnumerateFiles(ProfilesFolder, "*" + Extension).Select(file => Path.GetFileNameWithoutExtension(file)!).Order(StringComparer.OrdinalIgnoreCase)]
                : [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private void MarkAllChanged() => Mechanics.ForEach(MarkChanged);

    /// <summary>Numbers the priorities by the order of the list, without gaps or doubles.</summary>
    private void Renumber()
    {
        for (int i = 0; i < Mechanics.Count; i++)
        {
            if (Mechanics[i].Priority == i)
                continue;
            Mechanics[i].Priority = i;
            MarkChanged(Mechanics[i]);
        }
    }

    private static List<Mechanic> InPriorityOrder(IEnumerable<Mechanic> mechanics)
        => [.. mechanics.OrderBy(mechanic => mechanic.Priority).ThenBy(mechanic => mechanic.Name, StringComparer.OrdinalIgnoreCase)];

    private static Mechanic WithPriority(Mechanic mechanic, int priority)
    {
        mechanic.Priority = priority;
        return mechanic;
    }

    /// <summary>A hand-written file may leave things out or set them to null.</summary>
    private static void Repair(Mechanic mechanic)
    {
        if (string.IsNullOrWhiteSpace(mechanic.Name))
            mechanic.Name = mechanic.Id;
        mechanic.Entries = [.. (mechanic.Entries ?? []).Where(entry => entry != null)];
        foreach (MechanicEntry entry in mechanic.Entries)
        {
            entry.Name ??= "";
            entry.Paths = [.. (entry.Paths ?? []).Where(path => path != null)];
            entry.Rarity?.RemoveAll(rarity => rarity == null);
        }
    }

    private static bool SameId(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static string NewId(string? name, Func<string, bool> isTaken)
    {
        StringBuilder id = new();
        foreach (char c in (name ?? "").ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(c))
                id.Append(c);
            else if (id.Length > 0 && id[^1] != '-')
                id.Append('-');
        }

        string wanted = id.ToString().Trim('-');
        wanted = wanted.Length switch { 0 => "mechanic", > 60 => wanted[..60], _ => wanted };
        string unique = wanted;
        for (int i = 2; isTaken(unique); i++)
            unique = $"{wanted}-{i}";
        return unique;
    }

    private static string CleanFileName(string? name)
        => string.Concat((name ?? "").Where(c => !Path.GetInvalidFileNameChars().Contains(c))).Trim(' ', '.');

    private string FileOf(string id) => Path.Combine(MechanicsFolder, id + Extension);

    private string ProfileFile(string name) => Path.Combine(ProfilesFolder, name + Extension);

    private bool TryWriteMechanic(string id, Mechanic mechanic)
    {
        string file = FileOf(id);
        if (_unreadableIds.Contains(id))
        {
            try
            {
                if (File.Exists(file))
                    File.Move(file, $"{file}.{DateTime.Now:yyyyMMdd-HHmmss}.bak", overwrite: true);
                _unreadableIds.Remove(id);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Report($"{Path.GetFileName(file)} was not saved: {e.Message}");
                return false;
            }
        }
        return TryWrite(file, mechanic);
    }

    private bool TryWrite(string file, object content)
    {
        // Through a second file, so that a crash half way does not leave a broken one.
        string unfinished = file + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(unfinished, JsonConvert.SerializeObject(content, Json));
            File.Move(unfinished, file, overwrite: true);
            Problems.RemoveAll(problem => problem.StartsWith($"{Path.GetFileName(file)} was not saved", StringComparison.Ordinal));
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Report($"{Path.GetFileName(file)} was not saved: {e.Message}");
            return false;
        }
    }

    private bool TryDelete(string file)
    {
        try
        {
            if (File.Exists(file))
                File.Delete(file);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Report($"{Path.GetFileName(file)} was not deleted: {e.Message}");
            return false;
        }
    }

    private void Report(string problem)
    {
        if (!Problems.Contains(problem))
            Problems.Add(problem);
    }
}
