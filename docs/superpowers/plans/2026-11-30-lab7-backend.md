# GAM106 Lab 7 Backend Implementation & Migration Plan (Revised)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Complete GAM106 Lab 7 Backend with 6 MySQL tables, 20 APIs, role-based JWT auth, character combat stat calculation, topup approval with atomic balance updates, and pass all test cases TC-A01 to TC-A22 while preserving 100% of existing Lab 5/6 data (16 accounts and 7 characters).

**Architecture:** ASP.NET Core Web API (.NET 10), EF Core 9 with Pomelo MySQL provider, repository-less service layer (`AuthService`, `CharacterService`, `TopupService`, `AdminService`), JWT authentication with role claims and cookie fallback, atomic database balance updates with `ExecuteUpdateAsync`.

**Tech Stack:** .NET 10.0, C# 13, Entity Framework Core 9.0, Pomelo.EntityFrameworkCore.MySql 9.0, MySQL Server 26.10, BCrypt/PasswordHasher, JWT Bearer 10.0.

**Spec:** `C:\Users\PC\Downloads\Hướng Dẫn Lab 7 8 ASM 2 - Phân quyền, Nạp tiền, Web và Unity.md`

---

## 1. Exact Lab 7 Class Stats & Calculation Formula

### Class Seed Data
- **Warrior (Id: 1)**: BaseHP = 150, BaseAttack = 12, BaseDefense = 10, HPPerLevel = 20, AttackPerLevel = 3, DefensePerLevel = 3
- **Mage (Id: 2)**: BaseHP = 90, BaseAttack = 18, BaseDefense = 4, HPPerLevel = 10, AttackPerLevel = 5, DefensePerLevel = 1
- **Archer (Id: 3)**: BaseHP = 110, BaseAttack = 15, BaseDefense = 6, HPPerLevel = 14, AttackPerLevel = 4, DefensePerLevel = 2

### Formula
- `HP = BaseHp + (Level - 1) * HpPerLevel`
- `Attack = BaseAttack + (Level - 1) * AttackPerLevel`
- `Defense = BaseDefense + (Level - 1) * DefensePerLevel`
- Maximum Level: 100.

---

## 2. Legacy Character Mapping Table (7 existing characters)

| Id | Name | Old Class | Level | Target Class | ClassId | Calculated HP | Calculated Attack | Calculated Defense | Note |
|---|---|---|---|---|---|---|---|---|---|
| 1 | `WarriorTest` | `Warrior` | 1 | Warrior | 1 | 150 | 12 | 10 | Exact Level 1 base stats |
| 3 | `PhapSuA` | `Mage` | 1 | Mage | 2 | 90 | 18 | 4 | Exact Level 1 base stats |
| 5 | `PhapSuSG` | `Mage` | 1 | Mage | 2 | 90 | 18 | 4 | Exact Level 1 base stats |
| 6 | `string` | `string` | 100 | Warrior | 1 | 2130 | 309 | 307 | Invalid legacy test data; explicitly mapped to Warrior; Level 100 preserved: 150+99*20=2130, 12+99*3=309, 10+99*3=307 |
| 7 | `space marine`| `Warrior` | 1 | Warrior | 1 | 150 | 12 | 10 | Exact Level 1 base stats |
| 8 | `sigma` | `Mage` | 1 | Mage | 2 | 90 | 18 | 4 | Exact Level 1 base stats |
| 9 | `yuty` | `Warrior` | 1 | Warrior | 1 | 150 | 12 | 10 | Exact Level 1 base stats |

---

## 3. Account Migration Strategy (16 existing accounts)

- **RoleId**: Default to `2` (`Player`).
- **Balance**: Default to `0`.
- **AccountCode**: 8-character string formatted as `GA` + 6 random characters from 32-character alphabet (`ABCDEFGHJKLMNPQRSTUVWXYZ23456789`, excluding `I, O, 0, 1`).
  - Pre-generate 16 collision-free unique codes for existing accounts during migration.
- **Admin Account Seed**:
  - Seed or insert account `admin` with `RoleId = 1 (Admin)`, unique `AccountCode`, `Balance = 0`.

