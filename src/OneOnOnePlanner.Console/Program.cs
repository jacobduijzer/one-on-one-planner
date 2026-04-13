using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OneOnOnePlanner.Core;

var host = Host.CreateDefaultBuilder(args)
    .ConfigureAppConfiguration((context, config) =>
    {
    })
    .Build();

var configuration = host.Services.GetRequiredService<IConfiguration>();

var availabilityConfig = configuration.GetSection("Availability").Get<Dictionary<string, Dictionary<string, List<string>>>>();

var allSlots = availabilityConfig.SelectMany(week =>
    week.Value.SelectMany(day =>
        day.Value.Select(time =>
            new Slot(
                Enum.Parse<Week>(week.Key, ignoreCase: true),
                Enum.Parse<DayOfWeek>(day.Key, ignoreCase: true),
                TimeOnly.Parse(time)
            )
        )
    )
).ToList();

Console.WriteLine("Available slots");
foreach (var slot in allSlots.OrderBy(x => x.Week).ThenBy(x => x.Day))
{
    Console.WriteLine($"{slot.Week} - {slot.Day} at {slot.Time}");
}



