namespace SimpleClickIt.Tests;

[TestClass]
public sealed class VitalLimitTests
{
    [TestMethod]
    [DataRow(1, 0, 0, false, DisplayName = "Nothing set")]
    [DataRow(499, 50, 0, true, DisplayName = "Below the percentage")]
    [DataRow(500, 50, 0, false, DisplayName = "At the percentage")]
    [DataRow(299, 0, 300, true, DisplayName = "Below the amount")]
    [DataRow(300, 0, 300, false, DisplayName = "At the amount")]
    [DataRow(400, 50, 300, false, DisplayName = "The amount is lower")]
    [DataRow(299, 50, 300, true, DisplayName = "Below both, the amount is lower")]
    [DataRow(400, 30, 500, false, DisplayName = "The percentage is lower")]
    [DataRow(299, 30, 500, true, DisplayName = "Below both, the percentage is lower")]
    [DataRow(1000, 0, 5000, false, DisplayName = "Full, with an amount above the maximum")]
    public void TheLowerOfTheLimitsCounts(int current, int percent, int flat, bool low) => VitalLimit.IsLow(current, 1000, percent, flat).Should().Be(low);

    [TestMethod]
    public void WhatTheCharacterDoesNotHaveIsNeverLow() => VitalLimit.IsLow(0, 0, 50, 300).Should().BeFalse();
}
