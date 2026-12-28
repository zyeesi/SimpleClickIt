namespace SimpleClickIt.Tests;

[TestClass]
public sealed class ClickPointTests
{
    private static readonly RectangleF Label = new(100, 100, 200, 30);

    private static Vector2? Pick(Vector2? mouse = null, Random? random = null, Func<Vector2, bool>? isClickable = null, params RectangleF[] covers)
        => ClickPoint.Pick(Label, covers, mouse, random, isClickable ?? (_ => true));

    [TestMethod]
    public void WithoutRandomItIsTheCentreOrTheSpotClosestToTheMouse()
    {
        Pick().Should().Be(Label.Center);
        Pick(mouse: new Vector2(0, 115)).Should().Be(new Vector2(102, 115));
        Pick(mouse: new Vector2(150, 110)).Should().Be(new Vector2(150, 110));
    }

    [TestMethod]
    public void RandomPointsVaryAndStayOnTheVisiblePart()
    {
        RectangleF cover = new(90, 90, 120, 60);
        Random random = new(1);
        HashSet<Vector2> points = [];
        for (int i = 0; i < 500; i++)
        {
            Vector2 point = Pick(random: random, covers: cover)!.Value;
            ClickPoint.Holds(Label, point).Should().BeTrue();
            ClickPoint.Holds(cover, point).Should().BeFalse();
            points.Add(point);
        }
        points.Should().HaveCountGreaterThan(400);
        points.Max(point => point.X).Should().BeGreaterThan(280);
    }

    [TestMethod]
    public void RandomPointsWithTheMouseNearbyStayOnItsSide()
    {
        Random random = new(1);
        Vector2[] points = [.. Enumerable.Range(0, 500).Select(_ => Pick(mouse: new Vector2(0, 115), random: random)!.Value)];
        points.Should().OnlyContain(point => point.X < 170);
        points.Distinct().Should().HaveCountGreaterThan(400);
    }

    [TestMethod]
    public void WithTheNearestSideCoveredItStaysCloseToTheNearestVisiblePart()
    {
        RectangleF cover = new(90, 90, 80, 60);
        Pick(mouse: new Vector2(0, 115), covers: cover)!.Value.X.Should().BeInRange(170, 185);
        Random random = new(1);
        for (int i = 0; i < 500; i++)
            Pick(mouse: new Vector2(0, 115), random: random, covers: cover)!.Value.X.Should().BeInRange(170, 220);
    }

    [TestMethod]
    public void ACoveredLabelHasNoPoint()
    {
        Pick(covers: new RectangleF(0, 0, 500, 500)).Should().BeNull();
        Pick(random: new Random(1), isClickable: _ => false).Should().BeNull();
    }

    [TestMethod]
    public void ACoveredCentreMovesToTheClosestFreeSpot()
    {
        Vector2 point = Pick(covers: new RectangleF(180, 100, 40, 30))!.Value;
        Math.Abs(point.X - 200).Should().BeInRange(20, 45);
    }

    [TestMethod]
    public void APointIsFreeOnlyWithNothingOverIt()
    {
        RectangleF[] covers = [new(180, 100, 40, 30)];
        ClickPoint.IsFree(new Vector2(150, 115), covers, _ => true).Should().BeTrue();
        ClickPoint.IsFree(new Vector2(200, 115), covers, _ => true).Should().BeFalse();
        ClickPoint.IsFree(new Vector2(150, 115), covers, _ => false).Should().BeFalse();
    }

    [TestMethod]
    public void EveryOverlappingLabelButItsOwnLiesOverAButton()
    {
        // The button sticks out below the text of its label, where another label overlaps only the button.
        LabelArea own = new(1, new RectangleF(100, 100, 200, 90));
        LabelArea over = new(2, new RectangleF(100, 160, 60, 30));
        LabelArea elsewhere = new(3, new RectangleF(500, 160, 60, 30));
        RectangleF button = new(110, 150, 100, 40);

        RectangleF[] covers = LabelArea.Over(button, [own, over, elsewhere], own.Address);
        covers.Should().Equal(over.Rect);
        Vector2 point = ClickPoint.Pick(button, covers, null, null, _ => true)!.Value;
        ClickPoint.Holds(button, point).Should().BeTrue();
        ClickPoint.Holds(over.Rect, point).Should().BeFalse();
        LabelArea.Over(own.Rect, [own, over, elsewhere], own: 0).Should().Equal(own.Rect, over.Rect);
    }
}

