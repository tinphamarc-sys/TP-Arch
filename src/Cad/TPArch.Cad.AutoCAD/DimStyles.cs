using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Settings;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Kiểu dim mẫu của tool (người dùng chốt 11/11 — kiểu "M-Dim_1.100" của người dùng; spec docs/specs/project/annotations.md "Kiểu dim mẫu"): MỘT kiểu
    /// theo tỷ lệ cho mọi dim tool vẽ. Bản vẽ đã có kiểu cùng tên (template công ty, người dùng tự chỉnh) → dùng nguyên, KHÔNG ghi đè.
    /// </summary>
    public static class DimStyles
    {
        /// <summary>XData đánh dấu kiểu tool tạo khi chưa tạo được block mũi tên (dùng gạch chéo tạm) — lần sau tạo được thì gắn mũi tên mẫu.</summary>
        private const string NoArrowApp = "TPA_DIM_NOARROW";

        /// <summary>Kiểu dim cho tỷ lệ 1:<paramref name="scale"/>; chưa có → tạo theo <paramref name="spec"/> (kiểu chữ, đầu mũi tên tạo kèm nếu thiếu).</summary>
        public static ObjectId Ensure(Transaction tr, Database db, DimStyleSpec spec, double scale)
        {
            string name = spec.NameFor(scale);
            var table = (DimStyleTable)tr.GetObject(db.DimStyleTableId, OpenMode.ForRead);
            if (table.Has(name))
            {
                ObjectId existing = table[name];
                RetryArrow(tr, db, spec, existing);
                return existing;
            }

            ObjectId textStyle = SymbolTables.EnsureTextStyle(tr, db, spec.TextStyle, spec.Font, spec.TextWidth);
            ObjectId arrow = string.IsNullOrWhiteSpace(spec.Arrow) ? ObjectId.Null : ArrowBlocks.Get(tr, db, spec.Arrow);
            var style = new DimStyleTableRecord
            {
                Name = name,
                Dimscale = scale > 0 ? scale : 100,
                Dimtxt = spec.TextHeight,
                Dimasz = spec.ArrowSize,
                Dimdle = spec.DimLineExtend,
                Dimdli = spec.BaselineSpacing,
                Dimexo = spec.ExtensionOffset,
                Dimexe = spec.ExtensionExtend,
                DimfxlenOn = spec.FixedExtension > 0,
                Dimfxlen = spec.FixedExtension > 0 ? spec.FixedExtension : 1,
                Dimgap = spec.TextGap,
                Dimcen = spec.CenterMark,
                Dimtad = 1,
                Dimjust = 0,
                Dimtih = false,
                Dimtoh = false,
                Dimtix = true,
                Dimtofl = true,
                Dimsoxd = false,
                Dimatfit = 3,
                Dimtmove = 2,
                Dimdec = 0,
                Dimlunit = 2,
                Dimzin = 12,
                Dimdsep = '.',
                Dimaunit = 0,
                Dimadec = 0,
                Dimazin = 3,
                Dimtxsty = textStyle,
                Dimclrd = Aci(spec.LineColor),
                Dimclre = Aci(spec.ExtensionColor),
                Dimclrt = Aci(spec.TextColor),
            };
            if (arrow.IsNull)
            {
                style.Dimtsz = spec.ArrowSize; // không tạo được block mũi tên (bản vẽ không đang mở…) → gạch chéo cùng cỡ, đánh dấu để lần sau thử lại
                if (!string.IsNullOrWhiteSpace(spec.Arrow))
                {
                    SymbolTables.EnsureRegApp(tr, db, NoArrowApp);
                    using var mark = new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, NoArrowApp));
                    style.XData = mark;
                }
            }
            else
            {
                style.Dimtsz = 0;
                style.Dimsah = false;
                style.Dimblk = arrow;
            }

            table.UpgradeOpen();
            ObjectId id = table.Add(style);
            tr.AddNewlyCreatedDBObject(style, true);
            return id;
        }

        /// <summary>Cao chữ dim thật (mm bản vẽ) của kiểu <paramref name="styleId"/> = DIMTXT × DIMSCALE; không đọc được → <paramref name="fallback"/>.</summary>
        public static double TextHeight(Transaction tr, ObjectId styleId, double fallback)
        {
            if (styleId.IsNull || !(tr.GetObject(styleId, OpenMode.ForRead) is DimStyleTableRecord style))
            {
                return fallback;
            }

            double height = style.Dimtxt * (style.Dimscale > 0 ? style.Dimscale : 1);
            return height > 0 ? height : fallback;
        }

        /// <summary>Kiểu tool tạo lúc chưa có block mũi tên (có dấu <see cref="NoArrowApp"/>): tạo được rồi → gắn mũi tên mẫu, bỏ gạch chéo tạm + dấu.</summary>
        private static void RetryArrow(Transaction tr, Database db, DimStyleSpec spec, ObjectId styleId)
        {
            var style = (DimStyleTableRecord)tr.GetObject(styleId, OpenMode.ForRead);
            using ResultBuffer? mark = style.GetXDataForApplication(NoArrowApp);
            if (mark is null || string.IsNullOrWhiteSpace(spec.Arrow))
            {
                return;
            }

            ObjectId arrow = ArrowBlocks.Get(tr, db, spec.Arrow);
            if (arrow.IsNull)
            {
                return;
            }

            style.UpgradeOpen();
            style.Dimtsz = 0;
            style.Dimsah = false;
            style.Dimblk = arrow;
            using var clear = new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, NoArrowApp)); // chỉ tên app = xóa XData của app
            style.XData = clear;
        }

        /// <summary>
        /// Xóa kiểu dim cũ của tool (TPA_DIM_…, TPA_TK_DIM_…) không còn dim nào dùng — gọi SAU khi đã vẽ lại dim (⟳, Dim tự động). Kiểu hiện hành / còn dùng → giữ.
        /// </summary>
        public static int PurgeLegacy(Transaction tr, Database db)
        {
            var table = (DimStyleTable)tr.GetObject(db.DimStyleTableId, OpenMode.ForRead);
            var candidates = new ObjectIdCollection();
            foreach (ObjectId id in table)
            {
                if (id != db.Dimstyle && tr.GetObject(id, OpenMode.ForRead) is DimStyleTableRecord record && DimStyleSpec.IsLegacyToolStyle(record.Name))
                {
                    candidates.Add(id);
                }
            }

            if (candidates.Count == 0)
            {
                return 0;
            }

            db.Purge(candidates); // còn lại = không ai tham chiếu
            foreach (ObjectId id in candidates)
            {
                tr.GetObject(id, OpenMode.ForWrite).Erase();
            }

            return candidates.Count;
        }

        private static Color Aci(short index) =>
            index == 256 ? Color.FromColorIndex(ColorMethod.ByLayer, 256)
            : index == 0 ? Color.FromColorIndex(ColorMethod.ByBlock, 0)
            : Color.FromColorIndex(ColorMethod.ByAci, index);
    }
}
