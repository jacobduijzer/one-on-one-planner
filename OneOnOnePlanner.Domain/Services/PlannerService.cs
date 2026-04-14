using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using CsvHelper;
using CsvHelper.Configuration;

namespace OneOnOnePlanner.Domain.Services;

public class PlannerService
{
    private static readonly string[] Days = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday"];
    private static readonly Regex RangeRegex = new(@"^(\d{1,2}:\d{2})\s*-\s*(\d{1,2}:\d{2})$", RegexOptions.Compiled);

    public AvailabilityFile ParseAvailabilityJson(string json)
    {
        var data = JsonSerializer.Deserialize<AvailabilityFile>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        return data ?? throw new InvalidOperationException("Availability JSON could not be parsed.");
    }

    public (List<SurveyResponse> Responses, List<PlanningProblem> Problems) ParseSurveyCsv(string csvContent)
    {
        var responses = new List<SurveyResponse>();
        var problems = new List<PlanningProblem>();
        var seenEmails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var config = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            Delimiter = ";",
            BadDataFound = null,
            MissingFieldFound = null,
            HeaderValidated = null,
            IgnoreBlankLines = true,
            TrimOptions = TrimOptions.Trim
        };

        using var reader = new StringReader(csvContent);
        using var csv = new CsvReader(reader, config);

        if (!csv.Read() || !csv.ReadHeader())
        {
            problems.Add(new PlanningProblem { Type = "Csv", Message = "CSV does not contain a header row." });
            return (responses, problems);
        }

        var row = 1;
        while (csv.Read())
        {
            row++;
            var name = GetField(csv, "Name");
            var email = GetField(csv, "Email");

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(email))
            {
                problems.Add(new PlanningProblem
                {
                    Type = "RowValidation",
                    Message = $"Row {row}: Name and Email are required.",
                    Email = string.IsNullOrWhiteSpace(email) ? null : email
                });
                continue;
            }

            if (!seenEmails.Add(email))
            {
                problems.Add(new PlanningProblem
                {
                    Type = "DuplicateResponse",
                    Message = $"Row {row}: duplicate response for {email}. Only first response is used.",
                    Email = email
                });
                continue;
            }

            var response = new SurveyResponse
            {
                Name = name,
                Email = email
            };

            foreach (var day in Days)
            {
                var value = GetField(csv, day);
                response.AvailabilityByDay[day] = ParseDayRanges(value, row, day, email, problems);
            }

            if (response.AvailabilityByDay.Values.All(v => v.Count == 0))
            {
                problems.Add(new PlanningProblem
                {
                    Type = "NoAvailability",
                    Message = $"Row {row}: {email} has no selected time slots.",
                    Email = email
                });
            }

