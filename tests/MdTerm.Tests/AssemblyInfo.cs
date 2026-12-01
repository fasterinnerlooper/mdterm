// Renderers write to the static AnsiConsole; tests swap AnsiConsole.Console, so they must not run in parallel.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
