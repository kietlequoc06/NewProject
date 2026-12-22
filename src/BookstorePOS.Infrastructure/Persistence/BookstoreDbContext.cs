using BookstorePOS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BookstorePOS.Infrastructure.Persistence;

public sealed class BookstoreDbContext : DbContext
{
    public BookstoreDbContext(DbContextOptions<BookstoreDbContext> options)
        : base(options)
    {
    }

    public DbSet<StaffAccount> StaffAccounts => Set<StaffAccount>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Book> Books => Set<Book>();
    public DbSet<SaleOrder> SaleOrders => Set<SaleOrder>();
    public DbSet<SaleOrderItem> SaleOrderItems => Set<SaleOrderItem>();
    public DbSet<StockReceipt> StockReceipts => Set<StockReceipt>();
    public DbSet<StockReceiptItem> StockReceiptItems => Set<StockReceiptItem>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CustomerOrderRecord> CustomerOrderRecords => Set<CustomerOrderRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<StaffAccount>(entity =>
        {
            entity.ToTable("StaffAccounts");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd();

            entity.Property(e => e.Username)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(e => e.NormalizedUsername)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(e => e.PasswordHash)
                .IsRequired()
                .HasMaxLength(256);

            entity.Property(e => e.FullName)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(e => e.Role)
                .IsRequired()
                .HasConversion<int>();

            entity.Property(e => e.IsActive)
                .IsRequired()
                .HasDefaultValue(true);

            entity.Property(e => e.CreatedAtUtc)
                .IsRequired();

            entity.HasIndex(e => e.NormalizedUsername)
                .IsUnique()
                .HasDatabaseName("IX_StaffAccounts_NormalizedUsername");
        });

