using Newtonsoft.Json;

namespace SimpleClickIt.Tests;

[TestClass]
public sealed class MechanicStoreTests
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"SimpleClickItTests-{Guid.NewGuid():N}");
    private long _now;

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    private MechanicStore Open() => new(_folder, () => _now);

    private string FileOf(string id) => Path.Combine(_folder, "mechanics", $"{id}.json");

    [TestMethod]
    public void WithoutAFolderTheDefaultsAreWrittenAsOneFileEach()
    {
        MechanicStore store = Open();
        Directory.GetFiles(store.MechanicsFolder).Select(Path.GetFileNameWithoutExtension)
            .Should().BeEquivalentTo(DefaultMechanics.Create().Select(mechanic => mechanic.Id));
        JsonConvert.SerializeObject(Open().Mechanics).Should().Be(JsonConvert.SerializeObject(DefaultMechanics.Create()));
    }

    [TestMethod]
    public void AnExistingFolderIsReadAsItIs()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "mechanics"));
        Open().Mechanics.Should().BeEmpty();
        File.WriteAllText(FileOf("mine"), """{ "Entries": [ { "Paths": [ "a", null ] }, null ] }""");
        MechanicStore store = Open();
        store.Problems.Should().BeEmpty();
        Mechanic mine = store.Mechanics.Should().ContainSingle().Subject;
        (mine.Id, mine.Name).Should().Be(("mine", "mine"));
        mine.Entries.Should().ContainSingle().Which.Paths.Should().Equal("a");
    }

    [TestMethod]
    public void ChangesAreWrittenOnceTheyStop()
    {
        MechanicStore store = Open();
        Mechanic doors = store.Mechanics.Single(mechanic => mechanic.Id == "doors");
        doors.Name = "Gates";
        store.MarkChanged(doors);
        store.SaveWhenIdle();
        File.ReadAllText(FileOf("doors")).Should().NotContain("Gates");
        _now += 1_000;
        store.SaveWhenIdle();
        Open().Mechanics.Single(mechanic => mechanic.Id == "doors").Name.Should().Be("Gates");
    }

    [TestMethod]
    public void ABrokenFileIsReportedAndKept()
    {
        Open();
        File.WriteAllText(FileOf("doors"), "{ broken");
        MechanicStore store = Open();
        store.Problems.Should().ContainSingle().Which.Should().Contain("doors.json");
        store.Mechanics.Should().NotContain(mechanic => mechanic.Id == "doors");
        store.Add("Doors").Id.Should().Be("doors-2");
        store.ResetPriorities();
        store.SaveNow();
        File.ReadAllText(FileOf("doors")).Should().Be("{ broken");
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ABrokenFileIsMovedAsideBeforeItIsReplaced(bool byProfile)
    {
        Open().SaveProfile("All");
        File.WriteAllText(FileOf("doors"), "{ broken");
        MechanicStore store = Open();
        if (byProfile)
            store.LoadProfile("All", out _).Should().BeTrue();
        else
            store.ResetToDefaults();
        store.SaveNow();
        Open().Mechanics.Should().HaveCount(DefaultMechanics.Create().Count);
        string kept = Directory.GetFiles(store.MechanicsFolder, "doors.json.*.bak").Should().ContainSingle().Subject;
        File.ReadAllText(kept).Should().Be("{ broken");
    }

    [TestMethod]
    public void PrioritiesHaveNoGapsOrDoublesAfterDeletingAndAdding()
    {
        MechanicStore store = Open();
        store.Delete(store.Mechanics[3]);
        Mechanic added = store.Add("Extra");
        store.Mechanics.Select(mechanic => mechanic.Priority).Should().Equal(Enumerable.Range(0, store.Mechanics.Count));
        store.SwapPriority(store.Mechanics[^2], added);
        store.Mechanics[^2].Should().BeSameAs(added);
        store.SaveNow();
        Open().Mechanics.Select(mechanic => mechanic.Id).Should().Equal(store.Mechanics.Select(mechanic => mechanic.Id));
    }

    [TestMethod]
    public void AddedMechanicsSurviveAReloadAndAResetAndCanBeDeleted()
    {
        MechanicStore store = Open();
        store.Add("My Mechanic!");
        store.Add("My Mechanic!");
        store.SaveNow();
        store.Load();
        store.Mechanics.TakeLast(2).Select(mechanic => mechanic.Id).Should().Equal("my-mechanic", "my-mechanic-2");

        store.Mechanics.Single(mechanic => mechanic.Id == "doors").Entries.Clear();
        store.ResetToDefaults();
        store.Mechanics.Single(mechanic => mechanic.Id == "doors").Entries.Should().NotBeEmpty();
        Mechanic mine = store.Mechanics.Single(mechanic => mechanic.Id == "my-mechanic");
        store.Delete(mine);
        File.Exists(FileOf("my-mechanic")).Should().BeFalse();
        store.SaveNow();
        Open().Mechanics.Should().NotContain(mechanic => mechanic.Id == "my-mechanic").And.Contain(mechanic => mechanic.Id == "my-mechanic-2");
    }

    [TestMethod]
    public void PrioritiesSwapPersistAndReset()
    {
        MechanicStore store = Open();
        string[] order = [.. store.Mechanics.Select(mechanic => mechanic.Id)];
        store.SwapPriority(store.Mechanics[0], store.Mechanics[1]);
        store.SaveNow();
        store = Open();
        store.Mechanics.Select(mechanic => mechanic.Id).Should().Equal([order[1], order[0], .. order[2..]]);
        store.ResetPriorities();
        store.Mechanics.Select(mechanic => mechanic.Id).Should().Equal(order);
    }

    [TestMethod]
    public void AProfileComesBackAsItWasAndTheReplacedOneIsKept()
    {
        MechanicStore store = Open();
        store.SaveProfile("Mapping").Should().BeTrue();
        string saved = store.Export("x");
        store.Add("Extra");
        store.Delete(store.Mechanics.Single(mechanic => mechanic.Id == "doors"));

        store.LoadProfile("Mapping", out _).Should().BeTrue();
        store.Export("x").Should().Be(saved);
        File.Exists(FileOf("extra")).Should().BeFalse();
        JsonConvert.SerializeObject(Open().Mechanics).Should().Be(JsonConvert.SerializeObject(store.Mechanics));

        store.LoadProfile(MechanicStore.ReplacedProfileName, out _).Should().BeTrue();
        store.Mechanics.Should().Contain(mechanic => mechanic.Id == "extra").And.NotContain(mechanic => mechanic.Id == "doors");

        // The two have traded places, so nothing is lost either way.
        store.LoadProfile(MechanicStore.ReplacedProfileName, out _).Should().BeTrue();
        store.Mechanics.Should().Contain(mechanic => mechanic.Id == "doors").And.NotContain(mechanic => mechanic.Id == "extra");
    }

    [DataTestMethod]
    [DataRow("Act 1")]
    [DataRow("act 1")]
    [DataRow("Act 1.")]
    [DataRow("Act: 1")]
    [DataRow(MechanicStore.ReplacedProfileName)]
    [DataRow("?")]
    public void ANewProfileNeverReplacesOne(string name)
    {
        MechanicStore store = Open();
        store.SaveNewProfile("Act 1").Should().BeTrue();
        string file = Path.Combine(store.ProfilesFolder, "Act 1.json"), saved = File.ReadAllText(file);
        store.Mechanics[0].Name = "Changed";
        store.CheckNewProfile(name).Problem.Should().NotBeNull();
        store.SaveNewProfile(name).Should().BeFalse();
        File.ReadAllText(file).Should().Be(saved);
        store.ProfileNames.Should().Equal("Act 1");
        store.CheckNewProfile("Act: 2.").Should().Be(("Act 2", null));
    }

    [TestMethod]
    public void SettingsOfOlderVersionsAreIgnored()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "mechanics"));
        File.WriteAllText(FileOf("mine"), """{ "Name": "Mine", "IgnoreDistance": true, "IgnoreDistanceWithin": 100, "Entries": [ { "Paths": [ "a" ], "WaitForDrops": true, "LazyReclickSeconds": 10 } ] }""");
        MechanicStore store = Open();
        store.Problems.Should().BeEmpty();
        store.Mechanics.Single().Entries.Single().LazyReclickSeconds.Should().Be(10);
    }

    [TestMethod]
    public void AnImportIsSavedAsANewProfileAndChangesNothingYet()
    {
        MechanicStore store = Open();
        string exported = store.Export("Shared");
        store.Delete(store.Mechanics[0]);
        int count = store.Mechanics.Count;
        store.Import(exported, out _).Should().Be("Shared");
        store.Import(exported, out _).Should().Be("Shared (2)");
        store.ProfileNames.Should().BeEquivalentTo("Shared", "Shared (2)");
        store.Mechanics.Should().HaveCount(count);
        store.LoadProfile("Shared", out _).Should().BeTrue();
        store.Mechanics.Should().HaveCount(count + 1);
    }

    [DataTestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("hello")]
    [DataRow("[]")]
    [DataRow("{}")]
    [DataRow("{ \"Mechanics\": [ null ] }")]
    public void TextThatIsNoProfileIsRefused(string? text)
    {
        MechanicStore store = Open();
        store.Import(text, out string problem).Should().BeNull();
        problem.Should().NotBeEmpty();
        store.ProfileNames.Should().BeEmpty();
    }

    [TestMethod]
    public void AnImportCannotWriteOutsideOfItsFolders()
    {
        MechanicStore store = Open();
        const string text = """{ "Name": "../../evil", "Mechanics": [ { "Id": "../../evil", "Name": "a" }, { "Id": "EVIL", "Name": "b" }, { "Id": "CON:/x" } ] }""";
        string name = store.Import(text, out _)!;
        store.LoadProfile(name, out _).Should().BeTrue();
        store.Mechanics.Select(mechanic => mechanic.Id).Should().OnlyHaveUniqueItems().And.OnlyContain(id => id.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'));
        Directory.GetFiles(_folder).Should().BeEmpty();
        Directory.GetFiles(store.MechanicsFolder).Should().HaveCount(3);
    }
}
