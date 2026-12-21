// Compares the chat evals on the game's default model and a free one, within 20 requests a minute.
// Run from the repository root:  dotnet run scripts/chat-evals.cs
// Options after -- go to the evals and replace the ones below, such as  -- --cases 4
#:property PublishAot=false

using System.Diagnostics;

string[] defaults =
[
    "run", "--project", "evals", "--",
    "--chat",
    "--models", "google/gemini-2.5-flash-lite,nvidia/nemotron-3.5-super-vl:free",
    "--runs", "5",
    "--per-minute", "20",
];

using var evals = Process.Start("dotnet", defaults.Concat(args));
// Ctrl+C reaches the evals too: stay alive while they write the report
Console.CancelKeyPress += (_, e) => e.Cancel = true;
evals.WaitForExit();
return evals.ExitCode;
