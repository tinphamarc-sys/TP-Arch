using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Walls;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// File .dwg của một mẫu đồ (spec furniture-free-place, đợt 2): dữ liệu ba mặt trong NOD <c>TPA_FURNLIB</c> + ba hình trong Model để mở bằng AutoCAD thường. File .dwg thường (không có dữ liệu) chỉ đọc
    /// lấy hình để xem trên panel.
    /// </summary>
    internal static class FurnitureModelDwg
    {
        /// <summary>Nhiều đối tượng hơn số này thì không vẽ hình thu nhỏ (ô hiện khung chung).</summary>
        private const int MaxEntities = 600;

        public static FurnitureModel? Read(string path) => SampleDwg.Read(path, (tr, db) =>
            EnvelopeStore.ReadNamed(tr, db, FurnitureModelStorage.Key) is DataEnvelope envelope
                ? FurnitureModelStorage.Serializer.Unwrap(envelope)
                : Picture(tr, SymbolUtilityServices.GetBlockModelSpaceId(db)));

        public static void Write(string path, FurnitureModel model)
        {
            if (model is null)
            {
                throw new ArgumentNullException(nameof(model));
            }

            string title = Path.GetFileNameWithoutExtension(path), stem = GroupBlockNames.Clean(title);
            stem = "TPA_LIB_" + (stem.Length == 0 ? "DO" : stem.Length > 60 ? stem.Substring(0, 60) : stem);
            var figures = new List<SampleFigure>();
            foreach ((FurnitureView view, string suffix, string label) in new[]
            {
                (FurnitureView.Plan, "_MB", "MẶT BẰNG"), (FurnitureView.Front, "_MD", "MẶT ĐỨNG"), (FurnitureView.Side, "_MH", "MẶT BÊN"),
            })
            {
                if (model.Face(view) is DoorSample sample && sample.Shapes.Count > 0)
                {
                    figures.Add(new SampleFigure(stem + suffix, label, sample.Shapes, sample.Width, sample.Height));
                }
            }

            SampleDwg.Write(path, FurnitureModelStorage.Key, FurnitureModelStorage.Serializer.Wrap(model), figures, title);
        }

        /// <summary>Hình để xem của một block / Model của file thường. Rỗng hoặc quá nhiều nét → null.</summary>
        public static FurnitureModel? Picture(Transaction tr, ObjectId blockId)
        {
            var ids = new List<ObjectId>();
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead))
            {
                ids.Add(id);
                if (ids.Count > MaxEntities)
                {
                    return null;
                }
            }

            return FurnitureModelRules.FromBlock(DoorSampleReader.Read(tr, ids), MaxEntities);
        }
    }
}
