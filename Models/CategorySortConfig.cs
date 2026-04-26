using System.Text.Json.Serialization;

namespace MediaSorter.Models;

public class CategorySortConfig
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("icon")]
    public string Icon { get; set; } = string.Empty;

    [JsonPropertyName("targetFolder")]
    public string TargetFolder { get; set; } = string.Empty;
}
