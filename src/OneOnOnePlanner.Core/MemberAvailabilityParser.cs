using System.Text;
using System.Text.RegularExpressions;

namespace OneOnOnePlanner.Core;

public class MemberAvailabilityParser
{
    private static readonly string[] Days = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday"];
    private static readonly Regex RangePattern = new(@"(\d{1,2}:\d{2})\s*-\s*(\d{1,2}:\d{2})", RegexOptions.Compiled);

    public static List<Person> Parse(string filePath)
    {
        var people = new List<Person>();
        var lines = File.ReadAllLines(filePath);

        if (lines.Length < 2)
            throw new InvalidOperationException("CSV appears empty or has only headers.");

        var header = lines[0].Split(';');

        for (int i = 1; i < lines.Length; i++)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line)) continue;

            var fields = SplitCsvLine(line);
            if (fields.Length < 5) continue;

            var p = new Person
            {
                Email = fields[3].Trim(),
                Name = fields[4].Trim()
            };

            for (var d = 0; d < Days.Length; d++)
            {
                var columnIndex = 5 + d;
                if (columnIndex >= fields.Length) break;

                var dayKey = Days[d];
                var cell = fields[columnIndex].Trim();

                if (string.IsNullOrWhiteSpace(cell) || cell.Contains("none", StringComparison.OrdinalIgnoreCase))
                    continue;

                var times = ParseTimeRanges(cell);
                if (times.Count > 0)
                    p.Availability[(DayOfWeek)((int)DayOfWeek.Monday + d)] = times;
            }

            people.Add(p);
        }

        return people;
    }

    private static string[] SplitCsvLine(string line)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;

        foreach (var ch in line)
        {
            if (ch == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }

            if (ch == ';' && !inQuotes)
            {
                result.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(ch);
            }
        }

        result.Add(current.ToString());
        return result.ToArray();
    }

    private static List<TimeOnly> ParseTimeRanges(string cell)
    {
        var list = new List<TimeOnly>();

        foreach (Match m in RangePattern.Matches(cell))
        {
            var startStr = m.Groups[1].Value;
            var endStr = m.Groups[2].Value;

            if (!TimeOnly.TryParse(startStr, out var start) ||
                !TimeOnly.TryParse(endStr, out var end))
                continue;

            if (end.ToTimeSpan() - start.ToTimeSpan() == TimeSpan.FromMinutes(30))
                list.Add(start);
        }

        list.Sort();
        list = list.Distinct().ToList();
        return list;
    }
}
