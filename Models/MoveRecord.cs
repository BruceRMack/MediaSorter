namespace MediaSorter.Models;

public class MoveRecord
{
    public string OriginalPath { get; set; } = string.Empty;
    public string DestinationPath { get; set; } = string.Empty;
    public int OriginalIndex { get; set; }
    public MediaItem Item { get; set; } = null!;
}
