using System.Text.Json;
using WidgetPoC;
using Xunit;

namespace WidgetPoC.Tests;

public sealed class PurdueNullableBooleanConverterTests
{
    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    [InlineData("\"true\"", true)]
    [InlineData("\"false\"", false)]
    [InlineData("\"time_tba\"", true)]
    [InlineData("null", null)]
    public void DeserializeTba_AcceptsBooleanStringAndNullValues(
        string jsonValue,
        bool? expected)
    {
        PurdueGame? game = JsonSerializer.Deserialize<PurdueGame>(
            $"{{\"Tba\":{jsonValue}}}");

        Assert.NotNull(game);
        Assert.Equal(expected, game.Tba);
    }

    [Fact]
    public void DeserializeTba_RejectsUnrecognizedString()
    {
        JsonException exception = Assert.Throws<JsonException>(
            () => JsonSerializer.Deserialize<PurdueGame>("{\"Tba\":\"unknown\"}"));

        Assert.Contains("Expected a boolean string for tba", exception.Message);
    }
}
