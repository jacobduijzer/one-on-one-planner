namespace OneOnOnePlanner.Core;

public class AvailabilityConfig
{
    public Dictionary<string, Dictionary<string, List<string>>> Availability { get; set; } = new();
}