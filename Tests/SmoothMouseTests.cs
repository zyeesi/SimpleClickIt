namespace SimpleClickIt.Tests;

[TestClass]
public sealed class SmoothMouseTests
{
    private const float StepMs = 4;
    private static readonly RectangleF Window = new(0, 0, 2560, 1440);
    private static readonly Vector2 Start = new(1200, 700), Target = new(800, 400);
    private readonly SmoothTrip _trip = new();
    private double _now = 1000;

    public SmoothMouseTests() => _trip.Start(Start);

    private List<Vector2> Steps(float milliseconds, Vector2 hand = default)
    {
        List<Vector2> steps = [];
        for (float time = 0; time < milliseconds; time += StepMs)
            steps.Add(_trip.Step(hand, _now += StepMs, Window));
        return steps;
    }

    [TestMethod]
    public void ItGoesThereAndBackWithoutAJump()
    {
        _trip.Go(Target, _now, 40, 0.06f, 0);
        List<Vector2> there = Steps(40);
        there[^1].Should().Be(Target);
        _trip.HasArrived(_now).Should().BeTrue();
        _trip.Return(_now, 40, -0.06f);
        List<Vector2> back = Steps(40);
        back[^1].Should().Be(Start);
        _trip.IsAway.Should().BeFalse();

        foreach (List<Vector2> way in new List<List<Vector2>> { new([Start, .. there]), new([Target, .. back]) })
        {
            float[] lengths = [.. way.Zip(way.Skip(1), Vector2.Distance)];
            lengths.Max().Should().BeLessThan(500 * 0.22f, "a jump would be all of the 500 at once");
            lengths[0].Should().BeLessThan(lengths[4], "it speeds up");
            lengths[^1].Should().BeLessThan(lengths[4], "it slows down");
        }
    }

    [TestMethod]
    public void WhatThePlayerMovesCountsEvenWhenItIsSlow()
    {
        Vector2 hand = new(1, 0);
        _trip.Go(Target, _now, 40, 0.06f, 0);
        int steps = Steps(40, hand).Count;
        List<Vector2> waiting = Steps(20, hand);
        waiting.Should().OnlyContain(at => at == Target, "it stays on the target until the click");
        _trip.Return(_now, 40, 0);
        steps += waiting.Count + Steps(40, hand).Count;
        _trip.Home.Should().Be(Start + hand * steps);
    }

    [TestMethod]
    public void TheWayBackFollowsTheHandFromTheFirstStep()
    {
        _trip.Go(Target, _now, 40, 0, 0);
        Steps(40);
        _trip.Return(_now, 40, 0);
        Vector2 hand = new(0, 30);
        Vector2 first = _trip.Step(hand, _now += StepMs, Window);
        (first.Y - Target.Y).Should().BeGreaterThan(hand.Y * 0.95f);
    }

    [TestMethod]
    public void AMovingTargetIsStillReached()
    {
        _trip.Go(Target, _now, 40, 0.06f, 0);
        Vector2 target = Target;
        for (int i = 0; i < 12; i++)
        {
            _trip.Follow(target += new Vector2(0, 5));
            Steps(StepMs);
        }
        _trip.Step(default, _now, Window).Should().Be(target);
    }

    [TestMethod]
    public void FromOneTargetToTheNextItKeepsWhereThePlayerWas()
    {
        Vector2 next = new(900, 300), hand = new(2, 1);
        _trip.Go(Target, _now, 40, 0, 0);
        int steps = Steps(40, hand).Count;
        _trip.Go(next, _now, 40, 0, 0);
        Vector2 first = _trip.Step(hand, _now += StepMs, Window);
        Vector2.Distance(first, Target).Should().BeLessThan(10);
        List<Vector2> rest = Steps(40, hand);
        rest[^1].Should().Be(next);
        _trip.Return(_now, 40, 0);
        steps += 1 + rest.Count + Steps(40, hand).Count;
        _trip.Home.Should().Be(Start + hand * steps);
    }

    [TestMethod]
    public void TurningBackHalfwayDoesNotJump()
    {
        _trip.Go(Target, _now, 40, 0.06f, 0);
        Vector2 last = Steps(20)[^1];
        _trip.Return(_now, 40, 0);
        Vector2.Distance(Steps(StepMs)[0], last).Should().BeLessThan(10);
        Steps(40);
        _trip.IsAway.Should().BeFalse();
    }

    [TestMethod]
    public void ThePlayerStaysInTheWindow()
    {
        _trip.Go(Target, _now, 40, 0, 0);
        Steps(40, new Vector2(1000, -1000));
        _trip.Home.Should().Be(new Vector2(2559, 0));
    }

    [TestMethod]
    public void AnOvershootGoesPastTheTargetAndEndsOnIt()
    {
        float[] progress = [.. Enumerable.Range(0, 101).Select(i => SmoothPath.Progress(i / 100f, 0.05f))];
        progress.Max().Should().BeApproximately(1.05f, 0.001f);
        (progress[0], progress[^1]).Should().Be((0, 1));
        progress.Zip(progress.Skip(1), (a, b) => Math.Abs(b - a)).Max().Should().BeLessThan(0.03f, "the correction is smooth too");
        Enumerable.Range(0, 101).Max(i => SmoothPath.Progress(i / 100f, 0)).Should().Be(1);
    }

    [DataTestMethod]
    [DataRow(5f, 20f)]
    [DataRow(180f, 20f)]
    [DataRow(405f, 30f)]
    [DataRow(720f, 40f)]
    [DataRow(2000f, 40f)]
    public void ALongerWayTakesLongerUpToTheSetting(float distance, float expected)
        => SmoothPath.Duration(distance, 720, 40).Should().BeApproximately(expected, 0.01f);

    [TestMethod]
    public void TheSettingsAreKept()
    {
        SimpleClickItSettings settings = new();
        settings.SmoothMouse.Enabled.Value.Should().BeTrue();
        settings.SmoothMouse.MoveTimeMs.Value = 55;
        string json = Newtonsoft.Json.JsonConvert.SerializeObject(settings);
        SmoothMouseSettings read = Newtonsoft.Json.JsonConvert.DeserializeObject<SimpleClickItSettings>(json)!.SmoothMouse;
        (read.MoveTimeMs.Value, read.MoveTimeMs.Max).Should().Be((55, 200));
    }
}
