using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>
    /// Bộ triển khai phòng (TK2, làm lại TK7–TK11 theo review 02/11): mặt bằng sinh từ dữ liệu, mặt cắt diện tường nhiều lớp (sàn / trần / tường cắt / cửa / lanh tô / dầm),
    /// tiêu đề, dim, viền bao, xếp hình, khổ giấy.
    /// </summary>
    public class RoomDeployLayoutTests
    {
        private static Room MakeRoom(params double[] xy)
        {
            var room = new Room { Id = "r1", Number = "P1", Name = "Phòng ngủ", CeilingHeight = 2800, FloorFinishThickness = 50 };
            room.Boundary = new List<RoomVertex>();
            for (int i = 0; i < xy.Length; i += 2)
            {
                room.Boundary.Add(new RoomVertex(xy[i], xy[i + 1]));
            }

            return room;
        }

        private static Wall MakeWall(double x0, double y0, double x1, double y1, double thickness = 200)
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(x0, y0), new WallVertex(x1, y1) };
            wall.Thickness = thickness;
            wall.Justification = WallJustification.Center;
            wall.BaseElevation = 0;
            wall.Height = 3300;
            return wall;
        }

        private static WallOpening Opening(string name, double station, double width, double sill, double height)
        {
            WallOpening opening = WallOpening.CreateNew();
            opening.Name = name;
            opening.Station = station;
            opening.Width = width;
            opening.SillHeight = sill;
            opening.Height = height;
            return opening;
        }

        /// <summary>Phòng 4000 × 3000 (lòng), tường 200 tim lệch 100 ra ngoài; cửa D1 900 ở tường dưới (tâm x = 900), cửa sổ S1 1200 ở tường trên (tâm x = 2000, bậu 900).</summary>
        internal static RoomDeployInput Box(bool withBeam = false)
        {
            Room room = MakeRoom(0, 0, 4000, 0, 4000, 3000, 0, 3000);
            Wall bottom = MakeWall(-100, -100, 4100, -100);
            bottom.Openings.Add(Opening("D1", 1000, 900, 0, 2200));
            Wall top = MakeWall(-100, 3100, 4100, 3100);
            top.Openings.Add(Opening("S1", 2100, 1200, 900, 1400));
            var walls = new List<Wall> { bottom, MakeWall(4100, -100, 4100, 3100), top, MakeWall(-100, 3100, -100, -100) };
            var input = new RoomDeployInput
            {
                Room = room,
                Walls = walls,
                Solids = walls.SelectMany(SectionSolids.FromWall).ToList(),
                Openings = RoomDeployRules.Openings(room, walls),
                UpperLevelElevation = 3300,
                WallMargin = 200,
            };
            if (withBeam)
            {
                var beam = new List<Vector2> { new Vector2(-100, 1400), new Vector2(4100, 1400), new Vector2(4100, 1600), new Vector2(-100, 1600) };
                input.Solids.Add(new SectionSolid(SolidKinds.Beam, beam, 2900, 3300).From(SolidKinds.Beam, "b1"));
            }

            return input;
        }

        /// <summary>Phòng như ảnh thử 26/11: tường trái có cửa sổ (bậu 900, cao 1400), tường phải có LỖ THỦNG (bậu 900, cao 1500), trần 2900, tầng trên 3600.</summary>
        internal static RoomDeployInput ProbeBox()
        {
            Room room = MakeRoom(0, 0, 4000, 0, 4000, 3000, 0, 3000);
            room.CeilingHeight = 2900;
            var walls = new List<Wall> { MakeWall(-100, -100, 4100, -100), MakeWall(4100, -100, 4100, 3100), MakeWall(-100, 3100, 4100, 3100), MakeWall(-100, 3100, -100, -100) };
            foreach (Wall w in walls)
            {
                w.Height = 3600;
            }

            walls[3].Openings.Add(Opening("S1", 1600, 1200, 900, 1400));
            WallOpening hole = Opening("L1", 1400, 800, 900, 1500);
            hole.Symbol = DoorSymbol.Hole;
            walls[1].Openings.Add(hole);
            return new RoomDeployInput
            {
                Room = room,
                Walls = walls,
                Solids = walls.SelectMany(SectionSolids.FromWall).ToList(),
                Openings = RoomDeployRules.Openings(room, walls),
                UpperLevelElevation = 3600,
                WallMargin = 200,
            };
        }

        private static RoomViewDrawing View(RoomDeployDrawing drawing, string key) => drawing.Views.Single(v => v.Kind == RoomViewDrawing.ElevationKind && v.Key == key);

        private static bool Near(double a, double b, double tol = 1) => Math.Abs(a - b) <= tol;

        /// <summary>Nét cửa (layer cửa) của hình: nét rời + từng đoạn của polyline cửa (28/11 — ô / khung / cánh là polyline liền mạch).</summary>
        private static List<(Segment2 Line, DeployStroke Kind)> DoorSegments(RoomViewDrawing view, string? openingId = null) =>
            view.Lines.Where(l => l.Source.Kind == "opening" && l.Role == DeployLayers.Door && (openingId is null || l.Source.Id == openingId)).Select(l => (l.Line, l.Kind))
                .Concat(view.Polylines.Where(p => p.Source.Kind == "opening" && p.Role == DeployLayers.Door && (openingId is null || p.Source.Id == openingId))
                    .SelectMany(p => Polyline2.Segments(p.Points, p.Closed).Select(s => (s, p.Kind))))
                .ToList();

        [Fact]
        public void Rectangle_Room_Gets_Plan_And_Four_Wall_Sections_With_New_Titles()
        {
            RoomDeployDrawing drawing = RoomDeployRules.Build(Box(), new RoomDeploy { AutoScale = false });

            Assert.Equal(5, drawing.Views.Count);
            Assert.Equal(RoomViewDrawing.PlanKind, drawing.Views[0].Kind);
            Assert.Equal(new[] { "A", "B", "C", "D" }, drawing.Views.Skip(1).Select(v => v.Key));
            Assert.Equal("MẶT BẰNG PHÒNG NGỦ P1", drawing.Views[0].Title);
            Assert.Equal("MẶT CẮT A", View(drawing, "A").TitleBlock!.Text);
            Assert.Equal("TL 1:50", View(drawing, "A").TitleBlock!.ScaleText);
            Assert.Empty(drawing.Warnings);
            Assert.Equal(50, drawing.Scale);
        }

        [Fact]
        public void Section_Hatches_Carry_Material_Paper_Spacing()
        {
            RoomDeployInput input = Box();
            Assert.True(RoomRules.FillConstruction(input.Room, new ConstructionSettings()));
            input.Materials.Add(new Core.Settings.MaterialDefinition { Id = ConstructionMaterials.Screed, Name = "Vữa", Hatch = "AR-SAND", HatchSpacing = 1.25 });

            RoomViewDrawing a = View(RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }), "A");

            // Lớp hoàn thiện (vữa, gạch, trần) không hatch (24/11 — ký hiệu vật liệu + bảng ghi chú ở bước sau); bê tông vẫn theo mật độ vật liệu.
            Assert.DoesNotContain(a.Hatches, h => h.MaterialId == ConstructionMaterials.Screed || h.MaterialId == ConstructionMaterials.Plaster);
            Assert.Contains(a.Hatches, h => h.MaterialId == ConstructionMaterials.Concrete && h.PaperSpacing == 2);
        }

        [Fact]
        public void Section_Has_Slab_Floor_Layers_Ceiling_Layers_And_Upper_Slab()
        {
            RoomDeployInput input = Box();
            ConstructionSettings defaults = new ConstructionSettings();
            Assert.True(RoomRules.FillConstruction(input.Room, defaults));

            RoomViewDrawing a = View(RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }), "A");

            // Sàn kết cấu dưới: BTCT 120 từ SSL (−50) xuống.
            Assert.Contains(a.Hatches, h => h.MaterialId == ConstructionMaterials.Concrete && Near(h.Outer.Max(p => p.Y), -50) && Near(h.Outer.Min(p => p.Y), -170));
            // Lớp hoàn thiện: gạch 10 (0 … −10) + vữa 40 (−10 … −50), trong lòng phòng — chỉ nét, không hatch (24/11).
            Assert.Contains(a.Strokes(), l => l.Source.Kind == DeployParts.Floor && Near(l.Line.Start.Y, -10, 1e-6) && Near(l.Line.End.Y, -10, 1e-6));
            Assert.Contains(a.Strokes(), l => l.Source.Kind == DeployParts.Floor && Near(l.Line.Start.Y, -50, 1e-6) && Near(l.Line.End.Y, -50, 1e-6));
            Assert.DoesNotContain(a.Hatches, h => h.MaterialId == ConstructionMaterials.Tile || h.MaterialId == ConstructionMaterials.Screed || h.MaterialId == ConstructionMaterials.Gypsum);
            // Trần thạch cao 9 từ 2800 lên → nét khung xương cách mặt trên tấm 30 → hatch ty treo (ANSI31 xoay 45°) tới đáy sàn trên 3300 − 120.
            Assert.Contains(a.Strokes(), l => l.Source.Kind == DeployParts.Ceiling && Near(l.Line.Start.Y, 2809, 1e-6) && Near(l.Line.End.Y, 2809, 1e-6));
            Assert.Contains(a.Strokes(), l => l.Kind == DeployStroke.Thin && Near(l.Line.Start.Y, 2839, 1e-6) && Near(l.Line.End.Y, 2839, 1e-6));
            DeployHatch hangers = a.Hatches.Single(h => h.MaterialId == RoomDeployRules.HangerHatchId);
            Assert.Equal("ANSI31", hangers.Pattern);
            Assert.Equal(Math.PI / 4, hangers.Angle, 9);
            Assert.Equal(2839, hangers.Outer.Min(p => p.Y), 6);
            Assert.Equal(3180, hangers.Outer.Max(p => p.Y), 6);
            // Sàn kết cấu: nét lên layer sàn (bảng ⚙ Tiêu chuẩn).
            Assert.Contains(a.Strokes(), l => l.Role == DeployLayers.Slab && Near(l.Line.Start.Y, 3300, 1e-6));
            Assert.Contains(a.Hatches, h => h.MaterialId == ConstructionMaterials.Concrete && Near(h.Outer.Max(p => p.Y), 3300) && Near(h.Outer.Min(p => p.Y), 3180));
            Assert.Contains(a.Strokes(), l => l.Kind == DeployStroke.Cut && Near(l.Line.Start.Y, 0, 1e-6) && Near(l.Line.End.Y, 0, 1e-6) && Near(l.Line.Length, 4000));
            // Mỗi cấu kiện một nguồn (spec deploy-components C1b): ty treo thuộc trần; sàn kết cấu chưa có trong mô hình = nguồn sàn của phòng.
            Assert.Equal(DeployParts.Ceiling, hangers.Source.Kind);
            Assert.Contains(a.Hatches, h => h.MaterialId == ConstructionMaterials.Concrete && h.Source.Kind == DeployParts.Slab && h.Source.Id == input.Room.Id);
        }

        [Fact]
        public void Plan_Shows_Editable_Skirting_Polyline_Only_When_Turned_On()
        {
            // Spec "Len / phào tùy chỉnh" câu 2–3: mặc định ẩn; bật ở panel viền → polyline liền trên layer len, cắt ở cửa đi.
            RoomDeployInput input = Box();
            input.Room.SkirtingHeight = 100;
            var deploy = new RoomDeploy { AutoScale = false };
            RoomViewDrawing plan = RoomDeployRules.Build(input, deploy).Views[0];
            Assert.DoesNotContain(plan.Polylines, p => p.Role == DeployLayers.Skirting);

            Assert.True(deploy.SetPartHidden(RoomDeployRules.PlanViewKey, RoomDeployRules.SkirtingLinePart, true)); // có trong danh sách = đang hiện
            Assert.True(deploy.PartShown(RoomDeployRules.PlanViewKey, RoomDeployRules.SkirtingLinePart));
            plan = RoomDeployRules.Build(input, deploy).Views[0];
            List<DeployPolyline> skirting = plan.Polylines.Where(p => p.Role == DeployLayers.Skirting).ToList();
            Assert.NotEmpty(skirting);
            Assert.All(skirting, p => Assert.Equal(DeployParts.WallFinish, p.Source.Kind));
            Assert.DoesNotContain(plan.Polylines, p => p.Role == DeployLayers.Cornice); // phào chưa bật / cao 0

            input.PartnerBase = true; // mặt bằng nền đối tác (block nền XCLIP) cũng có nét len
            Assert.Contains(RoomDeployRules.Build(input, deploy).Views[0].Polylines, p => p.Role == DeployLayers.Skirting);
        }

        [Fact]
        public void Section_Skirting_Follows_Room_Runs()
        {
            // Len chỉ còn một đoạn trên mặt tường thấy (người dùng cắt ngắn trên mặt bằng) → nét len mặt cắt chỉ ở đoạn đó; không đoạn nào → không nét len.
            RoomDeployInput input = Box();
            input.Room.SkirtingHeight = 100;
            List<DeployLine> Skirting(RoomViewDrawing v) => v.Lines.Where(l => l.Role == DeployLayers.Skirting).ToList();
            RoomViewDrawing a = View(RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }), "A");
            double full = Skirting(a).Sum(l => l.Line.Length);
            Assert.True(full > 0);

            input.Room.SkirtingRuns = new List<RoomRun>();
            a = View(RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }), "A");
            Assert.Empty(Skirting(a));
        }

        [Fact]
        public void Ceiling_Plan_Shows_Ceiling_Lines_And_Heights_By_Default_Other_Plans_Hidden()
        {
            // Spec "Trần nâng cao" câu 5: mặt bằng trần luôn hiện polyline giật cấp / khe + chữ cao trần; mặt bằng phòng mặc định ẩn, bật bằng mắt "Nét trần".
            RoomDeployInput input = Box();
            input.Room.CeilingZones = new List<CeilingZone> { CeilingRules.NewZone(input.Room)! };
            input.Room.LedLines = new List<CeilingLine> { new CeilingLine(new[] { new Vector2(1000, 1500), new Vector2(3000, 1500) }) };
            input.CeilingPlanIds.Add("tpl-tr");
            var deploy = new RoomDeploy { AutoScale = false };
            deploy.PlanTemplateIds.Add("tpl-tr");
            var templates = new List<(string Id, string Name)> { ("tpl-tr", "Mặt bằng trần") };

            RoomDeployDrawing drawing = RoomDeployRules.Build(input, deploy, templates);
            RoomViewDrawing plan = drawing.Views.Single(v => v.Key == RoomDeployRules.PlanViewKey);
            RoomViewDrawing ceilingPlan = drawing.Views.Single(v => v.Key == "tpl-tr");
            Assert.DoesNotContain(plan.Polylines, p => p.Source.Kind == DeployParts.CeilingPlan);
            DeployPolyline step = Assert.Single(ceilingPlan.Polylines, p => p.Role == DeployLayers.CeilingStep);
            Assert.True(step.Closed);
            Assert.Contains(ceilingPlan.Polylines, p => p.Role == DeployLayers.CeilingLed && !p.Closed);
            Assert.Contains(ceilingPlan.Polylines, p => p.Source.Kind == DeployParts.CeilingPlan && p.Kind == DeployStroke.Hidden); // dải LED trong gờ hắt
            Assert.Contains(ceilingPlan.Texts, x => x.Text == "+2.900"); // vùng giữa cao +100
            Assert.Contains(ceilingPlan.Texts, x => x.Text == "+2.800"); // phần rìa

            Assert.True(deploy.SetPartHidden(RoomDeployRules.PlanViewKey, RoomDeployRules.CeilingLinePart, true)); // bật trên mặt bằng phòng
            Assert.True(deploy.SetPartHidden("tpl-tr", RoomDeployRules.CeilingLinePart, true)); // ẩn trên mặt bằng trần
            drawing = RoomDeployRules.Build(input, deploy, templates);
            Assert.Contains(drawing.Views.Single(v => v.Key == RoomDeployRules.PlanViewKey).Polylines, p => p.Role == DeployLayers.CeilingStep);
            Assert.DoesNotContain(drawing.Views.Single(v => v.Key == "tpl-tr").Polylines, p => p.Source.Kind == DeployParts.CeilingPlan);
        }

        [Fact]
        public void Section_Follows_Ceiling_Steps_With_Boards_Cove_And_Detail_Dim()
        {
            // Giật cấp lùi 600, giữa cao +100 (2900), có hắt: mặt cắt có tấm trần ở 2800 và 2900, tấm đứng ở mép, gờ hắt; dim chi tiết tới 2900.
            RoomDeployInput input = Box();
            Assert.True(RoomRules.FillConstruction(input.Room, new ConstructionSettings()));
            input.Room.CeilingZones = new List<CeilingZone> { CeilingRules.NewZone(input.Room)! };

            RoomViewDrawing a = View(RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }), "A");

            List<DeployPolyline> boards = a.Polylines.Where(p => p.Source.Kind == DeployParts.Ceiling && p.Closed).ToList();
            Assert.Contains(boards, p => Near(p.Points.Min(q => q.Y), 2800, 1e-6));
            Assert.Contains(boards, p => Near(p.Points.Min(q => q.Y), 2900, 1e-6) && p.Points.Max(q => q.X) - p.Points.Min(q => q.X) > 2000);
            Assert.True(boards.Count(p => p.Points.Max(q => q.Y) - p.Points.Min(q => q.Y) > 50) >= 4); // 2 tấm đứng + 2 gờ hắt
            Assert.Contains(a.Dims.Where(d => d.Vertical), d => Near(d.A.Y, 2900, 1e-6) || Near(d.B.Y, 2900, 1e-6));
            Assert.Contains(a.Hatches, h => h.MaterialId == RoomDeployRules.HangerHatchId && h.Outer.Min(q => q.Y) > 2900); // ty treo trên cấp cao

            // Ảnh thử 29/11: khung xương = MỘT polyline chạy theo cả profile (đi đứng sau tấm đứng), dây LED trong máng (layer thiết bị điện), không nét thấy trùng tấm máng.
            DeployPolyline frame = Assert.Single(a.Polylines, p => p.Source.Kind == DeployParts.Ceiling && !p.Closed && p.Kind == DeployStroke.Thin);
            Assert.Contains(frame.Points, q => Near(q.Y, 2800 + 9 + 30, 1e-6));
            Assert.Contains(frame.Points, q => Near(q.Y, 2900 + 9 + 30, 1e-6));
            Assert.Equal(2, a.Polylines.Count(p => p.Role == DeployLayers.Elec && p.Closed));
            List<DeployPolyline> shelves = boards.Where(p => Near(p.Points.Min(q => q.Y), 2800, 1e-6) && p.Points.Max(q => q.X) - p.Points.Min(q => q.X) < 300).ToList();
            Assert.NotEmpty(shelves);
            Assert.DoesNotContain(a.Strokes(), l => l.Kind == DeployStroke.Visible && Near(l.Line.Start.Y, 2800, 1e-6) && Near(l.Line.End.Y, 2800, 1e-6)
                && shelves.Any(s => Math.Max(l.Line.Start.X, l.Line.End.X) > s.Points.Min(q => q.X) + 1 && Math.Min(l.Line.Start.X, l.Line.End.X) < s.Points.Max(q => q.X) - 1));

            input.Room.CeilingZones = null;
            a = View(RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }), "A");
            Assert.DoesNotContain(a.Polylines, p => p.Source.Kind == DeployParts.Ceiling && Near(p.Points.Min(q => q.Y), 2900, 1e-6)); // trần phẳng như cũ
        }

        [Fact]
        public void Section_Draws_Led_Cove_With_Shelf_Lip_And_Strip_Next_To_The_Wall()
        {
            // 30/11 (ảnh "KHE LED"): trần cao 3000 sát tường, tấm máng 2800 chạy vào, gờ 60 đứng ở mép hở, một dây LED trên máng.
            RoomDeployInput input = Box();
            Assert.True(RoomRules.FillConstruction(input.Room, new ConstructionSettings()));
            double xMax = input.Room.Points.Max(p => p.X);
            double yMin = input.Room.Points.Min(p => p.Y);
            double yMax = input.Room.Points.Max(p => p.Y);
            input.Room.LedLines = new List<CeilingLine>
            {
                new CeilingLine(new[] { new Vector2(xMax - 100, yMin), new Vector2(xMax, yMin), new Vector2(xMax, yMax), new Vector2(xMax - 100, yMax), new Vector2(xMax - 100, yMin) }),
            };

            RoomDeployDrawing drawing = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false });

            RoomViewDrawing a = drawing.Views.First(v => v.Polylines.Count(p => p.Role == DeployLayers.Elec && p.Closed) == 1);
            List<DeployPolyline> boards = a.Polylines.Where(p => p.Source.Kind == DeployParts.Ceiling && p.Closed).ToList();
            Assert.Contains(boards, p => Near(p.Points.Min(q => q.Y), 3000, 1e-6));
            Assert.Contains(boards, p => Near(p.Points.Min(q => q.Y), 2800, 1e-6) && Near(p.Points.Max(q => q.X) - p.Points.Min(q => q.X), 150, 1e-6)); // tấm máng
            Assert.Contains(boards, p => Near(p.Points.Min(q => q.Y), 2809, 1e-6) && Near(p.Points.Max(q => q.Y), 2869, 1e-6)); // gờ 60

            // Cấp trần dừng cách tấm đứng sau máng 80 → không có mảng ty treo hẹp (in ra thành vệt đặc).
            input.Room.CeilingZones = new List<CeilingZone>
            {
                new CeilingZone(new[] { new Vector2(600, yMin + 600), new Vector2(xMax - 330, yMin + 600), new Vector2(xMax - 330, yMax - 600), new Vector2(600, yMax - 600) }, 200, false),
            };
            drawing = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false });
            Assert.All(drawing.Views.SelectMany(v => v.Hatches).Where(h => h.MaterialId == RoomDeployRules.HangerHatchId),
                h => Assert.True(h.Loops[0].Max(q => q.X) - h.Loops[0].Min(q => q.X) >= 100));
        }

        [Fact]
        public void Section_Hides_Edges_Above_The_Cut_Ceiling_And_Dims_The_Ceiling_On_Top()
        {
            // 30/11: mép vùng giật cấp phía sau không được chạy ngang trong trần ở chỗ trần cắt thấp hơn; hàng dim chi tiết phía trên theo mép trần.
            RoomDeployInput input = Box();
            Assert.True(RoomRules.FillConstruction(input.Room, new ConstructionSettings()));
            input.Room.CeilingZones = new List<CeilingZone> { CeilingRules.NewZone(input.Room)! };

            RoomViewDrawing a = View(RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }), "A");

            List<DeployPolyline> boards = a.Polylines.Where(p => p.Source.Kind == DeployParts.Ceiling && p.Closed
                && p.Points.Max(q => q.Y) - p.Points.Min(q => q.Y) < 20 && p.Points.Max(q => q.X) - p.Points.Min(q => q.X) > 300).ToList();
            foreach (DeployLine seen in a.Lines.Where(l => l.Kind == DeployStroke.Visible && l.Source.Kind == DeployParts.Ceiling))
            {
                double y = seen.Line.Start.Y;
                Assert.DoesNotContain(boards, b => b.Points.Min(q => q.Y) <= y + 0.5
                    && Math.Min(seen.Line.Start.X, seen.Line.End.X) < b.Points.Max(q => q.X) - 1 && Math.Max(seen.Line.Start.X, seen.Line.End.X) > b.Points.Min(q => q.X) + 1);
            }

            // Mép giữa tấm thấp và tấm cao (2900) có trong dim phía trên.
            double top = a.Dims.Where(d => !d.Vertical).Max(d => d.A.Y);
            List<double> topXs = a.Dims.Where(d => !d.Vertical && d.A.Y > 0 && d.A.Y > top - 2000).SelectMany(d => new[] { d.A.X, d.B.X }).ToList();
            foreach (DeployPolyline high in boards.Where(b => Near(b.Points.Min(q => q.Y), 2900, 1e-6)))
            {
                Assert.Contains(topXs, x => Math.Abs(x - high.Points.Min(q => q.X)) < 1);
                Assert.Contains(topXs, x => Math.Abs(x - high.Points.Max(q => q.X)) < 1);
            }
        }

        [Fact]
        public void Ceiling_Frame_Segments_Step_Behind_Boards_Toward_Lower_Side()
        {
            // Hốc khe rèm (cao) sát tường trái, trần phòng giữa, vùng giật cấp cao bên phải: chỗ gãy lệch 30 về phía thấp.
            List<(double X0, double X1, double Y)> frames = RoomDeployRules.CeilingFrameSegments(new[]
            {
                (0.0, 200.0, 2950.0), (200.0, 600.0, 2800.0), (600.0, 1000.0, 2800.0), (1000.0, 3000.0, 2900.0),
            }, 39, 30);

            Assert.Equal(3, frames.Count); // hai khoảng cùng cao gộp
            Assert.Equal((0.0, 230.0, 2989.0), frames[0]);
            Assert.Equal((230.0, 970.0, 2839.0), frames[1]);
            Assert.Equal((970.0, 3000.0, 2939.0), frames[2]);
            Assert.Empty(RoomDeployRules.CeilingFrameSegments(Array.Empty<(double, double, double)>(), 39, 30));
        }

        [Fact]
        public void Section_No_Ceiling_Draws_No_Ceiling_And_Seen_Lines_Reach_Slab()
        {
            // Ảnh thử 28/11: "Không trần" → mất tấm trần / ty treo, nhưng nét thấy dừng lơ lửng ở cao trần → nay lên tới đáy sàn trên (3300 − 120).
            RoomDeployInput input = Box();
            Assert.True(RoomRules.FillConstruction(input.Room, new ConstructionSettings()));
            input.Room.CorniceHeight = 80;
            input.Room.NoCeiling = true;

            RoomViewDrawing a = View(RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }), "A");

            Assert.DoesNotContain(a.Strokes(), l => l.Source.Kind == DeployParts.Ceiling);
            Assert.DoesNotContain(a.Hatches, h => h.MaterialId == RoomDeployRules.HangerHatchId);
            Assert.DoesNotContain(a.Strokes(), l => l.Source.Kind == DeployParts.WallFinish && Near(l.Line.Start.Y, 2720, 1e-6)); // không phào
            List<DeployLine> seen = a.Strokes().Where(l => l.Kind == DeployStroke.Visible && Near(l.Line.Start.X, l.Line.End.X, 1e-6)).ToList();
            Assert.DoesNotContain(seen, l => Near(Math.Max(l.Line.Start.Y, l.Line.End.Y), 2800, 1e-6));
            Assert.DoesNotContain(a.Dims.Where(d => d.Vertical), d => Near(d.A.Y, 2800, 1e-6) || Near(d.B.Y, 2800, 1e-6)); // không dim tới cao trần
        }

        [Fact]
        public void Section_Hide_Hangers_Drops_Frame_Line_And_Hanger_Hatch()
        {
            RoomDeployInput input = Box();
            Assert.True(RoomRules.FillConstruction(input.Room, new ConstructionSettings()));

            var deploy = new RoomDeploy { AutoScale = false };
            Assert.True(deploy.SetPartHidden("A", RoomDeployRules.HangerPart, true)); // ẩn riêng hình A
            RoomViewDrawing a = View(RoomDeployRules.Build(input, deploy), "A");

            Assert.DoesNotContain(a.Hatches, h => h.MaterialId == RoomDeployRules.HangerHatchId);
            Assert.DoesNotContain(a.Strokes(), l => Near(l.Line.Start.Y, 2839, 1e-6) && Near(l.Line.End.Y, 2839, 1e-6));
            Assert.Contains(a.Strokes(), l => l.Source.Kind == DeployParts.Ceiling && Near(l.Line.Start.Y, 2809, 1e-6)); // tấm trần vẫn vẽ
        }

        [Fact]
        public void Section_Cuts_Side_Walls_As_Bold_Lines_With_Source()
        {
            RoomDeployInput input = Box();
            RoomViewDrawing a = View(RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }), "A");

            // Hai tường bên bị cắt: nét cắt đứng dày 200, gắn mã tường.
            List<DeployLine> verticalCuts = a.Strokes().Where(l => l.Kind == DeployStroke.Cut && Near(l.Line.Start.X, l.Line.End.X, 1e-6) && l.Source.Kind == SolidKinds.Wall).ToList();
            Assert.True(verticalCuts.Count >= 4);
            Assert.Contains(input.Walls, w => verticalCuts.Any(l => l.Source.Id == w.Id));
        }

        [Fact]
        public void Plan_Detail_Scale_Magnifies_Whole_View_Like_A_Callout()
        {
            // R3b (25/11): mặt bằng tỷ lệ hình 1:50 trong khung 1:100 → dựng ở 1:50 rồi phóng × 2: cỡ hình gấp đôi, chữ / ký hiệu đúng cỡ giấy của khung, tên ghi TL 1:50.
            RoomDeployInput input = Box();
            RoomViewDrawing at50 = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false, Scale = 50 }).Views[0];
            var deploy = new RoomDeploy { AutoScale = false, Scale = 100 };
            Assert.True(deploy.SetDetailScale(RoomDeployRules.PlanViewKey, 50));
            RoomViewDrawing plan = RoomDeployRules.Build(input, deploy).Views[0];

            Assert.Equal(2, plan.Magnify, 9);
            Assert.Equal(100, plan.Scale, 9); // tỷ lệ khung (kiểu dim / nét / leader theo khung)
            Assert.Equal((at50.BodyMax - at50.BodyMin) * 2, plan.BodyMax - plan.BodyMin);
            Assert.Equal(at50.TitleBlock!.ScaleText, plan.TitleBlock!.ScaleText); // vẫn ghi TL 1:50
            Assert.Equal(at50.TitleBlock.Height * 2, plan.TitleBlock.Height, 6); // = cỡ chữ giấy × 100
            Assert.Equal(at50.Dims.Count, plan.Dims.Count);
            Assert.Equal((at50.Dims[0].B - at50.Dims[0].A) * 2, plan.Dims[0].B - plan.Dims[0].A); // DIMLFAC = 1 / 2 → số thật
            DeploySymbol tag50 = at50.Symbols.First(y => y.Kind == DeploySymbolKinds.RoomTag);
            DeploySymbol tag = plan.Symbols.First(y => y.Kind == DeploySymbolKinds.RoomTag);
            Assert.Equal(tag50.Scale * 2, tag.Scale, 9);
            Assert.Equal(tag50.At * 2, tag.At);
            // Về theo khung → không phóng.
            Assert.True(deploy.SetDetailScale(RoomDeployRules.PlanViewKey, 0));
            Assert.Equal(1, RoomDeployRules.Build(input, deploy).Views[0].Magnify, 9);
            RoomDeploy copy = TPArch.Core.Persistence.JsonCodec.Deserialize<RoomDeploy>(TPArch.Core.Persistence.JsonCodec.Serialize(deploy));
            Assert.Equal(0, copy.DetailScale(RoomDeployRules.PlanViewKey), 9);
        }

        [Fact]
        public void Plan_Can_Hide_Tag_Or_Level_Mark_Of_This_View_Only()
        {
            // R3 (25/11): nút mắt trên mini panel khung / viền mặt bằng phòng — ẩn riêng hình đó.
            RoomDeployInput input = Box();
            var deploy = new RoomDeploy { AutoScale = false };
            Assert.True(deploy.SetPartHidden("plan", RoomDeployRules.TagPart, true));
            Assert.False(deploy.SetPartHidden("plan", RoomDeployRules.TagPart, true)); // đã ẩn → không đổi
            RoomViewDrawing plan = RoomDeployRules.Build(input, deploy).Views[0];
            Assert.DoesNotContain(plan.Symbols, y => y.Kind == DeploySymbolKinds.RoomTag);
            Assert.Single(plan.Symbols, y => y.Kind == DeploySymbolKinds.Level); // cos vẫn còn, đứng chỗ tag
            deploy.SetPartHidden("plan", RoomDeployRules.LevelPart, true);
            plan = RoomDeployRules.Build(input, deploy).Views[0];
            Assert.DoesNotContain(plan.Symbols, y => y.Kind == DeploySymbolKinds.Level || y.Kind == DeploySymbolKinds.RoomTag);
            deploy.SetPartHidden("plan", RoomDeployRules.TagPart, false);
            plan = RoomDeployRules.Build(input, deploy).Views[0];
            Assert.Single(plan.Symbols, y => y.Kind == DeploySymbolKinds.RoomTag);
            Assert.DoesNotContain(plan.Symbols, y => y.Kind == DeploySymbolKinds.Level);
            RoomDeploy copy = TPArch.Core.Persistence.JsonCodec.Deserialize<RoomDeploy>(TPArch.Core.Persistence.JsonCodec.Serialize(deploy));
            Assert.True(copy.PartHidden("plan", RoomDeployRules.LevelPart));
        }

        [Fact]
        public void Section_Cut_Line_Follows_Moved_Elevation_Symbol()
        {
            // R4 (25/11): dời ký hiệu hướng nhìn trên mặt bằng gốc → mặt cắt cắt qua tâm ký hiệu (song song cạnh nhìn); chưa dời → nửa chiều sâu phòng.
            RoomDeployInput input = Box();
            var deploy = new RoomDeploy { AutoScale = false };
            SectionMapping before = View(RoomDeployRules.Build(input, deploy), "A").Mapping!;
            RoomAnalysis analysis = RoomGeometry.Analyze(input.Room.Points);
            RoomEdge edge = analysis.Edges[View(RoomDeployRules.Build(input, deploy), "A").EdgeIndex];
            Vector2 mid = (edge.Start + edge.End) / 2;
            Vector2 symbol = mid - (edge.Outward * 600) + (edge.Direction * 300); // 600 vào trong từ cạnh nhìn
            deploy.Markup.ElevPinned = true;
            deploy.Markup.ElevX = symbol.X;
            deploy.Markup.ElevY = symbol.Y;
            input.CutPoint = symbol; // bên vẽ đổi chỗ thật → toạ độ lưới của bộ (ở đây trùng nhau)
            RoomDeployDrawing drawing = RoomDeployRules.Build(input, deploy);
            SectionMapping after = View(drawing, "A").Mapping!;

            double depthAfter = (mid - new Vector2(after.LineX, after.LineY)).Dot(edge.Outward);
            Assert.Equal(600, depthAfter, 6);
            Assert.NotEqual(before.LineX + before.LineY, after.LineX + after.LineY, 3);
            Assert.NotEqual(string.Empty, RoomDeployRules.CutKey(deploy)); // dời ký hiệu → dấu nguồn đổi → bộ vẽ lại
            // Ký hiệu hướng nhìn trên mặt bằng triển khai nằm ĐÚNG chỗ cắt (đồng bộ với mặt bằng gốc).
            RoomViewDrawing plan = drawing.Views[0];
            DeploySymbol elev = Assert.Single(plan.Symbols, y => y.Source.Kind == DeployMarkupRules.SourceKind && y.Source.Id == DeployMarkupRules.ElevId);
            Assert.Equal(symbol.X, plan.ModelOrigin.X + elev.At.X, 6);
            Assert.Equal(symbol.Y, plan.ModelOrigin.Y + elev.At.Y, 6);
            deploy.Markup.ElevPinned = false;
            Assert.Equal(string.Empty, RoomDeployRules.CutKey(deploy));
            // Ký hiệu kéo ra ngoài phòng → vẫn cắt trong phòng (kẹp 5–95 % chiều sâu).
            Assert.True(RoomDeployRules.CutDepth(mid + (edge.Outward * 5000), mid, edge.Outward, 4000) >= 200 - 1e-9);
            Assert.Equal(2000, RoomDeployRules.CutDepth(null, mid, edge.Outward, 4000), 9);
        }

        [Fact]
        public void Section_Can_Hide_Level_Marks_And_Notes_Of_This_View_Only()
        {
            // 26/11 (panel Viền hình của mặt cắt — người dùng: "tách minitab viền"): nút mắt Cos / Ghi chú ẩn riêng mặt cắt đó; mặt cắt khác giữ nguyên.
            RoomDeployInput input = ProbeBox();
            var deploy = new RoomDeploy { AutoScale = false };
            List<RoomViewDrawing> before = RoomDeployRules.Build(input, deploy).Views.Where(v => v.Kind == RoomViewDrawing.ElevationKind).ToList();
            string first = before[0].Key;
            Assert.Contains(before[0].Symbols, y => y.Kind == DeploySymbolKinds.Level);

            Assert.True(deploy.SetPartHidden(first, RoomDeployRules.LevelPart, true));
            Assert.True(deploy.SetPartHidden(first, RoomDeployRules.NotePart, true));
            List<RoomViewDrawing> after = RoomDeployRules.Build(input, deploy).Views.Where(v => v.Kind == RoomViewDrawing.ElevationKind).ToList();
            Assert.DoesNotContain(after[0].Symbols, y => y.Kind == DeploySymbolKinds.Level);
            Assert.Empty(after[0].Notes);
            Assert.Contains(after[1].Symbols, y => y.Kind == DeploySymbolKinds.Level); // hình khác không đổi
            Assert.Equal(before[1].Notes.Count, after[1].Notes.Count);
        }

        [Fact]
        public void Section_Through_Hole_Dims_Sill_And_Head_And_Draws_Jambs()
        {
            // 26/11 (ảnh thử — "kiểm tra nét, dim khi cắt qua lỗ trống"): mặt cắt qua LỖ THỦNG trước đó bỏ hẳn lỗ → phía đó chỉ dim 2900 / 700. Nay: dim bậu 900 + cao lỗ 1500,
            // nét má lỗ nhìn thấy, không vẽ khung / cánh; phía cửa sổ giữ như cũ. Chuỗi chi tiết mỗi phía cộng lại = sàn → sàn trên.
            RoomDeployInput input = ProbeBox();
            RoomDeployDrawing drawing = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false });
            RoomViewDrawing view = drawing.Views.First(v => v.Kind == RoomViewDrawing.ElevationKind
                && v.Dims.Any(d => d.Vertical && d.Text == "1500") && v.Dims.Any(d => d.Vertical && d.Text == "1400")); // cắt qua cả lỗ (phải / trái) lẫn cửa sổ
            double holeX = view.Dims.Where(d => d.Vertical && d.Text == "1500").Select(d => d.A.X).Single();
            List<DimLine> holeSide = view.Dims.Where(d => d.Vertical && System.Math.Abs(d.A.X - holeX) < 1e-6).OrderBy(d => System.Math.Min(d.A.Y, d.B.Y)).ToList();
            Assert.Equal(new[] { "900", "1500", "500", "700" }, holeSide.Select(d => d.Text).ToArray());
            Assert.Equal(3600, holeSide.Sum(d => System.Math.Abs(d.B.Y - d.A.Y)), 6);
            string holeId = input.Walls[1].Openings[0].Id;
            Assert.Empty(DoorSegments(view, holeId)); // không khung / cánh trong lỗ
            Assert.True(view.Lines.Count(l => l.Kind == DeployStroke.Visible && Near(System.Math.Min(l.Line.Start.Y, l.Line.End.Y), 900, 1e-6)
                && Near(System.Math.Max(l.Line.Start.Y, l.Line.End.Y), 2400, 1e-6)) >= 2); // nét má lỗ hai mặt tường
        }

        [Fact]
        public void Section_Components_Carry_Their_Model_Ids_For_Mini_Panel_Pick()
        {
            // R6 (spec câu 23 — "chọn vào mặt cắt có thể sửa được các cấu kiện luôn như tường sàn dầm"): mọi nét / hatch cấu kiện trên mặt cắt mang loại + mã cấu kiện gốc →
            // bấm vào (nét rời hoặc trong block mặt cắt) tìm đúng tường / dầm / sàn trong mô hình → mini panel của nó.
            RoomDeployInput input = Box(withBeam: true);
            var slab = new List<Vector2> { new Vector2(-300, -300), new Vector2(4300, -300), new Vector2(4300, 3300), new Vector2(-300, 3300) };
            input.Solids.Add(new SectionSolid(SolidKinds.Slab, slab, -150, 0).From(SolidKinds.Slab, "s1"));
            input.Solids.Add(new SectionSolid(SolidKinds.Slab, slab, 3150, 3300).From(SolidKinds.Slab, "s2"));
            List<RoomViewDrawing> sections = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }).Views.Where(v => v.Kind == RoomViewDrawing.ElevationKind).ToList();
            Assert.NotEmpty(sections);

            IEnumerable<DeploySource> sources = sections.SelectMany(v => v.Strokes().Select(l => l.Source).Concat(v.Hatches.Select(h => h.Source))).ToList();
            Assert.Contains(sources, s => s.Kind == SolidKinds.Beam && s.Id == "b1");
            Assert.Contains(sources, s => s.Kind == SolidKinds.Slab && (s.Id == "s1" || s.Id == "s2"));
            HashSet<string> wallIds = new HashSet<string>(input.Walls.Select(w => w.Id));
            Assert.Contains(sources, s => s.Kind == SolidKinds.Wall && wallIds.Contains(s.Id));
            Assert.DoesNotContain(sources, s => (s.Kind == SolidKinds.Wall || s.Kind == SolidKinds.Beam || s.Kind == SolidKinds.Slab) && string.IsNullOrEmpty(s.Id)); // không nét cấu kiện mồ côi
        }

        [Fact]
        public void Moving_Elevation_Symbol_On_Deploy_Plan_Gives_New_Cut_Point()
        {
            // 25/11: dời ký hiệu hướng nhìn trên MẶT BẰNG TRIỂN KHAI (có thể đang phóng — tỷ lệ hình) → chỗ thật mới = chỗ cũ + độ dời trên giấy ÷ hệ số phóng.
            RoomDeployInput input = Box();
            var deploy = new RoomDeploy { AutoScale = false, Scale = 50 };
            deploy.SetDetailScale("plan", 25);
            RoomViewDrawing plan = RoomDeployRules.Build(input, deploy).Views[0];
            Assert.Equal(2, plan.Magnify, 9);
            DeployMarkupRules.RememberDrawingElevation(deploy.Markup, plan);
            DeploySymbol elev = plan.Symbols.Single(y => y.Source.Id == DeployMarkupRules.ElevId && y.Source.Kind == DeployMarkupRules.SourceKind);
            Vector2 before = plan.ModelOrigin + (elev.At / 2);
            Assert.Equal(before.X, deploy.Markup.DrawingElevX, 6);
            Assert.Equal(before.Y, deploy.Markup.DrawingElevY, 6);

            Vector2 moved = DeployMarkupRules.DrawingElevationMoved(deploy.Markup, new Vector2(800, -400))!.Value;
            Assert.Equal(before.X + 400, moved.X, 6);
            Assert.Equal(before.Y - 200, moved.Y, 6);
            Assert.Null(DeployMarkupRules.DrawingElevationMoved(deploy.Markup, new Vector2(0.2, 0))); // rung tay
            Assert.Null(DeployMarkupRules.DrawingElevationMoved(new DeployMarkup(), new Vector2(800, 0))); // chưa nhớ chỗ (bộ cũ)
        }

        [Fact]
        public void Own_Move_Separates_Symbol_Move_From_Whole_View_Move()
        {
            var view = new Vector2(1000, 0);
            var others = new List<Vector2> { view, view, view + new Vector2(0.3, 0), new Vector2(50, 50) }; // một nét sửa tay lệch khác
            Assert.Equal(0, DeployViewShifts.OwnMove(view, others).Length, 6); // dời cả hình, ký hiệu theo
            Assert.Equal(300, DeployViewShifts.OwnMove(view + new Vector2(0, 300), others).Y, 6); // dời hình rồi dời thêm ký hiệu
            Vector2 alone = DeployViewShifts.OwnMove(new Vector2(-200, 100), new List<Vector2> { Vector2.Zero, Vector2.Zero });
            Assert.Equal(-200, alone.X, 6); // chỉ dời ký hiệu
            Assert.Equal(100, alone.Y, 6);
            Assert.Equal(5, DeployViewShifts.OwnMove(new Vector2(5, 0), new List<Vector2>()).X, 6);
        }

        [Fact]
        public void Bottom_Dims_Leave_Room_For_Text_Between_Line_And_Drawing()
        {
            RoomDeployDrawing drawing = RoomDeployRules.Build(Box(), new RoomDeploy { AutoScale = false });
            double t = 2.5 * drawing.Scale;

            // Số dim phía dưới nằm giữa đường dim và hình: đường dim cách hình ≥ 2 × cao chữ (chữ 2,5 + hở 1 mm của kiểu dim mẫu, 11/11).
            foreach (RoomViewDrawing view in new[] { drawing.Views[0], View(drawing, "A") })
            {
                List<DimLine> bottom = view.Dims.Where(d => !d.Vertical && d.A.Y < view.BodyMin.Y).ToList(); // phía dưới (dim đủ 4 phía — 25/11)
                Assert.NotEmpty(bottom);
                double top = bottom.Max(d => Math.Max(d.A.Y, d.B.Y));
                Assert.True(view.BodyMin.Y - top >= (2 * t) - 1e-6, $"{view.Key}: {view.BodyMin.Y - top} < {2 * t}");
            }
        }

        [Fact]
        public void L_Room_Plan_Dims_Every_Wall_Jog_And_Door_On_The_Nearer_Side()
        {
            // Người dùng 04/12 (ảnh MẶT BẰNG PHÒNG P1 chữ L): "bổ sung dim lớp trong cùng … dim nét tường, thấy, cửa … ưu tiên dim hướng gần hơn" — mép gấp khúc (x = 3000,
            // y = 2000) và cửa trên cạnh thụt vào (tâm x = 4500) chiếu ra hàng chi tiết ngoài viền ở phía gần hơn (trên / phải).
            Room room = MakeRoom(0, 0, 6000, 0, 6000, 2000, 3000, 2000, 3000, 4000, 0, 4000);
            Wall inner = MakeWall(2900, 2100, 6100, 2100);
            inner.Openings.Add(Opening("D1", 1600, 900, 0, 2200));
            var walls = new List<Wall>
            {
                MakeWall(-100, -100, 6100, -100), MakeWall(6100, -100, 6100, 2100), inner, MakeWall(3100, 2100, 3100, 4100), MakeWall(3100, 4100, -100, 4100),
                MakeWall(-100, 4100, -100, -100),
            };
            var input = new RoomDeployInput
            {
                Room = room,
                Walls = walls,
                Solids = walls.SelectMany(SectionSolids.FromWall).ToList(),
                Openings = RoomDeployRules.Openings(room, walls),
                UpperLevelElevation = 3300,
                WallMargin = 200,
            };

            RoomViewDrawing plan = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }).Views[0];

            Assert.Equal(RoomViewDrawing.PlanKind, plan.Kind);
            List<DimLine> across = plan.Dims.Where(d => !d.Vertical).ToList();
            Assert.Contains(across, d => d.Text == "900"); // cửa trên cạnh thụt vào
            Assert.Contains(across, d => d.Text == "3000"); // mép gấp khúc x = 3000
            Assert.Contains(plan.Dims, d => d.Vertical && d.Text == "2000"); // mép gấp khúc y = 2000 (hàng phải)
        }

        [Fact]
        public void Section_Dims_Seen_Wall_Edges_And_Door_Height_On_The_Nearer_Side()
        {
            // Người dùng 04/12 (ảnh MẶT CẮT A / D): hàng chi tiết dưới dim cả nét thấy (tường ngăn phía sau); cao cửa dim ở phía cửa GẦN hơn.
            RoomDeployInput input = Box();
            Wall partition = MakeWall(3000, 3000, 3000, 2000, 100);
            input.Walls.Add(partition);
            input.Solids.AddRange(SectionSolids.FromWall(partition));
            RoomDeployDrawing drawing = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false });

            // Hình nhìn THẲNG vào đầu tường ngăn: hai mép đứng thấy cách nhau 100.
            RoomViewDrawing seen = drawing.Views.Single(v => v.Kind == RoomViewDrawing.ElevationKind && v.Lines
                .Where(l => l.Kind == DeployStroke.Visible && l.Source.Id == partition.Id && Near(l.Line.Start.X, l.Line.End.X, 0.5))
                .Select(l => Math.Round(l.Line.Start.X)).Distinct().OrderBy(x => x).ToList() is { Count: 2 } edges && Near(edges[1] - edges[0], 100));
            Assert.Contains(seen.Dims, d => !d.Vertical && d.Text == "100" && d.A.Y < seen.BodyMin.Y);

            foreach (RoomViewDrawing view in drawing.Views.Where(v => v.Kind == RoomViewDrawing.ElevationKind && v.Dims.Any(d => d.Vertical && d.Text == "2200")))
            {
                List<Vector2> door = DoorSegments(view).SelectMany(x => new[] { x.Line.Start, x.Line.End }).ToList();
                bool doorLeft = door.Average(p => p.X) < (view.BodyMin.X + view.BodyMax.X) / 2;
                Assert.All(view.Dims.Where(d => d.Vertical && d.Text == "2200"), d => Assert.Equal(doorLeft, d.A.X < view.BodyMin.X));
            }
        }

        [Fact]
        public void Section_Shows_Window_Code_Detail_Dims_And_Levels()
        {
            RoomDeployInput input = Box();
            input.Lintel = new LintelSettings();
            RoomViewDrawing a = View(RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false, ShowOpeningCodes = true }), "A");

            Assert.Contains(a.Symbols, y => y.Kind == DeploySymbolKinds.Code && y.Value("MA") == "S1" && y.Source.Kind == "opening");
            List<string> dims = a.Dims.Select(d => d.Text).ToList();
            // Dim hướng gần hơn (04/12): cửa sổ 900 → 2300 nằm gần trần (2800) hơn sàn → mép cửa sổ ở hàng chi tiết TRÊN, không lặp ở hàng dưới.
            Assert.Equal(2, a.Dims.Count(d => !d.Vertical && d.Text == "1400" && d.A.Y > a.BodyMax.Y));
            Assert.DoesNotContain(a.Dims, d => !d.Vertical && d.Text == "1400" && d.A.Y < a.BodyMin.Y);
            Assert.Contains(a.Dims, d => !d.Vertical && d.Text == "200" && d.A.Y > a.BodyMax.Y);
            Assert.Contains(a.Dims, d => d.Vertical && d.A.X > a.BodyMax.X); // phía phải
            Assert.Contains("1200", dims);
            Assert.Contains(a.Dims, d => !d.Vertical && d.Text == "200"); // dày tường bên
            Assert.Contains(a.Dims, d => !d.Vertical && d.Text == "4400"); // tổng mép ngoài
            Assert.Contains("900", dims); // bậu
            Assert.Contains(a.Dims, d => d.Vertical && d.Text == "1400"); // cao cửa sổ
            // Đứng (AGENTS.md mục 30): chi tiết (sàn · bậu · đầu cửa · trần · sàn trên) → cos tầng (sàn → sàn trên); cao trần đọc ở cos +2.800.
            // Cao cửa sổ dim ở phía cửa GẦN hơn (04/12 — cửa sổ lệch phải → cột dim phải), bên trái chỉ sàn → trần → sàn trên.
            Assert.Equal(new[] { "900", "1400", "500", "500" }, a.Dims.Where(d => d.Vertical && d.A.X > a.BodyMax.X).Take(4).Select(d => d.Text));
            Assert.DoesNotContain(a.Dims, d => d.Vertical && d.A.X < a.BodyMin.X && d.Text == "1400");
            Assert.Contains(a.Dims, d => d.Vertical && d.Text == "3300");
            Assert.Equal(new[] { "±0.000", "+3.300" }, a.Symbols.Where(y => y.Kind == DeploySymbolKinds.Level).Select(y => y.Value("COS")));
            Assert.All(a.Symbols, y => Assert.StartsWith("TPA_TK_", y.BlockName, StringComparison.Ordinal));
            // Ghi chú vật liệu hoàn thiện sàn = leader ra ngoài viền (25/11), không còn chữ cấu tạo trong hình.
            Assert.Contains(a.Notes, n => n.Id == RoomDeployRules.NoteFloor);
            Assert.DoesNotContain(a.Texts, t => t.Text.StartsWith("Sàn BTCT", StringComparison.Ordinal));

            // Tường nhìn thấy: KHÔNG vẽ lanh tô nét khuất (người dùng 25/11).
            Assert.DoesNotContain(a.Lines, l => l.Kind == DeployStroke.Hidden && Near(l.Line.Start.Y, l.Line.End.Y, 1e-6) && Near(l.Line.Length, 1600));
            // Không vẽ bậu cửa sổ (28/11 — "cửa sổ không cần nét này"): không nét cửa nào dưới mép dưới ô cửa sổ (900).
            Assert.DoesNotContain(a.Lines, l => l.Source.Kind == "opening" && (l.Line.Start.Y < 899 || l.Line.End.Y < 899));
            Assert.DoesNotContain(a.Polylines, p => p.Source.Kind == "opening" && p.Points.Any(q => q.Y < 899));
            // Ô cửa sổ = MỘT polyline kín, layer cửa (28/11 — "các nét cửa yêu cầu là pline liền mạch / kín").
            DeployPolyline window = Assert.Single(a.Polylines, p => p.Source.Kind == "opening" && p.Kind == DeployStroke.Visible);
            Assert.True(window.Closed);
            Assert.Equal(4, window.Points.Count);
            Assert.Equal(DeployLayers.Door, window.Role);
        }

        [Fact]
        public void Door_Is_Outline_Only_And_Appears_Only_On_Its_Own_Section()
        {
            // 30/11: cửa chưa gán model → mặt đứng chỉ biên dạng ô cửa; mã cửa mặc định tắt, bật được.
            RoomDeployDrawing drawing = RoomDeployRules.Build(Box(), new RoomDeploy { AutoScale = false });

            RoomViewDrawing c = View(drawing, "C");
            Assert.DoesNotContain(c.Symbols, y => y.Value("MA") == "D1");
            DeployPolyline outline = Assert.Single(c.Polylines, p => p.Source.Kind == "opening"); // không khuôn, không cánh mở
            Assert.True(outline.Closed && outline.Kind == DeployStroke.Visible && outline.Role == DeployLayers.Door);
            Assert.DoesNotContain(c.Lines, l => l.Source.Kind == "opening");

            drawing = RoomDeployRules.Build(Box(), new RoomDeploy { AutoScale = false, ShowOpeningCodes = true });
            Assert.Contains(View(drawing, "C").Symbols, y => y.Value("MA") == "D1");
            Assert.DoesNotContain(View(drawing, "A").Symbols, y => y.Value("MA") == "D1");
            Assert.DoesNotContain(View(drawing, "B").Symbols, y => y.Value("MA") == "D1" || y.Value("MA") == "S1");
        }

        [Fact]
        public void Per_Section_Toggles_And_Hidden_Options()
        {
            RoomDeployInput input = Box(withBeam: true);
            List<RoomDeployElevation> elevations = RoomDeployRules.DefaultElevations(RoomGeometry.Analyze(input.Room.Points));
            elevations[0].ShowDims = false;
            elevations[0].ShowOpenings = false;
            elevations[1].ShowBeams = false;
            var deploy = new RoomDeploy { AutoScale = false, Elevations = elevations, ShowOpeningCodes = false, ShowLevels = false, ShowTitles = false };

            RoomDeployDrawing drawing = RoomDeployRules.Build(input, deploy);

            RoomViewDrawing a = View(drawing, "A");
            Assert.Empty(a.Dims);
            Assert.DoesNotContain(a.Lines, l => l.Source.Kind == "opening");
            Assert.DoesNotContain(a.Polylines, p => p.Source.Kind == "opening");
            Assert.DoesNotContain(a.Symbols, y => y.Kind == DeploySymbolKinds.Level);
            Assert.Null(a.TitleBlock);
            Assert.DoesNotContain(View(drawing, "B").Hatches, h => h.Source.Id == "b1");
            Assert.NotEmpty(View(drawing, "C").Dims);
        }

        [Fact]
        public void Beam_Above_Ceiling_Is_Cut_With_Concrete_And_Source()
        {
            RoomViewDrawing b = View(RoomDeployRules.Build(Box(withBeam: true), new RoomDeploy { AutoScale = false }), "B");

            Assert.Contains(b.Hatches, h => h.Source.Id == "b1" && h.MaterialId == ConstructionMaterials.Concrete
                && Near(h.Outer.Min(p => p.Y), 2900) && Near(h.Outer.Max(p => p.Y), 3180) && h.Outer.Max(p => p.X) - h.Outer.Min(p => p.X) < 201);
            Assert.DoesNotContain(b.Dims, d => d.Vertical && d.Text == "100"); // không dim dầm (người dùng 25/11: "không cần dim dầm")
        }

        [Fact]
        public void Plan_Is_Built_From_Wall_Data_With_Dims_Tag_Marker_And_Edges()
        {
            RoomDeployInput input = Box();
            input.SymbolOf = id => DoorSymbol.Guess(id);
            RoomViewDrawing plan = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }).Views[0];

            Assert.Contains(plan.Lines, l => l.Kind == DeployStroke.Cut && l.Source.Kind == SolidKinds.Wall);
            Assert.Contains(plan.Lines, l => l.Source.Kind == "opening"); // ký hiệu cửa (cánh, cung)
            Assert.Contains(plan.Dims, d => d.Text == "3000"); // trái: không cửa → chi tiết = mặt tường · thông thủy
            Assert.Contains(plan.Dims, d => d.Text == "200");
            Assert.Contains(plan.Dims, d => d.Text == "4400");
            // Không lưới: chi tiết (có cửa D1) → tổng mặt ngoài — 2 hàng mỗi phía (24/11: bỏ hàng thông thủy riêng, chi tiết đã có mép trong).
            Assert.Equal(2, plan.Dims.Where(d => !d.Vertical && d.A.Y < plan.BodyMin.Y).Select(d => Math.Round(d.A.Y, 3)).Distinct().Count());
            Assert.Equal(2, plan.Dims.Where(d => d.Vertical && d.A.X < plan.BodyMin.X).Select(d => Math.Round(d.A.X, 3)).Distinct().Count());
            // Dim đủ 4 phía (người dùng 25/11): trên + phải cũng 2 hàng.
            Assert.Equal(2, plan.Dims.Where(d => !d.Vertical && d.A.Y > plan.BodyMax.Y).Select(d => Math.Round(d.A.Y, 3)).Distinct().Count());
            Assert.Equal(2, plan.Dims.Where(d => d.Vertical && d.A.X > plan.BodyMax.X).Select(d => Math.Round(d.A.X, 3)).Distinct().Count());
            DeploySymbol tag = plan.Symbols.Single(y => y.Kind == DeploySymbolKinds.RoomTag);
            Assert.Equal("PHÒNG NGỦ", tag.Value("TEN_PHONG"));
            Assert.Equal("12.00 m²", tag.Value("DIEN_TICH")); // cùng thuộc tính với tag mặt bằng gốc (24/11); tag v2 (25/11): chỉ diện tích
            Assert.Equal(2, tag.Attributes.Count); // tên + diện tích; cos mặt bằng là ký hiệu riêng (spec câu 23)
            Assert.Equal("Arial Bold", tag.Attributes[0].TextStyle); // tên đậm
            Assert.Equal(0.8 * tag.Attributes[0].Height, tag.Attributes[1].Height, 6); // diện tích 2,0 / tên 2,5 mm giấy
            // Cos mặt bằng (R2, 25/11): ký hiệu cos tròn chia 4 căn giữa DƯỚI tag, bấm → mini panel cos (nguồn level/plan).
            DeploySymbol planMark = plan.Symbols.Single(y => y.Kind == DeploySymbolKinds.Level);
            Assert.Equal(LevelMarkRules.Plan, planMark.Source.Id);
            Assert.Equal(2, planMark.Circles.Count);
            Assert.Equal("±0.000", planMark.Value(LevelMarkTemplates.CosTag));
            (Vector2 markMin, Vector2 markMax) = planMark.ScaledBounds();
            DeployAttribute cos = planMark.Attributes.Single(a => a.Tag == LevelMarkTemplates.CosTag);
            double cosCenter = cos.Position.X + (LevelMarkTemplates.TextWidth(cos.Value, cos.Height, cos.WidthFactor) / 2);
            Assert.Equal(tag.At.X, planMark.At.X + (cosCenter * planMark.Scale), 3); // CHỮ cos căn giữa dưới tag (28/11)
            double tagBottom = tag.At.Y + tag.Attributes.Min(x => x.Position.Y - (x.Height / 2));
            Assert.True(planMark.At.Y + markMax.Y < tagBottom); // nằm dưới dòng diện tích
            Assert.Equal("room", tag.Source.Kind);
            // Ba dòng tag không chồng nhau (người dùng 03/11).
            List<DeployAttribute> lines = tag.Attributes.OrderByDescending(x => x.Position.Y).ToList();
            for (int i = 1; i < lines.Count; i++)
            {
                Assert.True(lines[i - 1].Position.Y - (lines[i - 1].Height / 2) > lines[i].Position.Y + (lines[i].Height / 2));
            }

            // Ký hiệu hướng nhìn = cùng ký hiệu hình thoi 4 ô của mặt bằng gốc (24/11), không phải ký hiệu riêng của hình.
            Assert.DoesNotContain(plan.Symbols, y => y.Kind == DeploySymbolKinds.Marker);
            DeploySymbol marker = plan.Symbols.Single(y => y.Kind == DeploySymbolKinds.Elevation);
            Assert.Equal(new[] { "A", "B", "C", "D" }, marker.Attributes.Select(x => x.Value).Where(x => x.Length > 0).OrderBy(x => x));
            Assert.Equal(DeployMarkupRules.SourceKind, marker.Source.Kind); // cùng nguồn với ký hiệu mặt bằng gốc → cùng mini panel (AGENTS.md mục 31)
            Assert.Equal(DeployMarkupRules.ElevId, marker.Source.Id);
            Assert.Equal(50, marker.Scale); // block mm giấy × tỷ lệ hình
            Assert.Equal(4, plan.EdgeSegments.Count);
            Assert.Equal(new Vector2(2000, 1500), plan.ModelOrigin);
        }

        /// <summary>Box + lưới chữ nhật (trục 1 … 5 cách 3600 tại x = 0, trục A … D cách 3000 tại y = 0) + đủ 3 block nhóm của tầng (ADR-0022 B4).</summary>
        private static RoomDeployInput Grouped()
        {
            RoomDeployInput input = Box();
            input.Grid = TPArch.Core.Tests.Grids.GridTestData.Rectangle();
            input.GroupBlocks = new List<string> { GroupBlockGroups.Walls, GroupBlockGroups.Grid, GroupBlockGroups.Furniture };
            var bed = new DeployFurniture { Id = "f1", Name = "Giường" };
            bed.Footprint.AddRange(new[] { new Vector2(1000, 500), new Vector2(3000, 500), new Vector2(3000, 2500), new Vector2(1000, 2500) });
            bed.Position = new Vector2(2000, 1500);
            input.Furniture.Add(bed);
            return input;
        }

        [Fact]
        public void Grouped_Plan_Inserts_Group_Blocks_Clipped_By_Room_Boundary()
        {
            RoomViewDrawing plan = RoomDeployRules.Build(Grouped(), new RoomDeploy { AutoScale = false }).Views[0];

            Assert.Equal(new[] { GroupBlockGroups.Walls, GroupBlockGroups.Grid, GroupBlockGroups.Furniture }, plan.Groups);
            Assert.NotNull(plan.Clip);
            Assert.True(plan.Clip!.Closed);
            // Đường bao = mặt ngoài tường (200) + 6 mm giấy × 50 = 500 quanh lòng phòng 4000 × 3000 (cục bộ: tâm phòng là gốc).
            List<Vector2> path = DeployMarkupRules.Flatten(plan.Clip, 1);
            Assert.Equal(-2500, path.Min(p => p.X), 0);
            Assert.Equal(2500, path.Max(p => p.X), 0);
            Assert.Equal(-2000, path.Min(p => p.Y), 0);
            Assert.Equal(2000, path.Max(p => p.Y), 0);
            // Tường / cột / đồ nằm trong block → nét chỉ để xem trước, không chèn lại đồ.
            Assert.All(plan.Lines.Where(l => l.Source.Kind == SolidKinds.Wall || l.Source.Kind == "opening"), l => Assert.True(l.PreviewOnly));
            Assert.All(plan.Hatches, h => Assert.True(h.PreviewOnly));
            Assert.Empty(plan.Blocks);
            Assert.Single(plan.Footprints);
        }

        [Fact]
        public void Grouped_Plan_Without_Grid_Or_Furniture_Template_Skips_Those_Groups()
        {
            RoomDeployInput input = Grouped();
            input.Grid = null;
            var deploy = new RoomDeploy { AutoScale = false };
            deploy.PlanTemplateIds.Add("t1");

            RoomDeployDrawing drawing = RoomDeployRules.Build(input, deploy, new[] { ("t1", "Lát sàn") });

            Assert.Equal(new[] { GroupBlockGroups.Walls, GroupBlockGroups.Furniture }, drawing.Views[0].Groups);
            RoomViewDrawing floor = drawing.Views.Single(v => v.Kind == RoomViewDrawing.ScenarioKind);
            Assert.Equal(new[] { GroupBlockGroups.Walls }, floor.Groups);
            Assert.NotNull(floor.Clip);
        }

        [Fact]
        public void Grouped_Plan_Spaces_Boundary_Dims_And_Bubbles_By_D()
        {
            RoomViewDrawing plan = RoomDeployRules.Build(Grouped(), new RoomDeploy { AutoScale = false }).Views[0];
            double d = RoomDeployRules.LayerSpacingPaper * 50;
            double boundaryBottom = DeployMarkupRules.Flatten(plan.Clip!, 1).Min(p => p.Y);

            // Hàng dim dưới: hàng 1 cách đường bao 1d, mỗi hàng sau +1d.
            List<double> rows = plan.Dims.Where(x => !x.Vertical && x.A.Y < plan.BodyMin.Y).Select(x => Math.Round(x.A.Y, 3)).Distinct().OrderByDescending(y => y).ToList();
            Assert.True(rows.Count >= 2);
            for (int i = 0; i < rows.Count; i++)
            {
                Assert.Equal(boundaryBottom - (d * (i + 1)), rows[i], 3);
            }

            // Trục dọc: đoạn từ đường bao ra đầu nét, đầu nét cách hàng dim ngoài cùng ½d (24/11); trong đường bao không vẽ (nằm trong block TRUC).
            List<DeployLine> vertical = plan.Lines.Where(l => l.Kind == DeployStroke.Axis && Math.Abs(l.Line.Start.X - l.Line.End.X) < 1e-6
                && Math.Max(l.Line.Start.Y, l.Line.End.Y) <= boundaryBottom + 1e-3).ToList(); // đoạn phía bóng (phía trên: đoạn qua hàng dim trên — 25/11)
            Assert.Equal(2, vertical.Count); // trục 1 (x = 0) và 2 (x = 3600) cắt đường bao −500 … 4500
            foreach (DeployLine axis in vertical)
            {
                double top = Math.Max(axis.Line.Start.Y, axis.Line.End.Y);
                double bottom = Math.Min(axis.Line.Start.Y, axis.Line.End.Y);
                Assert.Equal(boundaryBottom, top, 3);
                Assert.Equal(rows.Last() - (d / 2), bottom, 3);
            }

            Assert.Equal(plan.Lines.Count(l => l.Kind == DeployStroke.Axis) / 2, plan.Symbols.Count(y => y.Kind == DeploySymbolKinds.GridBubble)); // mỗi trục: đoạn phía bóng + đoạn phía đối diện
        }

        [Fact]
        public void Grouped_Plan_Border_Is_The_Clip_Drawn_Like_Plan_Box_And_Replaces_Outer_Frame()
        {
            var deploy = new RoomDeploy { AutoScale = false };
            deploy.Frame.Style = DeployFrameStyles.Rounded; // viền bao TK11 — theo block nhóm không dùng (dim / bóng nằm ngoài viền)
            deploy.Markup.Line.WidthPaper = 0.4;
            deploy.Markup.Line.Layer = "A-VIEN";
            deploy.Markup.Line.Linetype = "DASHED2";
            deploy.Markup.Line.LinetypeScale = 50;
            RoomDeployInput input = Grouped();
            input.MarkupScale = 100;

            RoomViewDrawing plan = RoomDeployRules.Build(input, deploy).Views[0];

            Assert.Null(plan.Frame);
            DeployPolyline border = plan.Polylines.Single(p => p.Source.Kind == RoomDeployRules.BorderSourceKind);
            Assert.Equal(DeployStroke.Frame, border.Kind);
            Assert.True(border.Closed);
            Assert.Equal(plan.Clip!.Points, border.Points);
            Assert.Equal(plan.Clip.Bulges, border.Bulges);
            Assert.Equal(0.4 * 50, border.Width, 6); // độ dày mm giấy × tỷ lệ hình (1:50)
            Assert.Equal("A-VIEN", border.Line!.Layer);
            Assert.Equal("DASHED2", border.Line.Linetype);
            Assert.Equal(25, border.Line.LinetypeScale, 6); // tỉ lệ nét tay 50 ở 1:100 → 25 ở 1:50
            Assert.Equal(50, deploy.Markup.Line.LinetypeScale); // không đổi nét đứt gốc

            // Thứ tự từ tường ra: viền → các hàng dim → bóng trục.
            double borderBottom = DeployMarkupRules.Flatten(border, 1).Min(p => p.Y);
            Assert.All(plan.Dims.Where(d => !d.Vertical && d.A.Y < plan.BodyMin.Y), d => Assert.True(d.A.Y < borderBottom));
            double lowestDim = plan.Dims.Where(d => !d.Vertical).Min(d => d.A.Y);
            Assert.All(plan.Symbols.Where(y => y.Kind == DeploySymbolKinds.GridBubble && Math.Abs(y.At.X) < 3000 && y.At.Y < borderBottom), y => Assert.True(y.At.Y < lowestDim));
        }

        [Fact]
        public void Drawn_Plan_Is_Cut_By_Markup_Boundary_With_Border_Then_Dims_Then_Bubbles()
        {
            RoomDeployInput input = Box();
            input.Grid = TPArch.Core.Tests.Grids.GridTestData.Rectangle();

            RoomViewDrawing plan = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }).Views[0];

            Assert.Null(plan.Clip); // tầng chưa đóng block: vẽ nét, không XCLIP
            DeployPolyline border = plan.Polylines.Single(p => p.Source.Kind == RoomDeployRules.BorderSourceKind);
            List<Vector2> path = DeployMarkupRules.Flatten(border, 1);
            Assert.Equal(-2500, path.Min(p => p.X), 0); // mặt ngoài tường 200 + 6 mm giấy × 50
            // Nét tường / cửa không ra ngoài viền (cắt theo đường bao, kể cả góc bo).
            Assert.All(plan.Lines.Where(l => l.Kind != DeployStroke.Axis), l =>
            {
                Vector2 mid = (l.Line.Start + l.Line.End) / 2;
                Assert.True(PolygonClip.Contains(path, mid) || DistanceToPath(path, mid) < 2);
            });
            double borderBottom = path.Min(p => p.Y);
            List<double> rows = plan.Dims.Where(d => !d.Vertical && d.A.Y < plan.BodyMin.Y).Select(d => Math.Round(d.A.Y, 3)).Distinct().OrderByDescending(y => y).ToList();
            double d0 = RoomDeployRules.LayerSpacingPaper * 50;
            Assert.Equal(2, rows.Count); // chi tiết + trục (2 trục)
            Assert.Equal(2, plan.Dims.Where(d => !d.Vertical && d.A.Y > plan.BodyMax.Y).Select(d => Math.Round(d.A.Y, 3)).Distinct().Count()); // phía trên cũng vậy (25/11)
            Assert.Equal(borderBottom - d0, rows[0], 3);
            Assert.Equal(borderBottom - (2 * d0), rows[1], 3);
            // Trục vẽ cả trong viền (không có block TRUC), đầu nét cách hàng dim ngoài cùng ½d.
            List<DeployLine> vertical = plan.Lines.Where(l => l.Kind == DeployStroke.Axis && Math.Abs(l.Line.Start.X - l.Line.End.X) < 1e-6).ToList();
            Assert.Equal(2, vertical.Count);
            Assert.All(vertical, l => Assert.Equal(rows[1] - (d0 / 2), Math.Min(l.Line.Start.Y, l.Line.End.Y), 3));
            Assert.All(vertical, l => Assert.True(Math.Max(l.Line.Start.Y, l.Line.End.Y) > 1500));
        }

        [Fact]
        public void Section_Dims_Follow_Common_Rows_With_Shared_Bubbles_Half_Spacing_Out()
        {
            RoomDeployInput input = Box();
            input.Grid = TPArch.Core.Tests.Grids.GridTestData.Rectangle();

            RoomDeployDrawing drawing = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false });
            RoomViewDrawing a = View(drawing, "A");

            double d0 = RoomDeployRules.LayerSpacingPaper * drawing.Scale;
            List<DeployLine> axes = a.Lines.Where(l => l.Kind == DeployStroke.Axis && Near(l.Line.Start.X, l.Line.End.X, 1e-6)).ToList(); // trục đứng (bỏ trục cao độ)
            Assert.NotEmpty(axes);
            // Bóng = block bóng dùng chung với lưới (AGENTS.md mục 31), không còn vòng tròn + chữ rời.
            Assert.Equal(axes.Count, a.Symbols.Count(y => y.Kind == DeploySymbolKinds.GridBubble));
            Assert.DoesNotContain(a.Texts, t => axes.Any(l => Near(t.At.X, l.Line.Start.X, 1e-6)) && t.At.Y < a.BodyMin.Y);

            // Hàng dưới: chi tiết → trục (2 trục → bỏ tổng); hàng 1 cách hình 1d.
            List<double> rows = a.Dims.Where(d => !d.Vertical && d.A.Y < a.BodyMin.Y).Select(d => Math.Round(d.A.Y, 3)).Distinct().OrderByDescending(y => y).ToList();
            List<double> axisXs = axes.Select(l => l.Line.Start.X).OrderBy(x => x).ToList();
            Assert.Equal(axisXs.Count > 2 ? 3 : 2, rows.Count);
            double borderBottom = a.Polylines.Single(p => p.Source.Kind == RoomDeployRules.BorderSourceKind).Points.Min(p => p.Y);
            Assert.Equal(borderBottom - d0, rows[0], 3);
            List<DimLine> axisRow = a.Dims.Where(d => !d.Vertical && Near(d.A.Y, rows[1], 1e-3)).ToList();
            Assert.Equal(axisXs.First(), axisRow.Min(d => Math.Min(d.A.X, d.B.X)), 3);
            Assert.Equal(axisXs.Last(), axisRow.Max(d => Math.Max(d.A.X, d.B.X)), 3);

            // Đầu nét trục cách hàng dim ngoài cùng ½d, bóng ngoài đầu nét.
            Assert.All(axes, l => Assert.Equal(rows.Last() - (d0 / 2), Math.Min(l.Line.Start.Y, l.Line.End.Y), 3));
            Assert.All(a.Symbols.Where(y => y.Kind == DeploySymbolKinds.GridBubble), y => Assert.True(y.At.Y < rows.Last() - (d0 / 2)));
        }

        [Fact]
        public void Section_Through_Window_Wall_Shows_Gap_And_Cut_Lintel()
        {
            // Đường cắt mặt cắt B / D ở giữa phòng (x = 2000) đi qua cửa sổ S1 (x 1400…2600, bậu 900, cao 1400) của tường trên (24/11: "mặt bằng có cửa / lỗ trống nhưng mặt
            // cắt không thấy, thiếu đà lanh tô"): tường cắt hở 900…2300, lanh tô bê tông 2300…2400 (mặc định cao 100, 25/11) trên layer kết cấu.
            RoomDeployInput boxInput = Box();
            RoomDeployDrawing drawing = RoomDeployRules.Build(boxInput, new RoomDeploy { AutoScale = false });
            List<RoomViewDrawing> cutting = drawing.Views.Where(v => v.Kind == RoomViewDrawing.ElevationKind
                && v.Hatches.Any(h => h.Source.Kind == RoomDeployRules.LintelSourceKind && h.MaterialId == ConstructionMaterials.Concrete)).ToList();
            Assert.NotEmpty(cutting);
            RoomViewDrawing view = cutting[0];
            DeployHatch lintel = view.Hatches.First(h => h.Source.Kind == RoomDeployRules.LintelSourceKind && h.MaterialId == ConstructionMaterials.Concrete);
            Assert.Equal(2300, lintel.Outer.Min(p => p.Y), 6);
            Assert.Equal(2400, lintel.Outer.Max(p => p.Y), 6);
            Assert.Contains(boxInput.Walls, w => (w.Openings ?? new List<WallOpening>()).Any(o => o.Id == lintel.Source.Id)); // lanh tô mang mã cửa → bấm mở mini panel lanh tô (R5)
            Assert.Contains(view.Strokes(), l => l.Role == DeployLayers.Beam && l.Source.Kind == RoomDeployRules.LintelSourceKind);
            double lx0 = lintel.Outer.Min(p => p.X);
            double lx1 = lintel.Outer.Max(p => p.X);
            // Không nét lõi tường nào đi qua giữa lỗ (y = 1600) ở chỗ cắt cửa sổ.
            Assert.DoesNotContain(view.Strokes(), l => l.Source.Kind == SolidKinds.Wall && l.Kind == DeployStroke.Cut && Math.Abs(l.Line.Start.X - l.Line.End.X) < 1e-6
                && l.Line.Start.X >= lx0 - 1e-6 && l.Line.Start.X <= lx1 + 1e-6 && Math.Min(l.Line.Start.Y, l.Line.End.Y) < 1600 && Math.Max(l.Line.Start.Y, l.Line.End.Y) > 1600);
        }

        [Fact]
        public void Partner_Column_Hatch_Is_Preview_Only_Fill_Lives_In_Base_Block()
        {
            // 28/11: cột nền đối tác = khối cột (mặt cắt cắt cột); trên mặt bằng phòng tô cột nằm TRONG block nền ("hatch cột lại nằm ngoài block") → hatch tool chỉ xem trước; cột ngoài đường bao không vẽ.
            RoomDeployInput input = Box();
            input.PartnerBase = true;
            var inside = new List<Vector2> { new Vector2(-100, 2700), new Vector2(300, 2700), new Vector2(300, 3100), new Vector2(-100, 3100) };
            var outside = new List<Vector2> { new Vector2(9000, 9000), new Vector2(9400, 9000), new Vector2(9400, 9400), new Vector2(9000, 9400) };
            input.Solids.Add(new SectionSolid(SolidKinds.Column, inside, 0, 3300).From(SolidKinds.Column, "nen:col:0"));
            input.Solids.Add(new SectionSolid(SolidKinds.Column, outside, 0, 3300).From(SolidKinds.Column, "nen:col:1"));

            RoomViewDrawing plan = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }).Views[0];

            DeployHatch column = Assert.Single(plan.Hatches, h => h.Source.Kind == SolidKinds.Column);
            Assert.True(column.PreviewOnly);
            Assert.Equal("nen:col:0", column.Source.Id);
            Assert.Equal(ConstructionMaterials.Concrete, column.MaterialId);
        }

        [Fact]
        public void Plan_On_The_Master_File_Inserts_The_Normalized_Xref_Clipped_And_Keeps_Furniture_Of_The_Master_File()
        {
            // X5 (spec xref-normalize "Triển khai trên file tổng"): tường / cửa / cột nằm trong xref → mặt bằng = bản chèn xref cắt theo đường bao; đồ nội thất ở file tổng
            // (không nằm trong xref — câu 9) vẫn chèn lại như phòng thường.
            RoomDeployInput input = Box();
            input.Xrefs = new List<string> { "MB_T1", "mb_t1" };
            var bed = new DeployFurniture { Id = "f1", Name = "Giường" };
            bed.Footprint.AddRange(new[] { new Vector2(1000, 500), new Vector2(3000, 500), new Vector2(3000, 2500), new Vector2(1000, 2500) });
            bed.Position = new Vector2(2000, 1500);
            input.Furniture.Add(bed);

            RoomViewDrawing plan = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }).Views[0];

            Assert.Equal(new[] { GroupBlockGroups.Xref("MB_T1") }, plan.Groups);
            Assert.NotNull(plan.Clip);
            Assert.All(plan.Lines.Where(l => l.Source.Kind == SolidKinds.Wall || l.Source.Kind == "opening"), l => Assert.True(l.PreviewOnly));
            Assert.All(plan.Hatches.Where(h => h.Source.Kind == SolidKinds.Wall), h => Assert.True(h.PreviewOnly));
            Assert.Equal("f1", Assert.Single(plan.Blocks).Source.Id);
        }

        [Fact]
        public void Ceiling_Plan_On_An_Xref_Is_Drawn_From_Data_Without_The_Partner_Furniture()
        {
            // 02/12: xref chứa cả đồ / chữ / dim của đối tác, không tắt riêng được → hình không có đồ vẽ nét từ dữ liệu như phòng tool vẽ; mặt bằng chính vẫn là xref cắt.
            RoomDeployInput input = Box();
            input.Xrefs = new List<string> { "MB_T1" };
            var deploy = new RoomDeploy { AutoScale = false };
            deploy.PlanTemplateIds.Add("t1");

            RoomDeployDrawing drawing = RoomDeployRules.Build(input, deploy, new[] { ("t1", "Mặt bằng trần") });

            Assert.Equal(new[] { GroupBlockGroups.Xref("MB_T1") }, drawing.Views[0].Groups);
            RoomViewDrawing ceiling = drawing.Views.Single(v => v.Kind == RoomViewDrawing.ScenarioKind);
            Assert.Empty(ceiling.Groups);
            Assert.Null(ceiling.Clip);
            Assert.Contains(ceiling.Lines, l => l.Source.Kind == SolidKinds.Wall && !l.PreviewOnly);
        }

        [Fact]
        public void Partner_Plan_Inserts_Walls_And_Furniture_Blocks_Separately()
        {
            // C1a (spec deploy-components, người dùng chọn "2 block như mô hình"): block tường + cột + cửa và block đồ đạc riêng.
            RoomDeployInput input = Box();
            input.PartnerBase = true;

            RoomViewDrawing plan = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }).Views[0];

            Assert.Contains(GroupBlockGroups.PartnerBase, plan.Groups);
            Assert.Contains(GroupBlockGroups.PartnerFurniture, plan.Groups);
        }

        [Fact]
        public void Remove_Duplicate_Lines_Keeps_One_And_Heavier_Strokes()
        {
            // 28/11: "nghiêm cấm tool tạo ra các nét trùng nhau" — nét thấy chồng 3 lần → 1; nét mảnh nằm trên cạnh khối cắt → bỏ; nét cắt (đậm) trên cạnh mảnh → giữ.
            var view = new RoomViewDrawing();
            for (int i = 0; i < 3; i++)
            {
                view.Lines.Add(new DeployLine(new Segment2(new Vector2(500, 0), new Vector2(500, 2800)), DeployStroke.Visible, new DeploySource(SolidKinds.Wall, "w" + i)));
            }

            var block = new DeployPolyline { Closed = true, Kind = DeployStroke.Cut };
            block.Points.AddRange(new[] { new Vector2(0, 0), new Vector2(200, 0), new Vector2(200, 2800), new Vector2(0, 2800) });
            block.Bulges.AddRange(new[] { 0.0, 0, 0, 0 });
            view.Polylines.Add(block);
            var thinLayer = new DeployPolyline { Closed = true, Kind = DeployStroke.Thin };
            thinLayer.Points.AddRange(new[] { new Vector2(200, -10), new Vector2(4000, -10), new Vector2(4000, 0), new Vector2(200, 0) });
            thinLayer.Bulges.AddRange(new[] { 0.0, 0, 0, 0 });
            view.Polylines.Add(thinLayer);
            view.Lines.Add(new DeployLine(new Segment2(new Vector2(200, 1000), new Vector2(200, 2000)), DeployStroke.Thin)); // nằm trên cạnh khối cắt
            view.Lines.Add(new DeployLine(new Segment2(new Vector2(200, 0), new Vector2(4000, 0)), DeployStroke.Cut)); // mặt sàn: đậm hơn cạnh lớp gạch

            RoomDeployRules.RemoveDuplicateLines(view);

            Assert.Single(view.Lines, l => l.Kind == DeployStroke.Visible);
            Assert.DoesNotContain(view.Lines, l => l.Kind == DeployStroke.Thin);
            Assert.Single(view.Lines, l => l.Kind == DeployStroke.Cut);
        }

        [Fact]
        public void Section_Cut_Components_Are_Closed_Polylines_Without_Duplicate_Lines()
        {
            // 28/11: "đối tượng vẽ ra phải là polyline kín, chứ không phải các nét rời này" — tường / sàn cắt = polyline kín, mang nguồn + layer; không nét rời nào trùng nhau.
            RoomDeployInput input = Box();
            RoomViewDrawing a = View(RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }), "A");

            Assert.Contains(a.Polylines, p => p.Closed && p.Kind == DeployStroke.Cut && p.Source.Kind == SolidKinds.Wall && p.Points.Count == 4);
            Assert.Contains(a.Polylines, p => p.Closed && p.Role == DeployLayers.Slab);
            Assert.DoesNotContain(a.Lines, l => l.Source.Kind == SolidKinds.Wall && l.Kind == DeployStroke.Cut); // không còn 4 nét rời của khối tường
            List<DeployLine> lines = a.Lines.Where(l => l.Kind != DeployStroke.Axis).ToList();
            for (int i = 0; i < lines.Count; i++)
            {
                for (int j = i + 1; j < lines.Count; j++)
                {
                    bool same = (lines[i].Line.Start.DistanceTo(lines[j].Line.Start) < 0.5 && lines[i].Line.End.DistanceTo(lines[j].Line.End) < 0.5)
                        || (lines[i].Line.Start.DistanceTo(lines[j].Line.End) < 0.5 && lines[i].Line.End.DistanceTo(lines[j].Line.Start) < 0.5);
                    Assert.False(same, $"nét trùng: {lines[i].Kind} / {lines[j].Kind}");
                }
            }

            // Thứ tự vữa → gạch → bê tông: polyline bê tông (sàn) đứng sau polyline tường.
            int lastWall = a.Polylines.FindLastIndex(p => p.Source.Kind == SolidKinds.Wall && p.Kind == DeployStroke.Cut);
            int firstSlab = a.Polylines.FindIndex(p => p.Role == DeployLayers.Slab);
            Assert.True(firstSlab > lastWall);
        }

        [Fact]
        public void Legacy_Border_Layer_Name_Means_Standard_Layer()
        {
            // 28/11: "lấy layer trong bảng thiết lập làm mặc định nét đứt bao phòng" — tên cũ TPA_TK_VIEN (nhớ trên máy) = mặc định (rỗng → layer viền của ⚙ Tiêu chuẩn).
            DeployLineStyle style = TPArch.Core.Persistence.JsonCodec.Deserialize<DeployLineStyle>("{\"layer\":\"TPA_TK_VIEN\",\"linetype\":\"HIDDEN\"}");
            Assert.Equal(string.Empty, style.Layer);
            Assert.Equal("A_Custom", TPArch.Core.Persistence.JsonCodec.Deserialize<DeployLineStyle>("{\"layer\":\"A_Custom\"}").Layer);
        }

        [Fact]
        public void Cut_Brick_Wall_Without_Drawing_Material_Uses_Builtin_Hatch()
        {
            // Tường suy từ nền đối tác (28/11 — "mất hatch"): hatch gạch theo mã dùng sẵn khi bản vẽ chưa khai vật liệu.
            RoomDeployInput input = Box();
            foreach (Wall wall in input.Walls)
            {
                wall.Hatch = true;
                wall.MaterialId = ConstructionMaterials.Brick;
            }

            input.Materials.Clear();
            RoomViewDrawing a = View(RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }), "A");

            Assert.Contains(a.Hatches, h => h.MaterialId == ConstructionMaterials.Brick && h.Pattern == "ANSI31" && h.Source.Kind == SolidKinds.Wall);
        }

        [Fact]
        public void Section_Window_Has_Bottom_Lintel_Unless_Turned_Off()
        {
            // Spec deploy-components câu 4: cửa sổ mặc định đà lanh tô trên + dưới (cùng cao lanh tô của bản vẽ); tắt đà dưới ở cửa → bỏ.
            RoomDeployInput input = Box();
            input.Walls[0].Openings[0].Station = 2100;
            input.Solids = input.Walls.SelectMany(SectionSolids.FromWall).ToList();
            input.Openings = RoomDeployRules.Openings(input.Room, input.Walls);
            bool Lintel(DeployHatch h) => h.Source.Kind == RoomDeployRules.LintelSourceKind && h.MaterialId == ConstructionMaterials.Concrete;
            RoomViewDrawing view = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }).Views.First(v => v.Kind == RoomViewDrawing.ElevationKind && v.Hatches.Any(Lintel));

            Assert.Contains(view.Hatches, h => Lintel(h) && h.Outer.Max(p => p.Y) <= 900 + 1e-6 && h.Outer.Min(p => p.Y) > 0); // đà dưới bậu 900
            Assert.Contains(view.Hatches, h => Lintel(h) && h.Outer.Min(p => p.Y) >= 2300 - 1e-6); // đà trên

            WallOpening window = input.Walls.SelectMany(w => w.Openings).First(o => o.SillHeight > 1);
            window.LintelBottom = false;
            view = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }).Views.First(v => v.Kind == RoomViewDrawing.ElevationKind && v.Key == view.Key);
            Assert.DoesNotContain(view.Hatches, h => Lintel(h) && h.Outer.Max(p => p.Y) <= 900 + 1e-6);
        }

        [Fact]
        public void Section_Through_Window_And_Door_Draws_Frame_Glass_Leaf_And_Dims_Sill_Head()
        {
            // 25/11 (ảnh thử: tường cắt qua cửa sổ chỉ thấy khoảng trống): cửa sổ bị cắt → khung + nét kính 900…2300; cửa đi (dời D1 về tâm x = 2000) → khuôn trên + cánh đóng;
            // bậu / đầu cửa sổ vào hàng dim chi tiết đứng. Mọi nét lên layer cửa.
            RoomDeployInput input = Box();
            input.Walls[0].Openings[0].Station = 2100;
            input.Solids = input.Walls.SelectMany(SectionSolids.FromWall).ToList();
            input.Openings = RoomDeployRules.Openings(input.Room, input.Walls);
            RoomDeployDrawing drawing = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false });
            RoomViewDrawing view = drawing.Views.First(v => v.Kind == RoomViewDrawing.ElevationKind
                && v.Hatches.Any(h => h.Source.Kind == RoomDeployRules.LintelSourceKind && h.MaterialId == ConstructionMaterials.Concrete));

            List<(Segment2 Line, DeployStroke Kind)> cut = DoorSegments(view);
            bool Vertical((Segment2 Line, DeployStroke Kind) l, double y0, double y1) => Near(l.Line.Start.X, l.Line.End.X, 1e-6)
                && Near(Math.Min(l.Line.Start.Y, l.Line.End.Y), y0, 1e-6) && Near(Math.Max(l.Line.Start.Y, l.Line.End.Y), y1, 1e-6);
            Assert.All(view.Polylines.Where(p => p.Source.Kind == "opening" && p.Kind == DeployStroke.Cut), p => Assert.True(p.Closed)); // khung / khuôn / cánh cắt = polyline kín
            Assert.Contains(cut, l => l.Kind == DeployStroke.Thin && Vertical(l, 900, 2300)); // kính cửa sổ
            Assert.Contains(cut, l => l.Kind == DeployStroke.Cut && Vertical(l, 900, 2300)); // khung cửa sổ
            Assert.Contains(cut, l => l.Kind == DeployStroke.Cut && Vertical(l, 2150, 2200)); // khuôn trên cửa đi (cao 50)
            Assert.Contains(cut, l => l.Kind == DeployStroke.Cut && Vertical(l, 10, 2150)); // cánh đóng

            List<double> dimYs = view.Dims.Where(d => d.Vertical).SelectMany(d => new[] { d.A.Y, d.B.Y }).ToList();
            Assert.Contains(dimYs, y => Near(y, 900, 1e-6));
            Assert.Contains(dimYs, y => Near(y, 2300, 1e-6));
        }

        private static DoorSample SampleOf(string view, params (double X0, double Y0, double X1, double Y1)[] rects) =>
            DoorSamples.Normalize(view, rects.Select(r => DoorSampleShape.Curve(new[]
            {
                new BulgePoint(new Vector2(r.X0, r.Y0), 0), new BulgePoint(new Vector2(r.X1, r.Y0), 0), new BulgePoint(new Vector2(r.X1, r.Y1), 0), new BulgePoint(new Vector2(r.X0, r.Y1), 0),
            }, true)))!;

        [Fact]
        public void Door_With_Elevation_Sample_Is_Its_Named_Block_Stretched_To_The_Opening()
        {
            // spec door-views.md (DV2): cửa có mẫu mặt đứng → block TPA_CUA_<mã>_MD thay biên dạng mặc định; mẫu 1000 × 2100 khuôn 50 giãn về 900 × 2200, khuôn vẫn 50.
            RoomDeployInput input = Box();
            WallOpening door = input.Walls[0].Openings[0];
            DoorSample sample = SampleOf(DoorViewKind.Elevation, (0, 0, 1000, 2100), (50, 0, 950, 2050));
            sample.ForWidth = 900;
            sample.ForHeight = 2200;
            door.Style.SetSample(DoorViewKind.Elevation, sample);
            input.Openings = RoomDeployRules.Openings(input.Room, input.Walls);

            RoomViewDrawing c = View(RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }), "C");

            Assert.DoesNotContain(c.Polylines, p => p.Source.Kind == "opening");
            DeployDoorBlock block = Assert.Single(c.DoorBlocks);
            Assert.Equal("TPA_CUA_D1_MD", block.Name);
            Assert.Equal(door.Id, block.Source.Id);
            Assert.Equal(2, block.Polylines.Count);
            Assert.All(block.Polylines, p => Assert.Equal(DeployStroke.Visible, p.Kind));
            Assert.Equal(900, block.Polylines[0].Points.Max(p => p.X) - block.Polylines[0].Points.Min(p => p.X), 6);
            Assert.Equal(2200, block.Polylines[0].Points.Max(p => p.Y), 6);
            Assert.Equal(850, block.Polylines[1].Points.Max(p => p.X), 6); // khuôn phải vẫn 50
            Assert.Equal(0, block.Position.Y, 6); // đáy mẫu trên sàn

            door.Width = 1000; // cửa khác cỡ lúc gán mẫu → block riêng có hậu tố cỡ
            input.Openings = RoomDeployRules.Openings(input.Room, input.Walls);
            Assert.Equal("TPA_CUA_D1_MD_1000x2200", Assert.Single(View(RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }), "C").DoorBlocks).Name);
        }

        [Fact]
        public void Door_Elevation_Sample_Is_Mirrored_When_The_Hinge_Shows_On_The_Right()
        {
            RoomDeployInput input = Box();
            WallOpening door = input.Walls[0].Openings[0];
            door.Style.SetSample(DoorViewKind.Elevation, SampleOf(DoorViewKind.Elevation, (0, 0, 900, 2200)));
            input.Openings = RoomDeployRules.Openings(input.Room, input.Walls);
            DeployDoorBlock first = Assert.Single(View(RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }), "C").DoorBlocks);

            door.Hinge = door.Hinge == OpeningHinge.End ? OpeningHinge.Start : OpeningHinge.End;
            input.Openings = RoomDeployRules.Openings(input.Room, input.Walls);
            DeployDoorBlock flipped = Assert.Single(View(RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }), "C").DoorBlocks);

            Assert.NotEqual(first.Mirror, flipped.Mirror);
            Assert.Equal(900, Math.Abs(flipped.Position.X - first.Position.X), 6); // gốc chèn sang mép kia của ô cửa
        }

        [Fact]
        public void Section_Through_A_Door_With_Section_Sample_Inserts_Its_Block_At_The_Swing_Face()
        {
            // Mẫu mặt cắt sâu 60 (khuôn) giữ chiều sâu, áp sát mặt tường phía cửa mở (câu 5); không còn khuôn / cánh mặc định của cửa đó.
            RoomDeployInput input = Box();
            WallOpening door = input.Walls[0].Openings[0];
            door.Station = 2100;
            door.Style.SetSample(DoorViewKind.Section, SampleOf(DoorViewKind.Section, (0, 0, 60, 2100), (0, 2050, 60, 2100)));
            input.Solids = input.Walls.SelectMany(SectionSolids.FromWall).ToList();
            input.Openings = RoomDeployRules.Openings(input.Room, input.Walls);
            RoomViewDrawing view = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }).Views
                .First(v => v.Kind == RoomViewDrawing.ElevationKind && v.DoorBlocks.Any(b => b.Name == "TPA_CUA_D1_MC"));

            DeployDoorBlock block = view.DoorBlocks.Single(b => b.Name == "TPA_CUA_D1_MC");
            Assert.All(block.Polylines, p => Assert.Equal(DeployStroke.Cut, p.Kind));
            Assert.Equal(2200, block.Polylines.Max(p => p.Points.Max(q => q.Y)), 6); // giãn theo cao cửa 2200
            Assert.Equal(60, block.Polylines[0].Points.Max(q => q.X) - block.Polylines[0].Points.Min(q => q.X), 6); // chiều sâu giữ 60
            Assert.DoesNotContain(view.Polylines, p => p.Source.Kind == "opening" && p.Source.Id == door.Id); // không khuôn / cánh mặc định (lanh tô vẫn có)

            door.Style.DepthPlacement = DoorDepthPlacement.Other; // sát mặt kia: tường 200 − mẫu 60 = lùi 140
            RoomViewDrawing other = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }).Views.First(v => v.Key == view.Key);
            Assert.Equal(140, Math.Abs(other.DoorBlocks.Single(b => b.Name == "TPA_CUA_D1_MC").Position.X - block.Position.X), 6);
        }

        [Fact]
        public void Cut_Opening_Shapes_Window_Frame_Glass_Door_Head_Leaf()
        {
            List<(List<Vector2> Rect, DeployStroke Kind)> window = RoomDeployRules.CutOpeningShapes(0, 200, 900, 2300, window: true);
            Assert.Equal(2, window.Count);
            Assert.Equal(70, window[0].Rect.Min(p => p.X), 6); // khung sâu 60 giữa lõi
            Assert.Equal(130, window[0].Rect.Max(p => p.X), 6);
            Assert.Equal(2, window[1].Rect.Count); // nét kính
            Assert.Equal(100, window[1].Rect[0].X, 6);

            List<(List<Vector2> Rect, DeployStroke Kind)> door = RoomDeployRules.CutOpeningShapes(0, 110, 0, 2200, window: false);
            Assert.Equal(2, door.Count);
            Assert.Equal(100, door[0].Rect.Max(p => p.X) - door[0].Rect.Min(p => p.X), 6); // khuôn sâu tối đa 100 (tường 110)
            Assert.Equal(2150, door[0].Rect.Min(p => p.Y), 6);
            Assert.Equal(40, door[1].Rect.Max(p => p.X) - door[1].Rect.Min(p => p.X), 6); // cánh dày 40

            Assert.Empty(RoomDeployRules.CutOpeningShapes(0, 0.5, 0, 2200, window: false));
        }

        [Fact]
        public void Section_Column_Flush_With_Wall_Adds_No_Seen_Edges_Protruding_One_Does()
        {
            // Ảnh thử 13/12 (mặt cắt C — "không khớp nét với mặt bằng"): cột 600 × 200 nằm trong tường trên (lõi y 3000…3200), mặt cột lệch mặt tường 10 mm (nét mặt bằng vẽ chưa
            // chuẩn) → không thêm nét thấy đứng nào; cột nhô 150 vào phòng → có mép thấy.
            static List<(double X, double Y0, double Y1)> Edges(RoomDeployInput input) => RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }).Views
                .Where(v => v.Kind == RoomViewDrawing.ElevationKind)
                .SelectMany(v => v.Strokes().Where(l => l.Kind == DeployStroke.Visible && Near(l.Line.Start.X, l.Line.End.X, 1e-6))
                    .Select(l => (Math.Round(l.Line.Start.X + (1e5 * Array.IndexOf(new[] { "A", "B", "C", "D" }, v.Key)), 1), Math.Round(l.Line.Start.Y, 1), Math.Round(l.Line.End.Y, 1))))
                .OrderBy(e => e).ToList();

            List<(double, double, double)> plain = Edges(Box());

            RoomDeployInput flush = Box();
            flush.Solids.Add(new SectionSolid(SolidKinds.Column, new List<Vector2> { new Vector2(1000, 2990), new Vector2(1600, 2990), new Vector2(1600, 3190), new Vector2(1000, 3190) },
                0, 3300).From(SolidKinds.Column, "c1"));
            Assert.Equal(plain, Edges(flush));

            RoomDeployInput proud = Box();
            proud.Solids.Add(new SectionSolid(SolidKinds.Column, new List<Vector2> { new Vector2(1000, 2850), new Vector2(1600, 2850), new Vector2(1600, 3200), new Vector2(1000, 3200) },
                0, 3300).From(SolidKinds.Column, "c1"));
            Assert.True(Edges(proud).Count >= plain.Count + 2);
        }

        [Fact]
        public void Flush_Edge_Ignores_Small_Steps_And_Low_Blocks()
        {
            // (trạm, chiều sâu): mặt tường ở chiều sâu 2000 (trạm 600…3000), cột trạm 0…600 mặt ở chiều sâu 2010 → bậc 10 mm = bằng mặt; cột nhô (chiều sâu 1850) → mép thật.
            var wall = new List<Vector2> { new Vector2(600, 2000), new Vector2(3000, 2000), new Vector2(3000, 2200), new Vector2(600, 2200) };
            var column = new List<Vector2> { new Vector2(0, 2010), new Vector2(600, 2010), new Vector2(600, 2200), new Vector2(0, 2200) };
            var proud = new List<Vector2> { new Vector2(0, 1850), new Vector2(600, 1850), new Vector2(600, 2200), new Vector2(0, 2200) };
            Assert.True(RoomDeployRules.FlushEdge(new[] { ((IReadOnlyList<Vector2>)wall, 3300.0), (column, 3300.0) }, 600, 2800));
            Assert.False(RoomDeployRules.FlushEdge(new[] { ((IReadOnlyList<Vector2>)wall, 3300.0), (proud, 3300.0) }, 600, 2800));

            // Tường thấp (đỉnh 1000) trước cột: không che mép cột cao tới 2800.
            var parapet = new List<Vector2> { new Vector2(-500, 500), new Vector2(3000, 500), new Vector2(3000, 600), new Vector2(-500, 600) };
            Assert.False(RoomDeployRules.FlushEdge(new[] { ((IReadOnlyList<Vector2>)wall, 3300.0), (proud, 3300.0), (parapet, 1000.0) }, 600, 2800));
            Assert.True(RoomDeployRules.FlushEdge(new[] { ((IReadOnlyList<Vector2>)wall, 3300.0), (proud, 3300.0), (parapet, 3300.0) }, 600, 2800));
        }

        [Fact]
        public void Section_Seen_Beams_Are_Seen_Lines_Only_Cut_Parts_On_Structure_Layer()
        {
            RoomDeployDrawing drawing = RoomDeployRules.Build(Box(withBeam: true), new RoomDeploy { AutoScale = false });
            List<DeployLine> lines = drawing.Views.Where(v => v.Kind == RoomViewDrawing.ElevationKind).SelectMany(v => v.Strokes()).ToList();

            Assert.Contains(lines, l => l.Kind == DeployStroke.Cut && l.Role == DeployLayers.Beam); // dầm cắt → layer kết cấu
            Assert.DoesNotContain(lines, l => l.Kind == DeployStroke.Visible && l.Role == DeployLayers.Beam); // dầm nhìn thấy → nét thấy
        }

        [Fact]
        public void Section_Material_Notes_Are_Leaders_Out_Of_Border_On_Near_Side_In_Columns()
        {
            // 25/11 (người dùng chốt): một leader một dòng, chỉ vật liệu hoàn thiện; chữ ra NGOÀI viền theo phía gần điểm chấm — trái ngoài hàng dim đứng (căn phải), phải
            // ngoài ký hiệu cos (căn trái); cùng cột thẳng hàng, không cắt nhau.
            RoomDeployInput input = Box();
            input.Room.FloorFinish = "Gạch ceramic 600x600";
            input.Room.WallFinish = "Sơn nước hoàn thiện";
            input.Room.CeilingFinish = "Trần thạch cao khung chìm";
            input.Room.CeilingLayers.Add(new ConstructionLayer("Tấm thạch cao", ConstructionMaterials.Gypsum, 9));
            RoomDeployDrawing drawing = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false });
            RoomViewDrawing a = View(drawing, "A");

            Assert.Equal(3, a.Notes.Count);
            DeployNote floor = a.Notes.Single(n => n.Id == RoomDeployRules.NoteFloor);
            DeployNote ceiling = a.Notes.Single(n => n.Id == RoomDeployRules.NoteCeiling);
            DeployNote wall = a.Notes.Single(n => n.Id == RoomDeployRules.NoteWall);
            Assert.Equal("Gạch ceramic 600x600", floor.Text);
            Assert.Equal("Trần thạch cao khung chìm", ceiling.Text);
            Assert.Equal("Sơn nước hoàn thiện", wall.Text);
            Assert.True(floor.Left);
            Assert.False(ceiling.Left);
            Assert.False(wall.Left);

            // Điểm chấm trong viền, chữ ngoài viền: trái ngoài mọi dim đứng, phải ngoài mọi ký hiệu cos.
            DeployPolyline border = a.Polylines.Single(p => p.Source.Kind == RoomDeployRules.BorderSourceKind);
            double bx0 = border.Points.Min(p => p.X);
            double bx1 = border.Points.Max(p => p.X);
            Assert.All(a.Notes, n => Assert.True(n.Anchor.X > bx0 && n.Anchor.X < bx1));
            // Đầu ngoài vai = TextAt; chữ nằm trên vai sát đầu ngoài, chạy vào phía hình (hình mẫu 25/11) — chữ cột trái không lấn hàng dim đứng.
            Assert.True(floor.TextAt.X + ViewRules.EstimateWidth(floor.Text, floor.Height) < a.Dims.Where(d => d.Vertical).Min(d => Math.Min(d.A.X, d.TextAt.X)));
            double cosRight = a.Symbols.Where(y => y.Kind == DeploySymbolKinds.Level).Max(y => y.At.X + y.ScaledBounds().Max.X);
            Assert.True(ceiling.TextAt.X - ViewRules.EstimateWidth(ceiling.Text, ceiling.Height) > cosRight - 1e-6);
            Assert.Equal(ceiling.TextAt.X, wall.TextAt.X, 6); // cùng cột
            // Cột ghi chú của hình (người dùng dời chữ sang phía bên kia → tool gióng lại theo cột đó): đầu ngoài mỗi cột = đầu ngoài các ghi chú phía đó, mép trong ngoài dim / cos.
            Assert.Equal(floor.TextAt.X, a.NoteLeftOuter, 6);
            Assert.Equal(ceiling.TextAt.X, a.NoteRightOuter, 6);
            Assert.True(a.NoteLeftOuter < a.NoteLeftColumn && a.NoteRightOuter > a.NoteRightColumn);
            Assert.True(double.IsNaN(View(RoomDeployRules.Build(Box(), new RoomDeploy { AutoScale = false, ShowDims = false }), "A").NoteLeftColumn) == false);

            // Cột phải: trần trên, tường dưới, cách nhau ≥ 2,4 cỡ chữ; dòng chữ trần không trùng vạch cos trần.
            Assert.True(ceiling.TextAt.Y - wall.TextAt.Y >= 2.4 * ceiling.Height - 1e-6);
            Assert.True(Math.Abs(ceiling.TextAt.Y - 2800) >= 0.8 * ceiling.Height - 1e-6);
            Assert.DoesNotContain(a.Texts, t => t.Text.StartsWith("Gạch", StringComparison.Ordinal)); // bỏ ghi chú cấu tạo trong hình

            // Leader như ký hiệu trích đoạn (25/11): trần / sàn móc vuông góc (gãy thẳng đứng trên chấm), tường thấy thẳng (chấm ngang vai).
            Assert.NotNull(ceiling.Elbow);
            Assert.Equal(ceiling.Anchor.X, ceiling.Elbow!.Value.X, 6);
            Assert.Equal(ceiling.TextAt.Y, ceiling.Elbow.Value.Y, 6);
            Assert.NotNull(floor.Elbow);
            Assert.True(floor.Elbow!.Value.Y > 0); // sàn: móc LÊN vào phòng, không xuyên sàn bê tông
            Assert.Null(wall.Elbow);
            Assert.Equal(wall.TextAt.Y, wall.Anchor.Y, 6);
        }

        [Fact]
        public void Note_Settings_Override_Text_Shape_And_Arrow_Per_View()
        {
            // Mini panel ghi chú (25/11): "Riêng" = chữ riêng của ghi chú đó; dáng thẳng cho trần (bỏ gãy); đầu mũi tên. Chỉ hình được chỉnh, hình khác giữ đồng bộ.
            RoomDeployInput input = Box();
            input.Room.CeilingFinish = "Trần thạch cao khung chìm";
            input.Room.CeilingLayers.Add(new ConstructionLayer("Tấm thạch cao", ConstructionMaterials.Gypsum, 9));
            var deploy = new RoomDeploy { AutoScale = false };
            DeployNoteSetting setting = deploy.NoteOrNew("A", RoomDeployRules.NoteCeiling);
            setting.Text = "Trần thạch cao chống ẩm";
            setting.Shape = DeployNoteRules.ShapeStraight;
            setting.Arrow = DeployNoteRules.ArrowClosed;

            RoomDeployDrawing drawing = RoomDeployRules.Build(input, deploy);
            DeployNote a = View(drawing, "A").Notes.Single(n => n.Id == RoomDeployRules.NoteCeiling);
            DeployNote b = View(drawing, "B").Notes.Single(n => n.Id == RoomDeployRules.NoteCeiling);

            Assert.Equal("Trần thạch cao chống ẩm", a.Text);
            Assert.Null(a.Elbow);
            Assert.Equal(DeployNoteRules.ArrowClosed, a.Arrow);
            Assert.Equal("Trần thạch cao khung chìm", b.Text);
            Assert.NotNull(b.Elbow);
            Assert.Equal(DeployNoteRules.ArrowDot, b.Arrow);
            Assert.Same(setting, deploy.Note("A", RoomDeployRules.NoteCeiling));
            Assert.Null(deploy.Note("B", RoomDeployRules.NoteCeiling));
        }

        [Fact]
        public void Note_Settings_Survive_Json_And_Clone()
        {
            var deploy = new RoomDeploy();
            deploy.NoteOrNew("A", RoomDeployRules.NoteWall).Text = "Sơn hiệu ứng";
            deploy.NoteOrNew("A", RoomDeployRules.NoteWall).Arrow = DeployNoteRules.ArrowTick;

            RoomDeploy back = TPArch.Core.Persistence.JsonCodec.Deserialize<RoomDeploy>(TPArch.Core.Persistence.JsonCodec.Serialize(deploy));
            DeployNoteSetting read = back.Note("A", RoomDeployRules.NoteWall)!;
            Assert.Equal("Sơn hiệu ứng", read.Text);
            Assert.Equal(DeployNoteRules.ArrowTick, read.Arrow);
            Assert.Single(back.Notes);
            Assert.NotSame(deploy.Notes[0], deploy.Clone().Notes[0]);
            Assert.Empty(TPArch.Core.Persistence.JsonCodec.Deserialize<RoomDeploy>("{}").Notes); // bộ cũ: không có mục ghi chú
        }

        [Fact]
        public void Note_Preset_Library_Adds_To_Front_Per_Kind_And_Removes()
        {
            NotePresetLibrary library = NotePresetLibrary.Defaults();
            Assert.Contains(RoomDeployRules.DefaultWallFinish, library.Of(RoomDeployRules.NoteWall));
            Assert.NotEmpty(library.Of(RoomDeployRules.NoteCeiling));
            Assert.NotEmpty(library.Of(RoomDeployRules.NoteFloor));

            Assert.True(library.Add(RoomDeployRules.NoteFloor, "  Sàn đá marble  "));
            Assert.Equal("Sàn đá marble", library.Of(RoomDeployRules.NoteFloor)[0]);
            Assert.DoesNotContain("Sàn đá marble", library.Of(RoomDeployRules.NoteWall)); // mẫu theo loại
            int count = library.Of(RoomDeployRules.NoteFloor).Count;
            Assert.True(library.Add(RoomDeployRules.NoteFloor, "Gạch granite 800x800")); // đã có → lên đầu, không trùng
            Assert.Equal("Gạch granite 800x800", library.Of(RoomDeployRules.NoteFloor)[0]);
            Assert.Equal(count, library.Of(RoomDeployRules.NoteFloor).Count);
            Assert.False(library.Add(RoomDeployRules.NoteFloor, "   "));

            Assert.True(library.Remove(RoomDeployRules.NoteFloor, "Sàn đá marble"));
            Assert.False(library.Remove(RoomDeployRules.NoteFloor, "Sàn đá marble"));
            NotePresetLibrary back = TPArch.Core.Persistence.JsonCodec.Deserialize<NotePresetLibrary>(TPArch.Core.Persistence.JsonCodec.Serialize(library));
            Assert.Equal(library.Of(RoomDeployRules.NoteFloor), back.Of(RoomDeployRules.NoteFloor));
            Assert.Equal("_DOT", DeployNoteRules.ArrowBlock(DeployNoteRules.ArrowDot));
            Assert.Equal(string.Empty, DeployNoteRules.ArrowBlock(DeployNoteRules.ArrowClosed));
            Assert.Equal("A/ceiling", DeployNoteRules.Key("A", RoomDeployRules.NoteCeiling));
        }

        [Fact]
        public void Section_Level_Marks_Use_Template_And_Move_To_Left_Side_With_Notes_Beyond()
        {
            // Ký hiệu cos theo mẫu (25/11): tam giác mặc định, tên dưới vạch = tên tầng; phía trái → cos ngoài hàng dim trái, cột ghi chú trái lùi ra ngoài cos.
            RoomDeployInput input = Box();
            input.LevelName = "TẦNG 1";
            input.UpperLevelName = "TẦNG 2";
            input.Room.FloorFinish = "Gạch ceramic";
            RoomViewDrawing right = View(RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }), "A");
            List<DeploySymbol> marks = right.Symbols.Where(y => y.Kind == DeploySymbolKinds.Level).ToList();
            Assert.Equal(new[] { "TẦNG 1", "TẦNG 2" }, marks.Select(y => y.Value(LevelMarkTemplates.NameTag)));
            Assert.All(marks, y => Assert.Equal(DeploySymbolKinds.Level, y.Source.Kind));
            Assert.Equal(new[] { LevelMarkRules.Floor, LevelMarkRules.Upper }, marks.Select(y => y.Source.Id));
            Assert.All(marks, y => Assert.True(y.At.X > right.Dims.Where(d => d.Vertical).Max(d => d.A.X)));

            var deploy = new RoomDeploy { AutoScale = false };
            deploy.LevelMarks.Add(new DeployLevelMarkSetting { Key = LevelMarkRules.Shared, Left = true, Template = LevelMarkTemplates.Circle });
            RoomViewDrawing left = View(RoomDeployRules.Build(input, deploy), "A");
            List<DeploySymbol> leftMarks = left.Symbols.Where(y => y.Kind == DeploySymbolKinds.Level).ToList();
            double leftDims = left.Dims.Where(d => d.Vertical).Min(d => d.A.X);
            Assert.All(leftMarks, y => Assert.True(y.At.X < leftDims && y.Circles.Count == 2));
            DeployNote floorNote = left.Notes.Single(n => n.Id == RoomDeployRules.NoteFloor);
            Assert.True(floorNote.TextAt.X + ViewRules.EstimateWidth(floorNote.Text, floorNote.Height) < leftMarks.Min(y => y.At.X + y.ScaledBounds().Min.X));
        }

        [Fact]
        public void Wall_Note_Falls_Back_When_Room_Has_No_Wall_Finish()
        {
            RoomViewDrawing a = View(RoomDeployRules.Build(Box(), new RoomDeploy { AutoScale = false }), "A");
            Assert.Equal(RoomDeployRules.DefaultWallFinish, a.Notes.Single(n => n.Id == RoomDeployRules.NoteWall).Text); // 25/11: "thiếu ghi chú hoàn thiện tường thấy"
        }

        [Fact]
        public void Section_Wall_Without_Beam_Above_Reaches_Slab_Bottom()
        {
            // 25/11: "tường không có dầm bên trên thì kéo lên tới đáy sàn" — tường cao 2900 (mô hình), sàn trên đáy 3180 → mặt cắt vẽ lõi tường tới 3180; mô hình giữ nguyên.
            RoomDeployInput input = Box();
            foreach (Wall wall in input.Walls)
            {
                wall.Height = 2900;
            }

            input.Solids = input.Walls.SelectMany(SectionSolids.FromWall).ToList();
            RoomViewDrawing a = View(RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }), "A");
            double slabBottom = a.Hatches.Where(h => h.Source.Kind == DeployParts.Slab && h.MaterialId == ConstructionMaterials.Concrete).Max(h => h.Outer.Min(p => p.Y));
            List<DeployLine> cores = a.Strokes().Where(l => l.Source.Kind == SolidKinds.Wall && l.Kind == DeployStroke.Cut && Near(l.Line.Start.X, l.Line.End.X, 1e-6)).ToList();
            Assert.NotEmpty(cores);
            Assert.Equal(slabBottom, cores.Max(l => Math.Max(l.Line.Start.Y, l.Line.End.Y)), 6);
            Assert.Equal(2900, input.Walls[0].Height); // mô hình không đổi
        }

        [Fact]
        public void Section_Lines_Draw_Plaster_Then_Brick_Then_Concrete()
        {
            // 25/11: "nét bê tông nằm trên nét tường gạch, nét tường gạch nằm trên nét vữa" — vẽ sau nằm trên.
            var view = new RoomViewDrawing();
            var slab = new DeployLine(new Segment2(new Vector2(0, 0), new Vector2(1, 0)), DeployStroke.Cut) { Role = DeployLayers.Slab };
            var brick = new DeployLine(new Segment2(new Vector2(0, 1), new Vector2(1, 1)), DeployStroke.Cut, new DeploySource(SolidKinds.Wall, "w"));
            var plaster = new DeployLine(new Segment2(new Vector2(0, 2), new Vector2(1, 2)), DeployStroke.Thin, new DeploySource(SolidKinds.Wall, "w"));
            var other = new DeployLine(new Segment2(new Vector2(0, 3), new Vector2(1, 3)), DeployStroke.Thin, new DeploySource("room", "r"));
            view.Lines.AddRange(new[] { slab, brick, plaster, other });

            RoomDeployRules.OrderSectionLines(view);

            Assert.Equal(new[] { plaster, brick, other, slab }, view.Lines);
        }

        [Fact]
        public void Stack_Note_Ys_Moves_Down_Past_Level_Bands_And_Keeps_Gap()
        {
            // Cỡ chữ 100: dải tránh quanh cos 2800 = 2720…3080 → dòng trần dời xuống 2800 − 160 = 2640; dòng sau cách ≥ 240.
            List<double> ys = RoomDeployRules.StackNoteYs(new[] { 2800.0, 2700, 1500 }, new[] { 0.0, 2800 }, 100);
            Assert.Equal(2640, ys[0], 6);
            Assert.Equal(2400, ys[1], 6);
            Assert.Equal(1500, ys[2], 6);
            Assert.Empty(RoomDeployRules.StackNoteYs(new double[0], new[] { 0.0 }, 100));
        }

        [Fact]
        public void Note_X_Avoids_Openings_And_Wall()
        {
            var free = new List<(double X0, double X1)> { (0, 1000), (2000, 5000) };
            var window = new List<(double X0, double Y0, double X1, double Y1)> { (1000, 900, 2000, 2600) };

            // Khối chữ rộng 1500 ở cao 2300…2700: x = 200 đè cửa sổ → dời sang đoạn sau cửa.
            double x = RoomDeployRules.NoteX(free, window, 5000, 200, 1500, 2300, 2700, 100);
            Assert.True(x >= 2000 && x + 1500 <= 4950);
            // Khối chữ thấp (dưới bậu) không chạm cửa → giữ chỗ ưu tiên.
            Assert.Equal(200, RoomDeployRules.NoteX(free, window, 5000, 200, 1500, 100, 500, 100));
            // Không chỗ nào vừa → chỗ ưu tiên.
            Assert.Equal(200, RoomDeployRules.NoteX(free, window, 2500, 200, 1500, 2300, 2700, 100));
        }

        private static double DistanceToPath(List<Vector2> path, Vector2 p) =>
            Enumerable.Range(0, path.Count).Min(i => new Segment2(path[i], path[(i + 1) % path.Count]).DistanceTo(p));

        [Fact]
        public void Grouped_Plan_Border_Hidden_With_Plan_Box()
        {
            var deploy = new RoomDeploy { AutoScale = false };
            deploy.Markup.BoxHidden = true;

            RoomViewDrawing plan = RoomDeployRules.Build(Grouped(), deploy).Views[0];

            Assert.DoesNotContain(plan.Polylines, p => p.Source.Kind == RoomDeployRules.BorderSourceKind);
            Assert.NotNull(plan.Clip);
        }

        [Fact]
        public void Grouped_Plan_With_Two_Axes_Each_Side_Has_Two_Dim_Rows_Detail_And_Axes()
        {
            RoomViewDrawing plan = RoomDeployRules.Build(Grouped(), new RoomDeploy { AutoScale = false }).Views[0];

            List<IGrouping<double, DimLine>> bottom = plan.Dims.Where(d => !d.Vertical && d.A.Y < plan.BodyMin.Y).GroupBy(d => Math.Round(d.A.Y, 3)).OrderByDescending(g => g.Key).ToList();
            Assert.Equal(2, bottom.Count);
            Assert.Equal(new[] { "3600" }, bottom[1].Select(d => d.Text)); // hàng trục 1 → 2; không có hàng tổng (trùng hàng trục)
            List<IGrouping<double, DimLine>> left = plan.Dims.Where(d => d.Vertical && d.A.X < plan.BodyMin.X).GroupBy(d => Math.Round(d.A.X, 3)).OrderByDescending(g => g.Key).ToList();
            Assert.Equal(2, left.Count);
            Assert.Equal(new[] { "3000" }, left[1].Select(d => d.Text)); // trục A → B

            // Chân gióng theo quy chuẩn dim tự động: 1 khoảng hàng (d) về phía hình — hàng 1 chạm viền, hàng 2 chạm hàng 1.
            double d0 = RoomDeployRules.LayerSpacingPaper * 50;
            double borderBottom = DeployMarkupRules.Flatten(plan.Clip!, 1).Min(p => p.Y);
            Assert.All(bottom.SelectMany(g => g), d => Assert.Equal(new Vector2(0, d0), d.Foot));
            Assert.All(bottom[0], d => Assert.Equal(borderBottom, d.A.Y + d.Foot.Y, 3));
            Assert.All(bottom[1], d => Assert.Equal(bottom[0].Key, d.A.Y + d.Foot.Y, 3));
            Assert.All(left.SelectMany(g => g), d => Assert.Equal(new Vector2(d0, 0), d.Foot));
        }

        [Fact]
        public void Dim_Rows_Are_Detail_Axes_Then_Total_Only_From_Three_Axes()
        {
            var detail = new List<double> { -200, 0, 1000, 1900, 4000, 4200 };
            var structure = new List<double> { -200, 0, 4000, 4200 };

            List<List<double>> three = RoomDeployRules.DimRows(detail, structure, new List<double> { -100, 2000, 4100 });
            Assert.Equal(3, three.Count);
            Assert.Equal(detail, three[0]);
            Assert.Equal(new[] { -100.0, 2000, 4100 }, three[1]);
            Assert.Equal(new[] { -100.0, 4100 }, three[2]);

            List<List<double>> two = RoomDeployRules.DimRows(detail, structure, new List<double> { -100, 4100 });
            Assert.Equal(2, two.Count);
            Assert.Equal(new[] { -100.0, 4100 }, two[1]);

            List<List<double>> none = RoomDeployRules.DimRows(structure, structure, new List<double>());
            Assert.Equal(2, none.Count);
            Assert.Equal(structure, none[0]);
            Assert.Equal(new[] { -200.0, 4200 }, none[1]);

            Assert.Equal(2, RoomDeployRules.DimRows(detail, structure, new List<double> { 500 }).Count); // một trục: chưa có hàng trục → tổng mặt ngoài
        }

        [Fact]
        public void Border_Keeps_Auto_Linetype_Scale_And_Copies_Clip()
        {
            DeployPolyline clip = DeployMarkupRules.Boundary(new List<Vector2> { new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 800), new Vector2(0, 800) }, 100, 200, 150);

            DeployPolyline border = RoomDeployRules.Border(clip, new DeployLineStyle(), 20, 100);

            Assert.Equal(0, border.Line!.LinetypeScale); // Tự → theo tỷ lệ hình lúc vẽ
            Assert.Equal(DeployLineStyle.DefaultWidthPaper * 20, border.Width, 6);
            Assert.Equal(clip.Points, border.Points);
            Assert.Throws<ArgumentNullException>(() => RoomDeployRules.Border(null!, null, 20, 100));
        }

        private static readonly Vector2 Origin0 = new Vector2(1000, 2000);

        [Fact]
        public void Moving_Anchor_Moves_Plan_Only_Other_Views_Stay()
        {
            var deploy = new RoomDeploy();
            Vector2 a0 = deploy.ViewOrigin("A", false, Origin0, new Vector2(8000, 0));

            // Dời neo (tên mặt bằng) +5000: mặt bằng theo neo, mặt cắt (chưa ghim) bù chung → đứng yên (24/11).
            (Vector2 extra, Dictionary<string, Vector2> moved) = DeployViewShifts.Apply(deploy, "plan", new Vector2(5000, 0), new DeployViewMove[0]);

            Vector2 origin1 = Origin0 + new Vector2(5000, 0);
            Assert.Equal(Vector2.Zero, extra);
            Assert.Empty(moved);
            Assert.Equal(a0, deploy.ViewOrigin("A", false, origin1, new Vector2(8000, 0)));
            Assert.Equal(origin1 + new Vector2(0, 10), deploy.ViewOrigin("plan", true, origin1, new Vector2(0, 10)));
        }

        [Fact]
        public void Moving_A_Whole_View_Pins_It_Even_When_Layout_Changes()
        {
            var deploy = new RoomDeploy();
            DeployViewShift a = deploy.ShiftEntry("A");
            a.Drawn = true;
            a.DrawnX = 9000;
            a.DrawnY = 2000;

            // Dời nguyên mặt cắt A (0, −3000) → ghim gốc A tại (9000, −1000); B không dời nguyên → không ghim.
            var moves = new[] { new DeployViewMove("A", true, new Vector2(0, -3000)), new DeployViewMove("B", false, new Vector2(10, 0)) };
            (Vector2 extra, Dictionary<string, Vector2> moved) = DeployViewShifts.Apply(deploy, "plan", Vector2.Zero, moves, new[] { "plan", "A", "B" });

            Assert.Equal(Vector2.Zero, extra);
            Assert.Equal(new[] { "A" }, moved.Keys);
            Assert.Equal(new Vector2(9000, -1000), deploy.ViewOrigin("A", false, Origin0, new Vector2(8000, 0)));
            // Bố cục tự xếp đổi (Offset khác), neo dời → A vẫn ghim nguyên chỗ.
            Assert.Equal(new Vector2(9000, -1000), deploy.ViewOrigin("A", false, Origin0 + new Vector2(777, 0), new Vector2(12000, 500)));

            // Xoay / phóng / sửa riêng vài nét → các nét lệch khác nhau → không phải dời nguyên.
            Assert.Null(DeployViewShifts.Uniform(new[] { new Vector2(100, 0), new Vector2(100, 0), new Vector2(140, 20) }));
            Vector2 same = DeployViewShifts.Uniform(new[] { new Vector2(100, -3000), new Vector2(100.4, -3000) })!.Value;
            Assert.Equal(100.2, same.X, 6);
            Assert.Equal(-3000, same.Y, 6);
            Assert.Null(DeployViewShifts.Uniform(new Vector2[0]));
            Assert.False(new DeployViewMove("C", true, new Vector2(0.2, 0)).WholeMoved);

            // 11/12: dời nguyên hình mà 2 chữ tên hình lệch thêm ~14 mm (khung bao chữ đo theo font) → vẫn là dời nguyên (trước: cả hình coi là sửa tay, cửa kẹt mẫu cũ).
            var wholeMoves = Enumerable.Repeat(new Vector2(59865.153, -99178.598), 38).Concat(new[] { new Vector2(59879, -99165), new Vector2(59881, -99180) }).ToList();
            Vector2 whole = DeployViewShifts.Uniform(wholeMoves)!.Value;
            Assert.Equal(59865.153, whole.X, 3);
            Assert.Equal(-99178.598, whole.Y, 3);
            // Hai nhóm ngang nhau / xoay (mỗi nét lệch một kiểu) → không phải dời nguyên.
            Assert.Null(DeployViewShifts.Uniform(Enumerable.Repeat(new Vector2(500, 0), 6).Concat(Enumerable.Repeat(new Vector2(0, 0), 4)).ToList()));
            Assert.Null(DeployViewShifts.Uniform(Enumerable.Range(0, 20).Select(i => new Vector2(i * 10, -i * 7)).ToList()));
            // Sai số nằm vắt qua mép ô lưới vẫn gom chung.
            Assert.NotNull(DeployViewShifts.Uniform(new[] { new Vector2(99.999, 0), new Vector2(100.001, 0), new Vector2(99.9995, 0.0005), new Vector2(100.0004, -0.0003) }));
        }

        [Fact]
        public void Moving_Whole_Plan_Without_Anchor_Moves_Anchor_And_Keeps_Sections()
        {
            var deploy = new RoomDeploy();
            Vector2 a0 = deploy.ViewOrigin("A", false, Origin0, new Vector2(8000, 0));

            // Quét chọn nét mặt bằng (không gồm neo) dời +2000: neo phải dời theo +2000, mặt cắt đứng yên.
            (Vector2 extra, Dictionary<string, Vector2> moved) = DeployViewShifts.Apply(deploy, "plan", Vector2.Zero,
                new[] { new DeployViewMove("plan", true, new Vector2(2000, 0)) });
            Assert.Equal(new Vector2(2000, 0), extra);
            Assert.True(moved.ContainsKey("plan"));
            Assert.Equal(a0, deploy.ViewOrigin("A", false, Origin0 + new Vector2(2000, 0), new Vector2(8000, 0)));

            // Cả mặt bằng lẫn neo cùng dời +2000 → neo đã đúng chỗ, không dời thêm.
            var again = new RoomDeploy();
            (Vector2 extra2, Dictionary<string, Vector2> moved2) = DeployViewShifts.Apply(again, "plan", new Vector2(2000, 0),
                new[] { new DeployViewMove("plan", true, new Vector2(2000, 0)) });
            Assert.Equal(Vector2.Zero, extra2);
            Assert.True(moved2.ContainsKey("plan"));
        }

        [Fact]
        public void View_Shifts_Round_Trip_And_Drop_Removed_Views()
        {
            var deploy = new RoomDeploy();
            DeployViewShift a = deploy.ShiftEntry("A");
            a.X = -5000;
            a.Pinned = true;
            deploy.ShiftEntry("C").Pinned = true;

            RoomDeploy back = RoomDeployStorage.Serializer.Unwrap(RoomDeployStorage.Serializer.Wrap(deploy));
            Assert.Equal(new Vector2(-5000, 0), back.ViewOrigin("A", false, Origin0, Vector2.Zero));
            Assert.Equal(new Vector2(-5000, 0), deploy.Clone().ViewOrigin("A", false, Origin0, Vector2.Zero));

            DeployViewShifts.Apply(deploy, "plan", Vector2.Zero, new DeployViewMove[0], new[] { "plan", "A" }); // mặt cắt C đã tắt → bỏ mục
            Assert.DoesNotContain(deploy.ViewShifts, v => v.Key == "C");

            RoomDeploy old = RoomDeployStorage.Serializer.Unwrap(new TPArch.Core.Persistence.DataEnvelope(RoomDeployStorage.Serializer.Type, RoomDeployStorage.Serializer.CurrentVersion, "{\"id\":\"x\"}"));
            Assert.Empty(old.ViewShifts);
        }

        [Fact]
        public void Changing_One_Sheet_Keeps_Other_Views_Paper_And_Scale()
        {
            var deploy = new RoomDeploy();
            deploy.SheetLayout.Add(new DeploySheetPlace { Key = "plan", Paper = "A3", Landscape = true, Scale = 50 });
            deploy.SheetLayout.Add(new DeploySheetPlace { Key = "A", Paper = "A3", Landscape = true, Scale = 50 });
            deploy.SheetLayout.Add(new DeploySheetPlace { Key = "B", Paper = "A3", Landscape = false, Scale = 50 });
            deploy.ViewSheets.Add(new DeployViewSheet { Key = "B", Paper = "A2", Landscape = true, Scale = 25 }); // B đã đặt riêng → giữ nguyên

            deploy.KeepOtherSheets("plan");

            Assert.Null(deploy.ViewSheet("plan"));
            DeployViewSheet a = deploy.ViewSheet("A")!;
            Assert.Equal("A3", a.Paper);
            Assert.Equal(50, a.Scale);
            Assert.Equal(25, deploy.ViewSheet("B")!.Scale);
            Assert.Equal(2, deploy.ViewSheets.Count);
        }

        /// <summary>Box với mọi tường trát 15 mm hai mặt (biên phòng vẫn là mặt lõi 0..4000 × 0..3000).</summary>
        private static RoomDeployInput Plastered()
        {
            RoomDeployInput input = Box();
            foreach (Wall wall in input.Walls)
            {
                wall.Finishes.Left = new WallFinish(FinishType.Inner, 15, true, 0);
                wall.Finishes.Right = new WallFinish(FinishType.Outer, 15, true, 0);
            }

            input.Solids = input.Walls.SelectMany(SectionSolids.FromWall).ToList();
            return input;
        }

        [Fact]
        public void Section_Plaster_Wraps_Opening_Runs_Up_Flush_Beam_And_Slab_Stops_At_Structure()
        {
            // 25/11 (ảnh thử): tường trát → vữa bọc dưới lanh tô + trên bậu, khung cửa giữa hai mặt vữa; dầm bằng mặt tường ngay trên đỉnh tường → vữa chạy tiếp lên mặt
            // dầm, phía ngoài bọc luôn mép sàn trên; sàn (chưa có trong mô hình) dừng ở mặt kết cấu, không lòi ra mặt vữa.
            RoomDeployInput input = Plastered();
            Wall top = input.Walls[2];
            top.Height = 2900;
            input.Solids = input.Walls.SelectMany(SectionSolids.FromWall).ToList();
            var beam = new List<Vector2> { new Vector2(-100, 3000), new Vector2(4100, 3000), new Vector2(4100, 3200), new Vector2(-100, 3200) };
            input.Solids.Add(new SectionSolid(SolidKinds.Beam, beam, 2900, 3300).From(SolidKinds.Beam, "b-top"));

            RoomViewDrawing view = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }).Views.First(v => v.Kind == RoomViewDrawing.ElevationKind
                && v.Polylines.Any(p => p.Source.Kind == "opening" && p.Role == DeployLayers.Door && p.Kind == DeployStroke.Cut)); // hình cắt qua cửa sổ tường trên
            List<DeployLine> plaster = view.Strokes().Where(l => l.Source.Kind == SolidKinds.Wall && l.Kind == DeployStroke.Thin).ToList();
            bool Horizontal(DeployLine l, double y) => Near(l.Line.Start.Y, y, 1e-6) && Near(l.Line.End.Y, y, 1e-6) && Near(l.Line.Length, 200, 1e-6);

            // Ô cửa mô hình = ô hoàn thiện (25/11 — "900 chứ không phải 915"): vữa bọc NGOÀI ô cửa — dưới lanh tô 2300…2315, trên bậu 885…900; kính đúng 900…2300.
            Assert.Contains(plaster, l => Horizontal(l, 2315));
            Assert.Contains(plaster, l => Horizontal(l, 885));
            Assert.Contains(view.Strokes(), l => l.Source.Kind == "opening" && l.Kind == DeployStroke.Thin && Near(Math.Min(l.Line.Start.Y, l.Line.End.Y), 900, 1e-6)
                && Near(Math.Max(l.Line.Start.Y, l.Line.End.Y), 2300, 1e-6));
            Assert.Contains(view.Dims, d => d.Vertical && d.Text == "900"); // dim bậu = 900
            Assert.Contains(view.Dims, d => d.Vertical && d.Text == "1400"); // cao ô cửa = 1400
            Assert.Contains(view.Hatches, h => h.MaterialId == ConstructionMaterials.Concrete && h.Source.Kind == RoomDeployRules.LintelSourceKind && Near(h.Outer.Min(p => p.Y), 2315, 1e-6)); // lanh tô trên vữa (nguồn lanh tô — R5)
            // Má cửa phía sau mặt cắt: nét thấy ở hai mặt tường hoàn thiện (lõi 200 + vữa 15 × 2 = 230), 900…2300 (25/11 — "thiếu nét thấy cạnh tường chỗ cửa sổ").
            List<double> jambs = view.Strokes().Where(l => l.Kind == DeployStroke.Visible && l.Role.Length == 0 && Near(l.Line.Start.X, l.Line.End.X, 1e-6)
                && Near(Math.Min(l.Line.Start.Y, l.Line.End.Y), 900, 1e-6) && Near(Math.Max(l.Line.Start.Y, l.Line.End.Y), 2300, 1e-6)).Select(l => l.Line.Start.X).OrderBy(x => x).ToList();
            Assert.Equal(2, jambs.Count);
            Assert.Equal(230, jambs[1] - jambs[0], 6);

            // Vữa ngoài chạy lên tới mặt sàn trên (3300), vữa trong lên tới đáy sàn (qua mặt dầm, trên đỉnh tường 2900).
            List<double> tops = plaster.Where(l => Near(l.Line.Start.X, l.Line.End.X, 1e-6)).Select(l => Math.Max(l.Line.Start.Y, l.Line.End.Y)).ToList();
            Assert.Contains(tops, y => Near(y, 3300, 1e-6));
            Assert.Contains(tops, y => y > 2901 && y < 3300 - 1);

            // Sàn trên dừng ở mặt kết cấu: không chồng lên lớp vữa ngoài.
            double plasterOuter = plaster.Min(l => Math.Min(l.Line.Start.X, l.Line.End.X));
            DeployHatch slab = view.Hatches.First(h => h.Source.Kind == DeployParts.Slab && Near(h.Outer.Max(p => p.Y), 3300, 1e-6));
            Assert.True(slab.Outer.Min(p => p.X) > plasterOuter + 10);
        }

        [Fact]
        public void Plan_Dims_Measure_To_Plaster_Faces_Not_Wall_Core()
        {
            RoomViewDrawing plan = RoomDeployRules.Build(Plastered(), new RoomDeploy { AutoScale = false }).Views[0];

            // Trái (không cửa): vữa ngoài + lõi + vữa trong = 230, thông thủy giữa hai mặt vữa = 3000 − 30 = 2970, tổng mặt vữa ngoài = 3430 (24/11).
            List<string> left = plan.Dims.Where(d => d.Vertical).Select(d => d.Text).ToList();
            Assert.Contains("230", left);
            Assert.Contains("2970", left);
            Assert.Contains("3430", left);
            Assert.DoesNotContain("3000", left); // không dim lõi tường
            Assert.DoesNotContain("215", left);
        }

        [Fact]
        public void Finish_Inset_Finds_Nearest_Plaster_Line_Inside_Room()
        {
            var finishes = new List<Segment2> { new Segment2(new Vector2(15, -100), new Vector2(15, 4000)), new Segment2(new Vector2(500, -100), new Vector2(500, 4000)) };

            Assert.Equal(15, RoomDeployRules.FinishInset(finishes, new Vector2(0, 1500), new Vector2(1, 0)), 6);
            Assert.Equal(0, RoomDeployRules.FinishInset(finishes, new Vector2(0, 1500), new Vector2(-1, 0)), 6); // phía ngoài: không tính
            Assert.Equal(0, RoomDeployRules.FinishInset(new List<Segment2>(), new Vector2(0, 0), new Vector2(1, 0)), 6);
        }

        [Fact]
        public void Wall_Solid_With_Finish_Spans_Plaster_Faces_For_Dims()
        {
            Wall wall = MakeWall(0, 0, 4000, 0);
            wall.Finishes.Left = new WallFinish(FinishType.Inner, 15, true, 0);
            wall.Finishes.Right = new WallFinish(FinishType.Outer, 20, true, 0);

            SectionSolid core = SectionSolids.FromWall(wall).Single();
            SectionSolid finished = SectionSolids.FromWallFinished(wall).Single();

            Assert.Equal(200, core.Footprint.Max(p => p.Y) - core.Footprint.Min(p => p.Y), 6);
            Assert.Equal(115, finished.Footprint.Max(p => p.Y), 6);  // lõi 100 + vữa trái 15
            Assert.Equal(-120, finished.Footprint.Min(p => p.Y), 6); // lõi −100 − vữa phải 20

            Wall bare = MakeWall(0, 0, 4000, 0);
            Assert.Equal(200, SectionSolids.FromWallFinished(bare).Single().Footprint.Max(p => p.Y) * 2, 6); // không trát → như lõi
        }

        [Fact]
        public void Deploy_Tag_Ref_Is_Optional_Ninth_Value()
        {
            var tag = new DeployTag { DeployId = "d", View = "A", Key = "A/L/0", Fingerprint = "f" };
            Assert.Equal(8, tag.ToValues().Count);
            DeployTag withRef = tag.WithRef(new Vector2(12.5, -3));
            Assert.Equal(9, withRef.ToValues().Count);
            Assert.Equal(new Vector2(12.5, -3), DeployTag.FromValues(withRef.ToValues())!.Ref);
            Assert.Null(DeployTag.FromValues(tag.ToValues())!.Ref);
        }

        [Fact]
        public void Placed_Bounds_Follow_Pinned_Views()
        {
            RoomDeployDrawing drawing = RoomDeployRules.Build(Box(), new RoomDeploy { AutoScale = false });
            var deploy = new RoomDeploy();
            (Vector2 min0, Vector2 max0) = RoomDeployRules.PlacedBounds(deploy, drawing, Vector2.Zero);
            RoomViewDrawing a = View(drawing, "A");
            DeployViewShift pin = deploy.ShiftEntry("A");
            pin.Pinned = true;
            pin.X = a.Offset.X;
            pin.Y = a.Offset.Y - 100000; // dời A xuống rất xa
            (Vector2 min1, Vector2 _) = RoomDeployRules.PlacedBounds(deploy, drawing, Vector2.Zero);
            Assert.Equal(a.Offset.Y - 100000 + a.Min.Y, min1.Y, 6); // A ghim thấp nhất
            Assert.True(min1.Y < min0.Y);
            Assert.Equal(max0.X, RoomDeployRules.PlacedBounds(new RoomDeploy(), drawing, Vector2.Zero).Max.X, 6);
        }

        [Fact]
        public void Nearest_Crossing_Finds_Entry_Closest_To_Segment_Start()
        {
            var square = new List<Vector2> { new Vector2(0, 0), new Vector2(10, 0), new Vector2(10, 10), new Vector2(0, 10) };

            Assert.Equal(new Vector2(5, 0), RoomDeployRules.NearestCrossing(new Segment2(new Vector2(5, -5), new Vector2(5, 20)), square));
            Assert.Null(RoomDeployRules.NearestCrossing(new Segment2(new Vector2(20, -5), new Vector2(20, 20)), square));
        }

        [Fact]
        public void Room_Tag_Avoids_Furniture()
        {
            RoomDeployInput input = Box();
            var bed = new DeployFurniture { Id = "f1", Name = "Giường" };
            bed.Footprint.AddRange(new[] { new Vector2(1000, 500), new Vector2(3000, 500), new Vector2(3000, 2500), new Vector2(1000, 2500) });
            bed.Position = new Vector2(2000, 1500);
            input.Furniture.Add(bed);

            RoomViewDrawing plan = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }).Views[0];

            Assert.Single(plan.Blocks);
            Assert.Equal("f1", plan.Blocks[0].Source.Id);
            DeploySymbol name = plan.Symbols.Single(y => y.Kind == DeploySymbolKinds.RoomTag);
            Vector2 world = name.At + plan.ModelOrigin;
            bool insideBed = world.X > 1000 && world.X < 3000 && world.Y > 500 && world.Y < 2500;
            Assert.False(insideBed, "tag phòng đè lên giường");
        }

        [Fact]
        public void Section_Border_Is_Plan_Box_Style_Then_Dims_Levels_And_Clips_Figure()
        {
            var deploy = new RoomDeploy { AutoScale = false };
            deploy.Frame.Style = DeployFrameStyles.Rounded; // viền bao toàn hình TK11: không dùng cho mặt bằng phòng lẫn mặt cắt nữa
            deploy.Frame.Targets = new List<string> { "plan", "A" };
            deploy.Markup.OffsetPaper = 6;
            deploy.Markup.RadiusPaper = 4;
            deploy.Markup.Line.Layer = "A-VIEN";

            RoomDeployDrawing drawing = RoomDeployRules.Build(Box(), deploy);
            RoomViewDrawing a = View(drawing, "A");
            Assert.Null(drawing.Views[0].Frame);
            Assert.Null(a.Frame);

            // Viền (24/11 — "Viền bao chưa đúng như quy chuẩn"): CÙNG nét đứt bao phòng như mặt bằng phòng (layer, bo góc, cách tường 6 mm giấy × tỷ lệ).
            DeployPolyline border = a.Polylines.Single(p => p.Source.Kind == RoomDeployRules.BorderSourceKind);
            Assert.True(border.Closed);
            Assert.Equal("A-VIEN", border.Line!.Layer);
            Assert.Equal(4, border.Bulges.Count(b => Near(b, Math.Tan(Math.PI / 8), 1e-9)));
            double off = 6 * drawing.Scale;
            double bLeft = border.Points.Min(p => p.X);
            double bRight = border.Points.Max(p => p.X);
            double bBottom = border.Points.Min(p => p.Y);
            Assert.Equal(100 - off, bLeft, 6); // mặt ngoài tường trái (x = 100) − cách tường
            Assert.Equal(4500 + off, bRight, 6);
            Assert.Equal(-170 - off, bBottom, 6); // đáy sàn dưới − cách tường

            // Sàn chỉ ở chỗ có sàn: mô hình không có sàn → dưới phòng + tường (mặt ngoài → mặt ngoài), không chạy ra ngoài tường.
            Assert.All(a.Hatches.Where(h => h.MaterialId == ConstructionMaterials.Concrete), h => Assert.True(h.Outer.Min(p => p.X) >= 100 - 1e-6 && h.Outer.Max(p => p.X) <= 4500 + 1e-6));
            Assert.All(a.Lines.Where(l => l.Kind != DeployStroke.Axis), l => Assert.True(Math.Min(l.Line.Start.X, l.Line.End.X) >= bLeft - 1e-6 && Math.Max(l.Line.Start.X, l.Line.End.X) <= bRight + 1e-6));

            // Thứ tự từ hình ra: viền → hàng dim (hàng 1 cách viền 1d, chân gióng chạm viền) → cos bên phải ngoài viền.
            double d0 = RoomDeployRules.LayerSpacingPaper * drawing.Scale;
            List<DimLine> bottom = a.Dims.Where(d => !d.Vertical && d.A.Y < bBottom).ToList();
            List<double> rows = bottom.Select(d => Math.Round(d.A.Y, 3)).Distinct().OrderByDescending(y => y).ToList();
            Assert.Equal(2, rows.Count); // chi tiết + tổng (không trục)
            Assert.Equal(bBottom - d0, rows[0], 3);
            Assert.Equal(bBottom - (2 * d0), rows[1], 3);
            Assert.All(bottom.Where(d => Near(d.A.Y, rows[0], 1e-3)), d => Assert.Equal(bBottom, d.A.Y + d.Foot.Y, 3)); // chân tới viền
            Assert.All(bottom.Where(d => Near(d.A.Y, rows[1], 1e-3)), d => Assert.Equal(rows[0], d.A.Y + d.Foot.Y, 3)); // chân tới hàng trước
            List<DimLine> left = a.Dims.Where(d => d.Vertical && d.A.X < bLeft).ToList();
            Assert.Equal(bLeft - d0, left.Max(d => d.A.X), 3);
            // Phải (dim đủ 4 phía — 25/11): hàng dim ngay ngoài viền, cos ra ngoài các hàng đó.
            List<DimLine> right = a.Dims.Where(d => d.Vertical && d.A.X > bRight).ToList();
            Assert.Equal(bRight + d0, right.Min(d => d.A.X), 3);
            Assert.All(a.Symbols.Where(y => y.Kind == DeploySymbolKinds.Level), y => Assert.True(y.At.X > right.Max(d => d.A.X)));
            Assert.True(a.TitleBlock!.Center.Y < rows[1]);

            // Trục cao độ (24/11): nét trục ngang ở sàn tầng này (0) + sàn tầng trên (3300), từ mép trái viền tới mũi cos.
            List<DeployLine> levelAxes = a.Lines.Where(l => l.Kind == DeployStroke.Axis && Near(l.Line.Start.Y, l.Line.End.Y, 1e-6)).ToList();
            Assert.Equal(new[] { 0.0, 3300.0 }, levelAxes.Select(l => Math.Round(l.Line.Start.Y, 3)).OrderBy(y => y));
            double markX = a.Symbols.First(y => y.Kind == DeploySymbolKinds.Level).At.X;
            Assert.All(levelAxes, l => Assert.Equal(markX, Math.Max(l.Line.Start.X, l.Line.End.X), 6));
            Assert.All(levelAxes, l => Assert.Equal(bLeft, Math.Min(l.Line.Start.X, l.Line.End.X), 6));
        }

        [Fact]
        public void Square_Frame_Has_Four_Corners_And_No_Frame_By_Default()
        {
            DeployPolyline rect = RoomDeployRules.FramePolyline(0, 0, 100, 50, 0, (a, b) => new Vector2(a, b));
            Assert.Equal(4, rect.Points.Count);
            Assert.All(rect.Bulges, b => Assert.Equal(0, b));

            RoomDeployDrawing drawing = RoomDeployRules.Build(Box(), new RoomDeploy { AutoScale = false });
            Assert.All(drawing.Views, v => Assert.Null(v.Frame));
        }

        [Fact]
        public void Around_Layout_Puts_Sections_On_Their_Side_Without_Overlap()
        {
            RoomDeployDrawing drawing = RoomDeployRules.Build(Box(), new RoomDeploy { AutoScale = false });
            RoomViewDrawing plan = drawing.Views[0];

            Assert.True(View(drawing, "A").PlacedMin.Y > plan.PlacedMax.Y);
            Assert.True(View(drawing, "B").PlacedMin.X > plan.PlacedMax.X);
            Assert.True(View(drawing, "C").PlacedMax.Y < plan.PlacedMin.Y);
            Assert.True(View(drawing, "D").PlacedMax.X < plan.PlacedMin.X);
            Assert.Equal(View(drawing, "B").Offset.Y, View(drawing, "D").Offset.Y, 3); // B / D cùng chân sàn
            for (int i = 0; i < drawing.Views.Count; i++)
            {
                for (int j = i + 1; j < drawing.Views.Count; j++)
                {
                    RoomViewDrawing p = drawing.Views[i];
                    RoomViewDrawing q = drawing.Views[j];
                    bool overlap = p.PlacedMin.X < q.PlacedMax.X && q.PlacedMin.X < p.PlacedMax.X && p.PlacedMin.Y < q.PlacedMax.Y && q.PlacedMin.Y < p.PlacedMax.Y;
                    Assert.False(overlap, $"{p.Key} chồng {q.Key}");
                }
            }
        }

        [Fact]
        public void Row_And_Grid_Layouts_Align_Floor_Lines()
        {
            RoomDeployDrawing row = RoomDeployRules.Build(Box(), new RoomDeploy { AutoScale = false, Layout = RoomDeployLayouts.Row });
            List<RoomViewDrawing> sections = row.Views.Where(v => v.Kind == RoomViewDrawing.ElevationKind).ToList();
            Assert.All(sections, s => Assert.Equal(sections[0].Offset.Y, s.Offset.Y, 3));
            for (int i = 1; i < row.Views.Count; i++)
            {
                Assert.True(row.Views[i].PlacedMin.X > row.Views[i - 1].PlacedMax.X);
            }

            RoomDeployDrawing grid = RoomDeployRules.Build(Box(), new RoomDeploy { AutoScale = false, Layout = RoomDeployLayouts.Grid });
            List<RoomViewDrawing> g = grid.Views.Where(v => v.Kind == RoomViewDrawing.ElevationKind).ToList();
            Assert.Equal(g[0].Offset.Y, g[1].Offset.Y, 3);
            Assert.Equal(g[2].Offset.Y, g[3].Offset.Y, 3);
            Assert.True(g[2].Offset.Y < g[0].Offset.Y);
        }

        [Fact]
        public void Auto_Scale_Picks_Largest_Standard_Scale_That_Fits_Paper()
        {
            var deploy = new RoomDeploy { Paper = "A2", Landscape = true, AutoScale = true };

            RoomDeployDrawing drawing = RoomDeployRules.Build(Box(), deploy);

            Assert.True(drawing.Sheet.Fits);
            Assert.Equal("A2", drawing.Sheet.Paper);
            Assert.Contains(drawing.Scale, RoomDeployRules.StandardScales);
            int index = RoomDeployRules.StandardScales.ToList().IndexOf(drawing.Scale);
            if (index > 0)
            {
                RoomDeployDrawing bigger = RoomDeployRules.Build(Box(), new RoomDeploy { AutoScale = false, Paper = "A2", Scale = RoomDeployRules.StandardScales[index - 1] });
                Assert.False(bigger.Sheet.Fits);
            }

            RoomDeployDrawing tooSmall = RoomDeployRules.Build(Box(), new RoomDeploy { AutoScale = false, Paper = "A4", Landscape = false, Scale = 20 });
            Assert.False(tooSmall.Sheet.Fits);
            Assert.Contains(tooSmall.Warnings, w => w.Contains("A4"));
        }

        [Fact]
        public void Chosen_Paper_Tries_Other_Layouts_Then_Suggests_Bigger_Paper()
        {
            // Quanh mặt bằng gần vuông → khổ ngang tự đổi sang lưới / hàng nếu vừa (người dùng 03/11: khung A3 đè lên hình).
            // 25/11: dim 4 phía + cột ghi chú vật liệu hai bên làm mỗi mặt cắt rộng thêm ~4 m → bộ mẫu cần A2.
            RoomDeployDrawing auto = RoomDeployRules.Build(Box(), new RoomDeploy { Paper = "A2", Landscape = true, AutoScale = true });
            Assert.True(auto.Sheet.Fits);
            Assert.Equal("A2", auto.Sheet.PlacePaper);

            // Người dùng tự chọn khổ + tỷ lệ (bỏ Tự): giữ đúng khổ đã chọn dù hình tràn — chỉ cảnh báo, gợi ý khổ vừa (người dùng chốt 23/11).
            RoomDeployDrawing tight = RoomDeployRules.Build(Box(), new RoomDeploy { AutoScale = false, Paper = "A4", Landscape = true, Scale = 50 });
            Assert.False(tight.Sheet.Fits);
            Assert.NotEqual(string.Empty, tight.Sheet.SuggestedPaper);
            Assert.Equal("A4", tight.Sheet.PlacePaper);
            Assert.True(tight.Sheet.PlaceLandscape);
            (Vector2 min, Vector2 max) = TPArch.Core.Sheets.SheetFit.DrawingArea(tight.Sheet.SuggestedPaper, tight.Sheet.SuggestedLandscape, tight.Scale);
            Assert.True(max.X - min.X >= tight.Max.X - tight.Min.X);
            Assert.True(max.Y - min.Y >= tight.Max.Y - tight.Min.Y);
            Assert.Contains(tight.Warnings, w => w.Contains("A4") && w.Contains(tight.Sheet.SuggestedPaper));
        }

        [Fact]
        public void Sheet_Per_View_Uses_One_Common_Scale_Where_Every_View_Fits()
        {
            var deploy = new RoomDeploy { SheetPerView = true, Paper = "A4", Landscape = true, AutoScale = true };

            RoomDeployDrawing drawing = RoomDeployRules.Build(Box(), deploy);

            // B6a (người dùng chốt 16/11): cả bộ cùng tỷ lệ — tỷ lệ chi tiết nhất mà MỌI hình vừa khổ chuẩn; chi tiết hơn một bậc thì có hình không vừa.
            Assert.Single(drawing.Views.Select(v => v.Scale).Distinct());
            Assert.Equal(drawing.Scale, drawing.Views[0].Scale);
            int index = RoomDeployRules.StandardScales.ToList().IndexOf(drawing.Scale);
            if (index > 0)
            {
                RoomDeployDrawing finer = RoomDeployRules.Build(Box(), new RoomDeploy { SheetPerView = true, Paper = "A4", AutoScale = false, Scale = RoomDeployRules.StandardScales[index - 1] });
                Assert.Contains(finer.Sheets, x => !x.Fits);
            }

            Assert.Equal(drawing.Views.Count, drawing.Sheets.Count);
            for (int i = 0; i < drawing.Views.Count; i++)
            {
                RoomViewDrawing view = drawing.Views[i];
                DeploySheet sheet = drawing.Sheets[i];
                Assert.Equal(view.Key, sheet.Key);
                Assert.True(sheet.Fits);
                Assert.Equal("A4", sheet.PlacePaper);
                Assert.Contains(view.Scale, RoomDeployRules.StandardScales);
                (Vector2 min, Vector2 max) = TPArch.Core.Sheets.SheetFit.DrawingArea(sheet.PlacePaper, sheet.PlaceLandscape, view.Scale);
                Assert.True(view.PlacedMin.X >= sheet.Origin.X + min.X - 1 && view.PlacedMax.X <= sheet.Origin.X + max.X + 1);
                Assert.True(view.PlacedMin.Y >= sheet.Origin.Y + min.Y - 1 && view.PlacedMax.Y <= sheet.Origin.Y + max.Y + 1);
                if (i > 0)
                {
                    Assert.True(sheet.Origin.X > drawing.Sheets[i - 1].Origin.X + drawing.Sheets[i - 1].Width); // xếp hàng, không chồng
                }
            }

            // Mặt cắt nhỏ hơn mặt bằng → có thể tỷ lệ lớn hơn; không tự = mọi hình cùng tỷ lệ của bộ.
            RoomDeployDrawing fixedScale = RoomDeployRules.Build(Box(), new RoomDeploy { AutoScale = false, SheetPerView = true, Scale = 50 });
            Assert.All(fixedScale.Views, v => Assert.Equal(50, v.Scale));
            Assert.All(fixedScale.Sheets, x => Assert.True(x.Fits));
        }

        [Fact]
        public void New_Deploy_Is_Auto_On_Standard_A3()
        {
            var deploy = new RoomDeploy { SheetPerView = true };
            Assert.True(deploy.AutoScale);

            RoomDeployDrawing drawing = RoomDeployRules.Build(Box(), deploy);

            Assert.All(drawing.Sheets, x => Assert.Equal(RoomDeploy.DefaultPaper, x.PlacePaper));
            Assert.All(drawing.Sheets, x => Assert.True(x.Fits));
            Assert.Equal(string.Empty, deploy.Paper); // không đổi bộ của bên gọi
        }

        [Fact]
        public void Too_Long_Room_Moves_To_Bigger_Paper()
        {
            // Phòng dài 60 m: A3 ở 1/100 không vừa → khổ lớn hơn (người dùng chốt B6).
            Room room = MakeRoom(0, 0, 60000, 0, 60000, 3000, 0, 3000);
            var input = new RoomDeployInput { Room = room, WallMargin = 200, UpperLevelElevation = 3300 };

            RoomDeployDrawing drawing = RoomDeployRules.Build(input, new RoomDeploy { SheetPerView = true });

            string paper = drawing.Sheets[0].PlacePaper;
            Assert.True(SheetPapers.All.ToList().IndexOf(paper) > SheetPapers.All.ToList().IndexOf("A3"), paper);
            Assert.All(drawing.Sheets, x => Assert.Equal(paper, x.PlacePaper));
            Assert.All(drawing.Sheets, x => Assert.True(x.Fits));
        }

        [Fact]
        public void View_Sheet_Override_Keeps_Own_Scale_And_Paper()
        {
            var deploy = new RoomDeploy { SheetPerView = true };
            deploy.ViewSheets.Add(new DeployViewSheet { Key = "plan", Paper = "A2", Landscape = false, Scale = 20 });

            RoomDeployDrawing drawing = RoomDeployRules.Build(Box(), deploy);

            RoomViewDrawing plan = drawing.Views.Single(v => v.Key == "plan");
            DeploySheet planSheet = drawing.Sheets.Single(x => x.Key == "plan");
            Assert.Equal(20, plan.Scale);
            Assert.Equal("A2", planSheet.Paper);
            Assert.False(planSheet.Landscape);
            Assert.Equal("A2", planSheet.PlacePaper); // khổ riêng người dùng chọn: giữ đúng kể cả khi không vừa (23/11)
            Assert.False(planSheet.PlaceLandscape);
            Assert.All(drawing.Views.Where(v => v.Key != "plan"), v => Assert.Equal(drawing.Scale, v.Scale));

            RoomDeploy back = RoomDeployStorage.Serializer.Unwrap(RoomDeployStorage.Serializer.Wrap(deploy));
            Assert.Equal(20, back.ViewSheet("plan")!.Scale);
            Assert.Null(back.ViewSheet("A"));
        }

        [Fact]
        public void Sheet_Places_Follow_Sheets_And_Map_Handles_By_Key()
        {
            var deploy = new RoomDeploy { SheetPerView = true };
            RoomDeployDrawing drawing = RoomDeployRules.Build(Box(), deploy);
            deploy.SheetKeys.AddRange(drawing.Sheets.Select(x => x.Key).Reverse()); // khung đặt theo thứ tự khác → gắn theo khóa
            deploy.SheetHandles.AddRange(Enumerable.Range(1, drawing.Sheets.Count).Select(i => (long)(100 + i)));
            var origin = new Vector2(1000, 2000);

            List<DeploySheetPlace> places = RoomDeployRules.SheetPlaces(drawing, deploy, origin);

            Assert.Equal(drawing.Sheets.Count, places.Count);
            for (int i = 0; i < places.Count; i++)
            {
                DeploySheet sheet = drawing.Sheets[i];
                Assert.Equal(sheet.Key, places[i].Key);
                Assert.Equal(deploy.SheetHandles[deploy.SheetKeys.IndexOf(sheet.Key)], places[i].Handle);
                Assert.Equal(origin.X + sheet.Origin.X, places[i].X, 6);
                Assert.Equal(sheet.PlacePaper, places[i].Paper);
                Assert.Equal(drawing.Views[i].Scale, places[i].Scale);
            }
        }

        [Fact]
        public void Attach_Sheet_Handles_After_Frames_Are_Placed()
        {
            var deploy = new RoomDeploy { SheetPerView = true };
            RoomDeployDrawing drawing = RoomDeployRules.Build(Box(), deploy);
            deploy.SheetLayout = RoomDeployRules.SheetPlaces(drawing, deploy, Vector2.Zero); // lúc vẽ chưa có khung → handle 0
            Assert.All(deploy.SheetLayout, p => Assert.Equal(0, p.Handle));

            foreach (DeploySheet sheet in drawing.Sheets)
            {
                deploy.SheetKeys.Add(sheet.Key);
                deploy.SheetHandles.Add(500 + deploy.SheetHandles.Count);
            }

            RoomDeployRules.AttachSheetHandles(deploy);

            Assert.Equal(Enumerable.Range(0, drawing.Sheets.Count).Select(i => (long)(500 + i)), deploy.SheetLayout.Select(p => p.Handle));
        }

        [Fact]
        public void Old_Deploy_Without_Sheet_Keys_Maps_Frames_By_View_Order()
        {
            var deploy = new RoomDeploy { SheetPerView = true };
            deploy.Elevations.Add(new RoomDeployElevation { Name = "A", Enabled = true });
            deploy.Elevations.Add(new RoomDeployElevation { Name = "B", Enabled = false });
            deploy.Elevations.Add(new RoomDeployElevation { Name = "C", Enabled = true });
            deploy.PlanTemplateIds.Add("t1");
            deploy.SheetHandles.AddRange(new long[] { 11, 12, 13, 14 });

            Assert.Equal(new[] { "plan", "A", "C", "t1" }, RoomDeployRules.ViewKeys(deploy));
            Assert.Equal("C", RoomDeployRules.SheetKey(deploy, 2)); // lỗi thử 16/11: khung mặt cắt bị coi là khung chung
            Assert.Equal(string.Empty, RoomDeployRules.SheetKey(deploy, 9));
            deploy.SheetKeys.AddRange(new[] { "plan", "C", "A", "t1" });
            Assert.Equal("A", RoomDeployRules.SheetKey(deploy, 2));
        }

        [Fact]
        public void Old_Deploy_With_Frame_Count_Not_Matching_Views_Maps_No_Frame()
        {
            var deploy = new RoomDeploy { SheetPerView = true };
            RoomDeployDrawing first = RoomDeployRules.Build(Box(), deploy);
            deploy.Elevations = first.Elevations.Select(e => e.Clone()).ToList();
            deploy.SheetHandles.AddRange(first.Sheets.Select((x, i) => (long)(900 + i))); // bộ cũ: không có SheetKeys
            deploy.Elevations[0].Enabled = false; // tắt một mặt cắt sau khi đặt khung → thứ tự lệch

            RoomDeployDrawing drawing = RoomDeployRules.Build(Box(), deploy);
            List<DeploySheetPlace> places = RoomDeployRules.SheetPlaces(drawing, deploy, Vector2.Zero);

            Assert.NotEmpty(places);
            Assert.All(places, p => Assert.Equal(0, p.Handle)); // không dời nhầm khung của hình khác
            Assert.Equal(string.Empty, RoomDeployRules.SheetKey(deploy, 1));
        }

        [Fact]
        public void Override_View_Keeps_Its_Scale_In_Sheet_Places_For_Old_Deploy()
        {
            var deploy = new RoomDeploy { SheetPerView = true };
            RoomDeployDrawing first = RoomDeployRules.Build(Box(), deploy);
            deploy.Elevations = first.Elevations.Select(e => e.Clone()).ToList(); // như sau lần vẽ đầu (Remember)
            deploy.SheetHandles.AddRange(first.Sheets.Select((x, i) => (long)(900 + i))); // bộ cũ: không có SheetKeys
            string last = first.Views.Last().Key;
            deploy.ViewSheets.Add(new DeployViewSheet { Key = last, Paper = "A3", Landscape = true, Scale = 100 });

            RoomDeployDrawing drawing = RoomDeployRules.Build(Box(), deploy);
            List<DeploySheetPlace> places = RoomDeployRules.SheetPlaces(drawing, deploy, Vector2.Zero);

            DeploySheetPlace own = places.Single(p => p.Key == last);
            Assert.Equal(100, own.Scale);
            Assert.Equal(900 + first.Sheets.Count - 1, own.Handle);
            Assert.All(places.Where(p => p.Key != last), p => Assert.Equal(drawing.Scale, p.Scale));
        }

        [Fact]
        public void Single_Sheet_Place_Centers_Deploy_In_Drawing_Area()
        {
            var deploy = new RoomDeploy { SheetPerView = false, SheetHandle = 77 };
            RoomDeployDrawing drawing = RoomDeployRules.Build(Box(), deploy);
            var origin = new Vector2(500, -300);

            DeploySheetPlace place = Assert.Single(RoomDeployRules.SheetPlaces(drawing, deploy, origin));

            Assert.Equal(77, place.Handle);
            (Vector2 min, Vector2 max) = TPArch.Core.Sheets.SheetFit.DrawingArea(place.Paper, place.Landscape, place.Scale);
            Vector2 areaCenter = new Vector2(place.X, place.Y) + ((min + max) / 2);
            Vector2 drawingCenter = origin + ((drawing.Min + drawing.Max) / 2);
            Assert.Equal(drawingCenter.X, areaCenter.X, 6);
            Assert.Equal(drawingCenter.Y, areaCenter.Y, 6);
        }

        [Fact]
        public void Auto_Paper_Chooses_Smallest_That_Fits()
        {
            RoomDeployDrawing drawing = RoomDeployRules.Build(Box(), new RoomDeploy { AutoScale = false, Scale = 50 });

            Assert.True(drawing.Sheet.Fits);
            Assert.Contains(drawing.Sheet.Paper, SheetPapers.All);
        }

        [Fact]
        public void Disabled_Section_Is_Skipped_And_Scenario_Plan_Added()
        {
            RoomDeployInput input = Box();
            List<RoomDeployElevation> elevations = RoomDeployRules.DefaultElevations(RoomGeometry.Analyze(input.Room.Points));
            elevations[1].Enabled = false;
            var deploy = new RoomDeploy { AutoScale = false, Elevations = elevations, PlanTemplateIds = new List<string> { "t1", "gone" } };

            RoomDeployDrawing drawing = RoomDeployRules.Build(input, deploy, new[] { ("t1", "Mặt bằng lát sàn") });

            Assert.DoesNotContain(drawing.Views, v => v.Key == "B");
            RoomViewDrawing scenario = drawing.Views.Single(v => v.Kind == RoomViewDrawing.ScenarioKind);
            Assert.Equal("t1", scenario.Key);
            Assert.StartsWith("MẶT BẰNG LÁT SÀN", scenario.Title);
            Assert.Contains(drawing.Warnings, w => w.Contains("kịch bản"));
            Assert.Equal(3, drawing.Views[0].Symbols.Single(y => y.Kind == DeploySymbolKinds.Elevation).Attributes.Count(x => x.Value.Length > 0)); // ô mặt cắt tắt để trống
        }

        [Fact]
        public void Sources_Describe_Openings_Walls_And_Room()
        {
            RoomDeployInput input = Box();
            RoomDeployDrawing drawing = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false });

            RoomOpening window = input.Openings.Single(o => o.Code == "S1");
            Assert.StartsWith("Cửa sổ S1 · 1200×1400", drawing.Sources[window.OpeningId]);
            Assert.StartsWith("Tường", drawing.Sources[input.Walls[0].Id]);
            Assert.StartsWith("Phòng P1", drawing.Sources["r1"]);
        }

        [Fact]
        public void Resolve_Keeps_Edge_Or_Repicks_By_Direction()
        {
            RoomAnalysis box = RoomGeometry.Analyze(MakeRoom(0, 0, 4000, 0, 4000, 3000, 0, 3000).Points);
            List<RoomDeployElevation> saved = RoomDeployRules.DefaultElevations(box);

            Assert.Equal(saved.Select(e => e.EdgeIndex), RoomDeployRules.ResolveElevations(box, saved).Select(e => e.EdgeIndex));
            Assert.Equal(4, RoomDeployRules.ResolveElevations(box, null).Count);

            RoomAnalysis moved = RoomGeometry.Analyze(MakeRoom(0, 0, 2000, -500, 4000, 0, 4000, 3000, 0, 3000).Points);
            List<RoomDeployElevation> resolved = RoomDeployRules.ResolveElevations(moved, saved, new List<string>());
            RoomEdge topEdge = moved.Edges[resolved[0].EdgeIndex];
            Assert.Equal(3000, topEdge.Start.Y, 3);
            Assert.Equal(3000, topEdge.End.Y, 3);
        }

        [Fact]
        public void Resolve_Disables_When_No_Edge_Faces_Old_Direction()
        {
            RoomAnalysis triangle = RoomGeometry.Analyze(MakeRoom(0, 0, 4000, 0, 2000, 3000).Points);
            var warnings = new List<string>();
            var east = new List<RoomDeployElevation> { new RoomDeployElevation { Name = "B", EdgeIndex = 9, LookAngle = 0, Enabled = true } };
            Assert.True(RoomDeployRules.ResolveElevations(triangle, east, warnings)[0].Enabled);
            var north = new List<RoomDeployElevation> { new RoomDeployElevation { Name = "X", EdgeIndex = 9, LookAngle = Math.PI / 2, Enabled = true } };
            Assert.False(RoomDeployRules.ResolveElevations(triangle, north, warnings)[0].Enabled);
        }

        [Fact]
        public void Openings_Found_With_Codes_Heights_And_Hinge()
        {
            RoomDeployInput input = Box();
            input.Walls[0].BaseElevation = 3300;
            input.Walls[0].LevelId = "x";
            input.Room.LevelId = "y";
            input.Walls[2].Openings[0].Hinge = OpeningHinge.End;

            List<RoomOpening> openings = RoomDeployRules.Openings(input.Room, input.Walls, o => o.Name == "S1" ? "CS-01" : string.Empty);

            RoomOpening window = Assert.Single(openings);
            Assert.Equal("CS-01", window.Code);
            Assert.Equal(900, window.Bottom, 3);
            Assert.Equal(2300, window.Top, 3);
            Assert.Equal(OpeningHinge.End, window.Hinge);
            Assert.True(window.IsWindow);
        }

        [Fact]
        public void Rotated_And_Polygon_Rooms_Build()
        {
            double a = 30 * Math.PI / 180;
            var corners = new[] { new Vector2(0, 0), new Vector2(5000, 0), new Vector2(5000, 3000), new Vector2(0, 3000) }
                .Select(p => new Vector2((p.X * Math.Cos(a)) - (p.Y * Math.Sin(a)), (p.X * Math.Sin(a)) + (p.Y * Math.Cos(a)))).ToList();
            RoomDeployDrawing rotated = RoomDeployRules.Build(new RoomDeployInput { Room = MakeRoom(corners.SelectMany(p => new[] { p.X, p.Y }).ToArray()) }, new RoomDeploy { AutoScale = false });
            Assert.Equal(5, rotated.Views.Count);
            Assert.Contains(rotated.Views[0].Dims, d => d.Text == "5000");
            Assert.Contains(View(rotated, "A").Dims, d => d.Text == "5000");
            Assert.NotEmpty(rotated.Views[0].Polylines); // phòng không tường → biên phòng

            RoomDeployDrawing pentagon = RoomDeployRules.Build(new RoomDeployInput { Room = MakeRoom(0, 0, 5000, 0, 5000, 3000, 2500, 4500, 0, 3000) }, new RoomDeploy { AutoScale = false });
            Assert.Equal(1 + pentagon.Elevations.Count(e => e.Enabled), pentagon.Views.Count);
            Assert.All(pentagon.Views.Where(v => v.Kind == RoomViewDrawing.ElevationKind), v => Assert.NotEmpty(v.Hatches));
        }

        [Fact]
        public void Inward_Depth_Stops_At_Opposite_Wall()
        {
            List<Vector2> l = new[] { new Vector2(0, 0), new Vector2(6000, 0), new Vector2(6000, 2000), new Vector2(4000, 2000), new Vector2(4000, 4000), new Vector2(0, 4000) }.ToList();

            Assert.Equal(4000, RoomDeployRules.InwardDepth(l, new Vector2(2000, 4000), new Vector2(0, 1)), 3);
            Assert.Equal(2000, RoomDeployRules.InwardDepth(l, new Vector2(5000, 0), new Vector2(0, -1)), 3);
        }

        [Fact]
        public void Deploy_Json_Defaults_And_Round_Trip()
        {
            RoomDeploy empty = JsonCodec.Deserialize<RoomDeploy>("{}");
            Assert.Equal(50, empty.Scale);
            Assert.Equal(RoomDeployLayouts.Around, empty.Layout);
            Assert.True(empty.ShowDims && empty.ShowLevels && empty.ShowTitles && !empty.ShowOpeningCodes);
            Assert.Equal(string.Empty, empty.Paper);
            Assert.True(empty.Landscape);
            Assert.False(empty.Frame.Enabled);
            Assert.Empty(empty.Handles);

            var deploy = new RoomDeploy
            {
                AutoScale = false,
                RoomId = "r1",
                Layout = RoomDeployLayouts.Grid,
                Scale = 30,
                Paper = "a3",
                Elevations = new List<RoomDeployElevation> { new RoomDeployElevation { Name = "A", EdgeIndex = 2, LookAngle = 1.5, Enabled = false, ShowBeams = false } },
                PlanTemplateIds = new List<string> { "t1" },
                SheetHandle = 42,
                Handles = new List<long> { 7, 9 },
            };
            deploy.Frame.Style = DeployFrameStyles.Rounded;
            deploy.Frame.Targets = new List<string> { "A" };
            RoomDeploy back = RoomDeployStorage.Serializer.Unwrap(RoomDeployStorage.Serializer.Wrap(deploy));

            Assert.Equal(RoomDeployLayouts.Grid, back.Layout);
            Assert.Equal("A3", back.Paper);
            Assert.False(back.Elevations[0].ShowBeams);
            Assert.True(back.Elevations[0].ShowDims);
            Assert.Equal(new long[] { 7, 9 }, back.Handles);
            Assert.True(back.Frame.Applies("a"));
            Assert.False(back.Frame.Applies("plan"));
            Assert.Equal(42, back.SheetHandle);
            Assert.Equal(string.Empty, ViewCategories.ForDataType(RoomDeployStorage.DataType));
        }

        [Fact]
        public void Room_Construction_Fill_Sync_And_Json()
        {
            Room room = MakeRoom(0, 0, 4000, 0, 4000, 3000, 0, 3000);
            var defaults = new ConstructionSettings();

            Assert.True(RoomRules.FillConstruction(room, defaults));
            Assert.Equal(50, room.FloorFinishThickness);
            Assert.Equal(9, room.CeilingThickness);
            Assert.Equal(120, room.SlabThickness);
            Assert.Equal(100, room.SkirtingHeight);
            Assert.False(RoomRules.FillConstruction(room, defaults)); // đã có → không chép lại

            room.FloorLayers[0].Thickness = 20;
            RoomRules.SyncLayers(room);
            Assert.Equal(60, room.FloorFinishThickness);
            Assert.Equal(-60, room.StructuralFloorElevation, 6);

            Room back = room.Clone();
            Assert.Equal(2, back.FloorLayers.Count);
            Assert.Equal(ConstructionMaterials.Gypsum, back.CeilingLayers[0].MaterialId);
            Room old = JsonCodec.Deserialize<Room>("{\"id\":\"x\",\"boundary\":[]}");
            Assert.Empty(old.FloorLayers);
            Assert.Equal(0, old.SlabThickness);
        }

        [Fact]
        public void Section_Cutter_Max_Depth_Drops_Far_Solids()
        {
            var near = new SectionSolid(SolidKinds.Wall, new List<Vector2> { new Vector2(0, 1000), new Vector2(1000, 1000), new Vector2(1000, 1200), new Vector2(0, 1200) }, 0, 3000);
            var far = new SectionSolid(SolidKinds.Wall, new List<Vector2> { new Vector2(2000, 5000), new Vector2(3000, 5000), new Vector2(3000, 5200), new Vector2(2000, 5200) }, 0, 3000);

            SectionDrawing all = SectionCutter.Build(new Vector2(0, 0), new Vector2(4000, 0), true, new[] { near, far }, cut: false);
            SectionDrawing limited = SectionCutter.Build(new Vector2(0, 0), new Vector2(4000, 0), true, new[] { near, far }, cut: false, maxDepth: 2000);

            Assert.True(all.Beyond.Count > limited.Beyond.Count);
            Assert.All(limited.Beyond, l => Assert.True(Math.Max(l.Start.X, l.End.X) <= 1000 + 1));
        }

        [Fact]
        public void Polygon_And_Segment_Clip_To_Rect()
        {
            var square = new List<Vector2> { new Vector2(-50, -50), new Vector2(50, -50), new Vector2(50, 50), new Vector2(-50, 50) };
            List<Vector2> clipped = PolygonClip.ToRect(square, 0, 0, 100, 100);
            Assert.Equal(2500, Math.Abs(Polyline2.SignedArea(clipped)), 6);
            Assert.Empty(PolygonClip.ToRect(square, 200, 200, 300, 300));

            Segment2? seg = PolygonClip.Segment(new Segment2(new Vector2(-100, 50), new Vector2(200, 50)), 0, 0, 100, 100);
            Assert.NotNull(seg);
            Assert.Equal(0, seg!.Value.Start.X, 6);
            Assert.Equal(100, seg.Value.End.X, 6);
            Assert.Null(RoomDeployRules.ClipSegment(new Segment2(new Vector2(-100, 150), new Vector2(200, 150)), 0, 100, 0, 100));
        }

        [Fact]
        public void Label_Placement_Avoids_Obstacle_And_Stays_Inside()
        {
            var room = new List<Vector2> { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 3000), new Vector2(0, 3000) };
            var obstacle = new List<Vector2> { new Vector2(1000, 500), new Vector2(3000, 500), new Vector2(3000, 2500), new Vector2(1000, 2500) };

            Vector2 at = LabelPlacement.Find(room, 600, 300, new[] { obstacle }, new Vector2(2000, 1500));

            Assert.True(RegionFinder.Contains(room, at));
            Assert.False(at.X > 700 && at.X < 3300 && at.Y > 350 && at.Y < 2650);
            Assert.Equal(new Vector2(2000, 1500), LabelPlacement.Find(room, 600, 300, null, new Vector2(2000, 1500)));
        }

        [Fact]
        public void Cut_Wall_Hides_Seen_Door_Finishes_And_Hanger_Hatch_Behind_It()
        {
            // Người dùng 04/12 (ảnh MẶT CẮT B): tường 100 bị cắt giữa phòng mà cửa 2800 phía sau, lớp sàn, tấm trần, hatch ty treo vẽ xuyên qua.
            static List<Vector2> Box(double x0, double y0, double x1, double y1) => new List<Vector2> { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };
            DeployPolyline Shape(List<Vector2> pts, DeployStroke kind, DeploySource source)
            {
                var p = new DeployPolyline { Closed = true, Kind = kind, Source = source };
                p.Points.AddRange(pts);
                p.Bulges.AddRange(pts.Select(_ => 0.0));
                return p;
            }

            RoomViewDrawing Build()
            {
                var view = new RoomViewDrawing();
                view.Polylines.Add(Shape(Box(1900, -50, 2000, 3480), DeployStroke.Cut, new DeploySource(SolidKinds.Wall, "w")));
                view.Polylines.Add(Shape(Box(0, 0, 2800, 2200), DeployStroke.Visible, new DeploySource("opening", "d")));
                view.Polylines.Add(Shape(Box(-500, 2800, 4000, 2809), DeployStroke.Cut, new DeploySource(DeployParts.Ceiling, "r")));
                view.Lines.Add(new DeployLine(new Segment2(new Vector2(-500, 0), new Vector2(4000, 0)), DeployStroke.Cut, new DeploySource(DeployParts.Floor, "r")));
                view.Lines.Add(new DeployLine(new Segment2(new Vector2(1950, 0), new Vector2(1950, 2800)), DeployStroke.Visible)); // nét thấy nằm sau tường
                view.Lines.Add(new DeployLine(new Segment2(new Vector2(2000, 0), new Vector2(2000, 2800)), DeployStroke.Visible)); // nét thấy trùng mặt tường: giữ
                var hanger = new DeployHatch { Pattern = "ANSI31" };
                hanger.Loops.Add(Box(-500, 2839, 4000, 3480));
                view.Hatches.Add(hanger);
                return view;
            }

            bool Crosses(Segment2 s) => Math.Max(s.Start.X, s.End.X) > 1900.5 + 1e-6 && Math.Min(s.Start.X, s.End.X) < 1999.5 - 1e-6;
            IEnumerable<Segment2> Edges(RoomViewDrawing v) => v.Polylines.Where(p => p.Source.Kind != SolidKinds.Wall)
                .SelectMany(p => Polyline2.Segments(p.Points, p.Closed)).Concat(v.Lines.Select(l => l.Line));

            RoomViewDrawing hidden = Build();
            RoomDeployRules.HideBehindCuts(hidden);

            Assert.DoesNotContain(Edges(hidden), Crosses);
            Assert.Single(hidden.Polylines, p => p.Source.Kind == SolidKinds.Wall && p.Closed); // khối cắt giữ nguyên
            Assert.Equal(2, hidden.Polylines.Count(p => p.Source.Kind == "opening")); // cửa thấy: hai phần hai bên tường, polyline hở
            Assert.All(hidden.Polylines.Where(p => p.Source.Kind == "opening"), p => Assert.False(p.Closed));
            Assert.Equal(2, hidden.Polylines.Count(p => p.Source.Kind == DeployParts.Ceiling));
            Assert.Contains(hidden.Lines, l => Math.Abs(l.Line.Start.X - 2000) < 1e-6 && Math.Abs(l.Line.End.X - 2000) < 1e-6);
            Assert.Equal(2, hidden.Hatches.Count);
            Assert.All(hidden.Hatches, h => Assert.True(h.Outer.Max(p => p.X) <= 1900 + 1e-6 || h.Outer.Min(p => p.X) >= 2000 - 1e-6));
            Assert.DoesNotContain(hidden.Lines, l => l.Kind == DeployStroke.Hidden);

            // Bật "Nét khuất" ở panel viền: phần cửa / nét thấy bị che thành nét đứt; lớp sàn / trần không (chúng dừng ở mặt tường, không chạy sau tường).
            RoomViewDrawing dashed = Build();
            RoomDeployRules.HideBehindCuts(dashed, dashed: true);
            List<DeployLine> dash = dashed.Lines.Where(l => l.Kind == DeployStroke.Hidden).ToList();
            Assert.Equal(3, dash.Count); // cạnh dưới + cạnh trên cửa + nét thấy x = 1950
            Assert.All(dash, l => Assert.True(l.Source.Kind != DeployParts.Floor && l.Source.Kind != DeployParts.Ceiling));
        }

        [Fact]
        public void Hide_Behind_Cuts_Leaves_View_Untouched_When_Nothing_Is_Covered()
        {
            var view = new RoomViewDrawing();
            var wall = new DeployPolyline { Closed = true, Kind = DeployStroke.Cut, Source = new DeploySource(SolidKinds.Wall, "w") };
            wall.Points.AddRange(new[] { new Vector2(0, 0), new Vector2(100, 0), new Vector2(100, 3000), new Vector2(0, 3000) });
            wall.Bulges.AddRange(new[] { 0.0, 0, 0, 0 });
            view.Polylines.Add(wall);
            var seen = new DeployLine(new Segment2(new Vector2(500, 0), new Vector2(500, 2800)), DeployStroke.Visible);
            view.Lines.Add(seen);

            RoomDeployRules.HideBehindCuts(view, dashed: true);

            Assert.Same(seen, Assert.Single(view.Lines));
            Assert.Same(wall, Assert.Single(view.Polylines));
        }

        [Fact]
        public void Collinear_Overlapping_Lines_Of_One_Source_Merge_Into_One()
        {
            // Người dùng 04/12: "gộp các đoạn thẳng trùng nhau hoặc nối tiếp đồng phẳng thành 1 nét đơn liền mạch" — cùng cấu kiện thì gộp; khác cấu kiện giữ riêng (bấm ra đúng panel).
            var wall = new DeploySource(SolidKinds.Wall, "w1");
            var view = new RoomViewDrawing();
            view.Lines.Add(new DeployLine(new Segment2(new Vector2(0, 0), new Vector2(0, 1000)), DeployStroke.Visible, wall));
            view.Lines.Add(new DeployLine(new Segment2(new Vector2(0, 800), new Vector2(0, 2000)), DeployStroke.Visible, wall));
            view.Lines.Add(new DeployLine(new Segment2(new Vector2(0, 2000), new Vector2(0, 2800)), DeployStroke.Visible, wall));
            view.Lines.Add(new DeployLine(new Segment2(new Vector2(0, 3000), new Vector2(0, 3500)), DeployStroke.Visible, new DeploySource(SolidKinds.Wall, "w2")));

            RoomDeployRules.RemoveDuplicateLines(view);

            Assert.Equal(2, view.Lines.Count);
            DeployLine merged = view.Lines.Single(l => l.Source.Id == "w1");
            Assert.Equal(2800, merged.Line.Length, 6);
        }
    }
}
