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
public sealed class RetriesTests
{
    private const uint Id = 1, Other = 2;
    private readonly SimpleClickItSettings _settings = new() { SameTargetWaitMs = new(300, 80, 2000) };
    private readonly Retries _retries;

    public RetriesTests() => _retries = new Retries(_settings, new Pacing(_settings, () => 67));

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
        _retries.MissesOf(Id).Should().Be(2);
        _retries.MissesOf(Other).Should().Be(0);
        _retries.ForgetMisses();
        _retries.MissesOf(Id).Should().Be(0);
        _retries.Missed(Id, 0);
        _retries.Missed(Id, 0).Should().BeFalse();
        _retries.Missed(Other, 0);
        _retries.Missed(Id, 0).Should().BeFalse();
    }

    [DataTestMethod]
    [DataRow(5)]
    [DataRow(1)]
    public void SomethingThatStaysAfterAllRetriesWaitsToo(int retries)
    {
        _settings.RetriesBeforeGivingUp.Value = retries;
        long now = 0;
        for (int i = 1; i <= retries; i++, now += 300)
        {
            _retries.IsWaiting(Id, now).Should().BeFalse();
            _retries.Clicked(Id, now);
        }
        _retries.IsWaiting(Id, now).Should().BeTrue();
        _retries.IsWaiting(Other, now).Should().BeFalse();
        _retries.IsWaiting(Id, now + _settings.RetryWaitMs.Value).Should().BeFalse();
    }

    [TestMethod]
    public void ClicksThatWorkedOrAreLongAgoDoNotCount()
    {
        _settings.RetriesBeforeGivingUp.Value = 2;
        _retries.Clicked(Id, 0);
        _retries.Worked(Id);
        _retries.Clicked(Id, 100);
        _retries.IsWaiting(Id, 100).Should().BeFalse();
        long later = 100 + _settings.SameTargetWaitMs.Value + _settings.RetryWaitMs.Value;
        _retries.Clicked(Id, later);
        _retries.IsWaiting(Id, later).Should().BeFalse();
        _retries.Clicked(Id, later + 100);
        _retries.IsWaiting(Id, later + 100).Should().BeTrue();
        _retries.Worked(Id);
        _retries.IsWaiting(Id, later + 100).Should().BeFalse("the last one worked after all");
    }
}

[TestClass]
public sealed class ToggleKeyTests
{
    [TestMethod]
    public void TogglingChangesOncePerPress()
    {
        ToggleKey key = new();
        bool[] down = [false, true, true, false, false, true, true, false];
        down.Select(isDown => key.Update(isDown, true)).Should().Equal(false, true, true, true, true, false, false, false);
    }

    [TestMethod]
    public void APressInAnotherProgramChangesNothing()
    {
        ToggleKey key = new();
        key.Update(false, true);
        key.Update(true, true).Should().BeTrue();
        key.Update(false, false).Should().BeTrue();
        key.Update(true, false).Should().BeTrue();
        key.Update(true, true).Should().BeTrue("the key was pressed elsewhere");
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
}

[TestClass]
public sealed class GroundCircleTests
{
    /// <summary>A camera that looks down at an angle, as read from the game at 2560 x 1440.</summary>
    private static Vector2 ToScreen(Vector3 at)
    {
        Matrix4x4 camera = new(1.331697f, 2.0650313f, 0.45557833f, 0.44026476f, -1.6371307f, 2.0650313f, 0.45557833f, 0.44026476f,
            -0.2714358f, -2.3236806f, 0.80973566f, 0.7825176f, 416.40695f, -12100.936f, -189.86165f, 16.520264f);
        Vector4 point = Vector4.Transform(new Vector4(at, 1), camera);
        return new Vector2((point.X / point.W + 1) * 1280, (1 - point.Y / point.W) * 720);
    }

    private static readonly Vector3 Player = new(2844.6528f, 3129.0327f, 0);

