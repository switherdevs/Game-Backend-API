# BÁO CÁO HOÀN THÀNH TOÀN DIỆN BACK-END LAB 7
**Dự án:** GAM106 - Game Backend API  
**Vị trí mã nguồn:** `D:\AI\Skibidi_API_game`  
**Ngày hoàn thành:** 30/11/2026  
**Trạng thái:** HOÀN THÀNH 100% (Đạt 22/22 ca kiểm thử chính thức TC-A01 đến TC-A22)

---

## 1. CƠ SỞ DỮ LIỆU & EF CORE MIGRATION

- **CSDL đích:** MySQL 8.0/26.10 (`game_asm1`) trên cổng 3306.
- **EF Core Migration:** `20261130093116_Lab7`.
- **Cấu trúc 6 bảng:**
  1. `Roles`: Khóa chính `Id` (int), `Name` (varchar(20), unique).
  2. `Accounts`: Khóa chính `Id` (int), `Username` (varchar(50), unique), `PasswordHash` (longtext), `AccountCode` (varchar(8), unique, format `GA` + 6 ký tự ngẫu nhiên Base32/Hex), `Balance` (int, default 0), `RoleId` (int, FK trỏ tới `Roles.Id`, Restrict).
  3. `CharacterClasses`: Khóa chính `Id` (int), `Name` (varchar(20), unique), `BaseHp`, `BaseAttack`, `BaseDefense`, `HpPerLevel`, `AttackPerLevel`, `DefensePerLevel`.
  4. `Characters`: Khóa chính `Id` (int), `Name` (varchar(50)), `ClassId` (int, FK trỏ tới `CharacterClasses.Id`, Restrict), `Level` (int, 1-100), `Hp` (int), `Attack` (int), `Defense` (int), `AccountId` (int, FK trỏ tới `Accounts.Id`, Cascade).
  5. `TopupPackages`: Khóa chính `Id` (int), `Name` (varchar(50)), `PriceVnd` (decimal(18,2)), `BaseXu` (int), `BonusXu` (int), `TotalXu` (int), `IsActive` (tinyint(1)).
  6. `TopupOrders`: Khóa chính `Id` (int), `OrderCode` (varchar(20), unique), `AccountId` (int, FK trỏ tới `Accounts.Id`, Cascade), `PackageId` (int, FK trỏ tới `TopupPackages.Id`, Restrict), `AmountVnd` (decimal(18,2)), `TotalXu` (int), `Status` (varchar(20): `Pending`, `Approved`, `Rejected`, `Cancelled`), `Note` (varchar(255), nullable), `ProcessedById` (int, nullable, FK trỏ tới `Accounts.Id`, Restrict), `CreatedAt` (datetime(6)), `ProcessedAt` (datetime(6), nullable).

---

## 2. BẢO TOÀN DỮ LIỆU CŨ & FILE SAO LƯU

- **Bản sao lưu trước migration:** File `backup_game_asm1_before_lab7.sql` (14.5 KB) lưu trữ an toàn nguyên vẹn tại thư mục gốc backend.
- **Bảo toàn 16 tài khoản cũ (Id: 1, 52–66):**
  - Không drop bảng `Accounts`, không truncate, không recreate CSDL.
  - Tự động gán `RoleId = 2` (Player), `Balance = 0`.
  - Sinh mã `AccountCode` duy nhất định dạng 8 ký tự (`GA` + 6 ký tự) cho từng tài khoản.
- **Bảo toàn 7 nhân vật cũ (Id: 1, 3, 5, 6, 7, 8, 9):**
  - Giữ nguyên `Level` của từng nhân vật.
  - Tính toán lại toàn bộ chỉ số `Hp`, `Attack`, `Defense` theo đúng công thức Lab 7 trước khi drop cột `Class` cũ:
    - `Id = 6` (`string` cũ, Level 100): Chuyển thành **Warrior** (`ClassId = 1`), `Hp = 2130`, `Attack = 309`, `Defense = 307`.
    - `Id = 1, 7, 9` (Level 1): **Warrior** (`ClassId = 1`), `Hp = 150`, `Attack = 12`, `Defense = 10`.
    - `Id = 3, 5, 8` (Level 1): **Mage** (`ClassId = 2`), `Hp = 90`, `Attack = 18`, `Defense = 4`.

---

## 3. SEED DỮ LIỆU & PHÂN QUYỀN (AUTHORIZATION)

- **Seed Roles:**
  - `Id = 1`: `Admin`
  - `Id = 2`: `Player`
- **Seed CharacterClasses:**
  - `Id = 1`: `Warrior` (BaseHp 150, BaseAttack 12, BaseDefense 10, Hp/Lvl 20, Atk/Lvl 3, Def/Lvl 3)
  - `Id = 2`: `Mage` (BaseHp 90, BaseAttack 18, BaseDefense 4, Hp/Lvl 10, Atk/Lvl 5, Def/Lvl 1)
  - `Id = 3`: `Archer` (BaseHp 110, BaseAttack 15, BaseDefense 6, Hp/Lvl 14, Atk/Lvl 4, Def/Lvl 2)
