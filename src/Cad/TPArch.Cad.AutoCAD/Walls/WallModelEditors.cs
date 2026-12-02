using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Walls;

namespace TPArch.Cad.AutoCAD.Walls
{
    /// <summary>
    /// Sửa dữ liệu tường / cửa của MỘT bản vẽ rồi vẽ lại đúng tường đổi (module Tường đăng ký) — module Công trình dùng khi ghi sửa cửa từ file tổng vào file xref
    /// (spec xref-normalize). Gọi khi bản vẽ đó đã khóa và đang là bản vẽ hiện hành; một giao dịch.
    /// </summary>
    public static class WallModelEditors
    {
        private static Func<Database, Func<Wall, bool>, ICollection<string>, int>? _editor;

        public static void Register(Func<Database, Func<Wall, bool>, ICollection<string>, int> editor) => _editor = editor;

        /// <summary>Sửa từng tường bằng <paramref name="change"/> (true = đổi → vẽ lại). Trả số tường vẽ lại; -1 = module Tường chưa nạp.</summary>
        public static int Apply(Database db, Func<Wall, bool> change, ICollection<string> warnings) => _editor?.Invoke(db, change, warnings) ?? -1;
    }
}
