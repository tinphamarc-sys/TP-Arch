using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Persistence;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Bộ kịch bản bản vẽ của bản vẽ (R5a, NOD <see cref="ScenarioStorage.TemplatesKey"/>). Chưa lưu → bộ mặc định
    /// (<see cref="ScenarioRules.Defaults"/>, Id cố định). Ghi CHỈ trong lệnh TPA_VIEW_TEMPLATES.
    /// </summary>
    internal static class ViewTemplateStore
    {
        public static List<ViewTemplate> Read(Transaction tr, Database db, out bool stored)
        {
            stored = false;
            DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, ScenarioStorage.TemplatesKey);
            if (envelope != null && string.Equals(envelope.Type, ScenarioStorage.TemplatesType, StringComparison.Ordinal))
            {
                try
                {
                    List<ViewTemplate> items = ScenarioStorage.Templates.Unwrap(envelope).Items;
                    if (items.Count > 0)
                    {
                        stored = true;
                        return items;
                    }
                }
                catch (System.Exception)
                {
                    // Dữ liệu hỏng / bản mới hơn: dùng mặc định, lệnh lưu sẽ ghi đè.
                }
            }

            return ScenarioRules.Defaults();
        }

        public static void Write(Transaction tr, Database db, IEnumerable<ViewTemplate> templates) =>
            EnvelopeStore.WriteNamed(tr, db, ScenarioStorage.TemplatesKey,
                ScenarioStorage.Templates.Wrap(new ViewTemplateSet { Items = templates.ToList() }));

        /// <summary>Đọc cho tab (transaction mở-đóng, không cần khóa); không có bản vẽ / lỗi → mặc định.</summary>
        public static List<ViewTemplate> Load(Document? doc)
        {
            if (doc is null)
            {
                return ScenarioRules.Defaults();
            }

            try
            {
                using (Transaction tr = doc.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    List<ViewTemplate> result = Read(tr, doc.Database, out _);
                    tr.Commit();
                    return result;
                }
            }
            catch (System.Exception)
            {
                return ScenarioRules.Defaults();
            }
        }
    }

    /// <summary>Yêu cầu tạo bản vẽ theo kịch bản từ tab (rule wpf-mvvm: tab đặt yêu cầu rồi gửi lệnh).</summary>
    internal sealed class ScenarioRequest
    {
        public List<string> TemplateIds { get; } = new List<string>();

        /// <summary>Rỗng = mọi tầng đã có mặt bằng.</summary>
        public List<string> LevelIds { get; } = new List<string>();

        public bool WithSheet { get; set; }
    }
}
