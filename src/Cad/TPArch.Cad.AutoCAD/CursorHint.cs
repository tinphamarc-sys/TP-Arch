using System;
using System.Globalization;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Dòng hướng dẫn chạy theo con trỏ trong lúc một lời nhắc đang chờ (người dùng 30/11: "lúc chọn hướng đưa phần hướng dẫn thông báo lên ngay con trỏ chuột dễ nhìn") —
    /// không phụ thuộc Dynamic Input (F12) của AutoCAD. Hình tạm màu cam (<see cref="TransientPreview.TentativeColor"/>), cao chữ theo khung nhìn; nhẹ: một chữ, vẽ lại khi con
    /// trỏ dời. <c>using (CursorHint.Show(ed, "…")) { ed.GetPoint(…); }</c>.
    /// </summary>
    public sealed class CursorHint : IDisposable
    {
        private readonly Editor _editor;
        private readonly TransientPreview _preview = new TransientPreview();
        private readonly ObjectId _style;
        private string _text;

        private CursorHint(Editor editor, string text)
        {
            _editor = editor;
            _text = text ?? string.Empty;
            try
            {
                // Kiểu chữ hiện được tiếng Việt (ảnh 30/11: kiểu chữ SHX của file đối tác → "?ng, Enter xong"). Gọi trong lệnh — tạo kiểu TPA_Arial nếu cần.
                Database db = editor.Document.Database;
                _style = db.Run(tr => SymbolTables.ReadableTextStyle(tr, db));
            }
            catch (System.Exception)
            {
                _style = ObjectId.Null;
            }

            _editor.PointMonitor += OnPointMonitor;
        }

        public static CursorHint Show(Editor editor, string text) => new CursorHint(editor ?? throw new ArgumentNullException(nameof(editor)), text);

        /// <summary>Đổi chữ (bước tiếp theo của cùng lệnh).</summary>
        public void Set(string text) => _text = text ?? string.Empty;

        public void Dispose()
        {
            _editor.PointMonitor -= OnPointMonitor;
            _preview.Dispose();
        }

        private void OnPointMonitor(object sender, PointMonitorEventArgs e)
        {
            try
            {
                _preview.Clear();
                if (_text.Length == 0)
                {
                    return;
                }

                double size = Convert.ToDouble(AcApp.GetSystemVariable("VIEWSIZE"), CultureInfo.InvariantCulture); // cao khung nhìn (đơn vị bản vẽ)
                double height = size / 55;
                Point3d at = e.Context.RawPoint;
                // PHÍA TRÊN con trỏ: ô nhắc Dynamic Input của AutoCAD nằm dưới phải con trỏ — cùng chỗ thì bị che (ảnh 30/11).
                var text = new DBText
                {
                    TextString = _text,
                    Height = height,
                    Position = new Point3d(at.X + (height * 1.2), at.Y + (height * 1.2), at.Z),
                };
                if (!_style.IsNull)
                {
                    text.TextStyleId = _style;
                }
                _preview.Add(text, TransientPreview.TentativeColor);
            }
            catch (System.Exception)
            {
                // Không vẽ được chữ nhắc: bỏ qua, lệnh vẫn chạy.
            }
        }
    }
}
