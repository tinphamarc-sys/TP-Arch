using System.Collections.Generic;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Settings;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Kiểu dim mẫu của tool (người dùng chốt 11/11 — kiểu "M-Dim_1.100" của người dùng; spec docs/specs/project/annotations.md "Kiểu dim mẫu"): MỘT kiểu
    /// theo tỷ lệ cho mọi dim tool vẽ. Vẽ dim: bản vẽ đã có kiểu cùng tên → dùng nguyên (<see cref="Ensure"/>). Áp chuẩn ⚙ (mục KIỂU DIM, 19/12): ghi đè kiểu trùng tên
    /// (<see cref="Write"/>, spec docs/specs/settings/dim-style.md).
    /// </summary>
    public static class DimStyles
    {
        /// <summary>XData đánh dấu kiểu tool tạo khi chưa tạo được block mũi tên (dùng gạch chéo tạm) — lần sau tạo được thì gắn mũi tên mẫu.</summary>
        private const string NoArrowApp = "TPA_DIM_NOARROW";

        /// <summary>Kiểu dim cho tỷ lệ 1:<paramref name="scale"/>; chưa có → tạo theo <paramref name="spec"/> (kiểu chữ, đầu mũi tên tạo kèm nếu thiếu). Đã có → dùng nguyên.</summary>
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

            return Create(tr, db, table, spec, scale, name);
        }

        /// <summary>
        /// Áp chuẩn (mục KIỂU DIM, người dùng chốt 19/12): tạo kiểu 1:<paramref name="scale"/>, hoặc GHI ĐÈ kiểu cùng tên đã có trên bản vẽ theo <paramref name="spec"/>.
        /// <paramref name="changed"/> = true khi kiểu đã có và vừa bị ghi đè (dim dùng kiểu cần tính lại).
        /// </summary>
        public static ObjectId Write(Transaction tr, Database db, DimStyleSpec spec, double scale, out bool changed)
        {
            string name = spec.NameFor(scale);
            var table = (DimStyleTable)tr.GetObject(db.DimStyleTableId, OpenMode.ForRead);
            if (!table.Has(name))
            {
                changed = false;
                return Create(tr, db, table, spec, scale, name);
            }

            ObjectId id = table[name];
            var style = (DimStyleTableRecord)tr.GetObject(id, OpenMode.ForWrite);
            Fill(tr, db, style, spec, scale);
            changed = true;
            return id;
        }

        /// <summary>Đặt kiểu <paramref name="styleId"/> làm kiểu dim hiện hành (DIMSTYLE + biến DIM* của bản vẽ theo kiểu).</summary>
        public static void MakeCurrent(Transaction tr, Database db, ObjectId styleId)
        {
            if (styleId.IsNull || !(tr.GetObject(styleId, OpenMode.ForRead) is DimStyleTableRecord style))
            {
                return;
            }

            db.Dimstyle = styleId;
            db.SetDimstyleData(style);
        }

        /// <summary>Thông số thật của một dim (gồm thiết lập riêng trên dim) — hút làm mẫu.</summary>
        public static DimReading Read(Transaction tr, Dimension dim)
        {
            var reading = new DimReading
            {
                DimScale = dim.Dimscale,
                TextHeight = dim.Dimtxt,
                ArrowSize = dim.Dimasz,
                TickSize = dim.Dimtsz,
                FixedExtensionOn = dim.DimfxlenOn,
                FixedExtension = dim.Dimfxlen,
                BaselineSpacing = dim.Dimdli,
                Decimals = dim.Dimdec,
                LineColor = Index(dim.Dimclrd),
                ExtensionColor = Index(dim.Dimclre),
                TextColor = Index(dim.Dimclrt),
                TextAbove = dim.Dimtad != 0,
                TextGap = dim.Dimgap,
                DimLineExtend = dim.Dimdle,
                ExtensionExtend = dim.Dimexe,
                ExtensionOffset = dim.Dimexo,
                Rounding = dim.Dimrnd,
            };
            if (!dim.DimensionStyle.IsNull && tr.GetObject(dim.DimensionStyle, OpenMode.ForRead) is DimStyleTableRecord style)
            {
                reading.StyleName = style.Name;
            }

            ObjectId arrow = dim.Dimsah ? dim.Dimblk2 : dim.Dimblk;
            if (!arrow.IsNull && tr.GetObject(arrow, OpenMode.ForRead) is BlockTableRecord block)
            {
                reading.Arrow = block.Name;
            }

            if (!dim.TextStyleId.IsNull && tr.GetObject(dim.TextStyleId, OpenMode.ForRead) is TextStyleTableRecord text)
            {
                reading.TextStyle = text.Name;
                reading.Font = string.IsNullOrWhiteSpace(text.FileName) ? null : System.IO.Path.GetFileName(text.FileName);
                reading.TextWidth = text.XScale;
            }

            return reading;
        }

        /// <summary>
        /// "Áp dim chọn": đặt riêng lên <paramref name="dim"/> (đã mở ghi) đúng các ô <paramref name="fields"/> của <paramref name="spec"/>; <paramref name="factor"/> = số giấy → số
        /// trên dim (<see cref="DimStyleRules.ModelFactor"/>). Kiểu dim không đổi.
        /// </summary>
        public static void ApplyOverrides(Transaction tr, Database db, Dimension dim, DimStyleSpec spec, IReadOnlyCollection<DimField> fields, double factor)
        {
            double k = factor > 0 ? factor : 1;
            foreach (DimField field in fields)
            {
                switch (field)
                {
                    case DimField.TextHeight: dim.Dimtxt = spec.TextHeight * k; break;
                    case DimField.Arrow: SetArrow(tr, db, dim, spec, k); break;
                    case DimField.ArrowSize:
                        dim.Dimasz = spec.ArrowSize * k;
                        if (dim.Dimtsz > 0)
                        {
                            dim.Dimtsz = spec.ArrowSize * k;
                        }

                        break;
                    case DimField.FixedExtension:
                        dim.DimfxlenOn = true;
                        dim.Dimfxlen = (spec.FixedExtension > 0 ? spec.FixedExtension : 7) * k;
                        break;
                    case DimField.BaselineSpacing: dim.Dimdli = spec.BaselineSpacing * k; break;
                    case DimField.Decimals: dim.Dimdec = spec.Decimals; break;
                    case DimField.LineColor:
                        dim.Dimclrd = Aci(spec.LineColor);
                        dim.Dimclre = Aci(spec.ExtensionColor);
                        break;
                    case DimField.TextColor: dim.Dimclrt = Aci(spec.TextColor); break;
                    case DimField.TextAbove: dim.Dimtad = spec.TextAbove ? 1 : 0; break;
                    case DimField.TextGap: dim.Dimgap = spec.TextGap * k; break;
                    case DimField.DimLineExtend: dim.Dimdle = spec.DimLineExtend * k; break;
                    case DimField.ExtensionExtend: dim.Dimexe = spec.ExtensionExtend * k; break;
                    case DimField.ExtensionOffset: dim.Dimexo = spec.ExtensionOffset * k; break;
                    case DimField.Rounding: dim.Dimrnd = spec.Rounding; break;
                    case DimField.TextStyle: dim.TextStyleId = SymbolTables.EnsureTextStyle(tr, db, spec.TextStyle, spec.Font, spec.TextWidth); break;
                }
            }
        }

        private static ObjectId Create(Transaction tr, Database db, DimStyleTable table, DimStyleSpec spec, double scale, string name)
        {
            var style = new DimStyleTableRecord { Name = name };
            Fill(tr, db, style, spec, scale);
            table.UpgradeOpen();
            ObjectId id = table.Add(style);
            tr.AddNewlyCreatedDBObject(style, true);
            return id;
        }

        /// <summary>Mọi biến DIM* của kiểu theo <paramref name="spec"/> (số giấy, DIMSCALE = tỷ lệ). Gióng cố định luôn bật (người dùng chốt 19/12).</summary>
        private static void Fill(Transaction tr, Database db, DimStyleTableRecord style, DimStyleSpec spec, double scale)
        {
            style.Dimscale = scale > 0 ? scale : 100;
            style.Dimtxt = spec.TextHeight;
            style.Dimasz = spec.ArrowSize;
            style.Dimdle = spec.DimLineExtend;
            style.Dimdli = spec.BaselineSpacing;
            style.Dimexo = spec.ExtensionOffset;
            style.Dimexe = spec.ExtensionExtend;
            style.DimfxlenOn = true;
            style.Dimfxlen = spec.FixedExtension > 0 ? spec.FixedExtension : 7;
            style.Dimgap = spec.TextGap;
            style.Dimcen = spec.CenterMark;
            style.Dimtad = spec.TextAbove ? 1 : 0;
            style.Dimjust = 0;
            style.Dimtih = false;
            style.Dimtoh = false;
            style.Dimtix = true;
            style.Dimtofl = true;
            style.Dimsoxd = false;
            style.Dimatfit = 3;
            style.Dimtmove = 2;
            style.Dimdec = spec.Decimals < 0 ? 0 : spec.Decimals;
            style.Dimrnd = spec.Rounding > 0 ? spec.Rounding : 0;
            style.Dimlunit = 2;
            style.Dimzin = 12;
            style.Dimdsep = '.';
            style.Dimaunit = 0;
            style.Dimadec = 0;
            style.Dimazin = 3;
            style.Dimtxsty = SymbolTables.EnsureTextStyle(tr, db, spec.TextStyle, spec.Font, spec.TextWidth);
            style.Dimclrd = Aci(spec.LineColor);
            style.Dimclre = Aci(spec.ExtensionColor);
            style.Dimclrt = Aci(spec.TextColor);

            style.Dimsah = false;
            if (string.IsNullOrWhiteSpace(spec.Arrow))
            {
                style.Dimtsz = 0;
                style.Dimblk = ObjectId.Null; // mũi tên đặc mặc định
                ClearMark(style);
                return;
            }

            ObjectId arrow = ArrowBlocks.Get(tr, db, spec.Arrow);
            if (arrow.IsNull)
            {
                style.Dimtsz = spec.ArrowSize; // không tạo được block mũi tên (bản vẽ không đang mở…) → gạch chéo cùng cỡ, đánh dấu để lần sau thử lại
                SymbolTables.EnsureRegApp(tr, db, NoArrowApp);
                using var mark = new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, NoArrowApp), new TypedValue((int)DxfCode.ExtendedDataInteger16, 1));
                style.XData = mark;
            }
            else
            {
                style.Dimtsz = 0;
                style.Dimblk = arrow;
                ClearMark(style);
            }
        }

        private static void SetArrow(Transaction tr, Database db, Dimension dim, DimStyleSpec spec, double k)
        {
            dim.Dimsah = false;
            if (string.IsNullOrWhiteSpace(spec.Arrow))
            {
                dim.Dimtsz = 0;
                dim.Dimblk = ObjectId.Null;
                return;
            }

            ObjectId arrow = ArrowBlocks.Get(tr, db, spec.Arrow);
            if (arrow.IsNull)
            {
                dim.Dimtsz = spec.ArrowSize * k;
                return;
            }

            dim.Dimtsz = 0;
            dim.Dimblk = arrow;
        }

        private static void ClearMark(DimStyleTableRecord style)
        {
            if (style.ObjectId.IsNull)
            {
                return;
            }

            using ResultBuffer? mark = style.GetXDataForApplication(NoArrowApp);
            if (mark is null)
            {
                return;
            }

            using var clear = new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, NoArrowApp));
            style.XData = clear;
        }

        private static short Index(Color color) =>
            color is null || color.IsByLayer ? (short)256 : color.IsByBlock ? (short)0 : color.ColorIndex;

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
