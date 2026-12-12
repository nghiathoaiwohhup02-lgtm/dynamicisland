# Dynamic Island cho Windows 10

Thanh đen co giãn ở giữa mép trên màn hình, kiểu Dynamic Island của iPhone, gom các tiện ích dùng hằng ngày khi làm việc.

## Có gì

| Tab (Id) | Chức năng |
| --- | --- |
| Tổng quan (`overview`) | Đồng hồ, ngày, thời tiết hiện tại và 3 ngày tới (Open-Meteo, không cần API key). |
| Trợ lý ngày (`day`) | Task (hạng mục) chứa việc con; % Task là trung bình % việc con, chưa có việc con thì kéo trực tiếp. Nắm biểu tượng ≡ bên trái Task hay việc con rồi kéo lên xuống để sắp xếp (vạch xanh chỉ chỗ thả; việc con chỉ đổi chỗ trong cùng Task). Đạt 100% thì tự ghi **ngày hoàn thành** (nhãn xanh "Xong hôm nay", cam nếu trễ hạn; bấm vào để sửa: Hôm qua, chọn trên lịch, hoặc gõ "hôm qua", "thứ 4", "10/12"); ngày xong hiện cạnh tên ở Tổng kết tối kèm sớm/trễ bao nhiêu ngày so với hạn, và được ghi vào cột `NgayXong` của file CSV. Task có hạn chót (bấm nút lịch: Hôm nay, Ngày mai, Thứ 6 này, Thứ 2 tuần sau, 1 tuần nữa, chọn trên lịch, hoặc gõ "mai", "thứ 6", "3 ngày", "20/12"); trợ lý tính tốc độ thật (3 tuần gần nhất), dự báo ngày xong và tô đỏ việc có nguy cơ trễ. **8:45** (thứ 2 tới thứ 6; máy tắt thì báo khi bật): tick việc to làm hôm nay và đặt mục tiêu %, có gợi ý theo tốc độ thật hoặc theo tốc độ cần để kịp hạn. **Trong ngày**: đảo chỉ hiện việc hôm nay, kéo % việc con, nút ▶ cạnh việc để chạy Pomodoro cho việc đó, ô "Phát sinh" bấm 15'/30'/60'/120' để ghi việc phát sinh và số phút mất. **18:30**: xem việc nào đạt mục tiêu, chưa đạt thì chọn lý do (bị chen việc, chờ người khác, ước sai, khác), xem gợi ý mục tiêu ngày mai, bấm "Lưu tổng kết". Kế hoạch, danh sách việc và tổng kết nằm trong cửa sổ riêng (nút cửa sổ trên đảo). Task xong 100% tự rời danh sách hôm sau; quên lưu thì sang ngày mới tự lưu. File Excel (CSV) ở `Documents\Tong-ket-ngay`: `tong-ket-ngay.csv` mỗi ngày một dòng, `tong-ket-viec.csv` từng Task, việc con, việc phát sinh (file có cột cũ được đổi tên thành `*.ban-cu.csv` rồi tạo file mới). Lần đầu mở bản 0.7, dữ liệu tab Việc cũ được chuyển sang: mỗi nhóm thành một việc to, mỗi đầu việc thành việc con. |
| Báo cáo email (`report`) | Khi file báo cáo buổi sáng của hôm nay (`bao-cao-yyyy-MM-dd.html`) xuất hiện trong thư mục `Bao-cao-email`, đảo báo; bấm vào là mở trên trình duyệt. |
| Nhạc (`media`) | Thu gọn chỉ hiện sóng nhạc cho kín đáo. Mở ra mới thấy tên bài, ca sĩ, ảnh bìa, nút trước/phát/tiếp. Không báo khi đổi bài. Dùng được với Spotify, YouTube trên Edge/Chrome, VLC... |
| Pomodoro (`pomodoro`) | 25 phút tập trung, 5 phút nghỉ, sau 4 vòng nghỉ 15 phút. Có âm báo khi hết giờ. Dòng "việc" dưới đồng hồ: bấm để chọn việc từ Trợ lý ngày; mỗi vòng xong được tính cho việc đó. |
| Nhắc Sync (`sync`) | Khi Revit đang mở, cứ 30 phút chưa Sync with Central thì đảo báo và chuyển đỏ. Tự nhận biết lần sync bằng cách **chỉ đọc** file journal của Revit; không mở file .rvt, không cần add-in, không tác động gì tới Revit. |
| Uống nước (`water`) | Nhắc mỗi 60 phút trong giờ làm. Bấm "Đã uống" để điểm danh; thống kê hôm nay, 7 ngày, chuỗi ngày đạt mục tiêu. Dữ liệu ở `water.csv`. |
| Vitamin (`vitamin`) | Nhắc uống vitamin mỗi sáng từ 08:00 (`VitaminTime`, để trống = tắt) cho tới khi bấm "Đã uống", 15 phút bung tin một lần. Xem 7 ngày gần nhất và chuỗi ngày liên tiếp. Dữ liệu ở `vitamin.csv`. |
| Việc (`tasks`) | Theo dõi đầu việc theo danh sách (WH-Tool, Staircase Model...) và nhóm (ST-A2, ST-A3...). Ô vuông = đã làm, ngôi sao = quan trọng, nhãn "chờ" = đang đợi người khác. Bấm vào chữ để sửa; rê chuột vào dòng để chuyển nhóm hoặc xóa. Lọc Chưa làm / Quan trọng / Tất cả. Nút "Thêm vào" đổi nhóm, tạo nhóm mới hoặc danh sách mới. Tab này mở cao hơn (420×320). Thu gọn chỉ hiện số việc. Dữ liệu ở `tasks.json`. |
| Ghi chú (`notes`) | Ghi chú nhanh (tự lưu) và danh sách việc cần làm. Bấm vào ô chữ để gõ, Esc để đóng. |
| Khay file (`files`) | Kéo file từ Explorer vào đảo để giữ tạm, kéo ra để thả vào email/Teams/thư mục. Khay chỉ nhớ đường dẫn, không chép hay di chuyển file. Kèm trạng thái OneDrive: đang chạy hay tắt, và file xung đột. |
| Clipboard (`clipboard`) | 20 đoạn chữ copy gần nhất, bấm để chép lại. Chỉ giữ trong bộ nhớ, không ghi ra đĩa. |
| Pin và âm lượng (`system`) | Mức pin, thời gian còn lại, thanh kéo âm lượng, bật/tắt tiếng. |
| Nút nhanh (`quick`) | Chụp màn hình, máy tính, thư mục Tải về, Notepad, Task Manager, Cài đặt, khóa máy. Thêm/sửa được. |

