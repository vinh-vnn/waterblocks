# Water Blocks

Water Blocks là game giải đố 2D trên bàn lưới. Người chơi kéo các khối bể để nối bể chứa nước với bể nhận cùng màu. Khi hai bể chạm cạnh hợp lệ, nước chuyển tự động; mục tiêu là làm đầy tất cả bể nhận trong màn.
Video demo:  https://www.google.com/url?q=https://youtu.be/AQZ0YE3RSj4&source=gmail&ust=1797134983916000&sa=E

## Thông tin dự án

| Thuộc tính | Thông tin |
|---|---|
| Thể loại | Casual puzzle / sliding-block puzzle |
| Công nghệ | Unity, C#, Unity Input System |
| Bố cục mục tiêu | 2D portrait, camera orthographic |
| Nền tảng hướng tới | Android; chuột trong Unity Editor để kiểm thử |
| Định danh tham chiếu trong GDD | `com.quok.waterBlocks` |
| Trạng thái tài liệu | GDD mô tả bản kiểm thử 5 màn; phần mã được cung cấp có hệ thống level data-driven và dữ liệu thử, nhưng không kèm đủ asset dự án để xác nhận bản build 5 màn. |

GDD ghi cấu hình mục tiêu là Unity 6 (`6000.3.12f1`), 2D URP với Renderer2D và Unity Input System 1.19.0. Phần mã được gửi không gồm `Packages/manifest.json` hoặc `ProjectSettings`, nên chưa xác minh được cấu hình đang dùng trong project thực tế.

## Cách chơi

1. Nhấn và kéo bằng chuột hoặc chạm một khối trên màn hình.
2. Trượt khối đến vị trí hợp lệ. Khối không thể ra ngoài bàn hoặc chồng lên khối khác.
3. Đưa bể chứa chạm cạnh ngang hoặc dọc của bể nhận cùng màu. Chạm góc không kích hoạt truyền nước.
4. Khi có kết nối hợp lệ, toàn bộ lượng nước còn lại trong bể chứa được chuyển vào bể nhận.
5. Bể chứa cạn và bể nhận đầy sẽ được gỡ khỏi bàn sau hiệu ứng.
6. Làm đầy mọi bể nhận để hoàn thành màn. Dùng **Reset** để bắt đầu lại hoặc **Continue** để sang màn kế tiếp.

### Luật truyền nước trong mã nguồn

- Mỗi màu chỉ có một `Receiver` trong một level. `LevelConfig.Validate` kiểm tra cấu hình này.
- Nước chỉ truyền từ `Storage` sang `Receiver` cùng `BlockColor`. Nước không truyền từ Storage sang Storage.
- Hai khối phải tiếp xúc trực tiếp qua cạnh ô lưới. Tiếp xúc chéo hoặc kết nối gián tiếp không được tính.
- Mỗi lần truyền dùng toàn bộ lượng nước hiện tại của Storage. Receiver có thể đã có nước, nhưng phải còn đủ dung tích để nhận toàn bộ lượng chuyển.
- Nhiều Storage cùng màu đang chạm trực tiếp Receiver có thể bắt đầu truyền đồng thời.
- Việc thay đổi lượng nước là dữ liệu logic. Hình nước và dòng nước chỉ hiển thị trạng thái bằng animation, không dùng mô phỏng chất lỏng hoặc Rigidbody2D.
- Người chơi vẫn có thể kéo các khối khác trong lúc dòng nước đang chạy. Khối đang chuyển động hoặc đang trong trạng thái bị gỡ không thể được kéo.
- Màn hoàn thành khi có ít nhất một Receiver hoàn tất và không còn Receiver chưa đầy. `GameManager` khóa input khi level hoàn thành.

`MovementAxis` giới hạn hướng di chuyển của từng khối: `None`, `Horizontal`, `Vertical` hoặc `Both`. Khi kéo, `BlockMovementService` thử trượt từng ô và dừng trước vật cản để tránh xuyên qua khối khác. Một nước đi không hợp lệ bị từ chối và có phản hồi rung nhẹ.

## Màn chơi: mục tiêu GDD và dữ liệu có trong mã

GDD đặt phạm vi là tái tạo năm màn đầu. Bảng dưới mô tả tiến trình thiết kế trong GDD; đây không phải xác nhận rằng asset của cả năm màn có trong phần mã đã gửi.

| Màn | Mục tiêu và kích thước theo GDD | Trạng thái có thể xác nhận từ mã nguồn đã cung cấp |
|---|---|---|
| 1 | Bàn 4×5; dạy kéo khối và lần truyền nước đầu tiên. | `Level1AssetCreator` tạo cấu hình 5×8 gồm một Receiver xanh và hai Storage xanh dạng ô đơn. Tọa độ trong script được ghi rõ là placeholder. |
| 2 | Bàn 4×5; hai màu, ghép màu và truyền đồng thời. | `LevelConfig` và hệ thống truyền nước hỗ trợ nhiều màu; không thấy asset Level 2 trong danh sách mã được phân tích. |
| 3 | Bàn 6×6; ba màu và giải phóng chỗ trên bàn. | Logic gỡ Receiver hoàn tất và hỗ trợ nhiều màu; không thấy asset Level 3 trong danh sách mã được phân tích. |
| 4 | Bàn 6×8; khối nhiều ô và hình chữ L. | `BlockData` nhận danh sách offset ô tùy ý; `BlockTestSetup` có khối chữ L. Không thấy asset Level 4 trong danh sách mã được phân tích. |
| 5 | Bàn 6×8; giới hạn trục di chuyển và mũi tên chỉ hướng. | `MovementAxis` và mũi tên trong `BlockView` đã có; không thấy asset Level 5 trong danh sách mã được phân tích. |

