using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Core.Bim3d
{
    /// <summary>Một block có dữ liệu BIM trong Model (handle + dữ liệu Core).</summary>
    public sealed class SceneItem<T>
    {
        public SceneItem(long handle, T data)
        {
            Handle = handle;
            Data = data;
        }

        public long Handle { get; }

        public T Data { get; }
    }

    /// <summary>Đồ nội thất + vị trí / góc của block (đồ không lưu toạ độ trong dữ liệu).</summary>
    public sealed class FurniturePlacement
    {
        public FurniturePlacement(long handle, Furniture furniture, Vector2 position, double rotation)
        {
            Handle = handle;
            Furniture = furniture;
            Position = position;
            Rotation = rotation;
        }

        public long Handle { get; }

        public Furniture Furniture { get; }

        public Vector2 Position { get; }

        public double Rotation { get; }
    }

    /// <summary>Dữ liệu đầu vào đọc từ bản vẽ (lớp Cad đọc, Core dựng).</summary>
    public sealed class SceneSource
    {
        public List<SceneItem<Wall>> Walls { get; } = new List<SceneItem<Wall>>();

        public List<SceneItem<Column>> Columns { get; } = new List<SceneItem<Column>>();

        public List<SceneItem<Beam>> Beams { get; } = new List<SceneItem<Beam>>();

        public List<SceneItem<Slab>> Slabs { get; } = new List<SceneItem<Slab>>();

        public List<SceneItem<Room>> Rooms { get; } = new List<SceneItem<Room>>();

        public List<FurniturePlacement> Furniture { get; } = new List<FurniturePlacement>();

        public List<DetailView> Details { get; } = new List<DetailView>();

        public List<BuildingLevel> Levels { get; } = new List<BuildingLevel>();

        /// <summary>Mọi chỗ đặt lưới trong Model (mỗi mặt bằng tầng một chỗ) — 3D ghép các tầng theo toạ độ lưới.</summary>
        public List<PlacedGrid> Grids { get; } = new List<PlacedGrid>();

        public List<WallType> WallTypes { get; } = new List<WallType>();

        public List<DoorType> DoorTypes { get; } = new List<DoorType>();

        public List<ColumnType> ColumnTypes { get; } = new List<ColumnType>();

        public List<BeamType> BeamTypes { get; } = new List<BeamType>();

        public List<SlabType> SlabTypes { get; } = new List<SlabType>();

        public ProjectSettings Settings { get; set; } = new ProjectSettings();

        /// <summary>Bán kính bóng trục (khung bao lưới để biết cấu kiện thuộc tầng / chỗ đặt nào).</summary>
        public double BubbleRadius { get; set; } = 300;
    }

    /// <summary>
    /// Dựng mô hình 3D từ dữ liệu BIM (chặng M1, spec docs/specs/model3d/README.md): tường có lỗ cửa + lớp trát hai mặt, cửa đi / cửa sổ (khung,
    /// cánh, kính), cột, dầm, sàn, sàn hoàn thiện + trần theo phòng, nội thất dạng khối, trục lưới, mặt cao trình. Mỗi tầng ghép theo lưới như mặt cắt
    /// (<c>LocalSolids</c>). Thuần — test <c>SceneBuilderTests</c>.
    /// </summary>
    public static class SceneBuilder
    {
        public const uint WallColor = 0xFFE7E2D8;
        public const uint ConcreteColor = 0xFFB9BCC0;
        public const uint FloorColor = 0xFFD9D2C3;
        public const uint CeilingColor = 0xFFF5F5F2;
        public const uint WoodColor = 0xFFA97E55;
        public const uint FrameColor = 0xFF8E959C;
        public const uint GlassColor = 0xFF9FC9E8;
        public const uint FurnitureColor = 0xFFCDBBA0;
        public const uint InnerFinishColor = 0xFFF4F1EA;
        public const uint OuterFinishColor = 0xFFEDE3D0;

        /// <summary>Dày lớp sàn hoàn thiện / trần (mm) vẽ trong 3D.</summary>
        public const double PlateThickness = 20;

        private static readonly CultureInfo Vi = CultureInfo.InvariantCulture;

        public static BimScene Build(SceneSource source)
        {
            if (source is null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            var scene = new BimScene();
            List<MaterialDefinition> finishes = MaterialLibrary.Finishes(source.Settings);
            List<BuildingLevel> levels = ProjectRules.Sorted(source.Levels).ToList();
            scene.Levels.AddRange(levels.Select(l => new BimLevel(l.Id, l.Name, l.Elevation)));
            var frames = source.Grids.Select(g => (Frame: new BimFrame(g.OriginX, g.OriginY, g.Angle), Inside: ViewRules.Containment(g, source.BubbleRadius))).ToList();
            int outside = 0;

            BimFrame? FrameAt(Vector2 world)
            {
                if (frames.Count == 0)
                {
                    return BimFrame.Identity;
                }

                foreach ((BimFrame frame, Func<Vector2, bool> inside) in frames)
                {
                    if (inside(world))
                    {
                        return frame;
                    }
                }

                outside++;
                return null;
            }

            // Phòng trước (cần cho màu lớp trát + đồ nội thất đặt trên sàn phòng).
            var rooms = new List<(SceneItem<Room> Item, BimRoom Room, BimFrame Frame)>();
            foreach (SceneItem<Room> item in source.Rooms)
            {
                Room room = item.Data;
                if (room.Boundary.Count < 3)
                {
                    continue;
                }

                BimFrame? frame = FrameAt(Centroid(room.Points));
                if (frame is null)
                {
                    continue;
                }

                var bim = new BimRoom
                {
                    Handle = item.Handle,
                    Id = room.Id.Length > 0 ? room.Id : "room:" + item.Handle.ToString(Vi),
                    Name = (room.Number.Length > 0 ? room.Number + " " : string.Empty) + room.Name,
                    LevelId = room.LevelId,
                    Floor = room.FloorElevation,
                    Ceiling = room.FloorElevation + Math.Max(0, room.CeilingHeight),
                };
                bim.Polygon.AddRange(room.Points.Select(frame.ToLocal));
                scene.Rooms.Add(bim);
                rooms.Add((item, bim, frame));
            }

            foreach (SceneItem<Wall> item in source.Walls)
            {
                List<SectionSolid> solids = SectionSolids.FromWall(item.Data);
                if (solids.Count == 0)
                {
                    continue;
                }

                BimFrame? frame = FrameAt(solids[0].Centroid);
                if (frame is null)
                {
                    continue;
                }

                AddWall(scene, source, item, solids, frame, levels, rooms, finishes);
            }

            foreach (SceneItem<Column> item in source.Columns)
            {
                SectionSolid solid = SectionSolids.FromColumn(item.Data);
                BimFrame? frame = FrameAt(solid.Centroid);
                if (frame != null)
                {
                    AddColumn(scene, source, item, solid, frame, levels, finishes);
                }
            }

            foreach (SceneItem<Beam> item in source.Beams)
            {
                SectionSolid solid = SectionSolids.FromBeam(item.Data);
                BimFrame? frame = FrameAt(solid.Centroid);
                if (frame != null)
                {
                    AddBeam(scene, source, item, solid, frame, levels, finishes);
                }
            }

            foreach (SceneItem<Slab> item in source.Slabs)
            {
                SectionSolid solid = SectionSolids.FromSlab(item.Data);
                BimFrame? frame = FrameAt(solid.Centroid);
                if (frame != null)
                {
                    AddSlab(scene, source, item, solid, frame, levels, finishes);
                }
            }

            foreach ((SceneItem<Room> item, BimRoom room, BimFrame frame) in rooms)
            {
                AddRoom(scene, item, room, frame, levels, finishes);
            }

            foreach (FurniturePlacement placement in source.Furniture)
            {
                BimFrame? frame = FrameAt(placement.Position);
                if (frame != null)
                {
                    AddFurniture(scene, placement, frame, levels, rooms, finishes);
                }
            }

            foreach (DetailView detail in source.Details)
            {
                var center = new Vector2(detail.CenterX, detail.CenterY);
                BimFrame? frame = FrameAt(center);
                if (frame is null)
                {
                    continue;
                }

                var region = new BimRegion { Name = detail.Name, LevelId = detail.LevelId };
                region.Corners.AddRange(DetailRules.Corners(center, detail.Angle, detail.Width, detail.Height).Select(frame.ToLocal));
                scene.Regions.Add(region);
            }

            AddGrid(scene, source, levels);
            AssignRooms(scene);
            if (outside > 0)
            {
                scene.Warnings.Add($"{outside} đối tượng nằm ngoài mọi lưới trục (mặt bằng tầng) — không hiện trong 3D.");
            }

            return scene;
        }

        // ---------- Tường + lớp trát + cửa ----------

        private static void AddWall(BimScene scene, SceneSource source, SceneItem<Wall> item, List<SectionSolid> solids, BimFrame frame,
            List<BuildingLevel> levels, List<(SceneItem<Room> Item, BimRoom Room, BimFrame Frame)> rooms, List<MaterialDefinition> finishes)
        {
            Wall wall = item.Data;
            var mesh = new Mesh3();
            foreach (SectionSolid solid in solids)
            {
                foreach (Prism prism in Model3dRules.Prisms(solid.Map(frame.ToLocal)))
                {
                    mesh.AddPrism(prism.Footprint, prism.Bottom, prism.Top);
                }
            }

            WallType? type = WallTypeRules.Find(source.WallTypes, wall.TypeId);
            MaterialDefinition? material = source.Settings.FindMaterial(wall.MaterialId);
            (string levelId, string levelName) = Level(levels, wall.LevelId, wall.BaseElevation);
            string code = type?.Code ?? "T" + Mm(wall.Thickness);
            var element = new BimElement
            {
                Handle = item.Handle,
                Id = wall.Id,
                Kind = BimKinds3d.Wall,
                Category = BimCategories.Wall,
                Name = "Tường " + code,
                TypeId = wall.TypeId,
                TypeCode = code,
                LevelId = levelId,
                LevelName = levelName,
                MaterialName = material?.Name ?? string.Empty,
                Color = MaterialLibrary.ParseColor(material?.Color, WallColor),
                Mesh = mesh,
                Frame = frame,
                CanMove = true,
                HeightKey = BimEditKeys.Height,
                HeightValue = wall.Height,
                HeightBase = wall.BaseElevation,
            };
            double length = Polyline2.Length(wall.Points, wall.Closed);
            element.Properties.Add(new BimProperty("Thông tin", string.Empty, "Tên", wall.Name));
            element.Properties.Add(new BimProperty("Thông tin", BimEditKeys.Type, "Kiểu tường", wall.TypeId, true, BimProperty.ChoiceKind,
                source.WallTypes.Select(t => new BimChoice(t.Id, t.Code + (t.Description.Length > 0 ? " — " + t.Description : string.Empty)))));
            element.Properties.Add(new BimProperty("Kích thước", string.Empty, "Dày (mm)", Mm(wall.Thickness)));
            element.Properties.Add(new BimProperty("Kích thước", BimEditKeys.Height, "Cao (mm)", Mm(wall.Height), true, BimProperty.NumberKind));
            element.Properties.Add(new BimProperty("Kích thước", string.Empty, "Dài (m)", (length / 1000).ToString("0.00", Vi)));
            element.Properties.Add(new BimProperty("Vị trí", string.Empty, "Tầng", levelName));
            element.Properties.Add(new BimProperty("Vị trí", string.Empty, "Cao độ chân (mm)", Mm(wall.BaseElevation)));
            element.Properties.Add(new BimProperty("Vật liệu", string.Empty, "Vật liệu", material?.Name ?? "—"));
            element.Properties.Add(new BimProperty("Vật liệu", string.Empty, "Trát trái / phải",
                FinishText(wall.Finishes.Left) + " / " + FinishText(wall.Finishes.Right)));
            Finish(scene, element);

            AddWallFinish(scene, item, solids, frame, wall.Finishes.Left, true, levelId, levelName, rooms, finishes);
            AddWallFinish(scene, item, solids, frame, wall.Finishes.Right, false, levelId, levelName, rooms, finishes);
            AddOpenings(scene, source, item, frame, levelId, levelName, finishes);
        }

        /// <summary>Lớp trát một bên: tường "ảo" dày bằng lớp trát áp sát mặt lõi, cùng lỗ cửa → cùng cách cắt khúc như tường.</summary>
        private static void AddWallFinish(BimScene scene, SceneItem<Wall> item, List<SectionSolid> core, BimFrame frame, WallFinish finish, bool left,
            string levelId, string levelName, List<(SceneItem<Room> Item, BimRoom Room, BimFrame Frame)> rooms, List<MaterialDefinition> finishes)
        {
            Wall wall = item.Data;
            Wall? band = SectionSolids.FinishBand(wall, left);
            if (band is null)
            {
                return;
            }

            List<SectionSolid> solids = SectionSolids.FromWall(band);
            if (solids.Count == 0)
            {
                return;
            }

            // Màu lớp trát: theo hoàn thiện tường của phòng phía bên đó (nếu có), không thì sơn trong / ngoài nhà.
            MaterialDefinition? material = null;
            if (solids.Count == core.Count)
            {
                for (int i = 0; i < solids.Count && material is null; i++)
                {
                    Vector2 outward = solids[i].Centroid - core[i].Centroid;
                    if (outward.Length < 1e-6)
                    {
                        continue;
                    }

                    Vector2 probe = frame.ToLocal(solids[i].Centroid + (outward.Normalized() * 150));
                    BimRoom? room = rooms.Select(r => r.Room).FirstOrDefault(r => r.Polygon.Count >= 3 && RegionFinder.Contains(r.Polygon, probe)
                        && (r.LevelId.Length == 0 || levelId.Length == 0 || r.LevelId == levelId));
                    if (room != null)
                    {
                        string text = rooms.First(r => r.Room == room).Item.Data.WallFinish;
                        material = MaterialLibrary.ForFinish(finishes, text);
                    }
                }
            }

            uint fallback = finish.Type == FinishType.Outer ? OuterFinishColor : InnerFinishColor;
            var mesh = new Mesh3();
            foreach (SectionSolid solid in solids)
            {
                foreach (Prism prism in Model3dRules.Prisms(solid.Map(frame.ToLocal)))
                {
                    mesh.AddPrism(prism.Footprint, prism.Bottom, prism.Top);
                }
            }

            var element = new BimElement
            {
                Handle = item.Handle,
                Id = wall.Id + (left ? "/finish-left" : "/finish-right"),
                Kind = BimKinds3d.Wall,
                Category = BimCategories.Finish,
                Name = "Trát " + (left ? "trái" : "phải") + " " + Mm(finish.Thickness) + " — " + (material?.Name ?? (finish.Type == FinishType.Outer ? "ngoài nhà" : "trong nhà")),
                LevelId = levelId,
                LevelName = levelName,
                MaterialName = material?.Name ?? string.Empty,
                Color = MaterialLibrary.ParseColor(material?.Color, fallback),
                Mesh = mesh,
                Frame = frame,
            };
            element.Properties.Add(new BimProperty("Thông tin", string.Empty, "Lớp", left ? "Trát trái" : "Trát phải"));
            element.Properties.Add(new BimProperty("Kích thước", string.Empty, "Dày (mm)", Mm(finish.Thickness)));
            element.Properties.Add(new BimProperty("Kích thước", string.Empty, "Cao (mm)", Mm(band.Height)));
            element.Properties.Add(new BimProperty("Vật liệu", string.Empty, "Hoàn thiện", material?.Name ?? "—"));
            Finish(scene, element);
        }

        private static void AddOpenings(BimScene scene, SceneSource source, SceneItem<Wall> item, BimFrame frame, string levelId, string levelName,
            List<MaterialDefinition> finishes)
        {
            Wall wall = item.Data;
            List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
            if (path.Count < 2 || wall.Openings is null)
            {
                return;
            }

            var pathFrame = new WallPathFrame(path, wall.Closed);
            double top = wall.BaseElevation + wall.Height;
            foreach (WallOpening opening in wall.Openings)
            {
                if (opening.Width <= 0 || opening.Height <= 0 || !pathFrame.Locate(opening.Start, out int segment, out double t))
                {
                    continue;
                }

                Vector2 u = pathFrame.Direction(segment);
                Vector2 origin = pathFrame.PointAt(segment, t, wall.CenterOffset);
                Vector2 localOrigin = frame.ToLocal(origin);
                Vector2 localU = frame.ToLocal(origin + u) - localOrigin;
                double z0 = wall.BaseElevation + Math.Max(0, opening.SillHeight);
                double z1 = Math.Min(top, z0 + opening.Height);
                double w = opening.Width;
                double half = wall.Thickness / 2;
                double fw = Math.Min(Math.Max(opening.Style?.FrameWidth ?? 50, 30), w / 4);
                string symbol = opening.Symbol ?? string.Empty;
                bool window = symbol == DoorSymbol.Window || symbol == DoorSymbol.Glass;
                bool hole = symbol == DoorSymbol.Hole;
                string category = hole ? BimCategories.Opening : window ? BimCategories.Window : BimCategories.Door;
                long handle = wall.OpeningRefs != null && wall.OpeningRefs.TryGetValue(opening.Id, out long door) && door != 0 ? door : item.Handle;
                DoorType? type = DoorTypeRules.Find(source.DoorTypes, opening.TypeId);
                string code = type?.Code ?? opening.Name;
                string name = (hole ? "Lỗ mở " : window ? "Cửa sổ " : "Cửa đi ") + code;
                Vector2 mid = localOrigin + (localU * (w / 2));

                BimElement Make(string id, Mesh3 mesh, uint color, double transparency, string materialName)
                {
                    var element = new BimElement
                    {
                        Handle = handle,
                        Id = id,
                        Kind = BimKinds3d.Opening,
                        Category = category,
                        Name = name,
                        TypeId = opening.TypeId,
                        TypeCode = code,
                        LevelId = levelId,
                        LevelName = levelName,
                        MaterialName = materialName,
                        Color = color,
                        Transparency = transparency,
                        Mesh = mesh,
                        Frame = frame,
                        CanMove = handle != item.Handle,
                        SlideDirection = localU,
                    };
                    element.Properties.Add(new BimProperty("Thông tin", string.Empty, "Loại", BimCategories.Label(category)));
                    element.Properties.Add(new BimProperty("Thông tin", BimEditKeys.Type, "Kiểu cửa", opening.TypeId, handle != item.Handle,
                        BimProperty.ChoiceKind, source.DoorTypes.Select(d => new BimChoice(d.Id, d.Code + (d.Description.Length > 0 ? " — " + d.Description : string.Empty)))));
                    element.Properties.Add(new BimProperty("Kích thước", string.Empty, "Rộng (mm)", Mm(opening.Width)));
                    element.Properties.Add(new BimProperty("Kích thước", string.Empty, "Cao (mm)", Mm(opening.Height)));
                    element.Properties.Add(new BimProperty("Kích thước", string.Empty, "Cao bậu (mm)", Mm(opening.SillHeight)));
                    element.Properties.Add(new BimProperty("Vị trí", string.Empty, "Tầng", levelName));
                    element.Properties.Add(new BimProperty("Vị trí", string.Empty, "Trên tường", wall.Name));
                    return element;
                }

                if (hole)
                {
                    continue; // lỗ mở trống: tường đã khoét
                }

                MaterialDefinition? glass = MaterialLibrary.Find(finishes, MaterialLibrary.GlassId);
                MaterialDefinition? wood = MaterialLibrary.Find(finishes, MaterialLibrary.DoorWoodId);
                MaterialDefinition? metal = MaterialLibrary.Find(finishes, MaterialLibrary.FrameId);
                var frameMesh = new Mesh3();
                frameMesh.AddBox(localOrigin, localU, 0, fw, -half, half, z0, z1);
                frameMesh.AddBox(localOrigin, localU, w - fw, w, -half, half, z0, z1);
                frameMesh.AddBox(localOrigin, localU, fw, w - fw, -half, half, z1 - fw, z1);
                if (window)
                {
                    frameMesh.AddBox(localOrigin, localU, fw, w - fw, -half, half, z0, z0 + fw);
                }

                BimElement frameElement = Make(opening.Id + "/frame", frameMesh,
                    MaterialLibrary.ParseColor(window ? metal?.Color : wood?.Color, window ? FrameColor : WoodColor), 0, window ? metal?.Name ?? string.Empty : wood?.Name ?? string.Empty);
                frameElement.Anchor = new Point3(mid, z1);
                Finish(scene, frameElement, keepAnchor: true);

                var panel = new Mesh3();
                double leaf = window ? 8 : Math.Max(opening.Style?.LeafThickness ?? 40, 20);
                double panelBottom = window ? z0 + fw : z0;
                panel.AddBox(localOrigin, localU, fw, w - fw, -leaf / 2, leaf / 2, panelBottom, z1 - fw);
                bool glassy = window || symbol == DoorSymbol.Glass || symbol == DoorSymbol.Sliding;
                BimElement panelElement = Make(opening.Id + "/panel", panel,
                    MaterialLibrary.ParseColor(glassy ? glass?.Color : wood?.Color, glassy ? GlassColor : WoodColor),
                    glassy ? (glass?.Transparency > 0 ? glass!.Transparency : 0.6) : 0, glassy ? glass?.Name ?? "Kính" : wood?.Name ?? string.Empty);
                panelElement.Anchor = new Point3(mid, z1);
                Finish(scene, panelElement, keepAnchor: true);
            }
        }

        // ---------- Cột / dầm / sàn ----------

        private static void AddColumn(BimScene scene, SceneSource source, SceneItem<Column> item, SectionSolid solid, BimFrame frame,
            List<BuildingLevel> levels, List<MaterialDefinition> finishes)
        {
            Column column = item.Data;
            var mesh = new Mesh3();
            mesh.AddPrism(solid.Map(frame.ToLocal).Footprint, solid.Bottom, solid.Top);
            ColumnType? type = ColumnRules.Find(source.ColumnTypes, column.TypeId);
            (string levelId, string levelName) = Level(levels, column.LevelId, column.BaseElevation);
            MaterialDefinition? concrete = MaterialLibrary.Find(finishes, MaterialLibrary.ConcreteId);
            var element = new BimElement
            {
                Handle = item.Handle,
                Id = column.Id,
                Kind = BimKinds3d.Column,
                Category = BimCategories.Column,
                Name = "Cột " + (column.Mark.Length > 0 ? column.Mark : type?.Code ?? string.Empty),
                TypeId = column.TypeId,
                TypeCode = type?.Code ?? string.Empty,
                LevelId = levelId,
                LevelName = levelName,
                MaterialName = concrete?.Name ?? "Bê tông",
                Color = MaterialLibrary.ParseColor(concrete?.Color, ConcreteColor),
                Mesh = mesh,
                Frame = frame,
                CanMove = true,
                HeightKey = BimEditKeys.Height,
                HeightValue = column.Height,
                HeightBase = column.BaseElevation,
            };
            element.Properties.Add(new BimProperty("Thông tin", string.Empty, "Ký hiệu", column.Mark));
            element.Properties.Add(new BimProperty("Thông tin", BimEditKeys.Type, "Kiểu cột", column.TypeId, true, BimProperty.ChoiceKind,
                source.ColumnTypes.Select(t => new BimChoice(t.Id, t.Code))));
            element.Properties.Add(new BimProperty("Kích thước", string.Empty, "Tiết diện (mm)", Mm(column.Width) + "×" + Mm(column.Depth)));
            element.Properties.Add(new BimProperty("Kích thước", BimEditKeys.Height, "Cao (mm)", Mm(column.Height), true, BimProperty.NumberKind));
            element.Properties.Add(new BimProperty("Vị trí", string.Empty, "Tầng", levelName));
            element.Properties.Add(new BimProperty("Vị trí", string.Empty, "Cao độ chân (mm)", Mm(column.BaseElevation)));
            element.Properties.Add(new BimProperty("Vật liệu", string.Empty, "Bê tông", column.Concrete));
            Finish(scene, element);
        }

        private static void AddBeam(BimScene scene, SceneSource source, SceneItem<Beam> item, SectionSolid solid, BimFrame frame,
            List<BuildingLevel> levels, List<MaterialDefinition> finishes)
        {
            Beam beam = item.Data;
            var mesh = new Mesh3();
            mesh.AddPrism(solid.Map(frame.ToLocal).Footprint, solid.Bottom, solid.Top);
            BeamType? type = BeamRules.Find(source.BeamTypes, beam.TypeId);
            (string levelId, string levelName) = Level(levels, beam.LevelId, beam.TopElevation - beam.Depth);
            MaterialDefinition? concrete = MaterialLibrary.Find(finishes, MaterialLibrary.ConcreteId);
            var element = new BimElement
            {
                Handle = item.Handle,
                Id = beam.Id,
                Kind = BimKinds3d.Beam,
                Category = BimCategories.Beam,
                Name = "Dầm " + (beam.Mark.Length > 0 ? beam.Mark : type?.Code ?? string.Empty),
                TypeId = beam.TypeId,
                TypeCode = type?.Code ?? string.Empty,
                LevelId = levelId,
                LevelName = levelName,
                MaterialName = concrete?.Name ?? "Bê tông",
                Color = MaterialLibrary.ParseColor(concrete?.Color, ConcreteColor),
                Mesh = mesh,
                Frame = frame,
                CanMove = true,
            };
            element.Properties.Add(new BimProperty("Thông tin", string.Empty, "Ký hiệu", beam.Mark));
            element.Properties.Add(new BimProperty("Thông tin", BimEditKeys.Type, "Kiểu dầm", beam.TypeId, true, BimProperty.ChoiceKind,
                source.BeamTypes.Select(t => new BimChoice(t.Id, t.Code))));
            element.Properties.Add(new BimProperty("Kích thước", string.Empty, "Tiết diện (mm)", Mm(beam.Width) + "×" + Mm(beam.Depth)));
            element.Properties.Add(new BimProperty("Kích thước", BimEditKeys.Length, "Dài (mm)", Mm(beam.Length), true, BimProperty.NumberKind));
            element.Properties.Add(new BimProperty("Vị trí", string.Empty, "Tầng", levelName));
            element.Properties.Add(new BimProperty("Vị trí", string.Empty, "Cao độ đỉnh (mm)", Mm(beam.TopElevation)));
            element.Properties.Add(new BimProperty("Vật liệu", string.Empty, "Bê tông", beam.Concrete));
            Finish(scene, element);
        }

        private static void AddSlab(BimScene scene, SceneSource source, SceneItem<Slab> item, SectionSolid solid, BimFrame frame,
            List<BuildingLevel> levels, List<MaterialDefinition> finishes)
        {
            Slab slab = item.Data;
            var mesh = new Mesh3();
            mesh.AddPrism(solid.Map(frame.ToLocal).Footprint, solid.Bottom, solid.Top);
            SlabType? type = SlabRules.Find(source.SlabTypes, slab.TypeId);
            (string levelId, string levelName) = Level(levels, slab.LevelId, slab.TopElevation - slab.Thickness);
            MaterialDefinition? concrete = MaterialLibrary.Find(finishes, MaterialLibrary.ConcreteId);
            double area = Math.Abs(Polyline2.SignedArea(slab.Points)) / 1e6;
            var element = new BimElement
            {
                Handle = item.Handle,
                Id = slab.Id,
                Kind = BimKinds3d.Slab,
                Category = BimCategories.Slab,
                Name = "Sàn " + (slab.Mark.Length > 0 ? slab.Mark : type?.Code ?? string.Empty),
                TypeId = slab.TypeId,
                TypeCode = type?.Code ?? string.Empty,
                LevelId = levelId,
                LevelName = levelName,
                MaterialName = concrete?.Name ?? "Bê tông",
                Color = MaterialLibrary.ParseColor(concrete?.Color, ConcreteColor),
                Mesh = mesh,
                Frame = frame,
                CanMove = true,
                HeightKey = BimEditKeys.TopElevation,
                HeightValue = slab.TopElevation,
                HeightBase = 0,
            };
            element.Properties.Add(new BimProperty("Thông tin", string.Empty, "Ký hiệu", slab.Mark));
            element.Properties.Add(new BimProperty("Thông tin", BimEditKeys.Type, "Kiểu sàn", slab.TypeId, true, BimProperty.ChoiceKind,
                source.SlabTypes.Select(t => new BimChoice(t.Id, t.Code))));
            element.Properties.Add(new BimProperty("Kích thước", string.Empty, "Dày (mm)", Mm(slab.Thickness)));
            element.Properties.Add(new BimProperty("Kích thước", string.Empty, "Diện tích (m²)", area.ToString("0.00", Vi)));
            element.Properties.Add(new BimProperty("Vị trí", string.Empty, "Tầng", levelName));
            element.Properties.Add(new BimProperty("Vị trí", BimEditKeys.TopElevation, "Cao độ đỉnh (mm)", Mm(slab.TopElevation), true, BimProperty.NumberKind));
            element.Properties.Add(new BimProperty("Vật liệu", string.Empty, "Bê tông", slab.Concrete));
            Finish(scene, element);
        }

        // ---------- Phòng: sàn hoàn thiện + trần ----------

        private static void AddRoom(BimScene scene, SceneItem<Room> item, BimRoom bim, BimFrame frame, List<BuildingLevel> levels,
            List<MaterialDefinition> finishes)
        {
            Room room = item.Data;
            (string levelId, string levelName) = Level(levels, room.LevelId, room.FloorElevation);
            MaterialDefinition? floor = MaterialLibrary.ForFinish(finishes, room.FloorFinish);
            MaterialDefinition? ceiling = MaterialLibrary.ForFinish(finishes, room.CeilingFinish);
            var choices = finishes.Select(m => new BimChoice(m.Name, m.Name)).ToList();

            void Props(BimElement element)
            {
                element.Properties.Add(new BimProperty("Thông tin", BimEditKeys.Number, "Số phòng", room.Number, true));
                element.Properties.Add(new BimProperty("Thông tin", BimEditKeys.Name, "Tên phòng", room.Name, true));
                element.Properties.Add(new BimProperty("Kích thước", string.Empty, "Diện tích (m²)", RoomRules.Area(room).ToString("0.00", Vi)));
                element.Properties.Add(new BimProperty("Kích thước", BimEditKeys.CeilingHeight, "Cao trần (mm)", Mm(room.CeilingHeight), true, BimProperty.NumberKind));
                element.Properties.Add(new BimProperty("Kích thước", BimEditKeys.FloorOffset, "Chênh sàn (mm)", Mm(room.FloorOffset), true, BimProperty.NumberKind));
                element.Properties.Add(new BimProperty("Hoàn thiện", BimEditKeys.FloorFinish, "Sàn", room.FloorFinish, true, BimProperty.ChoiceKind, choices));
                element.Properties.Add(new BimProperty("Hoàn thiện", BimEditKeys.WallFinish, "Tường", room.WallFinish, true, BimProperty.ChoiceKind, choices));
                element.Properties.Add(new BimProperty("Hoàn thiện", BimEditKeys.CeilingFinish, "Trần", room.CeilingFinish, true, BimProperty.ChoiceKind, choices));
                element.Properties.Add(new BimProperty("Vị trí", string.Empty, "Tầng", levelName));
                element.Properties.Add(new BimProperty("Vị trí", string.Empty, "Cos sàn hoàn thiện (mm)", Mm(room.FloorElevation)));
            }

            var floorMesh = new Mesh3();
            floorMesh.AddPrism(bim.Polygon, room.FloorElevation - PlateThickness, room.FloorElevation);
            var floorElement = new BimElement
            {
                Handle = item.Handle,
                Id = bim.Id + "/floor",
                Kind = BimKinds3d.Room,
                Category = BimCategories.Floor,
                Name = "Sàn " + bim.Name + (room.FloorFinish.Length > 0 ? " — " + room.FloorFinish : string.Empty),
                LevelId = levelId,
                LevelName = levelName,
                MaterialName = floor?.Name ?? room.FloorFinish,
                Color = MaterialLibrary.ParseColor(floor?.Color, FloorColor),
                Mesh = floorMesh,
                Frame = frame,
                HeightKey = BimEditKeys.FloorOffset,
                HeightValue = room.FloorOffset,
                HeightBase = room.LevelElevation,
            };
            floorElement.RoomIds.Add(bim.Id);
            Props(floorElement);
            Finish(scene, floorElement);

            if (room.CeilingHeight <= 0 || (room.CeilingFinish ?? string.Empty).Trim().Equals("Không trần", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var ceilingMesh = new Mesh3();
            ceilingMesh.AddPrism(bim.Polygon, bim.Ceiling, bim.Ceiling + PlateThickness);
            var ceilingElement = new BimElement
            {
                Handle = item.Handle,
                Id = bim.Id + "/ceiling",
                Kind = BimKinds3d.Room,
                Category = BimCategories.Ceiling,
                Name = "Trần " + bim.Name + (room.CeilingFinish.Length > 0 ? " — " + room.CeilingFinish : string.Empty),
                LevelId = levelId,
                LevelName = levelName,
                MaterialName = ceiling?.Name ?? room.CeilingFinish,
                Color = MaterialLibrary.ParseColor(ceiling?.Color, CeilingColor),
                Mesh = ceilingMesh,
                Frame = frame,
                HeightKey = BimEditKeys.CeilingHeight,
                HeightValue = room.CeilingHeight,
                HeightBase = room.FloorElevation,
            };
            ceilingElement.RoomIds.Add(bim.Id);
            Props(ceilingElement);
            Finish(scene, ceilingElement);
        }

        // ---------- Nội thất ----------

        private static void AddFurniture(BimScene scene, FurniturePlacement placement, BimFrame frame, List<BuildingLevel> levels,
            List<(SceneItem<Room> Item, BimRoom Room, BimFrame Frame)> rooms, List<MaterialDefinition> finishes)
        {
            Furniture furniture = placement.Furniture;
            double width = Math.Max(furniture.Width, 50);
            double depth = Math.Max(furniture.Depth, 50);
            Vector2 local = frame.ToLocal(placement.Position);
            BimRoom? room = rooms.Select(r => r.Room).FirstOrDefault(r => r.Polygon.Count >= 3 && RegionFinder.Contains(r.Polygon, local));
            double floor = room?.Floor ?? ProjectRules.Sorted(levels).Select(l => l.Elevation).DefaultIfEmpty(0).FirstOrDefault(e => e >= -Tolerance.Length);
            double height = furniture.EffectiveHeight;
            double angle = placement.Rotation - frame.Angle;
            var u = new Vector2(Math.Cos(angle), Math.Sin(angle));
            var mesh = new Mesh3();
            mesh.AddBox(local, u, -width / 2, width / 2, 0, depth, floor, floor + height);
            (string levelId, string levelName) = room != null && room.LevelId.Length > 0
                ? (room.LevelId, levels.FirstOrDefault(l => l.Id == room.LevelId)?.Name ?? string.Empty)
                : Level(levels, string.Empty, floor);
            MaterialDefinition? material = MaterialLibrary.Find(finishes, MaterialLibrary.FurnitureId);
            var element = new BimElement
            {
                Handle = placement.Handle,
                Id = furniture.Id.Length > 0 ? furniture.Id : "furniture:" + placement.Handle.ToString(Vi),
                Kind = BimKinds3d.Furniture,
                Category = BimCategories.Furniture,
                Name = furniture.Name.Length > 0 ? furniture.Name : "Đồ nội thất",
                TypeCode = furniture.Key,
                LevelId = levelId,
                LevelName = levelName,
                MaterialName = material?.Name ?? string.Empty,
                Color = MaterialLibrary.ParseColor(material?.Color, FurnitureColor),
                Mesh = mesh,
                Frame = frame,
                CanMove = true,
                HeightKey = BimEditKeys.Height,
                HeightValue = height,
                HeightBase = floor,
            };
            element.Properties.Add(new BimProperty("Thông tin", string.Empty, "Tên", element.Name));
            element.Properties.Add(new BimProperty("Thông tin", string.Empty, "Danh mục", furniture.Category));
            element.Properties.Add(new BimProperty("Kích thước", BimEditKeys.Width, "Rộng (mm)", Mm(furniture.Width), true, BimProperty.NumberKind));
            element.Properties.Add(new BimProperty("Kích thước", BimEditKeys.Depth, "Sâu (mm)", Mm(furniture.Depth), true, BimProperty.NumberKind));
            element.Properties.Add(new BimProperty("Kích thước", BimEditKeys.Height, "Cao (mm)", Mm(height), true, BimProperty.NumberKind));
            element.Properties.Add(new BimProperty("Vị trí", string.Empty, "Phòng", room?.Name ?? "—"));
            Finish(scene, element);
        }

        // ---------- Lưới, phòng chứa, tiện ích ----------

        private static void AddGrid(BimScene scene, SceneSource source, List<BuildingLevel> levels)
        {
            PlacedGrid? first = source.Grids.FirstOrDefault();
            if (first is null)
            {
                return;
            }

            GridLayoutResult layout = new PlacedGrid(first.System.Clone(), 0, 0, 0).Layout(source.BubbleRadius, source.Settings.Grid);
            double z = levels.Select(l => l.Elevation).DefaultIfEmpty(0).Min();
            foreach (LaidOutAxis axis in layout.Axes)
            {
                IReadOnlyList<Vector2> points = axis.Curve.Tessellate(20);
                scene.GridLines.Add(new BimGridLine(axis.Name.Trim(), points.Select(p => new Point3(p, z)).ToList(),
                    axis.Bubbles.Select(b => new Point3(b, z)).ToList()));
                for (int i = 0; i + 1 < points.Count; i++)
                {
                    scene.GridSegments.Add(new Segment2(points[i], points[i + 1]));
                }
            }

            scene.GridNodes.AddRange(layout.Nodes.Select(n => n.Point));
        }

        /// <summary>Đối tượng thuộc phòng nào: tâm nằm trong biên phòng hoặc sát biên (tường bao phòng), cùng tầng.</summary>
        private static void AssignRooms(BimScene scene)
        {
            foreach (BimElement element in scene.Elements)
            {
                if (element.RoomIds.Count > 0 || element.Bounds.IsEmpty)
                {
                    continue;
                }

                Vector2 center = element.Bounds.Center.Plan;
                foreach (BimRoom room in scene.Rooms)
                {
                    if (room.Polygon.Count < 3 || (room.LevelId.Length > 0 && element.LevelId.Length > 0 && room.LevelId != element.LevelId))
                    {
                        continue;
                    }

                    bool near = RegionFinder.Contains(room.Polygon, center) || DistanceToRing(room.Polygon, center) <= 400;
                    if (near && element.Bounds.Max.Z >= room.Floor - 500 && element.Bounds.Min.Z <= room.Ceiling + 500)
                    {
                        element.RoomIds.Add(room.Id);
                    }
                }
            }
        }

        private static void Finish(BimScene scene, BimElement element, bool keepAnchor = false)
        {
            if (element.Mesh.IsEmpty)
            {
                return;
            }

            element.Bounds = element.Mesh.Bounds();
            if (!keepAnchor)
            {
                Point3 c = element.Bounds.Center;
                element.Anchor = new Point3(c.X, c.Y, element.Bounds.Max.Z);
            }

            scene.Elements.Add(element);
        }

        /// <summary>Tầng của đối tượng: theo mã tầng đã lưu, không có thì tầng cao nhất có cao độ ≤ đáy đối tượng.</summary>
        public static (string Id, string Name) Level(IReadOnlyList<BuildingLevel> levels, string? levelId, double bottom)
        {
            BuildingLevel? level = string.IsNullOrEmpty(levelId) ? null : levels.FirstOrDefault(l => l.Id == levelId);
            level ??= levels.Where(l => l.Elevation <= bottom + 1).OrderByDescending(l => l.Elevation).FirstOrDefault()
                ?? levels.OrderBy(l => l.Elevation).FirstOrDefault();
            return level is null ? (levelId ?? string.Empty, string.Empty) : (level.Id, level.Name);
        }

        private static double DistanceToRing(IReadOnlyList<Vector2> ring, Vector2 point)
        {
            double best = double.MaxValue;
            for (int i = 0; i < ring.Count; i++)
            {
                best = Math.Min(best, new Segment2(ring[i], ring[(i + 1) % ring.Count]).DistanceTo(point));
            }

            return best;
        }

        private static Vector2 Centroid(IReadOnlyList<Vector2> points) =>
            points.Count == 0 ? Vector2.Zero : new Vector2(points.Average(p => p.X), points.Average(p => p.Y));

        private static string FinishText(WallFinish finish) =>
            finish is null || !finish.IsApplied ? "không" : Mm(finish.Thickness) + " mm";

        public static string Mm(double value) => Math.Round(value).ToString("0", Vi);
    }
}