Không dùng tab nào thì thêm Id của nó vào `HiddenModules` trong cấu hình.

Bật sẵn: Tổng quan, Trợ lý ngày, Nhạc, Pomodoro, Nhắc Sync, Uống nước, Vitamin, Ghi chú. Các tab Báo cáo email, Việc, Khay file, Clipboard, Pin và âm lượng, Nút nhanh được ẩn (một lần, khi mở bản 0.6). Vitamin bị ẩn ở bản 0.6 và 0.7, được bật lại một lần khi mở bản 0.8. Muốn hiện lại tab nào thì xóa Id của nó khỏi `HiddenModules` rồi khởi động lại.

Cách đảo hoạt động:

- **Dạng viên thuốc** như Dynamic Island của iPhone.
- **Kéo để dời chỗ**: nhấn giữ đảo rồi kéo tới bất cứ đâu, kể cả đặt lên taskbar. Đảo ở nửa dưới màn hình thì bảng mở rộng bung lên trên. Vị trí được nhớ cho lần sau; muốn về chỗ cũ thì chọn *Đưa đảo về giữa màn hình* ở khay hệ thống.
- **Cập nhật**: mở bản mới là bản cũ tự tắt; đảo báo "Đã cập nhật lên bản …".
- **Khởi động cùng Windows**: bật sẵn từ lần chạy đầu. Mỗi lần mở bản mới, Windows được trỏ sang đúng file `.exe` đó, nên lần đăng nhập sau không mở nhầm bản cũ (kể cả khi đã xóa file bản cũ). Tắt ở menu khay, hoặc ở Task Manager → Startup apps; menu khay luôn hiện đúng trạng thái, và bật lại từ menu khay là chạy được ngay cả khi đã tắt ở Task Manager.
- **Thu gọn**: hiện giờ và ngày. Khi đang phát nhạc hoặc đang chạy Pomodoro, đảo dài ra và hiện hoạt động đó (Pomodoro được ưu tiên).
- **Mở rộng**: rê chuột vào đảo (hoặc bấm). Bảng mở rộng gọn cỡ một cụm nút trên ribbon Revit. Rời chuột ra thì tự thu lại.
- **Báo tin**: đảo bung ra vài giây khi đổi bài, đổi âm lượng bằng phím, cắm/rút sạc, pin dưới 20% và 10%, hết giờ Pomodoro.
- Đảo không lấy focus khi bấm (đang gõ trong Revit vẫn giữ nguyên), không hiện trong Alt+Tab, và tự ẩn khi có ứng dụng toàn màn hình (trình chiếu PowerPoint, xem video).
- Biểu tượng ở khay hệ thống: ẩn/hiện đảo, đưa đảo về giữa, mở file cấu hình, khởi động lại, khởi động cùng Windows, thoát.

## Chạy thử

Cách nhanh nhất: vào tab **Actions** → lần build mới nhất → mục **Artifacts**, tải `DynamicIsland-<phiên bản>-win-x64` rồi chạy file `.exe` bên trong. File đã kèm .NET nên không cần cài gì thêm. Phiên bản đang chạy hiện ở dòng đầu menu khay hệ thống.

Phát hành bản mới: tăng `<Version>` trong `src/DynamicIsland/DynamicIsland.csproj`. Nếu tạo tag cùng số (vd. `v0.3.0`, qua trang Releases của GitHub), workflow tự gắn file `.exe` vào trang Release đó.