Ngoài asset Level 1 do công cụ Editor tạo, mã có `BlockTestSetup` cho bàn 5×8 với năm khối mẫu: Receiver và Storage màu cyan, Receiver và Storage màu magenta, gồm khối 1 ô, ngang, dọc và chữ L. Đây là scene fixture để thử cơ chế, không phải bộ năm màn theo GDD.

Vì vậy, phần mã hiện xác nhận được **hệ thống có khả năng nạp danh sách nhiều LevelConfig**, nhưng không xác nhận được đầy đủ nội dung và bố cục năm màn theo GDD. Trước khi dùng Level 1 mẫu, cần sửa các tọa độ placeholder trong Inspector.

## Giao diện và phản hồi

GDD định hướng bố cục dọc với thanh trên gồm trạng thái âm thanh, tên level và nút reset; phần hướng dẫn đặt phía trên bàn. Board dùng khung bo góc màu xanh xám, ô nền navy và bể có viền màu, nước trong suốt.

Mã hiện có HUD cho tên level, dòng hướng dẫn, Reset, Continue, popup `SUCCESS` và trạng thái hoàn tất toàn bộ level. `BlockView` hỗ trợ viền chọn, mũi tên hướng di chuyển, animation trượt, rung khi nước đi bị từ chối và hiệu ứng gỡ bể. `WaterView` thể hiện mức nước; `WaterTransferRunner` tạo dòng nước giữa tâm các khối khi truyền.

`AudioManager` có luồng SFX, BGM và bật/tắt âm thanh. Các clip cần được gán trong scene/Inspector. Phần mã được cung cấp không kèm bộ ảnh và âm thanh được liệt kê trong GDD.

## Cấu trúc mã nguồn

| Thư mục | Vai trò |
|---|---|
| `Board/` | Lưới logic, chuyển đổi tọa độ, kiểm tra ô trống và hiển thị bàn. |
| `Blocks/` | `BlockData`, trạng thái nước, controller, view và vòng đời khối. |
| `Puzzle/` | Hướng di chuyển, xác thực kết nối, truyền nước, animation truyền và điều kiện thắng. |
| `Input/` | Đọc thao tác con trỏ, chọn và kéo khối. |
| `Level/` | `LevelConfig`, kiểm tra cấu hình, tải lại và chuyển màn. |
| `Game/` | Điều phối trạng thái game và âm thanh. |
| `UI/` | HUD, popup hoàn thành và công cụ Editor cho giao diện. |
| `Core/` | Có trong cấu trúc thư mục nhưng không có file mã trong phần được phân tích. |

Các lớp cốt lõi gồm `BoardGrid`, `GridOccupancy`, `BlockManager`, `BlockMovementService`, `WaterReceiverRegistry`, `WaterChainResolver`, `WaterValidator`, `WaterSystem`, `WaterTransferRunner`, `PuzzleCompletionChecker`, `LevelManager` và `GameManager`.

## Mở và chạy trong Unity

Phần nguồn được gửi là bản tóm tắt mã C# và file `.asmdef`, không phải một Unity project đầy đủ. Nó không kèm `Assets` đầy đủ, `Packages/manifest.json`, `ProjectSettings`, scene, sprite, audio hoặc file test. Cần mở mã trong project Unity hoàn chỉnh và cấu hình scene trước khi chạy.

1. Dùng phiên bản Unity có thể mở project. GDD đề xuất Unity 6 (`6000.3.12f1`), 2D URP/Renderer2D và Input System 1.19.0; kiểm tra cấu hình thực tế trong Package Manager và Project Settings.
2. Thêm các thư mục `Board`, `Blocks`, `Puzzle`, `Input`, `Level`, `Game` và `UI` vào `Assets` của project.
3. Tạo scene với `BoardView`, `BlockManager`, `WaterTransferRunner`, `LevelManager`, `BlockInputController` và `GameManager`. Gán các tham chiếu tương ứng trong Inspector.
4. Tạo một hoặc nhiều `LevelConfig`, thêm vào danh sách của `LevelManager`, sau đó bật `loadFirstLevelOnStart` trong `GameManager` nếu muốn tự tải level đầu khi Play.
5. Nếu dùng UI, thêm `HUDController` cùng Canvas và các nút cần thiết. Nối tham chiếu Reset/Continue và tùy chọn `AudioManager`.

Các menu Editor có trong mã:

- **Water Blocks > Create Level 1 Asset**: tạo Level 1 mẫu với vị trí placeholder.
- **Water Blocks > Auto Layout HUD UI**: tự bố trí HUD dọc.
- **Water Blocks > Setup Audio System**: tạo/nối `AudioManager`.
- **Water Blocks > Apply Full Visual Polish (Task 08)**: áp dụng thiết lập hình ảnh, HUD và âm thanh có trong công cụ.

Để thử khối, thêm `BlockTestSetup`, gán `BoardView` và `BlockManager`, rồi để `spawnOnStart` bật. Để thử kéo và truyền nước, scene cũng cần `BlockInputController` và `WaterTransferRunner` được tham chiếu đúng.

## Tạo và kiểm tra level

Tạo asset bằng **Assets > Create > Water Blocks > Level Config**. Mỗi level cấu hình kích thước bàn, kích thước ô, tiêu đề, hướng dẫn và danh sách `BlockData`.

Mỗi `BlockData` gồm ID, `gridOrigin`, `cellOffsets`, loại bể, màu, lượng nước đầu, dung tích và `allowedMovementAxis`. Khi validate, `LevelConfig` kiểm tra kích thước bàn, ID trùng, dữ liệu khối, ô ngoài bàn, chồng lấn, Receiver trùng màu, màu không có Receiver và tổng nước vượt dung tích Receiver.

