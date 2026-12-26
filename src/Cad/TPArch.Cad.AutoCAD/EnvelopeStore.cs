using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Persistence;
using TPArch.Core.Project;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Đọc / ghi <see cref="DataEnvelope"/> vào XRecord:
    ///  - của MỘT đối tượng: trong Extension Dictionary, khóa <see cref="Key"/> (tường, cửa...);
    ///  - của CẢ BẢN VẼ: trong Named Objects Dictionary, khóa tùy chọn (vd. "TPA_SETTINGS", ADR-0005).
    /// Cấu trúc XRecord:  [1]=type, [90]=schemaVersion, [300]×N = các đoạn JSON (PayloadChunker).
    /// </summary>
    public static class EnvelopeStore
    {
        /// <summary>Khóa trong Extension Dictionary.</summary>
        public const string Key = "TPA_DATA";

        private const int TypeDxf = (int)DxfCode.Text;               // 1
        private const int VersionDxf = (int)DxfCode.Int32;           // 90
        private const int ChunkDxf = (int)DxfCode.XTextString;       // 300

        public static void Write(Transaction tr, DBObject owner, DataEnvelope envelope) => WriteKey(tr, owner, Key, envelope);

        /// <summary>Trả về null nếu đối tượng không mang dữ liệu TP-Arch.</summary>
        public static DataEnvelope? Read(Transaction tr, DBObject owner) => ReadKey(tr, owner, Key);

        /// <summary>Ghi vào Extension Dictionary của đối tượng dưới khóa <paramref name="key"/> (vd. vân tay "TPA_FP", ADR-0011).</summary>
        public static void WriteKey(Transaction tr, DBObject owner, string key, DataEnvelope envelope)
        {
            owner = tr.ForWriting(owner);
            if (owner.ExtensionDictionary.IsNull)
            {
                owner.CreateExtensionDictionary();
            }

            var dictionary = (DBDictionary)tr.GetObject(owner.ExtensionDictionary, OpenMode.ForWrite);
            WriteRecord(tr, dictionary, key, envelope);
        }

        /// <summary>Đọc từ Extension Dictionary dưới khóa <paramref name="key"/>; null nếu không có.</summary>
        public static DataEnvelope? ReadKey(Transaction tr, DBObject owner, string key)
        {
            if (owner.ExtensionDictionary.IsNull || owner.ExtensionDictionary.IsErased) // đối tượng vừa xóa (mở openErased) / từ điển vừa xóa: không đọc được — eWasErased trong bộ theo dõi sau lệnh (log 16/12)
            {
                return null;
            }

            var dictionary = (DBDictionary)tr.GetObject(owner.ExtensionDictionary, OpenMode.ForRead);
            return ReadRecord(tr, dictionary, key);
        }

        /// <summary>
        /// Như <see cref="Read"/> cho đối tượng VỪA BỊ XÓA (mở openErased): từ điển và bản ghi bị xóa theo nhưng còn trong bản vẽ tới khi đóng. Không đọc được → null.
        /// </summary>
        public static DataEnvelope? ReadErased(Transaction tr, DBObject owner, string key = Key)
        {
            try
            {
                if (owner.ExtensionDictionary.IsNull)
                {
                    return null;
                }

                DBDictionary entries = ((DBDictionary)tr.GetObject(owner.ExtensionDictionary, OpenMode.ForRead, true)).IncludingErased;
                return entries.Contains(key) && tr.GetObject(entries.GetAt(key), OpenMode.ForRead, true) is Xrecord record ? Decode(record) : null;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Nét / block mang bản ghi dữ liệu nằm trong <paramref name="dictionaryId"/> (chủ của XRecord vừa ghi — bộ theo dõi sau lệnh); bản ghi cấp bản vẽ (NOD) / đối tượng khác → Null.
        /// </summary>
        public static ObjectId OwnerOf(Transaction tr, ObjectId dictionaryId)
        {
            ObjectId id = dictionaryId;
            for (int depth = 0; depth < 4 && !id.IsNull && !id.IsErased; depth++)
            {
                DBObject obj = tr.GetObject(id, OpenMode.ForRead);
                if (obj is Curve || obj is BlockReference)
                {
                    return id;
                }

                if (!(obj is DBDictionary))
                {
                    break;
                }

                id = obj.OwnerId;
            }

            return ObjectId.Null;
        }

        /// <summary>
        /// Bỏ dữ liệu tool (mục <c>TPA*</c> trong extension dictionary) của một đối tượng → thành đối tượng AutoCAD thường; giữ mục của AutoCAD (block động, XCLIP). Dictionary hết mục →
        /// gỡ (gỡ khi còn mục → eContainerNotEmpty). Lỗi → giữ nguyên.
        /// </summary>
        public static void StripData(Transaction tr, DBObject owner)
        {
            try
            {
                if (owner.ExtensionDictionary.IsNull)
                {
                    return;
                }

                var dictionary = (DBDictionary)tr.GetObject(owner.ExtensionDictionary, OpenMode.ForWrite);
                var entries = new List<(string Key, ObjectId Value)>();
                foreach (DBDictionaryEntry entry in dictionary)
                {
                    entries.Add((entry.Key, entry.Value));
                }

                foreach ((string key, ObjectId value) in entries)
                {
                    if (!key.StartsWith("TPA", System.StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    dictionary.Remove(key); // gỡ mục trước, xóa bản ghi sau
                    if (!value.IsErased)
                    {
                        tr.GetObject(value, OpenMode.ForWrite).Erase();
                    }
                }

                if (dictionary.Count == 0)
                {
                    tr.ForWriting(owner).ReleaseExtensionDictionary();
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // Không gỡ được: giữ nguyên.
            }
        }

        /// <summary>Bỏ mọi dấu XData của tool (RegApp <c>TPA…</c>) trên một đối tượng đang mở để ghi; dấu của AutoCAD / phần mềm khác giữ nguyên.</summary>
        public static void StripMarks(DBObject owner)
        {
            var apps = new List<string>();
            using (ResultBuffer? data = owner.XData)
            {
                foreach (TypedValue value in data?.AsArray() ?? new TypedValue[0])
                {
                    if (value.TypeCode == (short)DxfCode.ExtendedDataRegAppName && value.Value is string app && app.StartsWith(SymbolTables.RegAppName, StringComparison.OrdinalIgnoreCase))
                    {
                        apps.Add(app);
                    }
                }
            }

            foreach (string app in apps)
            {
                using (var empty = new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, app)))
                {
                    owner.XData = empty;
                }
            }
        }

        /// <summary>Ghi dữ liệu cấp bản vẽ vào Named Objects Dictionary.</summary>
        public static void WriteNamed(Transaction tr, Database db, string key, DataEnvelope envelope)
        {
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForWrite);
            WriteRecord(tr, nod, key, envelope);
            TouchShare(tr, nod, key, envelope);
        }

        /// <summary>
        /// Bộ dữ liệu chung (spec project-share): bản ghi của bộ vừa ghi → ghi giờ sửa mục đó vào <see cref="ProjectShareStorage.Key"/> CÙNG giao dịch (một bước UNDO với thao tác của
        /// người dùng) — file khác biết bên nào sửa sau. Bản vẽ chưa có bộ / lỗi → bỏ qua, không bao giờ làm hỏng lệnh đang ghi.
        /// </summary>
        private static void TouchShare(Transaction tr, DBDictionary nod, string key, DataEnvelope envelope)
        {
            try
            {
                if (!ProjectShareRules.RecordKeys.Contains(key) || !(ReadRecord(tr, nod, ProjectShareStorage.Key) is DataEnvelope stored) || stored.Type != ProjectShareStorage.DataType)
                {
                    return;
                }

                if (ProjectShareRules.Touch(ProjectShareStorage.Serializer.Unwrap(stored), key, envelope, DateTime.UtcNow) is ProjectShare next)
                {
                    WriteRecord(tr, nod, ProjectShareStorage.Key, ProjectShareStorage.Serializer.Wrap(next));
                }
            }
            catch (System.Exception)
            {
                // Bộ hỏng / của bản tool mới hơn: bỏ qua (mục BẮT BUỘC của spec).
            }
        }

        /// <summary>Đọc dữ liệu cấp bản vẽ; null nếu chưa có.</summary>
        public static DataEnvelope? ReadNamed(Transaction tr, Database db, string key)
        {
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            return ReadRecord(tr, nod, key);
        }

        /// <summary>Xóa dữ liệu cấp bản vẽ. Trả về false nếu không có gì để xóa.</summary>
        public static bool RemoveNamed(Transaction tr, Database db, string key)
        {
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            if (!nod.Contains(key))
            {
                return false;
            }

            ObjectId recordId = nod.GetAt(key);
            nod.UpgradeOpen();
            nod.Remove(key);
            DBObject record = tr.GetObject(recordId, OpenMode.ForWrite);
            record.Erase();
            return true;
        }

        private static void WriteRecord(Transaction tr, DBDictionary dictionary, string key, DataEnvelope envelope)
        {
            var values = new List<TypedValue>
            {
                new TypedValue(TypeDxf, envelope.Type),
                new TypedValue(VersionDxf, envelope.SchemaVersion),
            };
            foreach (string chunk in PayloadChunker.Split(envelope.Payload))
            {
                values.Add(new TypedValue(ChunkDxf, chunk));
            }

            using (var buffer = new ResultBuffer(values.ToArray()))
            {
                if (dictionary.Contains(key))
                {
                    var existing = (Xrecord)tr.GetObject(dictionary.GetAt(key), OpenMode.ForWrite);
                    existing.Data = buffer;
                }
                else
                {
                    if (!dictionary.IsWriteEnabled)
                    {
                        dictionary.UpgradeOpen();
                    }

                    var record = new Xrecord { Data = buffer };
                    dictionary.SetAt(key, record);
                    tr.AddNewlyCreatedDBObject(record, true);
                }
            }
        }

        private static DataEnvelope? ReadRecord(Transaction tr, DBDictionary dictionary, string key)
        {
            if (!dictionary.Contains(key))
            {
                return null;
            }

            ObjectId recordId = dictionary.GetAt(key);
            return recordId.IsErased || !(tr.GetObject(recordId, OpenMode.ForRead) is Xrecord record) ? null : Decode(record);
        }

        private static DataEnvelope? Decode(Xrecord record)
        {
            string? type = null;
            int version = 0;
            var chunks = new List<string>();

            using (ResultBuffer? data = record.Data)
            {
                if (data is null)
                {
                    return null;
                }

                foreach (TypedValue value in data)
                {
                    switch (value.TypeCode)
                    {
                        case TypeDxf:
                            type = (string)value.Value;
                            break;
                        case VersionDxf:
                            version = (int)value.Value;
                            break;
                        case ChunkDxf:
                            chunks.Add((string)value.Value);
                            break;
                    }
                }
            }

            return type is null || version < 1
                ? null
                : new DataEnvelope(type, version, PayloadChunker.Join(chunks));
        }
    }
}
