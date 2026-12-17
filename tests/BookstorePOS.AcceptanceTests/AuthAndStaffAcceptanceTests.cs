using System.Text;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Enums;
using BookstorePOS.Infrastructure;

namespace BookstorePOS.AcceptanceTests;

public sealed class AuthAndStaffAcceptanceTests
{
    private const string DefaultAdminUsername = "admin";
    private const string DefaultAdminPassword = "Admin@123";
    private const string DefaultAdminFullName = "System Administrator";

    #region Factory validation

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\r\n")]
    public void CreateForSqlite_WithNullEmptyOrWhitespaceConnectionString_ThrowsArgumentException(
        string? connectionString)
    {
        var exception = Assert.ThrowsAny<ArgumentException>(
            () => AuthModuleFactory.CreateForSqlite(connectionString!));

        Assert.Equal("connectionString", exception.ParamName);
    }

    #endregion

    #region AC-01: InitializeAsync & Default Admin Seed

    [Fact]
    public async Task InitializeAsync_OnNewSqliteDatabase_CreatesSchemaAndSeedsDefaultAdminWithoutPlaintextPassword()
    {
        using var db = new TempSqliteDatabase();

        await using (var env = AuthModuleFactory.CreateForSqlite(db.ConnectionString))
        {
            await env.InitializeAsync();

            Assert.True(File.Exists(db.DbPath));

            var loginResult = await env.AuthService.LoginAsync(
                new LoginRequest(DefaultAdminUsername, DefaultAdminPassword));

            Assert.True(loginResult.Succeeded);
            Assert.Null(loginResult.ErrorMessage);
            Assert.NotNull(loginResult.Session);
            Assert.True(loginResult.Session.StaffId > 0);
            Assert.Equal(DefaultAdminUsername, loginResult.Session.Username);
            Assert.Equal(DefaultAdminFullName, loginResult.Session.FullName);
            Assert.Equal(UserRole.Admin, loginResult.Session.Role);

            var staffListResult = await env.StaffService.GetAllStaffAsync(loginResult.Session);

            Assert.True(staffListResult.Succeeded);
            Assert.Null(staffListResult.ErrorMessage);
            Assert.NotNull(staffListResult.Data);

            var seededAdmin = Assert.Single(staffListResult.Data);
            Assert.Equal(loginResult.Session.StaffId, seededAdmin.Id);
            Assert.Equal(DefaultAdminUsername, seededAdmin.Username);
            Assert.Equal(DefaultAdminFullName, seededAdmin.FullName);
            Assert.Equal(UserRole.Admin, seededAdmin.Role);
            Assert.True(seededAdmin.IsActive);
        }

        Assert.False(db.ContainsPlaintext(DefaultAdminPassword));
    }

    [Fact]
    public async Task InitializeAsync_CalledMultipleTimes_IsIdempotentAndDoesNotDuplicateAdmin()
    {
        using var db = new TempSqliteDatabase();

        await using (var env = AuthModuleFactory.CreateForSqlite(db.ConnectionString))
        {
            await env.InitializeAsync();
            await env.InitializeAsync();
            await env.InitializeAsync();
        }

        await using var reopenedEnv = AuthModuleFactory.CreateForSqlite(db.ConnectionString);
        await reopenedEnv.InitializeAsync();

        var loginResult = await reopenedEnv.AuthService.LoginAsync(
            new LoginRequest(DefaultAdminUsername, DefaultAdminPassword));

        Assert.True(loginResult.Succeeded);
        Assert.NotNull(loginResult.Session);

        var staffListResult = await reopenedEnv.StaffService.GetAllStaffAsync(loginResult.Session);

        Assert.True(staffListResult.Succeeded);
        Assert.NotNull(staffListResult.Data);
        var admin = Assert.Single(staffListResult.Data);
        Assert.Equal(DefaultAdminUsername, admin.Username);
    }

    #endregion

    #region AC-02: LoginAsync

    [Theory]
    [InlineData("admin")]
    [InlineData("ADMIN")]
    [InlineData("  ADMIN ")]
    [InlineData("  AdMiN  ")]
    public async Task LoginAsync_WithCaseInsensitiveAndUntrimmedUsername_Succeeds(string usernameInput)
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvAsync(db);

        var result = await env.AuthService.LoginAsync(
            new LoginRequest(usernameInput, DefaultAdminPassword));

