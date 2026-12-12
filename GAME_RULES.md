# GAME_RULES.md — Water Blocks

> **Lưu ý:** Các mục chưa xác minh được cố ý để trống. Chỉ điền khi đã chốt thiết kế.

## 1. Thông tin chung (Đã xác minh)
- **Tên game:** Water Blocks
- **Thể loại:** 2D Casual Puzzle
- **Nền tảng:** Android
- **Hướng màn hình:** Portrait

## 2. Mục tiêu cốt lõi & Vòng lặp chơi (Core Loop)
- **Mục tiêu người chơi:** 
- **Vòng lặp một lượt / một màn:** 

## 3. Bàn chơi (Board)
- **Kích thước lưới (Grid Size):** 
- **Các loại ô (Cell Types):** 
- **Ô đặc biệt / Vật cản:** 

## 4. Khối & Nước (Blocks & Water)
- **Các loại Block:**
  - `Storage` Tank: Block chứa nước, truyền toàn bộ lượng nước của mình sang mục tiêu hợp lệ khi có đường nối tới `Receiver`.
  - `Receiver` Tank: Bể nhận nước duy nhất cho mỗi màu trong một màn chơi; nhận nước từ các `Storage` Tank cùng màu.
  - Phân loại tank được khai báo tường minh qua `WaterTankType` (`Storage` / `Receiver`), không suy luận từ màu hay sức chứa.
- **Hình dạng / Kích thước Block:** Hỗ trợ block 1x1, chữ nhật ngang/dọc và hình dạng bất quy tắc theo danh sách ô local `Vector2Int`.
- **Thuộc tính màu sắc / loại nước:**
  - **Nước chỉ có 1 màu chung duy nhất** (`WaterData.SharedWaterColor` / `WaterView.sharedWaterColor`).
  - **Sự khác biệt màu sắc nằm ở khối Block (`BlockColor`):** Nước chỉ truyền giữa các Block có **cùng màu Block**. Mỗi màu Block có **duy nhất 1 Receiver** trong màn chơi; tất cả Block khác cùng màu Block là `Storage`.
- **Cơ chế nước chảy / lấp đầy / tương tác:**
  - **Tiếp xúc vật lý (Adjacency):** Hai Block phải chạm nhau ít nhất một cạnh chung hợp lệ trên lưới (tiếp xúc ngang/dọc, không tính đường chéo).
  - **Truyền toàn phần (Full Transfer):** Toàn bộ lượng nước của `Storage` Tank được truyền đi; không hỗ trợ truyền một phần.
  - **Sức chứa & Trạng thái Receiver:** `Receiver` không cần rỗng (đang có nước vẫn nhận thêm bình thường); luôn kiểm tra `Receiver.CurrentWater + Storage.CurrentWater <= Receiver.Capacity`, tổng sức chứa `Receiver` phải đủ chứa toàn bộ nước của các `Storage` Tank cùng màu trong màn chơi.
  - **Xóa Block sau khi truyền:**
    - `Storage` Tank sau khi truyền hết nước về `0` bị xóa khỏi `BlockManager`, giải phóng toàn bộ ô trong `GridOccupancy` và xóa visual GameObject.
    - **`Receiver` Tank sau khi đạt đầy sức chứa (`CurrentAmount >= Capacity`) cũng biến mất khỏi bàn chơi**, giải phóng toàn bộ ô trong `GridOccupancy` để mở đường cho các khối khác (như trong Level 2–5).
  - **Truyền trực tiếp & Truyền đồng thời:** Chỉ những `Storage` Tank **tiếp xúc cạnh trực tiếp** với `Receiver` cùng màu Block mới truyền nước (không truyền gián tiếp qua `Storage` khác). Nếu có từ 2 `Storage` Tank trở lên cùng chạm cạnh trực tiếp vào `Receiver`, chúng sẽ **truyền nước đồng thời** kèm animation.
  - **Điều kiện kích hoạt (Trigger):** Người chơi kéo `Storage` Tank (hoặc kéo `Receiver`) để hai khối cùng màu Block chạm cạnh trực tiếp thì lập tức kích hoạt truyền nước mà không cần nút xác nhận thêm.
  - **Di chuyển trong lúc truyền nước:** Trong suốt thời gian animation truyền nước đang diễn ra, người chơi vẫn có thể chọn và di chuyển các Block trên bàn chơi (bao gồm cả `Storage` Tank hoặc `Receiver` đang truyền nước), và các khối mới chạm cạnh hợp lệ sẽ bắt đầu truyền đồng thời; khối đã truyền cạn và bắt đầu animation biến mất (`IsRemoving`) sẽ tự nhả chọn và không thể kéo nữa.

