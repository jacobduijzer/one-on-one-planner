# AGENTS.md

Project: 1:1 planner
Stack: .NET 10, Blazor, xunit

## Purpose

This file defines how AI agents work in this repository. 

- Root `AGENTS.md` holds the global workflow, repository structure, release and automation policy, and skill-catalog maintenance rules.
- This repository currently uses only the root `AGENTS.md`; add a nearer local `AGENTS.md` only when a subtree needs stricter or more specialized rules.
- The responsibility of this repo is to create an application that can schedule 1:1 meetings between me and a list of people from my teams.

## Solution Topology

- Important areas
  - `./`: the root directory, holding the dotnet solution file (.slnx)
  - `src/`: directory for the .NET projects
  - `tests/`: directory for the .NET test projects, using xunit

## Available slots

My availability slots are stored in `OneOnOnePlanner.Web/appsettings.json` under the `Availability` key. To update my slots, edit that file directly — no separate JSON file is needed.

The format is:

```json
{
  "Availability": {
    "Week1": {
      "Monday": ["14:00", "14:45", "15:30"],
      "Tuesday": ["14:30", "15:15", "16:00"],
      "Wednesday": ["08:30", "10:00", "10:45", "11:30", "13:00", "13:45", "14:30", "15:15", "15:45"],
      "Thursday": ["08:30", "10:00"],
      "Friday": ["08:30", "10:00", "10:45", "11:30", "13:30", "14:15", "15:00", "15:45"]
    },
    "Week2": {
      "Monday": ["14:00", "14:45", "15:30"],
      "Tuesday": ["14:30", "15:15"],
      "Wednesday": ["08:30", "10:00", "10:45", "11:30", "13:00", "13:45", "14:30", "15:15", "15:45"],
      "Thursday": ["08:30", "10:00"]
    }
  }
}
```

I have two weeks, in week 1 I work 5 days in week 2 I work 4 days. I want to have 15 minutes between slots. As I provide this input myself, no real logic needs to be provided here. My 1:1 conversations are 30 minutes long, so 14:00 means actually 14:00 - 14:30.

## The functionality

I send out a form to all my team members, asking which of these slots are working for them. I can export the answers in this format (csv):

- Semicolon-delimited CSV
- Columns include: `Name`, `Email`, `Monday`, `Tuesday`, `Wednesday`, `Thursday`, `Friday`
- Day columns contain one or more time ranges like `14:00 - 14:30;14:45 - 15:15;` (quoted)
- Hours may be single- or double-digit (`8:30` and `08:30` are both accepted)

Example:

```csv
Id;Start time;Completion time;Email;Name;Monday;Tuesday;Wednesday;Thursday;Friday
1;28/10/2025 09:43;28/10/2025 09:44;person1@example.com;Person 1;"14:00 - 14:30;14:45 - 15:15;15:30 - 16:00;";"15:15 - 15:45;14:30 - 15:00;";;"10:00 - 10:30;";
2;28/10/2025 09:43;28/10/2025 09:47;person1@example.com;Person2;"14:00 - 14:30;14:45 - 15:15;";;"10:00 - 10:30;10:45 - 11:15;11:30 - 12:00;13:00 - 13:30;13:45 - 14:15;14:30 - 15:00;15:15 - 15:30;15:45 - 16:15;";;"10:00 - 10:30;10:45 - 11:15;11:30 - 12:00;"
```
 
The Friday is just so I know they are available on Friday. I can only do 1 Friday, so that is the only day I can plan them if they want to be on Friday.

## The application

I want to have a simple application, where I can upload the csv file, it will parse it, and show all 1:1 conversations that can be planned. I also want to see if there are problems.

It should be a simple blazor site, single page is fine. I want unit tests though.