        Assert.True(result.Succeeded);
        Assert.Null(result.ErrorMessage);
        Assert.NotNull(result.Session);
        Assert.True(result.Session.StaffId > 0);
        Assert.Equal(DefaultAdminUsername, result.Session.Username);
        Assert.Equal(DefaultAdminFullName, result.Session.FullName);
        Assert.Equal(UserRole.Admin, result.Session.Role);
    }

    [Theory]
    [InlineData("admin@123")]
    [InlineData("ADMIN@123")]
    [InlineData(" Admin@123")]
    [InlineData("Admin@123 ")]
    [InlineData("WrongPass@123")]
    public async Task LoginAsync_WithWrongCaseUntrimmedOrIncorrectPassword_ReturnsFailure(string wrongPassword)
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvAsync(db);

        var result = await env.AuthService.LoginAsync(
            new LoginRequest(DefaultAdminUsername, wrongPassword));

        Assert.False(result.Succeeded);
        Assert.Null(result.Session);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task LoginAsync_WithNonExistentAccount_ReturnsFailure()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvAsync(db);

        var result = await env.AuthService.LoginAsync(
            new LoginRequest("ghost_user", DefaultAdminPassword));

        Assert.False(result.Succeeded);
        Assert.Null(result.Session);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task LoginAsync_WithNullRequest_ReturnsFailure()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvAsync(db);

        var result = await env.AuthService.LoginAsync(null!);

        Assert.False(result.Succeeded);
        Assert.Null(result.Session);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Theory]
    [InlineData(null, DefaultAdminPassword)]
    [InlineData("", DefaultAdminPassword)]
    [InlineData("   ", DefaultAdminPassword)]
    [InlineData(DefaultAdminUsername, null)]
    [InlineData(DefaultAdminUsername, "")]
    [InlineData(DefaultAdminUsername, "   ")]
    public async Task LoginAsync_WithNullEmptyOrWhitespaceCredentials_ReturnsFailure(
        string? username,
        string? password)
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvAsync(db);

        var result = await env.AuthService.LoginAsync(new LoginRequest(username!, password!));

        Assert.False(result.Succeeded);
        Assert.Null(result.Session);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    #endregion

    #region AC-03: HasPermission

    [Fact]
    public async Task HasPermission_WithNullSession_ReturnsFalseForAllRoles()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvAsync(db);

        Assert.False(env.AuthService.HasPermission(null, UserRole.Admin));
        Assert.False(env.AuthService.HasPermission(null, UserRole.Cashier));
    }

    [Fact]
    public async Task HasPermission_WithAdminAndCashierSessions_EnforcesRoleHierarchy()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvAsync(db);

        var adminSession = await LoginDefaultAdminAsync(env);
        var cashierSession = await CreateAndLoginCashierAsync(env, adminSession, "cashier_perm", "Pass@123", "Thu Ngan A");

        Assert.True(env.AuthService.HasPermission(adminSession, UserRole.Admin));
        Assert.True(env.AuthService.HasPermission(adminSession, UserRole.Cashier));

        Assert.True(env.AuthService.HasPermission(cashierSession, UserRole.Cashier));
        Assert.False(env.AuthService.HasPermission(cashierSession, UserRole.Admin));
    }

    #endregion

    #region AC-04: CreateStaffAsync

    [Fact]
    public async Task CreateStaffAsync_WithNullActorOrCashierActor_ReturnsFailure()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvAsync(db);

        var adminSession = await LoginDefaultAdminAsync(env);
        var cashierSession = await CreateAndLoginCashierAsync(env, adminSession, "cashier_actor", "Pass@123", "Cashier Actor");

        var request = new CreateStaffRequest("nv01", "Pass123", "Nguyen A", UserRole.Cashier);

        var nullActorResult = await env.StaffService.CreateStaffAsync(null, request);
        Assert.False(nullActorResult.Succeeded);
        Assert.Null(nullActorResult.Data);
        Assert.False(string.IsNullOrWhiteSpace(nullActorResult.ErrorMessage));

        var cashierActorResult = await env.StaffService.CreateStaffAsync(cashierSession, request);
        Assert.False(cashierActorResult.Succeeded);
        Assert.Null(cashierActorResult.Data);
        Assert.False(string.IsNullOrWhiteSpace(cashierActorResult.ErrorMessage));
    }

    [Fact]
    public async Task CreateStaffAsync_WithNullRequest_ReturnsFailure()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvAsync(db);
        var adminSession = await LoginDefaultAdminAsync(env);

        var result = await env.StaffService.CreateStaffAsync(adminSession, null!);

        Assert.False(result.Succeeded);
        Assert.Null(result.Data);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Theory]
    [InlineData(null, "Pass123", "Nguyen A", UserRole.Cashier)]
    [InlineData("", "Pass123", "Nguyen A", UserRole.Cashier)]
    [InlineData("   ", "Pass123", "Nguyen A", UserRole.Cashier)]
    [InlineData("ab", "Pass123", "Nguyen A", UserRole.Cashier)]
    [InlineData("  ab  ", "Pass123", "Nguyen A", UserRole.Cashier)]
    [InlineData("nv 01", "Pass123", "Nguyen A", UserRole.Cashier)]
    [InlineData("nv\t01", "Pass123", "Nguyen A", UserRole.Cashier)]
    [InlineData("nv01", null, "Nguyen A", UserRole.Cashier)]
    [InlineData("nv01", "", "Nguyen A", UserRole.Cashier)]
    [InlineData("nv01", "12345", "Nguyen A", UserRole.Cashier)]
    [InlineData("nv01", "Pass123", null, UserRole.Cashier)]
    [InlineData("nv01", "Pass123", "", UserRole.Cashier)]
    [InlineData("nv01", "Pass123", "   ", UserRole.Cashier)]
    [InlineData("nv01", "Pass123", "Nguyen A", (UserRole)0)]
    [InlineData("nv01", "Pass123", "Nguyen A", (UserRole)999)]
    public async Task CreateStaffAsync_WithInvalidInput_ReturnsFailure(
        string? username,
        string? password,
        string? fullName,
        UserRole role)
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvAsync(db);
        var adminSession = await LoginDefaultAdminAsync(env);

        var result = await env.StaffService.CreateStaffAsync(
            adminSession,
            new CreateStaffRequest(username!, password!, fullName!, role));

        Assert.False(result.Succeeded);
        Assert.Null(result.Data);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task CreateStaffAsync_WithUsernameLongerThan50Characters_ReturnsFailure()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvAsync(db);
        var adminSession = await LoginDefaultAdminAsync(env);

        var overLengthUsername = new string('a', 51);
        var result = await env.StaffService.CreateStaffAsync(
            adminSession,
            new CreateStaffRequest(overLengthUsername, "Pass123", "Too Long Username", UserRole.Cashier));

        Assert.False(result.Succeeded);
        Assert.Null(result.Data);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task CreateStaffAsync_WithBoundaryValidLengths_Succeeds()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvAsync(db);
        var adminSession = await LoginDefaultAdminAsync(env);

        var minBoundaryResult = await env.StaffService.CreateStaffAsync(
            adminSession,
            new CreateStaffRequest("  nv1  ", "123456", "  Min Length  ", UserRole.Cashier));

        Assert.True(minBoundaryResult.Succeeded);
        Assert.Null(minBoundaryResult.ErrorMessage);
        Assert.NotNull(minBoundaryResult.Data);
        Assert.True(minBoundaryResult.Data.Id > 0);
        Assert.Equal("nv1", minBoundaryResult.Data.Username);
        Assert.Equal("Min Length", minBoundaryResult.Data.FullName);
        Assert.Equal(UserRole.Cashier, minBoundaryResult.Data.Role);
        Assert.True(minBoundaryResult.Data.IsActive);

        var maxUsername = new string('u', 50);
        var maxBoundaryResult = await env.StaffService.CreateStaffAsync(
            adminSession,
            new CreateStaffRequest(maxUsername, "Pass@50", "Max Length User", UserRole.Admin));

        Assert.True(maxBoundaryResult.Succeeded);
        Assert.NotNull(maxBoundaryResult.Data);
        Assert.Equal(maxUsername, maxBoundaryResult.Data.Username);
        Assert.Equal(UserRole.Admin, maxBoundaryResult.Data.Role);
        Assert.True(maxBoundaryResult.Data.IsActive);
    }

    [Fact]
    public async Task CreateStaffAsync_WithDuplicateUsernameIgnoringCase_ReturnsFailure()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvAsync(db);
        var adminSession = await LoginDefaultAdminAsync(env);

        var duplicateAdminResult = await env.StaffService.CreateStaffAsync(
            adminSession,
            new CreateStaffRequest("Admin", "Another@123", "Duplicate Admin", UserRole.Admin));

        Assert.False(duplicateAdminResult.Succeeded);
        Assert.Null(duplicateAdminResult.Data);
        Assert.False(string.IsNullOrWhiteSpace(duplicateAdminResult.ErrorMessage));

        var firstCreate = await env.StaffService.CreateStaffAsync(
            adminSession,
            new CreateStaffRequest("Cashier01", "Pass@123", "Nguyen Van A", UserRole.Cashier));

        Assert.True(firstCreate.Succeeded);
        Assert.NotNull(firstCreate.Data);

        var duplicateCashierResult = await env.StaffService.CreateStaffAsync(
            adminSession,
            new CreateStaffRequest("cashier01", "Pass@456", "Nguyen Van B", UserRole.Cashier));

        Assert.False(duplicateCashierResult.Succeeded);
        Assert.Null(duplicateCashierResult.Data);
        Assert.False(string.IsNullOrWhiteSpace(duplicateCashierResult.ErrorMessage));
    }

    [Fact]
    public async Task CreateStaffAsync_PersistsToSqliteAcrossEnvironmentRestartsAndAllowsImmediateLogin()
    {
        using var db = new TempSqliteDatabase();
        const string newPassword = "StaffSecret#2026";
        int createdStaffId;

        await using (var env = await CreateInitializedEnvAsync(db))
        {
            var adminSession = await LoginDefaultAdminAsync(env);
            var createResult = await env.StaffService.CreateStaffAsync(
                adminSession,
                new CreateStaffRequest("cashier_persist", newPassword, "Tran Thi B", UserRole.Cashier));

            Assert.True(createResult.Succeeded);
            Assert.Null(createResult.ErrorMessage);
            Assert.NotNull(createResult.Data);
            Assert.True(createResult.Data.Id > 0);
            Assert.Equal("cashier_persist", createResult.Data.Username);
            Assert.Equal("Tran Thi B", createResult.Data.FullName);
            Assert.Equal(UserRole.Cashier, createResult.Data.Role);
            Assert.True(createResult.Data.IsActive);

            createdStaffId = createResult.Data.Id;
        }

        Assert.False(db.ContainsPlaintext(newPassword));

        await using (var reopenedEnv = AuthModuleFactory.CreateForSqlite(db.ConnectionString))
        {
            await reopenedEnv.InitializeAsync();

            var loginResult = await reopenedEnv.AuthService.LoginAsync(
                new LoginRequest("  CASHIER_PERSIST ", newPassword));

            Assert.True(loginResult.Succeeded);
            Assert.Null(loginResult.ErrorMessage);
            Assert.NotNull(loginResult.Session);
            Assert.Equal(createdStaffId, loginResult.Session.StaffId);
            Assert.Equal("cashier_persist", loginResult.Session.Username);
            Assert.Equal("Tran Thi B", loginResult.Session.FullName);
            Assert.Equal(UserRole.Cashier, loginResult.Session.Role);
        }
    }

    #endregion

    #region AC-05: GetAllStaffAsync

    [Fact]
    public async Task GetAllStaffAsync_WithNullActorOrCashierActor_ReturnsFailure()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvAsync(db);

        var adminSession = await LoginDefaultAdminAsync(env);
        var cashierSession = await CreateAndLoginCashierAsync(env, adminSession, "cashier_view", "Pass@123", "Cashier View");

        var nullActorResult = await env.StaffService.GetAllStaffAsync(null);
        Assert.False(nullActorResult.Succeeded);
        Assert.Null(nullActorResult.Data);
        Assert.False(string.IsNullOrWhiteSpace(nullActorResult.ErrorMessage));

        var cashierActorResult = await env.StaffService.GetAllStaffAsync(cashierSession);
        Assert.False(cashierActorResult.Succeeded);
        Assert.Null(cashierActorResult.Data);
        Assert.False(string.IsNullOrWhiteSpace(cashierActorResult.ErrorMessage));
    }

    [Fact]
    public async Task GetAllStaffAsync_WithAdminActor_ReturnsAllStaffOrderedByIdAscending()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvAsync(db);
        var adminSession = await LoginDefaultAdminAsync(env);

        var zStaff = await env.StaffService.CreateStaffAsync(
            adminSession,
            new CreateStaffRequest("z_cashier", "Pass@123", "Z Staff", UserRole.Cashier));
        var aStaff = await env.StaffService.CreateStaffAsync(
            adminSession,
            new CreateStaffRequest("a_cashier", "Pass@123", "A Staff", UserRole.Cashier));
        var mAdmin = await env.StaffService.CreateStaffAsync(
            adminSession,
            new CreateStaffRequest("m_admin", "Pass@123", "M Admin", UserRole.Admin));

        Assert.True(zStaff.Succeeded && zStaff.Data is not null);
        Assert.True(aStaff.Succeeded && aStaff.Data is not null);
        Assert.True(mAdmin.Succeeded && mAdmin.Data is not null);

        var listResult = await env.StaffService.GetAllStaffAsync(adminSession);

        Assert.True(listResult.Succeeded);
        Assert.Null(listResult.ErrorMessage);
        Assert.NotNull(listResult.Data);
        Assert.Equal(4, listResult.Data.Count);

        var ids = listResult.Data.Select(s => s.Id).ToArray();
        var sortedIds = ids.OrderBy(id => id).ToArray();
        Assert.Equal(sortedIds, ids);
        Assert.Equal(ids.Length, ids.Distinct().Count());

        var expectedOrder = new[] { adminSession.StaffId, zStaff.Data.Id, aStaff.Data.Id, mAdmin.Data.Id }
            .OrderBy(id => id)
            .ToArray();
        Assert.Equal(expectedOrder, ids);

        Assert.Contains(listResult.Data, s => s.Username == DefaultAdminUsername && s.Role == UserRole.Admin);
        Assert.Contains(listResult.Data, s => s.Username == "z_cashier" && s.Role == UserRole.Cashier);
        Assert.Contains(listResult.Data, s => s.Username == "a_cashier" && s.Role == UserRole.Cashier);
        Assert.Contains(listResult.Data, s => s.Username == "m_admin" && s.Role == UserRole.Admin);
    }

    #endregion

    #region AC-06: SetStaffActiveAsync

    [Fact]
    public async Task SetStaffActiveAsync_WithNullActorOrCashierActor_ReturnsFailure()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvAsync(db);

        var adminSession = await LoginDefaultAdminAsync(env);
        var cashierSession = await CreateAndLoginCashierAsync(env, adminSession, "cashier_toggle", "Pass@123", "Cashier Toggle");

        var nullActorResult = await env.StaffService.SetStaffActiveAsync(null, cashierSession.StaffId, false);
        Assert.False(nullActorResult.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(nullActorResult.ErrorMessage));

        var cashierActorResult = await env.StaffService.SetStaffActiveAsync(cashierSession, adminSession.StaffId, false);
        Assert.False(cashierActorResult.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(cashierActorResult.ErrorMessage));
    }

    [Fact]
    public async Task SetStaffActiveAsync_WhenAdminDeactivatesSelf_ReturnsFailureAndKeepsAdminActive()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvAsync(db);
        var adminSession = await LoginDefaultAdminAsync(env);

        var result = await env.StaffService.SetStaffActiveAsync(adminSession, adminSession.StaffId, false);

        Assert.False(result.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));

        var reloginResult = await env.AuthService.LoginAsync(
            new LoginRequest(DefaultAdminUsername, DefaultAdminPassword));
        Assert.True(reloginResult.Succeeded);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(999999)]
    public async Task SetStaffActiveAsync_WithNonExistentStaffId_ReturnsFailure(int missingStaffId)
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvAsync(db);
        var adminSession = await LoginDefaultAdminAsync(env);

        var result = await env.StaffService.SetStaffActiveAsync(adminSession, missingStaffId, false);

        Assert.False(result.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task SetStaffActiveAsync_DeactivateThenReactivateCashier_BlocksThenRestoresLogin()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvAsync(db);
        var adminSession = await LoginDefaultAdminAsync(env);

        var createResult = await env.StaffService.CreateStaffAsync(
            adminSession,
            new CreateStaffRequest("cashier_lock", "Cashier@123", "Le Van C", UserRole.Cashier));
        Assert.True(createResult.Succeeded && createResult.Data is not null);
        var cashierId = createResult.Data.Id;

        var initialLogin = await env.AuthService.LoginAsync(new LoginRequest("cashier_lock", "Cashier@123"));
        Assert.True(initialLogin.Succeeded);

        var wrongPasswordLogin = await env.AuthService.LoginAsync(new LoginRequest("cashier_lock", "Wrong@123"));
        Assert.False(wrongPasswordLogin.Succeeded);

        var deactivateResult = await env.StaffService.SetStaffActiveAsync(adminSession, cashierId, false);
        Assert.True(deactivateResult.Succeeded);
        Assert.Null(deactivateResult.ErrorMessage);

        var listAfterDeactivate = await env.StaffService.GetAllStaffAsync(adminSession);
        Assert.True(listAfterDeactivate.Succeeded && listAfterDeactivate.Data is not null);
        var lockedStaff = Assert.Single(listAfterDeactivate.Data, s => s.Id == cashierId);
        Assert.False(lockedStaff.IsActive);

        var blockedLogin = await env.AuthService.LoginAsync(new LoginRequest("cashier_lock", "Cashier@123"));
        Assert.False(blockedLogin.Succeeded);
        Assert.Null(blockedLogin.Session);
        Assert.False(string.IsNullOrWhiteSpace(blockedLogin.ErrorMessage));
        Assert.NotEqual(wrongPasswordLogin.ErrorMessage, blockedLogin.ErrorMessage);

        var reactivateResult = await env.StaffService.SetStaffActiveAsync(adminSession, cashierId, true);
        Assert.True(reactivateResult.Succeeded);
        Assert.Null(reactivateResult.ErrorMessage);

        var listAfterReactivate = await env.StaffService.GetAllStaffAsync(adminSession);
        Assert.True(listAfterReactivate.Succeeded && listAfterReactivate.Data is not null);
        var restoredStaff = Assert.Single(listAfterReactivate.Data, s => s.Id == cashierId);
        Assert.True(restoredStaff.IsActive);

        var restoredLogin = await env.AuthService.LoginAsync(new LoginRequest("cashier_lock", "Cashier@123"));
        Assert.True(restoredLogin.Succeeded);
        Assert.Null(restoredLogin.ErrorMessage);
        Assert.NotNull(restoredLogin.Session);
        Assert.Equal(cashierId, restoredLogin.Session.StaffId);
        Assert.Equal(UserRole.Cashier, restoredLogin.Session.Role);
    }

    #endregion

    #region Helpers

    private static async Task<IBookstoreAuthEnvironment> CreateInitializedEnvAsync(TempSqliteDatabase db)
    {
        var env = AuthModuleFactory.CreateForSqlite(db.ConnectionString);
        await env.InitializeAsync();
        return env;
    }

    private static async Task<AuthSession> LoginDefaultAdminAsync(IBookstoreAuthEnvironment env)
    {
        var login = await env.AuthService.LoginAsync(
            new LoginRequest(DefaultAdminUsername, DefaultAdminPassword));
        Assert.True(login.Succeeded);
        Assert.NotNull(login.Session);
        return login.Session;
    }

    private static async Task<AuthSession> CreateAndLoginCashierAsync(
        IBookstoreAuthEnvironment env,
        AuthSession adminSession,
        string username,
        string password,
        string fullName)
    {
        var created = await env.StaffService.CreateStaffAsync(
            adminSession,
            new CreateStaffRequest(username, password, fullName, UserRole.Cashier));
        Assert.True(created.Succeeded);
        Assert.NotNull(created.Data);

        var login = await env.AuthService.LoginAsync(new LoginRequest(username, password));
        Assert.True(login.Succeeded);
        Assert.NotNull(login.Session);
        return login.Session;
    }

    private sealed class TempSqliteDatabase : IDisposable
    {
        private readonly string _directoryPath;

        public TempSqliteDatabase()
        {
            _directoryPath = Path.Combine(
                Path.GetTempPath(),
                "BookstorePOS.AcceptanceTests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directoryPath);
            DbPath = Path.Combine(_directoryPath, "bookstore_auth.db");
        }

        public string DbPath { get; }
        public string ConnectionString => $"Data Source={DbPath}";

        public bool ContainsPlaintext(string secret)
        {
            var utf8Needle = Encoding.UTF8.GetBytes(secret);
            var utf16Needle = Encoding.Unicode.GetBytes(secret);

            foreach (var candidatePath in new[] { DbPath, DbPath + "-wal" })
            {
                if (!File.Exists(candidatePath))
                {
                    continue;
                }

                byte[] bytes;
                using (var stream = new FileStream(
                    candidatePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete))
                using (var memory = new MemoryStream())
                {
                    stream.CopyTo(memory);
                    bytes = memory.ToArray();
                }

                if (bytes.AsSpan().IndexOf(utf8Needle) >= 0 || bytes.AsSpan().IndexOf(utf16Needle) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        public void Dispose()
        {
            TryDeleteDirectory(_directoryPath);
        }

        private static void TryDeleteDirectory(string path)
        {
            if (!Directory.Exists(path))
            {
                return;
            }

            try
            {
                Directory.Delete(path, recursive: true);
            }
            catch (IOException)
            {
                // Ignore transient Windows file handle lock from SQLite connection pooling.
            }
            catch (UnauthorizedAccessException)
            {
                // Ignore transient Windows file lock during teardown.
            }
        }
    }

    #endregion
}
