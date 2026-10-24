# Excel đang mở (Soi sang Excel / Bám theo Excel) — dùng ở P3

- **Xuất file Excel**: không cần Excel đang chạy (thư viện chọn ở P3, cần ADR).
- **Soi / Bám**: điều khiển Excel đang mở qua COM late-binding (`dynamic`), không tham chiếu Interop assembly.

## Lấy Excel đang chạy

`Marshal.GetActiveObject("Excel.Application")` chỉ có trên .NET Framework. Trên .NET 8 (AutoCAD 2025+) phải tự gọi
`GetActiveObject` của oleaut32:

```csharp
internal static class ComActiveObject
{
#if NET8_0_OR_GREATER
    [DllImport("oleaut32.dll", PreserveSig = false)]
    private static extern void GetActiveObject(ref Guid rclsid, IntPtr reserved, [MarshalAs(UnmanagedType.IUnknown)] out object ppunk);

    [DllImport("ole32.dll")]
    private static extern int CLSIDFromProgID([MarshalAs(UnmanagedType.LPWStr)] string progId, out Guid clsid);

    public static object? Get(string progId)
    {
        if (CLSIDFromProgID(progId, out Guid clsid) != 0) return null;
        try { GetActiveObject(ref clsid, IntPtr.Zero, out object obj); return obj; }
        catch (COMException) { return null; }   // không có Excel đang chạy
    }
#else
    public static object? Get(string progId)
    {
        try { return Marshal.GetActiveObject(progId); }
        catch (COMException) { return null; }
    }
#endif
}
```

## Quy tắc

- Mọi đối tượng COM lấy ra (Application, Workbook, Worksheet, Range) phải `Marshal.ReleaseComObject` trong `finally`.
- Không giữ đối tượng COM qua nhiều lệnh; mỗi lần soi / bám thì lấy lại.
- Sự kiện từ Excel đến trên luồng khác → không đụng AutoCAD trực tiếp; chuyển về luồng AutoCAD rồi mới zoom
  (thiết kế cụ thể trong spec P3).
