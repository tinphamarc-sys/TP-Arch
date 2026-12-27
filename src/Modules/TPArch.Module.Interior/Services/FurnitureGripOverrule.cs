using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Core.Interior;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Tay nắm giữa món đồ (spec furniture-free-place "Dời tự do"): bấm → lệnh <see cref="InteriorCommandNames.FurnitureMove"/> (món dính con trỏ, có hút, số đo ảo chạy theo). Chỉ THÊM một grip; grip điểm chèn
    /// và mọi grip khác của AutoCAD giữ nguyên. Overrule chỉ đọc, không sửa gì.
    /// </summary>
    internal sealed class FurnitureGripOverrule : GripOverrule
    {
        private static readonly Dictionary<ObjectId, FurnitureBox?> Boxes = new Dictionary<ObjectId, FurnitureBox?>();
        private bool _registered;

        public static FurnitureGripOverrule Create()
        {
            var overrule = new FurnitureGripOverrule();
            AddOverrule(RXObject.GetClass(typeof(BlockReference)), overrule, false);
            Overruling = true;
            overrule._registered = true;
            return overrule;
        }

        /// <summary>Vừa có lệnh đổi bản vẽ: khung của block có thể đã khác.</summary>
        public static void Forget() => Boxes.Clear();

        public void Remove()
        {
            if (!_registered)
            {
                return;
            }

            _registered = false;
            try
            {
                RemoveOverrule(RXObject.GetClass(typeof(BlockReference)), this);
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng.
            }
        }

        public override void GetGripPoints(Entity entity, GripDataCollection grips, double curViewUnitSize, int gripSize, Vector3d curViewDir, GetGripPointsFlags bitFlags)
        {
            base.GetGripPoints(entity, grips, curViewUnitSize, gripSize, curViewDir, bitFlags);
            if (Center(entity) is Point3d center)
            {
                grips.Add(new MoveGrip(entity.Handle.Value) { GripPoint = center });
            }
        }

        public override void MoveGripPointsAt(Entity entity, GripDataCollection grips, Vector3d offset, MoveGripPointsFlags bitFlags)
        {
            var others = new GripDataCollection();
            foreach (GripData grip in grips)
            {
                if (!(grip is MoveGrip))
                {
                    others.Add(grip);
                }
            }

            if (others.Count == grips.Count)
            {
                base.MoveGripPointsAt(entity, grips, offset, bitFlags); // không có tay nắm của tool: đúng như AutoCAD
            }
            else if (others.Count > 0)
            {
                base.MoveGripPointsAt(entity, others, offset, bitFlags);
            }
        }

        private static Point3d? Center(Entity entity)
        {
            if (!(entity is BlockReference reference) || reference.ExtensionDictionary.IsNull || entity.Database is null || entity.ObjectId.IsNull)
            {
                return null; // block thường: không mở giao dịch
            }

            try
            {
                using (Transaction tr = entity.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    Point3d? center = null;
                    if (FurnitureStore.TryReadAny(tr, reference) is Furniture item && FurnitureSurroundings.Box(tr, item, reference.BlockTableRecord, Boxes) is FurnitureBox box)
                    {
                        TPArch.Core.Geometry.Vector2 c = FurnitureSurroundings.Placed(reference, box).Center;
                        center = new Point3d(c.X, c.Y, reference.Position.Z);
                    }

                    tr.Commit();
                    return center;
                }
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private sealed class MoveGrip : GripData
        {
            private readonly long _handle;

            public MoveGrip(long handle)
            {
                _handle = handle;
                TriggerGrip = true; // bấm = chạy lệnh, không vào chế độ kéo grip của AutoCAD
            }

            public override string GetTooltip() => "Dời món";

            public override ReturnValue OnHotGrip(ObjectId entityId, Context contextFlags)
            {
                InteriorRuntime.PendingFurnitureMove = _handle;
                InteriorRuntime.Host?.Commands.Send(InteriorCommandNames.FurnitureMove);
                return ReturnValue.GripHotToWarm;
            }
        }
    }
}
