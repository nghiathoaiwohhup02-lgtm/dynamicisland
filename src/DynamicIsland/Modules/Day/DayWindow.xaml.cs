using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Documents;
using System.Windows.Media;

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

    // ---------- Kéo tay nắm ≡ để sắp xếp Task / việc con ----------

    private const string DragFormat = "DynamicIsland.DayItem";
    private Point _pressAt;
    private FrameworkElement? _pressed;
    private InsertLine? _line;

    private DayModule? Module => DataContext as DayModule;

    private void HandleMouseDown(object sender, MouseButtonEventArgs e)
    {
        _pressed = sender as FrameworkElement;
        _pressAt = e.GetPosition(this);
        _pressed?.CaptureMouse();
        e.Handled = true; // không để ô tên bên cạnh nhận focus
    }

    private void HandleMouseUp(object sender, MouseButtonEventArgs e)
    {
        _pressed?.ReleaseMouseCapture();
        _pressed = null;
    }

    private void HandleMouseMove(object sender, MouseEventArgs e)
    {
        if (_pressed is null || !ReferenceEquals(sender, _pressed) || e.LeftButton != MouseButtonState.Pressed) return;
        var moved = e.GetPosition(this) - _pressAt;
        if (Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance && Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance) return;

        var handle = _pressed;
        _pressed = null;
        handle.ReleaseMouseCapture();
        if (handle.DataContext is not (DayProject or DayTask)) return;
        try { DragDrop.DoDragDrop(handle, new DataObject(DragFormat, handle.DataContext), DragDropEffects.Move); }
        finally { ClearLine(); }
    }

    private void WindowPreviewDragOver(object sender, DragEventArgs e)
    {
        e.Handled = true; // tự xử lý cả khi chuột ở trên ô chữ (TextBox tự nhận kéo thả chữ)
        if (FindTarget(e) is not { } target)
        {
            e.Effects = DragDropEffects.None;
            ClearLine();
            return;
        }
        e.Effects = DragDropEffects.Move;
        var after = e.GetPosition(target).Y > target.ActualHeight / 2;
        if (_line is null || !ReferenceEquals(_line.AdornedElement, target) || _line.After != after)
        {
            ClearLine();
            if (AdornerLayer.GetAdornerLayer(target) is { } layer)
            {
                _line = new InsertLine(target, after, (Brush)FindResource("AccentBrush"));
                layer.Add(_line);
            }
        }
    }

    private void WindowPreviewDrop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (FindTarget(e) is { } target)
            Module?.Move(e.Data.GetData(DragFormat)!, target.DataContext, e.GetPosition(target).Y > target.ActualHeight / 2);
        ClearLine();
    }

    private void WindowDragLeave(object sender, DragEventArgs e)
    {
        // Ra khỏi cửa sổ thì bỏ vạch báo chỗ thả.
        var p = e.GetPosition(this);
        if (p.X < 0 || p.Y < 0 || p.X >= ActualWidth || p.Y >= ActualHeight) ClearLine();
    }

    /// <summary>Thẻ Task ("Card") hoặc dòng việc con ("Row") dưới chuột mà món đang kéo thả vào được.</summary>
    private FrameworkElement? FindTarget(DragEventArgs e)
    {
        if (Module is not { } module || !e.Data.GetDataPresent(DragFormat) || e.Data.GetData(DragFormat) is not { } item) return null;
        for (var node = e.OriginalSource as DependencyObject; node is not null; node = ParentOf(node))
        {
            if (node is FrameworkElement { Name: "Card" or "Row" } fe && fe.DataContext is { } target && module.CanMove(item, target))
                return fe;
        }
        return null;
    }

    private static DependencyObject? ParentOf(DependencyObject node) =>
        node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);

    private void ClearLine()
    {
        if (_line is null) return;
        AdornerLayer.GetAdornerLayer(_line.AdornedElement)?.Remove(_line);
        _line = null;
    }

    /// <summary>Vạch xanh mảnh ở mép trên/dưới chỗ sẽ thả.</summary>
    private sealed class InsertLine(UIElement target, bool after, Brush brush) : Adorner(target)
    {
        public bool After { get; } = after;

        protected override void OnRender(DrawingContext dc)
        {
            var size = AdornedElement.RenderSize;
            var y = After ? size.Height - 1.5 : -1.5;
            dc.DrawRoundedRectangle(brush, null, new Rect(4, y, Math.Max(0, size.Width - 8), 3), 1.5, 1.5);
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
