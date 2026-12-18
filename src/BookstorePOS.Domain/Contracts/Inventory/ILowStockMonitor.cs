namespace BookstorePOS.Domain.Contracts.Inventory;

public interface ILowStockMonitor : IAsyncDisposable
{
    IReadOnlyList<LowStockAlertDto> LatestAlerts { get; }
    DateTime? LastCheckedAtUtc { get; }
    bool IsRunning { get; }

    event EventHandler<IReadOnlyList<LowStockAlertDto>>? AlertsUpdated;

    Task<IReadOnlyList<LowStockAlertDto>> RefreshNowAsync(CancellationToken cancellationToken = default);
    void Start(TimeSpan interval);
    Task StopAsync(CancellationToken cancellationToken = default);
}
