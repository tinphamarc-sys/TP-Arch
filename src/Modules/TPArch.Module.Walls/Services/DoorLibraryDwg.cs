using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// File .dwg của một mẫu trong thư viện TP_Doors (spec walls/door-folder-library.md): dữ liệu trong NOD XRecord <c>TPA_DOORLIB</c> (nguồn chuẩn) + hình trong Model và
    /// block <c>TPA_LIB_&lt;tên&gt;_MB/MD/MC</c> để mở bằng AutoCAD thường / INSERT tay. Phần đọc / ghi .dwg dùng chung với thư viện đồ: <see cref="SampleDwg"/>.
    /// </summary>
    internal static class DoorLibraryDwg
    {
        /// <summary>Dữ liệu mẫu trong file; null = file không có dữ liệu TP-Arch. Lỗi đọc (file hỏng / đang khóa) → ném lỗi file cho người gọi.</summary>
        public static DoorLibraryRecord? Read(string path) => SampleDwg.Read(path, (tr, db) =>
            EnvelopeStore.ReadNamed(tr, db, DoorLibraryRecordStorage.Key) is DataEnvelope envelope ? DoorLibraryRecordStorage.Serializer.Unwrap(envelope) : null);

        /// <summary>Ghi mẫu ra <paramref name="path"/>. File đang mở trong AutoCAD (khóa) → ném <see cref="IOException"/>.</summary>
        public static void Write(string path, DoorLibraryRecord entry)
        {
            if (entry is null)
            {
                throw new ArgumentNullException(nameof(entry));
            }

            string title = Path.GetFileNameWithoutExtension(path);
            var figures = new List<SampleFigure>();
            foreach (string view in entry.IsSet ? DoorViewKind.All : new[] { entry.Kind })
            {
                if (entry.SampleOf(view) is DoorSample sample && sample.Shapes.Count > 0)
                {
                    figures.Add(new SampleFigure("TPA_LIB_" + Clip(GroupBlockNames.Clean(title)) + "_" + DoorViewKind.Suffix(view), DoorLibrarySection.Label(view).ToUpperInvariant(),
                        sample.Shapes, sample.Width, sample.Height));
                }
            }

            SampleDwg.Write(path, DoorLibraryRecordStorage.Key, DoorLibraryRecordStorage.Serializer.Wrap(entry), figures, title);
        }

        private static string Clip(string name)
        {
            string clean = name.Length == 0 ? "MAU" : name;
            return clean.Length > 60 ? clean.Substring(0, 60) : clean;
        }
    }
}