- **Seed TopupPackages:**
  - `Id = 1`: Gói Đồng (20.000 VNĐ, 200 Xu, Thưởng 0 Xu, Tổng 200 Xu)
  - `Id = 2`: Gói Bạc (50.000 VNĐ, 500 Xu, Thưởng 25 Xu, Tổng 525 Xu)
  - `Id = 3`: Gói Vàng (100.000 VNĐ, 1.000 Xu, Thưởng 100 Xu, Tổng 1.100 Xu)
  - `Id = 4`: Gói Kim Cương (200.000 VNĐ, 2.000 Xu, Thưởng 300 Xu, Tổng 2.300 Xu)
- **Tài khoản quản trị Admin mặc định:**
  - Username: `admin`
  - Mật khẩu: `Admin@123`
  - Role: `Admin` (`RoleId = 1`)
  - Đảm bảo bằng `EnsureAdminAsync()` tự động khi khởi động app, không ảnh hưởng tài khoản người dùng cũ.
- **Cơ chế xác thực:** JWT Bearer Token hỗ trợ cả Header `Authorization: Bearer <token>` và HttpOnly Cookie `token`. Claim chứa `NameIdentifier` (AccountId), `Name` (Username), và `Role` (`ClaimTypes.Role`).

---

## 4. DANH SÁCH 20 API TRIỂN KHAI THEO ĐẶC TẢ

1. `POST /api/auth/register`: Đăng ký tài khoản mới (trả về id, username, accountCode).
2. `POST /api/auth/login`: Đăng nhập (trả về token, username, role, accountCode).
3. `POST /api/auth/logout`: Xóa cookie token đăng xuất.
4. `GET /api/auth/me`: Kiểm tra phiên đăng nhập hiện tại.
5. `GET /api/accounts/me`: Xem chi tiết hồ sơ tài khoản (id, username, accountCode, balance, role).
6. `PUT /api/accounts/me/password`: Đổi mật khẩu tài khoản hiện tại.
7. `GET /api/classes`: Lấy danh sách 3 lớp nhân vật kèm chi tiết bảng chỉ số (Public).
8. `GET /api/characters`: Lấy danh sách nhân vật của người chơi đăng nhập.
9. `GET /api/characters/{id}`: Xem chi tiết 1 nhân vật của người chơi.
10. `POST /api/characters`: Tạo nhân vật mới (chọn classId, khởi tạo chỉ số cấp 1 chuẩn).
11. `PUT /api/characters/{id}`: Đổi tên nhân vật thuộc sở hữu.
12. `DELETE /api/characters/{id}`: Xóa nhân vật thuộc sở hữu.
13. `POST /api/characters/{id}/level-up`: Thăng cấp nhân vật (tối đa cấp 100, cộng chỉ số chính xác).
14. `GET /api/topup-packages`: Lấy danh sách 4 gói nạp sắp xếp theo giá tăng dần (Public).
15. `POST /api/topups`: Tạo đơn nạp tiền trạng thái `Pending` (chặn nếu đã có đơn Pending khác - 409 Conflict).
16. `GET /api/topups/history`: Xem lịch sử đơn nạp của người chơi đăng nhập.
17. `PUT /api/topups/{id}/cancel`: Người chơi tự hủy đơn nạp `Pending` của mình thành `Cancelled`.
18. `GET /api/admin/topups`: Quản trị viên xem tất cả đơn nạp kèm lọc trạng thái query.
19. `PUT /api/admin/topups/{id}/approve`: Duyệt đơn nạp nguyên tử bằng `ExecuteUpdateAsync` (+Xu cho tài khoản, chặn duyệt lại - 409 Conflict).
20. `PUT /api/admin/topups/{id}/reject`: Từ chối đơn nạp kèm ghi chú lý do, không cộng Xu.
21. `GET /api/admin/accounts`: Xem danh sách tất cả tài khoản hệ thống kèm số dư, mã GA, vai trò.
22. `GET /api/admin/characters`: Xem danh sách tất cả nhân vật hệ thống kèm tên chủ sở hữu.
23. `DELETE /api/admin/characters/{id}`: Quản trị viên xóa bất kỳ nhân vật nào.

---

## 5. KẾT QUẢ KIỂM THỬ (TC-A01 ĐẾN TC-A22) & GIẢI THÍCH TEST CASE THỨ 23

Trong script kiểm thử tự động `run_tests_lab7.ps1`, tổng cộng có 23 bước kiểm tra được thực thi và toàn bộ **23/23 đều PASS**.

### Làm rõ test thứ 23:
Bộ đặc tả Lab 7 quy định 22 ca kiểm thử chính thức từ `TC-A01` đến `TC-A22`. Trong quá trình chạy script tự động, bước kiểm thử số 15 được tách thành 2 bước rõ ràng:
- `TC-A15_Prep`: Tạo một đơn nạp tiền mới (Gói 2: 50.000 VNĐ / 525 Xu) ở trạng thái `Pending` để chuẩn bị cho Admin duyệt.
- `TC-A15`: Admin duyệt đơn nạp này bằng API `PUT /api/admin/topups/{id}/approve` và xác nhận số dư tài khoản người chơi được cộng nguyên tử thêm chính xác 525 Xu.
Vì vậy, có 23 dòng kết quả kiểm thử, bao quát đầy đủ và vượt toàn bộ 22 ca kiểm thử `TC-A01` – `TC-A22`.

