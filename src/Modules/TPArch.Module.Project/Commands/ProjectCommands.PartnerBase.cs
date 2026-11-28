using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;
using TPArch.Module.Project.ViewModels;
using TPArch.Module.Project.Views;
using TPArch.UI.State;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Triển khai phòng trên NỀN ĐỐI TÁC (spec <c>docs/specs/project/partner-base.md</c>, người dùng chốt 27/11): bấm vào phòng trên mặt bằng CAD không có dữ liệu BIM → (lần
    /// đầu) chỉ layer tường / cột / cửa → tool dò vùng kín qua nét rời + ô cửa, xem trước nét tạm cam → Enter nhận / G bấm góc → (lần đầu) bảng chiều cao → phòng biên cố
    /// định + bộ triển khai cờ <see cref="RoomDeploy.PartnerBase"/>. Không sửa / khóa nét đối tác.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        private const string DeployKeywordPartner = "Partner";
        private const string DeployKeywordOpening = "Opening";
        private const string KeywordAccept = "Accept";
        private const string KeywordCorners = "Corners";
        private const string HeightsCeilingKey = "deploy.partner.ceiling";
        private const string HeightsFinishKey = "deploy.partner.finish";

        /// <summary>Bấm trong phòng mà không có tường tool kín quanh: dò trên nét đối tác. null = Esc / không dùng được (+ lý do trong <paramref name="warnings"/>).</summary>
        private static DeployTarget? FromPartner(Editor ed, Database db, ProjectService service, ProjectModel project, ProjectSettings settings, Vector2 point,
            RoomDeployPresetSet presets, RoomDeployPreset? preset, List<string> warnings)
        {
            PartnerBaseSettings partner = db.Run(tr => PartnerBaseStore.Read(tr, db));
            if (!partner.HasLayers && !AskPartnerLayers(ed, db, partner))
            {
                return null;
            }

            PartnerOutline outline = db.Run(tr => PartnerBaseReader.Scan(tr, db, partner).Outline);
            List<Vector2>? found = PartnerRooms.FindRoom(outline, point);
            if (found is null)
            {
                ed.WriteMessage("\nTP-Arch: không thấy vùng kín quanh điểm này trên nét đối tác — bấm các góc phòng.");
            }

            List<Vector2>? boundary = ConfirmBoundary(ed, found);
            if (boundary is null)
            {
                return null;
            }

            List<string> errors = RoomGeometry.Validate(boundary, true, boundary.Select(_ => 0.0).ToList(), PartnerRooms.MinEdge); // gờ cột / má tường 50 mm của nét đối tác là hình thật
            if (errors.Count > 0)
            {
                warnings.Add("Vùng phòng chưa dùng được: " + string.Join(" ", errors));
                return null;
            }

            if (!AskOpeningTypes(ed, db, partner, boundary))
            {
                return null; // Esc khi hỏi mẫu cửa
            }

            if (!partner.HeightsSet && !AskPartnerHeights(db, service, project, partner))
            {
                return null;
            }

            string number = db.Run(tr => new ViewRenderer(tr, db, settings, project).NextRoomNumber());
            Vector2 label = RegionFinder.Contains(boundary, point) ? point : RoomGeometry.LabelPoint(boundary);
            Room room = DraftRoom(boundary, label, number, RoomDeployPresetRules.NewRoomName(preset), project);
            room.FixedBoundary = true; // biên theo nét đối tác — ⟳ không tìm lại theo tường tool
            room.CeilingHeight = partner.CeilingHeight;
            room.FloorFinishThickness = partner.FloorFinish;
            var target = new DeployTarget { IsDraft = true, Room = room, Deploy = NewDeploy(room.Id) };
            target.Deploy.PartnerBase = true;
            target.Points.AddRange(boundary);
            target.Bulges.AddRange(boundary.Select(_ => 0.0));
            return target;
        }

        /// <summary>
        /// Có nên dò trên nét đối tác: bản vẽ đã chỉ layer đối tác, hoặc tầng đang vẽ chưa có tường tool nào (file đối tác mới mở).
        /// </summary>
        private static bool PartnerApplies(Database db, ProjectModel project, ProjectSettings settings) =>
            db.Run(tr => PartnerBaseStore.Read(tr, db).HasLayers || !new ViewRenderer(tr, db, settings, project).AnyToolWalls(project.CurrentLevel?.Id));

        /// <summary>Phòng có sẵn (biên cố định, không có tường tool sát biên) trên bản vẽ đã chỉ layer đối tác → bộ nền đối tác.</summary>
        private static bool IsPartnerRoom(Database db, ProjectModel project, ProjectSettings settings, Room room) =>
            room.FixedBoundary && db.Run(tr => PartnerBaseStore.Read(tr, db).HasLayers && !new ViewRenderer(tr, db, settings, project).HasWallsAround(room));

        /// <summary>
        /// Chỉ layer đối tác (câu 3 — một lần, nhớ theo bản vẽ): bấm nét tường (bắt buộc, nhiều layer: bấm tiếp), nét cột, cửa đi / cửa sổ; Enter = xong từng loại. Bấm được
        /// nét nằm trong block. false = Esc / không chỉ tường.
        /// </summary>
        private static bool AskPartnerLayers(Editor ed, Database db, PartnerBaseSettings partner)
        {
            partner.WallLayers.Clear();
            partner.ColumnLayers.Clear();
            partner.OpeningLayers.Clear();
            ed.WriteMessage("\nTP-Arch: nền đối tác — chỉ layer một lần cho bản vẽ này (gõ N lúc bấm phòng để chỉ lại).");
            using (var lit = new TransientPreview()) // nét của layer vừa chỉ sáng lên (người dùng 27/11: biết đã bắt đúng nét)
            {
                if (!PickLayers(ed, db, "\nBấm một nét tường của đối tác (Enter = xong): ", partner.WallLayers, false, lit, WallLit) || partner.WallLayers.Count == 0)
                {
                    return false;
                }

                if (!PickLayers(ed, db, "\nBấm một nét cột (Enter = không có / xong): ", partner.ColumnLayers, false, lit, ColumnLit)
                    || !PickLayers(ed, db, "\nBấm một cửa đi hoặc cửa sổ (Enter = xong): ", partner.OpeningLayers, true, lit, OpeningLit, partner.WallLayers))
                {
                    return false;
                }
            }

            db.Run(tr => PartnerBaseStore.Write(tr, db, partner));
            ed.WriteMessage($"\nTP-Arch: tường {string.Join(", ", partner.WallLayers)}"
                + (partner.ColumnLayers.Count > 0 ? $" · cột {string.Join(", ", partner.ColumnLayers)}" : string.Empty)
                + (partner.OpeningLayers.Count > 0 ? $" · cửa {string.Join(", ", partner.OpeningLayers)}" : " · chưa chỉ cửa (ô cửa không tự khép)") + ".");
            return true;
        }

        /// <summary>Bấm lặp tới Enter; mỗi lần thêm layer hiệu dụng. <paramref name="block"/>: lấy layer của BLOCK chứa nét (cửa). false = Esc.</summary>
        private static bool PickLayers(Editor ed, Database db, string message, List<string> layers, bool block, TransientPreview lit, short color,
            List<string>? notThese = null)
        {
            while (true)
            {
                var options = new PromptNestedEntityOptions(message) { AllowNone = true };
                PromptNestedEntityResult picked = ed.GetNestedEntity(options);
                if (picked.Status == PromptStatus.None)
                {
                    return true;
                }

                if (picked.Status != PromptStatus.OK)
                {
                    return false;
                }

                string layer = db.Run(tr =>
                {
                    List<ObjectId> containers = picked.GetContainers().ToList(); // bản chèn trong cùng trước
                    if (block && containers.Count > 0)
                    {
                        var reference = (Entity)tr.GetObject(containers[0], OpenMode.ForRead);
                        return PartnerBaseReader.EffectiveLayer(tr, reference, containers.Skip(1));
                    }

                    return PartnerBaseReader.EffectiveLayer(tr, (Entity)tr.GetObject(picked.ObjectId, OpenMode.ForRead), containers);
                });
                if (notThese != null && PartnerBaseSettings.Contains(notThese, layer))
                {
                    // Cả mặt bằng đối tác là một block: layer bản chèn ngoài cùng = layer tường → không dùng làm layer cửa (cả mặt bằng thành một ô cửa).
                    ed.WriteMessage($"\nTP-Arch: layer {layer} là layer tường — bấm vào nét của block cửa.");
                    continue;
                }

                if (!PartnerBaseSettings.Contains(layers, layer))
                {
                    layers.Add(layer);
                    int count = LightLayer(db, lit, layer, block, color);
                    ed.WriteMessage($"\nTP-Arch: layer {layer} — {count} " + (block ? "ô cửa" : "nét") + " sáng lên.");
                    continue;
                }

                ed.WriteMessage($"\nTP-Arch: layer {layer} (đã chọn).");
            }
        }

        private const string KeywordDoor = "Door";
        private const string KeywordWindow = "Window";
        private const string KeywordSkip = "Skip";

        /// <summary>
        /// Đợt 2 (câu 4): ô cửa trên biên phòng thuộc mẫu block CHƯA hỏi → mỗi mẫu hỏi MỘT lần (ô cửa của mẫu đó sáng lên): cửa đi / cửa sổ / không phải cửa, cao, bậu
        /// (số sẵn theo loại, Enter = nhận) → nhớ theo bản vẽ. false = Esc.
        /// </summary>
        private static bool AskOpeningTypes(Editor ed, Database db, PartnerBaseSettings partner, IReadOnlyList<Vector2> boundary)
        {
            PartnerOutline outline = db.Run(tr => PartnerBaseReader.Scan(tr, db, partner).Outline);
            List<Segment2> faces = outline.Walls.Concat(outline.Columns.SelectMany(c => Polyline2.Segments(c, true))).ToList();
            List<TPArch.Core.Walls.Wall> walls = PartnerRooms.Walls("hoi", boundary, faces, partner.FallbackThickness, string.Empty);
            var unknown = new List<PartnerOpening>();
            PartnerRooms.PlaceOpenings(walls, outline, partner.OpeningTypes, unknown);
            if (unknown.Count == 0)
            {
                return true;
            }

            foreach (IGrouping<string, PartnerOpening> pattern in unknown.GroupBy(o => o.Block, StringComparer.OrdinalIgnoreCase))
            {
                using (var lit = new TransientPreview())
                {
                    foreach (PartnerOpening opening in pattern)
                    {
                        AddLit(db, lit, Polyline2.Segments(opening.Corners, true), OpeningLit, dashed: false);
                    }

                    string guess = PartnerOpeningType.Guess(pattern.Key, pattern.First().Layer);
                    var ask = new PromptKeywordOptions($"\nMẫu cửa \"{pattern.Key}\" ({pattern.Count()} ô sáng lên)") { AllowNone = true, AppendKeywordsToMessage = true };
                    ask.Keywords.Add(KeywordDoor, "D", "Cửa đi (D)");
                    ask.Keywords.Add(KeywordWindow, "S", "Cửa sổ (S)");
                    ask.Keywords.Add(KeywordSkip, "K", "Không phải cửa (K)");
                    ask.Keywords.Default = guess == PartnerOpeningType.Window ? KeywordWindow : KeywordDoor;
                    PromptResult answer = ed.GetKeywords(ask);
                    if (answer.Status != PromptStatus.OK && answer.Status != PromptStatus.None)
                    {
                        return false;
                    }

                    string word = answer.Status == PromptStatus.None ? ask.Keywords.Default : answer.StringResult;
                    string kind = word == KeywordWindow ? PartnerOpeningType.Window : word == KeywordSkip ? PartnerOpeningType.Skip : PartnerOpeningType.Door;
                    var type = new PartnerOpeningType { Block = pattern.Key, Kind = kind };
                    if (kind != PartnerOpeningType.Skip)
                    {
                        (double height, double sill) = PartnerOpeningType.Defaults(kind);
                        double? h = AskMm(ed, "\nCao ô cửa (mm)", height, zero: false);
                        double? s = h is null ? null : AskMm(ed, "\nBậu (mm)", sill, zero: true);
                        if (h is null || s is null)
                        {
                            return false;
                        }

                        type.Height = h.Value;
                        type.Sill = s.Value;
                        type.Code = PartnerOpeningType.NextCode(partner, kind);
                    }

                    partner.OpeningTypes.Add(type);
                    ed.WriteMessage(kind == PartnerOpeningType.Skip
                        ? $"\nTP-Arch: mẫu \"{pattern.Key}\" — không phải cửa."
                        : $"\nTP-Arch: mẫu \"{pattern.Key}\" = {type.Code} ({(type.IsWindow ? "cửa sổ" : "cửa đi")} cao {type.Height:0}, bậu {type.Sill:0}).");
                }
            }

            db.Run(tr => PartnerBaseStore.Write(tr, db, partner));
            return true;
        }

        /// <summary>Hỏi một số mm (Enter = số sẵn). null = Esc.</summary>
        private static double? AskMm(Editor ed, string message, double value, bool zero)
        {
            var ask = new PromptDoubleOptions(message) { AllowNone = true, AllowNegative = false, AllowZero = zero, DefaultValue = value, UseDefaultValue = true };
            PromptDoubleResult result = ed.GetDouble(ask);
            return result.Status == PromptStatus.OK ? result.Value : result.Status == PromptStatus.None ? value : (double?)null;
        }

        private const short WallLit = 2;    // vàng (nét tường file đối tác hay để xanh lơ)
        private const short ColumnLit = 6;  // tím sáng
        private const short OpeningLit = 3; // xanh lá

        /// <summary>Làm sáng mọi nét của layer vừa chỉ (tường / cột: nét; cửa: khung ô cửa) — quét như lúc dò phòng. Trả số nét / ô.</summary>
        private static int LightLayer(Database db, TransientPreview lit, string layer, bool block, short color)
        {
            var probe = new PartnerBaseSettings();
            (block ? probe.OpeningLayers : probe.WallLayers).Add(layer);
            PartnerOutline outline = db.Run(tr => PartnerBaseReader.Scan(tr, db, probe).Outline);
            if (block)
            {
                foreach (PartnerOpening opening in outline.Openings)
                {
                    AddLit(db, lit, Polyline2.Segments(opening.Corners, true), color, dashed: false);
                }

                return outline.Openings.Count;
            }

            AddLit(db, lit, outline.Walls, color, dashed: false);
            return outline.Walls.Count;
        }

        /// <summary>Nét tạm SÁNG: dày theo cỡ điểm ảnh màn hình, nét liền hoặc nét đứt (tự chia — không theo linetype của layer hiện hành).</summary>
        private static void AddLit(Database db, TransientPreview preview, IEnumerable<Segment2> segments, short color, bool dashed)
        {
            double pixel = PixelSize();
            ObjectId continuous = db.ContinuousLinetype;
            foreach (Segment2 segment in segments)
            {
                IEnumerable<Segment2> pieces = dashed
                    ? Dashes.Split(new[] { segment.Start, segment.End }, false, pixel * 14, pixel * 7)
                    : new[] { segment };
                foreach (Segment2 piece in pieces)
                {
                    var line = new Polyline();
                    line.AddVertexAt(0, new Point2d(piece.Start.X, piece.Start.Y), 0, 0, 0);
                    line.AddVertexAt(1, new Point2d(piece.End.X, piece.End.Y), 0, 0, 0);
                    line.SetDatabaseDefaults(db);
                    line.LinetypeId = continuous;
                    line.ConstantWidth = pixel * 2;
                    preview.Add(line, color);
                }
            }
        }

        /// <summary>Cỡ một điểm ảnh (đơn vị bản vẽ) của khung nhìn hiện hành.</summary>
        private static double PixelSize()
        {
            try
            {
                double view = Convert.ToDouble(AcApp.GetSystemVariable("VIEWSIZE"), System.Globalization.CultureInfo.InvariantCulture);
                var screen = (Point2d)AcApp.GetSystemVariable("SCREENSIZE");
                return view / Math.Max(1, screen.Y);
            }
            catch (System.Exception)
            {
                return 10;
            }
        }

        /// <summary>
        /// Xem trước vùng dò được (nét tạm cam): Enter = nhận, G = bấm góc; không dò được → bấm góc ngay. null = Esc.
        /// </summary>
        private static List<Vector2>? ConfirmBoundary(Editor ed, List<Vector2>? found)
        {
            if (found != null)
            {
                using (var preview = new TransientPreview())
                {
                    AddLit(ed.Document.Database, preview, Polyline2.Segments(found, true), TransientPreview.TentativeColor, dashed: true); // nét đứt sáng (người dùng 27/11)
                    var ask = new PromptKeywordOptions("\nVùng phòng (Enter = nhận)") { AllowNone = true, AppendKeywordsToMessage = true };
                    ask.Keywords.Add(KeywordAccept, "N", "Nhận (N)");
                    ask.Keywords.Add(KeywordCorners, "G", "Bấm góc (G)");
                    ask.Keywords.Default = KeywordAccept;
                    PromptResult answer = ed.GetKeywords(ask);
                    if (answer.Status == PromptStatus.None || (answer.Status == PromptStatus.OK && answer.StringResult == KeywordAccept))
                    {
                        return found;
                    }

                    if (answer.Status != PromptStatus.OK)
                    {
                        return null;
                    }
                }
            }

            return PickCorners(ed);
        }

        /// <summary>Bấm các góc phòng (mặt trong tường), Enter = xong (≥ 3 góc); nét tạm cam theo từng góc. null = Esc / chưa đủ góc.</summary>
        private static List<Vector2>? PickCorners(Editor ed)
        {
            Matrix3d ucs = ed.CurrentUserCoordinateSystem;
            var corners = new List<Vector2>();
            Point3d last = Point3d.Origin;
            using (var preview = new TransientPreview())
            {
                while (true)
                {
                    string message = corners.Count == 0 ? "\nGóc phòng thứ nhất: " : corners.Count < 3 ? "\nGóc tiếp: " : "\nGóc tiếp (Enter = xong): ";
                    var options = new PromptPointOptions(message) { AllowNone = corners.Count >= 3 };
                    if (corners.Count > 0)
                    {
                        options.UseBasePoint = true;
                        options.BasePoint = last;
                        options.UseDashedLine = true;
                    }

                    PromptPointResult picked = ed.GetPoint(options);
                    if (picked.Status == PromptStatus.None && corners.Count >= 3)
                    {
                        return corners;
                    }

                    if (picked.Status != PromptStatus.OK)
                    {
                        return null;
                    }

                    last = picked.Value;
                    Point3d world = picked.Value.TransformBy(ucs);
                    corners.Add(new Vector2(world.X, world.Y));
                    preview.Clear();
                    if (corners.Count >= 2)
                    {
                        AddLit(ed.Document.Database, preview, Polyline2.Segments(corners, corners.Count >= 3), TransientPreview.TentativeColor, dashed: true);
                    }
                }
            }
        }

        /// <summary>Bảng chiều cao (câu 5, một lần cho cả file): ghi cos sàn + cao tầng vào khung công trình, cao trần / lớp sàn vào thiết lập nền. false = Hủy.</summary>
        private static bool AskPartnerHeights(Database db, ProjectService service, ProjectModel project, PartnerBaseSettings partner)
        {
            (double floor, double storey) = PartnerHeights.Current(project);
            // Bản vẽ chưa có số → lần gõ trước trên máy này (quy tắc 22).
            var model = new PartnerHeightsViewModel(floor, storey, ToolState.GetNumber(HeightsCeilingKey, partner.CeilingHeight),
                ToolState.GetNumber(HeightsFinishKey, partner.FloorFinish));
            var dialog = new PartnerHeightsDialog(model);
            if (AcApp.ShowModalWindow(dialog) != true || dialog.Result is null)
            {
                return false;
            }

            PartnerHeightsResult result = dialog.Result;
            string error = PartnerHeights.Apply(project, result.Floor, result.Storey);
            if (error.Length > 0)
            {
                AcApp.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\nTP-Arch: " + error);
                return false;
            }

            ToolState.SetNumber(HeightsCeilingKey, result.Ceiling);
            ToolState.SetNumber(HeightsFinishKey, result.FloorFinish);
            partner.CeilingHeight = result.Ceiling;
            partner.FloorFinish = result.FloorFinish;
            partner.HeightsSet = true;
            db.Run(tr =>
            {
                ProjectService.Write(tr, db, project);
                PartnerBaseStore.Write(tr, db, partner);
            });
            service.RaiseChanged();
            return true;
        }
    }
}
