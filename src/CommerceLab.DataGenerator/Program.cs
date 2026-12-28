using CommerceLab.Application.Telemetry;
using CommerceLab.DataGenerator;
using Microsoft.Extensions.Configuration;

const string Usage = """
    Generates invented sensor readings.

      --target console|table|eventhub   where to send them (default: console)
      --count  1..100000                how many (default: 10)
      --batch  1..1000                  how many per call (default: 100)

    Settings come from environment variables:
      table     Storage__ConnectionString
      eventhub  EventHubs__ConnectionString and EventHubs__Name
    """;

if (args.Any(argument => argument is "--help" or "-h"))
{
    Console.WriteLine(Usage);
    return 0;
}

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

try
{
    IConfiguration configuration = new ConfigurationBuilder().AddEnvironmentVariables().AddCommandLine(args).Build();
    int count = ReadNumber(configuration, "count", 10, 100_000);
    int batch = ReadNumber(configuration, "batch", 100, 1000);
    string target = configuration["target"] ?? "console";

    await using PublisherLease lease = PublisherLease.Create(target, configuration);
    foreach (SensorReading[] readings in SensorReadingFaker.Create(TimeProvider.System).GenerateLazy(count).Chunk(batch))
    {
        await lease.Publisher.PublishAsync(readings, cancellation.Token);
    }

    // The readings go to standard output, so that they can be piped. This line does not.
    Console.Error.WriteLine($"Sent {count} readings to {target}.");
    return 0;
}
catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
{
    Console.Error.WriteLine("Stopped.");
    return 1;
}
catch (ArgumentException exception)
{
    Console.Error.WriteLine(exception.Message);
    Console.Error.WriteLine();
    Console.Error.WriteLine(Usage);
    return 2;
}

static int ReadNumber(IConfiguration configuration, string name, int fallback, int maximum)
{
    string? text = configuration[name];
    if (text is null)
    {
        return fallback;
    }

    return int.TryParse(text, out int value) && value >= 1 && value <= maximum
        ? value
        : throw new ArgumentException($"--{name} must be a number from 1 to {maximum}.");
}
