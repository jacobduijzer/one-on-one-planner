namespace OneOnOnePlanner.Core;

public sealed class PlannerOptions
{
    /// <summary>Prefer keeping |W1-W2| small. If false, ignore balance and just place earliest available slot.</summary>
    public bool PreferBalancedWeeks { get; init; } = true;

    /// <summary>If true, try to place into the week with fewer assignments first.</summary>
    public bool PreferLessLoadedWeekFirst { get; init; } = true;
}

public class Planner
{
    private List<Slot> _slots = new();
    private List<Person> _input;

    public void LoadSlots(List<Slot> slots) => _slots = slots;

    public void LoadInput(string path) => _input = MemberAvailabilityParser.Parse(path);

    public PlanResult Plan()
    {
        var options = new PlannerOptions();

        var result = new PlanResult();
        var edges = BuildCandidates(_input, byDayTimeIndex, out var notOffered);

        // Track free/busy for slots
        var slotTaken = new HashSet<string>(); // SlotId
        // Quick lookup: SlotId -> Slot
        var slotById = allSlots.ToDictionary(s => s.Id, s => s);

        int week1 = 0, week2 = 0;

        // Order people: fewest candidates first → earliest SubmittedAt → Name → Id
        var ordered = people
            .Select(p => new
            {
                Person = p,
                Candidates = edges.TryGetValue(p.Email, out var list) ? list : new List<Slot>(),
            })
            .OrderBy(x => x.Candidates.Count)
            .ThenBy(x => x.Person.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Person.Email)
            .ToList();

        foreach (var item in ordered)
        {
            var p = item.Person;
            var candidates = item.Candidates;

            if (candidates.Count == 0)
            {
                result.Unassigned.Add(new Unassigned
                {
                    PersonName = p.Name,
                    PersonEmail = p.Email,
                    Reason = "No compatible offered slots",
                    CandidateSlotIds = new() // none
                });
                continue;
            }

            // Pick best candidate with tie-breakers.
            var chosen = ChooseBestSlot(
                candidates, slotTaken,
                preferBalanced: options.PreferBalancedWeeks,
                preferLessLoadedWeekFirst: options.PreferLessLoadedWeekFirst,
                week1Count: week1,
                week2Count: week2
            );

            if (chosen is null)
            {
                result.Unassigned.Add(new Unassigned
                {
                    PersonName = p.Name,
                    PersonEmail = p.Email,
                    Reason = "All compatible slots already taken",
                    CandidateSlotIds = candidates.Select(s => s.Id).ToList()
                });
                continue;
            }

            slotTaken.Add(chosen.Email);
            if (chosen.Week == Week.Week1) week1++;
            else week2++;

            result.Assignments.Add(new Assignment
            {
                PersonId = p.Id,
                PersonName = p.Name,
                PersonEmail = p.Email,
                Week = chosen.Week,
                Day = chosen.Day,
                Start = chosen.Time,
                SlotId = chosen.Email
            });
        }

        // (Optional) You can add a tiny "repair" step here for week balance swaps if desired.

        // Keep assignments deterministic and readable
        result.Assignments.Sort((a, b) =>
        {
            int c = a.Week.CompareTo(b.Week);
            if (c != 0) return c;
            c = a.Day.CompareTo(b.Day);
            if (c != 0) return c;
            c = a.Start.CompareTo(b.Start);
            if (c != 0) return c;
            return string.Compare(a.PersonName, b.PersonName, StringComparison.OrdinalIgnoreCase);
        });

        return result;
    }

    private static Slot? ChooseBestSlot(
        List<Slot> candidates,
        HashSet<string> slotTaken,
        bool preferBalanced,
        bool preferLessLoadedWeekFirst,
        int week1Count,
        int week2Count)
    {
        // Separate free candidates
        var free = candidates.Where(s => !slotTaken.Contains(s.Id)).ToList();
        if (free.Count == 0) return null;

        // Week preference: aim for the less-loaded week to keep balance tight
        Week? preferredWeek = null;
        if (preferBalanced && preferLessLoadedWeekFirst)
        {
            if (week1Count < week2Count) preferredWeek = Week.Week1;
            else if (week2Count < week1Count) preferredWeek = Week.Week2;
        }

        IEnumerable<Slot> ordered = free;

        // If a preferred week exists, try those first
        if (preferredWeek is not null)
        {
            var primary = free.Where(s => s.Week == preferredWeek).ToList();
            var secondary = free.Where(s => s.Week != preferredWeek).ToList();

            // Within each group: prefer earlier in the week (Mon..Fri) then earlier time
            primary.Sort(CompareSlotByDayTime);
            secondary.Sort(CompareSlotByDayTime);

            if (primary.Count > 0)
                ordered = primary.Concat(secondary);
            else
                ordered = secondary; // none in preferred week
        }
        else
        {
            free.Sort(CompareSlotByDayTime);
            ordered = free;
        }

        return ordered.First();
    }

    private static int CompareSlotByDayTime(Slot a, Slot b)
    {
        int c = a.Day.CompareTo(b.Day);
        if (c != 0) return c;
        c = a.Time.CompareTo(b.Time);
        if (c != 0) return c;
        // Week as final tiebreaker (Week1 before Week2 for determinism)
        return a.Week.CompareTo(b.Week);
    }

    // Build person -> list of candidate SlotIds (filtered by offered slots only)
    public static Dictionary<string, List<Slot>> BuildCandidates(
        IEnumerable<Person> people,
        Dictionary<(DayOfWeek Day, TimeOnly Time), List<Slot>> byDayTimeIndex,
        out Dictionary<string, List<(DayOfWeek Day, TimeOnly Time)>>
            notOffered // preferences that don't exist in Availability
    )
    {
        var edges = new Dictionary<int, List<Slot>>();
        notOffered = new Dictionary<int, List<(DayOfWeek, TimeOnly)>>();

        foreach (var p in people)
        {
            var list = new List<Slot>();
            foreach (var (day, times) in p.Availability)
            {
                foreach (var time in times.Distinct().OrderBy(t => t))
                {
                    if (byDayTimeIndex.TryGetValue((day, time), out var offered))
                    {
                        // Offered can contain Week1 and/or Week2 versions
                        list.AddRange(offered);
                    }
                    else
                    {
                        if (!notOffered.TryGetValue(p.Email, out var missing))
                            missing = notOffered[p.Email] = new();
                        missing.Add((day, time));
                    }
                }
            }

            // Deterministic order: Day (Mon..Sun), then Time, then Week1→Week2
            list.Sort((a, b) =>
            {
                int c = a.Day.CompareTo(b.Day);
                if (c != 0) return c;
                c = a.Time.CompareTo(b.Time);
                if (c != 0) return c;
                return a.Week.CompareTo(b.Week);
            });

            edges[p.Email] = list;
        }

        return edges;
    }
}