    [DataTestMethod]
    [DataRow(0f, 0f)]
    [DataRow(20f, 0f)]
    [DataRow(0f, -30f)]
    [DataRow(-25f, 40f)]
    public void ItMeasuresLikeTheRangesAroundTheCharacter(float x, float y)
    {
        Vector3 mouse = Player + new Vector3(x, y, 0) * GroundCircle.GridToWorld;
        GroundCircle circle = GroundCircle.Around(ToScreen(mouse), Player, ToScreen)!.Value;
        foreach (Vector2 way in new[] { Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY, -Vector2.UnitY })
        {
            Vector2 at = ToScreen(mouse + new Vector3(way * 10 * GroundCircle.GridToWorld, 0));
            circle.DistanceTo(new RectangleF(at.X, at.Y, 0.01f, 0.01f)).Should().BeApproximately(10, 0.8f);
        }
    }

    [TestMethod]
    public void TheClosestPartOfALabelCounts()
    {
        GroundCircle circle = new(new Vector2(100, 100), new Vector2(10, 0), new Vector2(0, 5));
        circle.DistanceTo(new RectangleF(50, 90, 100, 20)).Should().Be(0, "the mouse is on it");
        circle.DistanceTo(new RectangleF(130, 0, 200, 200)).Should().BeApproximately(3, 0.001f);
        circle.DistanceTo(new RectangleF(0, 120, 200, 20)).Should().BeApproximately(4, 0.001f);
        circle.DistanceTo(new RectangleF(130, 120, 200, 20)).Should().BeApproximately(5, 0.001f, "its corner is the closest");
    }

    [TestMethod]
    public void TheOutlineIsAsFarAwayAsTheRadius()
    {
        GroundCircle circle = GroundCircle.Around(new Vector2(700, 400), Player, ToScreen)!.Value;
        Vector2[] outline = circle.Outline(15, 64);
        outline[0].Should().Be(outline[^1]);
        outline.Should().OnlyContain(point => Math.Abs(circle.DistanceTo(new RectangleF(point.X, point.Y, 0, 0)) - 15) < 0.01f);
    }

    [TestMethod]
    public void WithoutACameraThereIsNoCircle()
        => GroundCircle.Around(new Vector2(700, 400), Player, _ => Vector2.Zero).Should().BeNull();
}

[TestClass]
public sealed class LabelButtonTests
{
    [DataTestMethod]
    [DataRow("Art/2DItems/Currency/CurrencyAddModToRare.dds", true)]
    [DataRow("Art/2DItems/Currency/CurrencyIdentification.dds", true)]
    [DataRow("Art/2DArt/UIImages/InGame/LabelBackground.dds", false)]
    [DataRow("", false)]
    [DataRow(null, false)]
    public void ACurrencyIconIsToldByItsTexture(string? texture, bool expected) => LabelReader.IsCurrencyIcon(texture).Should().Be(expected);
}

[TestClass]
public sealed class ClickLogTests
{
    [TestMethod]
    public void CellsAreWrittenTheSameInEveryLanguage()
        => ClickLog.Row(1.5f, null, "a, \"b\"", new Vector2(1.25f, 2), true).Should().Be("1.5,,\"a, \"\"b\"\"\",1.25 2,True");

    [TestMethod]
    public void ValuesAreReadFromThePlayerToTheTarget()
        => ClickLog.ValuesBetween(new Vector2(0, 0), new Vector2(3, 0), at => (int)at.X).Should().Be("0 1 2 3");
}

[TestClass]
public sealed class CurrencyUseTests
{
    private const uint Box = 1, OtherBox = 2;
    private static readonly LabelCurrency[] All = [LabelCurrency.Vaal, LabelCurrency.Exalted, LabelCurrency.Alchemy, LabelCurrency.Wisdom];

    private readonly SimpleClickItSettings _settings = new() { SameTargetWaitMs = new(300, 80, 2000) };
    private readonly CurrencyUse _use;
    private readonly HashSet<LabelCurrency> _buttons = [];
    private readonly HashSet<LabelCurrency> _needed = [];
    private readonly HashSet<LabelCurrency> _ruledOut = [];
    private readonly Dictionary<LabelCurrency, int> _held = All.ToDictionary(currency => currency, _ => 10);
    private long _now = 100_000;
    private bool _leaveWithout;

    public CurrencyUseTests() => _use = new CurrencyUse(new Pacing(_settings, () => 67));

    private int PauseMs => _settings.SameTargetWaitMs.Value;

    private CurrencyStep Next(uint id = Box, params LabelCurrency[] wanted)
        => _use.Next(id, wanted.Length > 0 ? wanted : All, _leaveWithout, new CurrencyFacts(_buttons.Contains, _needed.Contains, currency => _held[currency], _ruledOut.Contains), _now);

