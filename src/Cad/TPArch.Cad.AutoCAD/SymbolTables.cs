using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>Tạo layer / RegApp nếu chưa có. Gán entity bằng LayerId (nhanh, không phụ thuộc tên).</summary>
    public static class SymbolTables
    {
        /// <summary>Tên ứng dụng đăng ký cho XData của TP-Arch.</summary>
        public const string RegAppName = "TPA";

        public static ObjectId EnsureLayer(Transaction tr, Database db, string name, short colorIndex = 7)
        {
            var layers = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (layers.Has(name))
            {
                return layers[name];
            }

            layers.UpgradeOpen();
            var layer = new LayerTableRecord
            {
                Name = name,
                Color = Color.FromColorIndex(ColorMethod.ByAci, colorIndex),
            };
            ObjectId id = layers.Add(layer);
            tr.AddNewlyCreatedDBObject(layer, true);
            return id;
        }

        /// <summary>Tạo layer nếu chưa có; có rồi thì đặt lại màu (dùng khi lưu cài đặt — spec settings-apply).</summary>
        public static ObjectId EnsureLayerWithColor(Transaction tr, Database db, string name, short colorIndex)
        {
            ObjectId id = EnsureLayer(tr, db, name, colorIndex);
            var layer = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
            if (!layer.Color.IsByAci || layer.Color.ColorIndex != colorIndex)
            {
                layer.UpgradeOpen();
                layer.Color = Color.FromColorIndex(ColorMethod.ByAci, colorIndex);
            }

            return id;
        }

        public static void EnsureRegApp(Transaction tr, Database db, string name = RegAppName)
        {
            var apps = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);
            if (apps.Has(name))
            {
                return;
            }

            apps.UpgradeOpen();
            var app = new RegAppTableRecord { Name = name };
            apps.Add(app);
            tr.AddNewlyCreatedDBObject(app, true);
        }
    }
}
