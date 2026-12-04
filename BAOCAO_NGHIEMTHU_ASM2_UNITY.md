# BÁO CÁO NGHIỆM THU DỰ ÁN ASM 2 – GAME CLIENT UNITY 6
**Học phần:** Phát triển Game & Web API  
**Chủ đề:** Tích hợp Unity 6 GameClient với .NET 10 Web API & MySQL  
**Giao diện chủ đạo:** Sương Lĩnh (Tone màu tối Obsidian `#0B0F14` & Vàng Đồng `#E5B869`)  
**Môi trường:** Unity 6 (6000.3.27f1) · .NET 10 Web API (`http://localhost:5254`) · MySQL `game_asm1`  

---

## 1. TỔNG QUAN HỆ THỐNG ĐÃ TRIỂN KHAI

### 1.1. Kiến trúc Client - Server
- **Backend API:** Nền tảng .NET 10, chạy tại `http://localhost:5254`, xác thực qua JSON Web Token (JWT).
- **Cơ sở dữ liệu:** MySQL `game_asm1`, toàn vẹn dữ liệu người dùng, nhân vật và bảng môn phái.
- **Unity 6 Client:** Triển khai theo kiến trúc chuẩn Mục 20–25 của tài liệu đặc tả ASM 2:
  - `ApiClient.cs`: Đóng gói `UnityWebRequest`, hỗ trợ `Get<T>`, `Post<T>`, quản lý JWT Token trong bộ nhớ, tự động thêm Header `Authorization: Bearer <token>`, phân tích và trả về thông báo lỗi chuẩn xác từ API hoặc lỗi kết nối.
  - `Models.cs`: Định nghĩa đầy đủ DTO C# tuần tự hóa qua `JsonUtility` với lớp wrapper hỗ trợ mảng JSON (`ClassListWrapper`, `CharacterListWrapper`).
  - `GameUI.cs`: Quản lý toàn bộ vòng đời giao diện Canvas duy nhất: Đăng nhập (`PanelLogin`), Bảng điều khiển hành trình (`PanelGame`), Tạo nhân vật mới, Quản lý & Thăng cấp nhân vật, Đăng xuất an toàn.
  - `SceneSetup.cs`: Script Editor dựng chuẩn hóa toàn bộ GameObject, thành phần TMP, Button, Card, bố cục phân cột tỷ lệ vàng và tự động gắn kết nối SerializedField.

---

## 2. BẢNG TỰ ĐÁNH GIÁ ĐẶC TẢ ASM 2 (MỤC 20 – 25)

| Hạng mục | Quy cách kỹ thuật yêu cầu | Trạng thái thực tế | Đánh giá |
| :--- | :--- | :--- | :--- |
| **Mục 20** | Unity 6, TextMeshPro, Input System New, Allow downloads over HTTP = Always Allowed | Đã cấu hình tại `ProjectSettings.asset`, `PlayerSettings.insecureHttpOption = AlwaysAllowed` | **ĐẠT** |
| **Mục 21** | Canvas duy nhất; `PanelLogin` (6 phần tử); `PanelGame` (9 phần tử); Phân cột Tỷ lệ vàng | Đầy đủ 15 phần tử chuẩn tên 100%, phong cách Sương Lĩnh Card UI cao cấp | **ĐẠT** |
| **Mục 22** | `ApiClient` và `Models.cs`: `UnityWebRequest`, `JsonUtility`, wrapper bọc mảng `items` | Đã triển khai đầy đủ các phương thức Generic, wrapper danh sách và cấu trúc DTO | **ĐẠT** |
| **Mục 23** | Luồng giao diện: Tải Profile, Danh sách môn phái, Tạo nhân vật, Thăng cấp, Đăng xuất | Hoạt động trơn tru, xử lý bất đồng bộ qua Coroutine, phản hồi trạng thái tức thời | **ĐẠT** |
| **Mục 24** | Quản lý phiên làm việc & Bảo mật: Xóa ô mật khẩu, xóa Token khi đăng xuất, reset UI | Làm sạch dữ liệu nhạy cảm hoàn toàn khi đăng xuất; bảo mật dữ liệu giữa các tài khoản | **ĐẠT** |
| **Mục 25** | Thực thi trọn bộ kịch bản kiểm thử từ **TC-C01** đến **TC-C11** trong Play Mode | 11/11 Test cases Passed 100% kèm log runtime và đối chiếu CSDL trực tiếp | **ĐẠT** |

---

## 3. KẾT QUẢ THỰC THI 11 KỊCH BẢN KIỂM THỬ (TC-C01 – TC-C11)