    private void Click(LabelCurrency currency, bool works = true, uint id = Box)
    {
        _use.Clicked(id, currency, _held[currency], _now);
        if (works)
            _held[currency]--;
    }

    [TestMethod]
    public void TheOrderIsAlwaysTheSameAndExaltsGoOnUntilTheButtonIsGone()
    {
        List<LabelCurrency> used = [];
        int modifiers = 0;
        bool identified = false, corrupted = false;
        for (; used.Count < 20; _now += 50)
        {
            _buttons.Clear();
            if (!corrupted)
                _buttons.UnionWith([identified ? modifiers == 0 ? LabelCurrency.Alchemy : LabelCurrency.Exalted : LabelCurrency.Wisdom, LabelCurrency.Vaal]);
            if (modifiers == 6)
                _buttons.Remove(LabelCurrency.Exalted);
            CurrencyStep step = Next();
            if (step.Action == CurrencyAction.Open)
                break;
            if (step.Action != CurrencyAction.Use)
                continue;
            used.Add(step.Currency);
            Click(step.Currency);
            identified = true;
            corrupted |= step.Currency == LabelCurrency.Vaal;
            modifiers = step.Currency switch { LabelCurrency.Alchemy => 4, LabelCurrency.Exalted => modifiers + 1, _ => modifiers };
        }
        used.Should().Equal(LabelCurrency.Wisdom, LabelCurrency.Alchemy, LabelCurrency.Exalted, LabelCurrency.Exalted, LabelCurrency.Vaal);
    }

    [TestMethod]
    public void OnlyWhatIsTickedIsUsed()
    {
        _buttons.UnionWith(All);
        Next(Box, LabelCurrency.Vaal, LabelCurrency.Alchemy).Should().Be(new CurrencyStep(CurrencyAction.Use, LabelCurrency.Alchemy));
        _buttons.Remove(LabelCurrency.Alchemy);
        Next(Box, LabelCurrency.Alchemy).Action.Should().Be(CurrencyAction.Wait, "the label may still be changing");
        _now += PauseMs;
        Next(Box, LabelCurrency.Alchemy).Action.Should().Be(CurrencyAction.Open);
    }

    [TestMethod]
    public void WithNoneLeftItIsLeftAloneWhenSetToDoSo()
    {
        _leaveWithout = true;
        _held[LabelCurrency.Exalted] = 0;
        _needed.Add(LabelCurrency.Exalted);
        _buttons.Add(LabelCurrency.Vaal);
        CurrencyStep step = Next();
        step.Action.Should().Be(CurrencyAction.Leave, "a Vaal Orb must not come first");
        step.Reason.Should().Contain("Exalted Orb");
        _needed.Clear();
        Next().Should().Be(new CurrencyStep(CurrencyAction.Use, LabelCurrency.Vaal), "it is not needed");
    }

