using OneOnOnePlanner.Domain;
using OneOnOnePlanner.Domain.Services;

namespace OneOnOnePlanner.Tests;

public class PlannerServiceTests
{
    private readonly PlannerService _service = new();

    [Fact]
    public void ParseSurveyCsv_ParsesSemicolonDelimitedRows()
    {
        var csv =
            "Id;Start time;Completion time;Email;Name;Monday;Tuesday;Wednesday;Thursday;Friday\n" +
            "1;28/10/2025 09:43;28/10/2025 09:44;person1@example.com;Person 1;\"14:00 - 14:30;\";;;;\n";

        var (responses, problems) = _service.ParseSurveyCsv(csv);

        Assert.Single(responses);
        Assert.DoesNotContain(problems, p => p.Type == "Csv");
        Assert.Equal("Person 1", responses[0].Name);
        Assert.Single(responses[0].AvailabilityByDay["Monday"]);
    }

    [Fact]
    public void BuildPlan_AssignsPeopleToSlots_WhenMatchesExist()
    {
        var availability = _service.ParseAvailabilityJson(
            """
            {
              "availability": {
                "week1": {
                  "Monday": ["14:00", "14:45"]
                },
                "week2": {
                  "Monday": ["14:00"]
                }
              }
            }
            """);

        var csv =
            "Id;Start time;Completion time;Email;Name;Monday;Tuesday;Wednesday;Thursday;Friday\n" +
            "1;d;d;p1@example.com;Person 1;\"14:00 - 14:30;\";;;;\n" +
            "2;d;d;p2@example.com;Person 2;\"14:45 - 15:15;\";;;;\n";

        var (responses, problems) = _service.ParseSurveyCsv(csv);
        var plan = _service.BuildPlan(availability, responses, problems);

        Assert.Equal(2, plan.PlannedMeetings.Count);
        Assert.Empty(plan.UnplannedPeople);
    }

    [Fact]
    public void BuildPlan_LeavesPersonUnplanned_WhenNoMatchingSlotExists()
    {
        var availability = _service.ParseAvailabilityJson(
            """
            {
              "availability": {
                "week1": { "Monday": ["14:00"] },
                "week2": { "Monday": [] }
              }
            }
            """);

        var csv =
            "Id;Start time;Completion time;Email;Name;Monday;Tuesday;Wednesday;Thursday;Friday\n" +
            "1;d;d;p1@example.com;Person 1;\"14:45 - 15:15;\";;;;\n";

        var (responses, problems) = _service.ParseSurveyCsv(csv);
        var plan = _service.BuildPlan(availability, responses, problems);

        Assert.Empty(plan.PlannedMeetings);
        Assert.Single(plan.UnplannedPeople);
        Assert.Contains(plan.Problems, p => p.Type == "SlotMismatch");
    }

    [Fact]
    public void BuildPlan_EnforcesSingleFridayMeeting()
    {
        var availability = _service.ParseAvailabilityJson(
            """
            {
              "availability": {
                "week1": { "Friday": ["10:00", "10:45"] },
                "week2": { "Friday": [] }
              }
            }
            """);

        var csv =
            "Id;Start time;Completion time;Email;Name;Monday;Tuesday;Wednesday;Thursday;Friday\n" +
            "1;d;d;p1@example.com;Person 1;;;;;\"10:00 - 10:30;\"\n" +
            "2;d;d;p2@example.com;Person 2;;;;;\"10:45 - 11:15;\"\n";

        var (responses, problems) = _service.ParseSurveyCsv(csv);
        var plan = _service.BuildPlan(availability, responses, problems);

        Assert.Single(plan.PlannedMeetings, m => m.Slot.Day == "Friday");
        Assert.Single(plan.UnplannedPeople);
    }

    [Fact]
    public void ParseSurveyCsv_ReportsInvalidTimeFormat()
    {
        var csv =
            "Id;Start time;Completion time;Email;Name;Monday;Tuesday;Wednesday;Thursday;Friday\n" +
            "1;d;d;p1@example.com;Person 1;\"invalid;\";;;;\n";

        var (_, problems) = _service.ParseSurveyCsv(csv);

        Assert.Contains(problems, p => p.Type == "TimeRangeFormat");
    }
}
