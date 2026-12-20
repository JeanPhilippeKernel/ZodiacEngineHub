using System.Text.Json.Serialization;

namespace Panzerfaust.Models
{
    public sealed record GpuAdapterReport(
        [property: JsonPropertyName("version")] int Version,
        [property: JsonPropertyName("adapters")] GpuAdapter[] Adapters);

    public sealed record GpuAdapter(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("recommended")] bool Recommended,
        [property: JsonPropertyName("selectable")] bool Selectable,
        [property: JsonPropertyName("reason")] string Reason,
        [property: JsonPropertyName("isSoftware")] bool IsSoftware = false);
}