    [TestMethod]
    public void WithNoneLeftItGoesOnWithoutAtOnceByDefault()
    {
        _held[LabelCurrency.Alchemy] = 0;
        _needed.Add(LabelCurrency.Alchemy);
        Next(Box, LabelCurrency.Alchemy).Action.Should().Be(CurrencyAction.Open);
        _buttons.Add(LabelCurrency.Vaal);
        Next(Box, LabelCurrency.Alchemy, LabelCurrency.Vaal).Should().Be(new CurrencyStep(CurrencyAction.Use, LabelCurrency.Vaal));
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhatCannotBeUsedIsPassedOverAtOnceEvenWithNoneInTheInventory(bool leaveWithout)
    {
        _leaveWithout = leaveWithout;
        _held[LabelCurrency.Alchemy] = 0;
        _ruledOut.Add(LabelCurrency.Alchemy);
        Next(Box, LabelCurrency.Alchemy).Action.Should().Be(CurrencyAction.Open);
        _buttons.Add(LabelCurrency.Vaal);
        Next(Box, LabelCurrency.Alchemy, LabelCurrency.Vaal).Should().Be(new CurrencyStep(CurrencyAction.Use, LabelCurrency.Vaal));
    }

    [TestMethod]
    public void AnAlchemyIsUsedOnceAndThenItIsOpened()
    {
        _needed.Add(LabelCurrency.Alchemy);
        _buttons.Add(LabelCurrency.Alchemy);
        _held[LabelCurrency.Alchemy] = 1;
        Next(Box, LabelCurrency.Alchemy).Action.Should().Be(CurrencyAction.Use);
        Click(LabelCurrency.Alchemy);
        Next(Box, LabelCurrency.Alchemy).Action.Should().Be(CurrencyAction.Wait);
        _now += PauseMs;
        Next(Box, LabelCurrency.Alchemy).Action.Should().Be(CurrencyAction.Open, "that was the last one, and it was used on this box");
    }

    [DataTestMethod]
    [DataRow(LabelCurrency.Alchemy, MonsterRarity.White, "", false)]
    [DataRow(LabelCurrency.Alchemy, MonsterRarity.Magic, "\nUnidentified\n", true)]
    [DataRow(LabelCurrency.Alchemy, MonsterRarity.Rare, "\nUnidentified\n", true)]
    [DataRow(LabelCurrency.Alchemy, MonsterRarity.Rare, "", true)]
    [DataRow(LabelCurrency.Alchemy, null, "", false)]
    [DataRow(LabelCurrency.Exalted, MonsterRarity.Rare, "", false)]
    [DataRow(LabelCurrency.Exalted, MonsterRarity.Rare, "\nUnidentified\n", true)]
    [DataRow(LabelCurrency.Wisdom, MonsterRarity.Rare, "\nUnidentified\n", false)]
    [DataRow(LabelCurrency.Vaal, MonsterRarity.Rare, "\nUnidentified\n", false)]
    public void TheBoxItselfTellsWhatCannotBeUsed(LabelCurrency currency, MonsterRarity? rarity, string text, bool expected)
        => CurrencyRules.IsRuledOut(currency, rarity, text).Should().Be(expected);

    [TestMethod]
    public void AnOrbThatDoesNothingIsTriedAgainAndNeverOpensIt()
    {
        _buttons.Add(LabelCurrency.Vaal);
        for (int i = 0; i < 20; i++)
        {
            Next().Action.Should().Be(CurrencyAction.Use);
            Click(LabelCurrency.Vaal, works: false);
            _now += PauseMs - 1;
            Next().Action.Should().Be(CurrencyAction.Wait);
            Next(OtherBox).Action.Should().Be(CurrencyAction.Wait, "two at once could not be told apart");
            _now += 1;
        }
    }

    [TestMethod]
    public void ThePauseAfterAClickIsTheOneFromTheSettings()
    {
        _settings.SameTargetWaitMs.Value = 700;
        _buttons.UnionWith([LabelCurrency.Exalted, LabelCurrency.Vaal]);
        Click(LabelCurrency.Exalted);
        _now += 699;
        Next().Action.Should().Be(CurrencyAction.Wait, "the label may still be changing");
        _now += 1;
        Next().Should().Be(new CurrencyStep(CurrencyAction.Use, LabelCurrency.Exalted));
    }

    [TestMethod]
    public void TheChoiceIsSavedByName()
    {
        string json = Newtonsoft.Json.JsonConvert.SerializeObject(new MechanicEntry { UseCurrency = [LabelCurrency.Wisdom, LabelCurrency.Vaal] });
        json.Should().Contain("\"UseCurrency\":[\"Wisdom\",\"Vaal\"]");
        Newtonsoft.Json.JsonConvert.DeserializeObject<MechanicEntry>(json)!.UseCurrency.Should().Equal(LabelCurrency.Wisdom, LabelCurrency.Vaal);
        Newtonsoft.Json.JsonConvert.SerializeObject(new MechanicEntry()).Should().NotContain("UseCurrency").And.NotContain("LeaveWithoutCurrency");
        Newtonsoft.Json.JsonConvert.DeserializeObject<MechanicEntry>("{\"LeaveWithoutCurrency\":true}")!.LeaveWithoutCurrency.Should().BeTrue();
    }
}

[TestClass]
public sealed class CursorReturnTests
{
    private static readonly Vector2 Window = new(1920, 1080), Origin = new(900, 700), Label = new(400, 300);
    private readonly CursorReturn _return = new();

    [TestMethod]
    public void WithoutMovingItGoesBackToWhereItWas()
    {
        _return.Start(Origin);
        _return.Placing(Origin, Label);
        _return.Point(Label + Vector2.One, Window).Should().Be(Origin, "a pixel is not the player's doing");
    }

