# TASK_BOARD.md — Water Blocks

## Done (Implementation)
- [x] **TASK 01:** Kiểm tra Unity project (`6000.3.12f1`, URP 2D), packages, cấu hình 2D/Portrait, tạo `Assets/Scripts/Game/` và khởi tạo `AGENTS.md`, `TASK_BOARD.md`, `GAME_RULES.md`.
- [x] **TASK 02:** Triển khai `BoardGrid`, `GridOccupancy`, `BoardView` (`WaterBlocks.Board.asmdef`) và EditMode tests (`BoardGridTests`, `GridOccupancyTests`).
- [x] **TASK 03:** Triển khai `BlockData`, `BlockController`, `BlockView`, `BlockManager`, `BlockTestSetup` (`WaterBlocks.Blocks.asmdef`) và EditMode tests (`BlockSystemTests`).
- [x] **TASK 04:** Triển khai `BlockMovementService` (`WaterBlocks.Puzzle.asmdef`), `BlockInputController` (`WaterBlocks.Input.asmdef`), animation trượt `BlockView`, và EditMode tests (`BlockMovementAndInputTests`).
- [x] **TASK 05 + UPDATE:** Triển khai `WaterTankType`, `WaterData` (1 màu nước chung), `BlockData.BlockColor`, `WaterView`, `WaterReceiverRegistry`, `WaterValidator` (tiếp xúc cạnh qua `GridOccupancy`), `WaterChainResolver`, `WaterSystem`, `WaterTransferRunner`, đồng bộ `GAME_RULES.md`, và EditMode tests (`WaterSystemTests`, `WaterTankChainTests`).
- [x] **TASK 06:** Triển khai `LevelConfig`, `LevelManager`, `PuzzleCompletionChecker`, `GameManager`, `HUDController`, tạo đủ 5 asset `Level_01.asset`..`Level_05.asset` từ video tham chiếu, cùng EditMode (`LevelAndCompletionTests`) & PlayMode (`Level1VerticalSlicePlayModeTests`) tests.
- [x] **TASK 07 (Fixes & Audit):** Cập nhật quy tắc truyền trực tiếp/đồng thời + xóa `Receiver` khi đầy, sửa `HUDController` `TEST COMPLETE` fallback, và bổ sung `AllFiveLevelsValidationTests`.
- [x] **TASK 08 (Visual Polish & Sprites):** Tạo 9 sprite gốc trong `Assets/Art/Sprites/`, nâng cấp `BoardView`, `BlockView`, `WaterView`, `WaterTransferRunner`, `HUDController`, `HUDLayoutSetupTool` (`Apply Full Visual Polish (Task 08)`), và `VisualPolishTests`.
- [x] **TASK 09 (Autonomous Optimization & UX Refinement):**
  - Sửa race condition vị trí tia nước khi block đang trượt trong `WaterTransferRunner` (chờ trượt xong trước khi phát dòng chảy), loại bỏ `WaitForSeconds` allocation, cache `BlockView.WaterView`.
  - Thay `Update()` định kỳ trên mỗi `BlockView` bằng coroutine chỉ chạy khi di chuyển; thêm cầu nối liền mạch cho container đa ô và `BridgeMaskCount` trên `WaterView` để mực nước chảy liền khối chữ `L` & `2×3`.
  - Chuẩn hóa state guard `GameState.Resolving` trong `GameManager`, bỏ gọi `ResetRunner()` & `GetComponentInChildren` thừa trong `LevelManager.LoadLevel`, dùng buffer tái sử dụng trong `WaterChainResolver` để tránh GC allocation.
  - Tạo nền gradient `Assets/Art/Backgrounds/GameBackground.png` và thêm đổ bóng chữ `Shadow` trong `HUDLayoutSetupTool`.
  - Bổ sung test trong `VisualPolishTests.cs` (`78` tests tổng cộng: `77` EditMode + `1` PlayMode).

- [x] **TASK 10 (Audio System & Hardening Fix):**
  - Chuẩn hóa kiểm tra tập trung trong `WaterValidator`/`WaterSystem`, từ chối `NaN`/`Infinity`/enum lỗi trên `WaterData`, `BlockData`, `LevelConfig`, `BoardGrid`, và sửa `HUDController` animation tiêu đề cho `allLevelsCompletePanel` riêng (`84` tests).
  - Sinh bộ 9 file WAV gốc (`Assets/Audio/SFX/sfx_*.wav` & `Assets/Audio/BGM/bgm_puzzle_loop.wav`), triển khai `AudioManager` hướng sự kiện trong `WaterBlocks.Game`, thêm nút `SOUND / MUTE` góc trên trái vào `HUDController` & `HUDLayoutSetupTool`, và bổ sung `AudioSystemTests` (`88` tests tổng cộng: `87` EditMode + `1` PlayMode).

## Test Execution Status (Honest Report)
- **Automated Tests Written:** `88` (`87` EditMode tests across 10 files + `1` PlayMode `UnityTest`).
- **Automated Tests Executed:** `0` *(Blocker: `Unity.exe -batchmode` báo lỗi `It looks like another Unity instance is running with this project open`)*.
- **Automated Tests Passed:** `0`
- **Automated Tests Failed:** `0`
- **Manual Visual & Gameplay Checks Completed:** `0 / 5` levels *(chờ người dùng chạy lại menu polish và kiểm tra trực tiếp trong Game View)*.

## Readiness Checklist (Gameplay Recording & GitHub Delivery)
- [ ] Bấm menu **`Water Blocks > Apply Full Visual Polish (Task 08)`** rồi nhấn **`Ctrl + S`** để áp dụng `GameBackground.png`, nút `SoundButton`, `AudioManager` (cùng 9 clip WAV), `Shadow` cho text, cầu nối container & các sprite mới vào `GameScene.unity` và `BlockViewPrefab.prefab`.
- [ ] Khóa **Default Orientation = Portrait** trong **Project Settings > Player > Resolution and Presentation** *(nếu cần chuẩn mobile portrait)*.
- [ ] Mở **Window > General > Test Runner** → chạy **Run All** ở cả tab **EditMode** (`87` tests) và **PlayMode** (`1` test).
- [ ] Chơi quay video toàn bộ Level 1 → Level 5 (`RESET`, `CONTINUE`, `SUCCESS`, `TEST COMPLETE`).
- [ ] Khởi tạo Git repo (`git init` + `.gitignore` chuẩn Unity để bỏ qua `Library/`, `Temp/`, `Logs/`, `UserSettings/`) trước khi đẩy lên GitHub.
