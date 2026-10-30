using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Bim3d;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Khai triển nội thất (chặng M8, spec docs/specs/model3d/README.md): khung <c>TPA_KHAI_TRIEN_…</c> = một mặt tường của một phòng nhìn từ trong phòng —
    /// nét thấy (tường, cửa, đồ), hoa văn hoàn thiện tường theo vật liệu, ký hiệu mở cửa, tên đồ, dim rộng + cao trần, ghi chú TƯỜNG / SÀN / TRẦN, tên
    /// bản vẽ là thuộc tính TEN_BAN_VE / TY_LE (đối tác sửa được). Đọc dữ liệu Core trực tiếp (không tham chiếu module Nội thất / Tường); ⟳ vẽ lại.
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        public const string InteriorPrefix = "TPA_KHAI_TRIEN_";

        /// <summary>Loại vân tay của khung khai triển (chưa có bộ áp đối tác — sửa chữ đối tác hiện "chưa hỗ trợ").</summary>
        public const string InteriorKind = "interiorelev";

        private const string InteriorComment = "TP-Arch: khai triển nội thất (thuộc tính TEN_BAN_VE / TY_LE — dữ liệu BIM trên block reference)";

        public ObjectId CreateInteriorElevation(InteriorElevation view, Point3d position)
        {
            ObjectId blockId = ToolBlocks.Create(_tr, _db, SymbolObjects.BlockName(InteriorPrefix, view.Id), InteriorComment);
            Dictionary<string, string> values = FillInterior((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite), view);
            var reference = new BlockReference(position, blockId);
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.Text);
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            ToolBlocks.SetAttributes(_tr, reference, values);
            EnvelopeStore.Write(_tr, reference, InteriorElevationStorage.Serializer.Wrap(view));
            Fingerprints.Stamp(_tr, reference, view.Id, InteriorKind);
            return id;
        }

        public void UpdateInteriorElevation(BlockReference reference, InteriorElevation view)
        {
            ObjectId blockId = ToolBlocks.Prepare(_tr, _db, reference, SymbolObjects.BlockName(InteriorPrefix, view.Id), InteriorPrefix, InteriorComment,
                ignoreNestedCopies: true);
            Dictionary<string, string> values = FillInterior((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite), view);
            reference.Rotation = 0;
            reference.ScaleFactors = new Scale3d(1);
            ToolBlocks.SetAttributes(_tr, reference, values);
            EnvelopeStore.Write(_tr, reference, InteriorElevationStorage.Serializer.Wrap(view));
            Fingerprints.Stamp(_tr, reference, view.Id, InteriorKind);
            reference.RecordGraphicsModified(true);
        }

        /// <summary>Phòng của khung (theo handle, mất thì theo mã phòng) — kèm handle hiện tại.</summary>
        public (Room? Room, long Handle) FindRoom(InteriorElevation view)
        {
            if (view.RoomHandle != 0 && _db.TryGetObjectId(new Handle(view.RoomHandle), out ObjectId id) && !id.IsErased
                && _tr.GetObject(id, OpenMode.ForRead) is BlockReference reference && ReadRoom(reference) is Room byHandle
                && (view.RoomId.Length == 0 || byHandle.Id == view.RoomId))
            {
                return (byHandle, view.RoomHandle);
            }

            foreach ((ObjectId roomId, Room room) in ModelRooms())
            {
                if (room.Id == view.RoomId)
                {
                    return (room, roomId.Handle.Value);
                }
            }

            return (null, 0);
        }

        /// <summary>Phòng chứa điểm (toạ độ thật).</summary>
        public (Room? Room, long Handle) RoomAt(Vector2 point)
        {
            foreach ((ObjectId id, Room room) in ModelRooms())
            {
                if (room.Boundary.Count >= 3 && RegionFinder.Contains(room.Points, point))
                {
                    return (room, id.Handle.Value);
                }
            }

            return (null, 0);
        }

        private Dictionary<string, string> FillInterior(BlockTableRecord block, InteriorElevation view)
        {
            Clear(block);
            (Room? room, long handle) = FindRoom(view);
            double scale = view.Scale > 0 ? view.Scale : (_settings.DrawingScale > 0 ? _settings.DrawingScale : 50);
            string scaleText = ViewRules.ScaleText(scale);
            ObjectId text = Layer(LayerIds.Text);
            if (room is null)
            {
                Warnings.Add($"Khai triển {view.Name}: phòng đã xóa — xóa khung này hoặc tạo lại.");
                AddAttribute(block, SymbolAttributeTags.Title, "Tên bản vẽ", Vector2.Zero, TextHeight * 1.4, text, centered: false);
                AddAttribute(block, SymbolAttributeTags.Scale, "Tỷ lệ (vd. TL 1:50)", new Vector2(0, -TextHeight * 2), TextHeight, text, centered: false);
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    [SymbolAttributeTags.Title] = "KHAI TRIỂN " + view.Name,
                    [SymbolAttributeTags.Scale] = scaleText,
                };
            }

            view.RoomHandle = handle;
            List<SectionSolid> solids = ReadSolids().SelectMany(g => g).ToList();
            solids.AddRange(RoomFurniture(room));
            InteriorLayout layout = InteriorElevationRules.Build(room, view.Edge, view.Name, solids, MaterialLibrary.Finishes(_settings));
            ObjectId edge = Layer(LayerIds.WallEdge);
            ObjectId dimLayer = Layer(LayerIds.Dim);
            double w = layout.Width;
            double h = layout.Height;

            foreach (InteriorSurface surface in layout.Surfaces)
            {
                foreach (Segment2 line in InteriorElevationRules.PatternLines(surface))
                {
                    AddWeighted(block, EntityFactory.CreateLine(line), edge, LineWeight.LineWeight009);
                }

                if (surface.Pattern?.Kind == SurfacePattern.HatchKind)
                {
                    var loops = new List<IReadOnlyList<Vector2>> { surface.Rect.Corners };
                    loops.AddRange(surface.Holes.Select(hole => hole.Corners));
                    try
                    {
                        _tr.AppendHatch(block, loops, surface.Pattern.Hatch, surface.Pattern.Scale * scale / 50, Layer(LayerIds.WallHatch));
                    }
                    catch (Autodesk.AutoCAD.Runtime.Exception)
                    {
                        Warnings.Add($"Khai triển {view.Name}: không có mẫu hatch \"{surface.Pattern.Hatch}\" trong AutoCAD.");
                    }
                }
            }

            foreach (Segment2 line in layout.Lines)
            {
                AddWeighted(block, EntityFactory.CreateLine(line), edge, LineWeight.LineWeight018);
            }

            foreach (SectionRect opening in layout.Openings)
            {
                foreach (Segment2 line in InteriorElevationRules.SwingLines(opening))
                {
                    AddWeighted(block, EntityFactory.CreateLine(line), edge, LineWeight.LineWeight013);
                }
            }

            foreach ((SectionRect rect, string name) in layout.Furniture)
            {
                if (name.Length > 0 && rect.Width > TextHeight * 3)
                {
                    AddText(block, name, new Vector2((rect.X0 + rect.X1) / 2, (rect.Y0 + rect.Y1) / 2), TextHeight * 0.8, text, centered: true);
                }
            }

            // Khung: sàn đậm, trần + hai cạnh vừa.
            AddWeighted(block, EntityFactory.CreateLine(new Segment2(new Vector2(-TextHeight * 2, 0), new Vector2(w + (TextHeight * 2), 0))), edge, LineWeight.LineWeight050);
            AddWeighted(block, EntityFactory.CreateLine(new Segment2(new Vector2(0, h), new Vector2(w, h))), edge, LineWeight.LineWeight035);
            AddWeighted(block, EntityFactory.CreateLine(new Segment2(new Vector2(0, 0), new Vector2(0, h))), edge, LineWeight.LineWeight035);
            AddWeighted(block, EntityFactory.CreateLine(new Segment2(new Vector2(w, 0), new Vector2(w, h))), edge, LineWeight.LineWeight035);

            // Dim rộng mặt tường + cao trần.
            double gap = TextHeight * 4;
            AddDim(block, new DimLine
            {
                A = new Vector2(0, -gap),
                B = new Vector2(w, -gap),
                Text = Math.Round(w).ToString(CultureInfo.InvariantCulture),
                TextAt = new Vector2(w / 2, -gap + (TextHeight * 0.9)),
            }, dimLayer);
            AddDim(block, new DimLine
            {
                A = new Vector2(-gap, 0),
                B = new Vector2(-gap, h),
                Text = Math.Round(h).ToString(CultureInfo.InvariantCulture),
                TextAt = new Vector2(-gap - (TextHeight * 0.9), h / 2),
                Vertical = true,
            }, dimLayer);

            // Ghi chú vật liệu phía trên khung, tên bản vẽ dưới khung.
            for (int i = 0; i < layout.Notes.Count; i++)
            {
                AddText(block, layout.Notes[i], new Vector2(0, h + (TextHeight * (1.8 + (1.6 * (layout.Notes.Count - 1 - i))))), TextHeight * 0.9, text, centered: false);
            }

            var titleAt = new Vector2(w / 2, -gap - (TextHeight * 4));
            AddAttribute(block, SymbolAttributeTags.Title, "Tên bản vẽ", titleAt, TextHeight * 1.4, text, centered: true);
            AddAttribute(block, SymbolAttributeTags.Scale, "Tỷ lệ (vd. TL 1:50)", titleAt - new Vector2(0, TextHeight * 2.2), TextHeight, text, centered: true);
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [SymbolAttributeTags.Title] = layout.Title,
                [SymbolAttributeTags.Scale] = scaleText,
            };
        }

        /// <summary>Đồ nội thất có tâm trong phòng → khối đặt trên sàn hoàn thiện phòng.</summary>
        private List<SectionSolid> RoomFurniture(Room room)
        {
            var result = new List<SectionSolid>();
            var model = (BlockTableRecord)_tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(_db), OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in model)
            {
                if (!id.ObjectClass.IsDerivedFrom(referenceClass))
                {
                    continue;
                }

                var reference = (BlockReference)_tr.GetObject(id, OpenMode.ForRead);
                if (reference.ExtensionDictionary.IsNull)
                {
                    continue;
                }

                DataEnvelope? envelope = EnvelopeStore.Read(_tr, reference);
                if (!FurnitureStorage.IsFurniture(envelope))
                {
                    continue;
                }

                var position = new Vector2(reference.Position.X, reference.Position.Y);
                if (!RegionFinder.Contains(room.Points, position))
                {
                    continue;
                }

                try
                {
                    result.Add(SectionSolids.FromFurniture(FurnitureStorage.Serializer.Unwrap(envelope!), position, reference.Rotation, room.FloorElevation));
                }
                catch (System.Exception)
                {
                    // Dữ liệu hỏng: bỏ đồ đó.
                }
            }

            return result;
        }

        private IEnumerable<(ObjectId Id, Room Room)> ModelRooms()
        {
            var model = (BlockTableRecord)_tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(_db), OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in model)
            {
                if (id.ObjectClass.IsDerivedFrom(referenceClass) && _tr.GetObject(id, OpenMode.ForRead) is BlockReference reference
                    && ReadRoom(reference) is Room room)
                {
                    yield return (id, room);
                }
            }
        }

        private Room? ReadRoom(BlockReference reference)
        {
            if (reference.ExtensionDictionary.IsNull)
            {
                return null;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(_tr, reference);
            if (!RoomStorage.IsRoom(envelope))
            {
                return null;
            }

            try
            {
                return RoomStorage.Serializer.Unwrap(envelope!);
            }
            catch (System.Exception)
            {
                return null;
            }
        }
    }
}