Tự build (cần [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) hoặc Visual Studio 2022):

```powershell
dotnet run --project src/DynamicIsland
```

Đóng gói một file `.exe`:

```powershell
dotnet publish src/DynamicIsland -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o publish
```

Yêu cầu Windows 10 bản 1809 trở lên (Windows 11 cũng chạy được).

## Cấu hình

File `%AppData%\DynamicIsland\settings.json` được tạo ở lần chạy đầu. Mở nhanh qua khay hệ thống → *Mở file cấu hình*, sửa xong chọn *Khởi động lại*.

```jsonc
{
  "City": "Hà Nội",                 // đổi tên thành phố là tự tra lại tọa độ
  "PomodoroWorkMinutes": 25,
  "PomodoroShortBreakMinutes": 5,
  "PomodoroLongBreakMinutes": 15,
  "PomodoroRoundsBeforeLongBreak": 4,
  "HiddenModules": ["report", "tasks", "files", "clipboard", "system", "quick"],
  "EmailReportFolder": "%USERPROFILE%\\Bao-cao-email",
  "SyncReminderMinutes": 30,         // 0 = tắt nhắc Sync
  "WaterReminderMinutes": 60,        // 0 = tắt nhắc uống nước
  "WaterGoalPerDay": 8,
  "WorkStart": "08:00",
  "WorkEnd": "17:30",
  "DayStart": "08:45",               // Trợ lý ngày: báo việc cần tiếp tục
  "DayEnd": "18:30",                 // Trợ lý ngày: nhắc tổng kết
  "DayWeekdaysOnly": true,           // chỉ thứ 2 tới thứ 6
  "DailyReportFolder": "%USERPROFILE%\\Documents\\Tong-ket-ngay",
  "HideWhenFullscreen": true,
  "QuickActions": [
    { "Name": "Dự án", "Glyph": "\uE8B7", "Target": "D:\\Projects" },
    { "Name": "Revit", "Glyph": "\uE7F4", "Target": "C:\\Program Files\\Autodesk\\Revit 2024\\Revit.exe" },
    { "Name": "Tải về", "Glyph": "\uE896", "Target": "explorer.exe", "Arguments": "shell:Downloads" }
  ]
}
```

`Target` có thể là chương trình, thư mục, trang web hoặc URI như `ms-settings:`. `Glyph` là ký tự của font [Segoe MDL2 Assets](https://learn.microsoft.com/windows/apps/design/style/segoe-ui-symbol-font).

Lỗi (nếu có) được ghi vào `%AppData%\DynamicIsland\log.txt`.

## Cấu trúc mã

```
src/DynamicIsland/
  App.xaml(.cs)          khởi động, chỉ cho chạy một bản, bắt lỗi chung
  Core/                  giao diện module, cấu hình, log
  Shell/                 cửa sổ đảo, hiệu ứng co giãn, khay hệ thống, phát hiện toàn màn hình
  Modules/
    Overview/            đồng hồ + thời tiết
    Day/                 trợ lý ngày: việc to/việc con, kế hoạch sáng, tổng kết tối, dự báo, cửa sổ riêng
    Media/               điều khiển nhạc
    Pomodoro/
    SystemStatus/        pin + âm lượng
    QuickActions/        nút nhanh
    SyncReminder/        nhắc Sync with Central (đọc journal Revit)
    Water/               nhắc uống nước + thống kê
    EmailReport/         báo cáo email buổi sáng
    Files/               khay file + OneDrive
    Clipboard/           lịch sử clipboard
    Notes/               ghi chú + việc cần làm
```

Mỗi tiện ích là một module độc lập. Hướng dẫn thêm module mới ở [docs/them-module.md](docs/them-module.md).

## Lộ trình

- **0.1**: thanh co giãn, đồng hồ/thời tiết, nhạc, pin/âm lượng, Pomodoro, nút nhanh.
- **0.2**: báo cáo email buổi sáng (phần Outlook/Teams đã bỏ theo yêu cầu).
- **0.3**: khay file, OneDrive, lịch sử clipboard, ghi chú, việc cần làm.
- Thêm: nhắc Sync with Central, nhắc uống nước.
- **0.6**: Trợ lý ngày (báo đầu ngày, tổng kết cuối ngày); chỉ bật sẵn 7 tab hay dùng.
- **0.7**: Trợ lý ngày theo đúng quy trình: việc to/việc con, mục tiêu buổi sáng, hạn chót và dự báo, việc phát sinh tính giờ, Pomodoro gắn việc, lý do chưa đạt, cửa sổ riêng.
- **0.8**: bật lại nhắc uống vitamin; cửa sổ Trợ lý ngày kiểu iOS (thanh tiêu đề tối, nút "+" thêm việc, ô có chữ gợi ý, chọn hạn chót bằng lịch và chữ).
- **0.9**: "việc to" đổi tên thành Task; kéo ≡ để sắp xếp Task và việc con; ngày hoàn thành tự ghi, sửa được, hiện ở Tổng kết tối và file CSV.