    [TestMethod]
    public void WhatThePlayerMovedIsAddedToWhereItWas()
    {
        Vector2 hand = new(150, -90);
        _return.Start(Origin);
        _return.Placing(Origin, Label);
        _return.Point(Label + hand, Window).Should().Be(Origin + hand);
    }

    [TestMethod]
    public void MovementCountsBeforeAndBetweenAllMoves()
    {
        Vector2 first = new(10, 0), second = new(0, 20), third = new(-5, 5), otherLabel = new(500, 500);
        _return.Start(Origin);
        _return.Placing(Origin + first, Label);
        _return.Placing(Label + second, otherLabel);
        _return.Point(otherLabel + third, Window).Should().Be(Origin + first + second + third);
    }

    [TestMethod]
    public void AfterSeveralTargetsInARowItGoesBackToWhereItWasBeforeTheFirst()
    {
        Vector2 hand = new(8, -6), cursor = Origin;
        _return.Start(Origin);
        foreach (Vector2 label in new Vector2[] { new(400, 300), new(500, 320), new(450, 500) })
        {
            _return.Placing(cursor, label);
            cursor = label + hand;
        }
        _return.Point(cursor, Window).Should().Be(Origin + 3 * hand);
    }

    [TestMethod]
    public void ASlowMovementCountsWhileItFollowsALabel()
    {
        Vector2 hand = new(1, 0), slide = new(-5, 3), at = Label;
        _return.Start(Origin);
        _return.Placing(Origin, at);
        for (int frame = 0; frame < 10; frame++)
        {
            _return.PlacingAgain(at + hand, at + slide);
            at += slide;
            _return.Placed(at);
        }
        _return.Point(at, Window).Should().Be(Origin + 10 * hand);
    }

    [TestMethod]
    public void APlacedCursorThatIsAPixelOffDoesNotAddUp()
    {
        Vector2 off = new(1, 0), at = Label;
        _return.Start(Origin);
        _return.Placing(Origin, at);
        _return.Placed(at + off);
        for (int frame = 0; frame < 10; frame++)
        {
            _return.PlacingAgain(at + off, at);
            _return.Placed(at + off);
        }
        _return.Point(at + off, Window).Should().Be(Origin);
    }

    [TestMethod]
    public void ItStaysInTheWindowAndEachStartForgetsTheLast()
    {
        _return.Start(Origin);
        _return.Placing(Origin, Label);
        _return.Point(Label + new Vector2(5000, -5000), Window).Should().Be(new Vector2(1919, 0));
        _return.Start(Origin);
        _return.Point(Origin, Window).Should().Be(Origin);
    }
}

[TestClass]
public sealed class InteractionsTests
{
    private const uint Lever = 1, Item = 2;
    private readonly Interactions _interactions = new();

    [TestMethod]
    public void WhatHasToFinishBlocksEverythingFromTheClickUntilItIsDone()
    {
        _interactions.Clicked(Lever, blocksOthers: true, reactionMs: 200, now: 0);
        _interactions.Update(null, 100);
        _interactions.BlocksEverything.Should().BeTrue("the character is about to start");
        _interactions.Update(Lever, 150);
        _interactions.Update(Lever, 500);
        _interactions.BlocksEverything.Should().BeTrue("it takes as long as it takes");
        _interactions.Update(null, 510);
        (_interactions.BlocksEverything, _interactions.IsBusy).Should().Be((false, false));
    }

    [TestMethod]
    public void AClickThatDidNothingStopsBlocking()
    {
        _interactions.Clicked(Lever, blocksOthers: true, reactionMs: 200, now: 0);
        _interactions.Update(null, 199);
        _interactions.BlocksEverything.Should().BeTrue();
        _interactions.Update(null, 200);
        _interactions.BlocksEverything.Should().BeFalse();
    }

    [TestMethod]
    public void AnythingElseOnlyMakesTheCharacterBusy()
    {
        _interactions.Clicked(Item, blocksOthers: false, reactionMs: 200, now: 0);
        (_interactions.BlocksEverything, _interactions.IsBusy).Should().Be((false, true));
        _interactions.Update(Item, 120);
        _interactions.Update(null, 220);
        _interactions.IsBusy.Should().BeFalse();
        _interactions.Update(Lever, 300);
        (_interactions.BlocksEverything, _interactions.IsBusy).Should().Be((false, true), "the player clicked this one");
    }
}

[TestClass]
public sealed class WaitingClicksTests
{
    private const uint A = 1, B = 2, C = 3;
    private const int Patience = 200;
    private readonly WaitingClicks _clicks = new();

