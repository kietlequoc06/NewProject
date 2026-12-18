using BookstorePOS.Application.Abstractions;
using BookstorePOS.Domain.Contracts.Inventory;

namespace BookstorePOS.Application.Services;

public sealed class LowStockMonitor : ILowStockMonitor
{
    private sealed record MonitorSnapshot(
        IReadOnlyList<LowStockAlertDto> Alerts,
        DateTime? LastCheckedAtUtc);

    private readonly IInventoryRepository _inventoryRepository;
    private readonly object _lifecycleLock = new();

    private MonitorSnapshot _snapshot = new(Array.Empty<LowStockAlertDto>(), null);
    private CancellationTokenSource? _pollingCts;
    private Task? _pollingTask;
    private bool _isRunning;
    private bool _disposed;

    public LowStockMonitor(IInventoryRepository inventoryRepository)
    {
        _inventoryRepository = inventoryRepository ?? throw new ArgumentNullException(nameof(inventoryRepository));
    }

    public IReadOnlyList<LowStockAlertDto> LatestAlerts => Volatile.Read(ref _snapshot).Alerts;

    public DateTime? LastCheckedAtUtc => Volatile.Read(ref _snapshot).LastCheckedAtUtc;

    public bool IsRunning
    {
        get
        {
            lock (_lifecycleLock)
            {
                return _isRunning;
            }
        }
    }

    public event EventHandler<IReadOnlyList<LowStockAlertDto>>? AlertsUpdated;

    public async Task<IReadOnlyList<LowStockAlertDto>> RefreshNowAsync(CancellationToken cancellationToken = default)
    {
        var books = await _inventoryRepository
            .GetLowStockBooksAsync(includeInactive: false, cancellationToken)
            .ConfigureAwait(false);

        var alerts = InventoryService.BuildSortedLowStockAlerts(books);
        var checkedAtUtc = DateTime.UtcNow;

        Volatile.Write(ref _snapshot, new MonitorSnapshot(alerts, checkedAtUtc));
        RaiseAlertsUpdated(alerts);

        return alerts;
    }

    public void Start(TimeSpan interval)
    {
        if (interval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(interval),
                interval,
                "Khoảng thời gian quét cảnh báo tồn kho phải lớn hơn 0.");
        }

        lock (_lifecycleLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_isRunning)
            {
                return;
            }

            var cts = new CancellationTokenSource();
            _pollingCts = cts;
            _isRunning = true;
            _pollingTask = Task.Run(() => RunPollingLoopAsync(interval, cts.Token));
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        CancellationTokenSource? ctsToCancel;
        Task? taskToAwait;

        lock (_lifecycleLock)
        {
            _isRunning = false;
            ctsToCancel = _pollingCts;
            taskToAwait = _pollingTask;
        }

        if (ctsToCancel is not null)
        {
            try
            {
                ctsToCancel.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        if (taskToAwait is not null)
        {
            try
            {
                await taskToAwait.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Monitor's own cancellation completed normally.
            }
            finally
            {
                lock (_lifecycleLock)
                {
                    if (ReferenceEquals(_pollingTask, taskToAwait))
                    {
                        _pollingTask = null;
                    }

                    if (ReferenceEquals(_pollingCts, ctsToCancel))
                    {
                        _pollingCts = null;
                        ctsToCancel?.Dispose();
                    }
                }
            }
        }
        else if (ctsToCancel is not null)
        {
            lock (_lifecycleLock)
            {
                if (ReferenceEquals(_pollingCts, ctsToCancel))
                {
                    _pollingCts = null;
                    ctsToCancel.Dispose();
                }
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        lock (_lifecycleLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        await StopAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private async Task RunPollingLoopAsync(TimeSpan interval, CancellationToken token)
    {
        try
        {
            using var timer = new PeriodicTimer(interval);

            // Perform an immediate scan on startup so UI badges populate without waiting for the first full interval.
            await ScanOnceForBackgroundAsync(token).ConfigureAwait(false);

            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
            {
                await ScanOnceForBackgroundAsync(token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Clean shutdown via StopAsync / DisposeAsync.
        }
    }

    private async Task ScanOnceForBackgroundAsync(CancellationToken token)
    {
        if (token.IsCancellationRequested)
        {
            return;
        }

        try
        {
            var books = await _inventoryRepository
                .GetLowStockBooksAsync(includeInactive: false, token)
                .ConfigureAwait(false);

            if (token.IsCancellationRequested)
            {
                return;
            }

            var alerts = InventoryService.BuildSortedLowStockAlerts(books);
            var checkedAtUtc = DateTime.UtcNow;

            Volatile.Write(ref _snapshot, new MonitorSnapshot(alerts, checkedAtUtc));

            if (!token.IsCancellationRequested)
            {
                RaiseAlertsUpdated(alerts);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Keep background monitor resilient against transient read contention; next tick will retry.
        }
    }

    private void RaiseAlertsUpdated(IReadOnlyList<LowStockAlertDto> alerts)
    {
        var handler = AlertsUpdated;
        if (handler is null)
        {
            return;
        }

        handler.Invoke(this, alerts);
    }
}
