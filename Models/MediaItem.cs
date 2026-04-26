namespace MediaSorter.Models;

public enum MediaType
{
    Image,
    Video,
    Text,
    Unsupported
}

public class MediaItem
{
    public string FilePath { get; set; } = string.Empty;
    public MediaType Type { get; set; }
}
