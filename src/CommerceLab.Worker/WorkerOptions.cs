namespace CommerceLab.Worker;

public sealed class WorkerOptions
{
    public TimeSpan OrderPollingInterval { get; set; } = TimeSpan.FromSeconds(5);

    public TimeSpan CatalogSyncInterval { get; set; } = TimeSpan.FromHours(1);
}
