using GameApi.Models;
using Microsoft.EntityFrameworkCore;

namespace GameApi.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<CharacterClass> CharacterClasses => Set<CharacterClass>();
    public DbSet<Character> Characters => Set<Character>();
    public DbSet<TopupPackage> TopupPackages => Set<TopupPackage>();
    public DbSet<TopupOrder> TopupOrders => Set<TopupOrder>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Name).HasMaxLength(20).IsRequired();
            entity.HasIndex(r => r.Name).IsUnique();

            entity.HasData(
                new Role { Id = 1, Name = "Admin" },
                new Role { Id = 2, Name = "Player" }
            );
        });

        modelBuilder.Entity<CharacterClass>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Name).HasMaxLength(20).IsRequired();
            entity.HasIndex(c => c.Name).IsUnique();

            entity.HasData(
                new CharacterClass
                {
                    Id = 1,
                    Name = "Warrior",
                    BaseHp = 150,
                    BaseAttack = 12,
                    BaseDefense = 10,
                    HpPerLevel = 20,
                    AttackPerLevel = 3,
                    DefensePerLevel = 3
                },
                new CharacterClass
                {
                    Id = 2,
                    Name = "Mage",
                    BaseHp = 90,
                    BaseAttack = 18,
                    BaseDefense = 4,
                    HpPerLevel = 10,
                    AttackPerLevel = 5,
                    DefensePerLevel = 1
                },
                new CharacterClass
                {
                    Id = 3,
                    Name = "Archer",
                    BaseHp = 110,
                    BaseAttack = 15,
                    BaseDefense = 6,
                    HpPerLevel = 14,
                    AttackPerLevel = 4,
                    DefensePerLevel = 2
                }
            );
        });

        modelBuilder.Entity<TopupPackage>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Name).HasMaxLength(50).IsRequired();
            entity.Property(p => p.PriceVnd).HasPrecision(18, 2);

            entity.HasData(
                new TopupPackage
                {
                    Id = 1,
                    Name = "Gói Đồng",
                    PriceVnd = 20000m,
                    BaseXu = 200,
                    BonusXu = 0,
                    TotalXu = 200,
                    IsActive = true
                },
                new TopupPackage
                {
                    Id = 2,
                    Name = "Gói Bạc",
                    PriceVnd = 50000m,
                    BaseXu = 500,
                    BonusXu = 25,
                    TotalXu = 525,
                    IsActive = true
                },
                new TopupPackage
                {
                    Id = 3,
                    Name = "Gói Vàng",
                    PriceVnd = 100000m,
                    BaseXu = 1000,
                    BonusXu = 100,
                    TotalXu = 1100,
                    IsActive = true
                },
                new TopupPackage
                {
                    Id = 4,
                    Name = "Gói Kim Cương",
                    PriceVnd = 200000m,
                    BaseXu = 2000,
                    BonusXu = 300,
                    TotalXu = 2300,
                    IsActive = true
                }
            );
        });

        modelBuilder.Entity<Account>(entity =>
        {
            entity.HasKey(account => account.Id);
            entity.Property(account => account.Username).HasMaxLength(50).IsRequired();
            entity.Property(account => account.PasswordHash).HasMaxLength(255).IsRequired();
            entity.Property(account => account.AccountCode).HasMaxLength(8).IsRequired();
            entity.Property(account => account.Balance).HasDefaultValue(0);
            entity.Property(account => account.CreatedAt).IsRequired();
            entity.HasIndex(account => account.Username).IsUnique();
            entity.HasIndex(account => account.AccountCode).IsUnique();

            entity.HasOne(account => account.Role)
                .WithMany(role => role.Accounts)
                .HasForeignKey(account => account.RoleId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasMany(account => account.Characters)
                .WithOne(character => character.Account)
                .HasForeignKey(character => character.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Character>(entity =>
        {
            entity.HasKey(character => character.Id);
            entity.Property(character => character.Name).HasMaxLength(50).IsRequired();
            entity.Property(character => character.Level).HasDefaultValue(1);
            entity.Property(character => character.Hp).IsRequired();
            entity.Property(character => character.Attack).IsRequired();
            entity.Property(character => character.Defense).IsRequired();
            entity.Property(character => character.CreatedAt).IsRequired();

            entity.HasOne(character => character.CharacterClass)
                .WithMany(c => c.Characters)
                .HasForeignKey(character => character.ClassId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TopupOrder>(entity =>
        {
            entity.HasKey(o => o.Id);
            entity.Property(o => o.OrderCode).HasMaxLength(20).IsRequired();
            entity.HasIndex(o => o.OrderCode).IsUnique();
            entity.Property(o => o.AmountVnd).HasPrecision(18, 2);
            entity.Property(o => o.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            entity.Property(o => o.Note).HasMaxLength(255);

            entity.HasOne(o => o.Account)
                .WithMany(a => a.TopupOrders)
                .HasForeignKey(o => o.AccountId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(o => o.Package)
                .WithMany(p => p.Orders)
                .HasForeignKey(o => o.PackageId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(o => o.ProcessedByAccount)
                .WithMany(a => a.ProcessedOrders)
                .HasForeignKey(o => o.ProcessedById)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