        modelBuilder.Entity<Category>(entity =>
        {
            entity.ToTable("Categories");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd();

            entity.Property(e => e.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(e => e.NormalizedName)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(e => e.Description)
                .IsRequired(false);

            entity.Property(e => e.IsActive)
                .IsRequired()
                .HasDefaultValue(true);

            entity.Property(e => e.CreatedAtUtc)
                .IsRequired();

            entity.HasIndex(e => e.NormalizedName)
                .IsUnique()
                .HasDatabaseName("IX_Categories_NormalizedName");
        });

        modelBuilder.Entity<Book>(entity =>
        {
            entity.ToTable("Books");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd();

            entity.Property(e => e.Isbn)
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(e => e.NormalizedIsbn)
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(e => e.Title)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(e => e.Author)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(e => e.Publisher)
                .IsRequired(false);

            entity.Property(e => e.CategoryId)
                .IsRequired();

            entity.Property(e => e.UnitPrice)
                .IsRequired()
                .HasPrecision(18, 2);

            entity.Property(e => e.StockQuantity)
                .IsRequired();

            entity.Property(e => e.LowStockThreshold)
                .IsRequired()
                .ValueGeneratedNever();

            entity.Property(e => e.IsActive)
                .IsRequired()
                .HasDefaultValue(true);

            entity.Property(e => e.CreatedAtUtc)
                .IsRequired();

            entity.Property(e => e.UpdatedAtUtc)
                .IsRequired();

            entity.HasIndex(e => e.NormalizedIsbn)
                .IsUnique()
                .HasDatabaseName("IX_Books_NormalizedIsbn");

            entity.HasIndex(e => e.CategoryId)
                .HasDatabaseName("IX_Books_CategoryId");

            entity.HasOne(e => e.Category)
                .WithMany(c => c.Books)
                .HasForeignKey(e => e.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SaleOrder>(entity =>
        {
            entity.ToTable("SaleOrders");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd();

            entity.Property(e => e.OrderCode)
                .IsRequired()
                .HasMaxLength(40);

            entity.Property(e => e.StaffId)
                .IsRequired();

            entity.Property(e => e.CustomerName)
                .IsRequired(false)
                .HasMaxLength(150);

            entity.Property(e => e.Subtotal)
                .IsRequired()
                .HasPrecision(18, 2);

            entity.Property(e => e.DiscountPercent)
                .IsRequired()
                .HasPrecision(5, 2);

            entity.Property(e => e.DiscountAmount)
                .IsRequired()
                .HasPrecision(18, 2);

            entity.Property(e => e.TotalAmount)
                .IsRequired()
                .HasPrecision(18, 2);

            entity.Property(e => e.PaymentMethod)
                .IsRequired()
                .HasConversion<int>();

            entity.Property(e => e.AmountPaid)
                .IsRequired()
                .HasPrecision(18, 2);

            entity.Property(e => e.ChangeAmount)
                .IsRequired()
                .HasPrecision(18, 2);

            entity.Property(e => e.CreatedAtUtc)
                .IsRequired();

            entity.HasIndex(e => e.OrderCode)
                .IsUnique()
                .HasDatabaseName("IX_SaleOrders_OrderCode");

            entity.HasIndex(e => e.StaffId)
                .HasDatabaseName("IX_SaleOrders_StaffId");

            entity.HasIndex(e => e.CreatedAtUtc)
                .HasDatabaseName("IX_SaleOrders_CreatedAtUtc");

            entity.HasOne(e => e.Staff)
                .WithMany()
                .HasForeignKey(e => e.StaffId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SaleOrderItem>(entity =>
        {
            entity.ToTable("SaleOrderItems");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd();

            entity.Property(e => e.SaleOrderId)
                .IsRequired();

            entity.Property(e => e.BookId)
                .IsRequired();

            entity.Property(e => e.BookIsbnSnapshot)
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(e => e.BookTitleSnapshot)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(e => e.UnitPriceSnapshot)
                .IsRequired()
                .HasPrecision(18, 2);

            entity.Property(e => e.Quantity)
                .IsRequired();

            entity.Property(e => e.LineTotal)
                .IsRequired()
                .HasPrecision(18, 2);

            entity.HasIndex(e => e.SaleOrderId)
                .HasDatabaseName("IX_SaleOrderItems_SaleOrderId");

            entity.HasIndex(e => e.BookId)
                .HasDatabaseName("IX_SaleOrderItems_BookId");

            entity.HasOne(e => e.SaleOrder)
                .WithMany(o => o.Items)
                .HasForeignKey(e => e.SaleOrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Book)
                .WithMany()
                .HasForeignKey(e => e.BookId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StockReceipt>(entity =>
        {
            entity.ToTable("StockReceipts");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd();

            entity.Property(e => e.ReceiptCode)
                .IsRequired()
                .HasMaxLength(40);

            entity.Property(e => e.StaffId)
                .IsRequired();

            entity.Property(e => e.SupplierName)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(e => e.Notes)
                .IsRequired(false);

            entity.Property(e => e.TotalCost)
                .IsRequired()
                .HasPrecision(18, 2);

            entity.Property(e => e.CreatedAtUtc)
                .IsRequired();

            entity.HasIndex(e => e.ReceiptCode)
                .IsUnique()
                .HasDatabaseName("IX_StockReceipts_ReceiptCode");

            entity.HasIndex(e => e.StaffId)
                .HasDatabaseName("IX_StockReceipts_StaffId");

            entity.HasIndex(e => e.CreatedAtUtc)
                .HasDatabaseName("IX_StockReceipts_CreatedAtUtc");

            entity.HasOne(e => e.Staff)
                .WithMany()
                .HasForeignKey(e => e.StaffId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StockReceiptItem>(entity =>
        {
            entity.ToTable("StockReceiptItems");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd();

            entity.Property(e => e.StockReceiptId)
                .IsRequired();

            entity.Property(e => e.BookId)
                .IsRequired();

            entity.Property(e => e.BookIsbnSnapshot)
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(e => e.BookTitleSnapshot)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(e => e.Quantity)
                .IsRequired();

            entity.Property(e => e.UnitCost)
                .IsRequired()
                .HasPrecision(18, 2);

            entity.Property(e => e.LineTotal)
                .IsRequired()
                .HasPrecision(18, 2);

            entity.HasIndex(e => e.StockReceiptId)
                .HasDatabaseName("IX_StockReceiptItems_StockReceiptId");

            entity.HasIndex(e => e.BookId)
                .HasDatabaseName("IX_StockReceiptItems_BookId");

            entity.HasOne(e => e.StockReceipt)
                .WithMany(r => r.Items)
                .HasForeignKey(e => e.StockReceiptId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Book)
                .WithMany()
                .HasForeignKey(e => e.BookId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Customer>(entity =>
        {
            entity.ToTable("Customers");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd();

            entity.Property(e => e.FullName)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(e => e.PhoneNumber)
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(e => e.NormalizedPhoneNumber)
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(e => e.Email)
                .IsRequired(false)
                .HasMaxLength(150);

            entity.Property(e => e.LoyaltyPoints)
                .IsRequired()
                .ValueGeneratedNever();

            entity.Property(e => e.TotalSpent)
                .IsRequired()
                .HasPrecision(18, 2);

            entity.Property(e => e.IsActive)
                .IsRequired()
                .HasDefaultValue(true);

            entity.Property(e => e.CreatedAtUtc)
                .IsRequired();

            entity.Property(e => e.UpdatedAtUtc)
                .IsRequired();

            entity.HasIndex(e => e.NormalizedPhoneNumber)
                .IsUnique()
                .HasDatabaseName("IX_Customers_NormalizedPhoneNumber");
        });

        modelBuilder.Entity<CustomerOrderRecord>(entity =>
        {
            entity.ToTable("CustomerOrderRecords");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd();

            entity.Property(e => e.CustomerId)
                .IsRequired();

            entity.Property(e => e.SaleOrderId)
                .IsRequired();

            entity.Property(e => e.PointsRedeemed)
                .IsRequired();

            entity.Property(e => e.LoyaltyDiscountAmount)
                .IsRequired()
                .HasPrecision(18, 2);

            entity.Property(e => e.PointsEarned)
                .IsRequired();

            entity.Property(e => e.CreatedAtUtc)
                .IsRequired();

            entity.HasIndex(e => e.CustomerId)
                .HasDatabaseName("IX_CustomerOrderRecords_CustomerId");

            entity.HasIndex(e => e.SaleOrderId)
                .IsUnique()
                .HasDatabaseName("IX_CustomerOrderRecords_SaleOrderId");

            entity.HasOne(e => e.Customer)
                .WithMany(c => c.OrderRecords)
                .HasForeignKey(e => e.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.SaleOrder)
                .WithOne()
                .HasForeignKey<CustomerOrderRecord>(e => e.SaleOrderId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
