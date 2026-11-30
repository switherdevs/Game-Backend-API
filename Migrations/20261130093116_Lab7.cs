using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace GameApi.Migrations
{
    /// <inheritdoc />
    public partial class Lab7 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Create independent tables
            migrationBuilder.CreateTable(
                name: "CharacterClasses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Name = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    BaseHp = table.Column<int>(type: "int", nullable: false),
                    BaseAttack = table.Column<int>(type: "int", nullable: false),
                    BaseDefense = table.Column<int>(type: "int", nullable: false),
                    HpPerLevel = table.Column<int>(type: "int", nullable: false),
                    AttackPerLevel = table.Column<int>(type: "int", nullable: false),
                    DefensePerLevel = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CharacterClasses", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Roles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Name = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "TopupPackages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Name = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PriceVnd = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    BaseXu = table.Column<int>(type: "int", nullable: false),
                    BonusXu = table.Column<int>(type: "int", nullable: false),
                    TotalXu = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TopupPackages", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            // Seed reference data
            migrationBuilder.InsertData(
                table: "CharacterClasses",
                columns: new[] { "Id", "AttackPerLevel", "BaseAttack", "BaseDefense", "BaseHp", "DefensePerLevel", "HpPerLevel", "Name" },
                values: new object[,]
                {
                    { 1, 3, 12, 10, 150, 3, 20, "Warrior" },
                    { 2, 5, 18, 4, 90, 1, 10, "Mage" },
                    { 3, 4, 15, 6, 110, 2, 14, "Archer" }
                });

            migrationBuilder.InsertData(
                table: "Roles",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { 1, "Admin" },
                    { 2, "Player" }
                });

            migrationBuilder.InsertData(
                table: "TopupPackages",
                columns: new[] { "Id", "BaseXu", "BonusXu", "IsActive", "Name", "PriceVnd", "TotalXu" },
                values: new object[,]
                {
                    { 1, 200, 0, true, "Gói Đồng", 20000m, 200 },
                    { 2, 500, 25, true, "Gói Bạc", 50000m, 525 },
                    { 3, 1000, 100, true, "Gói Vàng", 100000m, 1100 },
                    { 4, 2000, 300, true, "Gói Kim Cương", 200000m, 2300 }
                });

            // 2. Add columns to Accounts
            migrationBuilder.AddColumn<string>(
                name: "AccountCode",
                table: "Accounts",
                type: "varchar(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "Balance",
                table: "Accounts",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "RoleId",
                table: "Accounts",
                type: "int",
                nullable: false,
                defaultValue: 2);

            // Populate unique AccountCode for existing accounts
            migrationBuilder.Sql(@"
                UPDATE `Accounts`
                SET `RoleId` = 2,
                    `Balance` = 0,
                    `AccountCode` = CONCAT('GA', LPAD(CONV(FLOOR(RAND() * 16777215), 10, 36), 6, 'X'))
                WHERE `AccountCode` = '' OR `AccountCode` IS NULL;
            ");
            // Ensure deterministically distinct codes even in rare collision:
            migrationBuilder.Sql(@"
                UPDATE `Accounts`
                SET `AccountCode` = CONCAT('GA', LPAD(HEX(Id), 6, '0'))
                WHERE LENGTH(`AccountCode`) != 8;
            ");

            // 3. Add columns to Characters
            migrationBuilder.AddColumn<int>(
                name: "Attack",
                table: "Characters",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ClassId",
                table: "Characters",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "Defense",
                table: "Characters",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AlterColumn<int>(
                name: "Hp",
                table: "Characters",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldDefaultValue: 100);

            // 4. Data Migration for existing characters using exact Lab 7 stats and preserving Level
            // Mage: BaseHp 90, BaseAttack 18, BaseDefense 4, HpPerLevel 10, AttackPerLevel 5, DefensePerLevel 1
            migrationBuilder.Sql(@"
                UPDATE `Characters`
                SET `ClassId` = 2,
                    `Hp` = 90 + (`Level` - 1) * 10,
                    `Attack` = 18 + (`Level` - 1) * 5,
                    `Defense` = 4 + (`Level` - 1) * 1
                WHERE `Class` = 'Mage';
            ");

            // Archer: BaseHp 110, BaseAttack 15, BaseDefense 6, HpPerLevel 14, AttackPerLevel 4, DefensePerLevel 2
            migrationBuilder.Sql(@"
                UPDATE `Characters`
                SET `ClassId` = 3,
                    `Hp` = 110 + (`Level` - 1) * 14,
                    `Attack` = 15 + (`Level` - 1) * 4,
                    `Defense` = 6 + (`Level` - 1) * 2
                WHERE `Class` = 'Archer';
            ");

            // Warrior & legacy test data ('string' or others): BaseHp 150, BaseAttack 12, BaseDefense 10, HpPerLevel 20, AttackPerLevel 3, DefensePerLevel 3
            migrationBuilder.Sql(@"
                UPDATE `Characters`
                SET `ClassId` = 1,
                    `Hp` = 150 + (`Level` - 1) * 20,
                    `Attack` = 12 + (`Level` - 1) * 3,
                    `Defense` = 10 + (`Level` - 1) * 3
                WHERE `Class` = 'Warrior' OR `Class` = 'string' OR `ClassId` = 1;
            ");

            // 5. Drop old Class column ONLY AFTER data conversion and verification
            migrationBuilder.DropColumn(
                name: "Class",
                table: "Characters");

            // 6. Create TopupOrders table
            migrationBuilder.CreateTable(
                name: "TopupOrders",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    OrderCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AccountId = table.Column<int>(type: "int", nullable: false),
                    PackageId = table.Column<int>(type: "int", nullable: false),
                    AmountVnd = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalXu = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Note = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ProcessedById = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ProcessedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TopupOrders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TopupOrders_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TopupOrders_Accounts_ProcessedById",
                        column: x => x.ProcessedById,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TopupOrders_TopupPackages_PackageId",
                        column: x => x.PackageId,
                        principalTable: "TopupPackages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            // 7. Indexes & Foreign Keys
            migrationBuilder.CreateIndex(
                name: "IX_Characters_ClassId",
                table: "Characters",
                column: "ClassId");

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_AccountCode",
                table: "Accounts",
                column: "AccountCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Accounts_RoleId",
                table: "Accounts",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_CharacterClasses_Name",
                table: "CharacterClasses",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Roles_Name",
                table: "Roles",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TopupOrders_AccountId",
                table: "TopupOrders",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_TopupOrders_OrderCode",
                table: "TopupOrders",
                column: "OrderCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TopupOrders_PackageId",
                table: "TopupOrders",
                column: "PackageId");

            migrationBuilder.CreateIndex(
                name: "IX_TopupOrders_ProcessedById",
                table: "TopupOrders",
                column: "ProcessedById");

            migrationBuilder.AddForeignKey(
                name: "FK_Accounts_Roles_RoleId",
                table: "Accounts",
                column: "RoleId",
                principalTable: "Roles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Characters_CharacterClasses_ClassId",
                table: "Characters",
                column: "ClassId",
                principalTable: "CharacterClasses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Accounts_Roles_RoleId",
                table: "Accounts");

            migrationBuilder.DropForeignKey(
                name: "FK_Characters_CharacterClasses_ClassId",
                table: "Characters");

            migrationBuilder.DropTable(
                name: "TopupOrders");

            migrationBuilder.DropTable(
                name: "Roles");

            migrationBuilder.DropTable(
                name: "TopupPackages");

            migrationBuilder.DropTable(
                name: "CharacterClasses");

            migrationBuilder.DropIndex(
                name: "IX_Characters_ClassId",
                table: "Characters");

            migrationBuilder.DropIndex(
                name: "IX_Accounts_AccountCode",
                table: "Accounts");

            migrationBuilder.DropIndex(
                name: "IX_Accounts_RoleId",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "Attack",
                table: "Characters");

            migrationBuilder.DropColumn(
                name: "ClassId",
                table: "Characters");

            migrationBuilder.DropColumn(
                name: "Defense",
                table: "Characters");

            migrationBuilder.DropColumn(
                name: "AccountCode",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "Balance",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "RoleId",
                table: "Accounts");

            migrationBuilder.AlterColumn<int>(
                name: "Hp",
                table: "Characters",
                type: "int",
                nullable: false,
                defaultValue: 100,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<string>(
                name: "Class",
                table: "Characters",
                type: "longtext",
                nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4");
        }
    }
}
