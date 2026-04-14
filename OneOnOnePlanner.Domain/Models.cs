namespace OneOnOnePlanner.Domain;

public class AvailabilityFile
{
    public AvailabilityRoot Availability { get; set; } = new();
}

public class AvailabilityRoot
{
    public Dictionary<string, List<string>> Week1 { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, List<string>> Week2 { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public class SurveyResponse
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public Dictionary<string, List<TimeRange>> AvailabilityByDay { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public class TimeRange
{
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
}

public class PlannerSlot
{
    public string Week { get; set; } = string.Empty;
    public string Day { get; set; } = string.Empty;
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
    public bool IsFriday => Day.Equals("Friday", StringComparison.OrdinalIgnoreCase);
    public string Label => $"{Week} {Day} {Start:HH\\:mm}-{End:HH\\:mm}";
}

public class PlannedMeeting
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public PlannerSlot Slot { get; set; } = new();
}

public class UnplannedPerson
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
}

public class PlanningProblem
{
    public string Type { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? Email { get; set; }
}

public class PlanningResult
{
    public List<SurveyResponse> Responses { get; set; } = [];
    public List<PlannerSlot> Slots { get; set; } = [];
    public List<PlannedMeeting> PlannedMeetings { get; set; } = [];
    public List<UnplannedPerson> UnplannedPeople { get; set; } = [];
    public List<PlanningProblem> Problems { get; set; } = [];
}