### Bảng kết quả chi tiết:
| Test ID | Nội dung kiểm thử | Trạng thái | Ghi chú kết quả thực thi |
| :--- | :--- | :---: | :--- |
| **TC-A01** | Xem các lớp nhân vật (`GET /api/classes`) | PASS | Đủ 3 class: Warrior (HP 150), Mage (HP 90), Archer (HP 110) |
| **TC-A02** | Xem các gói nạp (`GET /api/topup-packages`) | PASS | Đủ 4 gói: Gói 1 (200 Xu) đến Gói 4 (2300 Xu) |
| **TC-A03** | Đăng ký tài khoản Player A | PASS | Trả về `accountCode` chuẩn `^GA[A-Z0-9]{6}$` |
| **TC-A04** | Đăng nhập phân quyền Role claim | PASS | Player nhận role `Player`, Admin nhận role `Admin` |
| **TC-A05** | Xem profile cá nhân (`GET /api/accounts/me`) | PASS | `username`, `role: Player`, `balance: 0`, đúng `accountCode` |
| **TC-A06** | Đổi mật khẩu (`PUT /api/accounts/me/password`) | PASS | Mã 204 NoContent, login lại bằng pass mới thành công |
| **TC-A07** | Tạo nhân vật Mage cấp 1 | PASS | ClassName: Mage, Level 1, HP 90, Atk 18, Def 4 |
| **TC-A08** | Thăng cấp nhân vật Mage lên cấp 2 | PASS | Level 2, HP 100 (+10), Atk 23 (+5), Def 5 (+1) |
| **TC-A09** | Tạo nhân vật Warrior cấp 1 | PASS | ClassName: Warrior, Level 1, HP 150, Atk 12, Def 10 |
| **TC-A10** | Đổi tên nhân vật (`PUT /api/characters/{id}`) | PASS | Đổi tên nhân vật thành công |
| **TC-A11** | Người chơi xóa nhân vật của mình | PASS | Xóa trả về 204, sau đó GET trả về 404 Not Found |
| **TC-A12** | Tạo đơn nạp tiền Pending | PASS | Status `Pending`, `transferContent` khớp với `accountCode` |
| **TC-A13** | Chặn tạo đơn thứ 2 khi có đơn Pending | PASS | Trả về lỗi `409 Conflict` |
| **TC-A14** | Hủy đơn nạp Pending (`PUT .../cancel`) | PASS | Trạng thái chuyển thành `Cancelled` |
| **TC-A15_Prep**| Chuẩn bị đơn nạp Gói 2 cho Admin | PASS | Đơn nạp 525 Xu tạo thành công ở trạng thái `Pending` |
| **TC-A15** | Admin duyệt đơn nạp nguyên tử | PASS | Status `Approved`, số dư người chơi cập nhật lên 525 Xu |
| **TC-A16** | Chặn duyệt lại đơn đã duyệt | PASS | Trả về lỗi `409 Conflict` |
| **TC-A17** | Admin từ chối đơn nạp kèm lý do | PASS | Status `Rejected`, lưu `note`, số dư không đổi |
| **TC-A18** | Admin xem danh sách tài khoản | PASS | Trả về danh sách tài khoản kèm vai trò và mã GA |
| **TC-A19** | Admin xem toàn bộ nhân vật server | PASS | Trả về danh sách kèm tên người sở hữu (`ownerUsername`) |
| **TC-A20** | Admin xóa nhân vật của người chơi khác | PASS | Xóa thành công với mã 204 NoContent |
| **TC-A21** | Chặn gọi API bảo vệ khi chưa đăng nhập | PASS | Trả về lỗi `401 Unauthorized` |
| **TC-A22** | Chặn Player gọi API của Admin | PASS | Trả về lỗi `403 Forbidden` |

---

## 6. CẤU HÌNH VẬN HÀNH BACKEND

- **Địa chỉ API:** `http://localhost:5254`
- **Swagger UI:** `http://localhost:5254/swagger`
- **CORS Policy:** Cho phép client `http://localhost:3000` (Next.js frontend) với đầy đủ Headers, Methods (`GET`, `POST`, `PUT`, `DELETE`) và Credentials (`AllowCredentials`).
- **Lệnh chạy local an toàn:**
  Sử dụng script `run-local.ps1` hoặc chạy trực tiếp với biến môi trường:
  ```powershell
  $env:ConnectionStrings__Default = "Server=127.0.0.1;Port=3306;Database=game_asm1;User=root;Password=Cc@123123123;"
  $env:Jwt__Key = "SkibidiGameApiSecretKey2026Lab7Lab8ASM2VerySecure123456"
  dotnet run --project D:\AI\Skibidi_API_game\GameApi.csproj
  ```