[TestClass]
public sealed class ClickOrderTests
{
    private static readonly ClickRank FarButImportant = new(0, false, 100);
    private static readonly ClickRank Close = new(5, false, 10);

    [TestMethod]
    public void EachPlaceOnTheListCountsAsDistance()
    {
        ClickOrder.Compare(Close, FarButImportant, 0).Should().BeNegative();
        ClickOrder.Compare(Close, FarButImportant, 100).Should().BePositive();
    }

    [TestMethod]
    public void IgnoringDistanceBeatsWhatIsLowerOnTheListOnly()
    {
        ClickRank shrine = new(2, true, 100);
        ClickOrder.Compare(shrine, Close, 0).Should().BeNegative();
        ClickOrder.Compare(Close, shrine, 0).Should().BePositive();
        ClickOrder.Compare(shrine, Close with { Priority = 1 }, 25).Should().BePositive();
        ClickOrder.Compare(shrine, new(3, true, 1), 25).Should().BeNegative();
    }
}

[TestClass]
public sealed class RetriesTests
{
    private const uint Id = 1, Other = 2;
    private readonly SimpleClickItSettings _settings = new();
    private readonly Retries _retries;

    public RetriesTests() => _retries = new Retries(_settings);

    [DataTestMethod]
    [DataRow(3, 2_000)]
    [DataRow(1, 500)]
    public void AfterTheLastTryItWaitsAndThenGetsAllTriesAgain(int tries, int waitMs)
    {
        (_settings.ClickTries.Value, _settings.RetryWaitMs.Value) = (tries, waitMs);
        long now = 0;
        for (int round = 0; round < 2; round++, now += waitMs)
        {
            _retries.IsWaiting(Id, now).Should().BeFalse();
            for (int i = 1; i <= tries; i++)
                _retries.Missed(Id, now).Should().Be(i == tries);
            _retries.IsWaiting(Id, now + waitMs - 1).Should().BeTrue();
            _retries.IsWaiting(Other, now).Should().BeFalse();
        }
    }

    [TestMethod]
    public void OnlyMissesInARowCount()
    {
        _retries.Missed(Id, 0);
        _retries.Missed(Id, 0);
        _retries.ForgetMisses();
        _retries.Missed(Id, 0);
        _retries.Missed(Id, 0).Should().BeFalse();
        _retries.Missed(Other, 0);
        _retries.Missed(Id, 0).Should().BeFalse();
    }

    [TestMethod]
    public void SomethingThatStaysAfterManyClicksWaitsToo()
    {
        long now = 0;
        for (; now < Retries.MostClickingMs; now += 100)
        {
            _retries.Clicked(Id, now);
            _retries.IsWaiting(Id, now).Should().BeFalse();
        }
        _retries.Clicked(Id, now);
        _retries.IsWaiting(Id, now).Should().BeTrue();
        _retries.IsWaiting(Id, now + _settings.RetryWaitMs.Value).Should().BeFalse();
    }
}

[TestClass]
public sealed class ToggleKeyTests
{
    [TestMethod]
    public void HoldingGoesWithTheKey()
    {
        ToggleKey key = new();
        key.Update(false, true, true).Should().BeTrue();
        key.Update(false, true, false).Should().BeFalse("the game is not in front");
        key.Update(false, false, true).Should().BeFalse();
    }

    [TestMethod]
    public void TogglingChangesOncePerPress()
    {
        ToggleKey key = new();
        bool[] down = [false, true, true, false, false, true, true, false];
        down.Select(isDown => key.Update(true, isDown, true)).Should().Equal(false, true, true, true, true, false, false, false);
    }

    [TestMethod]
    public void APressInAnotherProgramChangesNothing()
    {
        ToggleKey key = new();
        key.Update(true, false, true);
        key.Update(true, true, true).Should().BeTrue();
        key.Update(true, false, false).Should().BeTrue();
        key.Update(true, true, false).Should().BeTrue();
        key.Update(true, true, true).Should().BeTrue("the key was pressed elsewhere");
    }
}

