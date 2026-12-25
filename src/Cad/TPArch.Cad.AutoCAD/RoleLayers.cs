using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Vai trò nét (<see cref="DeployLayers"/>: sàn, dầm, nét thấy, chữ…) → layer thật: dòng của bảng ⚙ Tiêu chuẩn nếu có, chưa có thì CÙNG layer TPA_TK_* mà bộ triển khai dùng — một loại nét ở
    /// mọi nơi nằm một layer (AGENTS.md mục 31).
    /// </summary>
    public static class RoleLayers
    {
        public static ObjectId Ensure(Transaction tr, Database db, ProjectSettings settings, string role)
        {
            if (DeployLayers.SettingsLayerFor(role) is string id && settings.FindLayer(id) is LayerDefinition definition)
            {
                return SymbolTables.EnsureLayer(tr, db, definition);
            }

            DeployLayerStyle style = DeployLayers.For(role);
            var layers = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (layers.Has(style.Name))
            {
                return layers[style.Name]; // giữ chỉnh của người dùng
            }

            ObjectId created = SymbolTables.EnsureLayer(tr, db, style.Name, style.Color);
            var layer = (LayerTableRecord)tr.GetObject(created, OpenMode.ForWrite);
            layer.LineWeight = (LineWeight)LayerStyles.NearestLineWeight(style.LineWeight);
            if (style.Linetype.Length > 0)
            {
                layer.LinetypeObjectId = SymbolTables.Linetype(tr, db, style.Linetype);
            }

            return created;
        }

        /// <summary>Tên layer của vai trò (chỉ đọc).</summary>
        public static string Name(ProjectSettings settings, string role) =>
            DeployLayers.SettingsLayerFor(role) is string id && settings.FindLayer(id) is LayerDefinition definition ? definition.Layer : DeployLayers.For(role).Name;
    }
}
