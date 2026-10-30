using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Core.Bim3d;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Đọc dữ liệu BIM cấp ngoài cùng của Model thành <see cref="SceneSource"/> cho mô hình 3D (chặng M1 / M2) — CHỈ ĐỌC (gọi trong
    /// <c>doc.ReadOnly</c>, không khóa bản vẽ). Không tham chiếu module Tường / Cấu kiện / Nội thất: đọc thẳng dữ liệu Core như mặt cắt.
    /// </summary>
    internal static class BimSceneReader
    {
        public static SceneSource Read(Transaction tr, Database db, ProjectSettings settings, ProjectModel project)
        {
            var source = new SceneSource { Settings = settings, BubbleRadius = GridRenderer.BubbleRadius(settings) };
            source.Levels.AddRange(project.Levels);
            foreach ((ObjectId _, Core.Grids.PlacedGrid grid) in GridReader.InModel(tr, db))
            {
                source.Grids.Add(grid);
            }

            source.WallTypes.AddRange(Named(tr, db, WallTypeStorage.Key, WallTypeStorage.Serializer)?.Types ?? new List<WallType>());
            source.DoorTypes.AddRange(Named(tr, db, DoorTypeStorage.Key, DoorTypeStorage.Serializer)?.Types ?? new List<DoorType>());
            source.ColumnTypes.AddRange(Named(tr, db, ColumnTypeStorage.Key, ColumnTypeStorage.Serializer)?.Types ?? new List<TPArch.Core.Components.ColumnType>());
            source.BeamTypes.AddRange(Named(tr, db, BeamTypeStorage.Key, BeamTypeStorage.Serializer)?.Types ?? new List<BeamType>());
            source.SlabTypes.AddRange(Named(tr, db, SlabTypeStorage.Key, SlabTypeStorage.Serializer)?.Types ?? new List<SlabType>());

            var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in model)
            {
                if (!id.ObjectClass.IsDerivedFrom(referenceClass))
                {
                    continue;
                }

                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                if (reference.ExtensionDictionary.IsNull || !reference.Visible)
                {
                    continue;
                }

                DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
                if (envelope is null)
                {
                    continue;
                }

                long handle = id.Handle.Value;
                try
                {
                    if (WallStorage.IsWall(envelope))
                    {
                        source.Walls.Add(new SceneItem<Wall>(handle, WallStorage.Serializer.Unwrap(envelope)));
                    }
                    else if (ColumnStorage.IsColumn(envelope))
                    {
                        source.Columns.Add(new SceneItem<TPArch.Core.Components.Column>(handle, ColumnStorage.Serializer.Unwrap(envelope)));
                    }
                    else if (BeamStorage.IsBeam(envelope))
                    {
                        source.Beams.Add(new SceneItem<Beam>(handle, BeamStorage.Serializer.Unwrap(envelope)));
                    }
                    else if (SlabStorage.IsSlab(envelope))
                    {
                        source.Slabs.Add(new SceneItem<Slab>(handle, SlabStorage.Serializer.Unwrap(envelope)));
                    }
                    else if (RoomStorage.IsRoom(envelope))
                    {
                        source.Rooms.Add(new SceneItem<Room>(handle, RoomStorage.Serializer.Unwrap(envelope)));
                    }
                    else if (FurnitureStorage.IsFurniture(envelope))
                    {
                        source.Furniture.Add(new FurniturePlacement(handle, FurnitureStorage.Serializer.Unwrap(envelope),
                            new Vector2(reference.Position.X, reference.Position.Y), reference.Rotation));
                    }
                    else if (DetailStorage.IsDetail(envelope))
                    {
                        source.Details.Add(DetailStorage.Details.Unwrap(envelope));
                    }
                }
                catch (Exception)
                {
                    // Dữ liệu hỏng / bản TP-Arch mới hơn: bỏ đối tượng đó.
                }
            }

            return source;
        }

        /// <summary>Bộ góc nhìn 3D đã lưu trong bản vẽ.</summary>
        public static Bim3dViewSet ReadViews(Transaction tr, Database db) =>
            Named(tr, db, Bim3dViewStorage.Key, Bim3dViewStorage.Serializer) ?? new Bim3dViewSet();

        private static T? Named<T>(Transaction tr, Database db, string key, EnvelopeSerializer<T> serializer)
            where T : class
        {
            try
            {
                DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, key);
                return envelope != null && string.Equals(envelope.Type, serializer.Type, StringComparison.Ordinal) ? serializer.Unwrap(envelope) : null;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
