# AGENTS.md — Water Blocks

## 1. Tổng quan dự án
- **Tên game:** Water Blocks
- **Thể loại:** 2D Casual Puzzle
- **Nền tảng mục tiêu:** Android (Portrait)
- **Engine:** Unity `6000.3.12f1` (Unity 6, URP 2D)
- **Input:** Unity New Input System (`com.unity.inputsystem`)
- **UI:** uGUI (`com.unity.ugui`)

## 2. Kiến trúc thư mục (`Assets/Scripts/`)
Dự án được tổ chức theo 7 module chính:

- `Assets/Scripts/Game/` — Vòng đời game, Game State Machine, điều phối luồng chơi (Start, Playing, Win, Lose, Pause).
- `Assets/Scripts/Board/` — Dữ liệu lưới/bàn chơi, tọa độ ô, trạng thái chiếm chỗ, hiển thị Board.
- `Assets/Scripts/Blocks/` — Định nghĩa Block/Piece, hình dạng, thuộc tính nước/màu, hiển thị Block.
- `Assets/Scripts/Input/` — Tiếp nhận thao tác chạm/kéo/thả từ người chơi (New Input System) và chuyển thành ý định điều khiển.
- `Assets/Scripts/Puzzle/` — Logic giải đố, kiểm tra hợp lệ, cơ chế xử lý nước/block, điều kiện thắng/thua.
- `Assets/Scripts/Level/` — Cấu trúc dữ liệu Level (`Assets/ScriptableObjects/Levels/`), nạp và chuyển màn chơi.
- `Assets/Scripts/UI/` — Giao diện người dùng (HUD, Menu, Popup thắng/thua, Settings).

> **Lưu ý:** Thư mục `Assets/Scripts/Core/` hiện có sẵn trong project. Không tự ý xóa hoặc gộp cho đến khi xác định rõ mục đích sử dụng.

## 3. Quy tắc làm việc cho AI Agent & Developer
1. **Tuân thủ `GAME_RULES.md`:** Chỉ implement gameplay dựa trên các rule đã được xác minh trong `GAME_RULES.md`. Không tự ý bịa thêm cơ chế nếu mục đó đang để trống.
2. **Tách biệt trách nhiệm (Separation of Concerns):**
   - `Input` không sửa trực tiếp dữ liệu `Board` nếu chưa qua lớp điều phối (`Game` / `Puzzle`).
   - Ưu tiên viết logic `Board`, `Blocks`, `Puzzle` thuần C# (tách khỏi `MonoBehaviour` khi có thể) để kiểm thử dễ dàng bằng `Assets/Tests/EditMode/`.
3. **Không phá vỡ cấu trúc hiện có:** Không xóa hoặc sửa các file cấu hình (`ProjectSettings/`, `Packages/`, `.meta`) khi chưa có yêu cầu rõ ràng.
4. **Cập nhật tiến độ:** Ghi nhận trạng thái công việc trong `TASK_BOARD.md`.
5. **Chuẩn Android Portrait:** Mọi thiết kế UI, Camera và Input phải ưu tiên tỷ lệ màn hình dọc (Portrait) và tối ưu hiệu năng cho thiết bị di động.