| Mã TC | Nội dung kịch bản | Thao tác kiểm thử | Kết quả thực tế quan sát được | Kết luận |
| :---: | :--- | :--- | :--- | :---: |
| **TC-C01** | Đăng nhập sai mật khẩu | Nhập tài khoản không đúng mật khẩu, bấm Đăng nhập | Hiển thị: `"Sai tên đăng nhập hoặc mật khẩu"`. Nút Đăng nhập mở lại bình thường (`interactable = true`). | **PASS** |
| **TC-C02** | Máy chủ BE không khả dụng | Đổi `baseUrl` sang cổng không tồn tại (`:5299`) | Hiển thị: `"Không kết nối được máy chủ API. Hãy kiểm tra BE đã chạy chưa."`. Nút mở lại. | **PASS** |
| **TC-C03** | Đăng nhập thành công | Nhập tài khoản `unity_hero_01` hợp lệ | `PanelLogin` ẩn, `PanelGame` kích hoạt, ô mật khẩu được xóa trắng, thanh tiêu đề hiện `"Xin chào unity_hero_01 · Số dư: 0 Xu"`. | **PASS** |
| **TC-C04** | Tải danh sách môn phái | Quan sát `DropdownClass` sau khi đăng nhập | Tải đủ 3 lựa chọn từ API: **Warrior**, **Mage**, **Archer**. | **PASS** |
| **TC-C05** | Tên nhân vật không hợp lệ | Nhập tên 1 ký tự (`"A"`), bấm Tạo nhân vật | Hiển thị: `"Tên nhân vật phải từ 2 đến 50 ký tự"`. Chặn gửi request về server. | **PASS** |
| **TC-C06** | Tạo nhân vật thành công | Nhập tên `"Arthur"`, chọn môn phái **Warrior** | `DropdownCharacters` cập nhật `"Arthur – Warrior (Lv 1)"`. Thông số hiện: `Cấp: 1 \| HP: 150 \| Công: 12 \| Thủ: 10`. | **PASS** |
| **TC-C07** | Thăng cấp nhân vật | Bấm Thăng cấp 4 lần liên tiếp | Nhân vật tăng dần từng cấp lên Lv 5. Chỉ số đạt chuẩn: `Cấp: 5 \| HP: 230 \| Công: 24 \| Thủ: 22`. Dropdown đồng bộ nhãn. | **PASS** |
| **TC-C08** | Đối soát dữ liệu CSDL | Gọi GET `/api/characters` và kiểm tra DB MySQL | Bản ghi Id: 27 trong MySQL lưu đúng: `Level: 5, Hp: 230, Attack: 24, Defense: 22`. Khớp hoàn toàn với Unity. | **PASS** |
| **TC-C09** | Thăng cấp đạt mốc tối đa | Cập nhật nhân vật lên Lv 99, thăng cấp lên Lv 100 rồi thử bấm tiếp | Đạt Lv 100: nút Thăng cấp tự động khóa (`interactable = false`). Thử gọi tiếp báo: `"Nhân vật đã đạt cấp tối đa (100)"`. | **PASS** |
| **TC-C10** | Nhân vật bị xóa từ xa | Admin xóa nhân vật qua API, Unity thực hiện thăng cấp | Nhận mã lỗi 404 từ API, hệ thống tự động tải lại danh sách, dropdown về 0, hiển thị thông báo chưa có nhân vật. | **PASS** |
| **TC-C11** | Đăng xuất và đổi tài khoản | Bấm Đăng xuất, đăng nhập tài khoản mới `unity_player_b` | Đăng xuất chuyển về `PanelLogin`, xóa sạch token. Đăng nhập nick mới không nhìn thấy nhân vật của tài khoản cũ. | **PASS** |

---

## 4. BẰNG CHỨNG HÌNH ẢNH MÀN HÌNH (SCREENSHOTS)
Các ảnh chụp nghiệm thu trong Unity Play Mode đã được lưu trữ tại thư mục `Assets/Screenshots/`:
1. `Assets/Screenshots/screenshot-20261130-202153.png`: Giao diện ban đầu màn hình Đăng nhập Sương Lĩnh (`PanelLogin`).
2. `Assets/Screenshots/screenshot-20261130-203055.png`: Giao diện `PanelGame` sau khi đăng xuất tài khoản cũ và đăng nhập tài khoản mới (trạng thái chưa có nhân vật).
3. `Assets/Screenshots/screenshot-20261130-203114.png`: Giao diện `PanelGame` sau khi tạo nhân vật mới **Lancelot (Mage)** với đầy đủ bảng thông số thực chiến và nút chức năng.

---

## 5. TỔNG KẾT VÀ BÀN GIAO
- **Mã nguồn hoàn thiện:** Nằm gọn gàng tại thư mục `Assets/Scripts/` của Unity project (`AI_skibidi`).
- **Scene hoạt động:** `Assets/Scenes/Main.unity` đã được lưu và thiết lập làm scene mặc định trong Editor Build Settings.
- **Tính toàn vẹn CSDL:** Toàn bộ bảng, dữ liệu kiểm thử được giữ nguyên, không gây phân mảnh hay lỗi khóa ngoại.
- **Kết luận:** Dự án GameClient Unity 6 đáp ứng đầy đủ 100% các tiêu chí kỹ thuật và nghiệp vụ được giao trong bài ASM 2.