            responses.Add(response);
        }

        return (responses, problems);
    }

    public PlanningResult BuildPlan(AvailabilityFile availability, List<SurveyResponse> responses, List<PlanningProblem>? initialProblems = null)
    {
        var result = new PlanningResult
        {
            Responses = responses,
            Slots = BuildSlots(availability)
        };

        if (initialProblems is not null)
        {
            result.Problems.AddRange(initialProblems);
        }

        var slotLookup = result.Slots
            .GroupBy(s => SlotKey(s.Week, s.Day, s.Start, s.End))
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        foreach (var response in responses)
        {
            foreach (var day in response.AvailabilityByDay)
            {
                foreach (var range in day.Value)
                {
                    var exists = slotLookup.ContainsKey(SlotKey("Week1", day.Key, range.Start, range.End)) ||
                                 slotLookup.ContainsKey(SlotKey("Week2", day.Key, range.Start, range.End));

                    if (!exists)
                    {
                        result.Problems.Add(new PlanningProblem
                        {
                            Type = "SlotMismatch",
                            Email = response.Email,
                            Message = $"{response.Email}: selected {day.Key} {range.Start:HH\\:mm}-{range.End:HH\\:mm}, but this slot is not in availability.json."
                        });
                    }
                }
            }
        }

        var personCandidates = responses
            .Select(r => new
            {
                Response = r,
                Candidates = GetCandidates(r, result.Slots).OrderBy(c => c.Week).ThenBy(c => DayOrder(c.Day)).ThenBy(c => c.Start).ToList()
            })
            .OrderBy(x => x.Candidates.Count)
            .ThenBy(x => x.Response.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var usedSlots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var dayLoad = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var fridayCount = 0;

        foreach (var item in personCandidates)
        {
            if (item.Candidates.Count == 0)
            {
                result.UnplannedPeople.Add(new UnplannedPerson
                {
                    Name = item.Response.Name,
                    Email = item.Response.Email,
                    Reason = "No matching slot between response and availability file."
                });
                continue;
            }

            // Pick the slot on the least-loaded day to spread meetings evenly.
            var chosen = item.Candidates
                .Where(c => !usedSlots.Contains(SlotKey(c.Week, c.Day, c.Start, c.End)))
                .Where(c => !c.IsFriday || fridayCount < 1)
                .OrderBy(c => dayLoad.GetValueOrDefault($"{c.Week}|{c.Day}", 0))
                .ThenBy(c => c.Week)
                .ThenBy(c => DayOrder(c.Day))
                .ThenBy(c => c.Start)
                .FirstOrDefault();

            if (chosen is null)
            {
                result.UnplannedPeople.Add(new UnplannedPerson
                {
                    Name = item.Response.Name,
                    Email = item.Response.Email,
                    Reason = "No free slot remains after assigning others (Friday limited to one meeting)."
                });
                continue;
            }

            usedSlots.Add(SlotKey(chosen.Week, chosen.Day, chosen.Start, chosen.End));
            var loadKey = $"{chosen.Week}|{chosen.Day}";
            dayLoad[loadKey] = dayLoad.GetValueOrDefault(loadKey, 0) + 1;
            if (chosen.IsFriday)
            {
                fridayCount++;
            }

            result.PlannedMeetings.Add(new PlannedMeeting
            {
                Name = item.Response.Name,
                Email = item.Response.Email,
                Slot = chosen
            });
        }

        if (fridayCount >= 1)
        {
            var fridayUnplanned = result.UnplannedPeople.Count(x => responses.Any(r => r.Email.Equals(x.Email, StringComparison.OrdinalIgnoreCase) && r.AvailabilityByDay.TryGetValue("Friday", out var v) && v.Count > 0));
            if (fridayUnplanned > 0)
            {
                result.Problems.Add(new PlanningProblem
                {
                    Type = "FridayCapacity",
                    Message = $"Friday capacity reached: only 1 Friday meeting allowed; {fridayUnplanned} additional Friday-capable people were not scheduled on Friday."
                });
            }
        }

        return result;
    }

    private static List<PlannerSlot> BuildSlots(AvailabilityFile availability)
    {
        var slots = new List<PlannerSlot>();
        AddWeekSlots("Week1", availability.Availability.Week1, slots);
        AddWeekSlots("Week2", availability.Availability.Week2, slots);
        return slots;
    }

    private static void AddWeekSlots(string week, Dictionary<string, List<string>> source, List<PlannerSlot> target)
    {
        foreach (var day in source)
        {
            foreach (var value in day.Value)
            {
                if (!TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start))
                {
                    continue;
                }

                target.Add(new PlannerSlot
                {
                    Week = week,
                    Day = day.Key,
                    Start = start,
                    End = start.AddMinutes(30)
                });
            }
        }
    }

    private static List<PlannerSlot> GetCandidates(SurveyResponse response, List<PlannerSlot> slots)
    {
        var candidates = new List<PlannerSlot>();
        foreach (var day in response.AvailabilityByDay)
        {
            foreach (var range in day.Value)
            {
                candidates.AddRange(slots.Where(s =>
                    s.Day.Equals(day.Key, StringComparison.OrdinalIgnoreCase) &&
                    s.Start == range.Start &&
                    s.End == range.End));
            }
        }

        return candidates
            .GroupBy(c => SlotKey(c.Week, c.Day, c.Start, c.End), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();
    }

    private static List<TimeRange> ParseDayRanges(string? dayValue, int row, string day, string email, List<PlanningProblem> problems)
    {
        var list = new List<TimeRange>();
        if (string.IsNullOrWhiteSpace(dayValue))
        {
            return list;
        }

        var tokens = dayValue
            .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        foreach (var token in tokens)
        {
            var match = RangeRegex.Match(token);
            if (!match.Success)
            {
                problems.Add(new PlanningProblem
                {
                    Type = "TimeRangeFormat",
                    Email = email,
                    Message = $"Row {row}: '{token}' in {day} is not in the expected format HH:mm - HH:mm."
                });
                continue;
            }

            if (!TimeOnly.TryParseExact(match.Groups[1].Value, ["HH:mm", "H:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var start))
            {
                problems.Add(new PlanningProblem
                {
                    Type = "TimeParse",
                    Email = email,
                    Message = $"Row {row}: could not parse '{token}' in {day}."
                });
                continue;
            }

            list.Add(new TimeRange { Start = start, End = start.AddMinutes(30) });
        }

        return list;
    }

    private static string? GetField(CsvReader csv, string header)
    {
        try
        {
            return csv.GetField(header);
        }
        catch
        {
            return null;
        }
    }

    private static string SlotKey(string week, string day, TimeOnly start, TimeOnly end) =>
        $"{week}|{day}|{start:HH\\:mm}|{end:HH\\:mm}";

    private static int DayOrder(string day) => day.ToLowerInvariant() switch
    {
        "monday" => 1,
        "tuesday" => 2,
        "wednesday" => 3,
        "thursday" => 4,
        "friday" => 5,
        _ => 99
    };
}