    [TestMethod]
    public void TwoClicksGoOutRightAwayAndTheThirdWaitsUntilTheSecondIsStarted()
    {
        _clicks.Clicked(A, Patience, 0);
        _clicks.IsFull(50).Should().BeFalse("the character starts on the first one");
        _clicks.Clicked(B, Patience, 50);
        _clicks.IsFull(100).Should().BeTrue();
        _clicks.Update(A, Patience, 150);
        _clicks.IsFull(150).Should().BeTrue("the second one is next");
        _clicks.Update(B, Patience, 280);
        _clicks.IsFull(280).Should().BeFalse("nothing waits any more");
        _clicks.Clicked(C, Patience, 290);
        _clicks.IsFull(300).Should().BeTrue();
    }

    [TestMethod]
    public void TheTimeForTheNextOneStartsOnceTheCharacterGetsToTheOneBeforeIt()
    {
        _clicks.Clicked(A, Patience, 0);
        _clicks.Clicked(B, Patience, 50);
        _clicks.Update(A, Patience, 150);
        _clicks.IsFull(349).Should().BeTrue();
        _clicks.IsFull(350).Should().BeFalse("the click did nothing");
    }

    [TestMethod]
    public void AClickThatDoesNothingStopsWaiting()
    {
        _clicks.Update(A, Patience, 0);
        _clicks.Clicked(B, Patience, 10);
        _clicks.Update(A, Patience, 100);
        _clicks.IsFull(209).Should().BeTrue();
        _clicks.IsFull(210).Should().BeFalse();
    }

    [TestMethod]
    public void WhatWasClickedBeforeTheStartedOneIsNoLongerWaitedFor()
    {
        _clicks.Clicked(A, Patience, 0);
        _clicks.Clicked(B, Patience, 50);
        _clicks.Update(B, Patience, 150);
        _clicks.IsFull(150).Should().BeFalse();
    }

    [TestMethod]
    public void SomethingThePlayerClickedKeepsTheCharacterBusyToo()
    {
        _clicks.Update(C, Patience, 0);
        _clicks.IsFull(0).Should().BeFalse();
        _clicks.Clicked(A, Patience, 10);
        _clicks.IsFull(20).Should().BeTrue();
    }

    [TestMethod]
    public void ClickingTheSameThingAgainCountsOnce()
    {
        _clicks.Clicked(A, Patience, 0);
        _clicks.Clicked(A, Patience, 100);
        _clicks.IsFull(150).Should().BeFalse();
    }

    [TestMethod]
    public void NothingWaitsInANewArea()
    {
        _clicks.Update(C, Patience, 0);
        _clicks.Clicked(A, Patience, 0);
        _clicks.Clear();
        _clicks.IsFull(10).Should().BeFalse();
    }
}

[TestClass]
public sealed class PacingTests
{
    [DataTestMethod]
    [DataRow(67, 201, 300)]
    [DataRow(150, 450, 450)]
    [DataRow(0, 300, 300)]
    [DataRow(null, 300, 300)]
    public void ThePauseAfterAClickIsTheSettingOrTheTimeTheGameNeeds(int? latency, int reaction, int afterClick)
    {
        Pacing pacing = new(new SimpleClickItSettings { SameTargetWaitMs = new(300, 80, 2000) }, () => latency);
        (pacing.ReactionMs, pacing.AfterClickMs).Should().Be((reaction, afterClick));
    }

    [TestMethod]
    public void AShorterStayFromBeforeCountsAsTheShortestOne()
    {
        SimpleClickItSettings settings = Newtonsoft.Json.JsonConvert.DeserializeObject<SimpleClickItSettings>("{\"LazyModeRestoreCursorDelayMs\":{\"Value\":0}}")!;
        settings.RaiseShortStay();
        settings.StayAfterClickMs.Value.Should().Be(10);
    }
}

[TestClass]
public sealed class AimingTests
{
    private static readonly RectangleF Label = new(100, 100, 200, 30);
    private static readonly Vector2 On = new(110, 105), Off = new(110, 90);

