using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;

namespace DynamicIsland.Modules.Day;

/// <summary>Cửa sổ lớn của Trợ lý ngày: kế hoạch buổi sáng, danh sách việc, tổng kết buổi tối.</summary>
public partial class DayWindow : Window
{
    public DayWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => UseDarkTitleBar();
    }

    // Bảng chọn hạn chót: chọn xong (nút nhanh, bấm ngày trên lịch, Enter ở ô gõ) thì đóng.
    private void ClosePopupAfterChoice(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: Popup popup } && e.OriginalSource is ButtonBase { Command: not null }) popup.IsOpen = false;
    }

    // Lịch của WPF giữ chuột sau khi bấm, làm lần bấm kế tiếp bị mất: thả ra.
    private void CalendarMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (Mouse.Captured is CalendarItem) Mouse.Capture(null);
        if (sender is Calendar { Tag: Popup popup } && e.OriginalSource is FrameworkElement { DataContext: DateTime }) popup.IsOpen = false;
    }

    private void DeadlineTextKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || sender is not TextBox box) return;
        box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        for (DependencyObject? p = box; p is not null; p = LogicalTreeHelper.GetParent(p) ?? System.Windows.Media.VisualTreeHelper.GetParent(p))
        {
            if (p is Popup popup) { popup.IsOpen = false; return; }
        }
    }

    // Thanh tiêu đề tối cùng màu nền (Windows 10 20H1+; Windows 11 nhận cả màu riêng). Bản cũ hơn bỏ qua.
    private void UseDarkTitleBar()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        var on = 1;
        if (DwmSetWindowAttribute(hwnd, DwmUseImmersiveDarkMode, ref on, sizeof(int)) != 0)
            DwmSetWindowAttribute(hwnd, DwmUseImmersiveDarkModeOld, ref on, sizeof(int));
        var caption = 0x001E1C1C; // #1C1C1E dạng COLORREF (0x00BBGGRR)
        DwmSetWindowAttribute(hwnd, DwmCaptionColor, ref caption, sizeof(int));
    }

    private const int DwmUseImmersiveDarkModeOld = 19;
    private const int DwmUseImmersiveDarkMode = 20;
    private const int DwmCaptionColor = 35;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
