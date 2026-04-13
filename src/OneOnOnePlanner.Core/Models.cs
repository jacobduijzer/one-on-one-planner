namespace OneOnOnePlanner.Core;

public enum Week { Week1 = 1, Week2 = 2 }

public readonly record struct Slot(Week Week, DayOfWeek Day, TimeOnly Time)
{
    public string Id => $"W{(int)Week}-{Day}-{Time:HH\\:mm}";
}

public sealed class Person
{
    public string Name { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;

    public Dictionary<DayOfWeek, List<TimeOnly>> Availability { get; } = new();

    public override string ToString() => $"{Name} ({Email})";
}

public sealed class Assignment
{
    public int PersonId { get; init; }
    public string PersonName { get; init; } = string.Empty;
    public string PersonEmail { get; init; } = string.Empty;

    public Week Week { get; init; }
    public DayOfWeek Day { get; init; }
    public TimeOnly Start { get; init; }
    public string SlotId { get; init; } = string.Empty;

    public override string ToString() => $"{PersonName} → {SlotId}";
}

public sealed class Unassigned
{
    public int PersonId { get; init; }
    public string PersonName { get; init; } = string.Empty;
    public string PersonEmail { get; init; } = string.Empty;
    public string Reason { get; init; } = string.Empty; // e.g., "No compatible offered slots" / "All compatible slots taken"
    public List<string> CandidateSlotIds { get; init; } = new();
}

public sealed class PlanResult
{
    public List<Assignment> Assignments { get; } = new();
    public List<Unassigned> Unassigned { get; } = new();

    public int Week1Count => Assignments.Count(a => a.Week == Week.Week1);
    public int Week2Count => Assignments.Count(a => a.Week == Week.Week2);
}