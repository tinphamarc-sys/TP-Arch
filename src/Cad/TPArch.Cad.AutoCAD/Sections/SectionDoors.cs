using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Core.Sections;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using SectionType = TPArch.Core.Sections.SectionType;

namespace TPArch.Cad.AutoCAD.Sections
{
    /// <summary>
    /// Cửa vẽ trên mặt cắt / mặt đứng đi theo MẪU của kiểu cửa: vừa quét mẫu mới, bỏ mẫu, đổi vị trí trong tường, sửa block bằng BEDIT → thân cửa đổi theo ngay như cửa mặt bằng cùng mã. Số đo, cao đáy, lanh
    /// tô, chỗ người dùng đã tự canh của từng cửa giữ nguyên.
    /// </summary>
    public static class SectionDoors
    {
        /// <summary>Kiểu cửa vừa đổi mẫu → mọi cửa mang mã đó trên các hình. Trả số cửa đã vẽ lại.</summary>
        /// <param name="before">Chỗ đứng trong tường theo kiểu lúc trước (<see cref="SectionType.Place"/>).</param>
        public static int UseSample(Transaction tr, Database db, ProjectSettings settings, DoorType type, int before, ICollection<string> warnings)
        {
            SectionType now = SectionType.Of(type, null);
            return Update(tr, db, settings, warnings, part => (part.TypeId.Length > 0 ? part.TypeId == type.Id : IsModel(part, type.Code)) && SectionPartEdits.UseSample(part, now, before));
        }

        /// <summary>Mẫu của một mã không còn trong bảng kiểu: chỉ các cửa đang dùng mẫu mã đó, ở đúng mặt đó.</summary>
        public static int UseSample(Transaction tr, Database db, ProjectSettings settings, string code, string view, DoorSample sample, ICollection<string> warnings) =>
            Update(tr, db, settings, warnings, part => IsModel(part, code) && SectionPartEdits.UseSample(part, view, sample));

        /// <summary>Một cửa trên hình đang dùng định nghĩa block này làm thân; không có → null.</summary>
        public static SectionPart? UsingBlock(Transaction tr, ObjectId block)
        {
            if (block.IsNull || block.IsErased || !(tr.GetObject(block, OpenMode.ForRead) is BlockTableRecord record))
            {
                return null;
            }

            foreach (ObjectId id in record.GetBlockReferenceIds(true, false))
            {
                DBObject reference = tr.GetObject(id, OpenMode.ForRead);
                if (SectionEntities.IsBody(reference) && SectionEntities.Read(tr, SectionEntities.CarrierOf(tr, reference)) is SectionPart part)
                {
                    return part;
                }
            }

            return null;
        }

        private static bool IsModel(SectionPart part, string code) => code.Length > 0 && string.Equals(part.Hole?.SampleCode, code, StringComparison.Ordinal);

        private static int Update(Transaction tr, Database db, ProjectSettings settings, ICollection<string> warnings, Func<SectionPart, bool> change)
        {
            int count = 0;
            SectionWriter? writer = null;
            foreach (ObjectId id in All(tr, db))
            {
                if (!(tr.GetObject(id, OpenMode.ForRead) is Polyline carrier) || !(SectionEntities.ReadActual(tr, carrier) is SectionPart part))
                {
                    continue;
                }

                SectionPart after = part.Clone();
                if (change(after))
                {
                    writer ??= new SectionWriter(tr, db, settings);
                    writer.Apply((Polyline)tr.GetObject(id, OpenMode.ForWrite, false, true), part, after, null);
                    count++;
                }
            }

            foreach (string warning in writer?.Warnings ?? new HashSet<string>())
            {
                warnings.Add(warning);
            }

            return count;
        }

        /// <summary>Nét bao của mọi cửa trên các hình: Model + các layout.</summary>
        private static List<ObjectId> All(Transaction tr, Database db)
        {
            var result = new List<ObjectId>();
            if (!SectionEntities.Any(tr, db))
            {
                return result;
            }

            RXClass polyline = RXObject.GetClass(typeof(Polyline));
            foreach (ObjectId space in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
            {
                if (!(tr.GetObject(space, OpenMode.ForRead) is BlockTableRecord record) || !record.IsLayout)
                {
                    continue;
                }

                foreach (ObjectId id in record)
                {
                    if (id.ObjectClass.IsDerivedFrom(polyline) && SectionEntities.ReadMark(tr.GetObject(id, OpenMode.ForRead))?.Kind == SectionHoleKinds.Opening)
                    {
                        result.Add(id);
                    }
                }
            }

            return result;
        }
    }
}
