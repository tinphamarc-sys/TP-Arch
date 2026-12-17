using System;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Settings;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>Tạo layer / RegApp nếu chưa có. Gán entity bằng LayerId (nhanh, không phụ thuộc tên).</summary>
    public static class SymbolTables
    {
        /// <summary>Tên ứng dụng đăng ký cho XData của TP-Arch.</summary>
        public const string RegAppName = "TPA";

        public static ObjectId EnsureLayer(Transaction tr, Database db, string name, short colorIndex = 7)
        {
            var layers = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (layers.Has(name))
            {
                return layers[name];
            }

            layers.UpgradeOpen();
            var layer = new LayerTableRecord
            {
                Name = name,
                Color = Color.FromColorIndex(ColorMethod.ByAci, colorIndex),
            };
            ObjectId id = layers.Add(layer);
            tr.AddNewlyCreatedDBObject(layer, true);
            return id;
        }

        /// <summary>
        /// Layer theo định nghĩa trong ⚙ Tiêu chuẩn (bảng layer công ty, 07/11): tạo nếu chưa có với ĐỦ màu (ACI / RGB), kiểu nét, độ dày nét, độ trong suốt.
        /// <paramref name="apply"/> = true (lưu Tiêu chuẩn) → layer đã có được đặt lại màu + các thuộc tính ĐÃ KHAI BÁO (kiểu nét khác rỗng, độ dày khác Default,
        /// trong suốt &gt; 0) — bản vẽ cũ chưa khai báo thì giữ kiểu nét / độ dày người dùng tự đặt (layer đã chỉnh kiểu nét ở tab — <see cref="LayerDefinition.StyleSet"/> — đặt cả giá trị mặc định); false (vẽ) → layer đã có giữ nguyên.
        /// </summary>
        public static ObjectId EnsureLayer(Transaction tr, Database db, LayerDefinition definition, bool apply = false)
        {
            var layers = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            bool existed = layers.Has(definition.Layer);
            ObjectId id = EnsureLayer(tr, db, definition.Layer, definition.Color);
            if (existed && !apply)
            {
                return id;
            }

            // Chỉ mở ghi khi có thuộc tính khác thật (16/12: áp bộ tiêu chuẩn chung tự chạy trên bản vẽ khác — không sinh hàng loạt ObjectModified, mục 33).
            var layer = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
            if (existed && !layer.IsDependent && !string.Equals(layer.Name, definition.Layer, System.StringComparison.Ordinal)
                && string.Equals(layer.Name, definition.Layer, System.StringComparison.OrdinalIgnoreCase))
            {
                Write(layer).Name = definition.Layer; // chỉ khác hoa / thường (vd. A_Illustrator → A_illustrator, người dùng 17/12) → áp chuẩn đổi đúng chữ như bộ chuẩn
            }

            (byte R, byte G, byte B)? rgb = LayerStyles.ParseTrueColor(definition.TrueColor);
            Color color = rgb.HasValue
                ? Color.FromRgb(rgb.Value.R, rgb.Value.G, rgb.Value.B)
                : Color.FromColorIndex(ColorMethod.ByAci, definition.Color);
            if (!SameColor(layer.Color, color))
            {
                Write(layer).Color = color;
            }

            if (LayerStyles.AppliesLinetype(existed, definition))
            {
                ObjectId linetype = Linetype(tr, db, definition.Linetype);
                if (layer.LinetypeObjectId != linetype)
                {
                    Write(layer).LinetypeObjectId = linetype;
                }
            }

            if (LayerStyles.AppliesLineWeight(existed, definition))
            {
                var weight = (LineWeight)LayerStyles.NearestLineWeight(definition.LineWeight);
                if (layer.LineWeight != weight)
                {
                    Write(layer).LineWeight = weight;
                }
            }

            if (LayerStyles.AppliesTransparency(existed, definition))
            {
                var transparency = new Transparency(LayerStyles.Alpha(definition.Transparency));
                if (!layer.Transparency.Equals(transparency))
                {
                    Write(layer).Transparency = transparency;
                }
            }

            double factor = LayerStyles.LinetypeFactor(definition);
            if (Math.Abs(LayerLinetypeScales.Read(tr, id) - factor) > 1e-9)
            {
                LayerLinetypeScales.Write(tr, db, Write(layer), factor); // độ giãn nét của layer (17/12) — nét tool đã vẽ đổi theo ở DrawingSettingsStore.ApplyLayers
            }

            return id;
        }

        private static LayerTableRecord Write(LayerTableRecord layer)
        {
            if (!layer.IsWriteEnabled)
            {
                layer.UpgradeOpen();
            }

            return layer;
        }

        private static bool SameColor(Color a, Color b) =>
            a.ColorMethod == b.ColorMethod
            && (a.ColorMethod == ColorMethod.ByAci ? a.ColorIndex == b.ColorIndex : a.ColorValue.ToArgb() == b.ColorValue.ToArgb());

        /// <summary>Kiểu nét theo tên (nạp từ acadiso.lin / acad.lin theo MEASUREMENT nếu chưa có); rỗng / Continuous / không nạp được → Continuous.</summary>
        public static ObjectId Linetype(Transaction tr, Database db, string? name)
        {
            string? wanted = LayerStyles.LinetypeToLoad(name);
            var table = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead);
            if (wanted != null && !table.Has(wanted))
            {
                try
                {
                    db.LoadLineTypeFile(wanted, db.Measurement == MeasurementValue.Metric ? "acadiso.lin" : "acad.lin");
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // không có trong file .lin của máy → nét liền
                }

                table = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead);
            }

            return wanted != null && table.Has(wanted) ? table[wanted] : db.ContinuousLinetype;
        }

        public static void EnsureRegApp(Transaction tr, Database db, string name = RegAppName)
        {
            var apps = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);
            if (apps.Has(name))
            {
                return;
            }

            apps.UpgradeOpen();
            var app = new RegAppTableRecord { Name = name };
            apps.Add(app);
            tr.AddNewlyCreatedDBObject(app, true);
        }

        /// <summary>
        /// Kiểu chữ hiện hành nếu hiện được tiếng Việt Unicode; không (font VNI / .Vn / TCVN3 mã cũ, SHX chỉ chữ Latin như txt / simplex / romans) → kiểu "Arial" (cùng kiểu chữ
        /// với dim mẫu của tool). File của người dùng dùng font Unicode → không đổi gì.
        /// </summary>
        public static ObjectId ReadableTextStyle(Transaction tr, Database db)
        {
            if (!db.Textstyle.IsNull && tr.GetObject(db.Textstyle, OpenMode.ForRead) is TextStyleTableRecord current && ShowsVietnamese(current))
            {
                return db.Textstyle;
            }

            ObjectId arial = EnsureTextStyle(tr, db);
            if (!arial.IsNull && tr.GetObject(arial, OpenMode.ForRead) is TextStyleTableRecord style && ShowsVietnamese(style))
            {
                return arial;
            }

            return EnsureTextStyle(tr, db, "TPA_Arial"); // file đối tác có kiểu "Arial" gắn font cũ → kiểu riêng của tool
        }

        /// <summary>Font của kiểu chữ hiện được tiếng Việt Unicode (Core <see cref="TextFonts"/>); đọc font lỗi → coi như được (không đổi gì).</summary>
        private static bool ShowsVietnamese(TextStyleTableRecord style)
        {
            try
            {
                return TextFonts.ShowsVietnamese(style.Font.TypeFace, style.FileName);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return true;
            }
        }

        /// <summary>Kiểu chữ (TextStyle): tạo nếu chưa có (mặc định Arial / arial.ttf, hệ số rộng <paramref name="widthFactor"/>); có rồi → dùng nguyên.</summary>
        public static ObjectId EnsureTextStyle(Transaction tr, Database db, string name = "Arial", string fontFileName = "arial.ttf", double widthFactor = 1.0)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return db.Textstyle;
            }

            var styles = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
            if (styles.Has(name))
            {
                return styles[name];
            }

            try
            {
                styles.UpgradeOpen();
                var style = new TextStyleTableRecord
                {
                    Name = name,
                    FileName = fontFileName,
                    XScale = widthFactor > 0 ? widthFactor : 1.0,
                };
                ObjectId id = styles.Add(style);
                tr.AddNewlyCreatedDBObject(style, true);
                return id;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return db.Textstyle;
            }
        }
    }
}
