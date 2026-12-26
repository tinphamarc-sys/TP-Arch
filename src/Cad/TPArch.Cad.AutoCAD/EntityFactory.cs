using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Geometry;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Tạo entity AutoCAD từ hình học của Core (danh sách điểm mm, WCS, Z = 0).
    /// Entity trả về CHƯA được thêm vào bản vẽ — người gọi append vào BlockTableRecord rồi AddNewlyCreatedDBObject.
    /// </summary>
    public static class EntityFactory
    {
        public static Polyline CreatePolyline(IReadOnlyList<Vector2> points, bool closed)
        {
            var polyline = new Polyline(points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                polyline.AddVertexAt(i, points[i].ToPoint2d(), 0, 0, 0);
            }

            polyline.Closed = closed;
            return polyline;
        }

        /// <summary>
        /// Polyline từ đường đã chia dây cung (G5b): các dây cung cùng một đường tròn gộp lại thành MỘT đoạn cung (bulge — <see cref="ArcFit.Compress"/>),
        /// nét đứt chạy liền qua đỉnh (Plinegen) khi có cung. Đường chỉ có đoạn thẳng → y như <see cref="CreatePolyline"/>.
        /// </summary>
        public static Polyline CreateArcPolyline(IReadOnlyList<Vector2> points, bool closed) => CreatePolyline(ArcFit.Compress(points, closed), closed);

        /// <summary>Polyline đúng các đỉnh + cung này; có cung → nét đứt chạy liền qua đỉnh (Plinegen).</summary>
        public static Polyline CreatePolyline(IReadOnlyList<BulgePoint> vertices, bool closed)
        {
            var polyline = new Polyline(vertices.Count);
            for (int i = 0; i < vertices.Count; i++)
            {
                polyline.AddVertexAt(i, vertices[i].Point.ToPoint2d(), vertices[i].Bulge, 0, 0);
            }

            polyline.Closed = closed;
            polyline.Plinegen = vertices.Any(v => v.Bulge != 0); // có cung: nét đứt liền qua đỉnh; chỉ đoạn thẳng: như cũ
            return polyline;
        }

        /// <summary>
        /// Một đoạn thẳng / cung / đường tròn thành MỘT polyline (người dùng 27/11: nét trục là pline) — <see cref="CurveBulges.Of"/>; <paramref name="map"/> = dời / xoay
        /// (không lật) điểm sang toạ độ đích (bulge giữ nguyên). Nét đứt chạy liền qua đỉnh (Plinegen).
        /// </summary>
        public static Polyline CreateCurvePolyline(Curve2 curve, Func<Vector2, Vector2>? map = null)
        {
            List<BulgePoint> vertices = CurveBulges.Of(curve, out bool closed);
            var polyline = new Polyline(vertices.Count);
            for (int i = 0; i < vertices.Count; i++)
            {
                Vector2 at = map is null ? vertices[i].Point : map(vertices[i].Point);
                polyline.AddVertexAt(i, at.ToPoint2d(), vertices[i].Bulge, 0, 0);
            }

            polyline.Closed = closed;
            polyline.Plinegen = true;
            return polyline;
        }

        public static Line CreateLine(Segment2 segment) =>
            new Line(segment.Start.ToPoint3d(), segment.End.ToPoint3d());

        /// <summary>
        /// Chữ của tool (DBText / MText / thuộc tính) đang lấy kiểu chữ HIỆN HÀNH mà kiểu đó không hiện được tiếng Việt Unicode (font VNI / .Vn / TCVN3, SHX chỉ có chữ Latin —
        /// vd. file đối tác, thử 27/11: "MẶT CẮT" ra "M?T C?T") → đổi sang kiểu chữ đọc được (<see cref="SymbolTables.ReadableTextStyle"/>). Kiểu chữ đặt riêng thì giữ.
        /// </summary>
        public static void ReadableText(Transaction tr, Database? db, Entity entity)
        {
            if (db is null || !(entity is DBText || entity is MText))
            {
                return; // AttributeDefinition là DBText
            }

            ObjectId style = entity is MText mtext ? mtext.TextStyleId : ((DBText)entity).TextStyleId;
            if (!style.IsNull && style != db.Textstyle)
            {
                return;
            }

            ObjectId readable = SymbolTables.ReadableTextStyle(tr, db);
            if (readable.IsNull || readable == style)
            {
                return;
            }

            if (entity is MText m)
            {
                m.TextStyleId = readable;
            }
            else
            {
                ((DBText)entity).TextStyleId = readable;
            }
        }

        /// <summary>Thêm entity vào một BlockTableRecord bất kỳ (không chỉ không gian hiện tại).</summary>
        public static ObjectId AppendTo(this Transaction tr, BlockTableRecord owner, Entity entity)
        {
            ReadableText(tr, owner.Database, entity);
            ObjectId id = owner.AppendEntity(entity);
            tr.AddNewlyCreatedDBObject(entity, true);
            LayerLinetypeScales.ApplyNew(tr, entity); // độ giãn nét theo layer ⚙ Tiêu chuẩn (17/12) — sau khi vào bản vẽ (AppendEntity không đặt lại)
            return id;
        }

        /// <summary>
        /// Thêm hatch KHÔNG liên kết (associative = false) vào <paramref name="owner"/>, biên là các vòng điểm.
        /// Thứ tự gọi theo đúng yêu cầu của AutoCAD: append → PatternScale → SetHatchPattern → AppendLoop → EvaluateHatch.
        /// <paramref name="arcTolerance"/>: sai số gộp dây cung thành cung (mm của toạ độ vòng) — hình nhỏ (ký hiệu vẽ theo mm GIẤY, R vài mm) phải truyền số nhỏ, nếu
        /// không cả tâm cũng "nằm trên cung" và vòng bị gộp thành cung sai (25/11: ô tô của ký hiệu cos tròn thành đốm tràn ra ngoài vòng).
        /// </summary>
        /// <param name="origin">Điểm mà nét của mẫu đi qua; null = gốc toạ độ. Mảng hẹp hơn khoảng nét mà không có nét nào đi qua thì AutoCAD tô thành mảng đặc (25/12, ty treo trần).</param>
        public static Hatch AppendHatch(
            this Transaction tr,
            BlockTableRecord owner,
            IReadOnlyList<IReadOnlyList<Vector2>> loops,
            string pattern,
            double scale,
            ObjectId layerId,
            double angle = 0,
            double arcTolerance = ArcFit.DefaultTolerance,
            Vector2? origin = null)
        {
            var hatch = new Hatch();
            hatch.SetDatabaseDefaults(owner.Database);
            hatch.LayerId = layerId;
            owner.AppendEntity(hatch);
            tr.AddNewlyCreatedDBObject(hatch, true);
            hatch.SetByLayer();

            try
            {
                FillHatch(hatch, loops, pattern, scale, angle, arcTolerance, origin);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // Mẫu hatch không có / biên lỗi: xóa hatch dở dang để không để lại đối tượng rỗng, rồi báo người gọi.
                hatch.Erase();
                throw;
            }

            return hatch;
        }

        /// <summary>
        /// Hatch LIÊN KẾT với một polyline kín đã nằm trong bản vẽ: người dùng kéo grip / STRETCH / SCALE polyline thì AutoCAD tự vẽ lại hatch. Mẫu / biên lỗi → xóa hatch dở, ném lỗi.
        /// </summary>
        public static Hatch AppendLinkedHatch(this Transaction tr, BlockTableRecord owner, ObjectId boundary, string pattern, double scale, ObjectId layerId, double angle = 0)
        {
            var hatch = new Hatch();
            hatch.SetDatabaseDefaults(owner.Database);
            hatch.LayerId = layerId;
            owner.AppendEntity(hatch);
            tr.AddNewlyCreatedDBObject(hatch, true);
            hatch.SetByLayer();
            try
            {
                SetPattern(hatch, pattern, scale, angle);
                hatch.Associative = true;
                hatch.AppendLoop(HatchLoopTypes.External, new ObjectIdCollection { boundary });
                hatch.EvaluateHatch(true);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                hatch.Erase();
                throw;
            }

            return hatch;
        }

        /// <summary>
        /// Đặt mẫu / mật độ / góc của hatch (thứ tự AutoCAD đòi: tỉ lệ → mẫu → góc → gán lại mẫu). Biên và liên kết giữ nguyên; gọi <c>EvaluateHatch</c> sau đó.
        /// <paramref name="existing"/> = hatch đang có trên bản vẽ (có thể đang mang góc khác 0 → đặt lại góc kể cả khi góc mới bằng 0).
        /// </summary>
        public static void SetPattern(Hatch hatch, string pattern, double scale, double angle, bool existing = false)
        {
            hatch.PatternScale = scale > 0 ? scale : 1;
            HatchPatternType patternType = HatchPatternCatalog.TypeOf(pattern);
            hatch.SetHatchPattern(patternType, pattern); // mẫu người dùng (file riêng) = CustomDefined
            if (existing || Math.Abs(angle) > TPArch.Core.Geometry.Tolerance.Unit)
            {
                // Góc (radian) CHỈ đặt SAU khi hatch đã có mẫu — đặt trước → eInvalidInput (25/11: mọi hatch mặt cắt mất), rồi gán lại mẫu để AutoCAD dựng nét theo góc.
                hatch.PatternAngle = angle;
                hatch.SetHatchPattern(patternType, pattern);
            }
        }

        /// <summary>Cho nét của mẫu đi qua điểm này; gọi <c>EvaluateHatch</c> sau đó. Mẫu riêng của người dùng không còn file → nét giữ như đang có.</summary>
        public static void SetOrigin(Hatch hatch, Vector2 at)
        {
            hatch.Origin = at.ToPoint2d();
            try
            {
                hatch.SetHatchPattern(hatch.PatternType, hatch.PatternName); // AutoCAD chỉ dựng nét theo gốc mới khi mẫu được gán lại
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // Không dựng lại được mẫu: giữ nét cũ.
            }
        }

        /// <summary>Đổi đường biên của một hatch KHÔNG liên kết đang có (một vòng, đoạn thẳng) — mẫu, màu, layer giữ nguyên; gọi <c>EvaluateHatch</c> sau đó.</summary>
        public static void SetLoop(Hatch hatch, IReadOnlyList<Vector2> loop)
        {
            while (hatch.NumberOfLoops > 0)
            {
                hatch.RemoveLoopAt(hatch.NumberOfLoops - 1);
            }

            var vertices = new Point2dCollection();
            var bulges = new DoubleCollection();
            foreach (Vector2 p in loop.Concat(new[] { loop[0] })) // khép vòng: điểm cuối = điểm đầu
            {
                vertices.Add(p.ToPoint2d());
                bulges.Add(0);
            }

            hatch.AppendLoop(HatchLoopTypes.External | HatchLoopTypes.Polyline, vertices, bulges);
        }

        /// <summary>Đổi cả bộ đường biên của một hatch đang có sang các vòng này (có cung), KHÔNG liên kết với nét nào — mẫu, màu, layer giữ nguyên; gọi <c>EvaluateHatch</c> sau đó.</summary>
        public static void SetLoops(Hatch hatch, IEnumerable<IReadOnlyList<BulgePoint>> loops)
        {
            hatch.RemoveAssociatedObjectIds();
            while (hatch.NumberOfLoops > 0)
            {
                hatch.RemoveLoopAt(hatch.NumberOfLoops - 1);
            }

            hatch.Associative = false;
            bool outer = true;
            foreach (IReadOnlyList<BulgePoint> loop in loops)
            {
                var vertices = new Point2dCollection();
                var bulges = new DoubleCollection();
                foreach (BulgePoint p in loop.Concat(new[] { loop[0] })) // khép vòng: điểm cuối = điểm đầu
                {
                    vertices.Add(p.Point.ToPoint2d());
                    bulges.Add(p.Bulge);
                }

                hatch.AppendLoop((outer ? HatchLoopTypes.External : HatchLoopTypes.Default) | HatchLoopTypes.Polyline, vertices, bulges);
                outer = false;
            }
        }

        /// <summary>
        /// Đặt màu / linetype / lineweight theo layer (ByLayer) — mọi nét TP-Arch vẽ đều theo layer.
        /// Gọi SAU khi entity đã nằm trong bản vẽ (đặt linetype theo tên cần database).
        /// </summary>
        public static void SetByLayer(this Entity entity)
        {
            entity.ColorIndex = 256;
            entity.Linetype = "ByLayer";
            entity.LineWeight = LineWeight.ByLayer;
        }

        /// <summary>Nét trong định nghĩa block (đặt trên layer 0): theo màu / linetype / lineweight của bản chèn → người dùng đổi trên bản chèn là thấy ngay (AGENTS mục 37).</summary>
        public static void SetByBlock(this Entity entity)
        {
            entity.ColorIndex = 0;
            entity.Linetype = "ByBlock";
            entity.LineWeight = LineWeight.ByBlock;
        }

        private static void FillHatch(Hatch hatch, IReadOnlyList<IReadOnlyList<Vector2>> loops, string pattern, double scale, double angle, double arcTolerance, Vector2? origin)
        {
            SetPattern(hatch, pattern, scale, angle);
            if (origin is Vector2 at)
            {
                SetOrigin(hatch, at);
            }

            hatch.Associative = false;

            for (int i = 0; i < loops.Count; i++)
            {
                // Biên đi theo tường cong (G5b): dây cung gộp lại thành cung thật.
                List<BulgePoint> loop = ArcFit.Compress(loops[i], true, arcTolerance);
                var vertices = new Point2dCollection();
                var bulges = new DoubleCollection();
                foreach (BulgePoint p in loop)
                {
                    vertices.Add(p.Point.ToPoint2d());
                    bulges.Add(p.Bulge);
                }

                // Khép vòng: điểm cuối = điểm đầu.
                vertices.Add(loop[0].Point.ToPoint2d());
                bulges.Add(0);

                HatchLoopTypes type = i == 0 ? HatchLoopTypes.External | HatchLoopTypes.Polyline : HatchLoopTypes.Polyline;
                hatch.AppendLoop(type, vertices, bulges);
            }

            hatch.EvaluateHatch(true);
        }
    }
}
