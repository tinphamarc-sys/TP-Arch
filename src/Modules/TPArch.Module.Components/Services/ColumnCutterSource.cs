using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD.Interop;
using Column = TPArch.Core.Components.Column;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Tiết diện mọi cột trong một không gian cho module Tường cắt tường (tường dừng ở mặt cột — người dùng chốt 07/11). Đăng ký
    /// <see cref="WallCutters.Register(IColumnCutterSource)"/> ở <c>ComponentsModule</c>. Chỉ đọc.
    /// </summary>
    internal sealed class ColumnCutterSource : IColumnCutterSource
    {
        public IReadOnlyList<ColumnCutter> Read(Transaction tr, Database db, ObjectId spaceId)
        {
            var result = new List<ColumnCutter>();
            var space = (BlockTableRecord)tr.GetObject(spaceId, OpenMode.ForRead);
            foreach (ObjectId id in space)
            {
                if (ColumnReader.TryRead(tr, id) is ColumnItem item)
                {
                    Column column = item.Column;
                    result.Add(new ColumnCutter(column.LevelId, ColumnRenderer.WorldOutline(column)));
                }
            }

            result.AddRange(ColumnRemains.Read(tr, db, spaceId).Select(r => new ColumnCutter(r.LevelId, r.Outline))); // cột đã EXPLODE: tường vẫn chừa chỗ
            return result;
        }
    }
}
