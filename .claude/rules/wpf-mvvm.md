---
paths:
  - "**/*.xaml"
  - "**/*.xaml.cs"
  - "**/ViewModels/**/*.cs"
  - "src/UI/**/*"
---

# Quy tắc giao diện WPF (palette)

- MVVM với `TPArch.UI.Mvvm.ObservableObject` / `RelayCommand`. Không thêm thư viện MVVM ngoài (ADR-0004).
- Code-behind (`*.xaml.cs`) chỉ có `InitializeComponent()` và gán `DataContext`. Logic ở ViewModel.
- ViewModel KHÔNG gọi AutoCAD API, KHÔNG mở transaction. Nút làm thay đổi bản vẽ → `ICommandSender.Send("TPA_...")`
  (`host.Commands`, truyền vào constructor ViewModel để test được bằng bản giả).
- Mọi view merge theme: `pack://application:,,,/TPArch.UI;component/Themes/Dark.xaml` và dùng style `Tpa.*`
  (`Tpa.Button`, `Tpa.TextBox`, `Tpa.Card`, `Tpa.Text.Section`...). Không viết màu cứng trong view.
- Chữ trên giao diện: tiếng Việt có dấu, giống nhãn trong palette Shop Tường gốc khi clone.
- Class view / ViewModel dùng cho binding phải `public` (binding WPF tới kiểu internal dễ lỗi im lặng).
- Palette hẹp (~280–320 px): bố cục theo cột. Mỗi nhóm là `<Expander Style="{StaticResource Tpa.Section}" Header="1. ..." b:ExpanderMemory.Key="<module>.<nhóm>">`
  (thu gọn được, nhớ trạng thái); `Tpa.Card` chỉ cho khung không cần thu gọn (vd. hàng nút Lưu).
- Bảng `Tpa.DataGrid` đã bật bấm-1-lần-là-nhập (DataGridBehaviors); `Tpa.TextBox` tự bôi đen khi bấm (TextBoxBehaviors).
