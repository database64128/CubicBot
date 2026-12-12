using CubicBot.Telegram.Stats;

namespace CubicBot.Telegram.Tests;

public class ParenthesisEnclosureTests
{
    [Test]
    [Arguments("", "")]
    [Arguments("it's nothing", "")]
    [Arguments("do(\"str\")", "")]
    [Arguments("do(\"str)", "\"")]
    [Arguments("()", "")]
    [Arguments("(", ")")]
    [Arguments(")", "(")]
    [Arguments("{([<)]}>", "")]
    [Arguments("{([<", "})]>")]
    [Arguments("草（", "）")]
    public async Task GetCompensationString_ReturnsExpected(string message, string expectedCompensationString)
    {
        var compensationString = ParenthesisEnclosure.GetCompensationString(message);
        await Assert.That(compensationString).IsEqualTo(expectedCompensationString);
    }
}
