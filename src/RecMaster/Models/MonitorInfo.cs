namespace RecMaster.Models;

public class MonitorInfo
{
    public int Index { get; init; }
    public string Name { get; init; } = "";
    public int X { get; init; }
    public int Y { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public bool IsPrimary { get; init; }

    public override string ToString() =>
        $"{(IsPrimary ? "[Primary] " : "")}Monitor {Index + 1}: {Width}x{Height}";
}
