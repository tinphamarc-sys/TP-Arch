using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;

namespace TPArch.Standards
{
    /// <summary>Cài đặt lưu trong bản vẽ: NOD khóa "TPA_SETTINGS" (ADR-0005). Gọi bên trong transaction của người gọi.</summary>
    public static class DrawingSettingsStore
    {
        /// <summary>Null nếu bản vẽ chưa lưu cài đặt.</summary>
        public static ProjectSettings? Read(Transaction tr, Database db)
        {
            DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, SettingsStorage.DictionaryKey);
            return envelope is null ? null : SettingsStorage.Serializer.Unwrap(envelope);
        }

        public static bool Exists(Transaction tr, Database db) =>
            EnvelopeStore.ReadNamed(tr, db, SettingsStorage.DictionaryKey) != null;

        public static void Write(Transaction tr, Database db, ProjectSettings settings) =>
            EnvelopeStore.WriteNamed(tr, db, SettingsStorage.DictionaryKey, SettingsStorage.Serializer.Wrap(settings));

        public static bool Remove(Transaction tr, Database db) =>
            EnvelopeStore.RemoveNamed(tr, db, SettingsStorage.DictionaryKey);

        /// <summary>Tạo / cập nhật màu mọi layer trong cài đặt (spec settings-apply).</summary>
        public static void ApplyLayers(Transaction tr, Database db, ProjectSettings settings)
        {
            foreach (LayerDefinition layer in settings.Layers)
            {
                SymbolTables.EnsureLayerWithColor(tr, db, layer.Layer, layer.Color);
            }
        }
    }
}