    private static string? Find(Vector2 point, Vector2 cursor, string? problem = null)
        => MouseDriver.FindProblem(problem, at => ClickPoint.Holds(Label, at), point, cursor);

    [TestMethod]
    public void NothingIsWrongWhileTheCursorIsOnTheTarget()
    {
        Find(point: On, cursor: On).Should().BeNull();
        Find(point: Off, cursor: On).Should().BeNull("the player moved along with it");
    }

    [TestMethod]
    public void TheLogTellsWhetherTheTargetOrTheMouseMoved()
    {
        Find(point: Off, cursor: Off).Should().Be(MouseDriver.TargetMoved);
        Find(point: On, cursor: Off).Should().Be(MouseDriver.MouseMoved);
    }

    [TestMethod]
    public void AnyOtherProblemComesFirst() => Find(point: Off, cursor: Off, problem: "Sprinting").Should().Be("Sprinting");

    [TestMethod]
    public void AimingAgainStaysAwayFromTheEdges()
    {
        Random random = new(1);
        for (int i = 0; i < 500; i++)
        {
            Vector2 point = ClickPoint.Pick(Label, [], Label.Center, random, _ => true)!.Value;
            Math.Abs(point.X - Label.Center.X).Should().BeLessThan(50);
        }
    }

    [TestMethod]
    public void LabelsAreReadOnceUntilTheyAreRefreshed()
    {
        int reads = 0;
        LabelAreas labels = new(() => [new LabelArea(++reads, Label)]);
        (labels.Value[0].Address, labels.Value[0].Address).Should().Be((1, 1));
        labels.Refresh();
        labels.Value[0].Address.Should().Be(2);
    }
}

[TestClass]
public sealed class RitualCircleTests
{
    [TestMethod]
    [DataRow(1766, 1380, true)]
    [DataRow(1766, 1472, true)]
    [DataRow(1766, 1473, false)]
    [DataRow(1725, 1491, false)]
    public void OnlyWhatIsInsideOfTheCircleIsClicked(float x, float y, bool expected)
        => RitualCircle.Allows(new Vector2(1766, 1380), new Vector2(x, y)).Should().Be(expected);

    [TestMethod]
    public void EverythingIsClickedWithoutARitual() => RitualCircle.Allows(null, new Vector2(5000, 5000)).Should().BeTrue();
}

[TestClass]
public sealed class RangesTests
{
    private readonly SimpleClickItSettings _settings = new() { ClickRange = new(24, 1, 100), CurrencyRange = new(48, 1, 100) };
    private readonly Ranges _ranges;

    public RangesTests() => _ranges = new Ranges(_settings);

    private static MechanicMatch Match(Mechanic mechanic, params LabelCurrency[] currency)
        => new(mechanic, new MechanicEntry { UseCurrency = currency.Length > 0 ? [.. currency] : null });

    [DataTestMethod]
    [DataRow(24f, false, true)]
    [DataRow(24.5f, false, false)]
    [DataRow(48f, true, true)]
    [DataRow(48.5f, true, false)]
    public void OnlyCurrencyIsUsedFromFurtherAway(float distance, bool usesCurrency, bool expected)
    {
        MechanicMatch match = usesCurrency ? Match(new Mechanic(), LabelCurrency.Alchemy) : Match(new Mechanic());
        _ranges.IsWorthwhile(match, distance, hasLabel: true).Should().Be(expected);
        _ranges.IsWorthwhile(match, distance, hasLabel: false).Should().Be(distance <= 24);
    }

    [TestMethod]
    public void AMechanicCanHaveItsOwnRange()
    {
        Mechanic near = new() { ClickRange = 10 }, far = new() { ClickRange = 60 };
        _ranges.IsWorthwhile(Match(near), 12, hasLabel: true).Should().BeFalse();
        _ranges.IsWorthwhile(Match(far), 60, hasLabel: false).Should().BeTrue();
        _ranges.Widest([near]).Should().Be(48);
        _ranges.Widest([near, far]).Should().Be(60);
        Newtonsoft.Json.JsonConvert.SerializeObject(new Mechanic()).Should().NotContain("ClickRange");
        Newtonsoft.Json.JsonConvert.DeserializeObject<Mechanic>(Newtonsoft.Json.JsonConvert.SerializeObject(far))!.ClickRange.Should().Be(60);
    }
}
