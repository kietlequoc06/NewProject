namespace BookstorePOS.Domain.Contracts.Auth;

public interface IBookstoreAuthEnvironment : IAsyncDisposable
{
    IAuthService AuthService { get; }
    IStaffService StaffService { get; }
    Task InitializeAsync(CancellationToken cancellationToken = default);
}
