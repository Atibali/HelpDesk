using System.Text.Json;
using HelpDesk.Api.Json;

namespace HelpDesk.UnitTests.Api;

public sealed class UtcDateTimeJsonConverterTests
{
    [Fact]
    public void Serialize_UnspecifiedDateTime_WritesUtcTimestamp()
    {
        var value = new DateTime(2026, 12, 9, 10, 30, 0, DateTimeKind.Unspecified);
        var options = new JsonSerializerOptions();
        options.Converters.Add(new UtcDateTimeJsonConverter());

        var json = JsonSerializer.Serialize(value, options);
        var deserialized = JsonSerializer.Deserialize<DateTime>(json, options);

        Assert.EndsWith("Z\"", json, StringComparison.Ordinal);
        Assert.Equal(DateTimeKind.Utc, deserialized.Kind);
        Assert.Equal(value.Ticks, deserialized.Ticks);
    }
}