---

## 4. SQL Backup Verification Status

- File: `D:\AI\Skibidi_API_game\backup_game_asm1_before_lab7.sql`
- Size: 14,534 bytes.
- Verification result: Contains exact CREATE and INSERT statements for:
  - 16 accounts: IDs `1, 52, 53, 54, 55, 56, 57, 58, 59, 60, 61, 62, 63, 64, 65, 66`.
  - 7 characters: IDs `1, 3, 5, 6, 7, 8, 9`.
  - `__efmigrationshistory` records.
- Verification performed read-only without modifying or restoring the database.

---

## 5. Step-by-Step Safe Migration Execution Order (Phase 4)

1. Create 4 new tables (`Roles`, `CharacterClasses`, `TopupPackages`, `TopupOrders`) and seed metadata.
2. Add nullable/temporary columns to `characters` (`ClassId`, `Attack`, `Defense`).
3. Execute SQL mapping:
   - Calculate HP, Attack, Defense per character row preserving existing `Level`.
   - Explicitly map `'Warrior'` -> `ClassId = 1`.
   - Explicitly map `'Mage'` -> `ClassId = 2`.
   - Explicitly map `'Archer'` -> `ClassId = 3`.
   - Explicitly map `'string'` or any unexpected legacy string -> `ClassId = 1 (Warrior)`.
4. Validate that all 7 characters have valid `ClassId`, `Hp`, `Attack`, `Defense`.
5. Add columns to `accounts` (`RoleId`, `AccountCode`, `Balance`), populate unique valid `AccountCode`, set `RoleId = 2`, `Balance = 0`.
6. Add foreign keys:
   - `FK_characters_characterclasses_ClassId`
   - `FK_accounts_roles_RoleId`
   - `FK_topuporders_accounts_AccountId`
   - `FK_topuporders_topuppackages_PackageId`
   - `FK_topuporders_accounts_ProcessedBy`
7. Drop the old `Class` column from `characters` ONLY AFTER conversion validation passes.
8. Verify all 16 accounts and 7 characters remain intact.

---

## 6. Implementation Tasks (Phase 3)

### Task 1: Models & DbContext Setup
- Models: `Role`, `CharacterClass`, `TopupPackage`, `TopupOrder`, update `Account` and `Character`.
- Configure relationships, indexes, unique constraints, and seed data in `AppDbContext.cs`.

### Task 2: DTOs & Validation
- Create `AccountDtos.cs`, `ClassDtos.cs`, `TopupDtos.cs`, `AdminDtos.cs`.
- Update `AuthDtos.cs`, `CharacterDtos.cs`.

### Task 3: Services Implementation
- `AuthService`: GA account code generator (32-char alphabet), JWT role claims, password change.
- `CharacterService`: Stat calculation formula, `LevelUpAsync` (cap 100, 409 check), ownership enforcement.
- `TopupService`: Packages list, create order (`TOP` + timestamp + 4 digits), user history, user cancel.
- `AdminService`: Filter orders by status, atomic approve (`ExecuteUpdateAsync` balance increment), reject with note, list accounts with character count, list all characters with owner username, delete any character.

### Task 4: Controllers & Routing
- `AccountsController` (`GET /api/accounts/me`, `PUT /api/accounts/me/password`).
- `ClassesController` (`GET /api/classes` - public).
- `TopupPackagesController` (`GET /api/topup-packages` - public).
- `CharactersController` (update CRUD, add `POST /api/characters/{id}/level-up`).
- `TopupsController` (`POST /api/topups`, `GET /api/topups/history`, `PUT /api/topups/{id}/cancel`).
- `AdminController` (`GET /api/admin/topups`, `PUT /api/admin/topups/{id}/approve`, `PUT /api/admin/topups/{id}/reject`, `GET /api/admin/accounts`, `GET /api/admin/characters`, `DELETE /api/admin/characters/{id}`).

### Task 5: Testing & Verification (Phase 5)
- Automated verification of TC-A01 to TC-A22 on running server at port 5254.
- Confirm integrity of 16 accounts and 7 legacy characters.