[TestClass]
public sealed class DropWaitTests
{
    private readonly SimpleClickItSettings _settings = new();

    [TestMethod]
    public void ItemsWaitFromTheOpeningUntilNoNewOnesAppear()
    {
        DropWait wait = new(_settings);
        bool isOpen = false;
        wait.IsWaiting(0, 0).Should().BeFalse();
        wait.Clicked(() => isOpen, 0);
        wait.IsWaiting(0, 100).Should().BeFalse("the player is still on the way");
        isOpen = true;
        wait.IsWaiting(0, 1_000).Should().BeTrue();
        wait.IsWaiting(3, 1_400).Should().BeTrue();
        wait.IsWaiting(3, 1_800).Should().BeTrue();
        wait.IsWaiting(3, 1_900).Should().BeFalse();
        wait.IsWaiting(4, 1_950).Should().BeFalse();
    }

    [TestMethod]
    public void ItGivesUp()
    {
        DropWait wait = new(_settings);
        wait.Clicked(() => true, 1_000);
        for (int now = 1_000; now < 6_000; now += 100)
            wait.IsWaiting(now, now).Should().BeTrue();
        wait.IsWaiting(-1, 6_000).Should().BeFalse();

        bool isOpen = false;
        wait.Clicked(() => isOpen, 0);
        wait.IsWaiting(0, 10_001).Should().BeFalse();
        isOpen = true;
        wait.IsWaiting(0, 10_002).Should().BeFalse("it was clicked too long ago");
        wait.Clicked(() => true, 20_000);
        wait.IsWaiting(0, 300_000).Should().BeFalse("nobody asked in between");
    }

    [TestMethod]
    public void ItCanBeTurnedOff()
    {
        _settings.PauseAfterOpeningBasicChests.Value = false;
        DropWait wait = new(_settings);
        wait.Clicked(() => true, 0);
        wait.IsWaiting(0, 1).Should().BeFalse();
    }
}

[TestClass]
public sealed class InventoryAndMouseTests
{
    [TestMethod]
    public void AnItemNeedsOneFreeBlockOfItsSize()
    {
        bool[,] taken = new bool[12, 5];
        InventoryReader.HasRoom(taken, 2, 4).Should().BeTrue();
        for (int x = 0; x < 12; x++)
            taken[x, 2] = true;
        InventoryReader.HasRoom(taken, 2, 4).Should().BeFalse();
        InventoryReader.HasRoom(taken, 2, 2).Should().BeTrue();
        InventoryReader.HasRoom(new bool[0, 0], 1, 1).Should().BeFalse();
    }

    [TestMethod]
    public void TheGlobesAreInTheBottomCorners()
    {
        Vector2 window = new(2560, 1440);
        RectangleF[] globes = [.. HudAreas.Globes(window)];
        globes.Should().OnlyContain(area => area.Bottom <= window.Y + 1 && area.Left >= -1 && area.Right <= window.X + 1);
        globes.Any(area => ClickPoint.Holds(area, new Vector2(100, 1400))).Should().BeTrue();
        globes.Any(area => ClickPoint.Holds(area, new Vector2(2460, 1400))).Should().BeTrue();
        globes.Any(area => ClickPoint.Holds(area, window / 2)).Should().BeFalse();
    }

    [TestMethod]
    public void TheMouseEndsWhereItShouldAndStaysInTheWindow()
    {
        RectangleF window = new(0, 0, 1920, 1080);
        Random random = new(1);
        for (int i = 0; i < 100; i++)
        {
            Vector2 start = new(random.Next(1920), random.Next(1080)), end = new(random.Next(1920), random.Next(1080));
            MousePath path = MousePath.Create(start, end, window, random.Next(1, 21), random.NextSingle() * 2 - 1);
            path.DurationMs.Should().BeInRange(0, 220);
            path.At(0).Should().Be(path.DurationMs == 0 ? end : start);
            path.At(path.DurationMs).Should().Be(end);
            for (int t = 0; t <= path.DurationMs; t += 5)
                ClickPoint.Holds(window, path.At(t)).Should().BeTrue();
        }
    }
}