## 5. Điều khiển (Input)
- **Thao tác chính (Tap / Drag / Swipe / Rotate):** Chạm và kéo khối theo lưới bằng chuột hoặc cảm ứng; điều khiển vẫn hoạt động bình thường trong lúc truyền nước (chỉ khóa toàn bộ input khi qua màn `SUCCESS`).
- **Quy tắc đặt / di chuyển Block hợp lệ:** 
- **Xử lý khi thao tác không hợp lệ:** 

## 6. Luật giải đố (Puzzle Rules)
- **Điều kiện ăn / xóa / hoàn thành:** `Storage` Tank sau khi truyền hết nước về `Receiver` sẽ bị xóa và giải phóng các ô lưới.
- **Hiệu ứng dây chuyền / Combo (nếu có):** Chuỗi các `Storage` Tank cùng màu Block kề cạnh dẫn về `Receiver` được xử lý tuần tự từng bước kèm animation.
- **Điều kiện thắng (Win Condition):** Toàn bộ `Receiver` bắt buộc trong màn chơi đều đạt đầy sức chứa (`CurrentAmount >= Capacity`) sau khi chuỗi truyền nước & animation hoàn tất. Khóa input, hiển thị `SUCCESS` và nút `CONTINUE` (chỉ kích hoạt 1 lần).
- **Điều kiện thua (Lose Condition):** 

## 7. Tiến trình & Màn chơi (Level Progression)
- **Cấu trúc Level / Wave:** Dữ liệu màn chơi lưu bằng `LevelConfig` (`ScriptableObject`), nạp tuần tự qua `LevelManager`. Reset sẽ dựng lại toàn bộ trạng thái ban đầu của màn (bao gồm cả các `Storage` Tank đã bị xóa).
- **Giới hạn lượt / thời gian (nếu có):** 
- **Hệ thống sao / điểm số:** 

## 8. Hỗ trợ & Vật phẩm (Boosters / Power-ups)
- **Danh sách Booster (nếu có):** 

## 9. Âm thanh, VFX & Haptics
- **Phản hồi khi chạm / đặt / hoàn thành:**
  - Chọn khối (`OnBlockSelected`): phát SFX chọn khối (`sfx_block_select`).
  - Di chuyển hợp lệ (`OnBlockMoved`): phát SFX trượt nhẹ chống spam (`sfx_block_move`).
  - Di chuyển bị chặn (`OnBlockMoveRejected`): phát SFX cảnh báo nhẹ (`sfx_block_invalid`).
  - Bắt đầu truyền nước (`OnTransferTriggered`): phát SFX dòng nước chảy (`sfx_water_transfer`).
  - Xóa `Storage` đã truyền hết (`OnStorageRemoved`): phát SFX bọt nước tan (`sfx_storage_remove`).
  - `Receiver` đạt đầy sức chứa (`OnReceiverCompleted`): phát chuông hoàn thành (`sfx_receiver_complete`).
  - Qua màn `SUCCESS` (`GameState.LevelComplete`): phát hợp âm chiến thắng (`sfx_level_success`).
  - Nút UI (`RESET`, `CONTINUE`, bật `SOUND`) phát SFX bấm nút (`sfx_ui_click`); nhạc nền (`bgm_puzzle_loop`) lặp liên tục ở chế độ chơi và bật/tắt đồng bộ qua nút `SOUND / MUTE` ở góc trên bên trái.
